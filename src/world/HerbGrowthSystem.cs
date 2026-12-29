using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla WorldGen.UpdateWorld alchemy herb ticks (GrowAlch) mapped to local 3D voxel
/// cells. Tracks planted/natural herb models, validates their soil or PlanterBox/ClayPot
/// support, advances TileIDs 82 -> 83 -> 84, and persists every mutation as a voxel edit.
/// </summary>
public partial class HerbGrowthSystem : Node
{
    private const double TickSeconds = 0.5;
    private const double InitialLoadedScanDelaySeconds = 0.75;
    private const int InitialLoadedScanRadiusXZ = 32;
    private const int InitialLoadedScanRadiusY = 48;
    private const int MaxHerbUpdatesPerTick = 8;

    public Main? MainScene { get; set; }
    public bool SimulationEnabled { get; set; } = true;
    /// <summary>Test hook: make every GrowAlch Next(min,max) roll return min.</summary>
    public bool GrowthRollZeroForTest { get; set; }
    public int TotalGrowths { get; private set; }
    public int TotalKills { get; private set; }
    public int SimulationSteps { get; private set; }
    public int TrackedHerbCount => _herbs.Count;
    public bool InitialLoadedScanDone => _initialLoadedScanDone;
    public int InitialLoadedScanCellsDiscovered { get; private set; }

    private readonly HashSet<Vector3I> _herbs = new();
    private readonly List<Vector3I> _scratch = new();
    private double _tickAccumulator;
    private double _initialScanAccumulator;
    private bool _initialLoadedScanDone;
    private bool _stepping;

    public static HerbRules.HerbEnvironment EnvironmentAt(Main main, Vector3I cell)
    {
        var cycle = main.DayCycleNode;
        var events = main.WorldEvents;
        int surfaceY = BiomeDetector.GetSurfaceHeight(cell.X, cell.Z);
        bool underworld = BiomeDetector.GetDepthLayerAt(cell.X, cell.Y, cell.Z) == DepthLayer.Underworld;
        return new HerbRules.HerbEnvironment(
            DayTime: !cycle.IsNight,
            Raining: events?.IsRaining == true || cycle.RainActive,
            BloodMoon: events?.IsBloodMoon == true || cycle.BloodMoonActive,
            MoonPhase: cycle.MoonPhase,
            Minutes: cycle.Minutes,
            SurfaceY: surfaceY,
            Underworld: underworld);
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("herb_growth");
    }

    public override void _Process(double delta)
    {
        if (!SimulationEnabled || _stepping || MainScene?.Terrain == null) return;
        if (MainScene.Network is { IsClient: true }) return;
        if (MainScene.Player == null || !MainScene.Player.Enable) return;
        if (!_initialLoadedScanDone)
        {
            _initialScanAccumulator += delta;
            if (_initialScanAccumulator >= InitialLoadedScanDelaySeconds)
            {
                _initialScanAccumulator = 0;
                _initialLoadedScanDone = true;
                var center = (Vector3I)MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition).Floor();
                InitialLoadedScanCellsDiscovered += RunInitialLoadedGridScan(center);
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

    /// <summary>Update tracked herb bookkeeping for a voxel edit from any system.</summary>
    public void NotifyBlockChanged(Vector3I cell, int newModel)
    {
        _herbs.Remove(cell);
        if (newModel > 0 && Blocks.IsHerbModel(newModel)) _herbs.Add(cell);
    }

    private void StepWorldTick()
    {
        if (MainScene?.Terrain == null || _herbs.Count == 0) return;
        SimulationSteps++;
        _stepping = true;
        try
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return;
            _scratch.Clear();
            foreach (var cell in _herbs) _scratch.Add(cell);
            int attempts = Mathf.Min(MaxHerbUpdatesPerTick, _scratch.Count);
            for (int i = 0; i < attempts; i++)
            {
                Vector3I cell = _scratch[GD.RandRange(0, _scratch.Count - 1)];
                ProcessHerbAt(tool, cell);
            }
        }
        finally
        {
            _stepping = false;
        }
    }

    /// <summary>Advance one tracked herb cell using vanilla GrowAlch/CheckAlch rules.</summary>
    private void ProcessHerbAt(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        if (!Blocks.TryGetHerbVariant(model, out int style, out int stage))
        {
            _herbs.Remove(cell);
            return;
        }
        if (MainScene == null) return;
        Vector3I groundCell = cell + Vector3I.Down;
        bool hasPlanter = PlacedHouseItem.IsHerbPlanterOrPotAt(MainScene, groundCell);
        int groundModel = (int)tool.GetVoxel(groundCell);
        bool supported = hasPlanter ||
            (groundModel > 0 && Blocks.IsFullSolidModel(groundModel) &&
             HerbRules.IsSupportGroundAllowed(style, Blocks.Id(groundModel), false));
        if (!supported)
        {
            KillHerbAt(tool, cell);
            return;
        }
        // Vanilla GrowAlch liquid branch: most herbs die in liquid; only Moonglow/
        // Waterleaf survive water and Fireblossom survives lava.
        FluidType fluid = MainScene.FluidSystem?.GetFluidAt(
            MainScene.Terrain!.ToGlobal((Vector3)cell + Vector3.One * 0.5f)) ?? FluidType.None;
        if (!HerbRules.IsLiquidSurvivableForGrowth(style, fluid))
        {
            KillHerbAt(tool, cell);
            return;
        }
        var env = EnvironmentAt(MainScene, cell);
        System.Func<int, int, int> next = GrowthRollZeroForTest
            ? (min, _) => min
            : (min, max) => GD.RandRange(min, max - 1);
        int nextStage = HerbRules.AdvanceStage(stage, style, env, cell.Y, next);
        if (nextStage == stage) return;
        int nextModel = Blocks.HerbModel(style, nextStage);
        if (nextModel <= 0) return;
        tool.SetVoxel(cell, (ulong)nextModel);
        MainScene.Persistence?.RecordVoxelEdit(cell, nextModel);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, nextModel);
        MainScene.MossSystem?.NotifyBlockChanged(cell, nextModel);
        TotalGrowths++;
    }

    private void KillHerbAt(VoxelTool tool, Vector3I cell)
    {
        tool.SetVoxel(cell, 0);
        MainScene?.Persistence?.RecordVoxelEdit(cell, 0);
        MainScene?.Network?.NotifyLocalVoxelEdit(cell, 0);
        MainScene?.MossSystem?.NotifyBlockChanged(cell, 0);
        _herbs.Remove(cell);
        TotalKills++;
    }

    public int RunInitialLoadedGridScanForTest(Vector3I center)
    {
        int discovered = RunInitialLoadedGridScan(center);
        InitialLoadedScanCellsDiscovered += discovered;
        _initialLoadedScanDone = true;
        return discovered;
    }

    /// <summary>
    /// One-time discovery of herbs already present in loaded terrain (natural saves or edits
    /// applied without notifications). Copies a bounded box around the player like MossSystem.
    /// </summary>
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
                    if (model <= 0 || !Blocks.IsHerbModel(model)) continue;
                    var cell = min + new Vector3I(x, y, z);
                    if (_herbs.Add(cell)) discovered++;
                }
        return discovered;
    }

    public bool ProcessHerbAtForTest(Vector3I cell)
    {
        if (MainScene?.Terrain == null) return false;
        int before = TotalGrowths + TotalKills;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        ProcessHerbAt(tool, cell);
        return TotalGrowths + TotalKills > before;
    }

    public bool IsSupportedAtForTest(Vector3I cell)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (!Blocks.TryGetHerbVariant(model, out int style, out _)) return false;
        Vector3I ground = cell + Vector3I.Down;
        if (PlacedHouseItem.IsHerbPlanterOrPotAt(MainScene, ground)) return true;
        int groundModel = (int)tool.GetVoxel(ground);
        return groundModel > 0 && Blocks.IsFullSolidModel(groundModel) &&
            HerbRules.IsSupportGroundAllowed(style, Blocks.Id(groundModel), false);
    }
}
