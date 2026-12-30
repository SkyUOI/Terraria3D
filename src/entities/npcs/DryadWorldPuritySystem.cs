using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.5.8 Dryad world-status service and <c>DryadPurification</c> interaction
/// (<c>NPCInteractions.cs</c>, <c>Lang.GetDryadWorldStatusDialog</c>, <c>WorldGen.tGood/tEvil/tBlood</c>).
///
/// The vanilla game counts every tile in a finite world (<c>WorldGen.CountTiles</c>) and maps
/// <c>TileID.Sets.HallowCountCollection</c>, <c>CorruptCountCollection</c> and
/// <c>CrimsonCountCollection</c> to percentages of <c>totalSolid</c> (Grass, GolfGrass, Stone,
/// JungleGrass, Sand, IceBlock plus all alignment tiles), rounding with <c>Math.Round</c> and
/// promoting any non-zero rounded value to 1%.
///
/// Terraria3D's terrain is streamed infinitely in X/Z and Y, so a literal whole-world tile scan
/// has no finite bounds. The documented 3D mapping is a deterministic finite macro-world survey:
///   * Horizontal bounds: WorldPlan [-180, 180) x [-150, 150) voxels (the macro map that holds all
///     fixed structure anchors and the Aether site).
///   * Base ground: deterministic stride-4 sample in X, Z and depth [0, 96) below each generated
///     surface height, counting project equivalents of the vanilla totalSolid base tiles
///     (Grass, Stone, Sand, Ice). The sampled solid count is scaled by 4*4*4 = 64.
///   * Alignment blocks: Corruption/Crimson chasms and the Aether cavern are generated through
///     the real Generator in 16^3 chunks and counted at full resolution; in Hardmode the V-strip
///     chunks containing arm cells are also generated and counted.
///   * Project block mapping: HallowCountCollection = HallowedGrass/Pearlstone/Pearlsand/
///     HallowSandstone (and HallowHardenedSand if present); Corrupt = CorruptGrass/Ebonstone/
///     EbonsandBlock/CorruptSandstone (and CorruptHardenedSand); Crimson = CrimsonGrass/
///     Crimstone/CrimsandBlock/CrimsonSandstone (and CrimsonHardenedSand). FleshBlock (TileID 195
///     in vanilla) is not part of the normal CrimsonCountCollection and is not counted.
///   * The snapshot is cached per Main and keyed by seed, world evil, Aether site and Hardmode.
///
/// Known streaming-world deviations (also recorded in the tracker): runtime voxel edits,
/// Purification Powder/Clentaminator and WorldProgress local biome spread are not folded into the
/// cached baseline survey, and the stride-4 base sample is an estimate rather than a literal
/// tile-by-tile global count.
/// </summary>
public static class DryadWorldPuritySystem
{
    public const int SurveyStrideXZ = 4;
    public const int SurveyStrideDepth = 4;
    public const int SurveyDepth = 96;

    private static readonly HashSet<string> HallowIds = new(StringComparer.Ordinal)
    {
        "HallowedGrass", "GolfGrassHallowed", "Pearlstone", "Pearlsand", "HallowSandstone", "HallowHardenedSand",
    };

    private static readonly HashSet<string> CorruptIds = new(StringComparer.Ordinal)
    {
        "CorruptGrass", "CorruptJungleGrass", "Ebonstone", "EbonsandBlock", "CorruptSandstone", "CorruptHardenedSand",
    };

    private static readonly HashSet<string> CrimsonIds = new(StringComparer.Ordinal)
    {
        "CrimsonGrass", "CrimsonJungleGrass", "Crimstone", "CrimsandBlock", "CrimsonSandstone", "CrimsonHardenedSand",
    };

    private static readonly HashSet<string> BaseSolidIds = new(StringComparer.Ordinal)
    {
        "Grass", "Stone", "Sand", "Ice", "JungleGrass", "GolfGrass",
    };

    private sealed class CacheEntry
    {
        public string Key = string.Empty;
        public bool HasCached;
        public PuritySnapshot Cached;
        public bool HasOverride;
        public PuritySnapshot OverrideSnapshot;
    }

    private sealed class ModelSets
    {
        public HashSet<int> Hallow { get; } = [];
        public HashSet<int> Corrupt { get; } = [];
        public HashSet<int> Crimson { get; } = [];
        public HashSet<int> BaseSolid { get; } = [];
    }

    private static readonly ConditionalWeakTable<Main, CacheEntry> Caches = new();

    /// <summary>Percentages and raw surveyed counts used by the Dryad world-status dialog.</summary>
    public readonly record struct PuritySnapshot(
        int HallowPercent,
        int CorruptPercent,
        int CrimsonPercent,
        long HallowCount,
        long CorruptCount,
        long CrimsonCount,
        long SolidCount,
        bool IsOverride = false);

    public static bool IsHallowBlock(string blockId) => HallowIds.Contains(blockId);
    public static bool IsCorruptBlock(string blockId) => CorruptIds.Contains(blockId);
    public static bool IsCrimsonBlock(string blockId) => CrimsonIds.Contains(blockId);
    public static bool IsBaseSolidBlock(string blockId) => BaseSolidIds.Contains(blockId);

    /// <summary>Vanilla WorldGen.CountTiles percentage conversion (round + minimum 1% when non-zero).</summary>
    private static int ToPercent(long count, long solid)
    {
        if (count <= 0 || solid <= 0) return 0;
        int value = (int)Math.Round((double)count / (double)solid * 100.0);
        if (value == 0) value = 1;
        return Math.Clamp(value, 0, 255);
    }

    public static PuritySnapshot FromCounts(long hallowCount, long corruptCount, long crimsonCount, long solidCount)
    {
        hallowCount = Math.Max(0, hallowCount);
        corruptCount = Math.Max(0, corruptCount);
        crimsonCount = Math.Max(0, crimsonCount);
        solidCount = Math.Max(0, solidCount);
        return new PuritySnapshot(
            ToPercent(hallowCount, solidCount),
            ToPercent(corruptCount, solidCount),
            ToPercent(crimsonCount, solidCount),
            hallowCount,
            corruptCount,
            crimsonCount,
            solidCount);
    }

    public static PuritySnapshot FromPercentages(int hallowPercent, int corruptPercent, int crimsonPercent) =>
        new(
            Math.Clamp(hallowPercent, 0, 255),
            Math.Clamp(corruptPercent, 0, 255),
            Math.Clamp(crimsonPercent, 0, 255),
            0, 0, 0, 0, IsOverride: true);

    private static ModelSets BuildModelSets()
    {
        var sets = new ModelSets();
        AddModels(sets.Hallow, HallowIds);
        AddModels(sets.Corrupt, CorruptIds);
        AddModels(sets.Crimson, CrimsonIds);
        AddModels(sets.BaseSolid, BaseSolidIds);
        return sets;
    }

    private static void AddModels(HashSet<int> target, IEnumerable<string> ids)
    {
        foreach (string id in ids)
        {
            int model = Blocks.Model(id);
            if (model > 0) target.Add(model);
        }
    }

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

    private static void CountChunk(
        VoxelGenerator generator,
        Vector3I chunkOrigin,
        ModelSets sets,
        ref long hallow,
        ref long corrupt,
        ref long crimson)
    {
        using var buffer = new VoxelBuffer();
        buffer.Create(16, 16, 16);
        generator.GenerateBlock(buffer, new Vector3(chunkOrigin.X, chunkOrigin.Y, chunkOrigin.Z), 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                for (int y = 0; y < 16; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model == 0) continue;
                    if (sets.Hallow.Contains(model)) hallow++;
                    else if (sets.Corrupt.Contains(model)) corrupt++;
                    else if (sets.Crimson.Contains(model)) crimson++;
                }
    }

    private static void ScanChunkBox(
        VoxelGenerator generator,
        HashSet<Vector3I> scannedChunks,
        ModelSets sets,
        int minX,
        int maxX,
        int minZ,
        int maxZ,
        int minY,
        int maxY,
        ref long hallow,
        ref long corrupt,
        ref long crimson)
    {
        int cx0 = FloorDiv(minX, 16), cx1 = FloorDiv(maxX, 16);
        int cy0 = FloorDiv(minY, 16), cy1 = FloorDiv(maxY, 16);
        int cz0 = FloorDiv(minZ, 16), cz1 = FloorDiv(maxZ, 16);
        for (int cz = cz0; cz <= cz1; cz++)
            for (int cy = cy0; cy <= cy1; cy++)
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    var chunk = new Vector3I(cx, cy, cz);
                    if (!scannedChunks.Add(chunk)) continue;
                    CountChunk(generator, new Vector3I(cx * 16, cy * 16, cz * 16), sets,
                        ref hallow, ref corrupt, ref crimson);
                }
    }

    private static void ScanHardmodeVStripChunks(
        VoxelGenerator generator,
        HashSet<Vector3I> scannedChunks,
        ModelSets sets,
        ref long hallow,
        ref long corrupt,
        ref long crimson)
    {
        var chunks = new HashSet<Vector3I>();
        for (int z = WorldPlan.SpawnZ - WorldPlan.VStripHalfExtentZ;
             z <= WorldPlan.SpawnZ + WorldPlan.VStripHalfExtentZ; z++)
        {
            for (int depth = 0; depth <= WorldPlan.VDepth; depth++)
            {
                float arm = WorldPlan.VSurfaceHalfWidth - depth * (float)WorldPlan.VSurfaceHalfWidth / WorldPlan.VDepth;
                int center = Mathf.RoundToInt(arm);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int x = side * center + dx;
                        int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                        int y = surface - depth;
                        if (!WorldPlan.IsHardmodeArmCell(x, y, z, surface, out _)) continue;
                        chunks.Add(new Vector3I(FloorDiv(x, 16), FloorDiv(y, 16), FloorDiv(z, 16)));
                    }
                }
            }
        }
        foreach (var chunk in chunks)
        {
            if (!scannedChunks.Add(chunk)) continue;
            CountChunk(generator, new Vector3I(chunk.X * 16, chunk.Y * 16, chunk.Z * 16), sets,
                ref hallow, ref corrupt, ref crimson);
        }
    }

    private static PuritySnapshot ComputeSurvey(Main main, bool hardmodeActive)
    {
        long hallow = 0, corrupt = 0, crimson = 0;
        var sets = BuildModelSets();
        var generator = main.Terrain?.Generator;
        if (generator != null)
        {
            var scannedChunks = new HashSet<Vector3I>();

            // Fixed macro-world Corruption chasm (Ebonstone) and Crimson chasm (Crimstone/Flesh).
            if (WorldPlan.HasCorruption)
            {
                ScanChunkBox(generator, scannedChunks, sets,
                    WorldFeatures.CorruptionCenterX - 8, WorldFeatures.CorruptionCenterX + 8,
                    WorldFeatures.CorruptionCenterZ - 8, WorldFeatures.CorruptionCenterZ + 8,
                    WorldFeatures.CorruptionSurfaceY - 39, WorldFeatures.CorruptionSurfaceY + 3,
                    ref hallow, ref corrupt, ref crimson);
            }

            if (WorldPlan.HasCrimson)
            {
                ScanChunkBox(generator, scannedChunks, sets,
                    WorldFeatures.CrimsonCenterX - 10, WorldFeatures.CrimsonCenterX + 10,
                    WorldFeatures.CrimsonCenterZ - 10, WorldFeatures.CrimsonCenterZ + 10,
                    WorldFeatures.CrimsonSurfaceY - 33, WorldFeatures.CrimsonSurfaceY + 4,
                    ref hallow, ref corrupt, ref crimson);
            }

            // Deterministic Aether Pearlstone shell around the Shimmer cavern.
            int aetherRadiusXZ = WorldPlan.AetherRadiusXZ + 3;
            int aetherRadiusY = WorldPlan.AetherRadiusY + 3;
            ScanChunkBox(generator, scannedChunks, sets,
                WorldPlan.AetherX - aetherRadiusXZ, WorldPlan.AetherX + aetherRadiusXZ,
                WorldPlan.AetherZ - aetherRadiusXZ, WorldPlan.AetherZ + aetherRadiusXZ,
                WorldPlan.AetherCenterY - aetherRadiusY, WorldPlan.AetherCenterY + aetherRadiusY,
                ref hallow, ref corrupt, ref crimson);

            if (hardmodeActive)
            {
                ScanHardmodeVStripChunks(generator, scannedChunks, sets,
                    ref hallow, ref corrupt, ref crimson);
            }
        }

        // Deterministic finite macro-world base-ground sample (stride 4 in X, Z and depth).
        long baseSolidSamples = 0;
        for (int x = -WorldPlan.MacroHalfX; x < WorldPlan.MacroHalfX; x += SurveyStrideXZ)
        {
            for (int z = -WorldPlan.MacroHalfZ; z < WorldPlan.MacroHalfZ; z += SurveyStrideXZ)
            {
                string biomeName = BiomeDetector.GetGenerationBiome(x, z);
                var biome = BiomeRegistry.Data[biomeName];
                int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                int surfaceModel = Blocks.Model(biome.SurfaceBlock);
                int subsoilModel = Blocks.Model(biome.SubsurfaceBlock);
                int rockModel = Blocks.Model(biome.UndergroundBlock);
                for (int depth = 0; depth < SurveyDepth; depth += SurveyStrideDepth)
                {
                    int y = surface - depth;
                    int model;
                    if (WorldPlan.RemixTerrainActive)
                    {
                        // Remix's relocated surface starts at playable depth 0 with the
                        // same surface/subsoil band; deeper samples count the biome's
                        // rock/soil base solid rather than the normal-column Underground().
                        model = depth == 0 ? surfaceModel : depth < 5 ? subsoilModel : rockModel;
                    }
                    else
                    {
                        model = depth == 0
                            ? surfaceModel
                            : depth < 5
                                ? subsoilModel
                                : (int)WorldFeatures.Underground(x, y, z, depth, (ushort)rockModel);
                    }
                    if (sets.BaseSolid.Contains(model)) baseSolidSamples++;
                }
            }
        }

        long baseSolidEstimated = baseSolidSamples * SurveyStrideXZ * SurveyStrideXZ * SurveyStrideDepth;
        long solidCount = baseSolidEstimated + hallow + corrupt + crimson;
        return FromCounts(hallow, corrupt, crimson, solidCount);
    }

    /// <summary>Get the cached deterministic macro survey, or a test override when installed.</summary>
    public static PuritySnapshot GetSnapshot(Main? main)
    {
        if (main == null) return FromPercentages(0, 0, 0);
        var entry = Caches.GetValue(main, _ => new CacheEntry());
        if (entry.HasOverride) return entry.OverrideSnapshot;

        bool hardmode = WorldPlan.HardmodeActive;
        int remix = WorldPlan.RemixTerrainActive ? 1 : 0;
        string key = $"{WorldPlan.Seed}|{WorldPlan.Evil}|{(hardmode ? 1 : 0)}|{remix}|{WorldPlan.AetherX}|{WorldPlan.AetherZ}|{WorldPlan.AetherCenterY}";
        if (!entry.HasCached || entry.Key != key)
        {
            entry.Cached = ComputeSurvey(main, hardmode);
            entry.Key = key;
            entry.HasCached = true;
        }
        return entry.Cached;
    }

    public static void SetOverrideForTest(Main? main, int hallowPercent, int corruptPercent, int crimsonPercent)
    {
        if (main == null) return;
        var entry = Caches.GetValue(main, _ => new CacheEntry());
        entry.HasOverride = true;
        entry.OverrideSnapshot = FromPercentages(hallowPercent, corruptPercent, crimsonPercent);
    }

    public static void ClearOverrideForTest(Main? main)
    {
        if (main == null) return;
        var entry = Caches.GetValue(main, _ => new CacheEntry());
        entry.HasOverride = false;
    }

    private static string Localized(string key, params object[] args)
    {
        string pattern = TranslationServer.Translate(key).ToString();
        return args.Length == 0 ? pattern : string.Format(pattern, args);
    }

    public static string GetWorldStatusDialog(Main? main, out bool worldIsEntirelyPure)
    {
        var snapshot = GetSnapshot(main);
        return GetWorldStatusDialog(
            main?.WorldName ?? string.Empty,
            snapshot.HallowPercent,
            snapshot.CorruptPercent,
            snapshot.CrimsonPercent,
            out worldIsEntirelyPure);
    }

    /// <summary>
    /// Exact port of <c>Lang.GetDryadWorldStatusDialog</c> (string formatting, branch order,
    /// description selection and worldIsEntirelyPure flag).
    /// </summary>
    public static string GetWorldStatusDialog(
        string worldName,
        int tGood,
        int tEvil,
        int tBlood,
        out bool worldIsEntirelyPure)
    {
        worldIsEntirelyPure = false;
        string text;
        if (tGood > 0 && tEvil > 0 && tBlood > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusAll", worldName, tGood, tEvil, tBlood);
        }
        else if (tGood > 0 && tEvil > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusHallowCorrupt", worldName, tGood, tEvil);
        }
        else if (tGood > 0 && tBlood > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusHallowCrimson", worldName, tGood, tBlood);
        }
        else if (tEvil > 0 && tBlood > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusCorruptCrimson", worldName, tEvil, tBlood);
        }
        else if (tEvil > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusCorrupt", worldName, tEvil);
        }
        else if (tBlood > 0)
        {
            text = Localized("Town.DryadSpecialText.WorldStatusCrimson", worldName, tBlood);
        }
        else
        {
            if (tGood <= 0)
            {
                text = Localized("Town.DryadSpecialText.WorldStatusPure", worldName);
                worldIsEntirelyPure = true;
                return text;
            }

            text = Localized("Town.DryadSpecialText.WorldStatusHallow", worldName, tGood);
        }

        int evilTotal = tEvil + tBlood;
        string description;
        if ((double)tGood * 1.2 >= (double)evilTotal && (double)tGood * 0.8 <= (double)evilTotal)
            description = Localized("Town.DryadSpecialText.WorldDescriptionBalanced");
        else if (tGood >= evilTotal)
            description = Localized("Town.DryadSpecialText.WorldDescriptionFairyTale");
        else if (evilTotal > tGood + 20)
            description = Localized("Town.DryadSpecialText.WorldDescriptionGrim");
        else if (evilTotal <= 5)
            description = Localized("Town.DryadSpecialText.WorldDescriptionClose");
        else
            description = Localized("Town.DryadSpecialText.WorldDescriptionWork");

        return $"{text} {description}";
    }
}
