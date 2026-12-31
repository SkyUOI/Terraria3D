using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla-faithful multi-pass background world generator modeled after
/// <c>Terraria.WorldBuilding.WorldGenerator</c> + <c>GenerationProgress</c>.
/// Tracks both weighted overall progress (<see cref="TotalProgress"/>) and per-pass
/// sub-progress (<see cref="CurrentProgress"/>) alongside the localized
/// <c>Legacy.LegacyWorldGen.*</c> message key, supporting responsive Esc cancellation
/// and genuine blueprint / spawn-chunk pre-warming on a worker thread.
/// </summary>
public sealed class WorldGenRunner : IDisposable
{
    public enum RunState
    {
        Idle,
        Running,
        Completed,
        Cancelled,
        Failed,
    }

    private readonly record struct GenPassSpec(
        string Id,
        string MessageKey,
        double Weight,
        Action<PassContext> Execute);

    private sealed class PassContext
    {
        private readonly WorldGenRunner _owner;
        private readonly double _baseWeight;
        private readonly double _passWeight;
        private readonly double _totalWeight;

        public WldData Data { get; }
        public CancellationToken Token { get; }
        public int SpawnGroundY { get; set; } = 50;
        public int PrewarmedChunks { get; set; }
        public Dictionary<string, int> BiomeSamples { get; } = new(StringComparer.Ordinal);

        public PassContext(WorldGenRunner owner, WldData data, double baseWeight, double passWeight, double totalWeight, CancellationToken token)
        {
            _owner = owner;
            Data = data;
            _baseWeight = baseWeight;
            _passWeight = passWeight;
            _totalWeight = totalWeight;
            Token = token;
        }

        public void SetProgress(double value)
        {
            double clamped = Math.Clamp(value, 0.0, 1.0);
            double overall = _totalWeight > 0.0
                ? Math.Clamp((_baseWeight + _passWeight * clamped) / _totalWeight, 0.0, 1.0)
                : clamped;
            _owner.PublishProgress(overall, clamped);
        }
    }

    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private Task? _task;

    private double _totalProgress;
    private double _currentProgress;
    private string _messageKey = "Legacy.LegacyWorldGen.47";
    private RunState _state = RunState.Idle;
    private bool _cancelRequested;
    private string _errorMessage = string.Empty;
    private int _completedPasses;
    private int _totalPasses;

    public WldData WorldData { get; }
    public string RequestedEvilOption { get; }
    public bool GeneratingRandomEvil => RequestedEvilOption == "Random";
    public bool IsCrimson => WorldData.WorldEvil == "Crimson";
    public bool IsDrunk => WorldData.DrunkWorld;
    public bool IsGetGood => WorldData.GetGoodWorld;
    public bool IsRemix => WorldData.RemixWorld;
    public bool IsNotTheBees => WorldData.NotTheBeesWorld;
    public bool IsNoTraps => WorldData.NoTrapsWorld;
    public bool IsTenthAnniversary => WorldData.TenthAnniversaryWorld;
    public bool IsInfected => WorldData.InfectedWorld;
    public bool IsZenith => WorldData.GetGoodWorld && WorldData.RemixWorld;
    /// <summary>Minimum wall-clock ms per pass so fast machines still display readable vanilla passes (set 0 in fast unit tests).</summary>
    public int MinPassDisplayMs { get; set; } = 70;

    public double TotalProgress { get { lock (_sync) return _totalProgress; } }
    public double CurrentProgress { get { lock (_sync) return _currentProgress; } }
    public string MessageKey { get { lock (_sync) return _messageKey; } }
    public RunState State { get { lock (_sync) return _state; } }
    public bool CancelRequested { get { lock (_sync) return _cancelRequested; } }
    public string ErrorMessage { get { lock (_sync) return _errorMessage; } }
    public int CompletedPasses { get { lock (_sync) return _completedPasses; } }
    public int TotalPasses { get { lock (_sync) return _totalPasses; } }

    public WorldGenRunner(WldData worldData, string requestedEvilOption)
    {
        WorldData = worldData;
        RequestedEvilOption = string.IsNullOrEmpty(requestedEvilOption) ? "Random" : requestedEvilOption;
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_state != RunState.Idle) return;
            _state = RunState.Running;
            _totalProgress = 0.0;
            _currentProgress = 0.0;
            _cancelRequested = false;
            _errorMessage = string.Empty;
            _cts = new CancellationTokenSource();
        }

        // Ensure content registries (Blocks, Biomes) are wired on the main thread
        // before spawning the worker thread.
        Main.EnsureRegistriesWired();
        var token = _cts!.Token;
        _task = Task.Run(() => RunPipeline(token), token);
    }

    public void RequestCancel()
    {
        CancellationTokenSource? cts;
        lock (_sync)
        {
            if (_state != RunState.Running || _cancelRequested) return;
            _cancelRequested = true;
            cts = _cts;
        }
        try { cts?.Cancel(); } catch { /* already disposed */ }
    }

    private void PublishProgress(double total, double current)
    {
        lock (_sync)
        {
            _totalProgress = total;
            _currentProgress = current;
        }
    }

    private void SetPassMessage(string messageKey)
    {
        lock (_sync)
        {
            _messageKey = messageKey;
            _currentProgress = 0.0;
        }
    }

    private List<GenPassSpec> BuildPasses()
    {
        string evilKey = IsCrimson ? "Legacy.LegacyWorldGen.72" : "Legacy.LegacyWorldGen.20";
        return
        [
            new("Reset", "Legacy.LegacyWorldGen.47", 0.6, PassResetAndSeed),
            new("Terrain", "Legacy.LegacyWorldGen.0", 2.0, PassGenerateTerrain),
            new("Biomes", "Legacy.LegacyWorldGen.2", 1.8, PassGenerateBiomes),
            new("Beaches", "Legacy.LegacyWorldGen.1", 1.0, PassBeachesAndOceans),
            new("Caves", "Legacy.LegacyWorldGen.4", 1.4, PassRocksAndCaves),
            new("JungleSnowDesert", "Legacy.LegacyWorldGen.11", 1.2, PassMajorBiomes),
            new("FloatingIslands", "Legacy.LegacyWorldGen.12", 1.0, PassFloatingIslands),
            new("WorldEvil", evilKey, 1.2, PassWorldEvil),
            new("Underworld", "Legacy.LegacyWorldGen.18", 1.2, PassUnderworld),
            new("Dungeon", "Legacy.LegacyWorldGen.58", 1.0, PassDungeon),
            new("MicroBiomes", "Legacy.LegacyWorldGen.80", 1.0, PassMicroBiomesAndAether),
            new("LiquidsAndChunks", "Legacy.LegacyWorldGen.27", 3.0, PassPrewarmSpawnChunks),
            new("FinalCleanup", "Legacy.LegacyWorldGen.86", 0.8, PassFinalCleanup),
            new("SaveWorld", "Legacy.LegacyWorldGen.49", 1.0, PassSaveWorld),
        ];
    }

    private void RunPipeline(CancellationToken token)
    {
        var passes = BuildPasses();
        double totalWeight = 0.0;
        foreach (var p in passes) totalWeight += p.Weight;
        lock (_sync)
        {
            _totalPasses = passes.Count;
            _completedPasses = 0;
        }

        double completedWeight = 0.0;
        try
        {
            for (int i = 0; i < passes.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var pass = passes[i];
                SetPassMessage(pass.MessageKey);
                var ctx = new PassContext(this, WorldData, completedWeight, pass.Weight, totalWeight, token);
                var watch = Stopwatch.StartNew();
                pass.Execute(ctx);
                ctx.SetProgress(1.0);

                // Smooth pacing floor so the player can read vanilla generation stage messages
                // without stalling; aborts immediately on cancel.
                int minMs = MinPassDisplayMs;
                while (minMs > 0 && watch.ElapsedMilliseconds < minMs)
                {
                    token.ThrowIfCancellationRequested();
                    Thread.Sleep(12);
                }

                completedWeight += pass.Weight;
                lock (_sync) _completedPasses = i + 1;
            }

            PublishProgress(1.0, 1.0);
            lock (_sync) _state = RunState.Completed;
        }
        catch (OperationCanceledException)
        {
            CleanupPartialWorld();
            lock (_sync) _state = RunState.Cancelled;
        }
        catch (Exception ex)
        {
            CleanupPartialWorld();
            lock (_sync)
            {
                _errorMessage = ex.Message;
                _state = RunState.Failed;
            }
        }
    }

    private void CleanupPartialWorld()
    {
        try
        {
            if (!string.IsNullOrEmpty(WorldData.WorldName))
                WorldFile.DeleteWorld(WorldData.WorldName);
        }
        catch
        {
            // Best-effort cleanup of aborted world generation.
        }
    }

    private static void PassResetAndSeed(PassContext ctx)
    {
        ctx.Token.ThrowIfCancellationRequested();
        var d = ctx.Data;
        BiomeDetector.WorldEvil = string.IsNullOrEmpty(d.WorldEvil) ? "Corruption" : d.WorldEvil;
        ctx.SetProgress(0.35);
        BiomeDetector.SeedAll((int)d.Seed, d.DrunkWorld, d.GetGoodWorld, d.RemixWorld,
            d.NotTheBeesWorld, d.NoTrapsWorld, d.TenthAnniversaryWorld, d.WorldSize,
            d.InfectedWorld, d.DontStarveWorld);
        WorldPlan.SetSkyblockWorld(d.SkyblockWorld);
        WorldPlan.SetVampireWorld(d.VampireWorld);
        WorldPlan.SetRainsForAYearWorld(d.RainsForAYearWorld);
        WorldPlan.SetMoreLightningWorld(d.MoreLightningWorld);
        WorldPlan.SetNoLightningWorld(d.NoLightningWorld);
        ctx.SpawnGroundY = WorldFeatures.GetSpawnGroundHeight(0, 0);
        ctx.Data.BoundHalfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : 0;
        ctx.Data.BoundHalfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : 0;
        ctx.Data.UnderworldDepth = WorldPlan.UnderworldBaseDepth;
        ctx.Data.SpawnGroundY = ctx.SpawnGroundY;
        ctx.Data.SkyIslandCount = WorldPlan.TotalSkyIslandCount;
        ctx.Data.SkyLakeCount = WorldPlan.TotalSkyLakeCount;
        ctx.SetProgress(1.0);
    }

    private static void PassGenerateTerrain(PassContext ctx)
    {
        int halfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX;
        int halfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : WorldPlan.MacroHalfZ;
        const int stride = 4;
        int rows = (halfZ * 2) / stride + 1;
        int row = 0;
        for (int z = -halfZ; z <= halfZ; z += stride)
        {
            ctx.Token.ThrowIfCancellationRequested();
            for (int x = -halfX; x <= halfX; x += stride)
                _ = BiomeDetector.GetSurfaceHeight(x, z);
            row++;
            if ((row & 3) == 0)
                ctx.SetProgress(row / (double)rows);
        }
    }

    private static void PassGenerateBiomes(PassContext ctx)
    {
        int halfX = WorldPlan.MacroHalfX;
        int halfZ = WorldPlan.MacroHalfZ;
        const int stride = 4;
        int rows = (halfZ * 2) / stride + 1;
        int row = 0;
        for (int z = -halfZ; z <= halfZ; z += stride)
        {
            ctx.Token.ThrowIfCancellationRequested();
            for (int x = -halfX; x <= halfX; x += stride)
            {
                string biome = BiomeDetector.GetGenerationBiome(x, z);
                ctx.BiomeSamples.TryGetValue(biome, out int c);
                ctx.BiomeSamples[biome] = c + 1;
            }
            row++;
            if ((row & 3) == 0)
                ctx.SetProgress(row / (double)rows);
        }
    }

    private static void PassBeachesAndOceans(PassContext ctx)
    {
        int startX = Math.Max(0, WorldPlan.OceanStartX - 16);
        int endX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX + 24;
        int halfZ = WorldPlan.MacroHalfZ;
        int span = Math.Max(1, endX - startX + 1);
        for (int dx = 0; dx < span; dx += 2)
        {
            ctx.Token.ThrowIfCancellationRequested();
            int x = startX + dx;
            for (int z = -halfZ; z <= halfZ; z += 8)
            {
                _ = BiomeDetector.GetSurfaceHeight(x, z);
                _ = BiomeDetector.GetSurfaceHeight(-x, z);
            }
            ctx.SetProgress(dx / (double)span);
        }
    }

    private static void PassRocksAndCaves(PassContext ctx)
    {
        int halfX = WorldPlan.MacroHalfX;
        int halfZ = WorldPlan.MacroHalfZ;
        ushort stone = (ushort)Blocks.Model("Stone");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        const int step = 12;
        int rows = (halfZ * 2) / step + 1;
        int row = 0;
        for (int z = -halfZ; z <= halfZ; z += step)
        {
            ctx.Token.ThrowIfCancellationRequested();
            for (int x = -halfX; x <= halfX; x += step)
            {
                int surf = BiomeDetector.GetSurfaceHeight(x, z);
                int rockDepth = WorldFeatures.GetRockLayerDepth(x, z);
                string biome = BiomeDetector.GetGenerationBiome(x, z);
                for (int d = 16; d <= Math.Min(200, WorldPlan.UnderworldBaseDepth - 40); d += 32)
                    _ = WorldFeatures.Underground(x, surf - d, z, d, stone, dirt, biome, rockDepth);
            }
            row++;
            ctx.SetProgress(row / (double)rows);
        }
    }

    private static void PassMajorBiomes(PassContext ctx)
    {
        (int X, int Z)[] anchors =
        [
            (WorldPlan.TempleX, WorldPlan.TempleZ),
            (WorldPlan.HiveX, WorldPlan.HiveZ),
            (WorldPlan.PyramidX, WorldPlan.PyramidZ),
            (WorldPlan.LivingTreeX, WorldPlan.LivingTreeZ),
            (WorldPlan.SwordShrineX, WorldPlan.SwordShrineZ),
        ];
        for (int i = 0; i < anchors.Length; i++)
        {
            ctx.Token.ThrowIfCancellationRequested();
            var (ax, az) = anchors[i];
            for (int dz = -16; dz <= 16; dz += 4)
                for (int dx = -16; dx <= 16; dx += 4)
                    _ = BiomeDetector.GetPlayableSurfaceHeight(ax + dx, az + dz);
            ctx.SetProgress((i + 1) / (double)anchors.Length);
        }
    }

    private static void PassFloatingIslands(PassContext ctx)
    {
        var sites = new List<(int X, int Z)>
        {
            (WorldPlan.SkyIslandX, WorldPlan.SkyIslandZ),
            (WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z),
            (WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z),
            (WorldPlan.SkyLakeX, WorldPlan.SkyLakeZ),
            (WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z),
        };
        foreach (var extra in WorldPlan.ExtraSkyIslands) sites.Add((extra.X, extra.Z));
        foreach (var extra in WorldPlan.ExtraSkyLakes) sites.Add((extra.X, extra.Z));
        for (int i = 0; i < sites.Count; i++)
        {
            ctx.Token.ThrowIfCancellationRequested();
            _ = BiomeDetector.GetSurfaceHeight(sites[i].X, sites[i].Z);
            ctx.SetProgress((i + 1) / (double)sites.Count);
        }
    }

    private static void PassWorldEvil(PassContext ctx)
    {
        var sites = new List<(int X, int Z)>();
        if (WorldPlan.HasCorruption) sites.Add((WorldPlan.CorruptionX, WorldPlan.CorruptionZ));
        if (WorldPlan.HasCrimson) sites.Add((WorldPlan.CrimsonX, WorldPlan.CrimsonZ));
        for (int i = 0; i < sites.Count; i++)
        {
            ctx.Token.ThrowIfCancellationRequested();
            var (ex, ez) = sites[i];
            for (int dz = -12; dz <= 12; dz += 3)
                for (int dx = -12; dx <= 12; dx += 3)
                    _ = BiomeDetector.GetPlayableSurfaceHeight(ex + dx, ez + dz);
            ctx.SetProgress((i + 1) / (double)Math.Max(1, sites.Count));
        }
    }

    private static void PassUnderworld(PassContext ctx)
    {
        int halfX = WorldPlan.MacroHalfX;
        int span = Math.Max(1, halfX * 2);
        ushort stone = (ushort)Blocks.Model("Stone");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        for (int x = -halfX; x <= halfX; x += 6)
        {
            ctx.Token.ThrowIfCancellationRequested();
            int surf = BiomeDetector.GetSurfaceHeight(x, 0);
            int y = surf - WorldPlan.UnderworldBaseDepth;
            _ = WorldFeatures.Underground(x, y, 0, WorldPlan.UnderworldBaseDepth, stone, dirt, "Forest", 80);
            ctx.SetProgress((x + halfX) / (double)span);
        }
    }

    private static void PassDungeon(PassContext ctx)
    {
        int dcx = WorldPlan.DungeonX, dcz = WorldPlan.DungeonZ;
        int total = 9 * 9;
        int done = 0;
        for (int dz = -16; dz <= 16; dz += 4)
        {
            ctx.Token.ThrowIfCancellationRequested();
            for (int dx = -16; dx <= 16; dx += 4)
            {
                _ = BiomeDetector.GetPlayableSurfaceHeight(dcx + dx, dcz + dz);
                done++;
            }
            ctx.SetProgress(done / (double)total);
        }
    }

    private static void PassMicroBiomesAndAether(PassContext ctx)
    {
        (int X, int Z)[] sites =
        [
            (WorldPlan.AetherX, WorldPlan.AetherZ),
            (WorldPlan.MushroomX, WorldPlan.MushroomZ),
            (WorldPlan.MarbleX, WorldPlan.MarbleZ),
            (WorldPlan.GraniteX, WorldPlan.GraniteZ),
            (WorldPlan.SpiderX, WorldPlan.SpiderZ),
        ];
        for (int i = 0; i < sites.Length; i++)
        {
            ctx.Token.ThrowIfCancellationRequested();
            _ = BiomeDetector.GetPlayableSurfaceHeight(sites[i].X, sites[i].Z);
            ctx.SetProgress((i + 1) / (double)sites.Length);
        }
    }

    private static void PassPrewarmSpawnChunks(PassContext ctx)
    {
        int surface = ctx.SpawnGroundY;
        int baseChunkY = (surface >= 0 ? surface / 16 : -((-surface + 15) / 16));
        int radiusXZ = ctx.Data.WorldSize switch
        {
            "Small" => 1,
            "Large" => 2,
            _ => 1,
        };
        int minCy = baseChunkY - 1;
        int maxCy = baseChunkY + 1;
        int totalChunks = (radiusXZ * 2 + 1) * (radiusXZ * 2 + 1) * (maxCy - minCy + 1);
        int done = 0;

        using var generator = new Generator();
        for (int cz = -radiusXZ; cz <= radiusXZ; cz++)
        {
            for (int cx = -radiusXZ; cx <= radiusXZ; cx++)
            {
                for (int cy = minCy; cy <= maxCy; cy++)
                {
                    ctx.Token.ThrowIfCancellationRequested();
                    using var buf = new VoxelBuffer();
                    buf.Create(16, 16, 16);
                    generator.InitTerrain(buf, new Vector3I(cx * 16, cy * 16, cz * 16), 0);
                    done++;
                    ctx.SetProgress(done / (double)totalChunks);
                }
            }
        }
        ctx.PrewarmedChunks = done;
        ctx.Data.PrewarmedChunkCount = done;
    }

    private static void PassFinalCleanup(PassContext ctx)
    {
        ctx.Token.ThrowIfCancellationRequested();
        ctx.Data.BlueprintGenerated = true;
        ctx.Data.SpawnGroundY = WorldFeatures.GetSpawnGroundHeight(0, 0);
        ctx.Data.BoundHalfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : 0;
        ctx.Data.BoundHalfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : 0;
        ctx.Data.UnderworldDepth = WorldPlan.UnderworldBaseDepth;
        ctx.Data.SkyIslandCount = WorldPlan.TotalSkyIslandCount;
        ctx.Data.SkyLakeCount = WorldPlan.TotalSkyLakeCount;
        ctx.SetProgress(1.0);
    }

    private static void PassSaveWorld(PassContext ctx)
    {
        ctx.Token.ThrowIfCancellationRequested();
        ctx.SetProgress(0.35);
        WorldFile.SaveWorldMeta(ctx.Data);
        ctx.SetProgress(1.0);
    }

    public void Dispose()
    {
        RequestCancel();
        try { _task?.Wait(500); } catch { /* ignore */ }
        _cts?.Dispose();
        _cts = null;
    }
}
