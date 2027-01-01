using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Dead Cells minions (AI_067_FreakingPirates):
/// - Projectile 1022 Mushroom Boi (Mushroom Staff 5456 / Buff 355): width 20,
///   height 30, aiStyle 67, penetrate -1, minionSlots 1, timeLeft*=5, local NPC
///   immunity 18 ticks, decidesManualFallThrough. flag6 AI_067: num2 = 800 px
///   target scan, chase accel 0.8/max speed 6, jump threshold 30 px, special
///   target-found charge 15 ticks (shock icon) when target is >160 px above or
///   ai0 == 1 -> ChaseResults speed 32 leap (ai2=30); while ai2 > 0 and target
///   within 60 px of minion or owner it spawns Projectile 1044 (damage * 1.33,
///   KB * 3), teleports to the player center and sets ai2 = -120; ai2 decays on
///   ground / counts up from negative cooldown. Frames 16 (42x44 each): idle 0,
///   air 1, walk 2..9, target ground 10..15, target air 13.
/// - Projectile 1118 Clay Bud (Clay Bud Staff 6161 / Buff 393): width 14,
///   height 22, aiStyle 67, minionSlots 1, local immunity 30 ticks. flag9 AI_067:
///   num2 = 500 px target scan, chase accel 0.2/max speed 3, local immunity 30,
///   num10 = 30 attack/fall state ticks, special hitbox when ai0 == 2 is a 20x20
///   rect offset spriteDirection * 8 px. Frames 20 (38x48 each): idle 0, air
///   1 rising/2 falling, attack 3..7, walk 8..14, return 17..19.
/// 3D mapping: ground movement uses vanilla pixel accelerations/gravity with a
/// 3D horizontal direction and world voxel ground collision; 2D velocity.Y down
/// maps to world -Y; attack side offsets map to the horizontal facing direction;
/// sprite sheets render as fixed-Y HD2D billboards (no horizontal flip).
/// </summary>
public partial class SummonMinion
{
    private const float DeadCellsMovePx = 0.5f / 16f;
    private Vector3 _dcVelocityPx;
    private int _dcAi0;
    private int _dcAi1;
    private float _dcAi2;
    private int _dcLocalAi2;
    private int _dcFrame;
    private int _dcFrameCounter;
    private bool _dcGrounded;
    private Vector3 _dcFacingFlat = Vector3.Forward;

    public bool IsDeadCellsMinion => MinionKind is "MushroomBoi" or "ClayPot";
    public int DeadCellsAi0 => _dcAi0;
    public int DeadCellsAi1 => _dcAi1;
    public float DeadCellsAi2 => _dcAi2;
    public int DeadCellsLocalAi2 => _dcLocalAi2;
    public int DeadCellsFrame => CurrentSpriteFrame;
    public bool DeadCellsGrounded => _dcGrounded;
    public Vector3 DeadCellsVelocityPxForTest => _dcVelocityPx;
    public int DeadCellsLeapCount { get; private set; }
    public int DeadCellsJumpCount { get; private set; }
    public int DeadCellsReturnCount { get; private set; }
    public int DeadCellsAttackStateEntryCount { get; private set; }
    public int DeadCellsExplosionCount { get; private set; }
    public int DeadCellsTargetFoundMarkers { get; private set; }
    public int DeadCellsContactCooldownTicks => MinionKind == "ClayPot" ? 30 : 18;
    public bool DeadCellsSpecialHitboxActive => MinionKind == "ClayPot" && _dcAi0 == 2;
    public Vector3 DeadCellsSpecialHitboxCenterWorld =>
        GlobalPosition + _dcFacingFlat.Normalized() * (8f * DeadCellsMovePx);
    public bool DeadCellsExplosionSoundGuaranteedForTest { get; set; }

    private void TickDeadCellsMushroomBoi()
    {
        const float px = DeadCellsMovePx;
        DecrementContactCooldowns();
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;

        Entity? target = FindDeadCellsMinionTarget(800f);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;
        if (target == null) _dcLocalAi2 = 0;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;

        // AI_067 flag6 ai[2] explosion and cooldown handling.
        if (_dcAi2 > 0f && target != null)
        {
            if (IsDeadCellsInRangeOfMinionOrOwner(target, 60f))
            {
                _dcAi2 = -120f;
                SpawnMushroomBoiExplosion();
                GlobalPosition = ownerCenter;
                _dcVelocityPx = new Vector3(GD.Randf() * 4f - 2f, 1f + GD.Randf(), 0f);
                _dcGrounded = false;
                DeadCellsExplosionCount++;
                LastAiAction = "MushroomBoiExplode";
            }
        }
        if (_dcAi2 < 0f)
            _dcAi2 += 1f;
        else if (_dcGrounded)
            _dcAi2 = 0f;
        else
        {
            _dcAi2 -= 1f;
            if (_dcAi2 < 0f) _dcAi2 = 0f;
        }

        // ai[0] == 1 return mode.
        if (_dcAi0 == 1)
        {
            _dcLocalAi2 = 0;
            DeadCellsReturnToOwner(10f, 0.3f);
            bool ownerSettled = Mathf.Abs(OwnerPlayer.Velocity.Y) < 0.1f;
            if (GlobalPosition.DistanceTo(ownerCenter) < 200f * px && ownerSettled)
            {
                _dcAi0 = 0;
                if (_dcVelocityPx.Y < -6f) _dcVelocityPx.Y = -6f;
            }
            else
            {
                UpdateDeadCellsMushroomFrame(false);
                CurrentSpriteFrame = _dcFrame;
                return;
            }
        }

        bool specialJumpCharging = false;
        if (target != null)
        {
            Vector3 tc = target.GlobalPosition + Vector3.Up * 0.6f;
            float dyUpPx = (tc.Y - GlobalPosition.Y) / px;
            Vector3 flatToTarget = FlatDelta(tc - GlobalPosition);
            if (flatToTarget.LengthSquared() > 1e-5f)
                _dcFacingFlat = flatToTarget.Normalized();

            // AI_067_FreakingPirates_TryJumpingToTarget type 1022 branch.
            if ((dyUpPx > 160f || _dcAi0 == 1) && _dcAi2 == 0f)
            {
                if (_dcLocalAi2 == 0)
                {
                    SpawnMushroomTargetMarker();
                    DeadCellsTargetFoundMarkers++;
                    LastAiAction = "MushroomBoiTargetFound";
                }
                _dcLocalAi2++;
                if (_dcLocalAi2 >= 15)
                {
                    Vector3 dir = tc - GlobalPosition;
                    if (dir.LengthSquared() < 1e-5f) dir = Vector3.Up;
                    dir = dir.Normalized();
                    _dcVelocityPx = new Vector3(dir.X, -dir.Y, dir.Z) * 32f;
                    _dcAi2 = 30f;
                    _dcLocalAi2 = 0;
                    _dcGrounded = false;
                    DeadCellsLeapCount++;
                    LastAiAction = "MushroomBoiLeap";
                }
                specialJumpCharging = true;
            }
            if (!specialJumpCharging && _dcGrounded && _dcAi2 == 0f && dyUpPx > 30f)
            {
                float jump = Mathf.Sqrt(dyUpPx * 2f * 0.4f);
                if (jump > 26f) jump = 26f;
                _dcVelocityPx.Y = -jump;
                _dcGrounded = false;
                DeadCellsJumpCount++;
                LastAiAction = "MushroomBoiJump";
            }
        }

        if (_dcAi0 == 2)
        {
            _dcVelocityPx.Y = Mathf.Min(10f, _dcVelocityPx.Y + 0.4f);
            IntegrateDeadCells(15f);
            CheckDeadCellsContact(18, 10f, 15f, 2f, false);
            _dcAi1 -= 1;
            if (_dcAi1 <= 0)
            {
                _dcAi1 = 0;
                _dcAi0 = 0;
            }
            UpdateDeadCellsMushroomFrame(target != null);
            CurrentSpriteFrame = _dcFrame;
            return;
        }

        bool chasing = target != null;
        Vector3 goal;
        if (chasing)
        {
            goal = target!.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 flat = FlatDelta(goal - GlobalPosition);
            Vector3 tc = target.GlobalPosition + Vector3.Up * 0.6f;
            float verticalGap = Mathf.Abs(tc.Y - GlobalPosition.Y);
            if (_dcAi0 == 0 && flat.Length() <= 27f * px && verticalGap <= 30f * px)
            {
                _dcAi0 = 2;
                _dcAi1 = 15;
                DeadCellsAttackStateEntryCount++;
                LastAiAction = "MushroomBoiAttack";
            }
        }
        else
        {
            goal = DeadCellsOwnerFollowGoal(55f, 30f);
            Vector3 ownerDelta = ownerCenter - GlobalPosition;
            float ownerDistPx = ownerDelta.Length() / px;
            if (ownerDistPx > 2000f)
            {
                GlobalPosition = ownerCenter;
                _dcVelocityPx = Vector3.Zero;
            }
            else if (_dcAi0 == 0)
            {
                float horizPx = FlatDelta(ownerDelta).Length() / px;
                float vertPx = Mathf.Abs(ownerDelta.Y) / px;
                if (horizPx > 500f || vertPx > 300f)
                {
                    _dcAi0 = 1;
                    DeadCellsReturnCount++;
                    LastAiAction = "MushroomBoiReturn";
                    UpdateDeadCellsMushroomFrame(false);
                    CurrentSpriteFrame = _dcFrame;
                    return;
                }
            }
        }

        float maxSpeed = _dcAi2 != 0f ? 1000f : 6f;
        if (chasing)
            DeadCellsAccelerateHorizontal(goal, 0.8f, maxSpeed);
        else
            DeadCellsAccelerateHorizontal(goal, 0.5f, 4f);
        if (!_dcGrounded || _dcVelocityPx.Y < 0f)
            _dcVelocityPx.Y = Mathf.Min(10f, _dcVelocityPx.Y + 0.4f);
        IntegrateDeadCells(15f);
        CheckDeadCellsContact(18, 10f, 15f, 2f, false);
        UpdateDeadCellsMushroomFrame(chasing);
        CurrentSpriteFrame = _dcFrame;
    }

    private void TickDeadCellsClayPot()
    {
        const float px = DeadCellsMovePx;
        DecrementContactCooldowns();
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;

        Entity? target = FindDeadCellsMinionTarget(500f);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;

        if (_dcAi0 == 1)
        {
            DeadCellsReturnToOwner(10f, 0.3f);
            bool ownerSettled = Mathf.Abs(OwnerPlayer.Velocity.Y) < 0.1f;
            if (GlobalPosition.DistanceTo(ownerCenter) < 200f * px && ownerSettled)
            {
                _dcAi0 = 0;
                if (_dcVelocityPx.Y < -6f) _dcVelocityPx.Y = -6f;
            }
            else
            {
                UpdateDeadCellsClayPotFrame(false);
                CurrentSpriteFrame = _dcFrame;
                return;
            }
        }

        if (target != null)
        {
            Vector3 tc = target.GlobalPosition + Vector3.Up * 0.6f;
            float dyUpPx = (tc.Y - GlobalPosition.Y) / px;
            Vector3 flatToTarget = FlatDelta(tc - GlobalPosition);
            if (flatToTarget.LengthSquared() > 1e-5f)
                _dcFacingFlat = flatToTarget.Normalized();
            if (_dcGrounded && dyUpPx > 30f)
            {
                float jump = Mathf.Sqrt(dyUpPx * 2f * 0.4f);
                if (jump > 26f) jump = 26f;
                _dcVelocityPx.Y = -jump;
                _dcGrounded = false;
                DeadCellsJumpCount++;
                LastAiAction = "ClayPotJump";
            }
        }

        if (_dcAi0 == 2)
        {
            // Vanilla ai0 == 2 frame: 3 + (num10 - ai1) / (num10 / 4) with num10 = 30.
            UpdateDeadCellsClayPotFrame(target != null);
            CurrentSpriteFrame = _dcFrame;
            _dcVelocityPx.Y = Mathf.Min(10f, _dcVelocityPx.Y + 0.4f);
            IntegrateDeadCells(11f);
            CheckDeadCellsContact(30, 10f, 10f, 2f, true);
            _dcAi1 -= 1;
            if (_dcAi1 <= 0)
            {
                _dcAi1 = 0;
                _dcAi0 = 0;
            }
            return;
        }

        bool chasing = target != null;
        Vector3 goal;
        if (chasing)
        {
            goal = target!.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 flat = FlatDelta(goal - GlobalPosition);
            if (_dcAi0 == 0 && flat.Length() <= 25f * px)
            {
                _dcAi0 = 2;
                _dcAi1 = 30;
                _dcFacingFlat = flat.LengthSquared() > 1e-5f
                    ? flat.Normalized() : _dcFacingFlat;
                DeadCellsAttackStateEntryCount++;
                LastAiAction = "ClayPotAttack";
            }
        }
        else
        {
            goal = DeadCellsOwnerFollowGoal(34f, 20f);
            Vector3 ownerDelta = ownerCenter - GlobalPosition;
            if (ownerDelta.Length() / px > 2000f)
            {
                GlobalPosition = ownerCenter;
                _dcVelocityPx = Vector3.Zero;
            }
            else if (_dcAi0 == 0)
            {
                float horizPx = FlatDelta(ownerDelta).Length() / px;
                float vertPx = Mathf.Abs(ownerDelta.Y) / px;
                if (horizPx > 500f || vertPx > 300f)
                {
                    _dcAi0 = 1;
                    DeadCellsReturnCount++;
                    LastAiAction = "ClayPotReturn";
                    UpdateDeadCellsClayPotFrame(false);
                    CurrentSpriteFrame = _dcFrame;
                    return;
                }
            }
        }

        if (chasing)
            DeadCellsAccelerateHorizontal(goal, 0.2f, 3f);
        else
            DeadCellsAccelerateHorizontal(goal, 0.5f, 4f);
        if (!_dcGrounded || _dcVelocityPx.Y < 0f)
            _dcVelocityPx.Y = Mathf.Min(10f, _dcVelocityPx.Y + 0.4f);
        IntegrateDeadCells(11f);
        CheckDeadCellsContact(30, 7f, 11f, 2f, false);
        UpdateDeadCellsClayPotFrame(chasing);
        CurrentSpriteFrame = _dcFrame;
    }

    private static Vector3 FlatDelta(Vector3 delta) => new(delta.X, 0f, delta.Z);

    private Entity? FindDeadCellsMinionTarget(float rangePx)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return null;
        float maxWorld = rangePx * DeadCellsMovePx;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        Entity? best = null;
        float bestScore = float.MaxValue;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float dMinion = GlobalPosition.DistanceTo(tc);
            float dOwner = ownerCenter.DistanceTo(tc);
            if (Mathf.Min(dMinion, dOwner) > maxWorld + 0.45f) continue;
            if (!HasClearTerrainLine(GlobalPosition, tc)) continue;
            float score = Mathf.Min(dMinion, dOwner);
            if (score >= bestScore) continue;
            best = hostile;
            bestScore = score;
        }
        return best;
    }

    private bool IsDeadCellsInRangeOfMinionOrOwner(Entity target, float maxPx)
    {
        float maxWorld = maxPx * DeadCellsMovePx;
        Vector3 tc = target.GlobalPosition + Vector3.Up * 0.6f;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        return GlobalPosition.DistanceTo(tc) <= maxWorld ||
            ownerCenter.DistanceTo(tc) <= maxWorld;
    }

    private Vector3 DeadCellsOwnerFollowGoal(float baseOffsetPx, float perMinionPx)
    {
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        Vector3 facing = OwnerPlayer.AimDirection;
        facing.Y = 0f;
        if (facing.LengthSquared() < 1e-5f) facing = Vector3.Forward;
        facing = facing.Normalized();
        float offsetPx = baseOffsetPx + Mathf.Max(0, SlotIndex) * perMinionPx;
        return ownerCenter - facing * (offsetPx * DeadCellsMovePx);
    }

    private void DeadCellsAccelerateHorizontal(Vector3 goal, float accelPx, float maxSpeedPx)
    {
        const float px = DeadCellsMovePx;
        Vector3 delta = FlatDelta(goal - GlobalPosition);
        float distPx = delta.Length() / px;
        Vector3 current = new(_dcVelocityPx.X, 0f, _dcVelocityPx.Z);
        if (distPx > 5f)
        {
            Vector3 dir = delta.LengthSquared() > 1e-8f
                ? delta.Normalized() : Vector3.Forward;
            current += dir * accelPx;
            if (maxSpeedPx < 900f && current.Length() > maxSpeedPx)
                current = current.Normalized() * maxSpeedPx;
        }
        else
        {
            current *= 0.9f;
            if (Mathf.Abs(current.X) < accelPx * 2f) current.X = 0f;
            if (Mathf.Abs(current.Z) < accelPx * 2f) current.Z = 0f;
        }
        _dcVelocityPx.X = current.X;
        _dcVelocityPx.Z = current.Z;
    }

    private void DeadCellsReturnToOwner(float maxSpeedPx, float accelPx)
    {
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        Vector3 delta = ownerCenter - GlobalPosition;
        if (delta.LengthSquared() < 1e-5f)
        {
            _dcVelocityPx = Vector3.Zero;
            return;
        }
        Vector3 dir = delta.Normalized();
        Vector3 target = new(dir.X * maxSpeedPx, -dir.Y * maxSpeedPx, dir.Z * maxSpeedPx);
        Vector3 diff = target - _dcVelocityPx;
        float maxStep = accelPx * 1.5f;
        if (diff.Length() <= maxStep) _dcVelocityPx = target;
        else _dcVelocityPx += diff.Normalized() * maxStep;
        GlobalPosition += new Vector3(_dcVelocityPx.X, -_dcVelocityPx.Y, _dcVelocityPx.Z) *
            DeadCellsMovePx;
        _dcGrounded = false;
    }

    private void IntegrateDeadCells(float halfHeightPx)
    {
        const float px = DeadCellsMovePx;
        float halfHeightWorld = halfHeightPx * px;
        Vector3 pos = GlobalPosition;
        Vector3 deltaH = new(_dcVelocityPx.X * px, 0f, _dcVelocityPx.Z * px);
        if (deltaH.LengthSquared() > 1e-9f)
        {
            Vector3 testH = pos + deltaH;
            if (IsDeadCellsMinionSolidAt(testH))
            {
                _dcVelocityPx.X = 0f;
                _dcVelocityPx.Z = 0f;
            }
            else
            {
                pos = testH;
            }
        }
        float dyWorld = -_dcVelocityPx.Y * px;
        Vector3 nextPos = pos;
        nextPos.Y += dyWorld;
        if (_dcVelocityPx.Y >= 0f)
        {
            if (TryGetClassicGroundY(nextPos, out float groundY))
            {
                float minCenterY = groundY + halfHeightWorld;
                if (nextPos.Y <= minCenterY)
                {
                    nextPos.Y = minCenterY;
                    _dcVelocityPx.Y = 0f;
                    _dcGrounded = true;
                }
                else
                {
                    _dcGrounded = false;
                }
            }
            else
            {
                _dcGrounded = false;
            }
        }
        else
        {
            _dcGrounded = false;
            if (IsDeadCellsMinionSolidAt(nextPos))
            {
                _dcVelocityPx.Y = 0f;
                nextPos.Y = pos.Y;
            }
        }
        GlobalPosition = nextPos;
    }

    private bool IsDeadCellsMinionSolidAt(Vector3 worldPos)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        float cell = Constants.BlockSize;
        var voxel = new Vector3I(
            Mathf.FloorToInt(worldPos.X / cell),
            Mathf.FloorToInt(worldPos.Y / cell),
            Mathf.FloorToInt(worldPos.Z / cell));
        int model = main.GetVoxelModel(voxel);
        return model != 0 && Blocks.IsSolidModel(model);
    }

    private void CheckDeadCellsContact(int cooldownTicks, float halfWidthPx,
        float halfHeightPx, float baseKnockback, bool clayOffsetAttack)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        const float px = DeadCellsMovePx;
        Vector3 hitCenter = GlobalPosition;
        if (clayOffsetAttack)
            hitCenter += _dcFacingFlat.Normalized() * (8f * px);
        float maxHorizontal = halfWidthPx * px + 0.5f;
        float maxVertical = halfHeightPx * px + 0.85f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - hitCenter;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            if (horizontal > maxHorizontal || Mathf.Abs(delta.Y) > maxVertical) continue;
            if (!AllowClassicContactHit(hostile.GetInstanceId(), cooldownTicks)) continue;
            Vector3 dir = new(delta.X, 0f, delta.Z);
            if (dir.LengthSquared() < 1e-5f) dir = _dcFacingFlat;
            dir = dir.Normalized();
            bool hit = DealMinionHitCore(hostile, dir, BaseDamage, cooldownTicks / 60f,
                out _, GetInstanceId(), 0, checkImmunity: false,
                baseKnockback: baseKnockback);
            if (hit)
                LastAiAction = MinionKind == "MushroomBoi"
                    ? "MushroomBoiContact" : "ClayPotContact";
        }
    }

    private void SpawnMushroomBoiExplosion()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        int explosionDamage = Mathf.Max(1, (int)((float)BaseDamage * 1.33f));
        var explosion = new DeadCellsMushroomExplosion
        {
            Name = "MushroomBoiExplosion1044",
            OwnerPlayer = OwnerPlayer,
            Damage = explosionDamage,
            Knockback = 2f * 3f,
            SoundRollOverrideForTest = DeadCellsExplosionSoundGuaranteedForTest,
        };
        main.AddChild(explosion);
        explosion.GlobalPosition = GlobalPosition;
    }

    private void SpawnMushroomTargetMarker()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        Vector3 top = GlobalPosition + Vector3.Up * (30f * DeadCellsMovePx + 0.55f);
        VanillaDustBurst.Spawn(parent, top, 226, 2, 0.8f, 0.2f, 0.35f, 0.75f,
            "deadcells_mushroom_alert", noGravity: true);
    }

    private void UpdateDeadCellsMushroomFrame(bool targetFound)
    {
        if (_dcAi0 == 1) { _dcFrame = 1; return; }
        if (_dcAi0 == 2) return;
        float hSpeed = new Vector2(_dcVelocityPx.X, _dcVelocityPx.Z).Length();
        if (targetFound)
        {
            if (!_dcGrounded)
            {
                _dcFrame = 13;
                _dcFrameCounter = 0;
            }
            else
            {
                _dcFrameCounter++;
                if (_dcFrameCounter > 3)
                {
                    _dcFrame++;
                    _dcFrameCounter = 0;
                }
                if (_dcFrame < 10 || _dcFrame > 15) _dcFrame = 10;
            }
        }
        else if (_dcGrounded)
        {
            if (hSpeed == 0f)
            {
                _dcFrame = 0;
                _dcFrameCounter = 0;
            }
            else if (hSpeed >= 0.5f)
            {
                _dcFrameCounter += (int)hSpeed + 1;
                if (_dcFrameCounter > 10)
                {
                    _dcFrame++;
                    _dcFrameCounter = 0;
                }
                if (_dcFrame < 2 || _dcFrame > 9) _dcFrame = 2;
            }
            else
            {
                _dcFrame = 0;
                _dcFrameCounter = 0;
            }
        }
        else if (_dcVelocityPx.Y != 0f)
        {
            _dcFrame = 1;
            _dcFrameCounter = 0;
        }
        _dcFrame = Mathf.Clamp(_dcFrame, 0, 15);
    }

    private void UpdateDeadCellsClayPotFrame(bool targetFound)
    {
        if (_dcAi0 == 1)
        {
            int num24 = 3;
            _dcFrameCounter++;
            if (_dcFrameCounter >= num24 * 3) _dcFrameCounter = 0;
            _dcFrame = 17 + _dcFrameCounter / num24;
            return;
        }
        if (_dcAi0 == 2)
        {
            int num10 = 30;
            int progress = Mathf.Clamp(num10 - _dcAi1, 0, num10 - 1);
            _dcFrame = 3 + progress / (num10 / 4);
            if (_dcFrame > 7) _dcFrame = 7;
            return;
        }
        float hSpeed = new Vector2(_dcVelocityPx.X, _dcVelocityPx.Z).Length();
        if (!_dcGrounded && _dcVelocityPx.Y != 0f)
        {
            _dcFrame = _dcVelocityPx.Y > 0f ? 2 : 1;
            _dcFrameCounter = 0;
            _ = targetFound;
            return;
        }
        if (hSpeed == 0f)
        {
            _dcFrame = 0;
            _dcFrameCounter = 0;
        }
        else if (hSpeed >= 0.5f)
        {
            _dcFrameCounter += (int)hSpeed + 1;
            if (_dcFrameCounter > 10)
            {
                _dcFrame++;
                _dcFrameCounter = 0;
            }
            if (_dcFrame < 8) _dcFrame = 8;
            if (_dcFrame >= 15) _dcFrame = 8;
        }
        else
        {
            _dcFrame = 0;
            _dcFrameCounter = 0;
        }
        _ = targetFound;
        _dcFrame = Mathf.Clamp(_dcFrame, 0, 19);
    }
}
