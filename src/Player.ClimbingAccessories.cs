using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 climbing/wall-slide accessories:
/// - spikedBoots: ClimbingClaws (953) +1, ShoeSpikes (975) +1,
///   TigerClimbingGear (976) +2, FrogWebbing (3996) +2, FrogGear (3995) +2,
///   MasterNinjaGear (984) = 2.
/// - FrogWebbing/FrogGear also grant autoJump, jumpSpeedBoost +1.6 and extraFall +10
///   (FrogGear accFlipper is already covered by Player.HasFlipperSwim).
/// - WallslideMovement 3D mapping: two lower-body voxel probes beside the capsule in
///   cardinal horizontal directions. With spikedBoots >= 1 and pressing toward the wall
///   while falling > 0.5 px/tick, slide at 0.5 px/tick (4 px/tick holding down).
///   With spikedBoots >= 2, cancel gravity (cling) or fast-drop at 4 px/tick holding down.
///   Wall sliding resets fallStart; wall jump pushes 3 px/tick away and refreshes doubles.
/// </summary>
public partial class Player
{
    public const float WallSlideSlowPxPerTick = 0.5f;
    public const float WallSlideFastPxPerTick = 4f;
    public const float WallJumpPushPxPerTick = 3f;
    public const float FrogClimbJumpSpeedBoostPx = 1.6f;
    public const int FrogClimbExtraFallBlocks = 10;

    private static readonly Vector3[] WallProbeDirections =
    [
        Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back,
    ];

    private bool _wallSliding;
    private Vector3 _wallSlideDirection;

    public bool WallSlidingActive => _wallSliding;
    public Vector3 WallSlideDirectionForTest => _wallSlideDirection;

    public int SpikedBootsCount
    {
        get
        {
            int count = 0;
            foreach (var stack in Equipment.EnumerateActiveAccessories())
            {
                if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
                switch (stack.ItemId)
                {
                    case "ClimbingClaws":
                    case "ShoeSpikes":
                        count++;
                        break;
                    case "TigerClimbingGear":
                    case "FrogWebbing":
                    case "FrogGear":
                        count += 2;
                        break;
                    case "MasterNinjaGear":
                        count = 2;
                        break;
                }
            }
            return count;
        }
    }

    public bool ClimbingAutoJumpActive
    {
        get
        {
            foreach (var stack in Equipment.EnumerateActiveAccessories())
                if (!stack.IsEmpty && stack.ItemId is "FrogWebbing" or "FrogGear") return true;
            return false;
        }
    }

    public float ClimbingJumpSpeedBoostPx
    {
        get
        {
            float boost = 0f;
            foreach (var stack in Equipment.EnumerateActiveAccessories())
                if (!stack.IsEmpty && stack.ItemId is "FrogWebbing" or "FrogGear")
                    boost += FrogClimbJumpSpeedBoostPx;
            // EnumerateActiveAccessories excludes locked Demon Heart / Master slots.
            return boost;
        }
    }

    public int ClimbingExtraFallBlocks
    {
        get
        {
            int blocks = 0;
            foreach (var stack in Equipment.EnumerateActiveAccessories())
                if (!stack.IsEmpty && stack.ItemId is "FrogWebbing" or "FrogGear")
                    blocks += FrogClimbExtraFallBlocks;
            return blocks;
        }
    }

    private bool IsWallSolidInDirection(Vector3 wallDirection)
    {
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        float halfHeightCells = GetFeetOffsetY() / Constants.BlockSize;
        float radiusCells = GetBodyRadius() / Constants.BlockSize;
        float sampleOffset = radiusCells + 0.18f;
        float feetLocalY = local.Y - halfHeightCells;
        int x = Mathf.FloorToInt(local.X + wallDirection.X * sampleOffset);
        int z = Mathf.FloorToInt(local.Z + wallDirection.Z * sampleOffset);
        int y0 = Mathf.FloorToInt(feetLocalY + 0.15f);
        return Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, y0, z))) &&
               Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, y0 + 1, z)));
    }

    private bool TryResolveWallSlideContact(Vector3 inputHorizontal, bool holdingDown,
        out Vector3 wallDirection)
    {
        wallDirection = Vector3.Zero;
        bool hasInput = inputHorizontal.LengthSquared() > 0.01f;
        Vector3 inputH = hasInput ? inputHorizontal.Normalized() : Vector3.Zero;

        // Keep the current wall while still pressing into it or holding down.
        if (_wallSliding && IsWallSolidInDirection(_wallSlideDirection))
        {
            float dot = hasInput ? inputH.Dot(_wallSlideDirection) : 0f;
            if (holdingDown || (hasInput && dot > 0.1f))
            {
                wallDirection = _wallSlideDirection;
                return true;
            }
        }

        // Choose a cardinal solid wall that the horizontal input points into.
        if (hasInput)
        {
            Vector3 best = Vector3.Zero;
            float bestDot = 0.1f;
            foreach (Vector3 dir in WallProbeDirections)
            {
                if (!IsWallSolidInDirection(dir)) continue;
                float dot = inputH.Dot(dir);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = dir;
                }
            }
            if (best != Vector3.Zero)
            {
                wallDirection = best;
                return true;
            }
        }

        // 3D mapping: holding down (move_back) may keep clinging to an adjacent wall.
        if (holdingDown)
        {
            foreach (Vector3 dir in WallProbeDirections)
            {
                if (IsWallSolidInDirection(dir))
                {
                    wallDirection = dir;
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Vanilla WallslideMovement called after jump input and before gravity. Modifies
    /// vertical velocity while pressing into a wall. vertical units are world/s.
    /// </summary>
    private void UpdateWallSlide(ref Vector3 velocity, Vector3 direction, bool holdingUp,
        bool holdingDown, float gravityWorld, float dt)
    {
        _wallSliding = false;
        if (SpecialEquip?.IsMounted == true) return;
        int spikedBoots = SpikedBootsCount;
        if (spikedBoots <= 0) return;
        Vector3 inputHorizontal = new(direction.X, 0f, direction.Z);
        if (!TryResolveWallSlideContact(inputHorizontal, holdingDown, out Vector3 wallDirection))
            return;

        float gravitySign = GravityDirection;
        float pxToWorld = PlayerMovementRules.PxPerTickToWorldPerSec;
        float vanillaVelocityY = -velocity.Y / pxToWorld;
        float gravityPx = gravityWorld / PlayerMovementRules.PxPerTick2ToWorldPerSec2;
        bool fallingForClimb = gravitySign == 1
            ? vanillaVelocityY > 0f
            : vanillaVelocityY < gravityPx;
        if (spikedBoots >= 2)
        {
            if (!fallingForClimb) return;
            _fallStartY = GlobalPosition.Y;
            bool fastDown = (holdingDown && gravitySign == 1) ||
                (holdingUp && gravitySign == -1);
            if (fastDown)
            {
                velocity.Y = -WallSlideFastPxPerTick * pxToWorld * gravitySign;
            }
            else
            {
                // Vanilla sets velocity.Y = -gravity * gravDir (opposite gravity), then
                // Player.Update adds gravity back: net vertical velocity ~= 0 (clinging).
                velocity.Y = gravityWorld * dt * gravitySign;
            }
            _wallSliding = true;
            _wallSlideDirection = wallDirection;
            return;
        }

        bool fallingFast = gravitySign == 1
            ? vanillaVelocityY > WallSlideSlowPxPerTick
            : vanillaVelocityY < -WallSlideSlowPxPerTick;
        if (!fallingFast) return;
        _fallStartY = GlobalPosition.Y;
        float slidePx = holdingDown ? WallSlideFastPxPerTick : WallSlideSlowPxPerTick;
        velocity.Y = -slidePx * pxToWorld * gravitySign;
        _wallSliding = true;
        _wallSlideDirection = wallDirection;
    }

    public void ResetWallSlideStateForTest()
    {
        _wallSliding = false;
        _wallSlideDirection = Vector3.Zero;
    }
}
