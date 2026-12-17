using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Runtime progression node for WLD-03: exposes the deterministic WorldPlan to gameplay/tests,
/// applies the Hardmode V-strip to already-loaded terrain (new chunks are converted by Generator)
/// and runs deterministic local biome spread around the player.
/// </summary>
public partial class WorldProgress : Node
{
    private Main? _main;
    private readonly Queue<(Vector3I Cell, string Biome)> _pendingVStrip = new();
    private readonly HashSet<Vector3I> _queuedVStrip = new();
    private bool _hardmodeApplied;
    private double _spreadTimer;
    private int _spreadTick;

    public bool HardmodeApplied => _hardmodeApplied;
    public int HardmodeConvertedCells { get; private set; }
    public int SpreadConvertedCells { get; private set; }
    public int SpreadTicks => _spreadTick;
    public int PendingVStripCount => _pendingVStrip.Count;

    public int PlanSeed => WorldPlan.Seed;
    public string PlanEvil => WorldPlan.Evil;
    public bool PlanHardmodeActive => WorldPlan.HardmodeActive;
    public Vector2I AetherSite => new(WorldPlan.AetherX, WorldPlan.AetherZ);
    public int AetherCenterY => WorldPlan.AetherCenterY;
    public int AetherRadiusXZ => WorldPlan.AetherRadiusXZ;
    public int AetherRadiusY => WorldPlan.AetherRadiusY;
    public Vector2I DungeonSite => new(WorldPlan.DungeonX, WorldPlan.DungeonZ);
    public Vector2I TempleSite => new(WorldPlan.TempleX, WorldPlan.TempleZ);
    public Vector2I CorruptionSite => new(WorldPlan.CorruptionX, WorldPlan.CorruptionZ);
    public Vector2I CrimsonSite => new(WorldPlan.CrimsonX, WorldPlan.CrimsonZ);
    public Vector2I PondSite => new(WorldPlan.PondX, WorldPlan.PondZ);
    public Vector2I SkyIslandSite => new(WorldPlan.SkyIslandX, WorldPlan.SkyIslandZ);
    public int VSurfaceHalfWidth => WorldPlan.VSurfaceHalfWidth;
    public int VDepth => WorldPlan.VDepth;
    public int VHallowSide => WorldPlan.VHallowSide;
    public int VEvilSide => WorldPlan.VEvilSide;
    public int OceanStartX => WorldPlan.OceanStartX;
    public int OceanBandWidthVoxels => WorldPlan.OceanBandWidthVoxels;
    public bool IsInOceanBand(int voxelX) => WorldPlan.IsInOceanBandVoxelX(voxelX);

    public override void _Ready()
    {
        base._Ready();
        _main = GetParent() as Main;
    }

    public string ConvertBlockForBiome(string blockId, string biome) =>
        WorldPlan.ConvertBlockId(blockId, biome);

    public int GetSurfaceHeightAt(int x, int z) => BiomeDetector.GetSurfaceHeight(x, z);

    public string GetBlockIdForModel(int model) => Blocks.Id(model);

    public int SpreadAroundCells(Vector3I center, int radius, int maxCells = 64) =>
        SpreadAround(center, radius, maxCells, sample: false);

    public string GetHardmodeBiomeAtCell(int x, int y, int z, int surfaceY) =>
        WorldPlan.IsHardmodeArmCell(x, y, z, surfaceY, out string biome) ? biome : string.Empty;

    public override void _Process(double delta)
    {
        if (_main == null) _main = GetParent() as Main;
        if (_main == null) return;
        if (_main.IsHardmode && !_hardmodeApplied)
            ApplyHardmodeNow();
        if (_pendingVStrip.Count > 0 && _main.Terrain != null)
            ProcessPendingVStrip(320);
        if (!WorldPlan.HardmodeActive || _main.Terrain == null || _main.Player == null) return;
        _spreadTimer += delta;
        if (_spreadTimer >= 1.25)
        {
            _spreadTimer = 0;
            SpreadStep(6);
        }
    }

    /// <summary>Activate Hardmode progression and start converting the loaded V-strip cells.</summary>
    public void ApplyHardmodeNow()
    {
        WorldPlan.HardmodeActive = true;
        _hardmodeApplied = true;
        if (_main?.Persistence != null) _main.Persistence.IsHardmode = true;
        BuildVStripQueue();
        if (_main?.Terrain != null) ProcessPendingVStrip(800);
    }

    private void BuildVStripQueue()
    {
        _pendingVStrip.Clear();
        _queuedVStrip.Clear();
        var hurts = new[] { -1, 1 };
        for (int z = WorldPlan.SpawnZ - WorldPlan.VStripHalfExtentZ; z <= WorldPlan.SpawnZ + WorldPlan.VStripHalfExtentZ; z++)
        {
            for (int depth = 0; depth <= WorldPlan.VDepth; depth++)
            {
                float arm = WorldPlan.VSurfaceHalfWidth - depth * (float)WorldPlan.VSurfaceHalfWidth / WorldPlan.VDepth;
                int center = Mathf.RoundToInt(arm);
                foreach (int side in hurts)
                {
                    string biome = side == WorldPlan.VHallowSide ? "Hallow" : WorldPlan.Evil;
                    int baseX = side * center;
                    for (int dx = -WorldPlan.VStripHalfThickness; dx <= WorldPlan.VStripHalfThickness; dx++)
                    {
                        int x = baseX + dx;
                        int surface = BiomeDetector.GetSurfaceHeight(x, z);
                        int y = surface - depth;
                        var cell = new Vector3I(x, y, z);
                        if (!_queuedVStrip.Add(cell)) continue;
                        _pendingVStrip.Enqueue((cell, biome));
                    }
                }
            }
        }
    }

    /// <summary>Process up to maxEntries queued V-strip cells; returns converted blocks.</summary>
    public int ProcessPendingVStrip(int maxEntries = 100000)
    {
        if (_main?.Terrain == null || _pendingVStrip.Count == 0) return 0;
        int converted = 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        int processed = 0;
        while (processed < maxEntries && _pendingVStrip.Count > 0)
        {
            processed++;
            var (cell, biome) = _pendingVStrip.Dequeue();
            var area = new Aabb((Vector3)cell, Vector3.One);
            if (!tool.IsAreaEditable(area)) continue;
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0) continue;
            int next = WorldPlan.ConvertModel(model, biome);
            if (next == model) continue;
            tool.SetVoxel(cell, (ulong)next);
            HardmodeConvertedCells++;
            converted++;
        }
        return converted;
    }

    /// <summary>Deterministic local Hardmode spread around the player.</summary>
    public int SpreadStep(int maxCells = 16)
    {
        if (_main?.Terrain == null || _main.Player == null || !WorldPlan.HardmodeActive) return 0;
        Vector3 local = _main.Terrain.ToLocal(_main.Player.GlobalPosition);
        var center = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        return SpreadAround(center, 18, maxCells, sample: true);
    }

    /// <summary>Spread all three Hardmode biomes around a cell. Small radii scan deterministically cell by cell.</summary>
    public int SpreadAround(Vector3I center, int radius, int maxCells = 64, bool sample = false)
    {
        if (_main?.Terrain == null || !WorldPlan.HardmodeActive) return 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        _spreadTick++;
        int converted = 0;
        if (!sample && radius <= 6)
        {
            for (int dz = -radius; dz <= radius && converted < maxCells; dz++)
                for (int dx = -radius; dx <= radius && converted < maxCells; dx++)
                    for (int dy = -radius; dy <= radius && converted < maxCells; dy++)
                    {
                        var cell = center + new Vector3I(dx, dy, dz);
                        if (TrySpreadCell(tool, cell, out _)) converted++;
                    }
            SpreadConvertedCells += converted;
            return converted;
        }

        int attempts = Math.Max(1, maxCells) * 24;
        for (int i = 0; i < attempts && converted < maxCells; i++)
        {
            uint h = WorldPlan.HashSeed(WorldPlan.Seed + _spreadTick * 131 + i, 0x5B1Du);
            int dx = (int)(h % (uint)(radius * 2 + 1)) - radius;
            int dz = (int)((h >> 10) % (uint)(radius * 2 + 1)) - radius;
            int dy = (int)((h >> 20) % 25u) - 12;
            var cell = center + new Vector3I(dx, dy, dz);
            if (TrySpreadCell(tool, cell, out _)) converted++;
        }
        SpreadConvertedCells += converted;
        return converted;
    }

    private bool TrySpreadCell(VoxelTool tool, Vector3I cell, out string targetBiome)
    {
        targetBiome = string.Empty;
        if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string id = Blocks.Id(model);
        if (!WorldPlan.IsSpreadCandidate(id)) return false;

        bool hasHallow = false, hasEvil = false;
        bool adjacentGrass = false;
        string evil = WorldPlan.Evil;
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
        foreach (var dir in dirs)
        {
            int nbModel = (int)tool.GetVoxel(cell + dir);
            if (nbModel <= 0) continue;
            string nb = Blocks.Id(nbModel);
            if (WorldPlan.IsBiomeSource(nb, "Hallow")) hasHallow = true;
            if (WorldPlan.IsBiomeSource(nb, evil)) hasEvil = true;
            if (WorldPlan.IsGrassSource(nb)) adjacentGrass = true;
        }
        bool allowDirt = id == "Dirt" && adjacentGrass;
        if (id == "Dirt" && !allowDirt) return false;

        string chosen = string.Empty;
        if (hasHallow && hasEvil)
            chosen = (_spreadTick & 1) == 0 ? "Hallow" : evil;
        else if (hasHallow) chosen = "Hallow";
        else if (hasEvil) chosen = evil;
        else return false;

        string nextId = WorldPlan.ConvertBlockId(id, chosen, allowDirt);
        if (nextId == id) return false;
        int nextModel = Blocks.Model(nextId);
        if (nextModel <= 0) return false;
        tool.SetVoxel(cell, (ulong)nextModel);
        _main?.Persistence?.RecordVoxelEdit(cell, nextModel);
        targetBiome = chosen;
        return true;
    }
}
