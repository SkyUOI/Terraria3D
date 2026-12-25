using System;
using System.Collections.Generic;
using System.Text;

namespace Terraria3D;

/// <summary>
/// Deterministic macro world plan and Hardmode conversion rules derived from Terraria 1.4.8.5:
/// fixed legacy-compatible structure anchors, a seed-selected Aether/Shimmer site,
/// the Hardmode V-strip (Hallow vs world evil) and biome spread conversion tables.
/// </summary>
public static class WorldPlan
{
    public const int MacroHalfX = 180;
    public const int MacroHalfZ = 150;

    // Vanilla Conditions.PirateMap uses 380-tile left/right ocean strips of a 4200-tile
    // world. The project compresses the 360-block macro map with the same 4200 reference
    // (Main worldScale), giving round(380 / 4200 * 360) = 33 blocks per edge strip.
    public const int VanillaOceanMapWidthTiles = 4200;
    public const int VanillaOceanDropBandTiles = 380;
    public const int OceanBandWidthVoxels = 33;
    public const int OceanStartX = MacroHalfX - OceanBandWidthVoxels; // 147
    public const int OceanWaterStartX = 167;
    public const int OceanWaterLevelY = 44;
    public const int OceanSeabedFloorY = 20;
    public static bool IsInOceanBandVoxelX(float voxelX) =>
        voxelX <= -OceanStartX || voxelX >= OceanStartX;

    // Vanilla-faithful infinite-3D structure coordinates:
    // - Dungeon on the Dungeon/Snow outer side near East Ocean (WorldGen Dungeon pass)
    // - Jungle Temple buried deep underground inside Underground Jungle (WorldGen LihzahrdTemple)
    // - Both Corruption & Crimson chasms coexist in this infinite 3D world
    // - Floating Sky Islands & Sky Lakes kept well clear of spawn (WorldGen.cs:10885)
    public const int DungeonX = 118, DungeonZ = -26;
    // Vanilla Drunk world (WorldGen.cs:12328) places the Dungeon top at
    // Main.worldSurface + 70 tiles instead of the surface. Compressed into the 3D
    // underground layer (5..100 depth) this maps to 28 voxel blocks below the surface.
    public const int DrunkDungeonTopDepth = 28;
    /// <summary>Vanilla WorldGen.FinishDrunkGen / FinishGetGoodWorld picks one paint
    /// color (13..24) and recolors every dungeon brick; the final color is tied to the
    /// scanned dungeon brick style (Pink 44 -> 13..14/23..24, Green 43 -> 15..18,
    /// Blue 41 -> 19..22). Compressed deterministic mapping: hash the world seed + salt
    /// to one of those vanilla ranges.</summary>
    private static int FinishDungeonPaintColor(uint salt)
    {
        uint h = HashSeed(Seed, salt);
        int offset = (int)((h >> 8) & 3u);
        return (int)(h % 3u) switch
        {
            0 => 19 + offset, // BlueDungeonBrick range 19..22
            1 => 15 + offset, // GreenDungeonBrick range 15..18
            _ => (((h >> 12) & 1u) == 0 ? 13 : 23) + (int)((h >> 13) & 1u), // Pink 13..14 or 23..24
        };
    }
    public static int DrunkDungeonPaintColor => FinishDungeonPaintColor(0xD0F1u);
    public static int GetGoodDungeonPaintColor => FinishDungeonPaintColor(0x600Du);
    /// <summary>Vanilla FinishGetGoodWorld paints LihzahrdBrick (TileID 226) color 17.</summary>
    public const int GetGoodTemplePaintColor = 17;
    public const int TempleX = -90, TempleZ = -70;
    public const int TempleTopDepth = 72;
    public const int CorruptionX = 140, CorruptionZ = 40;
    public const int CrimsonX = -140, CrimsonZ = 40;
    public const int SkyIslandX = 96, SkyIslandZ = -96;
    public const int SkyIsland2X = -112, SkyIsland2Z = 92;
    public const int SkyIsland3X = 108, SkyIsland3Z = 104;
    public const int PondX = 14, PondZ = 12;
    public const int SpawnZ = 0;

    public const int SkyLakeX = -104, SkyLakeZ = -24;
    public const int SkyLake2X = 12, SkyLake2Z = 118;
    public const int LivingTreeX = -42, LivingTreeZ = 18;
    public const int PyramidX = -74, PyramidZ = 82;
    public const int SwordShrineX = 64, SwordShrineZ = 34;
    public const int MushroomX = 32, MushroomZ = 72;
    public const int HiveX = -74, HiveZ = -40;
    public const int MarbleX = 54, MarbleZ = -44;
    public const int GraniteX = -54, GraniteZ = 62;
    public const int SpiderX = 48, SpiderZ = 92;
    public const int HellFortX = 18, HellFortZ = 0;
    public const int UnderworldBaseDepth = 456;
    public const int UnderworldHellHouseHalfX = 110; // Vanilla AddHellHouses: central 50%, outer flanks are Ash Forest

    // Vanilla Don't Dig Up / Remix (TerrainPass.cs remixSurfaceLayerLow/High,
    // remixMushroomLayerLow/High, rockLayer; WorldGen.cs DirtInRocks / mushroom Dirt->Mud /
    // SpawnPoint remix branch). Compressed into this 3D world's 456-block vertical range:
    //   depth 0..191    inverted stone roof / upper cavern above the playable surface
    //   depth 192..219  open cavern headroom above the relocated surface
    //   depth 220       walkable surface ground (surface/subsurface biomes + structures)
    //   depth 221..329  surface dirt/rock band
    //   depth 330..394  Remix mushroom layer (Dirt -> Mud, MushroomGrass caves)
    //   depth 395..     Underworld (unchanged absolute Underworld ceiling/floor + spawn mound)
    public const int RemixCeilingDepth = 192;
    public const int RemixSurfaceGroundDepth = 220;
    public const int RemixHeadroom = RemixSurfaceGroundDepth - RemixCeilingDepth; // 28
    public const int RemixMushroomLowDepth = 330;
    public const int RemixMushroomHighDepth = 395;
    public static bool RemixTerrainActive { get; private set; }
    public static int RemixOceanWaterLevelY => OceanWaterLevelY - RemixSurfaceGroundDepth;
    public static int RemixOceanSeabedFloorY => OceanSeabedFloorY - RemixSurfaceGroundDepth;

    // Vanilla Hardmode V-strip (WorldGen.initializeHardMode/GERunner) compressed to this 3D macro map.
    public const int VSurfaceHalfWidth = 72;
    public const int VDepth = 150;
    public const int VStripHalfThickness = 2;
    public const int VStripHalfExtentZ = 4;

    public const int AetherRadiusXZ = 22;
    public const int AetherRadiusY = 12;
    public const int AetherSurfaceDepth = 92;

    public static int Seed { get; private set; }
    public static string Evil { get; private set; } = "Corruption";
    // Vanilla WorldGen.SecretSeed / SpecialSeedFeatures flags (partial support: only
    // the seed features needed by implemented item sources are modeled).
    public static bool DrunkWorld { get; private set; }
    public static bool GetGoodWorld { get; private set; }
    public static bool RemixWorld { get; private set; }
    public static bool Mechdusa => RemixWorld && GetGoodWorld;

    public static string NormalizeSecretSeedText(string? seedText)
    {
        if (string.IsNullOrWhiteSpace(seedText)) return string.Empty;
        var sb = new StringBuilder(seedText.Length);
        foreach (char raw in seedText)
        {
            char c = char.ToLowerInvariant(raw);
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Canonical vanilla special-seed text detection. Returns Drunk, For the Worthy
    /// (GetGood) and Remix flags; Get Fixed Boi enables GetGood+Remix (Mechdusa).
    /// </summary>
    public static (bool Drunk, bool GetGood, bool Remix) DetectSpecialSeedText(string? seedText, uint? numericSeed = null)
    {
        string norm = NormalizeSecretSeedText(seedText);
        bool drunk = norm is "05162020" or "drunk" || numericSeed == 5162020u;
        bool getGood = norm is "fortheworthy";
        bool remix = norm is "dontdigup" or "remix";
        if (norm is "getfixedboi" or "everything" or "zenith")
        {
            getGood = true;
            remix = true;
        }
        return (drunk, getGood, remix);
    }

    public static void SetSpecialSeedFlags(bool drunk, bool getGood, bool remix)
    {
        DrunkWorld = drunk;
        GetGoodWorld = getGood;
        RemixWorld = remix;
    }

    public static int AetherX { get; private set; }
    public static int AetherZ { get; private set; }
    public static int AetherCenterY { get; set; } = -42;
    public static bool VHallowRight { get; private set; }
    public static int VHallowSide => VHallowRight ? 1 : -1;
    public static int VEvilSide => -VHallowSide;
    public static bool HardmodeActive { get; set; }

    // Vanilla WorldGen.cs:9431-9455 per-world random pre-Hardmode ore tier rolls.
    public static bool HasTin { get; private set; }
    public static bool HasLead { get; private set; }
    public static bool HasTungsten { get; private set; }
    public static bool HasPlatinum { get; private set; }
    public static string Tier1Ore => HasTin ? "TinOre" : "CopperOre";
    public static string Tier2Ore => HasLead ? "LeadOre" : "IronOre";
    public static string Tier3Ore => HasTungsten ? "TungstenOre" : "SilverOre";
    public static string Tier4Ore => HasPlatinum ? "PlatinumOre" : "GoldOre";

    private static readonly (string Id, int X, int Z, int Radius)[] AnchorSites =
    [
        ("Dungeon", DungeonX, DungeonZ, 16),
        ("JungleTemple", TempleX, TempleZ, 16),
        ("Corruption", CorruptionX, CorruptionZ, 13),
        ("Crimson", CrimsonX, CrimsonZ, 15),
        ("SkyIsland", SkyIslandX, SkyIslandZ, 14),
        ("SkyIsland2", SkyIsland2X, SkyIsland2Z, 14),
        ("SkyIsland3", SkyIsland3X, SkyIsland3Z, 14),
        ("Pond", PondX, PondZ, 10),
        ("Spawn", 0, 0, 12),
        ("SkyLake", SkyLakeX, SkyLakeZ, 13),
        ("SkyLake2", SkyLake2X, SkyLake2Z, 13),
        ("LivingTree", LivingTreeX, LivingTreeZ, 10),
        ("Pyramid", PyramidX, PyramidZ, 14),
        ("SwordShrine", SwordShrineX, SwordShrineZ, 8),
        ("Mushroom", MushroomX, MushroomZ, 14),
        ("Beehive", HiveX, HiveZ, 12),
        ("MarbleCave", MarbleX, MarbleZ, 14),
        ("GraniteCave", GraniteX, GraniteZ, 14),
        ("SpiderCave", SpiderX, SpiderZ, 11),
    ];

    public static IReadOnlyList<(string Id, int X, int Z, int Radius)> FixedSites => AnchorSites;

    public static void Configure(int seed, string evil, bool drunkWorld = false,
        bool getGoodWorld = false, bool remixWorld = false)
    {
        Seed = seed;
        Evil = evil == "Crimson" ? "Crimson" : "Corruption";
        HardmodeActive = false;
        // Snapshot the worldgen layout at world load. Runtime seed-flag toggles used by
        // Mechdusa tests do not reshape an already-loaded world.
        RemixTerrainActive = remixWorld;
        SetSpecialSeedFlags(drunkWorld, getGoodWorld, remixWorld);
        VHallowRight = (HashSeed(seed, 0x56A1u) & 1u) == 0;

        // Vanilla 50/50 alt-ore rolls per tier (WorldGen.cs:9431-9455).
        HasTin = (HashSeed(seed, 0x0E01u) & 1u) != 0;
        HasLead = (HashSeed(seed, 0x0E02u) & 1u) != 0;
        HasTungsten = (HashSeed(seed, 0x0E03u) & 1u) != 0;
        HasPlatinum = (HashSeed(seed, 0x0E04u) & 1u) != 0;

        // Vanilla Aether placement: always on the Jungle side (-X) outer cavern near the Ocean.
        AetherX = -124;
        AetherZ = -108;
        for (int attempt = 0; attempt < 512; attempt++)
        {
            uint h = HashSeed(unchecked(seed + attempt * 7919), 0xA37E1u);
            int x = -142 + (int)(h % 35u);  // -142 .. -108 (Jungle-side outer cavern near West Ocean)
            int z = -126 + (int)((h >> 16) % 100u); // -126 .. -27 (Jungle hemisphere)
            if (Math.Abs(x) < 32 + AetherRadiusXZ + 3 && Math.Abs(z) < 32 + AetherRadiusXZ + 3) continue;
            bool clear = true;
            foreach (var site in AnchorSites)
            {
                if (site.Id.StartsWith("Sky", StringComparison.Ordinal)) continue;
                int dx = x - site.X, dz = z - site.Z;
                int min = site.Radius + AetherRadiusXZ + 4;
                if (dx * dx + dz * dz < min * min)
                {
                    clear = false;
                    break;
                }
            }
            if (!clear) continue;
            AetherX = x;
            AetherZ = z;
            break;
        }
    }

    public static uint HashSeed(int seed, uint salt)
    {
        unchecked
        {
            uint h = (uint)seed ^ (salt * 0x9e3779b1u);
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }
    }

    public static bool IsHardmodeArmCell(int x, int y, int z, int surfaceY, out string biome)
    {
        biome = string.Empty;
        if (!HardmodeActive) return false;
        if (z < SpawnZ - VStripHalfExtentZ || z > SpawnZ + VStripHalfExtentZ) return false;
        int depth = surfaceY - y;
        if (depth < 0 || depth > VDepth) return false;
        float arm = VSurfaceHalfWidth - depth * (float)VSurfaceHalfWidth / VDepth;
        if (Math.Abs(Math.Abs(x) - arm) > VStripHalfThickness) return false;
        int side = x >= 0 ? 1 : -1;
        biome = side == VHallowSide ? "Hallow" : Evil;
        return true;
    }

    public static string ConvertBlockId(string id, string biome, bool allowDirtToGrass = false)
    {
        if (biome == "Hallow")
        {
            return id switch
            {
                "Grass" or "CorruptGrass" or "CrimsonGrass" or "JungleGrass" => "HallowedGrass",
                "Dirt" when allowDirtToGrass => "HallowedGrass",
                "Stone" or "Ebonstone" or "Crimstone" or "FleshBlock" or "Mud" or "Snow" => "Pearlstone",
                "Ice" or "PurpleIceBlock" or "RedIceBlock" or "PinkIceBlock" => "PinkIceBlock",
                // WorldGen.Convert type 2: Sand->116 Pearlsand, HardenedSand->402,
                // Sandstone->403 HallowSandstone (converts opposing infections too).
                "Sand" or "Pearlsand" or "EbonsandBlock" or "CrimsandBlock" => "Pearlsand",
                "HardenedSand" or "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand" => "HallowHardenedSand",
                "Sandstone" or "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" => "HallowSandstone",
                // Hallow converts forest trees to Pearlwood trees.
                "Trunk" => "PearlwoodTrunk",
                _ => id,
            };
        }
        if (biome == "Corruption")
        {
            return id switch
            {
                "Grass" or "HallowedGrass" or "CrimsonGrass" or "JungleGrass" => "CorruptGrass",
                "Dirt" when allowDirtToGrass => "CorruptGrass",
                "Stone" or "Pearlstone" or "Crimstone" or "FleshBlock" or "Mud" or "Snow" => "Ebonstone",
                "Ice" or "PinkIceBlock" or "RedIceBlock" or "PurpleIceBlock" => "PurpleIceBlock",
                // WorldGen.Convert corruption: Sand->112 Ebonsand, HardenedSand->398,
                // Sandstone->400 CorruptSandstone.
                "Sand" or "Pearlsand" or "EbonsandBlock" or "CrimsandBlock" => "EbonsandBlock",
                "HardenedSand" or "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand" => "CorruptHardenedSand",
                "Sandstone" or "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" => "CorruptSandstone",
                _ => id,
            };
        }
        if (biome == "Crimson")
        {
            return id switch
            {
                "Grass" or "HallowedGrass" or "CorruptGrass" or "JungleGrass" => "CrimsonGrass",
                "Dirt" when allowDirtToGrass => "CrimsonGrass",
                "Stone" or "Pearlstone" or "Ebonstone" or "Mud" or "Snow" => "Crimstone",
                "Ice" or "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" => "RedIceBlock",
                // WorldGen.Convert type 4: Sand->234 Crimsand, HardenedSand->399,
                // Sandstone->401 CrimsonSandstone.
                "Sand" or "Pearlsand" or "EbonsandBlock" or "CrimsandBlock" => "CrimsandBlock",
                "HardenedSand" or "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand" => "CrimsonHardenedSand",
                "Sandstone" or "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" => "CrimsonSandstone",
                _ => id,
            };
        }
        return id;
    }

    public static int ConvertModel(int model, string biome, bool allowDirtToGrass = false)
    {
        if (model <= 0) return model;
        string id = Blocks.Id(model);
        string converted = ConvertBlockId(id, biome, allowDirtToGrass);
        if (converted == id) return model;
        int next = Blocks.Model(converted);
        return next > 0 ? next : model;
    }

    public static bool IsBiomeSource(string id, string biome) => biome switch
    {
        "Hallow" => id is "HallowedGrass" or "Pearlstone" or "Pearlsand" or "PinkIceBlock"
            or "HallowSandstone" or "HallowHardenedSand",
        "Corruption" => id is "CorruptGrass" or "Ebonstone" or "PurpleIceBlock"
            or "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand",
        "Crimson" => id is "CrimsonGrass" or "Crimstone" or "FleshBlock" or "RedIceBlock"
            or "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand",
        _ => false,
    };

    public static bool IsGrassSource(string id) =>
        id is "HallowedGrass" or "CorruptGrass" or "CrimsonGrass";

    public static bool IsSpreadCandidate(string id) => id is
        "Grass" or "Dirt" or "Stone" or "Sand" or "Sandstone" or "HardenedSand" or "Snow" or "Ice" or "Mud" or
        "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" or
        "Pearlstone" or "Pearlsand" or "HallowedGrass" or "HallowSandstone" or "HallowHardenedSand" or
        "Ebonstone" or "CorruptGrass" or "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand" or
        "Crimstone" or "FleshBlock" or "CrimsonGrass" or "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand";
}
