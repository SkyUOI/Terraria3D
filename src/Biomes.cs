using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D.modding;

namespace Terraria3D;

/// <summary>Vertical depth layer relative to the surface.</summary>
public enum DepthLayer
{
    /// <summary>0–5 blocks below the surface.</summary>
    Surface,
    /// <summary>5–100 blocks below the surface.</summary>
    Underground,
    /// <summary>100–400 blocks below the surface.</summary>
    Cavern,
    /// <summary>400+ blocks below the surface.</summary>
    Underworld,
}

/// <summary>
/// Data-driven biome definition. Determines surface blocks, terrain shape,
/// noise thresholds for world generation, and the minimum number of
/// biome-affiliated blocks needed to activate this biome at runtime.
/// </summary>
public record BiomeInfo(
    string Name,
    string SurfaceBlock,
    string SubsurfaceBlock,
    string UndergroundBlock,
    float HeightMultiplier,
    float BaseHeightOffset,
    float TempThreshold,
    float HumidThreshold,
    /// <summary>
    /// Minimum number of blocks with this biome's affiliation needed within
    /// the scan area for the biome to activate. Forest has threshold 0
    /// (always active by default when no other biome qualifies).
    /// </summary>
    int BlockThreshold = 0
);

/// <summary>
/// Registry of all biome definitions. Delegates to
/// <see cref="ModLoader.Content"/> after mod loading.
/// </summary>
public static class BiomeRegistry
{
    private static IReadOnlyDictionary<string, BiomeInfo>? _data;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, BiomeInfo> registry)
    {
        _data = registry;
    }

    public static IReadOnlyDictionary<string, BiomeInfo> Data =>
        _data ?? new Dictionary<string, BiomeInfo>();

    /// <summary>Priority order for biome resolution (first to reach threshold wins).</summary>
    public static string[] PriorityOrder { get; internal set; } =
        ["Desert", "Snow", "Jungle", "Forest"];
}

/// <summary>
/// Biome detection — two separate systems:
/// <list type="bullet">
/// <item><see cref="GetGenerationBiome"/> — noise-based, used during world generation</item>
/// <item><see cref="GetBiome"/> — block-counting based, used at runtime for spawning</item>
/// </list>
/// Must be seeded via <see cref="SeedAll"/> during world load.
/// </summary>
public static class BiomeDetector
{
    /// <summary>Large-scale temperature noise scaled to explorable ~200-block biomes.</summary>
    public static readonly FastNoiseLite TemperatureNoise = new()
    {
        Frequency = 0.0042f,
        FractalOctaves = 2,
    };

    /// <summary>Large-scale humidity noise scaled to explorable ~180-block biomes.</summary>
    public static readonly FastNoiseLite HumidityNoise = new()
    {
        Frequency = 0.0048f,
        FractalOctaves = 2,
    };

    /// <summary>World Evil band noise (Corruption or Crimson chosen at world creation).</summary>
    public static readonly FastNoiseLite EvilNoise = new()
    {
        Frequency = 0.0055f,
        FractalOctaves = 2,
    };

    /// <summary>Organic domain-warp noise for natural Terraria biome borders.</summary>
    public static readonly FastNoiseLite BiomeWarpNoise = new()
    {
        Frequency = 0.018f,
        FractalOctaves = 2,
    };

    /// <summary>Vanilla TerrainPass feature selector (Plateau / Hill / Dale / Mountain / Valley).</summary>
    public static readonly FastNoiseLite FeatureNoise = new()
    {
        Frequency = 0.0046f,
        FractalOctaves = 2,
    };

    /// <summary>Fine surface micro-relief for authentic Terraria stepped hillside contour.</summary>
    public static readonly FastNoiseLite DetailNoise = new()
    {
        Frequency = 0.028f,
        FractalOctaves = 2,
    };

    public static string WorldEvil { get; set; } = "Corruption";

    /// <summary>
    /// Seed all noise generators (temperature, humidity, evil, terrain) from the
    /// world seed. Called once during world load for deterministic biome
    /// placement.
    /// </summary>
    public static void SeedAll(int seed, bool drunkWorld = false, bool getGoodWorld = false, bool remixWorld = false,
        bool notTheBeesWorld = false, bool noTrapsWorld = false, bool tenthAnniversaryWorld = false)
    {
        TemperatureNoise.Seed = seed + 1000;
        HumidityNoise.Seed = seed + 2000;
        EvilNoise.Seed = seed + 3000;
        BiomeWarpNoise.Seed = seed + 4000;
        FeatureNoise.Seed = seed + 5000;
        DetailNoise.Seed = seed + 6000;
        WorldPlan.Configure(seed, WorldEvil, drunkWorld, getGoodWorld, remixWorld, notTheBeesWorld,
            noTrapsWorld, tenthAnniversaryWorld);
        Generator.SeedTerrainNoise(seed);
    }

    // ── World-generation biome (vanilla-structured macro map + outer world) ──

    private static (float wx, float wz) WarpBiomeCoords(float worldX, float worldZ)
    {
        float warpX = BiomeWarpNoise.GetNoise2D(worldX + 31.7f, worldZ - 19.3f) * 18f;
        float warpZ = BiomeWarpNoise.GetNoise2D(worldX - 73.1f, worldZ + 51.9f) * 18f;
        return (worldX + warpX, worldZ + warpZ);
    }

    private static float MacroSectorWeight(float wx, float wz, float cx, float cz, float rx, float rz)
    {
        float dx = (wx - cx) / rx;
        float dz = (wz - cz) / rz;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        return 1f - Mathf.SmoothStep(0.65f, 1.12f, d);
    }

    public static string GetGenerationBiome(float worldX, float worldZ)
    {
        float distSq = worldX * worldX + worldZ * worldZ;
        // Central Forest clearing around spawn & starter pond (vanilla TerrainPass 45%-55% spawn protection).
        if (distSq < 36f * 36f)
            return "Forest";

        // Keep Dungeon entrance area clear of world evil.
        float ddx = worldX - WorldPlan.DungeonX;
        float ddz = worldZ - WorldPlan.DungeonZ;
        bool nearDungeon = ddx * ddx + ddz * ddz < 28f * 28f;

        var (wx, wz) = WarpBiomeCoords(worldX, worldZ);

        // World evil: in this infinite 3D world, BOTH Corruption and Crimson coexist naturally
        // around their chasms and across outer evil bands, clear of spawn & Dungeon.
        if (!nearDungeon)
        {
            float corrDx = wx - WorldPlan.CorruptionX, corrDz = wz - WorldPlan.CorruptionZ;
            if (corrDx * corrDx + corrDz * corrDz < 28f * 28f && BiomeRegistry.Data.ContainsKey("Corruption"))
                return "Corruption";
            float crimDx = wx - WorldPlan.CrimsonX, crimDz = wz - WorldPlan.CrimsonZ;
            if (crimDx * crimDx + crimDz * crimDz < 28f * 28f && BiomeRegistry.Data.ContainsKey("Crimson"))
                return "Crimson";
            if (distSq > 120f * 120f)
            {
                float evilN = EvilNoise.GetNoise2D(worldX, worldZ);
                if (evilN > 0.34f && BiomeRegistry.Data.ContainsKey("Corruption"))
                    return "Corruption";
                if (evilN < -0.34f && BiomeRegistry.Data.ContainsKey("Crimson"))
                    return "Crimson";
            }
        }

        // Guaranteed vanilla macro sectors inside the 360x300 playable world:
        // - Jungle around Jungle Temple & Underground Beehives (-X, -Z quadrant, opposite Dungeon)
        if (MacroSectorWeight(wx, wz, -86f, -66f, 54f, 50f) > 0.42f)
            return "Jungle";

        // - Snow / Tundra on the Dungeon side (+X, -Z quadrant, vanilla IceBiome on dungeonSide)
        if (!nearDungeon && MacroSectorWeight(wx, wz, 76f, -72f, 52f, 48f) > 0.42f)
            return "Snow";

        // - Desert dunes in the warm southern-west sector (-X, +Z quadrant)
        if (MacroSectorWeight(wx, wz, -74f, 82f, 52f, 44f) > 0.42f)
            return "Desert";

        // Outer world beyond the macro sectors: climate-driven biomes using warped coordinates
        // (no circular arc cutoff) with explorable ~200-block patches.
        float warpedDistSq = wx * wx + wz * wz;
        if (warpedDistSq > 142f * 142f)
        {
            float temp = TemperatureNoise.GetNoise2D(wx, wz);
            float humid = HumidityNoise.GetNoise2D(wx, wz);

            if (temp > 0.28f && humid < -0.05f)
                return "Desert";
            if (temp < -0.28f)
                return "Snow";
            if (temp > 0.05f && humid > 0.24f)
                return "Jungle";
        }

        return "Forest";
    }

    // ── Runtime biome detection (block-counting) ──────────────────────

    /// <summary>
    /// Detect the active biome at a voxel position by counting surrounding
    /// blocks. Copies a voxel buffer around <paramref name="voxelCenter"/>,
    /// tallies each block's <see cref="BlockInfo.BiomeAffiliation"/>, and
    /// returns the first biome in priority order whose threshold is met.
    /// Forest (threshold 0) is the default fallback.
    /// </summary>
    /// <param name="voxelCenter">Center of the scan area in voxel coordinates.</param>
    /// <param name="voxelTool">VoxelTool obtained from the VoxelTerrain.</param>
    /// <param name="scanRadiusXZ">Half-size of the scan area in X and Z (default 16 → 33×33 buffer).</param>
    /// <param name="scanRadiusY">Half-size of the scan area in Y (default 8 → 17-tall buffer).</param>
    public static string GetBiome(
        Vector3I voxelCenter,
        VoxelTool voxelTool,
        int scanRadiusXZ = 16,
        int scanRadiusY = 8)
    {
        // 3D Ocean layer: outer X strips of the macro world near/above the local surface,
        // mapping vanilla's left/right ocean bands (WorldGen.oceanDepths + zone check).
        if (WorldPlan.IsInOceanBandVoxelX(voxelCenter.X) &&
            voxelCenter.Y >= GetPlayableSurfaceHeight(voxelCenter.X, voxelCenter.Z) - 10)
            return "Ocean";

        var bufSize = new Vector3I(
            scanRadiusXZ * 2 + 1,
            scanRadiusY * 2 + 1,
            scanRadiusXZ * 2 + 1
        );
        var bufOrigin = voxelCenter - new Vector3I(scanRadiusXZ, scanRadiusY, scanRadiusXZ);

        using var buffer = new VoxelBuffer();
        buffer.Create(bufSize.X, bufSize.Y, bufSize.Z);

        // Copy terrain voxels into the local buffer (type channel only)
        voxelTool.Copy(
            bufOrigin,
            buffer,
            1,
            withMetadata: false
        );

        var counts = CountBiomeBlocks(buffer);
        return ResolveFromCounts(counts);
    }

    /// <summary>Runtime non-ocean biome set at a voxel position (vanilla independent Zones).</summary>
    public static HashSet<string> GetBiomeSet(
        Vector3I voxelCenter,
        VoxelTool voxelTool,
        int scanRadiusXZ = 16,
        int scanRadiusY = 8)
    {
        var result = new HashSet<string>();
        if (WorldPlan.IsInOceanBandVoxelX(voxelCenter.X) &&
            voxelCenter.Y >= GetPlayableSurfaceHeight(voxelCenter.X, voxelCenter.Z) - 10)
        {
            result.Add("Ocean");
            return result;
        }

        var bufSize = new Vector3I(
            scanRadiusXZ * 2 + 1,
            scanRadiusY * 2 + 1,
            scanRadiusXZ * 2 + 1
        );
        var bufOrigin = voxelCenter - new Vector3I(scanRadiusXZ, scanRadiusY, scanRadiusXZ);

        using var buffer = new VoxelBuffer();
        buffer.Create(bufSize.X, bufSize.Y, bufSize.Z);
        voxelTool.Copy(bufOrigin, buffer, 1, withMetadata: false);

        var counts = CountZoneBlocks(buffer);
        foreach (var biome in BiomeRegistry.PriorityOrder)
        {
            if (biome == "Forest" || !BiomeRegistry.Data.TryGetValue(biome, out var info))
                continue;
            if (counts.GetValueOrDefault(biome, 0) >= info.BlockThreshold)
                result.Add(biome);
        }
        if (result.Count == 0) result.Add("Forest");
        return result;
    }

    /// <summary>
    /// Scan a <see cref="VoxelBuffer"/> and count how many blocks belong
    /// to each biome, based on each block type's <see cref="BlockInfo.BiomeAffiliation"/>.
    /// </summary>
    public static Dictionary<string, int> CountBiomeBlocks(VoxelBuffer buffer) =>
        CountBlocks(buffer, false);

    /// <summary>
    /// SceneMetrics-count style biome tally for fishing zones: vanilla SnowTileCount includes
    /// the infected ice tiles 163/164/200 (PurpleIceBlock/PinkIceBlock/RedIceBlock), so those
    /// blocks count toward both Snow and their Hallow/Corruption/Crimson zone.
    /// </summary>
    public static Dictionary<string, int> CountZoneBlocks(VoxelBuffer buffer) =>
        CountBlocks(buffer, true);

    private static string?[] _affiliationByModel = Array.Empty<string?>();
    private static bool[] _tintedIceByModel = Array.Empty<bool>();
    private static bool[] _modelCached = Array.Empty<bool>();

    private static void EnsureModelCacheSize(int modelIndex)
    {
        if (modelIndex < _modelCached.Length) return;
        int next = Math.Max(4096, _modelCached.Length * 2);
        while (next <= modelIndex) next *= 2;
        Array.Resize(ref _affiliationByModel, next);
        Array.Resize(ref _tintedIceByModel, next);
        Array.Resize(ref _modelCached, next);
    }

    private static Dictionary<string, int> CountBlocks(VoxelBuffer buffer, bool tintedIceCountsAsSnow)
    {
        var counts = new Dictionary<string, int>();
        var size = buffer.GetSize();
        int total = size.X * size.Y * size.Z;
        if (total <= 0) return counts;

        const VoxelBuffer.ChannelId channelId = VoxelBuffer.ChannelId.ChannelType;
        var depth = buffer.GetChannelDepth((uint)channelId);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            if (raw.Length >= total * 2)
            {
                ReadOnlySpan<ushort> models = MemoryMarshal.Cast<byte, ushort>(raw.AsSpan(0, total * 2));
                TallyModels(models, counts, tintedIceCountsAsSnow);
                return counts;
            }
        }
        else if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            int n = Math.Min(raw.Length, total);
            for (int i = 0; i < n; i++)
            {
                int modelIndex = raw[i];
                if (modelIndex == 0) continue;
                TallyOneModel(modelIndex, counts, tintedIceCountsAsSnow);
            }
            return counts;
        }

        uint channel = (uint)channelId;
        for (int z = 0; z < size.Z; ++z)
        {
            for (int y = 0; y < size.Y; ++y)
            {
                for (int x = 0; x < size.X; ++x)
                {
                    int modelIndex = (int)buffer.GetVoxel(x, y, z, channel);
                    if (modelIndex == 0) continue;
                    TallyOneModel(modelIndex, counts, tintedIceCountsAsSnow);
                }
            }
        }

        return counts;
    }

    private static void TallyModels(ReadOnlySpan<ushort> models, Dictionary<string, int> counts, bool tintedIceCountsAsSnow)
    {
        for (int i = 0; i < models.Length; i++)
        {
            int modelIndex = models[i];
            if (modelIndex == 0) continue;
            TallyOneModel(modelIndex, counts, tintedIceCountsAsSnow);
        }
    }

    private static void TallyOneModel(int modelIndex, Dictionary<string, int> counts, bool tintedIceCountsAsSnow)
    {
        string? affiliation;
        bool isTintedIce;
        if ((uint)modelIndex < 65536u)
        {
            if (modelIndex >= _modelCached.Length)
                EnsureModelCacheSize(modelIndex);
            if (!_modelCached[modelIndex])
            {
                string blockId = Blocks.Id(modelIndex);
                string? aff = Blocks.Info(blockId).BiomeAffiliation;
                _affiliationByModel[modelIndex] = aff;
                _tintedIceByModel[modelIndex] = aff != "Snow" && blockId is
                    "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock";
                _modelCached[modelIndex] = true;
            }
            affiliation = _affiliationByModel[modelIndex];
            isTintedIce = _tintedIceByModel[modelIndex];
        }
        else
        {
            string blockId = Blocks.Id(modelIndex);
            affiliation = Blocks.Info(blockId).BiomeAffiliation;
            isTintedIce = affiliation != "Snow" && blockId is
                "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock";
        }

        if (affiliation != null)
        {
            counts.TryGetValue(affiliation, out int current);
            counts[affiliation] = current + 1;
        }
        if (tintedIceCountsAsSnow && isTintedIce)
        {
            counts.TryGetValue("Snow", out int snow);
            counts["Snow"] = snow + 1;
        }
    }

    /// <summary>
    /// Determine the active biome from block counts, checking each biome
    /// in priority order. Returns the first biome whose count meets or
    /// exceeds its <see cref="BiomeInfo.BlockThreshold"/>. Forest (threshold 0)
    /// always matches as a fallback.
    /// </summary>
    public static string ResolveFromCounts(Dictionary<string, int> counts)
    {
        foreach (var biome in BiomeRegistry.PriorityOrder)
        {
            if (!BiomeRegistry.Data.TryGetValue(biome, out var info))
                continue;
            int threshold = info.BlockThreshold;
            int count = counts.GetValueOrDefault(biome, 0);
            if (count >= threshold)
                return biome;
        }

        return "Forest";
    }

    // ── Hardmode infection & purification tables ───────────────────────

    /// <summary>Vanilla biome family associated with an infected source block (Hallow/Corruption/Crimson).</summary>
    public static string GetInfectionBiome(string? blockId) => blockId switch
    {
        "HallowedGrass" or "Pearlstone" or "Pearlsand" or "PinkIceBlock" or
            "HallowSandstone" or "HallowHardenedSand" => "Hallow",
        "CorruptGrass" or "Ebonstone" or "PurpleIceBlock" or
            "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand" => "Corruption",
        "CrimsonGrass" or "Crimstone" or "FleshBlock" or "RedIceBlock" or
            "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand" => "Crimson",
        _ => string.Empty,
    };

    public static bool IsInfectionSource(string? blockId) =>
        !string.IsNullOrEmpty(GetInfectionBiome(blockId));

    /// <summary>Blocks eligible for Hardmode biome spread (base terrain and opposing infections).</summary>
    public static bool IsInfectionTarget(string? blockId) => blockId is
        "Grass" or "Dirt" or "JungleGrass" or "Stone" or "Sand" or "Sandstone" or "HardenedSand" or "Snow" or "Ice" or "Mud" or
        "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" or
        "HallowedGrass" or "Pearlstone" or "Pearlsand" or "CorruptGrass" or "Ebonstone" or
        "CrimsonGrass" or "Crimstone" or "FleshBlock" or
        "EbonsandBlock" or "CrimsandBlock" or
        "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" or
        "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand";

    /// <summary>Green Solution / Purification Powder restoration table (vanilla WorldGen.Convert type 0).</summary>
    public static string PurifyBlockId(string? blockId) => blockId switch
    {
        "CorruptGrass" or "CrimsonGrass" or "HallowedGrass" => "Grass",
        "Ebonstone" or "Crimstone" or "Pearlstone" or "FleshBlock" => "Stone",
        "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" => "Ice",
        "Pearlsand" or "EbonsandBlock" or "CrimsandBlock" => "Sand",
        "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" => "Sandstone",
        "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand" => "HardenedSand",
        "PearlwoodTrunk" => "Trunk",
        _ => blockId ?? string.Empty,
    };

    // ── Depth & surface utilities ─────────────────────────────────────

    /// <summary>
    /// Get the depth layer for a given voxel Y coordinate relative to
    /// the surface height at that column.
    /// </summary>
    public static DepthLayer GetDepthLayer(int voxelY, int surfaceHeight)
    {
        int depthBelowSurface = surfaceHeight - voxelY;

        return depthBelowSurface switch
        {
            <= 5 => DepthLayer.Surface,
            <= 100 => DepthLayer.Underground,
            <= 400 => DepthLayer.Cavern,
            _ => DepthLayer.Underworld,
        };
    }

    /// <summary>Gameplay surface elevation: normal terrain surface, or the relocated Remix
    /// cavern surface ground for Don't Dig Up worlds.</summary>
    public static int GetPlayableSurfaceHeight(float worldX, float worldZ)
    {
        int height = GetSurfaceHeight(worldX, worldZ);
        return WorldPlan.RemixTerrainActive ? height - WorldPlan.RemixSurfaceGroundDepth : height;
    }

    /// <summary>Remix-aware depth layer using the compressed Don't Dig Up bands:
    /// upper inverted cavern -> open surface headroom/ground -> surface dirt band ->
    /// mushroom layer -> Underworld.</summary>
    public static DepthLayer GetDepthLayerAt(int voxelX, int voxelY, int voxelZ)
    {
        int normalSurface = GetSurfaceHeight(voxelX, voxelZ);
        if (!WorldPlan.RemixTerrainActive)
            return GetDepthLayer(voxelY, normalSurface);
        int depth = normalSurface - voxelY;
        if (depth <= 0) return DepthLayer.Surface;
        if (depth < WorldPlan.RemixCeilingDepth) return DepthLayer.Cavern;
        if (depth <= WorldPlan.RemixSurfaceGroundDepth + 6) return DepthLayer.Surface;
        if (depth < WorldPlan.RemixMushroomLowDepth) return DepthLayer.Underground;
        if (depth < WorldPlan.RemixMushroomHighDepth) return DepthLayer.Cavern;
        return DepthLayer.Underworld;
    }

    /// <summary>
    /// Compute the vanilla-inspired smooth surface height (in voxels) at a given
    /// world XZ position. Uses continuous Plateau/Hill/Dale/Mountain/Valley feature
    /// blending (TerrainPass.cs), C1-smooth biome elevation weights (eliminating
    /// hard cliffs at biome borders), spawn/pond flattening, and sloped coastal
    /// Ocean beaches.
    /// </summary>
    public static int GetSurfaceHeight(float worldX, float worldZ)
    {
        float distance = new Vector2(worldX, worldZ).Length();
        float spawnWeight = Mathf.SmoothStep(6f, 34f, distance);
        if (spawnWeight <= 0.0001f)
            return 50;

        var (wx, wz) = WarpBiomeCoords(worldX, worldZ);

        // Smooth C1 biome elevation weights (no hard discontinuities across borders).
        float jungleW = MacroSectorWeight(wx, wz, -86f, -66f, 54f, 50f);
        float snowW = MacroSectorWeight(wx, wz, 76f, -72f, 52f, 48f);
        float desertW = MacroSectorWeight(wx, wz, -74f, 82f, 52f, 44f);
        if (distance > 160f)
        {
            float outerT = Mathf.SmoothStep(160f, 200f, distance);
            float temp = TemperatureNoise.GetNoise2D(wx, wz);
            float humid = HumidityNoise.GetNoise2D(wx, wz);
            snowW = Mathf.Max(snowW, outerT * Mathf.SmoothStep(-0.15f, -0.45f, temp));
            desertW = Mathf.Max(desertW, outerT * Mathf.SmoothStep(0.15f, 0.45f, temp) * Mathf.SmoothStep(0.05f, -0.25f, humid));
            jungleW = Mathf.Max(jungleW, outerT * Mathf.SmoothStep(-0.05f, 0.25f, temp) * Mathf.SmoothStep(0.10f, 0.40f, humid));
        }

        float biomeOffset = snowW * 5.5f - desertW * 2.5f + jungleW * 1.8f;
        float biomeAmp = 1f + snowW * 0.14f - desertW * 0.25f + jungleW * 0.06f;

        // Vanilla TerrainPass feature regime: Plateau (low), Hill/Dale (medium), Mountain/Valley (high outside spawn).
        float feat = FeatureNoise.GetNoise2D(worldX, worldZ);
        float plateauToHill = Mathf.SmoothStep(-0.35f, 0.15f, feat);
        float mountainSuppress = Mathf.SmoothStep(38f, 75f, distance);
        float hillToMountain = Mathf.SmoothStep(0.28f, 0.68f, feat) * mountainSuppress;
        float featureAmp = Mathf.Lerp(0.32f, 0.85f, plateauToHill) + hillToMountain * 0.55f;

        float baseNoise = Generator.Noise.GetNoise2D(worldX, worldZ);
        float detail = DetailNoise.GetNoise2D(worldX, worldZ) * 1.6f;
        // Subtle mountain ridge lift when in Mountain regime (vanilla TerrainFeatureType.Mountain).
        float ridgeLift = hillToMountain * Mathf.Max(0f, 1f - Mathf.Abs(baseNoise) * 1.4f) * 6.5f;

        float raw = 50f + (baseNoise * 22f * featureAmp * biomeAmp + detail + ridgeLift + biomeOffset) * spawnWeight;
        raw = Mathf.Clamp(raw, 36f, 78f);

        // Gently flatten around the starter pond site so its rim sits naturally in a meadow.
        float pondDist = new Vector2(worldX - WorldPlan.PondX, worldZ - WorldPlan.PondZ).Length();
        if (pondDist < 10f)
        {
            float pondFlat = 1f - Mathf.SmoothStep(4.5f, 10f, pondDist);
            raw = Mathf.Lerp(raw, 50f, pondFlat * 0.85f);
        }

        // Vanilla OceanSand & BeachesAndOceanCleanup: smooth coastal slope into sandy beaches
        // (|x| 144..166 stays gently above sea level Y=44 for dry shore & Magic/Ocean Conch)
        // and deep sloping ocean basin (|x| 167..196 drops down to seabed Y=20 for 24-block-deep Ocean).
        float absX = Mathf.Abs(worldX);
        if (absX > 134f && Mathf.Abs(worldZ) <= WorldPlan.MacroHalfZ + 24)
        {
            float shoreBlend = Mathf.SmoothStep(134f, 152f, absX);
            float shoreTarget = Mathf.Lerp(47f, 45f, Mathf.SmoothStep(146f, 166f, absX));
            raw = Mathf.Lerp(raw, shoreTarget, shoreBlend);
            if (absX > WorldPlan.OceanWaterStartX - 1f)
            {
                float basinT = Mathf.SmoothStep(WorldPlan.OceanWaterStartX - 1f, WorldPlan.MacroHalfX + 16f, absX);
                float basinFloor = Mathf.Lerp(44.5f, WorldPlan.OceanSeabedFloorY, basinT);
                raw = Mathf.Min(raw, basinFloor);
            }
        }

        return Mathf.RoundToInt(raw);
    }

    public static int GetSurfaceHeight(float worldX, float worldZ, BiomeInfo info) =>
        GetSurfaceHeight(worldX, worldZ);
}
