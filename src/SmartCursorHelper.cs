using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>What kind of world target Smart Cursor resolved.</summary>
public enum SmartCursorTargetKind
{
    None,
    MineBlock,
    ChopTree,
    HammerBlock,
    HammerWall,
    PlaceBlock,
    PlacePlatform,
    PlaceTorch,
    PlaceWall,
    PlaceWire,
}

/// <summary>Resolved 3D Smart Cursor target for the current frame.</summary>
public readonly struct SmartCursorResult
{
    public bool Showing { get; init; }
    public SmartCursorTargetKind Kind { get; init; }
    public Vector3I VoxelPos { get; init; }
    public Vector3I WallNormal { get; init; }
    public Vector3I? LockedDirection { get; init; }
    public string StepName { get; init; }

    public static SmartCursorResult Empty => new()
    {
        Showing = false,
        Kind = SmartCursorTargetKind.None,
        StepName = string.Empty,
    };
}

/// <summary>
/// Faithful 3D voxel replication of vanilla Terraria 1.4.8.5
/// <c>Terraria.GameContent.SmartCursorHelper</c>.
///
/// 2D → 3D mapping notes:
/// - Vanilla 2D reachable tile box (<c>tileRangeX = 5</c>, <c>tileRangeY = 4</c> + boosts)
///   maps to a 3D voxel reach box around the player's voxel center (horizontal radius 6,
///   vertical radius 5, plus <c>ToolRangeBonusBlocks</c> / <c>PlacementRangeBonusBlocks</c>).
/// - Vanilla 2D <c>Main.MouseWorld</c> maps to the 3D aim point along the camera ray
///   (clamped to the raycast hit or reachable distance).
/// - Vanilla <c>Step_Pickaxe_MineSolids</c> 3:1 axis deadzone and multi-ray body sweep
///   extend to 3D (X/Z/Y) so looking forward digs a clean 3-block-tall walking tunnel,
///   looking down digs a shaft, and looking diagonally digs a 45° staircase.
/// - Vanilla <c>Step_Axe</c> walks downward (<c>Y - 1</c> in Godot Y-up) to target the
///   lowest reachable <c>Trunk</c> voxel of a tree.
/// - Vanilla <c>Step_Platforms</c> preserves direction locking (<c>_lockedDesiredDirection</c>)
///   and continuity (<c>_lockedContinuityCoords</c>, 2-step skip tolerance) across cardinal
///   and 45° stair directions while holding use-item.
/// - Vanilla <c>Step_Torch</c> enforces the exact 8-block Chebyshev spacing from existing
///   <c>PlacedTorch</c> nodes and checks solid/platform/wall support.
/// </summary>
public sealed class SmartCursorHelper
{
    public const int BaseReachXZ = 6;
    public const int BaseReachY = 5;
    public const int TorchSpacingBlocks = 8;

    private static readonly Vector3I[] SixNeighbors =
    [
        Vector3I.Right,
        Vector3I.Left,
        Vector3I.Up,
        Vector3I.Down,
        Vector3I.Back,
        Vector3I.Forward,
    ];

    private static readonly Vector3I[] HorizontalNeighbors =
    [
        Vector3I.Right,
        Vector3I.Left,
        Vector3I.Back,
        Vector3I.Forward,
    ];

    private Vector3I? _lockedDesiredDirection;
    private Vector3I? _lockedContinuityCoords;
    private readonly List<Vector3I> _targets = new(64);
    private readonly List<Vector3I> _directions = new(64);
    private readonly List<Vector3I> _torchCells = new(32);

    public Vector3I? LockedDesiredDirection => _lockedDesiredDirection;
    public SmartCursorResult Current { get; private set; } = SmartCursorResult.Empty;

    public void ResetContinuity()
    {
        _lockedDesiredDirection = null;
        _lockedContinuityCoords = null;
    }

    public void Clear()
    {
        ResetContinuity();
        Current = SmartCursorResult.Empty;
    }

    /// <summary>
    /// Vanilla <c>SmartCursorHelper.TileTargetDesired()</c>: when continuity is locked
    /// (building platforms), only allow placement on the locked Smart Cursor cell.
    /// </summary>
    public bool TileTargetDesired(Vector3I candidate)
    {
        if (!_lockedContinuityCoords.HasValue)
            return true;
        return Current.Showing && Current.VoxelPos == candidate;
    }

    /// <summary>
    /// Evaluate Smart Cursor for the current frame, mirroring vanilla
    /// <c>SmartCursorHelper.SmartCursorLookup(Player)</c>.
    /// </summary>
    public SmartCursorResult Lookup(
        Player player,
        bool smartCursorWanted,
        bool isUsingItem,
        Vector3 aimOriginWorld,
        Vector3 aimDirWorld)
    {
        Current = SmartCursorResult.Empty;

        string? heldId = player.Inventory.SelectedItem?.ItemId;
        if (!isUsingItem || !smartCursorWanted || !UsingSmartCursorWithContinuity(heldId))
            ResetContinuity();

        if (!smartCursorWanted || player.IsDead || player.MainScene?.Terrain == null || string.IsNullOrEmpty(heldId))
            return Current;

        var main = player.MainScene;
        var terrain = main.Terrain;
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
            return Current;

        Vector3 dir = aimDirWorld.LengthSquared() > 1e-6f ? aimDirWorld.Normalized() : -Vector3.Forward;

        // Compute reachable voxel bounds (vanilla TileReachCheckSettings.Simple.GetTileRegion).
        int pickPower = MiningSystem.GetPickaxePower(heldId);
        int axePower = MiningSystem.GetAxePower(heldId);
        int hammerPower = MiningSystem.GetHammerPower(heldId);
        bool isTool = pickPower > 0 || axePower > 0 || hammerPower > 0;
        bool isWallItem = heldId is "WoodWall" or "StoneWall";
        bool isTorchItem = IsTorchItem(heldId);
        bool isPlatformItem = IsPlatformItem(heldId);
        bool isWireItem = heldId == "Wire";
        string? placeableBlockId = Blocks.BlockIdFromItem(heldId);
        bool isNormalSolidBlock = !isTool && !isWallItem && !isTorchItem && !isPlatformItem && !isWireItem &&
            placeableBlockId != null && Blocks.Model(placeableBlockId) > 0 && Blocks.Info(placeableBlockId).IsSolid;

        int bonus = isTool
            ? (heldId == "LaserDrill" ? 11 : 0) + Mathf.RoundToInt(player.ToolRangeBonusBlocks)
            : Mathf.RoundToInt(player.PlacementRangeBonusBlocks);
        int reachXZ = Math.Clamp(BaseReachXZ + bonus, 4, 14);
        int reachY = Math.Clamp(BaseReachY + bonus, 4, 12);

        Vector3 playerLocal = terrain.ToLocal(player.GlobalPosition);
        Vector3I playerBaseCell = (Vector3I)playerLocal.Floor();
        // Player body center is ~1.5 blocks above feet in 3D (vanilla height 42px ≈ 2.625 tiles).
        Vector3 playerCenterLocal = playerLocal + new Vector3(0f, 1.5f, 0f);
        Vector3I centerCell = (Vector3I)playerCenterLocal.Floor();

        Vector3I minReach = new(centerCell.X - reachXZ, centerCell.Y - reachY, centerCell.Z - reachXZ);
        Vector3I maxReach = new(centerCell.X + reachXZ, centerCell.Y + reachY, centerCell.Z + reachXZ);

        float maxRayWorld = (Math.Max(reachXZ, reachY) + 1.5f) * Constants.BlockSize;
        using var directHit = tool.Raycast(aimOriginWorld, dir, maxRayWorld);
        bool hasDirectHit = directHit != null;
        Vector3I screenTarget = hasDirectHit ? directHit!.Position : centerCell;
        Vector3I screenPrev = hasDirectHit ? directHit!.PreviousPosition : centerCell;

        Vector3 aimPointWorld = hasDirectHit
            ? terrain.ToGlobal((Vector3)screenTarget + Vector3.One * 0.5f)
            : aimOriginWorld + dir * (Math.Min(reachXZ, 6) * Constants.BlockSize);
        Vector3 aimPointLocal = terrain.ToLocal(aimPointWorld);

        // Vanilla IsHoveringOverAnInteractableTileThatBlocksSmartCursor:
        // If aiming directly at an interactable chest/door/pylon within reach, yield to manual interaction.
        if (hasDirectHit && InBounds(screenTarget, minReach, maxReach) &&
            IsInteractableTileBlockingSmartCursor(main, screenTarget, screenPrev))
        {
            return Current;
        }

        // Exact vanilla SmartCursorLookup step order:
        if (!GameSettings.SmartAxeAfterPickaxe && axePower > 0 &&
            StepAxe(tool, minReach, maxReach, aimPointLocal, out var axeTarget))
        {
            return SetResult(SmartCursorTargetKind.ChopTree, axeTarget, Vector3I.Zero, "Step_Axe");
        }

        if (isTool && hasDirectHit &&
            StepForceCursorToAnyMinableThing(tool, main, screenTarget, minReach, maxReach, pickPower, axePower, hammerPower, out var forcedKind))
        {
            return SetResult(forcedKind, screenTarget, Vector3I.Zero, "Step_ForceCursorToAnyMinableThing");
        }

        if (pickPower > 0 &&
            StepPickaxeMineShinies(tool, main, minReach, maxReach, aimPointLocal, pickPower, out var shinyTarget))
        {
            return SetResult(SmartCursorTargetKind.MineBlock, shinyTarget, Vector3I.Zero, "Step_Pickaxe_MineShinies");
        }

        if (pickPower > 0 &&
            StepPickaxeMineSolids(tool, main, playerBaseCell, playerCenterLocal, dir, minReach, maxReach, pickPower, out var solidTarget))
        {
            return SetResult(SmartCursorTargetKind.MineBlock, solidTarget, Vector3I.Zero, "Step_Pickaxe_MineSolids");
        }

        if (GameSettings.SmartAxeAfterPickaxe && axePower > 0 &&
            StepAxe(tool, minReach, maxReach, aimPointLocal, out axeTarget))
        {
            return SetResult(SmartCursorTargetKind.ChopTree, axeTarget, Vector3I.Zero, "Step_Axe");
        }

        if (hammerPower > 0 &&
            StepHammers(tool, main, playerCenterLocal, dir, minReach, maxReach, aimPointLocal, hasDirectHit, screenTarget, out var hammerKind, out var hammerPos, out var hammerNormal))
        {
            return SetResult(hammerKind, hammerPos, hammerNormal, "Step_Hammers");
        }

        if (isPlatformItem &&
            StepPlatforms(tool, main, minReach, maxReach, aimPointLocal, hasDirectHit, screenTarget, out var platformTarget))
        {
            return SetResult(SmartCursorTargetKind.PlacePlatform, platformTarget, Vector3I.Zero, "Step_Platforms");
        }

        if (isWallItem && main.Walls != null &&
            StepWalls(tool, main, minReach, maxReach, aimPointLocal, dir, out var wallSolid, out var wallNormal))
        {
            return SetResult(SmartCursorTargetKind.PlaceWall, wallSolid, wallNormal, "Step_Walls");
        }

        if (isTorchItem &&
            StepTorch(tool, main, minReach, maxReach, aimPointLocal, out var torchTarget))
        {
            return SetResult(SmartCursorTargetKind.PlaceTorch, torchTarget, Vector3I.Zero, "Step_Torch");
        }

        if (isNormalSolidBlock && GameSettings.SmartBlocksEnabled &&
            StepBlocksLines(tool, main, playerBaseCell, minReach, maxReach, aimPointLocal, hasDirectHit, screenTarget, out var blockTarget))
        {
            return SetResult(SmartCursorTargetKind.PlaceBlock, blockTarget, Vector3I.Zero, "Step_BlocksLines");
        }

        if (isWireItem && main.Wiring != null &&
            StepWire(tool, main, minReach, maxReach, aimPointLocal, out var wireTarget))
        {
            return SetResult(SmartCursorTargetKind.PlaceWire, wireTarget, Vector3I.Zero, "Step_Wire");
        }

        return Current;
    }

    private SmartCursorResult SetResult(SmartCursorTargetKind kind, Vector3I pos, Vector3I normal, string stepName)
    {
        Current = new SmartCursorResult
        {
            Showing = true,
            Kind = kind,
            VoxelPos = pos,
            WallNormal = normal,
            LockedDirection = _lockedDesiredDirection,
            StepName = stepName,
        };
        return Current;
    }

    private static bool UsingSmartCursorWithContinuity(string? itemId) =>
        IsPlatformItem(itemId);

    public static bool IsPlatformItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        string? blockId = Blocks.BlockIdFromItem(itemId);
        if (blockId == null) return false;
        int model = Blocks.Model(blockId);
        return model > 0 && Blocks.IsPlatformModel(model);
    }

    public static bool IsTorchItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        return itemId == "Torch" || itemId.EndsWith("Torch", StringComparison.Ordinal);
    }

    private static bool InBounds(Vector3I p, Vector3I min, Vector3I max) =>
        p.X >= min.X && p.X <= max.X &&
        p.Y >= min.Y && p.Y <= max.Y &&
        p.Z >= min.Z && p.Z <= max.Z;

    private static bool IsInteractableTileBlockingSmartCursor(Main main, Vector3I hitCell, Vector3I prevCell)
    {
        if (PlacedChest.At(main, hitCell) != null || PlacedChest.At(main, prevCell) != null)
            return true;
        if (PlacedHouseItem.DoorAt(main, hitCell) != null || PlacedHouseItem.DoorAt(main, prevCell) != null)
            return true;
        return false;
    }

    private static bool CanMineVoxelWithPickaxe(Main main, Vector3I cell, int model, int pickPower)
    {
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (blockId is "Air" or "Trunk") return false;
        if (PlacedChest.At(main, cell + Vector3I.Up) != null) return false;
        var (reqPower, _) = MiningSystem.GetBlockStats(blockId);
        return pickPower >= reqPower;
    }

    // ── Step_ForceCursorToAnyMinableThing ────────────────────────────────────────

    private static bool StepForceCursorToAnyMinableThing(
        VoxelTool tool,
        Main main,
        Vector3I target,
        Vector3I minReach,
        Vector3I maxReach,
        int pickPower,
        int axePower,
        int hammerPower,
        out SmartCursorTargetKind kind)
    {
        kind = SmartCursorTargetKind.None;
        if (!InBounds(target, minReach, maxReach))
            return false;

        int model = (int)tool.GetVoxel(target);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (blockId == "Air") return false;

        bool isNonSolidOrPlatform = !Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model) || Blocks.IsCuttableModel(model);
        if (!isNonSolidOrPlatform)
            return false;

        if (blockId == "Trunk")
        {
            if (axePower > 0)
            {
                kind = SmartCursorTargetKind.ChopTree;
                return true;
            }
            return false;
        }

        if (pickPower > 0 && CanMineVoxelWithPickaxe(main, target, model, pickPower))
        {
            kind = SmartCursorTargetKind.MineBlock;
            return true;
        }

        if (hammerPower > 0 && Blocks.IsPlatformModel(model))
        {
            kind = SmartCursorTargetKind.HammerBlock;
            return true;
        }

        return false;
    }

    // ── Step_Pickaxe_MineShinies ─────────────────────────────────────────────────

    private bool StepPickaxeMineShinies(
        VoxelTool tool,
        Main main,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        int pickPower,
        out Vector3I focused)
    {
        focused = default;
        int bestPriority = 0;
        _targets.Clear();

        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    int priority = GetPickaxePriorityOverride(blockId);
                    if (priority <= 0 || !CanMineVoxelWithPickaxe(main, pos, model, pickPower))
                        continue;

                    if (priority > bestPriority)
                    {
                        bestPriority = priority;
                        _targets.Clear();
                    }
                    if (priority == bestPriority)
                        _targets.Add(pos);
                }
            }
        }

        if (_targets.Count == 0)
            return false;

        focused = PickClosest(_targets, aimPointLocal);
        _targets.Clear();
        return true;
    }

    /// <summary>Vanilla <c>TileID.Sets.SmartCursorPickaxePriorityOverride</c>.</summary>
    private static int GetPickaxePriorityOverride(string blockId) => blockId switch
    {
        "LifeCrystal" or "HeartCrystal" or "LifeFruit" or "ManaCrystal" => 1,
        _ => 0,
    };

    // ── Step_Pickaxe_MineSolids (3D Tunnel Sweep) ────────────────────────────────

    /// <summary>
    /// Quantize a 3D aim direction using vanilla's 3:1 axis deadzone
    /// (<c>Math.Abs(X) &gt; Math.Abs(Y) * 3f</c>).
    /// </summary>
    public static Vector3I QuantizeTunnelDirection(Vector3 aimDir)
    {
        float ax = MathF.Abs(aimDir.X);
        float ay = MathF.Abs(aimDir.Y);
        float az = MathF.Abs(aimDir.Z);
        float horiz = MathF.Sqrt(ax * ax + az * az);

        int dx = MathF.Sign(aimDir.X);
        int dy = MathF.Sign(aimDir.Y);
        int dz = MathF.Sign(aimDir.Z);

        // Vertical vs horizontal 3:1 deadzone (exact vanilla factor 3f).
        if (horiz > ay * 3f)
            dy = 0;
        else if (ay > horiz * 3f)
        {
            dx = 0;
            dz = 0;
        }

        // Horizontal X vs Z 3:1 deadzone so tunnels stay axis-aligned unless aiming diagonally.
        if (dx != 0 || dz != 0)
        {
            if (ax > az * 3f)
                dz = 0;
            else if (az > ax * 3f)
                dx = 0;
        }

        if (dx == 0 && dy == 0 && dz == 0)
            dz = -1;

        return new Vector3I(dx, dy, dz);
    }

    private bool StepPickaxeMineSolids(
        VoxelTool tool,
        Main main,
        Vector3I playerBaseCell,
        Vector3 playerCenterLocal,
        Vector3 aimDir,
        Vector3I minReach,
        Vector3I maxReach,
        int pickPower,
        out Vector3I focused)
    {
        focused = default;
        Vector3I qDir = QuantizeTunnelDirection(aimDir);
        _targets.Clear();

        // Build sweep start cells covering the player's 3D body profile:
        // - Horizontal / diagonal tunnel: 3 blocks tall (y = 0, 1, 2 relative to feet)
        //   so the player can walk straight through the dug tunnel.
        // - Vertical shaft (up/down): 2x2 footprint centered on playerBaseCell (or 1x1 + forward).
        int maxSteps = Math.Max(maxReach.X - minReach.X, Math.Max(maxReach.Y - minReach.Y, maxReach.Z - minReach.Z));
        if (qDir.X != 0 || qDir.Z != 0)
        {
            // Sweep a 3-block tall profile (feet, torso, head), ordering top-to-bottom or bottom-to-top
            // like vanilla's num3 = (num2 == -1 && num != 0) ? -1 : 1.
            int yStep = qDir.Y > 0 ? 1 : -1;
            int yStart = yStep > 0 ? 0 : 2;
            for (int i = 0; i < 3; i++)
            {
                int yOff = yStart + i * yStep;
                var start = new Vector3I(playerBaseCell.X, playerBaseCell.Y + yOff, playerBaseCell.Z);
                if (TraceFirstSolid(tool, main, start, qDir, maxSteps, minReach, maxReach, pickPower, out var hit))
                    _targets.Add(hit);
            }
            // If digging diagonally down, also clear the headroom block ahead so the player doesn't bonk.
            if (qDir.Y < 0)
            {
                var headAhead = new Vector3I(playerBaseCell.X + qDir.X, playerBaseCell.Y + 2, playerBaseCell.Z + qDir.Z);
                if (InBounds(headAhead, minReach, maxReach))
                {
                    int headModel = (int)tool.GetVoxel(headAhead);
                    if (Blocks.IsSolidModel(headModel) && !Blocks.IsPlatformModel(headModel) &&
                        CanMineVoxelWithPickaxe(main, headAhead, headModel, pickPower))
                    {
                        _targets.Add(headAhead);
                    }
                }
            }
        }
        else
        {
            // Purely vertical shaft (straight down or straight up): cover the player's feet/head cell
            // plus the 2x1 footprint toward the horizontal aim component so a vertical shaft is passable.
            int startY = qDir.Y > 0 ? playerBaseCell.Y + 2 : playerBaseCell.Y;
            var start = new Vector3I(playerBaseCell.X, startY, playerBaseCell.Z);
            if (TraceFirstSolid(tool, main, start, qDir, maxSteps, minReach, maxReach, pickPower, out var hit))
                _targets.Add(hit);
        }

        if (_targets.Count == 0)
            return false;

        // Vanilla picks the solid target closest to player.Center.
        focused = PickClosest(_targets, playerCenterLocal);
        _targets.Clear();
        return true;
    }

    private static bool TraceFirstSolid(
        VoxelTool tool,
        Main main,
        Vector3I start,
        Vector3I step,
        int maxSteps,
        Vector3I minReach,
        Vector3I maxReach,
        int pickPower,
        out Vector3I hit)
    {
        hit = default;
        Vector3I cur = start;
        for (int s = 1; s <= maxSteps; s++)
        {
            cur += step;
            if (!InBounds(cur, minReach, maxReach))
                return false;

            int model = (int)tool.GetVoxel(cur);
            if (model <= 0) continue;
            if (!Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model))
                continue;
            if (!CanMineVoxelWithPickaxe(main, cur, model, pickPower))
                return false;

            hit = cur;
            return true;
        }
        return false;
    }

    // ── Step_Axe (Lowest Reachable Trunk) ────────────────────────────────────────

    private static bool StepAxe(
        VoxelTool tool,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        out Vector3I focused)
    {
        focused = default;
        float bestDistSq = float.PositiveInfinity;
        bool found = false;
        int trunkModel = Blocks.Model("Trunk");
        if (trunkModel <= 0) return false;

        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    if ((int)tool.GetVoxel(new Vector3I(x, y, z)) != trunkModel)
                        continue;

                    // Walk downward (Godot Y-down = y - 1) to the lowest reachable trunk block,
                    // matching vanilla's downward trunk walk so one chop fells the whole tree.
                    int lowY = y;
                    while (lowY - 1 >= minReach.Y && (int)tool.GetVoxel(new Vector3I(x, lowY - 1, z)) == trunkModel)
                        lowY--;

                    var candidate = new Vector3I(x, lowY, z);
                    float distSq = ((Vector3)candidate + Vector3.One * 0.5f).DistanceSquaredTo(aimPointLocal);
                    if (!found || distSq < bestDistSq)
                    {
                        found = true;
                        bestDistSq = distSq;
                        focused = candidate;
                    }
                }
            }
        }

        return found;
    }

    // ── Step_Hammers ─────────────────────────────────────────────────────────────

    private static bool StepHammers(
        VoxelTool tool,
        Main main,
        Vector3 playerCenterLocal,
        Vector3 aimDir,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        bool hasDirectHit,
        Vector3I screenTarget,
        out SmartCursorTargetKind kind,
        out Vector3I focusedPos,
        out Vector3I focusedNormal)
    {
        kind = SmartCursorTargetKind.None;
        focusedPos = default;
        focusedNormal = Vector3I.Zero;

        // 1. Vanilla Step_Hammers: prioritize removable background walls in reach, closest to aim point.
        if (main.Walls != null)
        {
            float bestDistSq = float.PositiveInfinity;
            bool foundWall = false;
            Vector3I bestSolid = default;
            Vector3I bestNorm = Vector3I.Zero;

            for (int x = minReach.X; x <= maxReach.X; x++)
            {
                for (int y = minReach.Y; y <= maxReach.Y; y++)
                {
                    for (int z = minReach.Z; z <= maxReach.Z; z++)
                    {
                        var solid = new Vector3I(x, y, z);
                        foreach (var normal in SixNeighbors)
                        {
                            if (!main.Walls.HasWall(solid, normal))
                                continue;
                            Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.5f;
                            float dSq = faceCenter.DistanceSquaredTo(aimPointLocal);
                            if (!foundWall || dSq < bestDistSq)
                            {
                                foundWall = true;
                                bestDistSq = dSq;
                                bestSolid = solid;
                                bestNorm = normal;
                            }
                        }
                    }
                }
            }

            if (foundWall)
            {
                kind = SmartCursorTargetKind.HammerWall;
                focusedPos = bestSolid;
                focusedNormal = bestNorm;
                return true;
            }
        }

        // 2. Fallback: if directly aiming at a hammerable solid block or platform within reach.
        if (hasDirectHit && InBounds(screenTarget, minReach, maxReach))
        {
            int model = (int)tool.GetVoxel(screenTarget);
            if (model > 0 && (Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model)))
            {
                kind = SmartCursorTargetKind.HammerBlock;
                focusedPos = screenTarget;
                return true;
            }
        }

        _ = playerCenterLocal;
        _ = aimDir;
        return false;
    }

    // ── Step_Platforms (with Continuity & Direction Lock) ────────────────────────

    private bool StepPlatforms(
        VoxelTool tool,
        Main main,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        bool hasDirectHit,
        Vector3I screenTarget,
        out Vector3I focused)
    {
        focused = default;

        // Vanilla: if cursor is already directly over an existing platform, don't override.
        if (hasDirectHit && InBounds(screenTarget, minReach, maxReach) &&
            Blocks.IsPlatformModel((int)tool.GetVoxel(screenTarget)))
        {
            return false;
        }

        _targets.Clear();
        _directions.Clear();

        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    var p = new Vector3I(x, y, z);
                    if (!Blocks.IsPlatformModel((int)tool.GetVoxel(p)))
                        continue;

                    Vector3 offset = aimPointLocal - ((Vector3)p + Vector3.One * 0.5f);
                    Vector3I desiredDir = GetDesiredPlatformDirection(offset);
                    if (desiredDir == Vector3I.Zero)
                        continue;

                    // Vanilla: prevent pure vertical stacking of platforms adjacent to another platform.
                    if (desiredDir.X == 0 && desiredDir.Z == 0)
                    {
                        bool hasSidePlatform = false;
                        foreach (var hn in HorizontalNeighbors)
                        {
                            if (Blocks.IsPlatformModel((int)tool.GetVoxel(p + desiredDir + hn)))
                            {
                                hasSidePlatform = true;
                                break;
                            }
                        }
                        if (hasSidePlatform)
                            continue;
                    }

                    Vector3I candidate = p + desiredDir;
                    if (!InBounds(candidate, minReach, maxReach))
                        continue;

                    int candModel = (int)tool.GetVoxel(candidate);
                    if (candModel != 0 && !Blocks.IsCuttableModel(candModel))
                        continue;

                    if (IsOccupiedByPlacedObject(main, candidate))
                        continue;

                    if (!AllowedForContinuity(candidate, skipsAllowed: 2))
                        continue;

                    _targets.Add(candidate);
                    _directions.Add(desiredDir);
                }
            }
        }

        if (_targets.Count == 0)
            return false;

        // Vanilla tie-breaking: shortest distance to aim point, then highest dot product with direction.
        float bestDist = float.PositiveInfinity;
        float bestDot = float.NegativeInfinity;
        Vector3I bestPos = _targets[0];
        Vector3I bestDir = _directions[0];

        for (int i = 0; i < _targets.Count; i++)
        {
            Vector3 diff = aimPointLocal - ((Vector3)_targets[i] + Vector3.One * 0.5f);
            float dist = diff.Length();
            float dot = diff.Dot((Vector3)_directions[i]);
            if (dist < bestDist - 1e-4f || (MathF.Abs(dist - bestDist) <= 1e-4f && dot > bestDot))
            {
                bestDist = dist;
                bestDot = dot;
                bestPos = _targets[i];
                bestDir = _directions[i];
            }
        }

        focused = bestPos;
        _lockedDesiredDirection = bestDir;
        _lockedContinuityCoords = bestPos;
        _targets.Clear();
        _directions.Clear();
        return true;
    }

    private Vector3I GetDesiredPlatformDirection(Vector3 offset)
    {
        if (_lockedDesiredDirection.HasValue)
            return _lockedDesiredDirection.Value;

        if (offset.LengthSquared() < 1e-4f)
            return Vector3I.Right;

        // Snap dominant horizontal axis (X or Z) + optional Y stair step (±1 if pitch >= 22.5°).
        float ax = MathF.Abs(offset.X);
        float az = MathF.Abs(offset.Z);
        float horiz = MathF.Max(ax, az);
        int dx = 0;
        int dz = 0;
        if (horiz > 1e-4f)
        {
            if (ax >= az)
                dx = MathF.Sign(offset.X);
            else
                dz = MathF.Sign(offset.Z);
        }

        int dy = 0;
        float angleY = MathF.Atan2(offset.Y, MathF.Sqrt(ax * ax + az * az));
        const float EighthPi = MathF.PI / 8f; // 22.5° (vanilla 8-way π/4 sectors)
        if (angleY > EighthPi)
            dy = 1;
        else if (angleY < -EighthPi)
            dy = -1;

        if (MathF.Abs(angleY) > 3f * EighthPi)
        {
            dx = 0;
            dz = 0;
        }

        return new Vector3I(dx, dy, dz);
    }

    private bool AllowedForContinuity(Vector3I pos, int skipsAllowed)
    {
        if (!_lockedContinuityCoords.HasValue)
            return true;

        Vector3I cursor = _lockedContinuityCoords.Value;
        if (pos == cursor)
            return true;

        if (!_lockedDesiredDirection.HasValue)
            return false;

        for (int i = 0; i < skipsAllowed; i++)
        {
            cursor += _lockedDesiredDirection.Value;
            if (pos == cursor)
                return true;
        }
        return false;
    }

    // ── Step_Walls ───────────────────────────────────────────────────────────────

    private static bool StepWalls(
        VoxelTool tool,
        Main main,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        Vector3 aimDir,
        out Vector3I focusedSolid,
        out Vector3I focusedNormal)
    {
        focusedSolid = default;
        focusedNormal = Vector3I.Zero;
        if (main.Walls == null) return false;

        float bestDistSq = float.PositiveInfinity;
        bool found = false;

        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    var solid = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(solid);
                    if (!Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model))
                        continue;

                    foreach (var normal in SixNeighbors)
                    {
                        // Only consider air-facing sides facing roughly toward the camera.
                        if (aimDir.Dot((Vector3)normal) > 0.25f)
                            continue;
                        if (main.Walls.HasWall(solid, normal))
                            continue;
                        Vector3I airCell = solid + normal;
                        int airModel = (int)tool.GetVoxel(airCell);
                        if (Blocks.IsSolidModel(airModel) && !Blocks.IsPlatformModel(airModel))
                            continue;

                        Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.5f;
                        float dSq = faceCenter.DistanceSquaredTo(aimPointLocal);
                        if (!found || dSq < bestDistSq)
                        {
                            found = true;
                            bestDistSq = dSq;
                            focusedSolid = solid;
                            focusedNormal = normal;
                        }
                    }
                }
            }
        }

        return found;
    }

    // ── Step_Torch (8-Block Spacing + Valid Support) ─────────────────────────────

    private bool StepTorch(
        VoxelTool tool,
        Main main,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        _torchCells.Clear();

        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_torch"))
            {
                if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch))
                {
                    Vector3I cell = (Vector3I)main.Terrain.ToLocal(torch.GlobalPosition).Floor();
                    _torchCells.Add(cell);
                }
            }
        }

        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model != 0 && !Blocks.IsCuttableModel(model))
                        continue;
                    if (IsOccupiedByPlacedObject(main, pos))
                        continue;

                    // Vanilla Step_Torch: skip if any torch exists within ±8 tiles (Chebyshev distance).
                    bool nearbyTorch = false;
                    for (int t = 0; t < _torchCells.Count; t++)
                    {
                        var tc = _torchCells[t];
                        if (Math.Abs(tc.X - x) <= TorchSpacingBlocks &&
                            Math.Abs(tc.Y - y) <= TorchSpacingBlocks &&
                            Math.Abs(tc.Z - z) <= TorchSpacingBlocks)
                        {
                            nearbyTorch = true;
                            break;
                        }
                    }
                    if (nearbyTorch)
                        continue;

                    if (IsValidSpotForTorch(tool, main, pos))
                        _targets.Add(pos);
                }
            }
        }

        if (_targets.Count == 0)
            return false;

        focused = PickClosest(_targets, aimPointLocal);
        _targets.Clear();
        _torchCells.Clear();
        return true;
    }

    private static bool IsValidSpotForTorch(VoxelTool tool, Main main, Vector3I pos)
    {
        // 1. Solid block or platform directly below (floor torch).
        int belowModel = (int)tool.GetVoxel(pos + Vector3I.Down);
        if (belowModel > 0 && (Blocks.IsSolidModel(belowModel) || Blocks.IsPlatformModel(belowModel)))
            return true;

        // 2. Solid non-platform block on any horizontal side (wall-mounted torch) or trunk.
        foreach (var hn in HorizontalNeighbors)
        {
            int sideModel = (int)tool.GetVoxel(pos + hn);
            if (sideModel > 0 && Blocks.IsSolidModel(sideModel) && !Blocks.IsPlatformModel(sideModel))
                return true;
            if (main.Walls != null && main.Walls.HasWall(pos + hn, -hn))
                return true;
        }

        return false;
    }

    // ── Step_BlocksLines (Common Solid Block Placement) ──────────────────────────

    private bool StepBlocksLines(
        VoxelTool tool,
        Main main,
        Vector3I playerBaseCell,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        bool hasDirectHit,
        Vector3I screenTarget,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();

        // Vanilla Step_BlocksLines: scan reachable empty/cuttable cells adjacent to a solid block.
        for (int x = minReach.X; x <= maxReach.X; x++)
        {
            for (int y = minReach.Y; y <= maxReach.Y; y++)
            {
                for (int z = minReach.Z; z <= maxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    // Don't place a solid block inside the player's own 1×3 body column.
                    if (pos.X == playerBaseCell.X && pos.Z == playerBaseCell.Z &&
                        pos.Y >= playerBaseCell.Y && pos.Y <= playerBaseCell.Y + 2)
                        continue;

                    int model = (int)tool.GetVoxel(pos);
                    if (model != 0 && !Blocks.IsCuttableModel(model))
                        continue;
                    if (IsOccupiedByPlacedObject(main, pos))
                        continue;

                    bool hasSolidNeighbor = false;
                    foreach (var n in SixNeighbors)
                    {
                        int nModel = (int)tool.GetVoxel(pos + n);
                        if (nModel > 0 && Blocks.IsSolidModel(nModel) && !Blocks.IsPlatformModel(nModel))
                        {
                            hasSolidNeighbor = true;
                            break;
                        }
                    }

                    if (hasSolidNeighbor)
                        _targets.Add(pos);
                }
            }
        }

        _ = hasDirectHit;
        _ = screenTarget;

        if (_targets.Count == 0)
            return false;

        focused = PickClosest(_targets, aimPointLocal);
        _targets.Clear();
        return true;
    }

    // ── Step_Wire ────────────────────────────────────────────────────────────────

    private bool StepWire(
        VoxelTool tool,
        Main main,
        Vector3I minReach,
        Vector3I maxReach,
        Vector3 aimPointLocal,
        out Vector3I focused)
    {
        focused = default;
        if (main.Wiring == null) return false;
        _targets.Clear();

        var existingWires = new HashSet<Vector3I>(main.Wiring.WirePositions);
        if (existingWires.Count == 0) return false;

        foreach (var w in existingWires)
        {
            foreach (var n in SixNeighbors)
            {
                var cand = w + n;
                if (!InBounds(cand, minReach, maxReach) || existingWires.Contains(cand))
                    continue;
                _targets.Add(cand);
            }
        }

        _ = tool;
        if (_targets.Count == 0) return false;
        focused = PickClosest(_targets, aimPointLocal);
        _targets.Clear();
        return true;
    }

    private static bool IsOccupiedByPlacedObject(Main main, Vector3I cell) =>
        PlacedHouseItem.DoorAt(main, cell) != null ||
        PlacedHouseItem.FloorAt(main, cell) != null ||
        PlacedChest.At(main, cell) != null ||
        PlacedHouseItem.CrateAt(main, cell) != null ||
        PlacedHouseItem.BannerAt(main, cell) != null;

    private static Vector3I PickClosest(List<Vector3I> candidates, Vector3 targetLocal)
    {
        float bestDistSq = float.PositiveInfinity;
        Vector3I best = candidates[0];
        for (int i = 0; i < candidates.Count; i++)
        {
            float dSq = ((Vector3)candidates[i] + Vector3.One * 0.5f).DistanceSquaredTo(targetLocal);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = candidates[i];
            }
        }
        return best;
    }
}
