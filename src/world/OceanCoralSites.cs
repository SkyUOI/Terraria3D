using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>A deterministic natural ocean-floor coral site (vanilla Coral tile 81 / item 275).</summary>
public readonly record struct OceanCoralSite(Vector3I VoxelPos, int Variant);

/// <summary>
/// Vanilla WorldGen.CactusPalmTreesAndCoral grows Coral tiles across the ocean seabed.
/// This 3D mapping scatters deterministic harvestable coral decoration models along both
/// deep ocean floors, clear of the water surface. Sites are world-seed dependent and
/// harvested sites are remembered by <see cref="WorldPersistence"/>.
/// </summary>
public static class OceanCoralSites
{
    public const int RowsPerOcean = 12;
    public const int BandsPerRow = 2;
    public const int TotalSites = RowsPerOcean * BandsPerRow * 2;
    private const uint SiteSalt = 0xC04A1u;

    public static IReadOnlyList<OceanCoralSite> Build()
    {
        var sites = new List<OceanCoralSite>(TotalSites);
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            int side = sideIndex == 0 ? -1 : 1;
            for (int row = 0; row < RowsPerOcean; row++)
            {
                for (int band = 0; band < BandsPerRow; band++)
                {
                    int index = (sideIndex * RowsPerOcean + row) * BandsPerRow + band;
                    uint h = WorldPlan.HashSeed(WorldPlan.Seed, SiteSalt + (uint)index * 97u);
                    int xMag = (band == 0 ? 176 + (int)(h % 8u) : 188 + (int)(h % 7u));
                    int z = -150 + row * 27 + (int)((h >> 8) % 17u) - 8;
                    int x = side * xMag;
                    int y = BiomeDetector.GetPlayableSurfaceHeight(x, z) + 1;
                    int variant = (int)((h >> 20) & 3u);
                    sites.Add(new OceanCoralSite(new Vector3I(x, y, z), variant));
                }
            }
        }
        return sites;
    }

    public static string Key(Vector3I pos) => $"{pos.X}_{pos.Y}_{pos.Z}";
}
