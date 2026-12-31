using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile hammer rotation for
/// wiring mechanisms: tile 137 traps, tile 424 wire pipe / junction boxes and
/// tile 442 projectile pressure pads. All frame values are Terraria's frameX /
/// frameY pixel offsets; devices store them verbatim so persistence and network
/// snapshots keep the exact vanilla state.
/// </summary>
public static class HammerRotationRules
{
    public const int TrapFrameStep = 18;
    public const int JunctionFrameStep = 18;
    public const int PressurePadFrameStep = 22;

    public static bool IsRotatableDevice(string? deviceType) =>
        MiningSystem.TrapStyleForDeviceType(deviceType) >= 0 ||
        deviceType is "JunctionBox" or "WirePipe" or "ProjectilePressurePad";

    public static int DefaultFrameY(string? deviceType)
    {
        int style = MiningSystem.TrapStyleForDeviceType(deviceType);
        return style >= 0 ? style * TrapFrameStep : 0;
    }

    public static int DefaultFrameX(string? deviceType) => 0;

    /// <summary>
    /// Vanilla tile 137 frameX transition. Styles 0/1/2/5 (Dart/Super Dart/Flame/Venom
    /// Dart) cycle six facing columns 0->2->4->1->3->5->0; styles 3/4
    /// (Spiky Ball/Spear) cycle four columns 0->3->2->4->0.
    /// </summary>
    public static int NextTrapFrameX(int style, int frameX)
    {
        int column = frameX / TrapFrameStep;
        int next;
        if (style is 0 or 1 or 2 or 5)
        {
            next = column switch
            {
                0 => 2,
                1 => 3,
                2 => 4,
                3 => 5,
                4 => 1,
                5 => 0,
                _ => 0,
            };
        }
        else if (style is 3 or 4)
        {
            next = column switch
            {
                0 or 1 => 3,
                2 => 4,
                3 => 2,
                4 => 0,
                _ => 0,
            };
        }
        else
        {
            return frameX;
        }
        return next * TrapFrameStep;
    }

    /// <summary>Vanilla tile 424 frameX cycle 0 -> 18 -> 36 -> 0.</summary>
    public static int NextJunctionFrameX(int frameX) =>
        frameX == 0 ? 18 : frameX == 18 ? 36 : 0;

    /// <summary>One adjacent active tile as read by the tile 442 hammer branch.</summary>
    public readonly record struct PressurePadNeighbor(
        bool Active,
        bool Solid,
        bool NoAttach,
        int Slope,
        bool HalfBrick,
        bool Platform,
        bool Beam,
        bool Tree)
    {
        public static PressurePadNeighbor Inactive => default;

        public bool TopSlope => Slope is 1 or 2;
        public bool BottomSlope => Slope is 3 or 4;
        public bool LeftSlope => Slope is 2 or 4;
        public bool RightSlope => Slope is 1 or 3;

        public static PressurePadNeighbor FromModel(int model)
        {
            if (model <= 0) return Inactive;
            string blockId = Blocks.Id(model);
            if (string.IsNullOrEmpty(blockId) || blockId == "Air") return Inactive;
            int tileId = Blocks.TileId(blockId);
            int shape = Blocks.ShapeOf(model);
            bool platform = Blocks.IsPlatformModel(model);
            bool tree = Blocks.IsTreeTrunk(blockId);
            bool solid = !tree && (platform || (Blocks.IsSolidModel(model) && !NonSolidConversionTiles.Contains(tileId)));
            bool noAttach = platform || NoAttachTiles.Contains(tileId);
            int slope = shape >= 2 ? shape - 1 : 0;
            bool halfBrick = shape == 1;
            bool beam = tileId is 124 or 561 or 574 or 575 or 576 or 577 or 578;
            return new PressurePadNeighbor(
                Active: true, Solid: solid, NoAttach: noAttach, Slope: slope,
                HalfBrick: halfBrick, Platform: platform, Beam: beam, Tree: tree);
        }
    }

    /// <summary>
    /// Vanilla tile 442 neighbor slots. Terraria's screen Y grows downward, while 3D
    /// world Y grows upward, so Up/Down and LeftUp/LeftDown are already mapped to
    /// project cardinal directions (screen up = +Y, screen down = -Y).
    /// </summary>
    public readonly record struct PressurePadNeighborhood(
        PressurePadNeighbor Up,
        PressurePadNeighbor Down,
        PressurePadNeighbor Left,
        PressurePadNeighbor Right,
        PressurePadNeighbor LeftDown,
        PressurePadNeighbor RightDown,
        PressurePadNeighbor LeftUp,
        PressurePadNeighbor RightUp)
    {
        public static PressurePadNeighborhood Empty => default;
    }

    /// <summary>Vanilla tile 442 possible support directions (canDown/Up/Left/Right).</summary>
    public readonly record struct PressurePadSupport(
        bool CanUp,
        bool CanLeft,
        bool CanRight,
        bool CanDown)
    {
        public bool Any => CanUp || CanLeft || CanRight || CanDown;
    }

    /// <summary>
    /// Vanilla WorldGen.CheckProjectilePressurePad_GetPossiblePlacementDirections:
    /// shared support/direction test used by placement, hammer rotation and
    /// neighbor revalidation for tile 442.
    /// </summary>
    public static PressurePadSupport GetPressurePadSupport(in PressurePadNeighborhood neighbors)
    {
        PressurePadNeighbor up = neighbors.Up;
        PressurePadNeighbor down = neighbors.Down;
        PressurePadNeighbor left = neighbors.Left;
        PressurePadNeighbor right = neighbors.Right;
        PressurePadNeighbor leftDown = neighbors.LeftDown;
        PressurePadNeighbor rightDown = neighbors.RightDown;
        PressurePadNeighbor leftUp = neighbors.LeftUp;
        PressurePadNeighbor rightUp = neighbors.RightUp;

        // Vanilla num6 (tile2, screen above) and num5 (tile3, screen below).
        bool upActive = up.Active && !up.BottomSlope;
        bool downActive = down.Active && !down.HalfBrick && !down.TopSlope;
        // Vanilla num7 (tile4, screen left) and num8 (tile5, screen right).
        bool leftActive = left.Active && (left.Slope == 0 || left.Slope % 2 != 1);
        bool rightActive = right.Active && (right.Slope == 0 || right.Slope % 2 != 0);

        bool canDown = downActive && down.Solid &&
            (!down.NoAttach || down.Platform) &&
            (down.BottomSlope || down.Slope == 0) && !down.HalfBrick;
        bool canUp = upActive && up.Solid &&
            (!up.NoAttach || (up.Platform && up.HalfBrick)) &&
            (up.TopSlope || up.Slope == 0 || up.HalfBrick);
        bool canLeft = (leftActive && left.Solid && !left.NoAttach &&
                (left.LeftSlope || left.Slope == 0) && !left.HalfBrick) ||
            (leftActive && left.Beam) ||
            (leftActive && left.Tree && leftUp.Active && leftUp.Tree &&
                leftDown.Active && leftDown.Tree);
        bool canRight = (rightActive && right.Solid && !right.NoAttach &&
                (right.RightSlope || right.Slope == 0) && !right.HalfBrick) ||
            (rightActive && right.Beam) ||
            (rightActive && right.Tree && rightUp.Active && rightUp.Tree &&
                rightDown.Active && rightDown.Tree);
        return new PressurePadSupport(canUp, canLeft, canRight, canDown);
    }

    /// <summary>
    /// Vanilla WorldGen.CanPlaceProjectilePressurePad: returns false when no direction
    /// is supported or when the requested alternate (0=down, 1=up, 2=left, 3=right) is not.
    /// </summary>
    public static bool CanPlaceProjectilePressurePad(
        in PressurePadNeighborhood neighbors, int alternate)
    {
        PressurePadSupport support = GetPressurePadSupport(neighbors);
        if (!support.Any) return false;
        return alternate switch
        {
            0 => support.CanDown,
            1 => support.CanUp,
            2 => support.CanLeft,
            3 => support.CanRight,
            _ => true,
        };
    }

    /// <summary>
    /// Vanilla WorldGen.CheckProjectilePressurePad on neighbor changes: keep a still
    /// supported facing, otherwise normalize to the first available direction, or
    /// return -1 when the tile has no support left (vanilla KillTile).
    /// </summary>
    public static int RevalidateProjectilePressurePadFrameX(
        int currentFrameX,
        in PressurePadNeighborhood neighbors)
    {
        PressurePadSupport support = GetPressurePadSupport(neighbors);
        int current = currentFrameX / PressurePadFrameStep;
        bool supported = current switch
        {
            0 => support.CanDown,
            1 => support.CanUp,
            2 => support.CanLeft,
            3 => support.CanRight,
            _ => false,
        };
        if (supported) return currentFrameX;
        if (support.CanDown) return 0;
        if (support.CanUp) return PressurePadFrameStep;
        if (support.CanLeft) return PressurePadFrameStep * 2;
        if (support.CanRight) return PressurePadFrameStep * 3;
        return -1;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile tile 442 branch:
    /// choose the next supported facing (0=down, 1=up, 2=left, 3=right); -1 keeps
    /// the current frame, and an invalid current frame normalizes to 0.
    /// </summary>
    public static int NextProjectilePressurePadFrameX(
        int currentFrameX,
        in PressurePadNeighborhood neighbors)
    {
        PressurePadSupport support = GetPressurePadSupport(neighbors);
        bool canUp = support.CanUp;
        bool canLeft = support.CanLeft;
        bool canRight = support.CanRight;
        bool canDown = support.CanDown;

        int current = currentFrameX / PressurePadFrameStep;
        int next = -2;
        switch (current)
        {
            case 0:
                next = !canLeft ? (canUp ? 1 : (!canRight ? -1 : 3)) : 2;
                break;
            case 2:
                next = canUp ? 1 : (!canRight ? (!canDown ? -1 : 0) : 3);
                break;
            case 1:
                next = !canRight ? (!canDown ? (!canLeft ? -1 : 2) : 0) : 3;
                break;
            case 3:
                next = !canDown ? (!canLeft ? (canUp ? 1 : -1) : 2) : 0;
                break;
        }
        if (next == -1) return currentFrameX;
        if (next == -2) next = 0;
        return next * PressurePadFrameStep;
    }

    /// <summary>
    /// Vanilla Wiring.HitWireSingle tile 137 firing direction for the stored frameX.
    /// Returns Vector3.Zero for non-tile-137 traps.
    /// </summary>
    public static Vector3 TrapDirectionForFrame(int style, int frameX)
    {
        if (style is 0 or 1 or 2 or 5)
        {
            if (frameX == 0) return Vector3.Left;
            if (frameX == 18) return Vector3.Right;
            if (frameX >= 36 && frameX < 72) return Vector3.Up;
            if (frameX >= 72) return Vector3.Down;
            return Vector3.Zero;
        }
        if (style is 3 or 4)
        {
            return (frameX / TrapFrameStep) switch
            {
                0 or 1 => Vector3.Down,
                2 => Vector3.Up,
                3 => Vector3.Left,
                4 => Vector3.Right,
                _ => Vector3.Zero,
            };
        }
        return Vector3.Zero;
    }

    /// <summary>
    /// 3D mapping of the device sprite/frame orientation used by the small orientation
    /// marker. Tile 137 uses vanilla firing direction; 442 faces 0=down/1=up/2=left/3=right;
    /// 424 uses its three frame states as three horizontal offsets.
    /// </summary>
    public static Vector3 MarkerDirectionForDevice(string? deviceType, int frameX)
    {
        int style = MiningSystem.TrapStyleForDeviceType(deviceType);
        if (style >= 0)
        {
            Vector3 dir = TrapDirectionForFrame(style, frameX);
            return dir == Vector3.Zero ? Vector3.Left : dir;
        }
        if (deviceType == "ProjectilePressurePad")
        {
            return (frameX / PressurePadFrameStep) switch
            {
                0 => Vector3.Down,
                1 => Vector3.Up,
                2 => Vector3.Left,
                3 => Vector3.Right,
                _ => Vector3.Down,
            };
        }
        if (deviceType is "JunctionBox" or "WirePipe")
        {
            return frameX switch
            {
                18 => Vector3.Back,
                36 => Vector3.Left,
                _ => Vector3.Right,
            };
        }
        return Vector3.Zero;
    }

    // Main.tileNoAttach assignments in vanilla Main.cs (tile IDs).
    private static readonly HashSet<int> NoAttachTiles =
    [
        3, 4, 10, 13, 14, 15, 16, 17, 18, 19, 20, 21, 27, 50, 86, 87, 88, 89, 90,
        91, 92, 93, 94, 95, 96, 97, 98, 99, 101, 102, 110, 114, 134, 387, 388, 390,
        427, 441, 467, 468, 469, 486, 487, 488, 489, 490, 497, 564, 565, 568, 569,
        570, 572, 580, 590, 593, 594, 595, 615, 620, 704, 707,
    ];

    // Main.tileSolid explicitly false entries (tile IDs).
    private static readonly HashSet<int> NonSolidConversionTiles = [3, 4, 5, 11, 110, 379, 634];
}
