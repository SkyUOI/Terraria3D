using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>Macro structure / landmark categories managed by <see cref="WorldSiteRegistry"/>.</summary>
public enum WorldSiteKind
{
    Dungeon,
    JungleTemple,
    DesertPyramid,
    LivingTree,
    SwordShrine,
    GlowingMushroom,
    Beehive,
    MarbleCave,
    GraniteCave,
    SpiderCave,
    Aether,
    CorruptionChasm,
    CrimsonChasm,
    SkyIsland,
    SkyLake,
    HellFort,
}

/// <summary>
/// One deterministic world structure site in either the finite core region <c>(0, 0)</c>
/// or an infinite-world outer macro region <c>(RegionX, RegionZ)</c>.
/// </summary>
public sealed record WorldSite(
    string SiteKey,
    WorldSiteKind Kind,
    int RegionX,
    int RegionZ,
    int X,
    int Z,
    int SurfaceY,
    int AnchorY,
    int HalfX,
    int HalfZ,
    int Seed,
    int Variant = 0)
{
    public bool IsPrimaryCore => RegionX == 0 && RegionZ == 0;
}

/// <summary>
/// Unified macro-region site registry supporting both bounded (<c>Small</c>/<c>Medium</c>/<c>Large</c>)
/// and unbounded (<c>Infinite</c>) worlds through a single deterministic API:
/// <list type="bullet">
/// <item>Region <c>(0, 0)</c> always exposes the canonical <see cref="WorldPlan"/> + <see cref="WorldFeatures"/> sites.</item>
/// <item>Bounded worlds only contain Region <c>(0, 0)</c> (1 Dungeon, 1 Temple, 1 Pyramid, 1 Aether, etc.).</item>
/// <item>Infinite worlds deterministically tile outer regions <c>(rx, rz) != (0, 0)</c> on a 384-voxel
/// macro grid so players exploring outward encounter unlimited Dungeons (each with its own Old Man),
/// Temples, Pyramids, Sky Islands, Sky Lakes, Beehives, Living Trees, Sword Shrines, caves, chasms,
/// Aether caverns, and Underworld Fortresses.</item>
/// </list>
/// Thread-safe for concurrent voxel generator worker threads.
/// </summary>
public static class WorldSiteRegistry
{
    /// <summary>Width and depth of one macro region in voxels (192m at 0.5m/block).</summary>
    public const int RegionSize = 384;
    /// <summary>Canonical site key for the primary core Dungeon in Region (0, 0).</summary>
    public const string PrimaryDungeonSiteKey = "Dungeon:0,0";

    private static readonly ConcurrentDictionary<(int Rx, int Rz), WorldSite[]> RegionCache = new();
    private static volatile int _cacheStamp = -1;

    private static int ComputeWorldStamp()
    {
        var hc = new HashCode();
        hc.Add(WorldPlan.Seed);
        hc.Add(WorldPlan.WorldSize);
        hc.Add(WorldPlan.Evil);
        hc.Add(WorldPlan.DrunkWorld);
        hc.Add(WorldPlan.GetGoodWorld);
        hc.Add(WorldPlan.RemixWorld);
        hc.Add(WorldPlan.NotTheBeesWorld);
        hc.Add(WorldPlan.DungeonX);
        hc.Add(WorldFeatures.DungeonTopY);
        return hc.ToHashCode();
    }

    /// <summary>Clear cached region site tables when a new world seed/size is configured.</summary>
    public static void Reset()
    {
        RegionCache.Clear();
        _cacheStamp = -1;
    }

    private static void EnsureFreshCache()
    {
        int stamp = ComputeWorldStamp();
        if (_cacheStamp == stamp) return;
        RegionCache.Clear();
        _cacheStamp = stamp;
    }

    /// <summary>Convert a voxel coordinate (X or Z) to its macro region coordinate (Region 0 spans -192..191).</summary>
    public static int ToRegionCoord(int voxel)
    {
        int shifted = voxel + RegionSize / 2;
        return shifted >= 0 ? shifted / RegionSize : (shifted - RegionSize + 1) / RegionSize;
    }

    /// <summary>Return all deterministic sites inside macro region <c>(rx, rz)</c>.</summary>
    public static WorldSite[] GetRegionSites(int rx, int rz)
    {
        EnsureFreshCache();
        if (WorldPlan.IsBounded && (rx != 0 || rz != 0))
            return [];
        return RegionCache.GetOrAdd((rx, rz), static key =>
            key.Rx == 0 && key.Rz == 0
                ? BuildCoreRegionSites()
                : BuildOuterRegionSites(key.Rx, key.Rz));
    }

    /// <summary>Return all sites whose XZ footprint intersects the given chunk box.</summary>
    public static List<WorldSite> GetSitesOverlapping(Vector3I origin, Vector3I size)
    {
        EnsureFreshCache();
        var results = new List<WorldSite>();
        int minX = origin.X, maxX = origin.X + size.X - 1;
        int minZ = origin.Z, maxZ = origin.Z + size.Z - 1;

        if (WorldPlan.IsBounded)
        {
            CollectOverlapping(GetRegionSites(0, 0), minX, maxX, minZ, maxZ, results);
            return results;
        }

        // Pad search by 48 voxels so sites near region edges never clip across region borders.
        int minRx = ToRegionCoord(minX - 48);
        int maxRx = ToRegionCoord(maxX + 48);
        int minRz = ToRegionCoord(minZ - 48);
        int maxRz = ToRegionCoord(maxZ + 48);
        for (int rz = minRz; rz <= maxRz; rz++)
            for (int rx = minRx; rx <= maxRx; rx++)
                CollectOverlapping(GetRegionSites(rx, rz), minX, maxX, minZ, maxZ, results);
        return results;
    }

    /// <summary>Return all sites within <paramref name="radiusVoxels"/> horizontally of <c>(voxelX, voxelZ)</c>.</summary>
    public static List<WorldSite> GetSitesNear(int voxelX, int voxelZ, int radiusVoxels)
    {
        EnsureFreshCache();
        var results = new List<WorldSite>();
        long rSq = (long)radiusVoxels * radiusVoxels;

        if (WorldPlan.IsBounded)
        {
            foreach (var site in GetRegionSites(0, 0))
            {
                long dx = site.X - voxelX, dz = site.Z - voxelZ;
                if (dx * dx + dz * dz <= rSq) results.Add(site);
            }
            return results;
        }

        int minRx = ToRegionCoord(voxelX - radiusVoxels - 48);
        int maxRx = ToRegionCoord(voxelX + radiusVoxels + 48);
        int minRz = ToRegionCoord(voxelZ - radiusVoxels - 48);
        int maxRz = ToRegionCoord(voxelZ + radiusVoxels + 48);
        for (int rz = minRz; rz <= maxRz; rz++)
            for (int rx = minRx; rx <= maxRx; rx++)
            {
                foreach (var site in GetRegionSites(rx, rz))
                {
                    long dx = site.X - voxelX, dz = site.Z - voxelZ;
                    if (dx * dx + dz * dz <= rSq) results.Add(site);
                }
            }
        return results;
    }

    /// <summary>Look up a specific site by its <see cref="WorldSite.SiteKey"/>.</summary>
    public static WorldSite? FindByKey(string? siteKey)
    {
        if (string.IsNullOrEmpty(siteKey)) return null;
        EnsureFreshCache();
        int colon = siteKey.IndexOf(':');
        if (colon < 0) return null;
        int secondColon = siteKey.IndexOf(':', colon + 1);
        string coordPart = secondColon > colon
            ? siteKey.Substring(colon + 1, secondColon - colon - 1)
            : siteKey[(colon + 1)..];
        int comma = coordPart.IndexOf(',');
        if (comma <= 0) return null;
        if (!int.TryParse(coordPart[..comma], out int rx) ||
            !int.TryParse(coordPart[(comma + 1)..], out int rz))
            return null;
        foreach (var site in GetRegionSites(rx, rz))
            if (site.SiteKey == siteKey)
                return site;
        return null;
    }

    /// <summary>
    /// Resolve the Dungeon site governing voxel column <c>(voxelX, voxelZ)</c>.
    /// Used for per-dungeon Dungeon Guardian checks and Skeletron curse clearing.
    /// </summary>
    public static WorldSite? FindContainingDungeon(int voxelX, int voxelZ, int maxDistanceVoxels = 96)
    {
        EnsureFreshCache();
        WorldSite? best = null;
        long bestDistSq = (long)maxDistanceVoxels * maxDistanceVoxels;
        int rx0 = WorldPlan.IsBounded ? 0 : ToRegionCoord(voxelX);
        int rz0 = WorldPlan.IsBounded ? 0 : ToRegionCoord(voxelZ);
        int span = WorldPlan.IsBounded ? 0 : 1;

        for (int rz = rz0 - span; rz <= rz0 + span; rz++)
            for (int rx = rx0 - span; rx <= rx0 + span; rx++)
            {
                foreach (var site in GetRegionSites(rx, rz))
                {
                    if (site.Kind != WorldSiteKind.Dungeon) continue;
                    long dx = site.X - voxelX, dz = site.Z - voxelZ;
                    long dSq = dx * dx + dz * dz;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = site;
                    }
                }
            }
        return best;
    }

    /// <summary>True if <c>(x, z)</c> lies inside a surface Dungeon, Living Tree, or Desert Pyramid clearance pad.</summary>
    public static bool IsInsideSurfaceStructureExclusion(int x, int z)
    {
        EnsureFreshCache();
        int rx0 = WorldPlan.IsBounded ? 0 : ToRegionCoord(x);
        int rz0 = WorldPlan.IsBounded ? 0 : ToRegionCoord(z);
        int span = WorldPlan.IsBounded ? 0 : 1;
        for (int rz = rz0 - span; rz <= rz0 + span; rz++)
            for (int rx = rx0 - span; rx <= rx0 + span; rx++)
            {
                foreach (var site in GetRegionSites(rx, rz))
                {
                    if (site.Kind == WorldSiteKind.Dungeon)
                    {
                        int padX = WorldPlan.DrunkWorld ? 12 : DungeonEntranceBuilder.SurfaceExclusionPadX;
                        int padZ = WorldPlan.DrunkWorld ? 12 : DungeonEntranceBuilder.SurfaceExclusionPadZ;
                        if (Math.Abs(x - site.X) <= padX && Math.Abs(z - site.Z) <= padZ)
                            return true;
                        continue;
                    }
                    int pad = site.Kind switch
                    {
                        WorldSiteKind.LivingTree => 10,
                        WorldSiteKind.DesertPyramid => 15,
                        WorldSiteKind.SwordShrine => 6,
                        WorldSiteKind.CorruptionChasm => 10,
                        WorldSiteKind.CrimsonChasm => 12,
                        _ => 0,
                    };
                    if (pad > 0 && Math.Abs(x - site.X) <= pad && Math.Abs(z - site.Z) <= pad)
                        return true;
                }
            }
        return false;
    }

    private static void CollectOverlapping(WorldSite[] sites, int minX, int maxX, int minZ, int maxZ, List<WorldSite> output)
    {
        for (int i = 0; i < sites.Length; i++)
        {
            var s = sites[i];
            if (maxX < s.X - s.HalfX || minX > s.X + s.HalfX ||
                maxZ < s.Z - s.HalfZ || minZ > s.Z + s.HalfZ)
                continue;
            output.Add(s);
        }
    }

    private static WorldSite[] BuildCoreRegionSites()
    {
        int seed = WorldPlan.Seed;
        var list = new List<WorldSite>(20)
        {
            new(PrimaryDungeonSiteKey, WorldSiteKind.Dungeon, 0, 0,
                WorldFeatures.DungeonCenterX, WorldFeatures.DungeonCenterZ,
                WorldFeatures.DungeonSurfaceY, WorldFeatures.DungeonTopY,
                DungeonEntranceBuilder.SiteHalfX, DungeonEntranceBuilder.SiteHalfZ, seed),
            new("JungleTemple:0,0", WorldSiteKind.JungleTemple, 0, 0,
                WorldFeatures.TempleCenterX, WorldFeatures.TempleCenterZ,
                WorldFeatures.TempleSurfaceY, WorldFeatures.TempleTopY, 15, 15, seed),
            new("DesertPyramid:0,0", WorldSiteKind.DesertPyramid, 0, 0,
                WorldFeatures.PyramidCenterX, WorldFeatures.PyramidCenterZ,
                WorldFeatures.PyramidSurfaceY, WorldFeatures.PyramidSurfaceY, 18, 18, seed),
            new("LivingTree:0,0", WorldSiteKind.LivingTree, 0, 0,
                WorldFeatures.LivingTreeCenterX, WorldFeatures.LivingTreeCenterZ,
                WorldFeatures.LivingTreeSurfaceY, WorldFeatures.LivingTreeSurfaceY, 10, 10, seed),
            new("SwordShrine:0,0", WorldSiteKind.SwordShrine, 0, 0,
                WorldFeatures.SwordShrineCenterX, WorldFeatures.SwordShrineCenterZ,
                WorldFeatures.SwordShrineSurfaceY, WorldFeatures.SwordShrineSurfaceY, 9, 9, seed),
            new("GlowingMushroom:0,0", WorldSiteKind.GlowingMushroom, 0, 0,
                WorldFeatures.MushroomCenterX, WorldFeatures.MushroomCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.MushroomCenterX, WorldFeatures.MushroomCenterZ),
                WorldFeatures.MushroomCenterY, 16, 14, seed),
            new("Beehive:0,0", WorldSiteKind.Beehive, 0, 0,
                WorldFeatures.HiveCenterX, WorldFeatures.HiveCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.HiveCenterX, WorldFeatures.HiveCenterZ),
                WorldFeatures.HiveCenterY, 12, 12, seed),
            new("MarbleCave:0,0", WorldSiteKind.MarbleCave, 0, 0,
                WorldFeatures.MarbleCenterX, WorldFeatures.MarbleCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.MarbleCenterX, WorldFeatures.MarbleCenterZ),
                WorldFeatures.MarbleCenterY, 14, 11, seed),
            new("GraniteCave:0,0", WorldSiteKind.GraniteCave, 0, 0,
                WorldFeatures.GraniteCenterX, WorldFeatures.GraniteCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.GraniteCenterX, WorldFeatures.GraniteCenterZ),
                WorldFeatures.GraniteCenterY, 13, 12, seed),
            new("SpiderCave:0,0", WorldSiteKind.SpiderCave, 0, 0,
                WorldFeatures.SpiderCenterX, WorldFeatures.SpiderCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.SpiderCenterX, WorldFeatures.SpiderCenterZ),
                WorldFeatures.SpiderCenterY, 10, 10, seed),
            new("Aether:0,0", WorldSiteKind.Aether, 0, 0,
                WorldPlan.AetherX, WorldPlan.AetherZ,
                WorldFeatures.GetPlayableSurfaceY(WorldPlan.AetherX, WorldPlan.AetherZ),
                WorldPlan.AetherCenterY, WorldPlan.AetherRadiusXZ + 19, WorldPlan.AetherRadiusXZ + 2, seed),
            new("HellFort:0,0", WorldSiteKind.HellFort, 0, 0,
                WorldFeatures.HellFortCenterX, WorldFeatures.HellFortCenterZ,
                WorldFeatures.GetPlayableSurfaceY(WorldFeatures.HellFortCenterX, WorldFeatures.HellFortCenterZ),
                WorldFeatures.HellFortFloorY, 10, 10, seed),
            new("SkyIsland:0,0:0", WorldSiteKind.SkyIsland, 0, 0,
                WorldFeatures.SkyIslandCenterX, WorldFeatures.SkyIslandCenterZ,
                BiomeDetector.GetSurfaceHeight(WorldFeatures.SkyIslandCenterX, WorldFeatures.SkyIslandCenterZ),
                WorldFeatures.SkyIslandTopY, 14, 12, seed, 0),
            new("SkyIsland:0,0:1", WorldSiteKind.SkyIsland, 0, 0,
                WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z,
                BiomeDetector.GetSurfaceHeight(WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z),
                WorldFeatures.SkyIsland2TopY, 14, 12, seed, 1),
            new("SkyIsland:0,0:2", WorldSiteKind.SkyIsland, 0, 0,
                WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z,
                BiomeDetector.GetSurfaceHeight(WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z),
                WorldFeatures.SkyIsland3TopY, 14, 12, seed, 2),
            new("SkyLake:0,0:0", WorldSiteKind.SkyLake, 0, 0,
                WorldFeatures.SkyLakeCenterX, WorldFeatures.SkyLakeCenterZ,
                BiomeDetector.GetSurfaceHeight(WorldFeatures.SkyLakeCenterX, WorldFeatures.SkyLakeCenterZ),
                WorldFeatures.SkyLakeTopY, 13, 11, seed, 0),
            new("SkyLake:0,0:1", WorldSiteKind.SkyLake, 0, 0,
                WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z,
                BiomeDetector.GetSurfaceHeight(WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z),
                WorldFeatures.SkyLake2TopY, 13, 11, seed, 1),
        };

        if (WorldPlan.HasCorruption)
            list.Add(new("CorruptionChasm:0,0", WorldSiteKind.CorruptionChasm, 0, 0,
                WorldFeatures.CorruptionCenterX, WorldFeatures.CorruptionCenterZ,
                WorldFeatures.CorruptionSurfaceY, WorldFeatures.CorruptionSurfaceY, 8, 8, seed));
        if (WorldPlan.HasCrimson)
            list.Add(new("CrimsonChasm:0,0", WorldSiteKind.CrimsonChasm, 0, 0,
                WorldFeatures.CrimsonCenterX, WorldFeatures.CrimsonCenterZ,
                WorldFeatures.CrimsonSurfaceY, WorldFeatures.CrimsonSurfaceY, 10, 10, seed));

        var extraIslands = WorldPlan.ExtraSkyIslands;
        var extraIslandTops = WorldFeatures.ExtraSkyIslandTopYs;
        for (int i = 0; i < extraIslands.Count && i < extraIslandTops.Count; i++)
        {
            var s = extraIslands[i];
            list.Add(new($"SkyIsland:0,0:{3 + i}", WorldSiteKind.SkyIsland, 0, 0,
                s.X, s.Z, BiomeDetector.GetSurfaceHeight(s.X, s.Z), extraIslandTops[i], 14, 12, seed, 3 + i));
        }

        var extraLakes = WorldPlan.ExtraSkyLakes;
        var extraLakeTops = WorldFeatures.ExtraSkyLakeTopYs;
        for (int i = 0; i < extraLakes.Count && i < extraLakeTops.Count; i++)
        {
            var s = extraLakes[i];
            list.Add(new($"SkyLake:0,0:{2 + i}", WorldSiteKind.SkyLake, 0, 0,
                s.X, s.Z, BiomeDetector.GetSurfaceHeight(s.X, s.Z), extraLakeTops[i], 13, 11, seed, 2 + i));
        }

        return list.ToArray();
    }

    private static WorldSite[] BuildOuterRegionSites(int rx, int rz)
    {
        int baseX = rx * RegionSize;
        int baseZ = rz * RegionSize;
        int regionSeed = unchecked((int)WorldPlan.HashSeed(
            WorldPlan.Seed ^ unchecked(rx * 73856093) ^ unchecked(rz * 19349663), 0x7E610u));

        var placed = new List<(int X, int Z, int Radius)>();
        var list = new List<WorldSite>(16);

        bool TryPickCoord(uint salt, int radius, bool avoidOceanStrip, out int outX, out int outZ)
        {
            const int margin = 34;
            int minOff = -(RegionSize / 2 - margin);
            int span = RegionSize - margin * 2;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                uint h = WorldPlan.HashSeed(unchecked(regionSeed + attempt * 265443576), salt);
                int cx = baseX + minOff + (int)(h % (uint)span);
                int cz = baseZ + minOff + (int)((h >> 16) % (uint)span);
                if (avoidOceanStrip &&
                    Math.Abs(cx) >= WorldPlan.OceanStartX - 6 &&
                    Math.Abs(cx) <= WorldPlan.OceanOuterEndX + 28 &&
                    Math.Abs(cz) <= WorldPlan.MacroHalfZ + 24)
                    continue;
                bool ok = true;
                for (int i = 0; i < placed.Count; i++)
                {
                    var p = placed[i];
                    int dx = cx - p.X, dz = cz - p.Z;
                    int minD = radius + p.Radius + 10;
                    if (dx * dx + dz * dz < minD * minD) { ok = false; break; }
                }
                if (!ok) continue;
                placed.Add((cx, cz, radius));
                outX = cx;
                outZ = cz;
                return true;
            }
            outX = baseX;
            outZ = baseZ;
            return false;
        }

        int SiteSeed(uint salt) => unchecked((int)WorldPlan.HashSeed(regionSeed, salt));

        // 1. Dungeon (each outer region gets its own Dungeon + Old Man + independent curse).
        if (TryPickCoord(0xD001u, 22, avoidOceanStrip: true, out int dx, out int dz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(dx, dz);
            int top = surf - (WorldPlan.DrunkWorld ? WorldPlan.DrunkDungeonTopDepth : 0);
            list.Add(new($"Dungeon:{rx},{rz}", WorldSiteKind.Dungeon, rx, rz,
                dx, dz, surf, top,
                DungeonEntranceBuilder.SiteHalfX, DungeonEntranceBuilder.SiteHalfZ, SiteSeed(0xD001u)));
        }

        // 2. Subterranean Jungle Temple.
        if (TryPickCoord(0xD002u, 20, avoidOceanStrip: true, out int tx, out int tz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(tx, tz);
            list.Add(new($"JungleTemple:{rx},{rz}", WorldSiteKind.JungleTemple, rx, rz,
                tx, tz, surf, surf - WorldPlan.TempleTopDepth, 15, 15, SiteSeed(0xD002u)));
        }

        // 3. Desert Pyramid + Underground Antlion Nest.
        if (TryPickCoord(0xD003u, 22, avoidOceanStrip: true, out int px, out int pz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(px, pz);
            list.Add(new($"DesertPyramid:{rx},{rz}", WorldSiteKind.DesertPyramid, rx, rz,
                px, pz, surf, surf, 18, 18, SiteSeed(0xD003u)));
        }

        // 4. Living Tree.
        if (TryPickCoord(0xD004u, 14, avoidOceanStrip: true, out int lx, out int lz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(lx, lz);
            list.Add(new($"LivingTree:{rx},{rz}", WorldSiteKind.LivingTree, rx, rz,
                lx, lz, surf, surf, 10, 10, SiteSeed(0xD004u)));
        }

        // 5. Enchanted Sword Shrine.
        if (TryPickCoord(0xD005u, 12, avoidOceanStrip: true, out int swx, out int swz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(swx, swz);
            list.Add(new($"SwordShrine:{rx},{rz}", WorldSiteKind.SwordShrine, rx, rz,
                swx, swz, surf, surf, 9, 9, SiteSeed(0xD005u)));
        }

        // 6. Underground Glowing Mushroom Biome.
        if (TryPickCoord(0xD006u, 18, avoidOceanStrip: false, out int mux, out int muz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(mux, muz);
            int cy = WorldPlan.RemixTerrainActive
                ? BiomeDetector.GetSurfaceHeight(mux, muz) - (WorldPlan.RemixMushroomLowDepth + 28)
                : BiomeDetector.GetSurfaceHeight(mux, muz) - 96;
            list.Add(new($"GlowingMushroom:{rx},{rz}", WorldSiteKind.GlowingMushroom, rx, rz,
                mux, muz, surf, cy, 16, 14, SiteSeed(0xD006u)));
        }

        // 7. Underground Beehive.
        if (TryPickCoord(0xD007u, 15, avoidOceanStrip: false, out int hx, out int hz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(hx, hz);
            list.Add(new($"Beehive:{rx},{rz}", WorldSiteKind.Beehive, rx, rz,
                hx, hz, surf, surf - 78, 12, 12, SiteSeed(0xD007u)));
        }

        // 8. Marble / Granite / Spider Caves.
        if (TryPickCoord(0xD008u, 16, avoidOceanStrip: false, out int mx, out int mz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(mx, mz);
            list.Add(new($"MarbleCave:{rx},{rz}", WorldSiteKind.MarbleCave, rx, rz,
                mx, mz, surf, surf - 92, 14, 11, SiteSeed(0xD008u)));
        }
        if (TryPickCoord(0xD009u, 16, avoidOceanStrip: false, out int gx, out int gz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(gx, gz);
            list.Add(new($"GraniteCave:{rx},{rz}", WorldSiteKind.GraniteCave, rx, rz,
                gx, gz, surf, surf - 104, 13, 12, SiteSeed(0xD009u)));
        }
        if (TryPickCoord(0xD00Au, 13, avoidOceanStrip: false, out int spx, out int spz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(spx, spz);
            list.Add(new($"SpiderCave:{rx},{rz}", WorldSiteKind.SpiderCave, rx, rz,
                spx, spz, surf, surf - 88, 10, 10, SiteSeed(0xD00Au)));
        }

        // 9. Aether / Shimmer Cavern (infinite worlds may discover additional Shimmer pools).
        if (TryPickCoord(0xD00Bu, WorldPlan.AetherRadiusXZ + 18, avoidOceanStrip: false, out int ax, out int az))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(ax, az);
            int ay = surf - WorldPlan.AetherSurfaceDepth;
            list.Add(new($"Aether:{rx},{rz}", WorldSiteKind.Aether, rx, rz,
                ax, az, surf, ay, WorldPlan.AetherRadiusXZ + 19, WorldPlan.AetherRadiusXZ + 2, SiteSeed(0xD00Bu)));
        }

        // 10. Evil Chasms (both Corruption and Crimson coexist in Infinite worlds).
        if (WorldPlan.HasCorruption && TryPickCoord(0xD00Cu, 14, avoidOceanStrip: true, out int cx, out int cz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(cx, cz);
            list.Add(new($"CorruptionChasm:{rx},{rz}", WorldSiteKind.CorruptionChasm, rx, rz,
                cx, cz, surf, surf, 8, 8, SiteSeed(0xD00Cu)));
        }
        if (WorldPlan.HasCrimson && TryPickCoord(0xD00Du, 14, avoidOceanStrip: true, out int crx, out int crz))
        {
            int surf = WorldFeatures.GetPlayableSurfaceY(crx, crz);
            list.Add(new($"CrimsonChasm:{rx},{rz}", WorldSiteKind.CrimsonChasm, rx, rz,
                crx, crz, surf, surf, 10, 10, SiteSeed(0xD00Du)));
        }

        // 11. Underworld Fortress.
        if (TryPickCoord(0xD00Eu, 14, avoidOceanStrip: false, out int hfx, out int hfz))
        {
            int rawSurf = BiomeDetector.GetSurfaceHeight(hfx, hfz);
            list.Add(new($"HellFort:{rx},{rz}", WorldSiteKind.HellFort, rx, rz,
                hfx, hfz, rawSurf, rawSurf - WorldPlan.UnderworldBaseDepth, 10, 10, SiteSeed(0xD00Eu)));
        }

        // 12. Floating Sky Islands (2 per outer region) & Sky Lake (1 per outer region).
        // Sky layer uses its own non-overlapping coordinates so sky sites never steal ground slots.
        var skyPlaced = new List<(int X, int Z)>();
        bool TryPickSky(uint salt, out int sx, out int sz)
        {
            const int margin = 36;
            int minOff = -(RegionSize / 2 - margin);
            int span = RegionSize - margin * 2;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                uint h = WorldPlan.HashSeed(unchecked(regionSeed + attempt * 1103515245), salt);
                int cx = baseX + minOff + (int)(h % (uint)span);
                int cz = baseZ + minOff + (int)((h >> 16) % (uint)span);
                bool ok = true;
                foreach (var (ux, uz) in skyPlaced)
                {
                    int ddx = cx - ux, ddz = cz - uz;
                    if (ddx * ddx + ddz * ddz < 48 * 48) { ok = false; break; }
                }
                if (!ok) continue;
                skyPlaced.Add((cx, cz));
                sx = cx;
                sz = cz;
                return true;
            }
            sx = baseX;
            sz = baseZ;
            return false;
        }

        for (int i = 0; i < 2; i++)
        {
            uint salt = 0xD100u + (uint)i * 17u;
            if (!TryPickSky(salt, out int sx, out int sz)) continue;
            int surf = BiomeDetector.GetSurfaceHeight(sx, sz);
            int top = surf + 186 + (int)(WorldPlan.HashSeed(regionSeed, salt + 1u) % 36u);
            list.Add(new($"SkyIsland:{rx},{rz}:{i}", WorldSiteKind.SkyIsland, rx, rz,
                sx, sz, surf, top, 14, 12, SiteSeed(salt), i));
        }

        if (TryPickSky(0xD200u, out int slx, out int slz))
        {
            int surf = BiomeDetector.GetSurfaceHeight(slx, slz);
            int top = surf + 190 + (int)(WorldPlan.HashSeed(regionSeed, 0xD201u) % 34u);
            list.Add(new($"SkyLake:{rx},{rz}:0", WorldSiteKind.SkyLake, rx, rz,
                slx, slz, surf, top, 13, 11, SiteSeed(0xD200u), 0));
        }

        return list.ToArray();
    }
}
