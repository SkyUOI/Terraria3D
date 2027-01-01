using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Swarm Grenade pet (Item 5466 DeadCellsSwarmGrenade, Buff 356
/// DeadCellsSwarmBiter, Projectile 1027):
/// - Item.cs DefaultToVanitypet(1027, 356): damage 0, useStyle 1, useAnimation 20,
///   useTime 20, UseSound Item2, noMelee, buffType 356, shoot 1027; Player.cs
///   44550 ItemCheck_ApplyPetBuffs adds Buff 356 for 3600 ticks.
/// - Projectile 1027 defaults: width/height 26, aiStyle 26, friendly, penetrate -1,
///   netImportant, timeLeft *= 5; 5-frame 38x34 sheet (Projectile_1027).
/// - AI_026 type1027: target X = player.Center.X + -28 * player.direction with a
///   10 px dead zone; pet movement params num185 = 6 px/tick, num184 = 0.2 *
///   1.5 = 0.3 px/tick^2 (0.45 when player speed exceeds max), gravity 0.4
///   px/tick^2 capped at 10. Frames: rising 2, falling 4, stationary 0, else
///   loop 0..3 with frameCounter += max(1, int(|velocity|/2)) advancing above 5.
///   Far (>500 px from owner or >300 px vertically) sets ai0=1; while ai0 != 0
///   motion stops, alpha <255 raises alpha to 255 and emits the 25-Dust 282 ring,
///   and once the player is settled (velocity.Y == 0) and alpha >=100 the pet
///   teleports to the owner's bottom and resets ai0=0. On alpha > 0 reset to 0
///   another 25-Dust 282 ring plays. Vanilla rotation = velocity.Y/10*PI/4*
///   (-spriteDirection).
/// 3D mapping: 2D horizontal X maps to the owner's flattened aim direction
/// (target sits 28 px behind the player); 2D downward Y maps to world -Y, so
/// gravity pulls toward -Y and upward motion is +Y. Voxel ground snaps the
/// 13 px half-height center. The follower is maintained while the Swarm Grenade
/// is carried/equipped (project pet convention, alongside permanent Buff 356);
/// the sheet renders as an authentic fixed-Y HD2D billboard and rotation/tilt
/// is tracked for tests without rotating the billboard.
/// </summary>
public partial class SpecialEquipmentController
{
    public const string DeadCellsSwarmPetItemId = "DeadCellsSwarmGrenade";
    public const string DeadCellsSwarmPetBuffId = "DeadCellsSwarmBiter";
    public const string DeadCellsSwarmPetSpriteAsset = "Projectile_1027";
    public const int DeadCellsSwarmPetTotalFrames = 5;
    public const float DeadCellsSwarmPetPxWorld = 0.5f / 16f;
    public const float DeadCellsSwarmPetHalfHeightPx = 13f;
    public const float DeadCellsSwarmPetOffsetBehindPx = 28f;
    public const float DeadCellsSwarmPetHorizontalDeadZonePx = 10f;
    public const float DeadCellsSwarmPetBaseMaxSpeedPx = 6f;
    public const float DeadCellsSwarmPetBaseAccelPx = 0.2f;
    public const float DeadCellsSwarmPetAccelMultiplier = 1.5f;
    public const float DeadCellsSwarmPetGravityPx = 0.4f;
    public const float DeadCellsSwarmPetMaxFallPx = 10f;
    public const int DeadCellsSwarmPetDustId = 282;
    public const int DeadCellsSwarmPetRingDustCount = 25;

    private Hd2dSprite? _deadCellsSwarmPetSprite;
    private double _deadCellsSwarmTickAccumulator;
    private Vector3 _deadCellsSwarmVelocityPx;
    private int _deadCellsSwarmAi0;
    private int _deadCellsSwarmFrame;
    private int _deadCellsSwarmFrameCounter;
    private int _deadCellsSwarmAlpha;
    private int _deadCellsSwarmFacing = 1;
    private float _deadCellsSwarmTilt;

    public bool DeadCellsSwarmPetVisible => _deadCellsSwarmPetSprite != null &&
        _deadCellsSwarmPetSprite.Visible;
    public string DeadCellsSwarmPetSpriteName => _deadCellsSwarmPetSprite?.SpriteName ?? string.Empty;
    public int DeadCellsSwarmPetFrameCount => _deadCellsSwarmPetSprite?.TotalFrames ??
        DeadCellsSwarmPetTotalFrames;
    public int DeadCellsSwarmPetFrame => _deadCellsSwarmFrame;
    public Vector3 DeadCellsSwarmPetPosition => _deadCellsSwarmPetSprite?.GlobalPosition ?? Vector3.Zero;
    public Vector3 DeadCellsSwarmPetVelocityPx => _deadCellsSwarmVelocityPx;
    public int DeadCellsSwarmPetAi0 => _deadCellsSwarmAi0;
    public int DeadCellsSwarmPetAlpha => _deadCellsSwarmAlpha;
    public int DeadCellsSwarmPetFacing => _deadCellsSwarmFacing;
    public bool DeadCellsSwarmPetGrounded { get; private set; } = true;
    public float DeadCellsSwarmPetTilt => _deadCellsSwarmTilt;
    public int DeadCellsSwarmPetTeleports { get; private set; }
    public int DeadCellsSwarmPetDustBursts { get; private set; }
    public int DeadCellsSwarmPetDustParticles { get; private set; }
    public int DeadCellsSwarmPetTicks { get; private set; }

    // Convenience aliases matching other pet naming used by tests/showcase.
    public bool SwarmGrenadePetVisible => DeadCellsSwarmPetVisible;
    public bool SwarmBiterPetVisible => DeadCellsSwarmPetVisible;
    public string SwarmBiterPetSpriteName => DeadCellsSwarmPetSpriteName;
    public int SwarmBiterPetFrameCount => DeadCellsSwarmPetFrameCount;
    public int SwarmBiterPetFrame => DeadCellsSwarmPetFrame;

    private void SetupDeadCellsSwarmPet()
    {
        _deadCellsSwarmPetSprite = new Hd2dSprite
        {
            Name = "DeadCellsSwarmPet",
            SpriteName = DeadCellsSwarmPetSpriteAsset,
            TotalFrames = DeadCellsSwarmPetTotalFrames,
            SheetColumns = 1,
            SheetRows = DeadCellsSwarmPetTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 0f,
            PixelWorldSize = DeadCellsSwarmPetPxWorld,
            BottomOffsetY = -34f * DeadCellsSwarmPetPxWorld * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_deadCellsSwarmPetSprite);
        _deadCellsSwarmPetSprite.TopLevel = true;
        _deadCellsSwarmPetSprite.SetProcess(false);
    }

    private void UpdateDeadCellsSwarmPet(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        SyncDeadCellsSwarmPetPresence();
        if (dt <= 0f) return;
        _deadCellsSwarmTickAccumulator = Mathf.Min(_deadCellsSwarmTickAccumulator + dt * 60.0, 6.0);
        int ticks = (int)_deadCellsSwarmTickAccumulator;
        _deadCellsSwarmTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
            StepDeadCellsSwarmPetTick();
    }

    public void AdvanceDeadCellsSwarmPetForTest(int ticks)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        SyncDeadCellsSwarmPetPresence();
        for (int i = 0; i < ticks; i++)
            StepDeadCellsSwarmPetTick();
    }

    public void SyncDeadCellsSwarmPetForTest() => SyncDeadCellsSwarmPetPresence();

    private void SyncDeadCellsSwarmPetPresence()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool alive = !Player.IsDead;
        bool hasItem = HasItemOrEquip(Player.Equipment.Pet, DeadCellsSwarmPetItemId) ||
            Player.Inventory.HasItem(DeadCellsSwarmPetItemId, 1);
        bool has = alive && hasItem;

        if (has)
        {
            if (!Player.HasBuff(DeadCellsSwarmPetBuffId))
                Player.ApplyBuff(DeadCellsSwarmPetBuffId, 0f);
        }
        else if (Player.HasBuff(DeadCellsSwarmPetBuffId))
        {
            Player.RemoveBuff(DeadCellsSwarmPetBuffId);
        }

        if (_deadCellsSwarmPetSprite == null) return;
        bool wasVisible = _deadCellsSwarmPetSprite.Visible;
        _deadCellsSwarmPetSprite.Visible = has;
        if (has && !wasVisible)
            ResetDeadCellsSwarmPetNearPlayer();
        else if (!has && wasVisible)
            ResetDeadCellsSwarmPetState();
    }

    private void ResetDeadCellsSwarmPetState()
    {
        _deadCellsSwarmVelocityPx = Vector3.Zero;
        _deadCellsSwarmAi0 = 0;
        _deadCellsSwarmFrame = 0;
        _deadCellsSwarmFrameCounter = 0;
        _deadCellsSwarmAlpha = 0;
        _deadCellsSwarmFacing = 1;
        _deadCellsSwarmTilt = 0f;
        DeadCellsSwarmPetGrounded = true;
        _deadCellsSwarmPetSprite?.ShowFrame(0);
    }

    private void ResetDeadCellsSwarmPetNearPlayer()
    {
        ResetDeadCellsSwarmPetState();
        if (_deadCellsSwarmPetSprite == null || Player == null) return;
        Vector3 pos = Player.GlobalPosition + new Vector3(0.8f, 0.45f, 0.35f);
        if (TryGetDeadCellsSwarmGroundCenter(pos.X, pos.Z,
                Player.GlobalPosition.Y + 2.5f, out float centerY))
        {
            pos.Y = centerY;
            DeadCellsSwarmPetGrounded = true;
        }
        else
        {
            pos.Y = Player.GlobalPosition.Y + DeadCellsSwarmPetHalfHeightPx * DeadCellsSwarmPetPxWorld;
            DeadCellsSwarmPetGrounded = false;
        }
        _deadCellsSwarmPetSprite.GlobalPosition = pos;
        _deadCellsSwarmPetSprite.ShowFrame(0);
    }

    private bool TryGetDeadCellsSwarmGroundCenter(float x, float z, float probeTopY,
        out float centerY)
    {
        centerY = 0f;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(new Vector3(x, probeTopY, z));
        int cx = Mathf.FloorToInt(local.X);
        int cz = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int cy = startY; cy >= startY - 60; cy--)
        {
            int model = (int)tool.GetVoxel(new Vector3I(cx, cy, cz));
            if (!Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model) ||
                Blocks.IsPlatformModel(model))
                continue;
            Vector3 topWorld = main.Terrain.ToGlobal(new Vector3(local.X, cy + 1f, local.Z));
            centerY = topWorld.Y + DeadCellsSwarmPetHalfHeightPx * DeadCellsSwarmPetPxWorld;
            return true;
        }
        return false;
    }

    private void StepDeadCellsSwarmPetTick()
    {
        if (_deadCellsSwarmPetSprite == null || Player == null ||
            !GodotObject.IsInstanceValid(Player)) return;
        if (!_deadCellsSwarmPetSprite.Visible) return;
        DeadCellsSwarmPetTicks++;
        const float px = DeadCellsSwarmPetPxWorld;
        Vector3 ownerCenter = Player.GlobalPosition + Vector3.Up * 0.95f;
        Vector3 facing = Player.AimDirection;
        facing.Y = 0f;
        if (facing.LengthSquared() < 1e-5f) facing = Vector3.Forward;
        facing = facing.Normalized();
        Vector3 rightAxis = facing.Cross(Vector3.Up);
        if (rightAxis.LengthSquared() < 1e-5f) rightAxis = Vector3.Right;
        rightAxis = rightAxis.Normalized();

        Vector3 current = _deadCellsSwarmPetSprite.GlobalPosition;
        Vector3 deltaOwner = current - ownerCenter;
        float distPx = deltaOwner.Length() / px;
        if (distPx > 2000f)
        {
            _deadCellsSwarmPetSprite.GlobalPosition = ownerCenter;
            _deadCellsSwarmVelocityPx = Vector3.Zero;
            current = ownerCenter;
            deltaOwner = Vector3.Zero;
            distPx = 0f;
        }
        else if (_deadCellsSwarmAi0 == 0)
        {
            float horizPx = new Vector2(deltaOwner.X, deltaOwner.Z).Length() / px;
            float vertPx = Mathf.Abs(deltaOwner.Y) / px;
            if (horizPx > 500f || vertPx > 300f)
                _deadCellsSwarmAi0 = 1;
        }

        // Far/teleport state (Projectile.cs 51763-51798).
        if (_deadCellsSwarmAi0 != 0)
        {
            bool playerSettled = Mathf.Abs(Player.Velocity.Y) < 0.05f;
            if (playerSettled && _deadCellsSwarmAlpha >= 100)
            {
                Vector3 teleport = Player.GlobalPosition +
                    Vector3.Up * (DeadCellsSwarmPetHalfHeightPx * px);
                _deadCellsSwarmPetSprite.GlobalPosition = teleport;
                _deadCellsSwarmVelocityPx = Vector3.Zero;
                _deadCellsSwarmAi0 = 0;
                _deadCellsSwarmAlpha = 0;
                _deadCellsSwarmFrame = 0;
                _deadCellsSwarmFrameCounter = 0;
                DeadCellsSwarmPetTeleports++;
                SpawnDeadCellsSwarmRingDust(teleport);
                DeadCellsSwarmPetGrounded = true;
                _deadCellsSwarmPetSprite.ShowFrame(0);
                return;
            }
            _deadCellsSwarmVelocityPx = Vector3.Zero;
            if (_deadCellsSwarmAlpha < 255)
            {
                _deadCellsSwarmAlpha = 255;
                SpawnDeadCellsSwarmRingDust(current);
            }
            _deadCellsSwarmAlpha = Mathf.Min(255, _deadCellsSwarmAlpha + 5);
            _deadCellsSwarmFrame = 0;
            _deadCellsSwarmPetSprite.ShowFrame(0);
            return;
        }

        // alpha > 0 reset + ring (AI_026 type 1027 frame branch).
        if (_deadCellsSwarmAlpha > 0)
        {
            _deadCellsSwarmAlpha = 0;
            SpawnDeadCellsSwarmRingDust(current);
        }

        // Target sits 28 px behind the player along -facing.
        Vector3 targetFlat = Player.GlobalPosition - facing *
            (DeadCellsSwarmPetOffsetBehindPx * px);
        Vector3 flatDelta = new(targetFlat.X - current.X, 0f, targetFlat.Z - current.Z);
        float flatDeltaPx = flatDelta.Length() / px;
        float playerSpeedPx = (Mathf.Abs(Player.Velocity.X) + Mathf.Abs(Player.Velocity.Y) +
            Mathf.Abs(Player.Velocity.Z)) / (px * 60f);
        float maxSpeed = DeadCellsSwarmPetBaseMaxSpeedPx;
        float accel = DeadCellsSwarmPetBaseAccelPx;
        if (maxSpeed < playerSpeedPx)
        {
            maxSpeed = playerSpeedPx;
            accel = 0.3f;
        }
        accel *= DeadCellsSwarmPetAccelMultiplier;

        Vector3 hVel = new(_deadCellsSwarmVelocityPx.X, 0f, _deadCellsSwarmVelocityPx.Z);
        if (flatDeltaPx > DeadCellsSwarmPetHorizontalDeadZonePx)
        {
            Vector3 dir = flatDelta / flatDelta.Length();
            float along = hVel.Dot(dir);
            hVel += dir * (along < 3.5f ? accel : accel * 0.25f);
            if (hVel.Length() > maxSpeed)
                hVel = hVel.Normalized() * maxSpeed;
        }
        else
        {
            hVel *= 0.9f;
            if (hVel.Length() <= accel) hVel = Vector3.Zero;
        }
        _deadCellsSwarmVelocityPx.X = hVel.X;
        _deadCellsSwarmVelocityPx.Z = hVel.Z;

        // Facing/tilt/frame use pre-gravity vertical velocity, matching AI_026.
        float preGravityVy = _deadCellsSwarmVelocityPx.Y;
        float speedPx = _deadCellsSwarmVelocityPx.Length();
        bool movedHorizontally = hVel.Length() > 0.01f;
        if (movedHorizontally)
        {
            float side = hVel.Dot(rightAxis);
            _deadCellsSwarmFacing = side < -0.001f ? -1 : 1;
        }
        else
        {
            float side = (Player.GlobalPosition - current).Dot(rightAxis);
            _deadCellsSwarmFacing = side < -0.001f ? -1 : 1;
        }
        if (preGravityVy > 0f)
        {
            _deadCellsSwarmFrame = 2;
        }
        else if (preGravityVy < 0f)
        {
            _deadCellsSwarmFrame = 4;
        }
        else if (!movedHorizontally)
        {
            _deadCellsSwarmFrame = 0;
            _deadCellsSwarmFrameCounter = 0;
        }
        else
        {
            float num202 = speedPx / 2f;
            _deadCellsSwarmFrameCounter += Math.Max(1, (int)num202);
            if (_deadCellsSwarmFrameCounter > 5)
            {
                _deadCellsSwarmFrame++;
                _deadCellsSwarmFrameCounter = 0;
            }
            if (_deadCellsSwarmFrame < 0 || _deadCellsSwarmFrame > 3)
                _deadCellsSwarmFrame = 0;
        }
        _deadCellsSwarmTilt = 0f;
        if (preGravityVy != 0f)
        {
            // Vanilla 2D velocity.Y = -worldVy; rotation = velY/10*PI/4*(-facing).
            _deadCellsSwarmTilt = (-preGravityVy) / 10f * (Mathf.Pi / 4f) *
                (-_deadCellsSwarmFacing);
        }

        // Gravity before movement (AI_026 branch adds at end, HandleMovement moves after).
        _deadCellsSwarmVelocityPx.Y -= DeadCellsSwarmPetGravityPx;
        if (_deadCellsSwarmVelocityPx.Y < -DeadCellsSwarmPetMaxFallPx)
            _deadCellsSwarmVelocityPx.Y = -DeadCellsSwarmPetMaxFallPx;

        Vector3 next = current + _deadCellsSwarmVelocityPx * px;
        bool grounded = false;
        if (TryGetDeadCellsSwarmGroundCenter(next.X, next.Z,
                Mathf.Max(current.Y, next.Y) + 1.0f, out float groundCenterY))
        {
            if (next.Y <= groundCenterY + 0.02f && groundCenterY - next.Y <= 1.0f)
            {
                if (_deadCellsSwarmVelocityPx.Y <= 0f)
                {
                    next.Y = groundCenterY;
                    _deadCellsSwarmVelocityPx.Y = 0f;
                    grounded = true;
                }
            }
        }
        _deadCellsSwarmPetSprite.GlobalPosition = next;
        DeadCellsSwarmPetGrounded = grounded;
        _deadCellsSwarmPetSprite.ShowFrame(Mathf.Clamp(_deadCellsSwarmFrame, 0, 4));
    }

    private void SpawnDeadCellsSwarmRingDust(Vector3 position)
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        VanillaDustBurst.Spawn(main, position, DeadCellsSwarmPetDustId,
            DeadCellsSwarmPetRingDustCount, 2.0f, 1.0f, 0.5f, 1.15f,
            "deadcells_swarm_pet_dust", noGravity: true);
        DeadCellsSwarmPetDustBursts++;
        DeadCellsSwarmPetDustParticles += DeadCellsSwarmPetRingDustCount;
    }
}
