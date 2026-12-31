using System;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Item 5654 Friendly Rainbow Boulder pet (Buff 382, Projectile 1090):
/// - 34x36 single-frame Projectile_1090 sprite at vanilla scale 0.5 -> 0.03125 world
///   units per source pixel.
/// - Vanilla Projectile AI_067 rolls/bounces on terrain behind the owner (15 +
///   player.width/2 px behind), accelerates at 0.5 px/tick² up to 4 px/tick, drags
///   horizontally by 0.9/tick within 50 px, hops upward at 5.1 px/tick on a fast
///   impact and selects a 5.1/7.1/9.1/10.1/11.1 px/tick step-up jump tier from
///   wall height when an obstacle sets flag19, and teleports past 2000 px.
/// - 3D mapping: horizontal XZ steering toward the ground point behind the player,
///   vertical gravity/collision via VoxelTool raycasts (32 px = 0.5 world-unit radius),
///   ground derived from hit-voxel cell tops, wall-height hop tiers, signed
///   player-right-axis rolling rotation and 62.5u (2000 px) snap.
///   While active it applies permanent Buff 382 (Buff_382.png).
/// </summary>
public partial class RainbowBoulderPetCompanion : Node3D
{
    public const string ItemId = "RainbowBoulderPet";
    public const string BuffId = "RainbowBoulderPet";
    public const int VanillaProjectileId = 1090;
    public const string SpriteName = "Projectile_1090";
    public const float PixelWorldSize = 0.03125f;
    /// <summary>1 px/tick expressed in world units/sec (16 px = 0.5 world units).</summary>
    public const float PxTickToWorld = PixelWorldSize * 60f;
    /// <summary>Vanilla type 1090 target is 15 + player.width/2 = 25 px behind.</summary>
    public const float FollowDistancePx = 25f;
    public const float FollowDistance = FollowDistancePx * PixelWorldSize;
    public const float SnapDistance = 62.5f; // 2000 px
    public const float BodyRadius = 0.5f; // 32 px width/height * scale 0.5 -> 16px radius
    public const float AccelerationPxTick2 = 0.5f;
    public const float MaxHorizontalSpeedPxTick = 4f;
    public const float NearTargetPx = 50f;
    public const float GravityPxTick2 = 0.4f;
    public const float JumpSpeedPxTick = 5.1f;
    public const float FastImpactPxTick = 5f;
    /// <summary>AI_067 near-target drag zeroes |velocity.X| below 0.1 px/tick.</summary>
    public const float StopSpeedPxTick = 0.1f;
    /// <summary>AI_067 vertical target jump only applies when target is >=48 px above.</summary>
    public const float VerticalTargetJumpMinPx = 48f;
    /// <summary>AI_067 AngleLerp(rotation, 0, 0.1) when speed <=0.3 px/tick.</summary>
    public const float SlowRotationDampPxTick = 0.3f;

    public Player? OwnerPlayer { get; set; }
    public bool CompanionVisible => _sprite != null && _sprite.Visible;
    public string CompanionSpriteName => _sprite?.SpriteName ?? string.Empty;
    public int CompanionFrameCount => _sprite?.TotalFrames ?? 1;
    public bool HasPetItem { get; private set; }
    public int SnapCount { get; private set; }
    public int BounceCount { get; private set; }
    public int TerrainWallHits { get; private set; }
    public bool Grounded { get; private set; }
    public Vector3 Velocity { get; set; }
    public float SpinRadians { get; private set; }
    public int SpinDirection { get; private set; } = 1;
    public float LastWallJumpPx { get; private set; } = JumpSpeedPxTick;
    public float LastLaunchSpeedPx { get; private set; } = JumpSpeedPxTick;
    /// <summary>Vanilla Projectile.GetPettingInfo default 36 px offset, isPetSmall=false for type 1090.</summary>
    public PlayerPettingInfo GetPettingInfo(Player player)
    {
        Vector3 horizontal = player.GlobalPosition - GlobalPosition;
        horizontal.Y = 0f;
        int side = GlobalPosition.X > player.GlobalPosition.X ? 1 : -1;
        Vector3 dir = horizontal.LengthSquared() > 0.0001f
            ? horizontal.Normalized()
            : new Vector3(-side, 0f, 0f);
        return PlayerPettingInfo.ForProjectile(this, ItemId, VanillaProjectileId,
            dir * (36f * PixelWorldSize), isPetSmall: false);
    }

    private bool _targetOverrideActive;
    private Vector3 _targetOverride;
    /// <summary>Deterministic test override for the AI_067 follow target.</summary>
    public void SetTargetOverrideForTest(Vector3 target)
    {
        _targetOverride = target;
        _targetOverrideActive = true;
    }
    public void ClearTargetOverrideForTest() => _targetOverrideActive = false;

    private Hd2dSprite? _sprite;

    public override void _Ready()
    {
        TopLevel = true;
        _sprite = new Hd2dSprite
        {
            Name = "RainbowBoulderPetSprite",
            SpriteName = SpriteName,
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 1,
            AnimationFps = 1f,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -36f * PixelWorldSize * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_sprite);
        _sprite.SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || _sprite == null) return;
        Advance((float)delta);
    }

    /// <summary>Deterministic test hook: advance companion visibility and AI_067 physics.</summary>
    public void AdvanceForTest(float delta) => Advance(delta);

    private void Advance(float delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || _sprite == null) return;
        bool hasPet = HasEquippedOrCarriedPet(OwnerPlayer);
        HasPetItem = hasPet;
        _sprite.Visible = hasPet;
        SyncPetBuff(OwnerPlayer, hasPet);
        if (!hasPet)
        {
            Velocity = Vector3.Zero;
            Grounded = false;
            SpinRadians = 0f;
            return;
        }

        var main = OwnerPlayer.MainScene ?? GetTree()?.CurrentScene as Main;
        Vector3 target = _targetOverrideActive ? _targetOverride : ComputeFollowTarget(OwnerPlayer, main);
        if (GlobalPosition.DistanceTo(target) >= SnapDistance)
        {
            GlobalPosition = target;
            Velocity = Vector3.Zero;
            Grounded = true;
            SnapCount++;
            return;
        }

        float remaining = Mathf.Max(0f, delta);
        if (remaining <= 0f) return;
        // Substeps at the 60 Hz tick rate prevent falling through voxel terrain on
        // large frame deltas (vanilla AI_067/Projectile physics are per-tick).
        while (remaining > 0.00001f)
        {
            float step = Mathf.Min(remaining, 1f / 60f);
            StepPhysics(main, target, step);
            remaining -= step;
        }
    }

    private void StepPhysics(Main? main, Vector3 target, float dt)
    {
        float accel = AccelerationPxTick2 * PixelWorldSize * 3600f;
        float maxSpeed = MaxHorizontalSpeedPxTick * PxTickToWorld;

        // Vanilla AI_067 flag10/num56: petting this projectile zeroes num57 so it
        // takes the near-target horizontal drag/rotation branch and disables flag21.
        bool pettingSelf = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            OwnerPlayer.IsPettingRainbowBoulderPet(this);
        // Horizontal steering toward the point behind the player.
        Vector3 toTarget = new(target.X - GlobalPosition.X, 0f, target.Z - GlobalPosition.Z);
        float distance = toTarget.Length();
        Vector3 steerDir = distance > 0.001f ? toTarget / distance : Vector3.Zero;
        Vector3 horizontal = new(Velocity.X, 0f, Velocity.Z);
        if (!pettingSelf && distance > NearTargetPx * PixelWorldSize)
        {
            Vector3 dir = steerDir;
            horizontal += dir * accel * dt;
            float along = horizontal.Dot(dir);
            if (along > maxSpeed)
                horizontal -= dir * (along - maxSpeed);
            else if (along < -maxSpeed)
                horizontal -= dir * (along + maxSpeed);
        }
        else
        {
            horizontal *= Mathf.Pow(0.9f, dt * 60f);
            if (horizontal.Length() / PxTickToWorld <= StopSpeedPxTick)
                horizontal = Vector3.Zero;
        }

        // Gravity (vanilla projectile gravity ~0.4 px/tick²).
        float verticalVelocity = Velocity.Y - GravityPxTick2 * PixelWorldSize * 3600f * dt;
        // Vanilla sets AI_067 flag19 when the post-acceleration velocity exceeds
        // 5 px/tick (for type 1090) before collision/step-up: fast landings bounce
        // at 5.1 px/tick and fast horizontal chases enter the jump tiers.
        float currentSpeedPx = new Vector3(horizontal.X, verticalVelocity, horizontal.Z).Length() / PxTickToWorld;
        bool fastVelocity = currentSpeedPx > FastImpactPxTick;

        // Horizontal move with solid wall detection (AI_067 flag19 hop on obstacle).
        Vector3 horizontalStep = horizontal * dt;
        float horizontalDistance = horizontalStep.Length();
        bool hitWall = false;
        Vector3I wallHitCell = default;
        using (var tool = main?.Terrain?.GetVoxelTool())
        {
            if (tool != null && horizontalDistance > 0.0001f)
            {
                Vector3 dir = horizontalStep / horizontalDistance;
                // Sample lower/center/upper body heights so a pet hopping at its
                // 5.1 px/tick floor-hop apex still collides with full-height walls.
                float offset = BodyRadius - 0.05f;
                ReadOnlySpan<float> heightOffsets = [0f, offset, -offset];
                foreach (float heightOffset in heightOffsets)
                {
                    using var hit = tool.Raycast(
                        GlobalPosition + Vector3.Up * heightOffset, dir, horizontalDistance + BodyRadius);
                    if (hit == null) continue;
                    Vector3 normal = hit.Normal.LengthSquared() > 0.0001f
                        ? hit.Normal.Normalized() : -dir;
                    if (Mathf.Abs(normal.Y) >= 0.5f) continue;
                    hitWall = true;
                    wallHitCell = hit.Position;
                    TerrainWallHits++;
                    horizontal = Vector3.Zero;
                    break;
                }
            }
        }
        if (!hitWall)
            GlobalPosition += new Vector3(horizontal.X, 0f, horizontal.Z) * dt;

        // Vertical move and voxel ground collision. Ground height is derived from the
        // hit voxel cell top rather than VoxelRaycastResult.Distance because the Voxel
        // addon's world-distance conversion scales by terrain_scale^2 instead of scale.
        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y + verticalVelocity * dt, GlobalPosition.Z);
        bool landed = false;
        float groundTopY = 0f;
        Vector3I groundHitCell = default;
        using (var groundTool = main?.Terrain?.GetVoxelTool())
        {
            if (groundTool != null)
            {
                Vector3 castOrigin = GlobalPosition + Vector3.Up * (BodyRadius + 0.1f);
                using var hit = groundTool.Raycast(castOrigin, Vector3.Down, BodyRadius + 1.1f);
                if (hit != null && main?.Terrain != null)
                {
                    groundHitCell = hit.Position;
                    groundTopY = main.Terrain.ToGlobal(new Vector3(
                        groundHitCell.X + 0.5f, groundHitCell.Y + 1f, groundHitCell.Z + 0.5f)).Y;
                    if (GlobalPosition.Y <= groundTopY + BodyRadius + 0.02f)
                    {
                        GlobalPosition = new Vector3(GlobalPosition.X, groundTopY + BodyRadius, GlobalPosition.Z);
                        landed = true;
                    }
                }
            }
        }

        if (landed)
        {
            // Vanilla AI_067 flag21 gates the ahead-column scan:
            // |target.X - Center.X| >= 64 px or (target >= 48 px above && dx >= 8 px).
            float targetHorizPx = distance / PixelWorldSize;
            float targetAbovePx = (target.Y - GlobalPosition.Y) / PixelWorldSize;
            bool flag21 = !pettingSelf && (targetHorizPx >= 64f ||
                (targetAbovePx >= VerticalTargetJumpMinPx && targetHorizPx >= 8f));
            bool aheadObstacle = false;
            float aheadJumpPx = JumpSpeedPxTick;
            if (!hitWall && flag21 && distance > NearTargetPx * PixelWorldSize)
            {
                aheadObstacle = TryEvaluateThreeColumnAhead(
                    main, steerDir, horizontal, groundHitCell, out aheadJumpPx);
            }
            // Vanilla AI_067: flag19 (fast velocity > 5 px/tick, obstacle, or the
            // 3-row top/body/floor ahead scan) launches the grounded pet upward.
            bool launch = fastVelocity || hitWall || aheadObstacle;
            if (launch)
            {
                float jumpPx = JumpSpeedPxTick;
                if (hitWall)
                {
                    if (TryComputeThreeColumnJumpPx(
                        main, steerDir, horizontal, groundHitCell, wallHitCell, out float wallJumpPx))
                        jumpPx = wallJumpPx;
                }
                else if (aheadObstacle)
                {
                    jumpPx = aheadJumpPx;
                }
                // Vanilla AI_067 override: when the target is far above the pet,
                // replace the jump speed with the 6..16 px/tick vertical table.
                if (targetAbovePx > VerticalTargetJumpMinPx)
                    jumpPx = ComputeVerticalTargetJumpSpeedPx(targetAbovePx);
                LastLaunchSpeedPx = jumpPx;
                if (hitWall) LastWallJumpPx = jumpPx;
                Velocity = new Vector3(horizontal.X, jumpPx * PxTickToWorld, horizontal.Z);
                Grounded = false;
                BounceCount++;
            }
            else
            {
                Velocity = new Vector3(horizontal.X, 0f, horizontal.Z);
                Grounded = true;
            }
        }
        else
        {
            Velocity = new Vector3(horizontal.X, verticalVelocity, horizontal.Z);
            Grounded = false;
        }

        // Rolling spin from horizontal velocity projected on the player's right axis
        // (AI_067 rotation += velocity.X / 16 * 0.5; sign follows movement direction).
        Vector3 flatVelocity = new(Velocity.X, 0f, Velocity.Z);
        float rollSpeed = flatVelocity.Length();
        if (rollSpeed > 0.0001f)
        {
            Vector3 cameraRight = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
                ? OwnerPlayer.GlobalBasis.X : Vector3.Right;
            float signedSpeed = flatVelocity.Dot(cameraRight);
            if (Mathf.Abs(signedSpeed) > 0.0001f)
            {
                SpinDirection = signedSpeed > 0f ? 1 : -1;
                SpinRadians += signedSpeed / BodyRadius * dt;
            }
            else
            {
                SpinRadians += rollSpeed / BodyRadius * dt;
            }
            if (_sprite != null)
                _sprite.Rotation = new Vector3(0f, 0f, SpinRadians);
        }
        // Vanilla AI_067 near-target rotation settle:
        // WrapAngle(rotation).AngleLerp(0f, 0.1f) while velocity.Length() <= 0.3.
        float postSpeedPx = Velocity.Length() / PxTickToWorld;
        if (postSpeedPx <= SlowRotationDampPxTick)
        {
            float weight = 1f - Mathf.Pow(0.9f, dt * 60f);
            SpinRadians = Mathf.LerpAngle(SpinRadians, 0f, weight);
            if (_sprite != null)
                _sprite.Rotation = new Vector3(0f, 0f, SpinRadians);
        }
    }

    /// <summary>
    /// Vanilla AI_067 vertical target jump table: when vector.Y - Center.Y < -48 px,
    /// num67 = |target.Y - Center.Y| selects 6/7/8/9/10/11/12/13/14/15/16 px/tick.
    /// </summary>
    public static float ComputeVerticalTargetJumpSpeedPx(float targetAbovePx)
    {
        if (targetAbovePx <= VerticalTargetJumpMinPx) return JumpSpeedPxTick;
        if (targetAbovePx < 60f) return 6f;
        if (targetAbovePx < 80f) return 7f;
        if (targetAbovePx < 100f) return 8f;
        if (targetAbovePx < 120f) return 9f;
        if (targetAbovePx < 140f) return 10f;
        if (targetAbovePx < 160f) return 11f;
        if (targetAbovePx < 190f) return 12f;
        if (targetAbovePx < 210f) return 13f;
        if (targetAbovePx < 270f) return 14f;
        if (targetAbovePx < 310f) return 15f;
        return 16f;
    }

    /// <summary>
    /// Vanilla AI_067 three-column feet check + exact tile offsets around the body
    /// center (Projectile.cs 43530-43615): requires a solid support tile under one of
    /// the left/center/right feet columns, then inspects the ahead column at
    /// centerTileY-1/-2/-4/-5 to choose 5.1/7.1/9.1/10.1/11.1 px/tick.
    /// Returns false when no ahead obstacle/column applies.
    /// </summary>
    /// <summary>
    /// Vanilla AI_067 flag19 ahead-column scan: center tile + direction + (int)velocity.X,
    /// rows from top (F+2) through body (F+1) to floor (F). On flat ground the floor
    /// tile ahead keeps flag19 set so the pet hops at 5.1 px/tick while chasing far targets.
    /// </summary>
    private bool TryEvaluateThreeColumnAhead(
        Main? main, Vector3 steerDirection, Vector3 horizontalVelocity, Vector3I groundCell, out float jumpPx)
    {
        jumpPx = JumpSpeedPxTick;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 localCenter = main.Terrain.ToLocal(GlobalPosition);
        int centerX = Mathf.FloorToInt(localCenter.X);
        int centerZ = Mathf.FloorToInt(localCenter.Z);
        Vector3 flatDir = new(steerDirection.X, 0f, steerDirection.Z);
        if (flatDir.LengthSquared() < 0.0001f)
            flatDir = new Vector3(Velocity.X, 0f, Velocity.Z);
        bool alongX = Mathf.Abs(flatDir.X) >= Mathf.Abs(flatDir.Z);
        int dirX = alongX ? Math.Sign(flatDir.X) : 0;
        int dirZ = alongX ? 0 : Math.Sign(flatDir.Z);
        if (dirX == 0 && dirZ == 0) return false;

        bool anySupport = false;
        int lateralX = alongX ? 0 : 1;
        int lateralZ = alongX ? 1 : 0;
        for (int offset = -1; offset <= 1; offset++)
        {
            if (tool.GetVoxel(new Vector3I(
                centerX + lateralX * offset, groundCell.Y, centerZ + lateralZ * offset)) != 0)
            {
                anySupport = true;
                break;
            }
        }
        if (!anySupport) return false;

        float velocityAlong = alongX
            ? horizontalVelocity.X * dirX
            : horizontalVelocity.Z * dirZ;
        int velocityTiles = (int)(velocityAlong / PxTickToWorld);
        int aheadOffset = 1 + velocityTiles;
        int aheadX = centerX + dirX * aheadOffset;
        int aheadZ = centerZ + dirZ * aheadOffset;
        bool solid = false;
        for (int row = 0; row <= 2; row++)
        {
            if (tool.GetVoxel(new Vector3I(aheadX, groundCell.Y + row, aheadZ)) != 0)
            {
                solid = true;
                break;
            }
        }
        if (!solid) return false;
        jumpPx = ComputeThreeColumnJumpSpeed(tool, aheadX, aheadZ, groundCell.Y);
        return true;
    }

    private bool TryComputeThreeColumnJumpPx(
        Main? main, Vector3 steerDirection, Vector3 horizontalVelocity, Vector3I groundCell, Vector3I? wallCell, out float jumpPx)
    {
        jumpPx = JumpSpeedPxTick;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        Vector3 localCenter = main.Terrain.ToLocal(GlobalPosition);
        int centerX = Mathf.FloorToInt(localCenter.X);
        int centerZ = Mathf.FloorToInt(localCenter.Z);
        Vector3 flatDir = new(steerDirection.X, 0f, steerDirection.Z);
        if (flatDir.LengthSquared() < 0.0001f)
            flatDir = new Vector3(Velocity.X, 0f, Velocity.Z);
        bool alongX = Mathf.Abs(flatDir.X) >= Mathf.Abs(flatDir.Z);
        int lateralX = alongX ? 0 : 1;
        int lateralZ = alongX ? 1 : 0;

        bool anySupport = false;
        for (int offset = -1; offset <= 1; offset++)
        {
            var supportCell = new Vector3I(
                centerX + lateralX * offset, groundCell.Y, centerZ + lateralZ * offset);
            if (tool.GetVoxel(supportCell) != 0)
            {
                anySupport = true;
                break;
            }
        }
        if (!anySupport) return false;

        int aheadX;
        int aheadZ;
        if (wallCell.HasValue)
        {
            aheadX = wallCell.Value.X;
            aheadZ = wallCell.Value.Z;
        }
        else
        {
            int dirX = alongX ? Math.Sign(flatDir.X) : 0;
            int dirZ = alongX ? 0 : Math.Sign(flatDir.Z);
            if (dirX == 0 && dirZ == 0) return false;
            float velocityAlong = alongX
                ? horizontalVelocity.X * Math.Sign(flatDir.X)
                : horizontalVelocity.Z * Math.Sign(flatDir.Z);
            int velocityTiles = (int)(velocityAlong / PxTickToWorld);
            int aheadOffset = 1 + velocityTiles;
            aheadX = centerX + dirX * aheadOffset;
            aheadZ = centerZ + dirZ * aheadOffset;
            // Ignore flat floor beneath the feet; only a body-height obstacle is a wall.
            if (tool.GetVoxel(new Vector3I(aheadX, groundCell.Y + 2, aheadZ)) == 0 &&
                tool.GetVoxel(new Vector3I(aheadX, groundCell.Y + 3, aheadZ)) == 0)
                return false;
        }
        jumpPx = ComputeThreeColumnJumpSpeed(tool, aheadX, aheadZ, groundCell.Y);
        return true;
    }

    private static float ComputeThreeColumnJumpSpeed(VoxelTool tool, int aheadX, int aheadZ, int groundY)
    {
        bool solidCenterMinus1 = tool.GetVoxel(new Vector3I(aheadX, groundY + 2, aheadZ)) != 0;
        bool solidCenterMinus2 = tool.GetVoxel(new Vector3I(aheadX, groundY + 3, aheadZ)) != 0;
        if (!solidCenterMinus1 && !solidCenterMinus2) return 5.1f;
        if (!solidCenterMinus2) return 7.1f;
        if (tool.GetVoxel(new Vector3I(aheadX, groundY + 6, aheadZ)) != 0) return 11.1f;
        if (tool.GetVoxel(new Vector3I(aheadX, groundY + 5, aheadZ)) != 0) return 10.1f;
        return 9.1f;
    }

    /// <summary>Deterministic test hook: evaluate the exact AI_067 tile-offset formula.</summary>
    public float ComputeThreeColumnJumpSpeedAtForTest(Vector3I aheadCell, Vector3I groundCell)
    {
        if (OwnerPlayer?.MainScene?.Terrain == null) return JumpSpeedPxTick;
        using var tool = OwnerPlayer.MainScene.Terrain.GetVoxelTool();
        if (tool == null) return JumpSpeedPxTick;
        return ComputeThreeColumnJumpSpeed(tool, aheadCell.X, aheadCell.Z, groundCell.Y);
    }

    private static Vector3 ComputeFollowTarget(Player player, Main? main)
    {
        Vector3 forward = player.LastMoveDirection;
        if (forward.LengthSquared() < 0.0001f)
        {
            forward = player.AimDirection;
            forward.Y = 0f;
        }
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 flatTarget = player.GlobalPosition - forward * FollowDistance;
        // Vanilla AI_067 vector starts at player.Center (no ground raycast): vertical
        // target distance then feeds the 6..16 px/tick jump tier table.
        return new Vector3(flatTarget.X, player.GlobalPosition.Y, flatTarget.Z);
    }

    private static bool HasEquippedOrCarriedPet(Player player)
    {
        var equipped = player.Equipment.Pet;
        if (!equipped.IsEmpty && equipped.ItemId == ItemId) return true;
        return player.Inventory.HasItem(ItemId, 1);
    }

    private static void SyncPetBuff(Player player, bool hasPet)
    {
        if (!BuffRegistry.Exists(BuffId)) return;
        if (hasPet)
        {
            if (!player.HasBuff(BuffId)) player.ApplyBuff(BuffId, 0f);
        }
        else if (player.HasBuff(BuffId))
        {
            player.RemoveBuff(BuffId);
        }
    }
}
