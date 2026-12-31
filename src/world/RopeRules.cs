using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 climbable rope rules mapped to the 3D voxel world.
/// Main.tileRope covers Rope(213), Chain(214), VineRope(353), SilkRope(365),
/// WebRope(366), SillyStreamerBlue/Green/Pink(449-451) and MysticSnakeRope(504).
/// Runtime gameplay registers the eight obtainable item-backed tile types.
/// </summary>
public static class RopeRules
{
    public readonly record struct RopeDefinition(string BlockId, string ItemId, int TileId);

    /// <summary>All obtainable rope-family blocks in canonical order.</summary>
    public static readonly RopeDefinition[] RopeDefinitions =
    [
        new("Rope", "Rope", 213),
        new("Chain", "Chain", 214),
        new("VineRope", "VineRope", 353),
        new("SilkRope", "SilkRope", 365),
        new("WebRope", "WebRope", 366),
        new("SillyStreamerBlue", "SillyStreamerBlue", 449),
        new("SillyStreamerGreen", "SillyStreamerGreen", 450),
        new("SillyStreamerPink", "SillyStreamerPink", 451),
    ];

    public readonly record struct RopeCoilDefinition(
        string CoilItemId, string RopeBlockId, string RopeItemId, Color VisualColor);

    public static readonly RopeCoilDefinition[] CoilDefinitions =
    [
        new("RopeCoil", "Rope", "Rope", new Color(0.61f, 0.48f, 0.24f)),
        new("VineRopeCoil", "VineRope", "VineRope", new Color(0.18f, 0.66f, 0.23f)),
        new("SilkRopeCoil", "SilkRope", "SilkRope", new Color(0.48f, 0.45f, 0.79f)),
        new("WebRopeCoil", "WebRope", "WebRope", new Color(0.79f, 0.81f, 0.85f)),
    ];

    private static readonly Dictionary<string, string> BlockByItem = BuildBlockByItem();
    private static readonly Dictionary<string, string> ItemByBlock = BuildItemByBlock();
    private static readonly Dictionary<string, RopeCoilDefinition> CoilByItem = BuildCoilByItem();

    // Terraria pixel-density mapping used by projectiles/tiles: 16 px = 0.5 world units.
    public const float PixelWorldSize = Constants.BlockSize / 16f;
    public const float TicksPerSecond = 60f;
    public const float VanillaGravityPxPerTick2 = 0.4f;
    public const float VanillaGravityWorldPerSec2 =
        VanillaGravityPxPerTick2 * PixelWorldSize * TicksPerSecond * TicksPerSecond;

    // Vanilla Player.FindPulley / Update pulley constants (pixels per tick).
    public const float RopeUpSpeedCapPx = 8f;
    public const float RopeUpFastThresholdPx = 3f;
    public const float RopeUpFastAccelPx = 0.2f;
    public const float RopeUpSlowAccelPx = 0.02f;
    public const float RopeDownFastThresholdPx = 3f;
    public const float RopeDownFastAccelPx = 0.2f;
    public const float RopeDownSlowAccelPx = 0.1f;
    public const float RopeMaxFallSpeedPx = 10f;
    public const float RopePerTickDrag = 0.7f;
    public const float RopeIdleEpsilonPx = 0.1f;

    // Vanilla Projectile aiStyle 35 (Rope Coil) constants.
    public const int CoilPlacementCount = 10;
    public const float CoilShootSpeedPxPerTick = 10f;
    public const float CoilGravityPxPerTick2 = 0.2f;
    public const float CoilMaxFallSpeedPxPerTick = 14f;
    public const float CoilGravityDelayTicks = 30f;
    public const float CoilLifetimeTicks = 400f;
    public const float CoilHorizontalDragPerTick = 0.985f;
    public const float CoilRadiusPx = 7f;
    public const int MaxRopeGapCells = 5;

    public static float CoilShootSpeedWorld => CoilShootSpeedPxPerTick * PixelWorldSize * TicksPerSecond;
    public static float CoilGravityWorld => CoilGravityPxPerTick2 * PixelWorldSize * TicksPerSecond * TicksPerSecond;
    public static float CoilMaxFallSpeedWorld => CoilMaxFallSpeedPxPerTick * PixelWorldSize * TicksPerSecond;
    public static float CoilRadiusWorld => CoilRadiusPx * PixelWorldSize;

    private static Dictionary<string, string> BuildBlockByItem()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var def in RopeDefinitions) map[def.ItemId] = def.BlockId;
        return map;
    }

    private static Dictionary<string, string> BuildItemByBlock()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var def in RopeDefinitions) map[def.BlockId] = def.ItemId;
        return map;
    }

    private static Dictionary<string, RopeCoilDefinition> BuildCoilByItem()
    {
        var map = new Dictionary<string, RopeCoilDefinition>(StringComparer.Ordinal);
        foreach (var def in CoilDefinitions) map[def.CoilItemId] = def;
        return map;
    }

    public static bool IsRopeItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && BlockByItem.ContainsKey(itemId);

    public static bool IsRopeBlockId(string? blockId) =>
        !string.IsNullOrEmpty(blockId) && ItemByBlock.ContainsKey(blockId);

    public static bool IsRopeCoilItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && CoilByItem.ContainsKey(itemId);

    public static bool TryGetBlockIdForItem(string? itemId, out string blockId)
    {
        blockId = string.Empty;
        if (string.IsNullOrEmpty(itemId) || !BlockByItem.TryGetValue(itemId, out string? found))
            return false;
        blockId = found;
        return true;
    }

    public static bool TryGetRopeItemForBlock(string? blockId, out string itemId)
    {
        itemId = string.Empty;
        if (string.IsNullOrEmpty(blockId) || !ItemByBlock.TryGetValue(blockId, out string? found))
            return false;
        itemId = found;
        return true;
    }

    public static bool TryGetCoilInfo(string? coilItemId, out RopeCoilDefinition info)
    {
        info = default;
        return !string.IsNullOrEmpty(coilItemId) && CoilByItem.TryGetValue(coilItemId, out info);
    }

    /// <summary>Vanilla Main.tileRope membership (includes unobtainable MysticSnakeRope 504).</summary>
    public static bool IsClimbableTileId(int tileId) =>
        tileId is 213 or 214 or 353 or 365 or 366 or 449 or 450 or 451 or 504;

    /// <summary>Gravity ratio scaling vanilla pixel/tick rope velocities to the project's 3D gravity.</summary>
    public static float ClimbSpeedScale(float gravityAbs) =>
        gravityAbs <= 0.0001f ? 1f : gravityAbs / VanillaGravityWorldPerSec2;

    public static float PxPerTickToWorld(float pxPerTick, float gravityAbs) =>
        pxPerTick * PixelWorldSize * TicksPerSecond * ClimbSpeedScale(gravityAbs);

    public static float PxPerTick2ToWorld(float pxPerTick2, float gravityAbs) =>
        pxPerTick2 * PixelWorldSize * TicksPerSecond * TicksPerSecond * ClimbSpeedScale(gravityAbs);

    /// <summary>
    /// Vanilla Player.Update pulley vertical velocity branch converted to Y-up world velocity:
    /// up: falling velocity *0.7, accelerate +0.2 px/tick^2 (up-positive) until 3 then +0.02, cap 8;
    /// down: rising velocity *0.7, accelerate -0.2 px/tick^2 until -3 then -0.1, cap -10;
    /// idle: *0.7, snap to 0 within 0.1 px/tick.
    /// </summary>
    public static float StepClimbVelocity(
        float currentWorldVelocityY,
        bool up,
        bool down,
        float dt,
        float gravityAbs)
    {
        float scale = PixelWorldSize * TicksPerSecond * ClimbSpeedScale(gravityAbs);
        if (scale <= 0.000001f) return 0f;
        // Work in up-positive pixel/tick units (vanilla 2D velocity.Y is down-positive).
        float vPx = currentWorldVelocityY / scale;
        float ticks = dt * TicksPerSecond;
        float drag = Mathf.Pow(RopePerTickDrag, ticks);
        if (up && !down)
        {
            if (vPx < 0f) vPx *= drag;
            if (vPx < RopeUpFastThresholdPx)
                vPx += RopeUpFastAccelPx * ticks;
            else
                vPx += RopeUpSlowAccelPx * ticks;
            if (vPx > RopeUpSpeedCapPx) vPx = RopeUpSpeedCapPx;
        }
        else if (down && !up)
        {
            if (vPx > 0f) vPx *= drag;
            if (vPx > -RopeDownFastThresholdPx)
                vPx -= RopeDownFastAccelPx * ticks;
            else
                vPx -= RopeDownSlowAccelPx * ticks;
            if (vPx < -RopeMaxFallSpeedPx) vPx = -RopeMaxFallSpeedPx;
        }
        else
        {
            vPx *= drag;
            if (Mathf.Abs(vPx) < RopeIdleEpsilonPx) vPx = 0f;
        }
        return vPx * scale;
    }

    /// <summary>Whether a voxel cell holds one of the registered climbable rope blocks directly.</summary>
    public static bool IsRopeBlockModel(int model)
    {
        if (model <= 0) return false;
        return IsRopeBlockId(Blocks.Id(model));
    }

    /// <summary>
    /// Vanilla WorldGen.IsRope: a rope tile is climbable directly; platforms/minecart
    /// tracks are climbable when there is a rope tile above and below within range 5.
    /// </summary>
    public static bool IsCellClimbable(VoxelTool tool, Vector3I cell)
    {
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        if (IsRopeBlockModel(model)) return true;
        if (!Blocks.IsPlatformModel(model) && !Blocks.IsTrackModel(model)) return false;
        return ScanForRope(tool, cell, Vector3I.Up, MaxRopeGapCells) &&
               ScanForRope(tool, cell, Vector3I.Down, MaxRopeGapCells + 1);
    }

    private static bool ScanForRope(VoxelTool tool, Vector3I start, Vector3I dir, int range)
    {
        for (int i = 1; i <= range; i++)
        {
            int model = (int)tool.GetVoxel(start + dir * i);
            if (model <= 0) return false; // vanilla GetRopeEnds stops on empty cells
            if (IsRopeBlockModel(model)) return true;
        }
        return false;
    }

    /// <summary>
    /// 3D mapping of vanilla PlaceThing_Tiles_BlockPlacementForAssortedThings default
    /// branch: rope placement requires a neighboring solid/beam(track)/platform/rope tile.
    /// </summary>
    public static bool HasRopePlacementSupport(VoxelTool tool, Vector3I cell)
    {
        if (tool == null) return false;
        Vector3I[] directions =
            [Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];
        foreach (var dir in directions)
        {
            int model = (int)tool.GetVoxel(cell + dir);
            if (model <= 0) continue;
            if (IsRopeBlockModel(model)) return true;
            if (Blocks.IsPlatformModel(model) || Blocks.IsTrackModel(model)) return true;
            if (Blocks.IsSolidModel(model) && !Blocks.IsCuttableModel(model)) return true;
        }
        return false;
    }

    /// <summary>
    /// Walk down the target rope column and place a rope tile into empty/cuttable cells.
    /// Mirrors Projectile aiStyle 35: skip existing contiguous ropes, replace cuttable
    /// plants, pass a platform/track cell, stop on solid obstacles. Returns placed count.
    /// </summary>
    public static int PlaceCoilColumn(Main? main, VoxelTool tool, Vector3I startCell,
        string ropeBlockId, int maxCount = CoilPlacementCount)
    {
        if (tool == null || maxCount <= 0) return 0;
        int ropeModel = Blocks.Model(ropeBlockId);
        if (ropeModel <= 0) return 0;

        int x = startCell.X;
        int z = startCell.Z;
        int y = startCell.Y;
        int guard = 0;
        while (guard++ < 4096 && IsCellClimbable(tool, new Vector3I(x, y, z))) y++;

        int placed = 0;
        int platformsPassed = 0;
        guard = 0;
        while (placed < maxCount && guard++ < maxCount * 4 + 32)
        {
            var cell = new Vector3I(x, y, z);
            int current = (int)tool.GetVoxel(cell);
            if (current == 0)
            {
                SetRopeCell(main, tool, cell, ropeModel);
                placed++;
                y--;
                continue;
            }
            if (IsRopeBlockModel(current)) break;
            if (Blocks.IsCuttableModel(current))
            {
                SetRopeCell(main, tool, cell, ropeModel);
                placed++;
                y--;
                continue;
            }
            if ((Blocks.IsPlatformModel(current) || Blocks.IsTrackModel(current)) && platformsPassed < 1)
            {
                platformsPassed++;
                y--;
                continue;
            }
            break;
        }
        return placed;
    }

    private static void SetRopeCell(Main? main, VoxelTool tool, Vector3I cell, int model)
    {
        tool.SetVoxel(cell, (ulong)model);
        main?.MiningSystem?.ClearBlockDamage(cell);
        main?.Persistence?.RecordVoxelEdit(cell, model);
        main?.Network?.NotifyLocalVoxelEdit(cell, model);
        main?.MossSystem?.NotifyBlockChanged(cell, model);
    }
}
