using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 classic summon staves:
/// - Slime Staff 1309 / Projectile 266 BabySlime (aiStyle 26): 12-frame 50x26 sheet,
///   24x16 hitbox, penetrates all, shared 12-tick static contact immunity active only
///   while chasing a visible target within 800 + 40*minionPos px. Hops with 0.2 px/tick^2
///   horizontal acceleration (max 6), -6 px/tick jump impulse and 0.4 px/tick^2 gravity.
/// - Imp Staff 2365 / Projectile 375 FlyingImp (aiStyle 62): 8-frame 56x46 sheet, hovers
///   behind owner (40*ordinal + 10 px back, 10 px up), approaches target >200 px at
///   6 px/tick, backs off <150 px at 4 px/tick, fires Projectile 376 at 11 px/update
///   with extraUpdates 1 (22 px/tick), penetrate 5, timeLeft 300, static 6-tick immunity,
///   OnFire 3-6s; cooldown ai[1] resets at >90 while incrementing by 1..3 per tick.
/// - Optic Staff 2535 spawns linked Projectile 387 Retanimini (slot 1) and Projectile
///   388 Spazmamini (slot 0), both aiStyle 66, 3-frame sheets, 2000 px target scan,
///   200 px hover spacing, static contact immunity 16/12 ticks. Retanimini fires
///   Projectile 389 at 8 px/update with extraUpdates 2 (24 px/tick), damage*1.15,
///   timeLeft 300, cooldown >90; Spazmamini dashes at 16 px/tick for 20 ticks with
///   linear target interception, cooldown >40, and dies when its 387 is gone.
/// 3D mapping: positions/velocities use the owner-relative 3D plane with vanilla 2D
/// Y-down velocity internally (converted per tick); target scans use 3D distance and
/// voxel line-of-sight raycasts; hitboxes map 2D rectangles to 3D capsules/spheres;
/// sprites are authentic vanilla sheets on fixed-Y billboards without horizontal flip.
/// </summary>
public partial class SummonMinion
{
    private const float ClassicPxWorld = 0.5f / 16f;

    public bool IsClassicStaffMinion => MinionKind is "BabySlime" or "Imp" or "Retanimini" or "Spazmamini" or "SanguineBat" or "MushroomBoi" or "ClayPot" or "ForbiddenMinion";

    public int VanillaProjectileId => MinionKind switch
    {
        "BabySlime" => 266,
        "Imp" => 375,
        "Retanimini" => 387,
        "Spazmamini" => 388,
        "SanguineBat" => 755,
        "MushroomBoi" => 1022,
        "ClayPot" => 1118,
        "ForbiddenMinion" => 1119,
        _ => 0,
    };

    public int VanillaRandomRollOverrideForTest { get; set; } = -1;
    public int TwinPairId { get; set; }
    public int SimulatedTicks { get; private set; }
    public int CurrentSpriteFrame { get; private set; }
    public bool DespawnedByTwinLink { get; private set; }

    public int BabySlimeHops { get; private set; }
    public bool BabySlimeGrounded { get; private set; }
    public float BabySlimeVelocityY { get; private set; }
    public int BabySlimeChaseTimer => _slimeChaseTimer;
    public int ImpReturnState => _impAi0;
    public int ImpCooldownTicks => _impAi1;
    public int TwinState => _twinAi0;
    public int TwinCooldownTicks => _twinAi1;
    public int SpazmaChargeTicksRemaining => _spazmaChargeTicksRemaining;
    public Vector3 ClassicVelocityPxForTest => MinionKind switch
    {
        "BabySlime" => _slimeVelocityPx,
        "Imp" => _impVelocityPx,
        _ => _twinVelocityPx,
    };
    public int ImpOrdinalForTest => OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
        ? OwnerPlayer.GetMinionOrdinal(this) + 1 : 1;

    private Hd2dSprite? _classicSprite;
    private double _classicTickAccumulator;
    private bool _classicDespawned;

    private readonly Dictionary<ulong, int> _contactCooldownTicks = new();

    // BabySlime (266) state.
    private Vector3 _slimeVelocityPx;
    private bool _slimeGrounded;
    private int _slimeFrame;
    private int _slimeFrameCounter;
    private int _slimeChaseTimer;

    // FlyingImp (375) state. ai[1] cooldown stored as integer ticks.
    private Vector3 _impVelocityPx;
    private int _impAi0;
    private int _impAi1;
    private int _impFrameCounter;
    private int _impFrame;

    // Retanimini (387) and Spazmamini (388) state.
    private Vector3 _twinVelocityPx;
    private int _twinAi0;
    private int _twinAi1;
    private int _twinFrameCounter;
    private int _twinFrame;
    private int _spazmaChargeTicksRemaining;

    // ── Setup / visual ────────────────────────────────────────────────

    private void BuildClassicStaffVisual()
    {
        string spriteName;
        int frames;
        switch (MinionKind)
        {
            case "BabySlime":
                spriteName = "Projectile_266";
                frames = 12;
                MinionSlotCost = 1;
                break;
            case "Imp":
                spriteName = "Projectile_375";
                frames = 8;
                MinionSlotCost = 1;
                break;
            case "Retanimini":
                spriteName = "Projectile_387";
                frames = 3;
                MinionSlotCost = 1;
                break;
            case "Spazmamini":
                spriteName = "Projectile_388";
                frames = 3;
                MinionSlotCost = 0;
                break;
            case "SanguineBat":
                spriteName = "Projectile_755";
                frames = 5;
                MinionSlotCost = 1;
                break;
            case "MushroomBoi":
                spriteName = "Projectile_1022";
                frames = 16;
                MinionSlotCost = 1;
                break;
            case "ClayPot":
                spriteName = "Projectile_1118";
                frames = 20;
                MinionSlotCost = 1;
                break;
            case "ForbiddenMinion":
                spriteName = "Projectile_1119";
                frames = 9;
                MinionSlotCost = 1;
                _forbiddenAi0 = ForbiddenInitialAi0;
                _forbiddenFrame = 0;
                CurrentSpriteFrame = 0;
                break;
            default:
                return;
        }
        var sheet = Hd2dSprite.GetOrBuildSheet(spriteName, frames);
        if (sheet.Length > 0)
        {
            ActiveSpriteName = spriteName;
            _classicSprite = new Hd2dSprite
            {
                Name = "ClassicMinionSprite",
                SpriteName = spriteName,
                TotalFrames = frames,
                SheetColumns = 1,
                SheetRows = frames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = frames,
                AnimationFps = 0f,
                PixelWorldSize = ClassicPxWorld,
                BottomOffsetY = -sheet[0].Height * ClassicPxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_classicSprite);
            // Dynamic vanilla frame counters are driven by AdvanceClassicStaffTick.
            _classicSprite.SetProcess(false);
            ApplyClassicFrame();
        }
    }

    private void ApplyClassicFrame()
    {
        if (_classicSprite == null || !GodotObject.IsInstanceValid(_classicSprite)) return;
        int maxFrame = Mathf.Max(0, _classicSprite.TotalFrames - 1);
        int frame = Mathf.Clamp(CurrentSpriteFrame, 0, maxFrame);
        _classicSprite.IdleFrame = frame;
        _classicSprite.ShowFrame(frame);
    }

    private void AdvanceClassicStaffPhysics(double delta)
    {
        if (_classicDespawned) return;
        _classicTickAccumulator += delta * 60.0;
        int steps = (int)_classicTickAccumulator;
        _classicTickAccumulator -= steps;
        if (steps > 6)
        {
            steps = 6;
            _classicTickAccumulator = 0;
        }
        for (int i = 0; i < steps; i++)
        {
            if (_classicDespawned) break;
            AdvanceClassicStaffTick();
        }
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_classicDespawned) break;
            AdvanceClassicStaffTick();
        }
    }

    private void AdvanceClassicStaffTick()
    {
        if (_classicDespawned) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            bool wasDeadCells = IsDeadCellsMinion;
            bool wasForbidden = MinionKind == "ForbiddenMinion";
            _classicDespawned = true;
            if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion()) QueueFree();
            if (wasDeadCells && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                OwnerPlayer.SyncDeadCellsMinionBuffs();
            if (wasForbidden && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                OwnerPlayer.SyncForbiddenMinionBuff();
            return;
        }
        SimulatedTicks++;
        switch (MinionKind)
        {
            case "BabySlime":
                TickBabySlime();
                break;
            case "Imp":
                TickFlyingImp();
                break;
            case "Retanimini":
            case "Spazmamini":
                TickTwinMinion();
                break;
            case "SanguineBat":
                TickSanguineBat();
                break;
            case "MushroomBoi":
                TickDeadCellsMushroomBoi();
                break;
            case "ClayPot":
                TickDeadCellsClayPot();
                break;
            case "ForbiddenMinion":
                TickForbiddenMinion();
                break;
        }
        ApplyClassicFrame();
    }

    // ── Shared helpers ────────────────────────────────────────────────

    private Vector3 ClassicOwnerCenter =>
        OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;

    private static Vector3 ToVanilla(Vector3 axisVector) =>
        new(axisVector.X, -axisVector.Y, axisVector.Z);

    private void MoveByVanillaVelocity(Vector3 velocityPx, float multiplier = 1f)
    {
        GlobalPosition += new Vector3(velocityPx.X, -velocityPx.Y, velocityPx.Z) *
            (ClassicPxWorld * multiplier);
    }

    private Vector3 ClassicOwnerForwardXZ()
    {
        Vector3 facing = OwnerPlayer.AimDirection;
        facing.Y = 0f;
        if (facing.LengthSquared() < 0.0001f) facing = Vector3.Forward;
        return facing.Normalized();
    }

    private int VanillaNext(int maxExclusive)
    {
        if (maxExclusive <= 1) return 0;
        if (VanillaRandomRollOverrideForTest >= 0)
            return Mathf.Clamp(VanillaRandomRollOverrideForTest, 0, maxExclusive - 1);
        return GD.RandRange(0, maxExclusive - 1);
    }

    private int VanillaNext(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        if (VanillaRandomRollOverrideForTest >= 0)
            return Mathf.Clamp(VanillaRandomRollOverrideForTest, minInclusive, maxExclusive - 1);
        return GD.RandRange(minInclusive, maxExclusive - 1);
    }

    private bool HasClearTerrainLine(Vector3 from, Vector3 to)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        var hit = tool.Raycast(from, delta / dist, dist);
        return hit == null;
    }

    private bool TryGetClassicGroundY(Vector3 position, out float groundY)
    {
        groundY = float.NegativeInfinity;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        float cell = Constants.BlockSize;
        int cx = Mathf.FloorToInt(position.X / cell);
        int cz = Mathf.FloorToInt(position.Z / cell);
        int startY = Mathf.FloorToInt((position.Y - 0.02f) / cell);
        for (int dy = 0; dy < 48; dy++)
        {
            int cy = startY - dy;
            if (Blocks.IsSolidModel(main.GetVoxelModel(new Vector3I(cx, cy, cz))))
            {
                groundY = (cy + 1) * cell;
                return true;
            }
        }
        return false;
    }

    private Entity? FindNearestClassicHostile(Vector3 origin, float maxRangeWorld,
        bool requireLineOfSight, out float bestDistancePx, out Vector3 bestCenter)
    {
        bestDistancePx = float.MaxValue;
        bestCenter = default;
        Entity? best = null;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float distWorld = origin.DistanceTo(tc);
            if (distWorld > maxRangeWorld) continue;
            float distPx = distWorld / ClassicPxWorld;
            if (distPx >= bestDistancePx) continue;
            if (requireLineOfSight && !HasClearTerrainLine(origin, tc)) continue;
            bestDistancePx = distPx;
            bestCenter = tc;
            best = hostile;
        }
        return best;
    }

    private void ApplyClassicSeparation(ref Vector3 velocityPx, float widthPx, float pushPx,
        bool includeTwins)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        foreach (SummonMinion other in OwnerPlayer.EnumerateActiveMinions())
        {
            if (ReferenceEquals(other, this)) continue;
            bool match = includeTwins
                ? other.MinionKind is "Retanimini" or "Spazmamini"
                : other.MinionKind == MinionKind;
            if (!match) continue;
            Vector3 delta = other.GlobalPosition - GlobalPosition;
            Vector3 dv = ToVanilla(delta);
            float manhattanPx = (Mathf.Abs(dv.X) + Mathf.Abs(dv.Y) + Mathf.Abs(dv.Z)) /
                ClassicPxWorld;
            if (manhattanPx >= widthPx) continue;
            if (dv.X > 0f) velocityPx.X -= pushPx; else velocityPx.X += pushPx;
            if (dv.Y > 0f) velocityPx.Y -= pushPx; else velocityPx.Y += pushPx;
            if (dv.Z > 0f) velocityPx.Z -= pushPx; else velocityPx.Z += pushPx;
        }
    }

    private void DecrementContactCooldowns()
    {
        if (_contactCooldownTicks.Count == 0) return;
        var keys = new List<ulong>(_contactCooldownTicks.Keys);
        foreach (ulong key in keys)
        {
            int next = _contactCooldownTicks[key] - 1;
            if (next <= 0) _contactCooldownTicks.Remove(key);
            else _contactCooldownTicks[key] = next;
        }
    }

    private bool AllowClassicContactHit(ulong targetId, int cooldownTicks)
    {
        if (_contactCooldownTicks.TryGetValue(targetId, out int remaining) && remaining > 0)
            return false;
        _contactCooldownTicks[targetId] = cooldownTicks;
        return true;
    }

    private void TryClassicContactDamage(int cooldownTicks, float halfWidthPx, float halfHeightPx,
        float baseKnockback)
    {
        float px = ClassicPxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            float maxHorizontal = halfWidthPx * px + 0.5f;
            float maxVertical = halfHeightPx * px + 0.85f;
            if (horizontal > maxHorizontal || Mathf.Abs(delta.Y) > maxVertical) continue;
            if (!AllowClassicContactHit(hostile.GetInstanceId(), cooldownTicks)) continue;
            Vector3 dir = new(delta.X, 0f, delta.Z);
            if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
            dir = dir.Normalized();
            DealMinionHitCore(hostile, dir, BaseDamage, cooldownTicks / 60f, out _,
                GetInstanceId(), 0, checkImmunity: false, baseKnockback: baseKnockback);
        }
    }

    // ── Slime Staff / Projectile 266 BabySlime (AI_026) ────────────────

    private void TickBabySlime()
    {
        const float px = ClassicPxWorld;
        const float halfHeightWorld = 13f * ClassicPxWorld;
        DecrementContactCooldowns();

        // If spawning/teleporting exactly on a floor, ground immediately before the
        // vanilla hop impulse check so a fresh slime can hop on its first tick.
        if (!_slimeGrounded && _slimeVelocityPx.Y >= 0f &&
            TryGetClassicGroundY(GlobalPosition, out float preGroundY))
        {
            float preMinCenterY = preGroundY + halfHeightWorld;
            if (GlobalPosition.Y <= preMinCenterY + 0.001f)
            {
                GlobalPosition = new Vector3(GlobalPosition.X, preMinCenterY, GlobalPosition.Z);
                _slimeGrounded = true;
                _slimeVelocityPx.Y = 0f;
            }
        }

        Vector3 ownerCenter = ClassicOwnerCenter;
        float ownerDistPx = GlobalPosition.DistanceTo(ownerCenter) / px;
        int slot = Mathf.Max(0, SlotIndex);
        if (_slimeChaseTimer > 0) _slimeChaseTimer--;

        if (ownerDistPx > 2000f)
        {
            GlobalPosition = ownerCenter + new Vector3(0f, -0.35f, 0f);
            _slimeVelocityPx = Vector3.Zero;
        }

        Entity? visibleTarget = null;
        Entity? unseenTarget = null;
        float bestVisiblePx = float.MaxValue;
        float bestUnseenPx = float.MaxValue;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float distPx = GlobalPosition.DistanceTo(tc) / px;
            if (HasClearTerrainLine(GlobalPosition, tc))
            {
                if (distPx < bestVisiblePx)
                {
                    bestVisiblePx = distPx;
                    visibleTarget = hostile;
                }
            }
            else if (distPx < bestUnseenPx)
            {
                bestUnseenPx = distPx;
                unseenTarget = hostile;
            }
        }

        float chaseRangePx = 800f + 40f * slot;
        float unseenRangePx = 300f + 40f * slot;
        bool chasing = false;
        bool specialJumped = false;
        Vector3 moveGoalWorld;
        CurrentTargetTypeId = string.Empty;

        if (visibleTarget != null && bestVisiblePx < chaseRangePx)
        {
            chasing = true;
            _slimeChaseTimer = 60;
            CurrentTargetTypeId = visibleTarget.TypeId;
            Vector3 tc = visibleTarget.GlobalPosition + Vector3.Up * 0.6f;
            moveGoalWorld = tc;
            Vector3 delta = tc - GlobalPosition;
            float horizPx = new Vector2(delta.X, delta.Z).Length() / px;
            if (_slimeGrounded && delta.Y / px > 100f && horizPx < 50f)
            {
                float abovePx = delta.Y / px;
                float jump = 0f;
                if (abovePx < 120f) jump = -10f;
                else if (abovePx < 210f) jump = -13f;
                else if (abovePx < 270f) jump = -15f;
                else if (abovePx < 310f) jump = -17f;
                else if (abovePx < 380f) jump = -18f;
                if (jump != 0f)
                {
                    _slimeVelocityPx.Y = jump;
                    specialJumped = true;
                }
            }
        }
        else if (unseenTarget != null && bestUnseenPx < unseenRangePx)
        {
            CurrentTargetTypeId = unseenTarget.TypeId;
            moveGoalWorld = unseenTarget.GlobalPosition + Vector3.Up * 0.6f;
        }
        else
        {
            // Vanilla 266 idle target is owner.Center.X + 40*(minionPos+1)*direction.
            Vector3 facing = ClassicOwnerForwardXZ();
            moveGoalWorld = ownerCenter + facing * (40f * (slot + 1) * px);
        }

        Vector3 horizDelta = moveGoalWorld - GlobalPosition;
        horizDelta.Y = 0f;
        float goalToleranceWorld = (visibleTarget != null && bestVisiblePx < chaseRangePx ? 10f :
            (unseenTarget != null && bestUnseenPx < unseenRangePx ? 5f : 10f)) * px;
        bool wantMove = horizDelta.Length() > goalToleranceWorld;
        if (wantMove)
        {
            Vector3 dirXZ = horizDelta.Normalized();
            Vector3 horizVel = new(_slimeVelocityPx.X, 0f, _slimeVelocityPx.Z);
            horizVel += dirXZ * 0.2f;
            if (horizVel.Length() > 6f) horizVel = horizVel.Normalized() * 6f;
            _slimeVelocityPx.X = horizVel.X;
            _slimeVelocityPx.Z = horizVel.Z;
        }
        else
        {
            _slimeVelocityPx.X *= 0.9f;
            _slimeVelocityPx.Z *= 0.9f;
            if (new Vector2(_slimeVelocityPx.X, _slimeVelocityPx.Z).Length() < 0.2f)
            {
                _slimeVelocityPx.X = 0f;
                _slimeVelocityPx.Z = 0f;
            }
        }

        bool hopped = false;
        if (_slimeGrounded && !specialJumped && wantMove)
        {
            _slimeVelocityPx.Y = -6f;
            hopped = true;
        }
        if (specialJumped) hopped = true;
        _slimeVelocityPx.Y += 0.4f;
        if (_slimeVelocityPx.Y > 10f) _slimeVelocityPx.Y = 10f;

        MoveByVanillaVelocity(_slimeVelocityPx);
        if (TryGetClassicGroundY(GlobalPosition, out float groundY))
        {
            float minCenterY = groundY + halfHeightWorld;
            if (GlobalPosition.Y <= minCenterY + 0.001f)
            {
                GlobalPosition = new Vector3(GlobalPosition.X, minCenterY, GlobalPosition.Z);
                if (_slimeVelocityPx.Y >= 0f) _slimeVelocityPx.Y = 0f;
                _slimeGrounded = true;
            }
            else
            {
                _slimeGrounded = false;
            }
        }
        else
        {
            _slimeGrounded = false;
        }

        if (chasing)
            TryClassicContactDamage(12, 12f, 8f, 2f);
        if (hopped)
        {
            BabySlimeHops++;
            LastAiAction = "BabySlimeHop";
        }

        if (_slimeVelocityPx.Y != 0f)
        {
            _slimeFrameCounter++;
            if (_slimeFrameCounter > 4)
            {
                _slimeFrameCounter = 0;
                _slimeFrame++;
            }
            if (_slimeFrame == 0 || _slimeFrame >= 8) _slimeFrame = 1;
        }
        else
        {
            _slimeFrameCounter++;
            if (_slimeFrameCounter > 7)
            {
                _slimeFrameCounter = 0;
                _slimeFrame++;
                if (_slimeFrame == 1) _slimeFrame = 5;
            }
            if ((_slimeFrame >= 1 && _slimeFrame <= 4) || _slimeFrame >= 8)
                _slimeFrame = 0;
        }
        CurrentSpriteFrame = _slimeFrame;
        BabySlimeGrounded = _slimeGrounded;
        BabySlimeVelocityY = _slimeVelocityPx.Y;
    }

    // ── Imp Staff / Projectile 375 FlyingImp (AI_062) ──────────────────

    private void TickFlyingImp()
    {
        const float px = ClassicPxWorld;
        Vector3 ownerCenter = ClassicOwnerCenter;
        float ownerDistPx = GlobalPosition.DistanceTo(ownerCenter) / px;

        ApplyClassicSeparation(ref _impVelocityPx, 34f, 0.05f, includeTwins: false);

        Entity? target = FindNearestClassicHostile(GlobalPosition, 2000f * px, true,
            out _, out Vector3 targetCenter);
        bool flag = target != null;
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;

        float num21 = flag ? 1000f : 500f;
        if (_impAi0 != 1 && ownerDistPx > num21) _impAi0 = 1;

        bool attackBranch = flag && _impAi0 == 0;
        if (attackBranch)
        {
            Vector3 toTarget = targetCenter - GlobalPosition;
            float distPx = toTarget.Length() / px;
            Vector3 dir = ToVanilla(toTarget);
            if (dir.LengthSquared() > 0.0001f) dir = dir.Normalized();
            else dir = Vector3.Forward;
            if (distPx > 200f)
            {
                _impVelocityPx = (_impVelocityPx * 40f + dir * 6f) / 41f;
            }
            else if (distPx < 150f)
            {
                _impVelocityPx = (_impVelocityPx * 40f + dir * -4f) / 41f;
            }
            else
            {
                _impVelocityPx *= 0.97f;
            }
        }
        else
        {
            if (_impAi0 != 1 && !HasClearTerrainLine(GlobalPosition, ownerCenter))
                _impAi0 = 1;
            // Vanilla AI_062 type 375 forces ai[1] = 80 every idle/return tick.
            _impAi1 = 80;
            int ordinal = OwnerPlayer.GetMinionOrdinal(this) + 1;
            Vector3 facing = ClassicOwnerForwardXZ();
            Vector3 facingVanilla = ToVanilla(facing);
            Vector3 v2 = ToVanilla(ownerCenter - GlobalPosition) / px;
            v2 -= new Vector3(facingVanilla.X, 0f, facingVanilla.Z) *
                (10f + 40f * ordinal);
            v2.Y -= 10f;
            float num35 = v2.Length();
            float num32 = 6f;
            if (_impAi0 == 1) num32 = 15f;
            if (num35 > 200f && num32 < 9f) num32 = 9f;
            // Vanilla (int)(num32 * 0.75).
            num32 = (int)(num32 * 0.75f);
            if (num35 < 100f && _impAi0 == 1) _impAi0 = 0;
            if (num35 > 10f)
            {
                Vector3 dir = v2.LengthSquared() > 0.0001f ? v2.Normalized() : Vector3.Zero;
                if (num35 < 50f) num32 /= 2f;
                _impVelocityPx = (_impVelocityPx * 20f + dir * num32) / 21f;
            }
            else
            {
                _impVelocityPx *= 0.9f;
            }
        }

        if (_impAi1 > 0)
        {
            _impAi1 += 1 + (VanillaNext(3) == 0 ? 1 : 0);
        }
        if (_impAi1 > 90) _impAi1 = 0;

        if (flag && _impAi0 == 0 && _impAi1 == 0 && target != null)
        {
            _impAi1 = 1;
            FireImpFireball(target, targetCenter);
        }

        _impFrameCounter++;
        if (_impFrameCounter >= 20) _impFrameCounter = 0;
        _impFrame = _impFrameCounter / 5;
        if (_impAi1 > 0 && _impAi1 < 24) _impFrame += 4;
        CurrentSpriteFrame = Mathf.Clamp(_impFrame, 0, 7);

        if (ownerDistPx > 2000f)
        {
            GlobalPosition = ownerCenter;
            _impVelocityPx = Vector3.Zero;
        }
        else
        {
            MoveByVanillaVelocity(_impVelocityPx);
        }
    }

    private void FireImpFireball(Entity target, Vector3 targetCenter)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 origin = GlobalPosition;
        Vector3 dir = targetCenter - origin;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        // Projectile 376: 11 px/update with extraUpdates 1 = 22 px/tick.
        float speedWorld = 11f * 2f * ClassicPxWorld * 60f;
        int tagBonus = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.ReadWhipTagBonusForMinion(target, out _) : 0;
        float kb = 2f + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.MinionKnockbackBonus : 0f);
        var shot = new MagicProjectile
        {
            Name = "ImpMinionShot",
            OwnerPlayer = OwnerPlayer,
            Velocity = dir * speedWorld,
            Damage = Mathf.Max(1, BaseDamage + tagBonus),
            ApplyDamageVariance = true,
            PierceRemaining = 5,
            Knockback = kb,
            BoltColor = new Color(1f, 0.45f, 0.15f),
            Kind = DamageType.Summon,
            LifeSeconds = 300f / 60f,
            CollisionRadius = 0.30f,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "Projectile_376",
            StaticHitCooldownSeconds = 6f / 60f,
            SourceItemId = "Minion_Imp",
            SpriteName = "Projectile_376",
            SpriteFrames = 1,
            SpritePixelWorldSize = ClassicPxWorld,
            SpriteFps = 8f,
            HitBuffId = "OnFire",
            HitBuffSeconds = GD.RandRange(3, 6),
            DieOnTerrain = true,
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        SoundManager.PlayLegacyNamedCue("Item_20", origin);
        RangedShotsFired++;
        LastAiAction = "ImpFireball";
    }

    // ── Optic Staff / Projectiles 387 Retanimini + 388 Spazmamini (AI_066) ──

    private void TickTwinMinion()
    {
        const float px = ClassicPxWorld;
        if (MinionKind == "Spazmamini" && TwinPairId != 0 &&
            !OwnerPlayer.HasActiveTwinPrimary(TwinPairId, this))
        {
            DespawnedByTwinLink = true;
            _classicDespawned = true;
            if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion()) QueueFree();
            return;
        }
        DecrementContactCooldowns();

        if (MinionKind == "Spazmamini" && _twinAi0 == 2)
        {
            // Vanilla extraUpdates=1: two AI/movement updates per tick during the charge.
            _twinAi1++;
            _twinAi1++;
            for (int update = 0; update < 2; update++)
            {
                _twinFrameCounter++;
                if (_twinFrameCounter > 1)
                {
                    _twinFrameCounter = 0;
                    _twinFrame++;
                    if (_twinFrame > 2) _twinFrame = 0;
                }
            }
            _spazmaChargeTicksRemaining--;
            MoveByVanillaVelocity(_twinVelocityPx, 2f);
            TryClassicContactDamage(12, 20f, 10f, 2f);
            if (_twinAi1 > 40 || _spazmaChargeTicksRemaining <= 0)
            {
                _twinAi1 = 1;
                _twinAi0 = 0;
                _spazmaChargeTicksRemaining = 0;
            }
            CurrentSpriteFrame = _twinFrame;
            return;
        }
        _spazmaChargeTicksRemaining = 0;

        Vector3 ownerCenter = ClassicOwnerCenter;
        float ownerDistPx = GlobalPosition.DistanceTo(ownerCenter) / px;
        ApplyClassicSeparation(ref _twinVelocityPx, 40f, 0.05f, includeTwins: true);

        Entity? target = FindNearestClassicHostile(GlobalPosition, 2000f * px, true,
            out float targetDistPx, out Vector3 targetCenter);
        bool flag = target != null;
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;

        float num541 = flag ? 1200f : 800f;
        if (ownerDistPx > num541 && _twinAi0 != 2) _twinAi0 = 1;
        if (ownerDistPx > 2000f)
        {
            GlobalPosition = ownerCenter + Vector3.Up * (60f * px);
            _twinVelocityPx = Vector3.Zero;
        }

        if (flag && _twinAi0 == 0)
        {
            Vector3 toTarget = targetCenter - GlobalPosition;
            float distPx = toTarget.Length() / px;
            Vector3 dir = ToVanilla(toTarget);
            if (dir.LengthSquared() > 0.0001f) dir = dir.Normalized();
            else dir = Vector3.Forward;
            if (distPx > 200f)
            {
                float speed = MinionKind == "Spazmamini" ? 14f : 6f;
                _twinVelocityPx = (_twinVelocityPx * 40f + dir * speed) / 41f;
            }
            else
            {
                _twinVelocityPx = (_twinVelocityPx * 40f + dir * -4f) / 41f;
            }
        }
        else
        {
            Vector3 v2 = ToVanilla(ownerCenter + Vector3.Up * (60f * px) - GlobalPosition) / px;
            bool returning = _twinAi0 == 1;
            float num545 = 6f;
            float num546 = 40f;
            if (returning) num545 = 15f;
            float num547 = v2.Length();
            float playerSpeedPx = OwnerPlayer.Velocity.Length() / px / 60f;
            if (num547 > 200f && num545 < 8f) num545 = 8f;
            if (num545 < playerSpeedPx)
            {
                num546 = 30f;
                num545 = playerSpeedPx;
                if (num547 > 200f)
                {
                    num546 = 20f;
                    num545 += 4f;
                }
                else if (num547 > 100f)
                {
                    num545 += 3f;
                }
            }
            if (returning && num547 > 300f)
            {
                num545 += 6f;
                num546 -= 10f;
            }
            if (num547 < 150f && returning) _twinAi0 = 0;
            if (num547 > 70f)
            {
                Vector3 dir = v2.LengthSquared() > 0.0001f ? v2.Normalized() : Vector3.Zero;
                _twinVelocityPx = (_twinVelocityPx * num546 + dir * num545) / (num546 + 1f);
            }
            else if (_twinVelocityPx.LengthSquared() < 0.0001f)
            {
                _twinVelocityPx = new Vector3(-0.15f, -0.05f, 0f);
            }
            if (_twinVelocityPx.Length() > num545)
                _twinVelocityPx *= 0.95f;
        }

        if (_twinAi1 > 0)
            _twinAi1 += VanillaNext(1, 4);
        if (MinionKind == "Retanimini" && _twinAi1 > 90) _twinAi1 = 0;
        if (MinionKind == "Spazmamini" && _twinAi1 > 40) _twinAi1 = 0;

        if (_twinAi0 == 0 && flag && target != null)
        {
            if (MinionKind == "Retanimini" && _twinAi1 == 0)
            {
                _twinAi1 = 1;
                FireMiniRetinaLaser(targetCenter);
            }
            else if (MinionKind == "Spazmamini" && _twinAi1 == 0 && targetDistPx < 500f)
            {
                _twinAi1 = 1;
                _twinAi0 = 2;
                _spazmaChargeTicksRemaining = 20;
                Vector3 targetVelocity = target is CharacterBody3D body
                    ? body.Velocity : Vector3.Zero;
                Vector3 interceptDir = ComputeInterceptDirection(GlobalPosition, targetCenter,
                    targetVelocity, 8f * 2f * px * 60f);
                Vector3 vanillaDir = ToVanilla(interceptDir);
                if (vanillaDir.LengthSquared() > 0.0001f) vanillaDir = vanillaDir.Normalized();
                else vanillaDir = Vector3.Forward;
                _twinVelocityPx = vanillaDir * 8f;
                DashCount++;
                LastAiAction = "SpazmaCharge";
            }
        }

        _twinFrameCounter++;
        if (_twinFrameCounter > 3)
        {
            _twinFrameCounter = 0;
            _twinFrame++;
            if (_twinFrame > 2) _twinFrame = 0;
        }
        CurrentSpriteFrame = _twinFrame;

        MoveByVanillaVelocity(_twinVelocityPx);
        TryClassicContactDamage(MinionKind == "Retanimini" ? 16 : 12, 20f, 10f, 2f);
    }

    private void FireMiniRetinaLaser(Vector3 targetCenter)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 dir = targetCenter - GlobalPosition;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        int damage = Mathf.Max(1, (int)(BaseDamage * 1.15f));
        var laser = new MiniRetinaLaserProjectile
        {
            Name = "MiniRetinaLaser",
            OwnerPlayer = OwnerPlayer,
            Damage = damage,
            Velocity = dir * (8f * 3f * ClassicPxWorld * 60f),
            LifeTicks = 300,
            CollisionTargetRadius = 0.45f,
        };
        main.AddChild(laser);
        laser.GlobalPosition = GlobalPosition;
        RangedShotsFired++;
        LastAiAction = "RetinaLaser";
    }

    private static Vector3 ComputeInterceptDirection(Vector3 origin, Vector3 targetCenter,
        Vector3 targetVelocity, float speedWorld)
    {
        Vector3 p = targetCenter - origin;
        if (p.LengthSquared() < 0.0001f) return Vector3.Forward;
        if (speedWorld <= 0.001f || targetVelocity.LengthSquared() < 0.0001f)
            return p.Normalized();
        float a = targetVelocity.Dot(targetVelocity) - speedWorld * speedWorld;
        float b = 2f * p.Dot(targetVelocity);
        float c = p.Dot(p);
        float bestT = -1f;
        if (Mathf.Abs(a) < 0.0001f)
        {
            if (Mathf.Abs(b) > 0.0001f)
            {
                float t = -c / b;
                if (t > 0f) bestT = t;
            }
        }
        else
        {
            float disc = b * b - 4f * a * c;
            if (disc >= 0f)
            {
                float sqrt = Mathf.Sqrt(disc);
                float t1 = (-b - sqrt) / (2f * a);
                float t2 = (-b + sqrt) / (2f * a);
                if (t1 > 0f && t2 > 0f) bestT = Mathf.Min(t1, t2);
                else if (t1 > 0f) bestT = t1;
                else if (t2 > 0f) bestT = t2;
            }
        }
        if (bestT <= 0f) return p.Normalized();
        Vector3 aim = p + targetVelocity * bestT;
        return aim.LengthSquared() > 0.0001f ? aim.Normalized() : p.Normalized();
    }
}
