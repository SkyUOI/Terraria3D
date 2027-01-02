using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class WorldFeatures
{
    private static ushort UnderworldBlock(int x, int y, int z, int depth, ushort rock)
    {
        EnsureBlockCache();
        ushort ash = _ash != 0 ? _ash : rock;
        int ceilingDepth = 408 + Mathf.RoundToInt(UnderworldCeilingNoise.GetNoise2D(x, z) * 8f);
        int floorDepth = 456 + Mathf.RoundToInt(UnderworldFloorNoise.GetNoise2D(x, z) * 14f);

        if (depth < ceilingDepth)
        {
            if (Caverns.GetNoise3D(x * 0.7f, y * 0.9f, z * 0.7f) > 0.48f) return 0;
            return ash;
        }

        if (depth < floorDepth)
        {
            if (Caverns.GetNoise3D(x * 0.45f, y * 0.25f, z * 0.45f) > 0.66f) return ash;
            return 0;
        }

        // Outer flanks (|x| > 110): Vanilla Ash Grass covering exposed Ash islands (WorldGen.cs:11546)
        if (depth == floorDepth && Math.Abs(x) > WorldPlan.UnderworldHellHouseHalfX && _ashGrass != 0)
            return _ashGrass;

        if (Caverns.GetNoise3D(x * 0.85f, y * 1.15f, z * 0.85f) > 0.44f) return 0;
        uint uh = Hash(x >> 2, y >> 2, z >> 2);
        if ((uh % 11u) == 0 && _hellstoneOre != 0)
            return _hellstoneOre;
        if ((uh % 17u) == 0)
        {
            // Vanilla FinishRemixWorld kills active Obsidian (TileID 56) tiles; skip
            // native Underworld Obsidian directly in Remix worlds (same final air cell).
            if (WorldPlan.RemixTerrainActive) return 0;
            if (_obsidian != 0) return _obsidian;
        }
        return ash;
    }

    /// <summary>True when a cell is raw, exposed Underworld floor Ash with solid support
    /// inside the bounded Hell Fortress region (before the 1/15 FinishGetGoodWorld roll).</summary>
    public static bool IsGoodAshLavaPocketCandidate(int x, int y, int z)
    {
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return false;
        if (!IsInGoodAshLavaRegion(x, z)) return false;
        EnsureBlockCache();
        int depth = BiomeDetector.GetSurfaceHeight(x, z) - y;
        if (depth <= 398) return false;
        ushort rock = _stone != 0 ? _stone : _ash;
        if (UnderworldBlock(x, y, z, depth, rock) != _ash) return false;
        return UnderworldBlock(x, y + 1, z, depth - 1, rock) == 0 &&
            UnderworldBlock(x, y - 1, z, depth + 1, rock) == _ash;
    }

    /// <summary>True for the 1/15 exposed Ash cells selected by the FinishGetGoodWorld
    /// lava-pocket transformation (non-Remix, Hell Fortress region).</summary>
    public static bool IsGoodAshLavaPocketCell(int x, int y, int z)
    {
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return false;
        if (!IsInGoodAshLavaRegion(x, z)) return false;
        if (!GoodAshLavaRoll(x, y, z)) return false;
        EnsureBlockCache();
        int depth = BiomeDetector.GetSurfaceHeight(x, z) - y;
        if (depth <= 398) return false;
        ushort rock = _stone != 0 ? _stone : _ash;
        if (UnderworldBlock(x, y, z, depth, rock) != _ash) return false;
        return UnderworldBlock(x, y + 1, z, depth - 1, rock) == 0 &&
            UnderworldBlock(x, y - 1, z, depth + 1, rock) == _ash;
    }

    /// <summary>
    /// Vanilla CaveHouseBiome interior pots (WorldGen.cs:23085 stamps pots into
    /// underground cabins): one pot per hashed cabin, anchored on the wooden interior
    /// floor row. Mirrors the Underground() cabin shell — hash(cx, cy, cz) % 29 == 0,
    /// interior lx 10..20, ly 4..9, lz 10..20 at depth 36..140. Pot anchors are
    /// terrain-verified again at spawn time, so sloped-surface cabins that lost part
    /// of their shell simply skip.
    /// </summary>
    public static List<(int X, int Y, int Z)> CabinPotSites()
    {
        var sites = new List<(int, int, int)>();
        int halfX = WorldPlan.BoundHalfX, halfZ = WorldPlan.BoundHalfZ;
        for (int cx = -halfX >> 5; cx <= halfX >> 5; cx++)
        {
            for (int cz = -halfZ >> 5; cz <= halfZ >> 5; cz++)
            {
                int centerX = (cx << 5) + 15, centerZ = (cz << 5) + 15;
                int surface = BiomeDetector.GetSurfaceHeight(centerX, centerZ);
                for (int cy = (surface - 140) >> 4; cy <= (surface - 36) >> 4; cy++)
                {
                    uint ch = Hash(cx, cy, cz);
                    if ((ch % 29) != 0) continue;
                    // Vanilla CabinBiome averages ~1 pot per cabin; pick a deterministic
                    // interior floor cell away from the shell walls (lx/lz 12..18).
                    int lx = 12 + (int)((ch >> 8) % 7);
                    int lz = 12 + (int)((ch >> 16) % 7);
                    sites.Add(((cx << 5) + lx, (cy << 4) + 5, (cz << 5) + lz));
                }
            }
        }

        return sites;
    }

    /// <summary>Deterministic scatter roll for cave pot sites (see Main.EnsurePots).</summary>
    internal static uint PotScatterHash(int x, int depth, int z) => Hash(x, depth ^ 0x507, z);

    public static ushort Underground(int x, int y, int z, int depth, ushort rock, ushort soil,
        string biomeName, int rockLayerDepth)
    {
        EnsureBlockCache();

        // 1. Underworld Layer (depth >= 395):
        //    Ash ceiling -> huge open vault -> Ash islands (+ outer AshGrass Ash Forests) + native HellstoneOre & Obsidian.
        if (depth >= 395)
        {
            ushort block = UnderworldBlock(x, y, z, depth, rock);
            // Vanilla WorldGen.FinishGetGoodWorld converts 1/15 Ash tiles into full-lava
            // pockets (non-Remix only). Compressed 3D mapping: exposed Underworld floor Ash
            // in the bounded Hell Fortress region becomes an air cavity backed by a full
            // FluidSystem lava simulation cell (seeded once in Main).
            if (block == _ash && depth > 398 && WorldPlan.GetGoodWorld &&
                !WorldPlan.RemixTerrainActive && IsInGoodAshLavaRegion(x, z) &&
                GoodAshLavaRoll(x, y, z) &&
                UnderworldBlock(x, y + 1, z, depth - 1, rock) == 0 &&
                UnderworldBlock(x, y - 1, z, depth + 1, rock) == _ash)
                return 0;
            return block;
        }

        // 2. Underground Cabin (Vanilla CaveHouseBiome)
        if (depth >= 36 && depth <= 140)
        {
            int cx = x >> 5, cy = y >> 4, cz = z >> 5;
            uint ch = Hash(cx, cy, cz);
            if ((ch % 29) == 0)
            {
                int lx = x & 31, ly = y & 15, lz = z & 31;
                if (lx >= 10 && lx <= 20 && ly >= 4 && ly <= 9 && lz >= 10 && lz <= 20)
                {
                    bool shell = lx == 10 || lx == 20 || ly == 4 || ly == 9 || lz == 10 || lz == 20;
                    return shell ? (_wood != 0 ? _wood : rock) : (ushort)0;
                }
            }
        }

        // 3. Multi-tier Vanilla Caves
        bool protectSpawn = x * x + z * z < 100 && depth < 9;
        if (!protectSpawn)
        {
            if (depth <= 28 && IsSurfaceCaveOpening(x, y, z, depth))
                return 0;

            if (depth >= 9)
            {
                float ta = TunnelA.GetNoise3D(x, y * 1.15f, z);
                float tb = TunnelB.GetNoise3D(x + 41.3f, y * 1.15f - 17.9f, z - 29.1f);
                float tunnelRadius = depth < rockLayerDepth ? 0.088f : 0.114f;
                if (MathF.Abs(ta) < tunnelRadius && MathF.Abs(tb) < tunnelRadius)
                    return 0;
            }

            float threshold = depth switch
            {
                < 12 => 0.56f,
                < 55 => 0.42f,
                < 115 => 0.34f,
                _ => 0.25f,
            };
            if (Caverns.GetNoise3D(x, y * 1.25f, z) > threshold)
                return 0;
        }

        // 4. Vanilla Dirt-Layer vs Rock-Layer stratification (RocksInDirt, Clay, DirtInRocks, Silt, Slush, HardenedSand)
        ushort baseBlock;
        float pocket = PocketNoise.GetNoise3D(x, y * 1.3f, z);
        if (depth < rockLayerDepth)
        {
            if (biomeName == "Desert" && depth >= 14 && _hardenedSand != 0)
                baseBlock = pocket > 0.28f ? rock : _hardenedSand;
            else if (biomeName == "Forest" && depth >= 8 && pocket < -0.45f && _clay != 0)
                baseBlock = _clay;
            else if (biomeName == "Snow" && depth >= 16 && pocket > 0.46f && _slush != 0)
                baseBlock = _slush;
            else
                baseBlock = pocket > 0.28f ? rock : soil;
        }
        else
        {
            if (biomeName == "Snow" && pocket > 0.48f && _slush != 0)
                baseBlock = _slush;
            else if (depth <= 260 && pocket > 0.56f && _silt != 0)
                baseBlock = _silt;
            else if (pocket < -0.44f && soil != 0)
                baseBlock = soil;
            else
                baseBlock = rock;
        }

        // 5. Vanilla Depth-Tiered Per-World Alt Ores + Rare Evil Ores + Gemstones (OresAndShinies + Gems)
        uint h = Hash(x >> 3, y >> 3, z >> 3);
        if ((h & 3u) != 0)
        {
            int dx = (x & 7) - 2 - (int)((h >> 2) & 3u);
            int dy = (y & 7) - 2 - (int)((h >> 4) & 3u);
            int dz = (z & 7) - 2 - (int)((h >> 6) & 3u);
            int maxDist2 = 2 + (int)((h >> 8) & 3u);
            if (dx * dx + 2 * dy * dy + dz * dz <= maxDist2)
            {
                uint roll = (h >> 10) % 100u;
                // Rare Cavern Demonite / Crimtane veins (WorldGen.cs:11359)
                if (depth >= 85 && roll == 99)
                {
                    ushort evilOre = ((h >> 18) & 1u) == 0 ? _demoniteOre : _crimtaneOre;
                    if (evilOre != 0) return evilOre;
                }
                else if (depth >= 24 && roll >= 86)
                {
                    ushort gem = PickGemBlock(biomeName, depth, h >> 17);
                    if (gem != 0) return gem;
                }
                else if (roll < 72)
                {
                    ushort ore = roll switch
                    {
                        < 12 when depth >= 55 => _tier4Ore,
                        < 30 when depth >= 24 => _tier3Ore,
                        < 52 when depth >= 10 => _tier2Ore,
                        _ when depth >= 6 => _tier1Ore,
                        _ => (ushort)0,
                    };
                    if (ore != 0) return ore;
                }
            }
        }

        return baseBlock;
    }

    private static ushort PickGemBlock(string biomeName, int depth, uint pick)
    {
        if (biomeName == "Desert" && _amber != 0)
            return _amber;
        return (depth, pick % 4u) switch
        {
            ( >= 110, 0) => _diamond != 0 ? _diamond : _ruby,
            ( >= 80, 1) => _ruby != 0 ? _ruby : _emerald,
            ( >= 55, 2) => _emerald != 0 ? _emerald : _sapphire,
            ( >= 40, _) => (pick & 1u) == 0 ? _sapphire : _topaz,
            _ => (pick & 1u) == 0 ? _amethyst : _topaz,
        };
    }

    /// <summary>
    /// Vanilla WorldGen.PlantAlch / PlaceSuitableHerbHere / MatureTheHerbPlants mapped to
    /// deterministic world-space generation. Every exposed air cell above a matching
    /// PlaceAlch soil block hashes to a sparse wild herb (TileID 82/83/84) with its style
    /// determined by the support block (Grass -> Daybloom, JungleGrass -> Moonglow,
    /// Dirt/Mud -> Blinkroot, evil soil -> Deathweed, Sand/Pearlsand -> Waterleaf,
    /// AshBlock/AshGrass -> Fireblossom, Snow/Ice -> Shiverthorn).
    /// </summary>
    public static void PlaceNaturalHerbs(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        EnsureBlockCache();
        if (_herbModels[0] == 0 || _herbSupportStyle.Count == 0) return;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int wx = origin.X + x, wz = origin.Z + z;
                int colBase = (z * size.X + x) * size.Y;
                for (int y = 0; y < size.Y; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int wy = origin.Y + y;
                    ushort below = y > 0 ? data[idx - 1] : BaseBlock(wx, wy - 1, wz);
                    if (!_herbSupportStyle.TryGetValue(below, out int style)) continue;
                    ushort above = y + 1 < size.Y ? data[idx + 1] : BaseBlock(wx, wy + 1, wz);
                    if (above != 0) continue;
                    // Vanilla AlchemyHerbs pass never places submerged ocean flora.
                    if (WorldPlan.IsInOceanWaterStrip(wx, wz) &&
                        wy <= WorldPlan.OceanWaterLevelY)
                        continue;
                    uint h = Hash(wx, 0x48B2, wz) ^
                        unchecked((uint)wy * 0x9E3779B1u) ^ unchecked((uint)(style + 1) * 0x85EBCA77u);
                    if ((h % 53u) != 0u) continue;
                    uint stageRoll = (h >> 8) % 100u;
                    int stage = stageRoll < 50u ? 0 : stageRoll < 84u ? 1 : 2;
                    ushort herb = _herbModels[style * HerbRules.StageCount + stage];
                    if (herb != 0) data[idx] = herb;
                }
            }
    }

    /// <summary>Seed-oriented, world-size-scaled shallow surface chest anchors (shared by air clearing and chest placement).</summary>
    public static (string Key, int X, int Z)[] GetSurfaceChestSites()
    {
        int ds = WorldPlan.DungeonSide;
        int nf = WorldPlan.NorthFlip;
        static int ScaleSurface(int v) => Math.Max(14, (int)MathF.Round(v * Math.Min(1f, WorldPlan.HorizontalScale)));
        return
        [
            ("Surface1", -ds * ScaleSurface(24), -nf * ScaleSurface(32)),
            ("Surface2", ds * ScaleSurface(24), -nf * ScaleSurface(28)),
            ("Surface3", -ds * ScaleSurface(18), nf * ScaleSurface(64)),
        ];
    }

    public static int OceanChestAbsX => WorldPlan.IsBounded
        ? Math.Min(WorldPlan.BoundHalfX - 10, WorldPlan.OceanWaterStartX + 18)
        : 190;

    /// <summary>
    /// A deterministic world-scattered chest anchor (vanilla SurfaceChests / CaveChestCount /
    /// CaveHouse chest / UnderworldChestCount / ocean-cave treasure). DeepBranch selects the
    /// vanilla AddBuriedChest branch B (upper underground) vs C (cavern) pool.
    /// </summary>
    public readonly record struct RandomChestSiteInfo(string Key, int X, int Y, int Z, bool DeepBranch);

    private static readonly object RandomChestSiteSync = new();
    private static string _randomChestSiteSignature = string.Empty;
    private static (string Key, int X, int Z)[] _randomSurfaceChestSites = Array.Empty<(string, int, int)>();
    private static RandomChestSiteInfo[] _randomCaveChestSites = Array.Empty<RandomChestSiteInfo>();
    private static RandomChestSiteInfo[] _jungleIvyChestSites = Array.Empty<RandomChestSiteInfo>();
    private static RandomChestSiteInfo[] _cabinChestSites = Array.Empty<RandomChestSiteInfo>();
    private static RandomChestSiteInfo[] _randomUnderworldChestSites = Array.Empty<RandomChestSiteInfo>();
    private static RandomChestSiteInfo[] _oceanCaveChestSites = Array.Empty<RandomChestSiteInfo>();

    private static string CurrentRandomChestSiteSignature() =>
        $"{_seed}:{WorldPlan.WorldSize}:{WorldPlan.IsBounded}:{WorldPlan.RemixTerrainActive}:{WorldPlan.DrunkWorld}:{WorldPlan.HorizontalScale}:{WorldPlan.VerticalScale}";

    private static void EnsureRandomChestSiteCache()
    {
        string signature = CurrentRandomChestSiteSignature();
        if (_randomChestSiteSignature == signature) return;
        lock (RandomChestSiteSync)
        {
            if (_randomChestSiteSignature == signature) return;
            _randomSurfaceChestSites = ComputeRandomSurfaceChestSites();
            _randomCaveChestSites = ComputeRandomCaveChestSites();
            _jungleIvyChestSites = ComputeJungleIvyChestSites(_randomCaveChestSites);
            _cabinChestSites = ComputeCabinChestSites();
            _randomUnderworldChestSites = ComputeRandomUnderworldChestSites();
            _oceanCaveChestSites = ComputeOceanCaveChestSites();
            _randomChestSiteSignature = signature;
        }
    }

    /// <summary>Vanilla WorldGen.SurfaceChests: maxTilesX * 0.005 (Small 21 / Medium 32 / Large 42);
    /// the 3 fixed near-spawn Surface1..3 stand-ins are the first entries.</summary>
    public static (string Key, int X, int Z)[] GetRandomSurfaceChestSites()
    {
        EnsureRandomChestSiteCache();
        return _randomSurfaceChestSites;
    }

    public static RandomChestSiteInfo[] GetRandomCaveChestSites()
    {
        EnsureRandomChestSiteCache();
        return _randomCaveChestSites;
    }

    /// <summary>Vanilla WorldGen.ChestsInJungleShrines: Ivy Chests inside Underground Jungle caves.</summary>
    public static RandomChestSiteInfo[] GetJungleIvyChestSites()
    {
        EnsureRandomChestSiteCache();
        return _jungleIvyChestSites;
    }

    public static RandomChestSiteInfo[] GetCabinChestSites()
    {
        EnsureRandomChestSiteCache();
        return _cabinChestSites;
    }

    public static RandomChestSiteInfo[] GetRandomUnderworldChestSites()
    {
        EnsureRandomChestSiteCache();
        return _randomUnderworldChestSites;
    }

    public static RandomChestSiteInfo[] GetOceanCaveChestSites()
    {
        EnsureRandomChestSiteCache();
        return _oceanCaveChestSites;
    }

    private static bool IsNearFixedSite(int x, int z, int extraRadius)
    {
        foreach (var site in WorldPlan.FixedSites)
        {
            int dx = x - site.X, dz = z - site.Z;
            int radius = site.Radius + extraRadius;
            if (dx * dx + dz * dz <= radius * radius) return true;
        }
        return false;
    }

    private static bool IsNearUndergroundFixedSite(int x, int z, int extraRadius)
    {
        foreach (var site in WorldPlan.FixedSites)
        {
            if (site.Id.StartsWith("Sky", StringComparison.Ordinal) ||
                site.Id is "Pond" or "Spawn") continue;
            int dx = x - site.X, dz = z - site.Z;
            int radius = site.Radius + extraRadius;
            if (dx * dx + dz * dz <= radius * radius) return true;
        }
        return false;
    }

    private static bool IsValidRandomSurfaceChestSite(int x, int z, List<(int X, int Z)> used)
    {
        if (!WorldPlan.IsWithinHorizontalBounds(x, z) || !WorldPlan.IsWithinHorizontalBounds(x + 1, z + 1)) return false;
        for (int dx = 0; dx < 2; dx++)
            for (int dz = 0; dz < 2; dz++)
            {
                int cx = x + dx, cz = z + dz;
                if (WorldPlan.IsInOceanBeachStrip(cx, cz) || WorldPlan.IsInOceanWaterStrip(cx, cz)) return false;
            }
        if (IsNearFixedSite(x, z, 4)) return false;
        if (Math.Abs(x - DungeonCenterX) <= 52 && Math.Abs(z - DungeonCenterZ) <= 30) return false;
        foreach (var (ux, uz) in used)
            if (Math.Abs(x - ux) <= 10 && Math.Abs(z - uz) <= 10) return false;
        int surface = GetPlayableSurfaceY(x, z);
        if (surface < 8) return false;
        for (int dx = 0; dx < 2; dx++)
            for (int dz = 0; dz < 2; dz++)
            {
                int cx = x + dx, cz = z + dz;
                if (GetPlayableSurfaceY(cx, cz) != surface) return false;
                if (BaseBlock(cx, surface, cz) == 0) return false;
                if (BaseBlock(cx, surface + 1, cz) != 0 || BaseBlock(cx, surface + 2, cz) != 0) return false;
            }
        return true;
    }

    private static (string Key, int X, int Z)[] ComputeRandomSurfaceChestSites()
    {
        int total = WorldPlan.WorldSize switch
        {
            "Small" => 21,
            "Large" => 42,
            _ => 32,
        };
        int extra = Math.Max(0, total - 3);
        var result = new List<(string Key, int X, int Z)>(extra);
        var used = new List<(int X, int Z)>();
        foreach (var existing in GetSurfaceChestSites()) used.Add((existing.X, existing.Z));
        int minX = -WorldPlan.MacroHalfX + 8;
        int maxX = WorldPlan.MacroHalfX - 10;
        int minZ = -WorldPlan.MacroHalfZ + 8;
        int maxZ = WorldPlan.MacroHalfZ - 10;
        uint attempt = 0;
        for (int i = 0; i < extra; i++)
        {
            for (int tries = 0; tries < 8000; tries++, attempt++)
            {
                uint h1 = Hash((int)attempt, 0x5A01, i);
                int x = minX + (int)(h1 % (uint)(maxX - minX));
                uint h2 = Hash((int)(h1 >> 8), 0x5A02, i);
                int z = minZ + (int)(h2 % (uint)(maxZ - minZ));
                if (!IsValidRandomSurfaceChestSite(x, z, used)) continue;
                result.Add(($"Surface{i + 4}", x, z));
                used.Add((x, z));
                break;
            }
        }
        return result.ToArray();
    }

    private static bool IsInsideAetherStructure(int x, int z, int pad)
    {
        int radius = WorldPlan.AetherRadiusXZ + pad;
        return Math.Abs(x - AetherCenterX) <= radius && Math.Abs(z - AetherCenterZ) <= radius;
    }

    private static bool OverlapsNaturalLifeCrystal(int x, int y, int z)
    {
        if (_lifeCrystal == 0 || _lifeCrystalPart == 0) return false;
        for (int cz = z; cz <= z + 1; cz++)
            for (int ax = x - 1; ax <= x + 1; ax++)
                for (int ay = y - 1; ay <= y + 1; ay++)
                {
                    if ((Hash(ax, 1212, cz) % 71u) != 0u) continue;
                    if (!LifeCrystalAnchorQualifies(ax, ay, cz)) continue;
                    if (!LifeCrystalAnchorQualifies(ax - 1, ay, cz)) return true;
                }
        return false;
    }

    private static bool IsFallingBlockAt(int x, int y, int z)
    {
        ushort model = BaseBlock(x, y, z);
        return model != 0 && FallingBlockSystem.IsFallingBlockId(Blocks.Id(model));
    }

    private static bool IsValidChestFloor(int x, int y, int z)
    {
        if (BaseBlock(x, y - 1, z) == 0 || BaseBlock(x, y, z) != 0 || BaseBlock(x, y + 1, z) != 0) return false;
        if (IsFallingBlockAt(x, y + 2, z)) return false;
        for (int dx = 0; dx < 2; dx++)
            for (int dz = 0; dz < 2; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                int cx = x + dx, cz = z + dz;
                if (BaseBlock(cx, y - 1, cz) == 0) return false;
                if (BaseBlock(cx, y, cz) != 0 || BaseBlock(cx, y + 1, cz) != 0) return false;
                if (IsFallingBlockAt(cx, y + 2, cz)) return false;
            }
        return !OverlapsNaturalLifeCrystal(x, y, z);
    }

    private static bool IsInsideUndergroundCabin(int x, int y, int z)
    {
        int cx = x >> 5, cy = y >> 4, cz = z >> 5;
        if ((Hash(cx, cy, cz) % 29u) != 0u) return false;
        int lx = x & 31, ly = y & 15, lz = z & 31;
        return lx >= 9 && lx <= 21 && ly >= 4 && ly <= 9 && lz >= 9 && lz <= 21;
    }

    private static bool IsTooCloseToChestSites(List<RandomChestSiteInfo> sites, int x, int z, int spacing)
    {
        foreach (var site in sites)
            if (Math.Abs(site.X - x) <= spacing && Math.Abs(site.Z - z) <= spacing) return true;
        return false;
    }

    private static bool IsTooCloseToChestSites(RandomChestSiteInfo[] sites, int x, int z, int spacing)
    {
        foreach (var site in sites)
            if (Math.Abs(site.X - x) <= spacing && Math.Abs(site.Z - z) <= spacing) return true;
        return false;
    }

    private static bool IsValidRandomCaveColumn(int x, int z)
    {
        if (!WorldPlan.IsWithinHorizontalBounds(x, z) || !WorldPlan.IsWithinHorizontalBounds(x + 1, z + 1)) return false;
        if (WorldPlan.IsInOceanBeachStrip(x, z) || WorldPlan.IsInOceanWaterStrip(x, z)) return false;
        if (IsNearUndergroundFixedSite(x, z, 6)) return false;
        if (IsInsideAetherStructure(x, z, 8)) return false;
        if (Math.Abs(x - DungeonCenterX) <= 26 && Math.Abs(z - DungeonCenterZ) <= 22) return false;
        return true;
    }

    private static RandomChestSiteInfo[] ComputeRandomCaveChestSites()
    {
        int target = 35 + (int)(WorldPlan.HashSeed(WorldPlan.Seed, 0xC4E5u) % 6u);
        var result = new List<RandomChestSiteInfo>(target);
        int minX = -WorldPlan.MacroHalfX + 8;
        int maxX = WorldPlan.MacroHalfX - 10;
        int minZ = -WorldPlan.MacroHalfZ + 8;
        int maxZ = WorldPlan.MacroHalfZ - 10;
        for (int col = 0; col < 4000 && result.Count < target; col++)
        {
            uint h1 = Hash(col, 0xCA01, 17);
            int x = minX + (int)(h1 % (uint)(maxX - minX));
            uint h2 = Hash((int)(h1 >> 9), 0xCA02, 29);
            int z = minZ + (int)(h2 % (uint)(maxZ - minZ));
            if (!IsValidRandomCaveColumn(x, z)) continue;
            int normalTop = BiomeDetector.GetSurfaceHeight(x, z);
            int minDepth = WorldPlan.RemixTerrainActive ? WorldPlan.RemixSurfaceGroundDepth + 8 : 18;
            int maxDepth = WorldPlan.RemixTerrainActive
                ? WorldPlan.RemixMushroomHighDepth - 6
                : Math.Min(370, Math.Max(140, WorldPlan.UnderworldBaseDepth - 80));
            maxDepth = Math.Min(maxDepth, normalTop - WorldPlan.MinWorldY - 3);
            if (maxDepth <= minDepth) continue;
            int startDepth = minDepth + (int)(Hash(col, 0xCA03, 41) % (uint)(maxDepth - minDepth + 1));
            for (int pass = 0; pass < 2 && result.Count < target; pass++)
            {
                int from = pass == 0 ? startDepth : minDepth;
                int to = pass == 0 ? maxDepth : startDepth - 1;
                bool placed = false;
                for (int depth = from; depth <= to; depth++)
                {
                    if (!WorldPlan.RemixTerrainActive && depth >= 395) break;
                    int y = normalTop - depth;
                    if (y <= WorldPlan.MinWorldY + 2) break;
                    if (!IsValidChestFloor(x, y, z)) continue;
                    if (IsInsideUndergroundCabin(x, y, z) || IsInsideUndergroundCabin(x + 1, y + 1, z + 1)) continue;
                    if (IsTooCloseToChestSites(result, x, z, 8)) continue;
                    int rockDepth = GetRockLayerDepth(x, z);
                    bool deep = depth >= rockDepth;
                    string key = $"CaveGold{result.Count + 1}:Pyramid";
                    result.Add(new RandomChestSiteInfo(key, x, y, z, deep));
                    placed = true;
                    break;
                }
                if (placed) break;
            }
        }
        return result.ToArray();
    }

    /// <summary>
    /// Vanilla WorldGen.ChestsInJungleShrines Ivy Chests: five deterministic Underground Jungle
    /// cave chest anchors supply GetNextJungleChestItem's pool now that Beehive no longer hosts
    /// a non-vanilla HoneyChest stand-in.
    /// </summary>
    private static RandomChestSiteInfo[] ComputeJungleIvyChestSites(RandomChestSiteInfo[] caveSites)
    {
        const int target = 5;
        var result = new List<RandomChestSiteInfo>(target);
        int minX = -WorldPlan.MacroHalfX + 8;
        int maxX = WorldPlan.MacroHalfX - 10;
        int minZ = -WorldPlan.MacroHalfZ + 8;
        int maxZ = WorldPlan.MacroHalfZ - 10;
        for (int col = 0; col < 8000 && result.Count < target; col++)
        {
            uint h1 = Hash(col, 0x1A01, 23);
            int x = minX + (int)(h1 % (uint)(maxX - minX));
            uint h2 = Hash((int)(h1 >> 9), 0x1A02, 31);
            int z = minZ + (int)(h2 % (uint)(maxZ - minZ));
            if (BiomeDetector.GetGenerationBiome(x, z) != "Jungle") continue;
            if (!IsValidRandomCaveColumn(x, z)) continue;
            int normalTop = BiomeDetector.GetSurfaceHeight(x, z);
            int minDepth = WorldPlan.RemixTerrainActive ? WorldPlan.RemixSurfaceGroundDepth + 8 : 18;
            int maxDepth = WorldPlan.RemixTerrainActive
                ? WorldPlan.RemixMushroomHighDepth - 6
                : Math.Min(370, Math.Max(140, WorldPlan.UnderworldBaseDepth - 80));
            maxDepth = Math.Min(maxDepth, normalTop - WorldPlan.MinWorldY - 3);
            if (maxDepth <= minDepth) continue;
            int startDepth = minDepth + (int)(Hash(col, 0x1A03, 43) % (uint)(maxDepth - minDepth + 1));
            for (int pass = 0; pass < 2 && result.Count < target; pass++)
            {
                int from = pass == 0 ? startDepth : minDepth;
                int to = pass == 0 ? maxDepth : startDepth - 1;
                bool placed = false;
                for (int depth = from; depth <= to; depth++)
                {
                    if (!WorldPlan.RemixTerrainActive && depth >= 395) break;
                    int y = normalTop - depth;
                    if (y <= WorldPlan.MinWorldY + 2) break;
                    if (!IsValidChestFloor(x, y, z)) continue;
                    if (IsInsideUndergroundCabin(x, y, z) || IsInsideUndergroundCabin(x + 1, y + 1, z + 1)) continue;
                    if (IsTooCloseToChestSites(result, x, z, 8)) continue;
                    if (IsTooCloseToChestSites(caveSites, x, z, 8)) continue;
                    int rockDepth = GetRockLayerDepth(x, z);
                    bool deep = depth >= rockDepth;
                    string key = $"JungleIvyChest{result.Count + 1}";
                    result.Add(new RandomChestSiteInfo(key, x, y, z, deep));
                    placed = true;
                    break;
                }
                if (placed) break;
            }
        }
        return result.ToArray();
    }

    private static RandomChestSiteInfo[] ComputeCabinChestSites()
    {
        var result = new List<RandomChestSiteInfo>();
        int halfX = WorldPlan.BoundHalfX, halfZ = WorldPlan.BoundHalfZ;
        for (int cx = -halfX >> 5; cx <= halfX >> 5; cx++)
        {
            for (int cz = -halfZ >> 5; cz <= halfZ >> 5; cz++)
            {
                int centerX = (cx << 5) + 15, centerZ = (cz << 5) + 15;
                int surface = BiomeDetector.GetSurfaceHeight(centerX, centerZ);
                for (int cy = (surface - 140) >> 4; cy <= (surface - 36) >> 4; cy++)
                {
                    uint ch = Hash(cx, cy, cz);
                    if ((ch % 29u) != 0u) continue;
                    if (IsNearUndergroundFixedSite(centerX, centerZ, 2)) continue;
                    if (IsInsideAetherStructure(centerX, centerZ, 4)) continue;
                    if (Math.Abs(centerX - DungeonCenterX) <= 60 && Math.Abs(centerZ - DungeonCenterZ) <= 40) continue;
                    int potLx = 12 + (int)((ch >> 8) % 7u);
                    int potLz = 12 + (int)((ch >> 16) % 7u);
                    int preferredLx = potLx >= 15 ? 11 : 18;
                    int preferredLz = potLz >= 15 ? 11 : 18;
                    int floorY = (cy << 4) + 4;
                    int y = floorY + 1;
                    bool placed = false;
                    for (int pass = 0; pass < 2 && !placed; pass++)
                    {
                        int minLx = pass == 0 ? preferredLx : 11;
                        int maxLx = pass == 0 ? preferredLx : 18;
                        int minLz = pass == 0 ? preferredLz : 11;
                        int maxLz = pass == 0 ? preferredLz : 18;
                        for (int lx = minLx; lx <= maxLx && !placed; lx++)
                            for (int lz = minLz; lz <= maxLz; lz++)
                            {
                                if (pass == 1 && lx == preferredLx && lz == preferredLz) continue;
                                if (potLx >= lx && potLx <= lx + 1 && potLz >= lz && potLz <= lz + 1) continue;
                                int x = (cx << 5) + lx;
                                int z = (cz << 5) + lz;
                                if (!WorldPlan.IsWithinHorizontalBounds(x, z) || !WorldPlan.IsWithinHorizontalBounds(x + 1, z + 1)) continue;
                                bool cabinCellsActive = true;
                                for (int dx = 0; dx < 2 && cabinCellsActive; dx++)
                                    for (int dz = 0; dz < 2; dz++)
                                    {
                                        int cellSurface = BiomeDetector.GetSurfaceHeight(x + dx, z + dz);
                                        int upperDepth = cellSurface - (y + 1);
                                        int supportDepth = cellSurface - (y - 1);
                                        if (upperDepth < 36 || supportDepth > 140)
                                        {
                                            cabinCellsActive = false;
                                            break;
                                        }
                                    }
                                if (!cabinCellsActive) continue;
                                if (!IsValidChestFloor(x, y, z)) continue;
                                int depth = surface - floorY;
                                int rockDepth = GetRockLayerDepth(centerX, centerZ);
                                bool deep = depth >= rockDepth;
                                string biome = BiomeDetector.GetGenerationBiome(centerX, centerZ);
                                string styleKey = biome == "Desert" ? "UndergroundDesert" : "Pyramid";
                                string key = $"Cabin{result.Count}:{styleKey}";
                                result.Add(new RandomChestSiteInfo(key, x, y, z, deep));
                                placed = true;
                                break;
                            }
                    }
                }
            }
        }
        return result.ToArray();
    }

    private static bool IsNearProceduralHellHouse(int x, int z)
    {
        if (Math.Abs(x - HellFortCenterX) < 24 && Math.Abs(z - HellFortCenterZ) < 24) return true;
        const int grid = 56;
        int gx0 = x >= 0 ? x / grid : (x - grid + 1) / grid;
        int gz0 = z >= 0 ? z / grid : (z - grid + 1) / grid;
        for (int gz = gz0 - 1; gz <= gz0 + 1; gz++)
            for (int gx = gx0 - 1; gx <= gx0 + 1; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3u) != 0u) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36u);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36u);
                if (Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (Math.Abs(x - hx) <= 10 && Math.Abs(z - hz) <= 10) return true;
            }
        return false;
    }

    private static RandomChestSiteInfo[] ComputeRandomUnderworldChestSites()
    {
        int target = 10 + (int)(WorldPlan.HashSeed(WorldPlan.Seed, 0x4E11u) % 6u);
        var result = new List<RandomChestSiteInfo>(target);
        int minX = -WorldPlan.MacroHalfX + 8;
        int maxX = WorldPlan.MacroHalfX - 10;
        int minZ = -WorldPlan.MacroHalfZ + 8;
        int maxZ = WorldPlan.MacroHalfZ - 10;
        for (int col = 0; col < 5000 && result.Count < target; col++)
        {
            uint h1 = Hash(col, 0x4E21, 5);
            int x = minX + (int)(h1 % (uint)(maxX - minX));
            uint h2 = Hash((int)(h1 >> 9), 0x4E22, 9);
            int z = minZ + (int)(h2 % (uint)(maxZ - minZ));
            if (!WorldPlan.IsWithinHorizontalBounds(x, z) || !WorldPlan.IsWithinHorizontalBounds(x + 1, z + 1)) continue;
            if (IsNearProceduralHellHouse(x, z)) continue;
            int normalTop = BiomeDetector.GetSurfaceHeight(x, z);
            int minDepth = 395;
            int maxDepth = Math.Min(470, normalTop - WorldPlan.MinWorldY - 3);
            if (maxDepth <= minDepth) continue;
            int startDepth = minDepth + (int)(Hash(col, 0x4E23, 13) % (uint)(maxDepth - minDepth + 1));
            for (int pass = 0; pass < 2 && result.Count < target; pass++)
            {
                int from = pass == 0 ? startDepth : minDepth;
                int to = pass == 0 ? maxDepth : startDepth - 1;
                bool placed = false;
                for (int depth = from; depth <= to; depth++)
                {
                    int y = normalTop - depth;
                    if (y <= WorldPlan.MinWorldY + 2) break;
                    if (!IsValidChestFloor(x, y, z)) continue;
                    if (IsTooCloseToChestSites(result, x, z, 10)) continue;
                    string key = $"HellChest{result.Count + 1}:ShadowHell";
                    result.Add(new RandomChestSiteInfo(key, x, y, z, true));
                    placed = true;
                    break;
                }
                if (placed) break;
            }
        }
        return result.ToArray();
    }

    private static RandomChestSiteInfo[] ComputeOceanCaveChestSites()
    {
        var result = new List<RandomChestSiteInfo>(2);
        int minAbs = WorldPlan.OceanWaterStartX + 4;
        int maxAbs = WorldPlan.OceanOuterEndX - 4;
        int span = Math.Max(1, maxAbs - minAbs);
        int waterLevel = WorldPlan.RemixTerrainActive ? WorldPlan.RemixOceanWaterLevelY : WorldPlan.OceanWaterLevelY;
        int maxZ = Math.Min(WorldPlan.MacroHalfZ + 10, 80);
        for (int i = 0; i < 2; i++)
        {
            bool west = i == 0;
            for (int tries = 0; tries < 200; tries++)
            {
                uint h = Hash(tries, 0x0CEA, i);
                int absX = minAbs + (int)(h % (uint)span);
                int x = west ? -absX : absX;
                int z = (int)((h >> 12) % (uint)(maxZ * 2 + 1)) - maxZ;
                if (!WorldPlan.IsWithinHorizontalBounds(x, z) || !WorldPlan.IsWithinHorizontalBounds(x + 1, z + 1)) continue;
                if (!WorldPlan.IsInOceanWaterStrip(x, z) || !WorldPlan.IsInOceanWaterStrip(x + 1, z + 1)) continue;
                if (Math.Abs(x - (west ? -OceanChestAbsX : OceanChestAbsX)) <= 4 && Math.Abs(z) <= 4) continue;
                int seabed = GetPlayableSurfaceY(x, z);
                int y = seabed + 1;
                if (y > waterLevel - 3) continue;
                if (!IsValidChestFloor(x, y, z)) continue;
                string key = west ? "OceanCaveW:OceanWest" : "OceanCaveE:OceanEast";
                result.Add(new RandomChestSiteInfo(key, x, y, z, false));
                break;
            }
        }
        return result.ToArray();
    }

    /// <summary>
    /// Vanilla worldgen creates structure chests before foliage passes, so flora never
    /// occupies chest cells or the three clear air cells below hanging banners.
    /// Compressed 3D furnishing is instantiated at runtime after chunk generation; clear
    /// those reserved air cells after all LOD0 feature passes so plants/saplings cannot
    /// hide chests or fill banner footprints and overlap generation stays deterministic.
    /// </summary>
    public static void ClearReservedStructureAir(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        // Structure chests & vault cells across all overlapping sites (core + infinite outer regions).
        var sites = WorldSiteRegistry.GetSitesOverlapping(origin, size);
        for (int i = 0; i < sites.Count; i++)
        {
            var s = sites[i];
            switch (s.Kind)
            {
                case WorldSiteKind.SkyIsland:
                    ClearReservedCell(data, origin, size, s.X, s.AnchorY + 1, s.Z);
                    break;
                case WorldSiteKind.Dungeon:
                    ClearReservedCell(data, origin, size, s.X + 3, s.AnchorY - 17, s.Z + 2);
                    ClearReservedCell(data, origin, size, s.X - 8, s.AnchorY - 37, s.Z + 6);
                    ClearReservedCell(data, origin, size, s.X + 8, s.AnchorY - 59, s.Z - 6);
                    if (s.IsPrimaryCore)
                    {
                        ClearReservedCell(data, origin, size, s.X - 5, s.AnchorY - 17, s.Z + 3);
                        ClearReservedCell(data, origin, size, s.X - 2, s.AnchorY - 17, s.Z - 4);
                        ClearReservedCell(data, origin, size, s.X - 12, s.AnchorY - 37, s.Z + 9);
                        ClearReservedCell(data, origin, size, s.X + 4, s.AnchorY - 59, s.Z - 9);
                        ClearReservedCell(data, origin, size, s.X + 11, s.AnchorY - 59, s.Z - 9);
                    }
                    break;
                case WorldSiteKind.JungleTemple:
                    ClearReservedCell(data, origin, size, s.X + 3, s.AnchorY - 10, s.Z + 2);
                    ClearReservedCell(data, origin, size, s.X + 4, s.AnchorY - 30, s.Z + 3);
                    break;
                case WorldSiteKind.CorruptionChasm:
                    if (WorldPlan.HasCorruption)
                        ClearReservedCell(data, origin, size, s.X, s.SurfaceY - 36, s.Z);
                    break;
                case WorldSiteKind.CrimsonChasm:
                    if (WorldPlan.HasCrimson)
                        ClearReservedCell(data, origin, size, s.X, s.SurfaceY - 30, s.Z);
                    break;
                case WorldSiteKind.LivingTree:
                    ClearReservedCell(data, origin, size, s.X + 2, s.SurfaceY - 24, s.Z + 2);
                    break;
                case WorldSiteKind.DesertPyramid:
                    ClearReservedCell(data, origin, size, s.X - 2, s.SurfaceY - 11, s.Z);
                    if (s.IsPrimaryCore)
                    {
                        var deadMansChest = WorldSpecialRules.DeadMansChestSite;
                        ClearReservedCell(data, origin, size, deadMansChest.X, deadMansChest.Y, deadMansChest.Z);
                    }
                    ClearReservedCell(data, origin, size, s.X, s.SurfaceY - 87, s.Z);
                    break;
                case WorldSiteKind.SwordShrine:
                    ClearReservedCell(data, origin, size, s.X, s.SurfaceY - 35, s.Z);
                    ClearReservedCell(data, origin, size, s.X - 2, s.SurfaceY - 35, s.Z - 2);
                    break;
                case WorldSiteKind.GlowingMushroom:
                    ClearReservedCell(data, origin, size, s.X, s.AnchorY - 4, s.Z);
                    break;
                case WorldSiteKind.SpiderCave:
                    ClearReservedCell(data, origin, size, s.X, s.AnchorY - 3, s.Z);
                    break;
                case WorldSiteKind.HellFort:
                    ClearReservedCell(data, origin, size, s.X, s.AnchorY + 1, s.Z);
                    break;
            }
        }

        // Shallow surface wooden chests and Underwater Ocean chests.
        foreach (var (_, scx, scz) in GetSurfaceChestSites())
            ClearReservedCell(data, origin, size, scx, GetPlayableSurfaceY(scx, scz) + 1, scz);
        int oceanChestX = OceanChestAbsX;
        ClearReservedCell(data, origin, size, -oceanChestX, GetPlayableSurfaceY(-oceanChestX, 0) + 1, 0);
        ClearReservedCell(data, origin, size, oceanChestX, GetPlayableSurfaceY(oceanChestX, 0) + 1, 0);

        // Vanilla random surface / cave / cabin / Underworld / ocean-cave chest footprints.
        foreach (var (_, scx, scz) in GetRandomSurfaceChestSites())
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 1; dy <= 2; dy++)
                    for (int dz = 0; dz < 2; dz++)
                        ClearReservedCell(data, origin, size, scx + dx, GetPlayableSurfaceY(scx, scz) + dy, scz + dz);
        foreach (var site in GetRandomCaveChestSites())
            ClearChestFootprintCells(data, origin, size, site.X, site.Y, site.Z);
        foreach (var site in GetJungleIvyChestSites())
            ClearChestFootprintCells(data, origin, size, site.X, site.Y, site.Z);
        foreach (var site in GetCabinChestSites())
            ClearChestFootprintCells(data, origin, size, site.X, site.Y, site.Z);
        foreach (var site in GetRandomUnderworldChestSites())
            ClearChestFootprintCells(data, origin, size, site.X, site.Y, site.Z);
        foreach (var site in GetOceanCaveChestSites())
            ClearChestFootprintCells(data, origin, size, site.X, site.Y, site.Z);

        // Hanging banners are skipped in Remix worlds (see Main.EnsureStructureDecorations).
        if (!WorldPlan.RemixTerrainActive)
            foreach (var site in BannerWorldRules.Sites)
            {
                ClearReservedCell(data, origin, size, site.X, site.Y, site.Z);
                ClearReservedCell(data, origin, size, site.X, site.Y - 1, site.Z);
                ClearReservedCell(data, origin, size, site.X, site.Y - 2, site.Z);
            }
        else
        {
            ClearReservedCell(data, origin, size, -3, RemixSpawnFloorY + 1, -2);
            ClearReservedCell(data, origin, size, 3, RemixSpawnFloorY + 1, 2);
            ClearReservedCell(data, origin, size, -3, RemixSpawnFloorY + 1, 2);
            ClearReservedCell(data, origin, size, 3, RemixSpawnFloorY + 1, -2);
        }
    }

    private static void ClearChestFootprintCells(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int y, int z)
    {
        for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
                for (int dz = 0; dz < 2; dz++)
                    ClearReservedCell(data, origin, size, x + dx, y + dy, z + dz);
    }

    private static void ClearReservedCell(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int y, int z)
    {
        if ((uint)(x - origin.X) >= (uint)size.X ||
            (uint)(y - origin.Y) >= (uint)size.Y ||
            (uint)(z - origin.Z) >= (uint)size.Z) return;
        int index = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
        int model = data[index];
        if (model == 0) return;
        // Only remove flora that would hide a reserved chest/banner cell. Never punch holes
        // through solid structure bricks (e.g. Drunk-world fixed-coordinate banner sites that
        // overlap shifted dungeon masonry, which must still feed the FinishDrunkGen scan).
        string blockId = Blocks.Id(model);
        if (!Blocks.IsCuttableModel(model) &&
            !Blocks.IsTreeTrunk(blockId) &&
            !Blocks.IsTreeFoliage(blockId))
            return;
        data[index] = 0;
    }

    public static void PlantDecorations(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int minY = WorldPlan.RemixTerrainActive ? -340 : 8;
        if (origin.Y + size.Y < minY || origin.Y > 140) return;
        ushort grass = (ushort)Blocks.Model("Grass");
        ushort jungleGrass = (ushort)Blocks.Model("JungleGrass");
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        ushort jungleRose = (ushort)Blocks.Model("JungleRose");
        ushort vines = (ushort)Blocks.Model("Vines");
        ushort corruptGrass = (ushort)Blocks.Model("CorruptGrass");
        ushort crimsonGrass = (ushort)Blocks.Model("CrimsonGrass");
        ushort corruptPlants = (ushort)Blocks.Model("CorruptPlants");
        ushort corruptThorns = (ushort)Blocks.Model("CorruptThorns");
        ushort corruptVines = (ushort)Blocks.Model("CorruptVines");
        ushort crimsonPlants = (ushort)Blocks.Model("CrimsonPlants");
        ushort crimsonThorns = (ushort)Blocks.Model("CrimsonThorns");
        ushort crimsonVines = (ushort)Blocks.Model("CrimsonVines");
        if (grass == 0 || tallGrass == 0 || marigold == 0 || blueFlower == 0) return;

        for (int z = origin.Z; z < origin.Z + size.Z; z++)
            for (int x = origin.X; x < origin.X + size.X; x++)
            {
                if (WorldPlan.IsInOceanBeachStrip(x, z)) continue;
                uint h = Hash(x, 733, z);
                string biomeName = BiomeDetector.GetGenerationBiome(x, z);
                // Vanilla GrassPlantsEvilPlantsAndPumpkinsOnSurface places TileID 24
                // CorruptPlants / TileID 201 CrimsonPlants on exposed evil grass.
                // 3D mapping adds deterministic thorns/vines variants on the same grass.
                if (biomeName is "Corruption" or "Crimson")
                {
                    // Leave spaces for Nature's evil herbs (PlaceAlchemyHerbs) instead of
                    // covering every exposed evil-grass surface cell.
                    if (h % 5 != 0) continue;
                    int evilGround = GetPlayableSurfaceY(x, z);
                    int evilY = evilGround + 1;
                    if (evilY <= origin.Y || evilY >= origin.Y + size.Y) continue;
                    int evilBase = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                    int evilIndex = evilBase + (evilY - origin.Y);
                    if (data[evilIndex] != 0) continue;
                    ushort evilBelow = data[evilIndex - 1];
                    uint evilPick = h >> 8;
                    if (biomeName == "Corruption" && evilBelow == corruptGrass && corruptPlants != 0)
                    {
                        data[evilIndex] = evilPick % 17 == 0 && corruptThorns != 0
                            ? corruptThorns
                            : evilPick % 13 == 0 && corruptVines != 0 ? corruptVines : corruptPlants;
                    }
                    else if (biomeName == "Crimson" && evilBelow == crimsonGrass && crimsonPlants != 0)
                    {
                        data[evilIndex] = evilPick % 17 == 0 && crimsonThorns != 0
                            ? crimsonThorns
                            : evilPick % 13 == 0 && crimsonVines != 0 ? crimsonVines : crimsonPlants;
                    }
                    continue;
                }
                // Vanilla Forest.png has lush meadow clusters of grass blades & wildflowers.
                if (h % 5 != 0) continue;
                if (biomeName is not ("Forest" or "Jungle")) continue;
                int ground = GetPlayableSurfaceY(x, z);
                int y = ground + 1;
                if (y <= origin.Y || y >= origin.Y + size.Y) continue;
                int baseIndex = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                int index = baseIndex + (y - origin.Y);
                ushort below = data[index - 1];
                if ((below != grass && below != jungleGrass) || data[index] != 0) continue;
                uint pick = h >> 8;
                // Keep meadow primarily lush green grass tufts punctuated by wildflowers & vines.
                bool vineColumn = vines != 0 && (biomeName == "Forest" && pick % 14 == 0 ||
                    biomeName == "Jungle" && pick % 9 == 0);
                data[index] = vineColumn
                    ? vines
                    : biomeName == "Jungle" && jungleRose != 0 && pick % 6 == 0
                        ? jungleRose
                        : pick % 9 == 0 ? marigold : (pick % 7 == 0 ? blueFlower : tallGrass);
            }
    }

    public static void PlantTrees(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        const int radius = 5;
        const int cellSize = 10;
        int minY = WorldPlan.RemixTerrainActive ? -340 : 8;
        if (origin.Y + size.Y < minY || origin.Y > 140) return;
        ushort oakTrunk = (ushort)Blocks.Model("Trunk");
        ushort borealTrunk = (ushort)Blocks.Model("BorealTrunk");
        ushort mahoganyTrunk = (ushort)Blocks.Model("MahoganyTrunk");
        ushort palmTrunk = (ushort)Blocks.Model("PalmTrunk");
        ushort ebonTrunk = (ushort)Blocks.Model("EbonwoodTrunk");
        ushort shadeTrunk = (ushort)Blocks.Model("ShadewoodTrunk");
        // Vanilla tree branches use distinct trunk frames that do not block
        // WorldGen.CanKillTile or DeActive below them; roots keep the normal blocking
        // trunk frame. The 3D branch alias model carries that non-blocking frame kind.
        ushort oakBranch = (ushort)Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchOrRoot);
        ushort borealBranch = (ushort)Blocks.FrameVariantModel("BorealTrunk", TileFrameKind.TreeBranchOrRoot);
        ushort mahoganyBranch = (ushort)Blocks.FrameVariantModel("MahoganyTrunk", TileFrameKind.TreeBranchOrRoot);
        ushort ebonBranch = (ushort)Blocks.FrameVariantModel("EbonwoodTrunk", TileFrameKind.TreeBranchOrRoot);
        ushort shadeBranch = (ushort)Blocks.FrameVariantModel("ShadewoodTrunk", TileFrameKind.TreeBranchOrRoot);
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort pine = (ushort)Blocks.Model("PineTreeBlock");
        ushort cactus = (ushort)Blocks.Model("CactusBlock");
        ushort snow = (ushort)Blocks.Model("Snow");
        if (borealTrunk == 0) borealTrunk = oakTrunk;
        if (mahoganyTrunk == 0) mahoganyTrunk = oakTrunk;
        if (palmTrunk == 0) palmTrunk = oakTrunk;
        if (ebonTrunk == 0) ebonTrunk = oakTrunk;
        if (shadeTrunk == 0) shadeTrunk = oakTrunk;
        if (oakBranch == 0) oakBranch = oakTrunk;
        if (borealBranch == 0) borealBranch = borealTrunk;
        if (mahoganyBranch == 0) mahoganyBranch = mahoganyTrunk;
        if (ebonBranch == 0) ebonBranch = ebonTrunk;
        if (shadeBranch == 0) shadeBranch = shadeTrunk;
        if (pine == 0) pine = leaves;
        if (cactus == 0) cactus = leaves;

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

        int minCz = FloorDiv(origin.Z - radius, cellSize);
        int maxCz = FloorDiv(origin.Z + size.Z - 1 + radius, cellSize);
        int minCx = FloorDiv(origin.X - radius, cellSize);
        int maxCx = FloorDiv(origin.X + size.X - 1 + radius, cellSize);

        for (int cz = minCz; cz <= maxCz; cz++)
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                uint h = Hash(cx, 131, cz);
                int x = cx * cellSize + (int)(h % (cellSize - 2)) + 1;
                int z = cz * cellSize + (int)((h >> 4) % (cellSize - 2)) + 1;
                if (Math.Abs(x) < 7 && Math.Abs(z) < 7) continue;
                if (Math.Abs(x - PondCenterX) <= PondHalfX + 3 && Math.Abs(z - PondCenterZ) <= PondHalfZ + 3) continue;
                if (WorldSiteRegistry.IsInsideSurfaceStructureExclusion(x, z)) continue;
                if (IsSurfaceCaveOpening(x, 0, z, 0)) continue;

                int ground = GetPlayableSurfaceY(x, z);
                if (WorldPlan.IsInOceanWaterStrip(x, z)) continue;

                // Ocean Beach Palm Trees (PalmTrunk -> drops PalmWood)
                bool onOceanBeach = Math.Abs(x) >= WorldPlan.OceanStartX - 2 &&
                    Math.Abs(x) < WorldPlan.OceanWaterStartX - 2 &&
                    Math.Abs(z) <= WorldPlan.MacroHalfZ + 20;
                if (onOceanBeach)
                {
                    if (((h >> 8) % 3) != 0) continue;
                    StampPalmTree(data, origin, size, x, ground, z, h, palmTrunk, leaves);
                    continue;
                }

                string biome = BiomeDetector.GetGenerationBiome(x, z);
                if (biome == "Desert")
                {
                    if (((h >> 8) % 3) != 0) continue;
                    StampDesertCactus(data, origin, size, x, ground, z, h, cactus);
                    continue;
                }

                if (biome != "Jungle" && (h >> 8) % 5 < 2) continue;

                if (biome == "Snow")
                {
                    StampBorealPine(data, origin, size, x, ground, z, h, borealTrunk, pine, snow);
                    continue;
                }

                string trunkId = biome switch
                {
                    "Jungle" => "MahoganyTrunk",
                    "Corruption" => "EbonwoodTrunk",
                    "Crimson" => "ShadewoodTrunk",
                    _ => "Trunk",
                };
                ushort trunk = biome switch
                {
                    "Jungle" => mahoganyTrunk,
                    "Corruption" => ebonTrunk,
                    "Crimson" => shadeTrunk,
                    _ => oakTrunk,
                };
                ushort branchTrunk = biome switch
                {
                    "Jungle" => mahoganyBranch,
                    "Corruption" => ebonBranch,
                    "Crimson" => shadeBranch,
                    _ => oakBranch,
                };

                int trunkHeight = biome == "Jungle"
                    ? 14 + (int)((h >> 12) % 8)
                    : 12 + (int)((h >> 12) % 9);
                int crown = ground + trunkHeight;
                // Vanilla Forest.png / Corrupt.png: slender tall trees with rounded tufted crowns
                // instead of massive boxy Minecraft canopy blocks.
                int crownRadius = biome == "Jungle" ? 3 : 2 + (int)((h >> 18) & 1);
                int crownTop = crown + (biome == "Jungle" ? 2 : 3);
                int crownBottom = crown - 1;
                if (origin.Y > crownTop || origin.Y + size.Y <= ground + 1) continue;

                int rootMask = (int)((h >> 20) & 0xF);
                if (rootMask == 0) rootMask = 0b0101;

                int branchCount = 1 + (int)((h >> 24) & 1);
                int b1Dir = (int)((h >> 25) & 3);
                int b1Y = ground + 5 + (int)((h >> 27) % Math.Max(1, trunkHeight - 8));
                int b1HasLeaves = (int)((h >> 30) & 1);
                int b2Dir = (b1Dir + 1 + (int)((h >> 16) & 1)) & 3;
                int b2Y = Math.Min(crownBottom - 1, b1Y + 2 + (int)((h >> 17) & 1));

                static (int dx, int dz) DirOffset(int dir) => dir switch
                {
                    0 => (1, 0),
                    1 => (-1, 0),
                    2 => (0, 1),
                    _ => (0, -1)
                };

                var (b1x, b1z) = DirOffset(b1Dir);
                var (b2x, b2z) = DirOffset(b2Dir);
                int b1Frame = Blocks.FrameVariantModel(trunkId,
                    Blocks.TreeBranchFrameForOffset(b1x, b1z));
                ushort b1Branch = b1Frame > 0 ? (ushort)b1Frame : branchTrunk;
                int b2Frame = Blocks.FrameVariantModel(trunkId,
                    Blocks.TreeBranchFrameForOffset(b2x, b2z));
                ushort b2Branch = b2Frame > 0 ? (ushort)b2Frame : branchTrunk;

                int minWz = Math.Max(z - crownRadius - 1, origin.Z);
                int maxWz = Math.Min(z + crownRadius + 1, origin.Z + size.Z - 1);
                int minWx = Math.Max(x - crownRadius - 1, origin.X);
                int maxWx = Math.Min(x + crownRadius + 1, origin.X + size.X - 1);

                for (int wz = minWz; wz <= maxWz; wz++)
                    for (int wx = minWx; wx <= maxWx; wx++)
                    {
                        int dx = wx - x;
                        int dz = wz - z;
                        int r2 = dx * dx + dz * dz;
                        int offset = ((wz - origin.Z) * size.X + wx - origin.X) * size.Y;

                        int minWy = Math.Max(ground + 1, origin.Y);
                        int maxWy = Math.Min(crownTop, origin.Y + size.Y - 1);

                        for (int wy = minWy; wy <= maxWy; wy++)
                        {
                            ref ushort cell = ref data[offset + wy - origin.Y];

                            if (r2 == 0 && wy <= crown)
                            {
                                cell = trunk;
                                continue;
                            }

                            if (wy == ground + 1 && r2 == 1)
                            {
                                int dirBit = dx == 1 ? 1 : dx == -1 ? 2 : dz == 1 ? 4 : 8;
                                if ((rootMask & dirBit) != 0 && cell == 0)
                                {
                                    // Root frames remain blocking (CanKillTile), but use the
                                    // directional root alias geometry when available.
                                    int rootFrame = Blocks.FrameVariantModel(trunkId,
                                        Blocks.TreeRootFrameForOffset(dx, dz));
                                    cell = rootFrame > 0 ? (ushort)rootFrame : trunk;
                                    continue;
                                }
                            }

                            if (wy == b1Y && dx == b1x && dz == b1z && cell == 0)
                            {
                                cell = b1Branch;
                                continue;
                            }
                            if (b1HasLeaves == 1 && cell == 0 &&
                                Math.Abs(dx - b1x * 2) <= 1 && Math.Abs(dz - b1z * 2) <= 1 &&
                                (wy == b1Y || wy == b1Y + 1) &&
                                (dx - b1x * 2) * (dx - b1x * 2) + (dz - b1z * 2) * (dz - b1z * 2) + (wy - b1Y) <= 1)
                            {
                                cell = leaves;
                                continue;
                            }

                            if (branchCount >= 2 && b2Y > b1Y && b2Y < crownBottom)
                            {
                                if (wy == b2Y && dx == b2x && dz == b2z && cell == 0)
                                {
                                    cell = b2Branch;
                                    continue;
                                }
                                if (cell == 0 &&
                                    Math.Abs(dx - b2x * 2) <= 1 && Math.Abs(dz - b2z * 2) <= 1 &&
                                    (wy == b2Y || wy == b2Y + 1) &&
                                    (dx - b2x * 2) * (dx - b2x * 2) + (dz - b2z * 2) * (dz - b2z * 2) + (wy - b2Y) <= 1)
                                {
                                    cell = leaves;
                                    continue;
                                }
                            }

                            if (cell == 0 && wy >= crownBottom && wy <= crownTop)
                            {
                                float dy = (wy - (crown + 0.65f)) * (biome == "Jungle" ? 1.45f : 1.08f);
                                float dist2 = r2 + dy * dy;
                                // Taper top & bottom layers for rounded Terraria tree crown silhouette.
                                float layerScale = wy == crownTop ? 0.62f : (wy == crownBottom ? 0.80f : 1.0f);
                                float edgeNoise = ((Hash(wx, wy, wz) & 7) - 3) * 0.25f;
                                float maxR2 = (crownRadius * layerScale) * (crownRadius * layerScale) + 0.45f + edgeNoise;
                                if (dist2 <= maxR2)
                                    cell = leaves;
                            }
                        }
                    }
            }
    }

    private static void StampBorealPine(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int ground, int z, uint h, ushort trunk, ushort pine, ushort snow)
    {
        int height = 10 + (int)((h >> 12) % 7);
        int topY = ground + height;
        if (origin.Y > topY + 2 || origin.Y + size.Y <= ground + 1) return;

        for (int wy = ground + 1; wy <= topY; wy++)
            SetIfInBounds(data, origin, size, x, wy, z, trunk);

        for (int wy = ground + 3; wy <= topY + 1; wy++)
        {
            int fromTop = topY + 1 - wy;
            int r = fromTop switch
            {
                0 => 0,
                <= 2 => 1,
                <= 5 => 2,
                _ => ((wy - ground) % 2 == 0) ? 3 : 2,
            };
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx == 0 && dz == 0 && wy <= topY) continue;
                    if (dx * dx + dz * dz > r * r + 1) continue;
                    ushort block = (fromTop <= 2 && snow != 0 && ((Hash(x + dx, wy, z + dz) & 1u) == 0))
                        ? snow
                        : pine;
                    SetIfInBounds(data, origin, size, x + dx, wy, z + dz, block);
                }
        }
    }

    private static void StampDesertCactus(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int ground, int z, uint h, ushort cactusBlock)
    {
        int height = 4 + (int)((h >> 12) % 4);
        if (origin.Y > ground + height + 1 || origin.Y + size.Y <= ground + 1) return;
        ushort cactusArm = (ushort)Blocks.FrameVariantModel("CactusBlock", TileFrameKind.CactusArm);
        if (cactusArm == 0) cactusArm = cactusBlock;
        for (int wy = ground + 1; wy <= ground + height; wy++)
            SetIfInBounds(data, origin, size, x, wy, z, cactusBlock);
        int arm1Y = ground + 2 + (int)((h >> 16) % 2);
        int axis = (int)((h >> 18) & 1);
        int ax = axis == 0 ? 1 : 0;
        int az = axis == 0 ? 0 : 1;
        int arm1Frame = Blocks.FrameVariantModel("CactusBlock",
            Blocks.CactusArmFrameForOffset(ax, az));
        ushort arm1 = arm1Frame > 0 ? (ushort)arm1Frame : cactusArm;
        int arm2Frame = Blocks.FrameVariantModel("CactusBlock",
            Blocks.CactusArmFrameForOffset(-ax, -az));
        ushort arm2 = arm2Frame > 0 ? (ushort)arm2Frame : cactusArm;
        SetIfInBounds(data, origin, size, x + ax, arm1Y, z + az, arm1);
        SetIfInBounds(data, origin, size, x + ax, arm1Y + 1, z + az, arm1);
        if (((h >> 19) & 1) == 1 && height >= 5)
        {
            int arm2Y = ground + 3;
            SetIfInBounds(data, origin, size, x - ax, arm2Y, z - az, arm2);
            SetIfInBounds(data, origin, size, x - ax, arm2Y + 1, z - az, arm2);
            SetIfInBounds(data, origin, size, x - ax, arm2Y + 2, z - az, arm2);
        }
    }

    private static void StampPalmTree(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int ground, int z, uint h, ushort trunk, ushort leaves)
    {
        // Vanilla Sea.png: tall graceful single-lean palm trunk with arching feathery fronds.
        // TileID 323 base frameX 66 blocks CanKillTile/DeActive below; the upper frames
        // (frameX 0/22/44 and top >=88) do not, so the bottom voxel uses the base trunk
        // model and the remaining trunk/bend voxels use the non-blocking frame alias.
        ushort upperTrunk = (ushort)Blocks.FrameVariantModel("PalmTrunk", TileFrameKind.TreeBranchOrRoot);
        if (upperTrunk == 0) upperTrunk = trunk;
        int height = 10 + (int)((h >> 12) % 6);
        int leanX = x >= 0 ? 1 : -1;
        if (origin.Y > ground + height + 3 || origin.Y + size.Y <= ground + 1) return;
        int bendY = height * 3 / 5;
        int topX = x + leanX;
        for (int dy = 1; dy <= height; dy++)
        {
            int curX = x + (dy > bendY ? leanX : 0);
            SetIfInBounds(data, origin, size, curX, ground + dy, z, dy == 1 ? trunk : upperTrunk);
            if (dy == bendY)
                SetIfInBounds(data, origin, size, curX + leanX, ground + dy, z, upperTrunk);
        }
        int crownY = ground + height;
        // Central palm tuft cap
        SetIfInBounds(data, origin, size, topX, crownY + 1, z, leaves);
        SetIfInBounds(data, origin, size, topX, crownY + 2, z, leaves);
        // 8 graceful arching palm fronds (rise slightly then droop outward)
        int[] fdx = [1, -1, 0, 0, 1, -1, 1, -1];
        int[] fdz = [0, 0, 1, -1, 1, -1, -1, 1];
        for (int f = 0; f < fdx.Length; f++)
        {
            SetIfInBounds(data, origin, size, topX + fdx[f], crownY + 1, z + fdz[f], leaves);
            SetIfInBounds(data, origin, size, topX + fdx[f] * 2, crownY + 1, z + fdz[f] * 2, leaves);
            SetIfInBounds(data, origin, size, topX + fdx[f] * 2, crownY, z + fdz[f] * 2, leaves);
            if (f < 4)
            {
                SetIfInBounds(data, origin, size, topX + fdx[f] * 3, crownY, z + fdz[f] * 3, leaves);
                SetIfInBounds(data, origin, size, topX + fdx[f] * 3, crownY - 1, z + fdz[f] * 3, leaves);
            }
        }
    }
}
