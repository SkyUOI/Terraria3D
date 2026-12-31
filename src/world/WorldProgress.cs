using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Runtime progression node for WLD-03: exposes the deterministic WorldPlan to gameplay/tests,
/// applies the Hardmode V-strip to already-loaded terrain (new chunks are converted by Generator)
/// and runs deterministic chunk-level / local biome spread matching WorldGen.hardUpdateWorld:
/// infected source tiles spread within a 3-tile radius with 50% cascading conversions, while a
/// placed Sunflower blocks spread within 2 tiles and Clentaminator solutions convert areas.
/// </summary>
public partial class WorldProgress : Node
{
    public const int ChunkSize = 16;

    private Main? _main;
    private readonly Queue<(Vector3I Cell, string Biome)> _pendingVStrip = new();
    private readonly HashSet<Vector3I> _queuedVStrip = new();
    private readonly List<(Vector3I Anchor, Vector2I Cells)> _testSunflowers = [];
    private bool _hardmodeApplied;
    private double _spreadTimer;
    private int _spreadTick;

    public bool HardmodeApplied => _hardmodeApplied;
    public int HardmodeConvertedCells { get; private set; }
    public int SpreadConvertedCells { get; private set; }
    public int SpreadTicks => _spreadTick;
    public int PendingVStripCount => _pendingVStrip.Count;
    /// <summary>Maps to WorldGen.AllowedToSpreadInfections (Creative Stop Biome Spread power).</summary>
    public bool InfectionSpreadAllowed { get; set; } = true;
    public int SunflowerBlockedSpreadCells { get; private set; }
    public int SpreadCascadeConversions { get; private set; }
    public int ChunkSpreadRuns { get; private set; }
    public int ChunkSpreadSourceCells { get; private set; }
    public int AreaConvertedCells { get; private set; }
    public int AreaConvertedWalls { get; private set; }
    public int PurifiedCells { get; private set; }

    public int PlanSeed => WorldPlan.Seed;
    public string PlanEvil => WorldPlan.Evil;
    public string PlanWorldSize => WorldPlan.WorldSize;
    public bool PlanIsBounded => WorldPlan.IsBounded;
    public int PlanMacroHalfX => WorldPlan.MacroHalfX;
    public int PlanMacroHalfZ => WorldPlan.MacroHalfZ;
    public int PlanBoundHalfX => WorldPlan.BoundHalfX;
    public int PlanBoundHalfZ => WorldPlan.BoundHalfZ;
    public int PlanUnderworldBaseDepth => WorldPlan.UnderworldBaseDepth;
    public int PlanSkyIslandCount => WorldPlan.TotalSkyIslandCount;
    public int PlanSkyLakeCount => WorldPlan.TotalSkyLakeCount;
    public bool PlanHasCorruption => WorldPlan.HasCorruption;
    public bool PlanHasCrimson => WorldPlan.HasCrimson;
    public int PlanDungeonSide => WorldPlan.DungeonSide;
    public int PlanNorthFlip => WorldPlan.NorthFlip;
    public int PlanSpawnBaseY => WorldPlan.SpawnBaseY;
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
    public Vector2I SkyIsland2Site => new(WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z);
    public Vector2I SkyIsland3Site => new(WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z);
    public Vector2I SkyLakeSite => new(WorldPlan.SkyLakeX, WorldPlan.SkyLakeZ);
    public Vector2I SkyLake2Site => new(WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z);
    public Vector2I LivingTreeSite => new(WorldPlan.LivingTreeX, WorldPlan.LivingTreeZ);
    public Vector2I PyramidSite => new(WorldPlan.PyramidX, WorldPlan.PyramidZ);
    public Vector2I SwordShrineSite => new(WorldPlan.SwordShrineX, WorldPlan.SwordShrineZ);
    public Vector2I MushroomSite => new(WorldPlan.MushroomX, WorldPlan.MushroomZ);
    public Vector2I HiveSite => new(WorldPlan.HiveX, WorldPlan.HiveZ);
    public Vector2I MarbleSite => new(WorldPlan.MarbleX, WorldPlan.MarbleZ);
    public Vector2I GraniteSite => new(WorldPlan.GraniteX, WorldPlan.GraniteZ);
    public Vector2I SpiderSite => new(WorldPlan.SpiderX, WorldPlan.SpiderZ);
    public Vector2I HellFortSite => new(WorldPlan.HellFortX, WorldPlan.HellFortZ);
    public Vector2I JungleSectorSite => new((int)MathF.Round(WorldPlan.JungleSectorX), (int)MathF.Round(WorldPlan.JungleSectorZ));
    public Vector2I SnowSectorSite => new((int)MathF.Round(WorldPlan.SnowSectorX), (int)MathF.Round(WorldPlan.SnowSectorZ));
    public Vector2I DesertSectorSite => new((int)MathF.Round(WorldPlan.DesertSectorX), (int)MathF.Round(WorldPlan.DesertSectorZ));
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
    public int GetPlayableSurfaceHeightAt(int x, int z) => BiomeDetector.GetPlayableSurfaceHeight(x, z);
    public bool PlanRemixTerrain => WorldPlan.RemixTerrainActive;
    public string GetDepthLayerAtForTest(int x, int y, int z) => BiomeDetector.GetDepthLayerAt(x, y, z).ToString();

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
                        int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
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
            _main.MossSystem?.NotifyBlockChanged(cell, next);
            HardmodeConvertedCells++;
            converted++;
        }
        return converted;
    }

    /// <summary>Deterministic local Hardmode spread around the player (chunk sampling).</summary>
    public int SpreadStep(int maxCells = 16)
    {
        if (_main?.Terrain == null || _main.Player == null || !WorldPlan.HardmodeActive ||
            !InfectionSpreadAllowed) return 0;
        Vector3 local = _main.Terrain.ToLocal(_main.Player.GlobalPosition);
        var centerChunk = new Vector3I(
            Mathf.FloorToInt(local.X / ChunkSize),
            Mathf.FloorToInt(local.Y / ChunkSize),
            Mathf.FloorToInt(local.Z / ChunkSize));
        return SpreadLoadedChunksAroundPlayer(centerChunk, 1, 12, maxCells);
    }

    /// <summary>
    /// Vanilla-style chunk spread: sample source cells in a 16^3 chunk and cascade conversions
    /// within a 3-tile cube around each infected source (50% chance to continue per conversion).
    /// </summary>
    public int SpreadChunk(Vector3I chunkCoord, int maxSourceAttempts = 96, int maxConversions = 24)
    {
        if (_main?.Terrain == null || !WorldPlan.HardmodeActive || !InfectionSpreadAllowed) return 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        _spreadTick++;
        ChunkSpreadRuns++;
        int salt = unchecked(chunkCoord.X * 73856093 ^ chunkCoord.Y * 19349663 ^ chunkCoord.Z * 83492791);
        int converted = SpreadChunkInternal(tool, chunkCoord, maxSourceAttempts, maxConversions, salt);
        SpreadConvertedCells += converted;
        return converted;
    }

    public int SpreadLoadedChunksAroundPlayer(Vector3I centerChunk, int chunkRadius = 1,
        int sourceAttemptsPerChunk = 12, int maxConversions = 8)
    {
        if (_main?.Terrain == null || !WorldPlan.HardmodeActive || !InfectionSpreadAllowed) return 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        _spreadTick++;
        int converted = 0;
        int salt = 0;
        int radius = Math.Max(0, chunkRadius);
        for (int dz = -radius; dz <= radius && converted < maxConversions; dz++)
            for (int dx = -radius; dx <= radius && converted < maxConversions; dx++)
                for (int dy = -radius; dy <= radius && converted < maxConversions; dy++)
                {
                    var chunk = centerChunk + new Vector3I(dx, dy, dz);
                    converted += SpreadChunkInternal(tool, chunk, sourceAttemptsPerChunk,
                        maxConversions - converted, salt++);
                }
        SpreadConvertedCells += converted;
        return converted;
    }

    private int SpreadChunkInternal(VoxelTool tool, Vector3I chunkCoord, int maxSourceAttempts,
        int maxConversions, int salt)
    {
        if (maxSourceAttempts <= 0 || maxConversions <= 0) return 0;
        int baseX = chunkCoord.X * ChunkSize;
        int baseY = chunkCoord.Y * ChunkSize;
        int baseZ = chunkCoord.Z * ChunkSize;
        int converted = 0;
        for (int attempt = 0; attempt < maxSourceAttempts && converted < maxConversions; attempt++)
        {
            uint h = WorldPlan.HashSeed(WorldPlan.Seed + _spreadTick * 131 + salt * 977 + attempt * 17, 0x5B1Du);
            var cell = new Vector3I(baseX + (int)(h & 15u), baseY + (int)((h >> 4) & 15u),
                baseZ + (int)((h >> 8) & 15u));
            if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0) continue;
            string id = Blocks.Id(model);
            if (!BiomeDetector.IsInfectionSource(id)) continue;
            string biome = BiomeDetector.GetInfectionBiome(id);
            ChunkSpreadSourceCells++;

            bool again = true;
            int step = 0;
            while (again && converted < maxConversions && step < 8)
            {
                again = false;
                step++;
                uint h2 = WorldPlan.HashSeed(WorldPlan.Seed + _spreadTick * 911 +
                    (salt + 1) * 53 + attempt * 97 + step * 19, 0x5B23u);
                var target = cell + new Vector3I(
                    (int)(h2 % 7u) - 3, (int)((h2 >> 4) % 7u) - 3, (int)((h2 >> 12) % 7u) - 3);
                if (!TryConvertSpreadCell(tool, target, biome, out _)) continue;
                converted++;
                SpreadCascadeConversions++;
                if ((h2 & (1u << 20)) == 0u) again = true;
            }
        }
        return converted;
    }

    /// <summary>Spread all three Hardmode biomes around a cell. Small radii scan deterministically cell by cell.</summary>
    public int SpreadAround(Vector3I center, int radius, int maxCells = 64, bool sample = false)
    {
        if (_main?.Terrain == null || !WorldPlan.HardmodeActive || !InfectionSpreadAllowed) return 0;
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
        if (!BiomeDetector.IsInfectionTarget(id)) return false;

        bool hasHallow = false, hasEvil = false;
        bool adjacentGrass = false;
        string evil = WorldPlan.Evil;
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
        foreach (var dir in dirs)
        {
            int nbModel = (int)tool.GetVoxel(cell + dir);
            if (nbModel <= 0) continue;
            string nb = Blocks.Id(nbModel);
            string nbBiome = BiomeDetector.GetInfectionBiome(nb);
            if (nbBiome == "Hallow") hasHallow = true;
            if (nbBiome == evil) hasEvil = true;
            if (WorldPlan.IsGrassSource(nb)) adjacentGrass = true;
        }
        if (id == "Dirt" && !adjacentGrass) return false;

        string chosen = string.Empty;
        if (hasHallow && hasEvil)
            chosen = (_spreadTick & 1) == 0 ? "Hallow" : evil;
        else if (hasHallow) chosen = "Hallow";
        else if (hasEvil) chosen = evil;
        else return false;

        return TryConvertSpreadCell(tool, cell, chosen, out targetBiome);
    }

    private bool TryConvertSpreadCell(VoxelTool tool, Vector3I cell, string biome, out string targetBiome)
    {
        targetBiome = string.Empty;
        if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string id = Blocks.Id(model);
        if (!BiomeDetector.IsInfectionTarget(id)) return false;

        bool allowDirt = false;
        if (id == "Dirt")
        {
            Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
            foreach (var dir in dirs)
            {
                int nbModel = (int)tool.GetVoxel(cell + dir);
                if (nbModel <= 0) continue;
                if (WorldPlan.IsGrassSource(Blocks.Id(nbModel)))
                {
                    allowDirt = true;
                    break;
                }
            }
            if (!allowDirt) return false;
        }
        string nextId = WorldPlan.ConvertBlockId(id, biome, allowDirt);
        if (nextId == id) return false;
        if (IsSunflowerProtected(cell))
        {
            SunflowerBlockedSpreadCells++;
            return false;
        }
        int nextModel = Blocks.Model(nextId);
        if (nextModel <= 0) return false;
        tool.SetVoxel(cell, (ulong)nextModel);
        _main?.MossSystem?.NotifyBlockChanged(cell, nextModel);
        _main?.Persistence?.RecordVoxelEdit(cell, nextModel);
        _main?.Network?.NotifyLocalVoxelEdit(cell, nextModel);
        if (biome == "Hallow" && nextId == "HallowedGrass")
        {
            TryGrowHallowedPlant(tool, cell);
            TryConvertTreeToPearlwood(tool, cell);
        }
        targetBiome = biome;
        return true;
    }

    /// <summary>
    /// Hallow spread turns a normal forest tree growing on converted HallowedGrass
    /// into a Pearlwood tree: contiguous Trunk voxels above the grass become PearlwoodTrunk.
    /// </summary>
    private void TryConvertTreeToPearlwood(VoxelTool tool, Vector3I grassCell)
    {
        int trunkModel = Blocks.Model("Trunk");
        int pearlModel = Blocks.Model("PearlwoodTrunk");
        if (trunkModel <= 0 || pearlModel <= 0) return;
        var pos = grassCell + Vector3I.Up;
        for (int i = 0; i < 64; i++, pos += Vector3I.Up)
        {
            if ((int)tool.GetVoxel(pos) != trunkModel) break;
            if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) break;
            tool.SetVoxel(pos, (ulong)pearlModel);
            _main?.MossSystem?.NotifyBlockChanged(pos, pearlModel);
            _main?.Persistence?.RecordVoxelEdit(pos, pearlModel);
            _main?.Network?.NotifyLocalVoxelEdit(pos, pearlModel);
        }
    }

    /// <summary>
    /// Hallowed grass surface growth approximation for vanilla tile 73 Plants2:
    /// converted exposed HallowedGrass cells can grow the HallowedPlants cutout.
    /// Deterministic 1/4 hash roll; test override forces grow/skip.
    /// </summary>
    private void TryGrowHallowedPlant(VoxelTool tool, Vector3I grassCell)
    {
        int baseModel = Blocks.Model("HallowedPlants");
        if (baseModel <= 0 || _main?.Terrain == null) return;
        var above = grassCell + Vector3I.Up;
        if (!tool.IsAreaEditable(new Aabb((Vector3)above, Vector3.One))) return;
        if ((int)tool.GetVoxel(above) != 0) return;
        if (grassCell.Y < BiomeDetector.GetPlayableSurfaceHeight(grassCell.X, grassCell.Z) - 2) return;
        uint h = WorldPlan.HashSeed(WorldPlan.Seed +
            (grassCell.X * 73856093 ^ grassCell.Y * 19349663 ^ grassCell.Z * 83492791), 0x73A4u);
        bool grow = HallowedPlantRollOverrideForTest >= 0
            ? HallowedPlantRollOverrideForTest == 0
            : h % 4u == 0u;
        if (!grow) return;
        // Vanilla tile 73 Plants2 frameX>=108 are flower frames. Select the appended
        // flower model deterministically; tests can force base (0) or flower (1).
        bool flowerFrame = HallowedPlantFlowerRollOverrideForTest >= 0
            ? HallowedPlantFlowerRollOverrideForTest == 1
            : (h >> 8) % 3u == 0u;
        int flowerModel = Blocks.HallowedPlantsFlowerModel;
        int plantModel = flowerFrame && flowerModel > 0 ? flowerModel : baseModel;
        tool.SetVoxel(above, (ulong)plantModel);
        _main.MossSystem?.NotifyBlockChanged(above, plantModel);
        _main.Persistence?.RecordVoxelEdit(above, plantModel);
        _main.Network?.NotifyLocalVoxelEdit(above, plantModel);
    }

    // ── Sunflower blocking (vanilla CountNearBlocksTypes(x,y,2,1,27) > 0) ──

    public bool IsSunflowerProtected(Vector3I cell)
    {
        if (IsInsideTree())
        {
            foreach (Node node in GetTree().GetNodesInGroup("floor_models"))
            {
                if (node is not PlacedHouseItem item || item.IsQueuedForDeletion() || item.GetParent() != _main)
                    continue;
                if (item.FurnitureId != "Sunflower") continue;
                if (CellNearSunflower(cell, item.VoxelPos, item.ModelCells)) return true;
            }
        }
        foreach (var (anchor, cells) in _testSunflowers)
            if (CellNearSunflower(cell, anchor, cells)) return true;
        return false;
    }

    private static bool CellNearSunflower(Vector3I cell, Vector3I anchor, Vector2I cells)
    {
        if (cells == Vector2I.Zero) cells = new Vector2I(2, 4);
        int minX = anchor.X - (cells.X - 1) / 2;
        int maxX = minX + cells.X - 1;
        int minY = anchor.Y;
        int maxY = anchor.Y + cells.Y - 1;
        return cell.X >= minX - 2 && cell.X <= maxX + 2 &&
               cell.Y >= minY - 2 && cell.Y <= maxY + 2 &&
               Math.Abs(cell.Z - anchor.Z) <= 2;
    }

    /// <summary>Test override for Hallowed grass conversion plant growth: -1 1/4 hash roll, 0 grow, 1 skip.</summary>
    public int HallowedPlantRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for tile 73 variant selection: -1 hash, 0 frameX&lt;108 base, 1 frameX&gt;=108 flower.</summary>
    public int HallowedPlantFlowerRollOverrideForTest { get; set; } = -1;

    /// <summary>Test hook for trees without the optional Sunflower placed model.</summary>
    public void RegisterSunflowerForTest(Vector3I anchor, Vector2I cells = default)
    {
        if (cells == Vector2I.Zero) cells = new Vector2I(2, 4);
        _testSunflowers.Add((anchor, cells));
    }

    public void ClearSunflowersForTest() => _testSunflowers.Clear();

    // ── Clentaminator solutions / purification (WorldGen.Convert type 0..7) ──

    /// <summary>
    /// Convert a spherical area using exact vanilla WorldGen.Convert types 0..7:
    /// Green/Purify (0), Purple/Corruption (1), Blue/Hallow (2), DarkBlue/Mushroom (3),
    /// Red/Crimson (4), Sand (5), Snow (6) and Dirt (7). Converts both tiles and attached
    /// walls; returns the number of converted tiles while wall conversions are counted in
    /// <see cref="AreaConvertedWalls"/>.
    /// </summary>
    public int ConvertArea(Vector3I center, int radius, string mode, int maxCells = 512)
    {
        if (_main?.Terrain == null || radius < 0) return 0;
        if (!WorldConvertRules.TryConversionTypeForMode(mode, out int conversionType)) return 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;

        int converted = 0;
        int r2 = radius * radius;
        for (int dx = -radius; dx <= radius && converted < maxCells; dx++)
            for (int dy = -radius; dy <= radius && converted < maxCells; dy++)
                for (int dz = -radius; dz <= radius && converted < maxCells; dz++)
                {
                    if (dx * dx + dy * dy + dz * dz > r2) continue;
                    var cell = center + new Vector3I(dx, dy, dz);
                    if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    bool exposedToAir = conversionType == WorldConvertRules.Dirt &&
                        IsTileExposedToAir(tool, cell);
                    bool belowMakesHardenedSand = conversionType == WorldConvertRules.Sand &&
                        BelowMakesSandConvertIntoHardenedSand(tool, cell);
                    bool adjacentHallowedGrass = conversionType == WorldConvertRules.Hallow &&
                        HasAdjacentHallowedGrass(tool, cell);
                    int nextModel = WorldConvertRules.ConvertModel(
                        model, conversionType, exposedToAir, belowMakesHardenedSand, adjacentHallowedGrass);
                    if (nextModel == model) continue;
                    string nextId = nextModel > 0 ? Blocks.Id(nextModel) : string.Empty;
                    tool.SetVoxel(cell, (ulong)nextModel);
                    _main.Persistence?.RecordVoxelEdit(cell, nextModel);
                    _main.Network?.NotifyLocalVoxelEdit(cell, nextModel);
                    _main.MossSystem?.NotifyBlockChanged(cell, nextModel);
                    if (conversionType == WorldConvertRules.Hallow && nextId == "HallowedGrass")
                    {
                        TryGrowHallowedPlant(tool, cell);
                        TryConvertTreeToPearlwood(tool, cell);
                    }
                    converted++;
                }

        int wallChanges = 0;
        if (_main.Walls != null)
        {
            var pendingWalls = new List<(Vector3I Solid, Vector3I Normal, string WallId)>();
            foreach (var (solid, normal, wallId) in _main.Walls.ExportWalls())
            {
                if (pendingWalls.Count >= maxCells) break;
                int dx = solid.X - center.X;
                int dy = solid.Y - center.Y;
                int dz = solid.Z - center.Z;
                if (dx * dx + dy * dy + dz * dz > r2) continue;
                if (!tool.IsAreaEditable(new Aabb((Vector3)solid, Vector3.One))) continue;
                bool aboveSurface = solid.Y > BiomeDetector.GetSurfaceHeight(solid.X, solid.Z);
                bool nearUnderworld =
                    BiomeDetector.GetDepthLayerAt(solid.X, solid.Y, solid.Z) == DepthLayer.Underworld;
                int roll10 = DeterministicRoll10(solid);
                string nextWallId = WorldConvertRules.ConvertWallId(
                    wallId, conversionType, aboveSurface, nearUnderworld, roll10);
                if (nextWallId == wallId) continue;
                pendingWalls.Add((solid, normal, nextWallId));
            }
            foreach (var (solid, normal, nextWallId) in pendingWalls)
                if (_main.Walls.SetWallType(solid, normal, nextWallId)) wallChanges++;
        }
        if (converted > 0)
        {
            AreaConvertedCells += converted;
            if (conversionType == WorldConvertRules.Purify) PurifiedCells += converted;
        }
        if (wallChanges > 0) AreaConvertedWalls += wallChanges;
        return converted;
    }

    private static bool IsTileExposedToAir(VoxelTool tool, Vector3I cell)
    {
        foreach (Vector3I offset in SixNeighbors)
        {
            int neighbor = (int)tool.GetVoxel(cell + offset);
            if (neighbor == 0 || !Blocks.IsSolidModel(neighbor) || Blocks.IsPlatformModel(neighbor))
                return true;
        }
        return false;
    }

    private static bool BelowMakesSandConvertIntoHardenedSand(VoxelTool tool, Vector3I cell)
    {
        int below = (int)tool.GetVoxel(cell + Vector3I.Down);
        return below == 0 || !Blocks.IsSolidModel(below);
    }

    private static bool HasAdjacentHallowedGrass(VoxelTool tool, Vector3I cell)
    {
        foreach (Vector3I offset in SixNeighbors)
        {
            int neighbor = (int)tool.GetVoxel(cell + offset);
            if (neighbor > 0 && Blocks.Id(neighbor) == "HallowedGrass") return true;
        }
        return false;
    }

    private static readonly Vector3I[] SixNeighbors =
    [
        Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back,
    ];

    private static int DeterministicRoll10(Vector3I cell)
    {
        unchecked
        {
            uint hash = (uint)(cell.X * 73856093) ^ (uint)(cell.Y * 19349663) ^ (uint)(cell.Z * 83492791);
            return (int)(hash % 10u);
        }
    }

    public int PurifyArea(Vector3I center, int radius = 2, int maxCells = 512) =>
        ConvertArea(center, radius, "Purify", maxCells);
}
