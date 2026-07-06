using System.Collections.Generic;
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
    /// <summary>Large-scale temperature noise (frequency ~0.0003).</summary>
    public static readonly FastNoiseLite TemperatureNoise = new()
    {
        Frequency = 0.0003f,
        FractalOctaves = 2,
    };

    /// <summary>Large-scale humidity noise (frequency ~0.0004).</summary>
    public static readonly FastNoiseLite HumidityNoise = new()
    {
        Frequency = 0.0004f,
        FractalOctaves = 2,
    };

    /// <summary>
    /// Seed all noise generators (temperature, humidity, terrain) from the
    /// world seed. Called once during world load for deterministic biome
    /// placement.
    /// </summary>
    public static void SeedAll(int seed)
    {
        TemperatureNoise.Seed = seed + 1000;
        HumidityNoise.Seed = seed + 2000;
        Generator.SeedTerrainNoise(seed);
    }

    // ── World-generation biome (noise-based) ──────────────────────────

    /// <summary>
    /// Resolve which biome to generate at a given world XZ position using
    /// temperature and humidity noise. Biomes are checked in priority order
    /// — first match wins. Forest is the default fallback.
    /// Returns the biome ID string (e.g. "Forest", "Desert").
    /// Used by <see cref="Generator"/> during chunk generation.
    /// </summary>
    public static string GetGenerationBiome(float worldX, float worldZ)
    {
        float temp = TemperatureNoise.GetNoise2D(worldX, worldZ);
        float humid = HumidityNoise.GetNoise2D(worldX, worldZ);

        // Desert: hot and dry
        if (temp > 0.35f && humid < -0.1f)
            return "Desert";

        // Snow: cold
        if (temp < -0.35f)
            return "Snow";

        // Jungle: warm and wet
        if (temp > 0.1f && humid > 0.3f)
            return "Jungle";

        // Default: Forest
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
        var bufSize = new Vector3I(
            scanRadiusXZ * 2 + 1,
            scanRadiusY * 2 + 1,
            scanRadiusXZ * 2 + 1
        );
        var bufOrigin = voxelCenter - new Vector3I(scanRadiusXZ, scanRadiusY, scanRadiusXZ);

        var buffer = new VoxelBuffer();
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

    /// <summary>
    /// Scan a <see cref="VoxelBuffer"/> and count how many blocks belong
    /// to each biome, based on each block type's <see cref="BlockInfo.BiomeAffiliation"/>.
    /// </summary>
    public static Dictionary<string, int> CountBiomeBlocks(VoxelBuffer buffer)
    {
        var counts = new Dictionary<string, int>();
        var size = buffer.GetSize();
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;

        for (int z = 0; z < size.Z; ++z)
        {
            for (int y = 0; y < size.Y; ++y)
            {
                for (int x = 0; x < size.X; ++x)
                {
                    int modelIndex = (int)buffer.GetVoxel(x, y, z, channel);
                    var blockId = BlockIdFromModel(modelIndex);
                    var affiliation = Blocks.Info(blockId).BiomeAffiliation;
                    if (affiliation != null)
                    {
                        counts.TryGetValue(affiliation, out int current);
                        counts[affiliation] = current + 1;
                    }
                }
            }
        }

        return counts;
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

    /// <summary>
    /// Map a voxel model index back to a block ID string.
    /// Uses a linear scan of all registered blocks — acceptable
    /// because the registry is small.
    /// </summary>
    private static string BlockIdFromModel(int modelIndex)
    {
        foreach (var kv in BiomeRegistry.Data)
        {
            if (Blocks.Model(kv.Key) == modelIndex)
                return kv.Key;
        }
        // Also check Blocks directly for blocks not associated with any biome
        foreach (var kv in BiomeRegistry.Data)
        {
            // Try all known block IDs from the biome's block references
            var info = kv.Value;
            if (Blocks.Model(info.SurfaceBlock) == modelIndex)
                return info.SurfaceBlock;
            if (Blocks.Model(info.SubsurfaceBlock) == modelIndex)
                return info.SubsurfaceBlock;
            if (Blocks.Model(info.UndergroundBlock) == modelIndex)
                return info.UndergroundBlock;
        }
        return "Air";
    }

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
            <= 5   => DepthLayer.Surface,
            <= 100 => DepthLayer.Underground,
            <= 400 => DepthLayer.Cavern,
            _      => DepthLayer.Underworld,
        };
    }

    /// <summary>
    /// Compute the biome-aware surface height (in voxels) at a given
    /// world XZ position. Used by both terrain generation and the spawn
    /// system for depth-layer calculation.
    /// </summary>
    public static int GetSurfaceHeight(float worldX, float worldZ)
    {
        float rawNoise = Generator.Noise.GetNoise2D(worldX, worldZ);
        var biome = GetGenerationBiome(worldX, worldZ);
        var info = BiomeRegistry.Data[biome];
        float modifiedNoise = rawNoise * info.HeightMultiplier;
        return Generator.ConvertNoiseToHeight(modifiedNoise) + (int)info.BaseHeightOffset;
    }
}
