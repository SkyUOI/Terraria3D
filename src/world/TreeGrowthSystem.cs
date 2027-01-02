using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla WorldGen.UpdateWorld / AttemptToGrowTreeFromSapling growth mapped to 3D voxels.
/// Tracks saplings planted at runtime and discovers persisted/chunk-loaded saplings from
/// loaded voxel buffers. Growth timing and tree shape use deterministic hashes of
/// (world seed, cell) so post-chunk regeneration is stable and testable. Every tree voxel
/// mutation is persisted and broadcast through the normal voxel-edit pipeline.
/// </summary>
public partial class TreeGrowthSystem : Node
{
    private const double TickSeconds = 0.5;
    private const double InitialScanDelaySeconds = 0.75;
    private const double RescanIntervalSeconds = 4.0;
    private const int InitialScanRadiusXZ = 24;
    private const int InitialScanRadiusY = 48;
    private const int RescanRadiusXZ = 10;
    private const int RescanRadiusY = 24;

    public Main? MainScene { get; set; }
    public bool SimulationEnabled { get; set; } = true;
    /// <summary>Test hook: schedule next growth tick immediately (delay 1).</summary>
    public bool GrowthRollZeroForTest { get; set; }
    public int TotalGrowthAttempts { get; private set; }
    public int TotalTreesGrown { get; private set; }
    public int TotalSaplingKills { get; private set; }
    public int SimulationSteps { get; private set; }
    public int WorldTick { get; private set; }
    public int TrackedSaplingCount => _saplings.Count;
    public bool InitialLoadedScanDone => _initialScanDone;
    public int InitialLoadedScanCellsDiscovered { get; private set; }
    public int RescanDiscoveries { get; private set; }
    public int LastGrownHeight { get; private set; }
    public string LastGrownTrunkId { get; private set; } = string.Empty;
    public string LastGrownProfileBlockId { get; private set; } = string.Empty;
    public string LastGrowthFailureReason { get; private set; } = string.Empty;

    private readonly HashSet<Vector3I> _saplings = new();
    private readonly Dictionary<Vector3I, int> _dueTicks = new();
    private readonly List<Vector3I> _scratch = new();
    private double _tickAccumulator;
    private double _initialScanAccumulator;
    private double _rescanAccumulator;
    private bool _initialScanDone;
    private bool _stepping;

    private static readonly Vector3I[] HorizontalDirs =
        [Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];

    private static readonly Vector3I[] WallDirs =
        [Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("tree_growth");
    }

    public override void _Process(double delta)
    {
        if (!SimulationEnabled || _stepping || MainScene?.Terrain == null) return;
        if (MainScene.Network is { IsClient: true }) return;
        if (MainScene.Player == null || !MainScene.Player.Enable) return;
        Vector3I center = (Vector3I)MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition).Floor();
        if (!_initialScanDone)
        {
            _initialScanAccumulator += delta;
            if (_initialScanAccumulator >= InitialScanDelaySeconds)
            {
                _initialScanAccumulator = 0;
                _initialScanDone = true;
                InitialLoadedScanCellsDiscovered += DiscoverLoadedSaplings(center,
                    InitialScanRadiusXZ, InitialScanRadiusY);
            }
        }
        else
        {
            _rescanAccumulator += delta;
            if (_rescanAccumulator >= RescanIntervalSeconds)
            {
                _rescanAccumulator = 0;
                RescanDiscoveries += DiscoverLoadedSaplings(center, RescanRadiusXZ, RescanRadiusY);
            }
        }
        _tickAccumulator += delta;
        int steps = 0;
        while (_tickAccumulator >= TickSeconds && steps++ < 4)
        {
            _tickAccumulator -= TickSeconds;
            StepWorldTick();
        }
        if (_tickAccumulator > TickSeconds * 2) _tickAccumulator = 0;
    }

    /// <summary>Track/untrack one voxel edit from placement, mining, growth or network apply.</summary>
    public void NotifyBlockChanged(Vector3I cell, int newModel)
    {
        _saplings.Remove(cell);
        _dueTicks.Remove(cell);
        if (newModel <= 0 || !SaplingRules.TryGetProfileForModel(newModel, out var profile)) return;
        if (!_saplings.Add(cell)) return;
        ScheduleGrowth(cell, profile);
    }

    private void ScheduleGrowth(Vector3I cell, SaplingProfile profile)
    {
        bool underground = IsUnderground(cell);
        int delay = GrowthRollZeroForTest
            ? 1
            : SaplingRules.GrowthDelayTicks(profile, cell, WorldPlan.Seed, underground);
        _dueTicks[cell] = WorldTick + Math.Max(1, delay);
    }

    private static bool IsUnderground(Vector3I cell) =>
        cell.Y < BiomeDetector.GetSurfaceHeight(cell.X, cell.Z);

    public bool IsUndergroundCellForTest(Vector3I cell) => IsUnderground(cell);

    private static int CompareCells(Vector3I a, Vector3I b)
    {
        int c = a.X.CompareTo(b.X);
        if (c != 0) return c;
        c = a.Y.CompareTo(b.Y);
        return c != 0 ? c : a.Z.CompareTo(b.Z);
    }

    private int DiscoverLoadedSaplings(Vector3I center, int radiusXZ, int radiusY)
    {
        if (MainScene?.Terrain == null) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        var min = center - new Vector3I(radiusXZ, radiusY, radiusXZ);
        var size = new Vector3I(radiusXZ * 2 + 1, radiusY * 2 + 1, radiusXZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        tool.Copy(min, buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int discovered = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0 || !SaplingRules.TryGetProfileForModel(model, out var profile))
                        continue;
                    var cell = min + new Vector3I(x, y, z);
                    if (_saplings.Add(cell))
                    {
                        ScheduleGrowth(cell, profile);
                        discovered++;
                    }
                }
        return discovered;
    }

    /// <summary>Test hook: run one vanilla-style random tile update tick over tracked saplings.</summary>
    public void StepWorldTickForTest() => StepWorldTick();

    public int RunInitialLoadedGridScanForTest(Vector3I center)
    {
        int discovered = DiscoverLoadedSaplings(center, InitialScanRadiusXZ, InitialScanRadiusY);
        InitialLoadedScanCellsDiscovered += discovered;
        _initialScanDone = true;
        return discovered;
    }

    public int DiscoverLoadedSaplingsForTest(Vector3I center, int radiusXZ, int radiusY) =>
        DiscoverLoadedSaplings(center, radiusXZ, radiusY);

    public bool IsTrackedSaplingForTest(Vector3I cell) => _saplings.Contains(cell);

    public bool ProcessSaplingAtForTest(Vector3I cell, bool force = true)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return ProcessSaplingAt(tool, cell, force);
    }

    public bool GrowSaplingForTest(Vector3I cell) => ProcessSaplingAtForTest(cell, force: true);

    /// <summary>
    /// Vanilla WorldGen.AttemptToGrowTreeFromSapling / TryGrowingTreeByType called by
    /// Fertilizer (Projectile 1019, addon 0) and Super Fertilizer (Projectile 1051,
    /// addon 15). ignoreWalls matches vanilla's ignoreWalls:true from the projectile path.
    /// </summary>
    public bool TryInstantGrowSapling(VoxelTool tool, Vector3I cell, int treeHeightAddon, bool ignoreWalls)
    {
        var main = MainScene;
        if (main?.Terrain == null || main.Network is { IsClient: true }) return false;
        int model = (int)tool.GetVoxel(cell);
        if (!SaplingRules.TryGetProfileForModel(model, out var profile))
        {
            _saplings.Remove(cell);
            _dueTicks.Remove(cell);
            return false;
        }
        int groundModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel)) return false;
        int groundTile = Blocks.TileId(Blocks.Id(groundModel));
        if (profile.TileId == SaplingRules.SaplingsTileId &&
            !SaplingRules.GroundMatches(profile, groundTile))
            return false;
        int height = SaplingRules.DeterministicTreeHeight(profile, cell, WorldPlan.Seed,
            Math.Max(0, treeHeightAddon));
        TotalGrowthAttempts++;
        if (!CanGrowAt(main, tool, cell, profile, height, ignoreWalls) ||
            !GrowTreeAt(main, tool, cell, profile, height))
        {
            LastGrowthFailureReason = string.IsNullOrEmpty(LastGrowthFailureReason)
                ? "instant-growth-failed" : LastGrowthFailureReason;
            return false;
        }
        return true;
    }

    public bool TryInstantGrowSaplingForTest(Vector3I cell, int treeHeightAddon = 0, bool ignoreWalls = true)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        return tool != null && TryInstantGrowSapling(tool, cell, treeHeightAddon, ignoreWalls);
    }

    private void StepWorldTick()
    {
        if (MainScene?.Terrain == null) return;
        SimulationSteps++;
        WorldTick++;
        if (_saplings.Count == 0) return;
        _stepping = true;
        try
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return;
            _scratch.Clear();
            _scratch.AddRange(_saplings);
            _scratch.Sort(CompareCells);
            foreach (var cell in _scratch)
            {
                if (!GodotObject.IsInstanceValid(this)) return;
                if (!_saplings.Contains(cell)) continue;
                ProcessSaplingAt(tool, cell, force: false);
            }
        }
        finally
        {
            _stepping = false;
        }
    }

    private bool ProcessSaplingAt(VoxelTool tool, Vector3I cell, bool force)
    {
        var main = MainScene;
        if (main?.Terrain == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (!SaplingRules.TryGetProfileForModel(model, out var profile))
        {
            _saplings.Remove(cell);
            _dueTicks.Remove(cell);
            return false;
        }
        int groundModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel))
        {
            KillSapling(main, tool, cell, profile);
            return false;
        }
        int groundTile = Blocks.TileId(Blocks.Id(groundModel));
        if (profile.TileId == SaplingRules.SaplingsTileId &&
            !SaplingRules.GroundMatches(profile, groundTile))
        {
            // Vanilla Check1x2 tile 20 style mismatch kills the sapling.
            KillSapling(main, tool, cell, profile);
            return false;
        }
        if (!force && _dueTicks.TryGetValue(cell, out int due) && WorldTick < due)
            return false;
        TotalGrowthAttempts++;
        int height = SaplingRules.DeterministicTreeHeight(profile, cell, WorldPlan.Seed);
        if (!CanGrowAt(main, tool, cell, profile, height) ||
            !GrowTreeAt(main, tool, cell, profile, height))
        {
            if (!force)
            {
                int delay = GrowthRollZeroForTest
                    ? 1
                    : SaplingRules.GrowthDelayTicks(profile, cell, WorldPlan.Seed, IsUnderground(cell));
                _dueTicks[cell] = WorldTick + Math.Max(1, delay);
            }
            return false;
        }
        return true;
    }

    private bool CanGrowAt(Main main, VoxelTool tool, Vector3I cell, SaplingProfile profile, int height,
        bool ignoreWalls = false)
    {
        LastGrowthFailureReason = string.Empty;
        int groundModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel))
        {
            LastGrowthFailureReason = "ground-not-solid";
            return false;
        }
        int groundTile = Blocks.TileId(Blocks.Id(groundModel));
        if (!SaplingRules.GroundMatches(profile, groundTile))
        {
            LastGrowthFailureReason = "ground-mismatch";
            return false;
        }
        if (SaplingRules.RequiresUnderground(profile) && !IsUnderground(cell))
        {
            LastGrowthFailureReason = "not-underground";
            return false;
        }
        if (!ignoreWalls && !WallMatches(main, cell, profile))
        {
            LastGrowthFailureReason = "wall";
            return false;
        }
        bool sideGround = false;
        foreach (var dir in HorizontalDirs)
        {
            int sideModel = (int)tool.GetVoxel(cell + Vector3I.Down + dir);
            if (sideModel <= 0 || !Blocks.IsFullSolidModel(sideModel)) continue;
            if (SaplingRules.SideGroundMatches(profile, Blocks.TileId(Blocks.Id(sideModel))))
            {
                sideGround = true;
                break;
            }
        }
        if (!sideGround)
        {
            LastGrowthFailureReason = "side-ground";
            return false;
        }
        if (HasLiquidAt(main, cell) || HasLiquidAt(main, cell + Vector3I.Up))
        {
            LastGrowthFailureReason = "liquid";
            return false;
        }
        int clearance = height + profile.TopPadding;
        for (int dy = 0; dy < clearance; dy++)
            for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    var pos = cell + new Vector3I(dx, dy, dz);
                    if (pos == cell) continue;
                    int m = (int)tool.GetVoxel(pos);
                    if (m != 0 && !Blocks.IsCuttableModel(m))
                    {
                        LastGrowthFailureReason = $"clearance {pos} model={m} {Blocks.Id(m)}";
                        return false;
                    }
                }
        return true;
    }

    private static bool HasLiquidAt(Main main, Vector3I cell)
    {
        if (main.FluidSystem == null || main.Terrain == null) return false;
        Vector3 center = main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        return main.FluidSystem.GetFluidAt(center) != FluidType.None ||
            main.FluidSystem.GetSimulationLevelAt(center) > 0;
    }

    private static bool WallMatches(Main main, Vector3I cell, SaplingProfile profile)
    {
        var walls = main.Walls;
        if (walls == null) return true;
        // Vanilla checks the background wall behind the sapling; 3D walls mount on solid
        // faces, so test ground-top and the four horizontal face neighbours.
        var candidates = new List<(Vector3I Solid, Vector3I Normal)>
        {
            (cell + Vector3I.Down, Vector3I.Up),
        };
        foreach (var dir in WallDirs)
            candidates.Add((cell + dir, -dir));
        foreach (var (solid, normal) in candidates)
        {
            string wallId = walls.GetWallId(solid, normal);
            if (string.IsNullOrEmpty(wallId)) continue;
            int wallType = WallCatalog.TryGetWallId(wallId, out int parsed) ? parsed : 0;
            if (wallType != 0 && !SaplingRules.WallMatches(profile, wallType))
                return false;
        }
        return true;
    }

    private bool GrowTreeAt(Main main, VoxelTool tool, Vector3I cell, SaplingProfile profile, int height)
    {
        int trunkModel = Blocks.Model(profile.TrunkBlockId);
        int leavesModel = Blocks.Model(profile.LeavesBlockId);
        if (trunkModel <= 0 || leavesModel <= 0) return false;
        // Vanilla GrowPalmTree tile 323: bottom cell frameX 66 blocks CanKillTile/
        // DeActive below; upper trunk cells use non-blocking frames (alias model).
        int upperTrunkModel = trunkModel;
        if (profile.PalmTree)
        {
            int palmFrame = Blocks.FrameVariantModel(profile.TrunkBlockId,
                TileFrameKind.TreeBranchOrRoot);
            if (palmFrame > 0) upperTrunkModel = palmFrame;
        }
        for (int dy = 0; dy < height; dy++)
        {
            var trunkCell = new Vector3I(cell.X, cell.Y + dy, cell.Z);
            int trunkCellModel = profile.PalmTree && dy > 0 ? upperTrunkModel : trunkModel;
            if (!SetTreeVoxel(main, tool, trunkCell, trunkCellModel)) return false;
        }
        int topY = cell.Y + height - 1;
        if (profile.PalmTree)
            StampPalmCanopy(main, tool, cell, topY, profile, leavesModel);
        else if (profile.Kind == SaplingKind.Snow)
            StampPineCanopy(main, tool, cell, topY, profile, leavesModel);
        else
            StampRoundCanopy(main, tool, cell, topY, profile, leavesModel);
        LastGrownHeight = height;
        LastGrownTrunkId = profile.TrunkBlockId;
        LastGrownProfileBlockId = profile.BlockId;
        TotalTreesGrown++;
        _saplings.Remove(cell);
        _dueTicks.Remove(cell);
        return true;
    }

    private static void StampRoundCanopy(Main main, VoxelTool tool, Vector3I baseCell, int topY,
        SaplingProfile profile, int leavesModel)
    {
        int radius = 2;
        int leafFrameX = Blocks.TileId(Blocks.Id(leavesModel)) == 323 ? 88 : 22;
        int leafFrameY = leafFrameX == 22 ? 200 : 0;
        // Crown occupies topY-2..topY+2 with x/z radius 2 matching vanilla EmptyTileCheck width.
        for (int dy = -2; dy <= 2; dy++)
        {
            int layerRadius = dy == 2 ? 1 : (dy == -2 ? radius - 1 : radius);
            for (int dz = -layerRadius; dz <= layerRadius; dz++)
                for (int dx = -layerRadius; dx <= layerRadius; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int dist = dx * dx + dz * dz;
                    if (dist > layerRadius * layerRadius) continue;
                    uint h = SaplingRules.HashCell(
                        new Vector3I(baseCell.X + dx, topY + dy, baseCell.Z + dz),
                        WorldPlan.Seed, 0xC0A7u);
                    if (dy == -2 && (dx * dx + dz * dz) > 2 && (h & 1u) == 0) continue;
                    if (dy == 2 && (dx * dx + dz * dz) > 1) continue;
                    var pos = new Vector3I(baseCell.X + dx, topY + dy, baseCell.Z + dz);
                    if (pos.X == baseCell.X && pos.Z == baseCell.Z && pos.Y <= topY) continue;
                    SetTreeVoxel(main, tool, pos, leavesModel, overwriteAirOnly: true,
                        frameX: leafFrameX, frameY: leafFrameY);
                }
        }
    }

    private static void StampPineCanopy(Main main, VoxelTool tool, Vector3I baseCell, int topY,
        SaplingProfile profile, int leavesModel)
    {
        int leafFrameX = Blocks.TileId(Blocks.Id(leavesModel)) == 323 ? 88 : 22;
        int leafFrameY = leafFrameX == 22 ? 200 : 0;
        for (int dy = -3; dy <= 1; dy++)
        {
            int fromTop = 1 - dy;
            int r = fromTop switch
            {
                0 => 0,
                <= 2 => 1,
                <= 4 => 2,
                _ => 1,
            };
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx == 0 && dz == 0 && dy < 1) continue;
                    if (dx * dx + dz * dz > r * r + 1) continue;
                    SetTreeVoxel(main, tool, new Vector3I(baseCell.X + dx, topY + dy, baseCell.Z + dz),
                        leavesModel, overwriteAirOnly: true, frameX: leafFrameX, frameY: leafFrameY);
                }
        }
    }

    private static void StampPalmCanopy(Main main, VoxelTool tool, Vector3I baseCell, int topY,
        SaplingProfile profile, int leavesModel)
    {
        int leafFrameX = Blocks.TileId(Blocks.Id(leavesModel)) == 323 ? 88 : 22;
        int leafFrameY = leafFrameX == 22 ? 200 : 0;
        for (int dy = 0; dy >= -2; dy--)
        {
            int r = dy == 0 ? 2 : (dy == -1 ? 3 : 1);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int dist = Math.Abs(dx) + Math.Abs(dz);
                    if (dist > r + 1) continue;
                    if (dy == -2 && dist > 2) continue;
                    if (dy == -1 && dist > 3) continue;
                    SetTreeVoxel(main, tool,
                        new Vector3I(baseCell.X + dx, topY + dy, baseCell.Z + dz),
                        leavesModel, overwriteAirOnly: true, frameX: leafFrameX, frameY: leafFrameY);
                }
        }
    }

    private static bool SetTreeVoxel(Main main, VoxelTool tool, Vector3I cell, int model,
        bool overwriteAirOnly = false, int frameX = -1, int frameY = 0)
    {
        int existing = (int)tool.GetVoxel(cell);
        if (existing == model) return true;
        if (existing != 0 && !Blocks.IsCuttableModel(existing))
        {
            if (overwriteAirOnly) return false;
            return false;
        }
        main.MiningSystem?.ClearBlockDamage(cell);
        main.Wiring?.ClearInactiveBlock(cell);
        tool.SetVoxel(cell, (ulong)model);
        main.Persistence?.RecordVoxelEdit(cell, model);
        if (frameX >= 0) main.Persistence?.SetVoxelFrame(cell, frameX, frameY);
        else main.Persistence?.RemoveVoxelFrame(cell);
        main.Network?.NotifyLocalVoxelEdit(cell, model);
        main.MossSystem?.NotifyBlockChanged(cell, model);
        main.Trees?.NotifyBlockChanged(cell, model);
        return true;
    }

    private void KillSapling(Main main, VoxelTool tool, Vector3I cell, SaplingProfile profile)
    {
        main.MiningSystem?.ClearBlockDamage(cell);
        main.Wiring?.ClearInactiveBlock(cell);
        tool.SetVoxel(cell, 0);
        main.Persistence?.RecordVoxelEdit(cell, 0);
        main.Persistence?.RemoveVoxelFrame(cell);
        main.Network?.NotifyLocalVoxelEdit(cell, 0);
        main.MossSystem?.NotifyBlockChanged(cell, 0);
        _saplings.Remove(cell);
        _dueTicks.Remove(cell);
        TotalSaplingKills++;
    }
}
