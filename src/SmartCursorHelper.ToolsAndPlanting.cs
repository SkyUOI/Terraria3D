using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public sealed partial class SmartCursorHelper
{
    private static bool TryPickBestVisibleByRay(
        VoxelTool tool,
        List<Vector3I> candidates,
        in AimContext ctx,
        out Vector3I best,
        float minCosFov = DefaultMinCosFov,
        bool useDepthHint = true)
    {
        best = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3I cand = candidates[i];
            Vector3 center = (Vector3)cand + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, center, out float score, minCosFov, useDepthHint))
                continue;
            if (!HasLineOfSight(tool, ctx.RayOriginLocal, cand))
                continue;
            if (!found || score < bestScore)
            {
                found = true;
                bestScore = score;
                best = cand;
            }
        }
        return found;
    }

    private static bool HasExposedSide(VoxelTool tool, Vector3I cell)
    {
        foreach (var n in SixNeighbors)
        {
            int m = (int)tool.GetVoxel(cell + n);
            if (m == 0 || Blocks.IsCuttableModel(m)) return true;
        }
        return false;
    }

    private static bool IsAirOrCuttable(VoxelTool tool, Vector3I cell)
    {
        int m = (int)tool.GetVoxel(cell);
        return m == 0 || Blocks.IsCuttableModel(m);
    }

    private static bool IsSolidFloorCell(VoxelTool tool, Main main, Vector3I cell)
    {
        int m = (int)tool.GetVoxel(cell);
        if (m <= 0) return false;
        if (Blocks.IsPlatformModel(m)) return true;
        return Blocks.IsSolidModel(m) && !Blocks.IsPlatformModel(m);
    }

    private static bool TryScanExposedBlocks(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        Func<string, bool> allowsBlock,
        List<Vector3I> targets)
    {
        targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    if (!allowsBlock(blockId)) continue;
                    if (!HasExposedSide(tool, pos)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    targets.Add(pos);
                }
            }
        }
        return targets.Count > 0;
    }

    private bool StepStaffOfRegrowth(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        if (!TryScanExposedBlocks(tool, main, ctx, id => id == "Dirt", _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepGrassSeeds(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        if (!TryScanExposedBlocks(tool, main, ctx, id => GrassSeedAllowsBase(heldId, id), _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepMoss(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        // Vanilla WorldGen.PlaceTile moss target: active Stone (TileID 1) or GrayBrick (38).
        if (!TryScanExposedBlocks(tool, main, ctx, id => id is "Stone" or "GrayBrick", _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private static bool HasAdjacentSapling(VoxelTool tool, Vector3I pos, bool palmSpacing)
    {
        int maxDist = palmSpacing ? 1 : 3;
        for (int d = 1; d <= maxDist; d++)
        {
            if (Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(d, 0, 0))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(-d, 0, 0))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(0, 0, d))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(0, 0, -d))))
                return true;
        }
        return false;
    }

    private static bool HasVerticalClearance(VoxelTool tool, Vector3I pos, int height)
    {
        for (int dy = 0; dy < height; dy++)
        {
            var cell = pos + Vector3I.Up * dy;
            int m = (int)tool.GetVoxel(cell);
            if (m != 0 && !Blocks.IsCuttableModel(m)) return false;
        }
        return true;
    }

    private bool StepAcornsOrGemCorns(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        bool acorn = IsAcornItem(heldId);
        bool gem = SaplingRules.TryGetSeedProfile(heldId, out var heldProfile);
        if (!acorn && !gem) return false;
        int clearance = gem ? 6 : 5;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    var groundCell = pos + Vector3I.Down;
                    int groundModel = (int)tool.GetVoxel(groundCell);
                    if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel)) continue;
                    int groundTile = Blocks.TileId(Blocks.Id(groundModel));
                    SaplingProfile profile;
                    if (acorn)
                    {
                        if (!SaplingRules.TryAcornProfileForGroundTile(groundTile, out profile))
                            continue;
                    }
                    else
                    {
                        profile = heldProfile;
                        if (!SaplingRules.GroundMatches(profile, groundTile)) continue;
                    }
                    // Vanilla Step_Acorns: palm trees on sand (53, 112, 116, 234) only check 1-tile spacing.
                    bool isPalmGround = groundTile is 53 or 112 or 116 or 234;
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (HasAdjacentSapling(tool, pos, isPalmGround)) continue;
                    if (!HasVerticalClearance(tool, pos, clearance)) continue;
                    if (main.FluidSystem != null)
                    {
                        Vector3 w = main.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f);
                        if (main.FluidSystem.GetFluidAt(w) != FluidType.None ||
                            main.FluidSystem.GetSimulationLevelAt(w) > 0) continue;
                    }
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out float score)) continue;
                    // Prefer spots with at least one matching neighboring soil block (vanilla Step_Acorns bias),
                    // while keeping single-block soil valid for narrow planters and regression tests.
                    bool hasMatchingNeighbor = false;
                    foreach (var hn in HorizontalNeighbors)
                    {
                        int nModel = (int)tool.GetVoxel(groundCell + hn);
                        if (nModel <= 0 || !Blocks.IsFullSolidModel(nModel)) continue;
                        int nTile = Blocks.TileId(Blocks.Id(nModel));
                        if (acorn ? SaplingRules.TryAcornProfileForGroundTile(nTile, out _) : SaplingRules.GroundMatches(profile, nTile))
                        {
                            hasMatchingNeighbor = true;
                            break;
                        }
                    }
                    float adjusted = score - (hasMatchingNeighbor ? 0.25f : 0f);
                    if (found && adjusted >= bestScore) continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, pos)) continue;
                    found = true;
                    bestScore = adjusted;
                    focused = pos;
                }
            }
        }
        return found;
    }

    private bool StepAcorns(VoxelTool tool, Main main, in AimContext ctx, string heldId, out Vector3I focused)
    {
        focused = default;
        return IsAcornItem(heldId) &&
            StepAcornsOrGemCorns(tool, main, ctx, heldId, out focused);
    }

    private bool StepGemCorns(VoxelTool tool, Main main, in AimContext ctx, string heldId, out Vector3I focused)
    {
        focused = default;
        return SaplingRules.TryGetSeedProfile(heldId, out _) &&
            StepAcornsOrGemCorns(tool, main, ctx, heldId, out focused);
    }

    private static bool HerbSeedAllowsBase(string? heldId, string groundBlockId, bool hasPlanterOrPot)
    {
        if (hasPlanterOrPot) return true;
        return heldId switch
        {
            "DaybloomSeeds" => groundBlockId is "Grass" or "HallowedGrass",
            "MoonglowSeeds" => groundBlockId == "JungleGrass",
            "DeathweedSeeds" => groundBlockId is "CorruptGrass" or "CrimsonGrass" or
                "Ebonstone" or "Crimstone",
            "WaterleafSeeds" => groundBlockId is "Sand" or "Pearlsand",
            "FireblossomSeeds" => groundBlockId is "AshBlock" or "AshGrass",
            "ShiverthornSeeds" => groundBlockId is "Snow" or "Ice" or "PurpleIceBlock" or
                "PinkIceBlock" or "RedIceBlock",
            "BlinkrootSeeds" => groundBlockId is "Dirt" or "Mud",
            _ => false,
        };
    }

    private bool StepAlchemySeeds(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        if (!HerbRules.TryStyleForSeedItem(heldId, out int style))
            return false;
        _targets.Clear();
        var pots = new HashSet<Vector3I>();
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item)) continue;
                if (item.IsQueuedForDeletion() || item.GetParent() != main) continue;
                if (item.FurnitureId == "ClayPot" || IsPlanterBoxItem(item.FurnitureId))
                    pots.Add(item.VoxelPos);
            }
        }
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int existing = (int)tool.GetVoxel(pos);
                    if (existing > 0)
                    {
                        if (!Blocks.IsCuttableModel(existing)) continue;
                        if (Blocks.TryGetHerbVariant(existing, out int oldStyle, out int oldStage))
                        {
                            // Vanilla Step_AlchemySeeds: never overwrite immature stage-0 or unharvestable herbs.
                            var env = HerbGrowthSystem.EnvironmentAt(main, pos);
                            if (oldStage == 0 || !HerbRules.IsHarvestableWithSeed(oldStage, oldStyle, env, pos.Y))
                                continue;
                        }
                    }
                    var groundCell = pos + Vector3I.Down;
                    bool hasPot = pots.Contains(groundCell);
                    int groundModel = (int)tool.GetVoxel(groundCell);
                    string groundId = groundModel > 0 ? Blocks.Id(groundModel) : string.Empty;
                    if (!hasPot && (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel) ||
                        !HerbRules.IsSupportGroundAllowed(style, groundId, false)))
                        continue;
                    if (main.FluidSystem != null)
                    {
                        Vector3 worldCenter = main.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f);
                        FluidType fluid = main.FluidSystem.GetFluidAt(worldCenter);
                        if (!HerbRules.IsLiquidAllowedForPlanting(style, fluid))
                            continue;
                    }
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (!HasVerticalClearance(tool, pos + Vector3I.Up, 1)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepClayPots(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos)) continue;
                    if (!IsSolidFloorCell(tool, main, pos + Vector3I.Down)) continue;
                    if (!PlacedHouseItem.FloorFits(main, pos, new Vector2I(1, 1))) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPlanterBox(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        var boxCells = new HashSet<Vector3I>();
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item)) continue;
                if (item.IsQueuedForDeletion() || item.GetParent() != main) continue;
                if (!IsPlanterBoxItem(item.FurnitureId)) continue;
                boxCells.Add(item.VoxelPos);
            }
        }
        if (boxCells.Count == 0) return false;
        foreach (var box in boxCells)
        {
            foreach (var hn in HorizontalNeighbors)
            {
                var cand = box + hn;
                if (boxCells.Contains(cand)) continue;
                if (!InBounds(cand, ctx.MinReach, ctx.MaxReach)) continue;
                if (!IsAirOrCuttable(tool, cand)) continue;
                if (OverlapsPlayerBody(main, ctx, cand)) continue;
                if (!PlacedHouseItem.FloorFits(main, cand, new Vector2I(1, 1))) continue;
                if (!TryScoreCandidate(ctx, (Vector3)cand + Vector3.One * 0.5f, out _)) continue;
                _targets.Add(cand);
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPumpkinSeeds(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        static bool IsPumpkinGround(string id) => id is "Grass" or "HallowedGrass";
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    var right = pos + Vector3I.Right;
                    if (!InBounds(right, ctx.MinReach, ctx.MaxReach)) continue;
                    if (IsOccupiedByPlacedObject(main, pos) || IsOccupiedByPlacedObject(main, right)) continue;
                    if (!IsAirOrCuttable(tool, pos) || !IsAirOrCuttable(tool, right)) continue;
                    if (!IsAirOrCuttable(tool, pos + Vector3I.Up) || !IsAirOrCuttable(tool, right + Vector3I.Up)) continue;
                    int groundA = (int)tool.GetVoxel(pos + Vector3I.Down);
                    int groundB = (int)tool.GetVoxel(right + Vector3I.Down);
                    if (groundA <= 0 || groundB <= 0) continue;
                    if (!IsPumpkinGround(Blocks.Id(groundA)) || !IsPumpkinGround(Blocks.Id(groundB))) continue;
                    if (OverlapsPlayerBody(main, ctx, pos) || OverlapsPlayerBody(main, ctx, right)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepMinecartTracks(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        // Vanilla Step_MinecartTracks: yield when directly aiming at an existing track.
        if (ctx.HasDirectHit && InBounds(ctx.ScreenTarget, ctx.MinReach, ctx.MaxReach) &&
            Blocks.IsTrackModel((int)tool.GetVoxel(ctx.ScreenTarget)))
        {
            return false;
        }

        var existing = new HashSet<Vector3I>();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var p = new Vector3I(x, y, z);
                    int m = (int)tool.GetVoxel(p);
                    if (m > 0 && Blocks.IsTrackModel(m)) existing.Add(p);
                }
        if (existing.Count == 0) return false;

        bool pressure = heldId == "PressureTrack";
        float rayY = ctx.RayDirLocal.Y;
        float bestScore = float.PositiveInfinity;
        bool found = false;

        foreach (var track in existing)
        {
            foreach (var hn in HorizontalNeighbors)
            {
                var baseCand = track + hn;
                if (pressure)
                {
                    if (!CanPlaceTrackAt(tool, main, ctx, baseCand)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)baseCand + Vector3.One * 0.5f, out float score)) continue;
                    if (found && score >= bestScore) continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, baseCand)) continue;
                    found = true;
                    bestScore = score;
                    focused = baseCand;
                }
                else
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (rayY >= 0.35f && dy < 0) continue;
                        if (rayY <= -0.35f && dy > 0) continue;
                        var cand = baseCand + new Vector3I(0, dy, 0);
                        if (!CanPlaceTrackAt(tool, main, ctx, cand)) continue;
                        if (!TryScoreCandidate(ctx, (Vector3)cand + Vector3.One * 0.5f, out float score)) continue;
                        // Prefer track slope matching camera pitch.
                        float penalty = 0f;
                        if (rayY >= 0.35f && dy == 0) penalty = 0.25f;
                        else if (rayY <= -0.35f && dy == 0) penalty = 0.25f;
                        else if (MathF.Abs(rayY) < 0.35f && dy != 0) penalty = 0.35f;
                        float adjusted = score + penalty;
                        if (found && adjusted >= bestScore) continue;
                        if (!HasLineOfSight(tool, ctx.RayOriginLocal, cand)) continue;
                        found = true;
                        bestScore = adjusted;
                        focused = cand;
                    }
                }
            }
        }
        return found;
    }

    private static bool CanPlaceTrackAt(VoxelTool tool, Main main, in AimContext ctx, Vector3I cell)
    {
        if (!InBounds(cell, ctx.MinReach, ctx.MaxReach)) return false;
        if (!IsAirOrCuttable(tool, cell)) return false;
        if (OverlapsPlayerBody(main, ctx, cell)) return false;
        int m = (int)tool.GetVoxel(cell);
        if (m > 0 && Blocks.IsTrackModel(m)) return false;
        // Vanilla Step_MinecartTracks: never stack tracks directly above or below another track.
        if (Blocks.IsTrackModel((int)tool.GetVoxel(cell + Vector3I.Up)) ||
            Blocks.IsTrackModel((int)tool.GetVoxel(cell + Vector3I.Down)))
            return false;
        if (IsOccupiedByPlacedObject(main, cell)) return false;
        return true;
    }

    private bool StepActuators(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        var wiring = main.Wiring;
        if (wiring == null) return false;
        _targets.Clear();
        foreach (var cell in wiring.WirePositions)
        {
            if (!InBounds(cell, ctx.MinReach, ctx.MaxReach)) continue;
            if (wiring.HasDeviceAt(cell, "Actuator")) continue;
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model)) continue;
            if (!TryScoreCandidate(ctx, (Vector3)cell + Vector3.One * 0.5f, out _)) continue;
            _targets.Add(cell);
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepActuationRod(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        bool lockActive,
        bool lockWantInactive,
        out Vector3I focused)
    {
        focused = default;
        var wiring = main.Wiring;
        if (wiring == null) return false;
        _targets.Clear();
        foreach (WiringSystem.WiredDevice device in wiring.Devices)
        {
            if (device.DeviceType != "Actuator") continue;
            if (!InBounds(device.VoxelPos, ctx.MinReach, ctx.MaxReach)) continue;
            if (lockActive && wiring.IsCellInactive(device.VoxelPos) != lockWantInactive) continue;
            if (!TryScoreCandidate(ctx, (Vector3)device.VoxelPos + Vector3.One * 0.5f, out _)) continue;
            _targets.Add(device.VoxelPos);
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPaintBrush(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        var selection = ResolvePaintSelection(main.Player ?? throw new InvalidOperationException());
        if (selection.Color == 0 && selection.Coating == 0) return false;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0 || Blocks.IsCuttableModel(model)) continue;
                    var paint = WorldPaint.GetBlock(main, pos);
                    bool coatingMatches = selection.Coating == 0 || paint.Coating == selection.Coating;
                    bool colorMatches = selection.Color == 0 || paint.Color == selection.Color;
                    if (coatingMatches && colorMatches) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPaintRoller(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focusedSolid,
        out Vector3I focusedNormal)
    {
        focusedSolid = default;
        focusedNormal = Vector3I.Zero;
        if (main.Walls == null) return false;
        var selection = ResolvePaintSelection(main.Player ?? throw new InvalidOperationException());
        if (selection.Color == 0 && selection.Coating == 0) return false;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        foreach (var (solid, normal, _) in main.Walls.ExportWalls())
        {
            if (!InBounds(solid, ctx.MinReach, ctx.MaxReach)) continue;
            if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f) continue;
            var paint = WorldPaint.GetWall(main, solid, normal);
            bool coatingMatches = selection.Coating == 0 || paint.Coating == selection.Coating;
            bool colorMatches = selection.Color == 0 || paint.Color == selection.Color;
            if (coatingMatches && colorMatches) continue;
            Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
            if (!TryScoreCandidate(ctx, faceCenter, out float score)) continue;
            if (found && score >= bestScore) continue;
            if (!HasLineOfSight(tool, ctx.RayOriginLocal, solid + normal)) continue;
            found = true;
            bestScore = score;
            focusedSolid = solid;
            focusedNormal = normal;
        }
        return found;
    }

    private bool StepPaintScraper(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focusedPos,
        out Vector3I focusedNormal,
        out bool isWall)
    {
        focusedPos = default;
        focusedNormal = Vector3I.Zero;
        isWall = false;
        float bestScore = float.PositiveInfinity;
        bool found = false;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    bool isLongMoss = Blocks.IsLongMossModel(model);
                    var paint = WorldPaint.GetBlock(main, pos);
                    // Vanilla Step_PaintScrapper targets TileID 184 LongMoss as well as
                    // painted/invisible/fullbright blocks (including non-solid tiles).
                    if (!isLongMoss && paint.Coating == 0 && paint.Color == 0) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out float score)) continue;
                    if (found && score >= bestScore) continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, pos)) continue;
                    found = true;
                    bestScore = score;
                    focusedPos = pos;
                    focusedNormal = Vector3I.Zero;
                    isWall = false;
                }

        if (main.Walls != null)
        {
            foreach (var (solid, normal, _) in main.Walls.ExportWalls())
            {
                if (!InBounds(solid, ctx.MinReach, ctx.MaxReach)) continue;
                if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f) continue;
                var paint = WorldPaint.GetWall(main, solid, normal);
                if (paint.Coating == 0 && paint.Color == 0) continue;
                Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
                if (!TryScoreCandidate(ctx, faceCenter, out float score)) continue;
                if (found && score >= bestScore) continue;
                if (!HasLineOfSight(tool, ctx.RayOriginLocal, solid + normal)) continue;
                found = true;
                bestScore = score;
                focusedPos = solid;
                focusedNormal = normal;
                isWall = true;
            }
        }
        return found;
    }

    private bool StepBoulders(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        var size = new Vector2I(2, 2);
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var origin = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, origin)) continue;
                    var look = (Vector3)origin + new Vector3(0.5f, 0.25f, 0.5f);
                    if (!TryScoreCandidate(ctx, look, out _)) continue;
                    bool overlaps = false;
                    for (int dx = -1; dx <= 0 && !overlaps; dx++)
                        for (int dy = 0; dy < size.Y && !overlaps; dy++)
                            if (OverlapsPlayerBody(main, ctx, origin + new Vector3I(dx, dy, 0)))
                                overlaps = true;
                    if (overlaps) continue;
                    if (!PlacedHouseItem.FloorFits(main, origin, size)) continue;
                    _targets.Add(origin);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPigronata(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    if (!IsSolidFloorCell(tool, main, pos + Vector3I.Down)) continue;
                    if (!HasVerticalClearance(tool, pos, 3)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos) || OverlapsPlayerBody(main, ctx, pos + Vector3I.Up)) continue;
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepLawnMower(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    if (Blocks.Id(model) is not ("Grass" or "HallowedGrass")) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    // ── Shared Utilities ─────────────────────────────────────────────────────────

    private static bool IsOccupiedByPlacedObject(Main main, Vector3I cell) =>
        PlacedHouseItem.DoorAt(main, cell) != null ||
        PlacedHouseItem.FloorAt(main, cell) != null ||
        PlacedChest.At(main, cell) != null ||
        PlacedHouseItem.CrateAt(main, cell) != null ||
        PlacedHouseItem.BannerAt(main, cell) != null;

    private static bool TryPickBestByRay(
        List<Vector3I> candidates,
        in AimContext ctx,
        out Vector3I best,
        float minCosFov = DefaultMinCosFov,
        bool useDepthHint = true)
    {
        best = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 center = (Vector3)candidates[i] + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, center, out float score, minCosFov, useDepthHint))
                continue;
            if (!found || score < bestScore)
            {
                found = true;
                bestScore = score;
                best = candidates[i];
            }
        }
        return found;
    }
}
