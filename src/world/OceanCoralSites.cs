using System;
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
        int oceanInner = Math.Max(WorldPlan.OceanWaterStartX + 4, WorldPlan.OceanStartX + 10);
        int oceanOuter = Math.Max(oceanInner + 8,
            WorldPlan.IsBounded ? WorldPlan.BoundHalfX - 6 : WorldPlan.OceanWaterStartX + 26);
        int band0Span = Math.Max(4, (oceanOuter - oceanInner) / 2);
        int band1Base = Math.Min(oceanOuter - 4, oceanInner + band0Span);
        int band1Span = Math.Max(4, oceanOuter - band1Base);
        int halfZ = Math.Max(48, WorldPlan.MacroHalfZ);
        int zStep = Math.Max(8, (halfZ * 2) / RowsPerOcean);
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            int side = sideIndex == 0 ? -1 : 1;
            for (int row = 0; row < RowsPerOcean; row++)
            {
                for (int band = 0; band < BandsPerRow; band++)
                {
                    int index = (sideIndex * RowsPerOcean + row) * BandsPerRow + band;
                    uint h = WorldPlan.HashSeed(WorldPlan.Seed, SiteSalt + (uint)index * 97u);
                    int xMag = band == 0
                        ? oceanInner + (int)(h % (uint)band0Span)
                        : band1Base + (int)(h % (uint)band1Span);
                    int z = -halfZ + row * zStep + (int)((h >> 8) % (uint)Math.Max(3, zStep / 2)) - zStep / 4;
                    z = Math.Clamp(z, -halfZ, halfZ);
                    // Coral must sit under the ocean surface. The inner band starts only a
                    // few tiles past the shoreline where the shallow seabed can round up to
                    // OceanWaterLevelY - 1 (site y == water level); nudge the hashed site
                    // outward toward the deeper basin until it is genuinely submerged.
                    int x = side * xMag;
                    int y = BiomeDetector.GetPlayableSurfaceHeight(x, z) + 1;
                    while (y >= WorldPlan.OceanWaterLevelY && xMag < oceanOuter)
                    {
                        xMag++;
                        x = side * xMag;
                        y = BiomeDetector.GetPlayableSurfaceHeight(x, z) + 1;
                    }
                    int variant = (int)((h >> 20) & 3u);
                    sites.Add(new OceanCoralSite(new Vector3I(x, y, z), variant));
                }
            }
        }
        return sites;
    }

    public static string Key(Vector3I pos) => $"{pos.X}_{pos.Y}_{pos.Z}";
}
