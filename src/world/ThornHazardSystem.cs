using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Runtime thorn hazards mapped from vanilla Player.ApplyTouchDamage, Liquid/LavaCheck
/// tileLavaDeath, WorldGen tile 655 cleanup and WorldGen.SpawnPlanteraThorns.
///
/// 2D -> 3D mapping notes:
/// - Vanilla WorldGen.SpawnPlanteraThorns' 2D cardinal directions map to a vertical 3D
///   plane containing Y: each line picks XY or YZ as its constant plane, keeping vanilla's
///   50/50 horizontal/vertical start, 50/50 signs, and 1/5 perpendicular switch (vertical
///   always swaps with the line's fixed horizontal axis). Placement starts at the hook cell
///   and only fills empty cells.
/// - "tile below/overlapping player" maps to the player's capsule overlapping a voxel cell.
/// - Tile contact damage uses Main.DamageVar(TouchDamageImmediate, 0 - luck) and its own
///   40-tick cooldown (20 ticks when the hit rounds/lands at 1 net damage) instead of the
///   general damage invulnerability timer, matching ImmunityCooldownID.
/// - Lava contact checks the voxel cell against both simulated and static fluid volumes.
/// </summary>
public partial class ThornHazardSystem : Node
{
    private enum RemovalCause
    {
        PlanteraAbsent,
        Lava,
        PlayerTouch,
    }

    private const double InitialLoadedScanDelaySeconds = 0.75;
    private const int InitialLoadedScanRadiusXZ = 32;
    private const int InitialLoadedScanRadiusY = 48;

    public Main? MainScene { get; set; }
    /// <summary>Tests can freeze background cleanup while driving deterministic helpers.</summary>
    public bool SimulationEnabled { get; set; } = true;
    public bool InitialLoadedScanDone => _initialLoadedScanDone;
    public int InitialLoadedScanCellsDiscovered { get; private set; }
    public int TrackedThornCellCount => _thorns.Count;
    public int TrackedPlanteraThornCount => _planteraThorns.Count;
    public int TotalLavaThornRemovals { get; private set; }
    public int TotalPlanteraThornsAutoRemoved { get; private set; }
    public int TotalPlanteraThornsSpawned { get; private set; }
    public int TotalTouchThornRemovals { get; private set; }

    private readonly HashSet<Vector3I> _thorns = new();
    private readonly HashSet<Vector3I> _planteraThorns = new();
    private readonly List<Vector3I> _scratch = new();
    private readonly List<Vector3I> _lastSpawned = new();
    private double _initialScanAccumulator;
    private bool _initialLoadedScanDone;
    private bool _stepping;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("thorn_hazards");
        // Check lava/Plantera state before FluidSystem's per-frame simulation prune.
        ProcessPriority = -1;
    }

    public override void _Process(double delta)
    {
        if (MainScene?.Terrain == null) return;
        if (MainScene.Network is { IsClient: true }) return;
        if (!_initialLoadedScanDone)
        {
            _initialScanAccumulator += delta;
            if (_initialScanAccumulator >= InitialLoadedScanDelaySeconds)
            {
                _initialScanAccumulator = 0;
                _initialLoadedScanDone = true;
                if (MainScene.Player != null)
                {
                    var center = (Vector3I)MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition).Floor();
                    InitialLoadedScanCellsDiscovered += RunInitialLoadedGridScan(center);
                }
            }
        }
        if (!SimulationEnabled) return;
        StepWorldTick();
    }

    /// <summary>Update runtime thorn tracking for any voxel edit path.</summary>
    public void NotifyBlockChanged(Vector3I cell, int newModel)
    {
        ForgetCell(cell);
        if (newModel <= 0) return;
        string blockId = Blocks.Id(newModel);
        int tileId = Blocks.TileId(blockId);
        if (!ThornRules.IsThornTile(tileId)) return;
        _thorns.Add(cell);
        if (tileId == ThornRules.PlanteraThornsTileId)
            _planteraThorns.Add(cell);
    }

    private void ForgetCell(Vector3I cell)
    {
        _thorns.Remove(cell);
        _planteraThorns.Remove(cell);
    }

    public void StepWorldTickForTest() => StepWorldTick();

    public int RunInitialLoadedGridScanForTest(Vector3I center)
    {
        _initialLoadedScanDone = true;
        int discovered = RunInitialLoadedGridScan(center);
        InitialLoadedScanCellsDiscovered += discovered;
        return discovered;
    }

    /// <summary>One-time discovery of thorns already present in loaded chunks/saves.</summary>
    private int RunInitialLoadedGridScan(Vector3I center)
    {
        if (MainScene?.Terrain == null) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        var min = center - new Vector3I(InitialLoadedScanRadiusXZ, InitialLoadedScanRadiusY,
            InitialLoadedScanRadiusXZ);
        var size = new Vector3I(InitialLoadedScanRadiusXZ * 2 + 1,
            InitialLoadedScanRadiusY * 2 + 1, InitialLoadedScanRadiusXZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        tool.Copy(min, buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        int discovered = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, (uint)VoxelBuffer.ChannelId.ChannelType);
                    if (model <= 0) continue;
                    int tileId = Blocks.TileId(Blocks.Id(model));
                    if (!ThornRules.IsThornTile(tileId)) continue;
                    var cell = min + new Vector3I(x, y, z);
                    bool added = _thorns.Add(cell);
                    if (tileId == ThornRules.PlanteraThornsTileId)
                        _planteraThorns.Add(cell);
                    if (added) discovered++;
                }
        return discovered;
    }

    private void StepWorldTick()
    {
        if (MainScene?.Terrain == null || _stepping || _thorns.Count == 0) return;
        if (MainScene.Network is { IsClient: true }) return;
        _stepping = true;
        try
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return;
            bool planteraAlive = HasActivePlantera();
            _scratch.Clear();
            foreach (var cell in _thorns) _scratch.Add(cell);
            foreach (var cell in _scratch)
            {
                int model = (int)tool.GetVoxel(cell);
                if (model <= 0)
                {
                    ForgetCell(cell);
                    continue;
                }
                string blockId = Blocks.Id(model);
                int tileId = Blocks.TileId(blockId);
                if (!ThornRules.IsThornTile(tileId))
                {
                    ForgetCell(cell);
                    continue;
                }
                if (tileId == ThornRules.PlanteraThornsTileId && !planteraAlive)
                {
                    DestroyThornAt(tool, cell, model, blockId, tileId, RemovalCause.PlanteraAbsent);
                    continue;
                }
                if (ThornRules.HasLavaDeath(tileId) && IsLavaAtCell(cell))
                    DestroyThornAt(tool, cell, model, blockId, tileId, RemovalCause.Lava);
            }
        }
        finally
        {
            _stepping = false;
        }
    }

    private bool HasActivePlantera()
    {
        var tree = MainScene?.GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && boss.TypeId == "Plantera" && !boss.IsDead) return true;
        }
        return false;
    }

    private bool IsLavaAtCell(Vector3I cell)
    {
        if (MainScene?.FluidSystem == null || MainScene.Terrain == null) return false;
        Vector3 world = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        return MainScene.FluidSystem.GetFluidAt(world) == FluidType.Lava;
    }

    /// <summary>Called by FluidSystem before its prune step can discard lava occupying a thorn cell.</summary>
    public bool TryDestroyThornByLava(VoxelTool tool, Vector3I cell)
    {
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int tileId = Blocks.TileId(blockId);
        if (!ThornRules.IsThornTile(tileId) || !ThornRules.HasLavaDeath(tileId)) return false;
        DestroyThornAt(tool, cell, model, blockId, tileId, RemovalCause.Lava);
        return true;
    }

    public bool DestroyThornByTouch(VoxelTool tool, Vector3I cell)
    {
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int tileId = Blocks.TileId(blockId);
        if (!ThornRules.IsThornTile(tileId)) return false;
        DestroyThornAt(tool, cell, model, blockId, tileId, RemovalCause.PlayerTouch);
        return true;
    }

    private void DestroyThornAt(VoxelTool tool, Vector3I cell, int model, string blockId, int tileId,
        RemovalCause cause)
    {
        tool.SetVoxel(cell, 0);
        ForgetCell(cell);
        MainScene?.MiningSystem?.ClearBlockDamage(cell);
        MainScene?.Persistence?.RecordVoxelEdit(cell, 0);
        MainScene?.Network?.NotifyLocalVoxelEdit(cell, 0);
        // Notify all systems through the existing central voxel-change notification path.
        MainScene?.MossSystem?.NotifyBlockChanged(cell, 0);
        if (MainScene?.Terrain != null)
        {
            Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
            SoundManager.PlayTileImpact(tileId, true, center);
            MiningDust.Spawn(MainScene!, center, tileId, true, blockId);
        }
        switch (cause)
        {
            case RemovalCause.Lava:
                TotalLavaThornRemovals++;
                break;
            case RemovalCause.PlanteraAbsent:
                TotalPlanteraThornsAutoRemoved++;
                break;
            case RemovalCause.PlayerTouch:
                TotalTouchThornRemovals++;
                break;
        }
    }

    public IReadOnlyList<Vector3I> LastSpawnedPlanteraThorns => _lastSpawned;

    public string[] GetLastSpawnedPlanteraThornsForTest()
    {
        var result = new string[_lastSpawned.Count];
        for (int i = 0; i < result.Length; i++)
        {
            Vector3I cell = _lastSpawned[i];
            result[i] = $"{cell.X},{cell.Y},{cell.Z}";
        }
        return result;
    }

    public int SpawnPlanteraThornsAt(Vector3 worldPosition) =>
        SpawnPlanteraThornsAtInternal(worldPosition, -1, -1, -1);

    /// <summary>Deterministic test entry point matching WorldGen.SpawnPlanteraThorns counts.</summary>
    public int SpawnPlanteraThornsAtForTest(Vector3 worldPosition, int forcedLineCount, int forcedLineLength,
        int seed) =>
        SpawnPlanteraThornsAtInternal(worldPosition, forcedLineCount, forcedLineLength, seed);

    private int SpawnPlanteraThornsAtInternal(Vector3 worldPosition, int forcedLineCount,
        int forcedLineLength, int seed)
    {
        if (MainScene?.Terrain == null) return 0;
        if (MainScene.Network is { IsClient: true }) return 0;
        int thornModel = Blocks.Model("PlanteraThorns");
        if (thornModel <= 0) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;

        System.Random? rng = seed >= 0 ? new System.Random(seed) : null;
        int Next(int minInclusive, int maxExclusive) => rng != null
            ? rng.Next(minInclusive, maxExclusive)
            : GD.RandRange(minInclusive, maxExclusive - 1);

        Vector3 local = MainScene.Terrain.ToLocal(worldPosition);
        var origin = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int lineCount = forcedLineCount > 0
            ? forcedLineCount
            : Next(ThornRules.PlanteraThornMinLines, ThornRules.PlanteraThornMaxLinesExclusive);
        _lastSpawned.Clear();
        int placed = 0;
        for (int line = 0; line < lineCount; line++)
        {
            int length = forcedLineLength > 0
                ? forcedLineLength
                : Next(ThornRules.PlanteraThornMinLength, ThornRules.PlanteraThornMaxLengthExclusive);
            Vector3I cell = origin;
            // Vanilla initial branch/sign order: horizontal (50%) / vertical (50%), then sign.
            bool vertical = Next(0, 2) != 0;
            int sign = Next(0, 2) == 0 ? 1 : -1;
            // 3D extension: map vanilla 2D horizontal onto X (XY plane) or Z (YZ plane)
            // for the whole line; vertical Y stays the gravity axis.
            bool useZAxis = Next(0, 2) != 0;
            ThornRules.GridStep startStep = ThornRules.InitialPlanteraThornDirection(vertical, sign, useZAxis);
            Vector3I dir = new(startStep.X, startStep.Y, startStep.Z);
            for (int remaining = length; remaining > 0; remaining--)
            {
                if ((int)tool.GetVoxel(cell) == 0 &&
                    tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One)))
                {
                    tool.SetVoxel(cell, (ulong)thornModel);
                    MainScene.MiningSystem?.ClearBlockDamage(cell);
                    MainScene.Persistence?.RecordVoxelEdit(cell, thornModel);
                    MainScene.Network?.NotifyLocalVoxelEdit(cell, thornModel);
                    MainScene.MossSystem?.NotifyBlockChanged(cell, thornModel);
                    _thorns.Add(cell);
                    _planteraThorns.Add(cell);
                    _lastSpawned.Add(cell);
                    placed++;
                }
                cell += dir;
                // Vanilla consumes the 1/5 switch roll after every move, including the last
                // iteration of the while loop; preserve that RNG stream behavior.
                if (Next(0, ThornRules.PlanteraThornDirectionChangeDenominator) == 0)
                {
                    ThornRules.GridStep nextStep = ThornRules.PerpendicularPlanteraThornDirection(
                        new ThornRules.GridStep(dir.X, dir.Y, dir.Z),
                        Next(0, 2) == 0 ? 1 : -1, useZAxis);
                    dir = new Vector3I(nextStep.X, nextStep.Y, nextStep.Z);
                }
            }
        }
        TotalPlanteraThornsSpawned += placed;
        return placed;
    }
}
