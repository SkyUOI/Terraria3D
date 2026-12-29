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

    // Vanilla WorldGen.NotTheBees dungeon-side branch (dungeonSide compare) skips the
    // ocean/coastal strip on the Dungeon side, preserving normal sand/stone/dirt and water.
    // The project's Dungeon is at DungeonX (East), so that is the preserved ocean; the
    // opposite (West) ocean is converted to Honey outside the central water band.
    public const int NotTheBeesCoastMarginVoxels = 3;
    public static bool IsInNotTheBeesDungeonSideOceanCoast(int worldX) =>
        DungeonX >= 0
            ? worldX >= OceanStartX - NotTheBeesCoastMarginVoxels
            : worldX <= -(OceanStartX - NotTheBeesCoastMarginVoxels);
    public static bool IsInNotTheBeesOppositeOceanCoast(int worldX) =>
        DungeonX >= 0
            ? worldX <= -(OceanStartX - NotTheBeesCoastMarginVoxels)
            : worldX >= OceanStartX - NotTheBeesCoastMarginVoxels;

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
    public enum FinishDungeonPaintMode
    {
        Drunk,
        GetGood,
    }

    public readonly record struct DungeonPaintSample(int X, int Y, int Z, string BrickId);

    /// <summary>
    /// Terraria 1.4.8.5 WorldGen.genRand is a UnifiedRandom: a Knuth subtractive
    /// generator (the same algorithm as System.Random) seeded from the world seed.
    /// Reimplemented locally so Finish* paint color draws use vanilla Next(min,max)
    /// sampling semantics without a runtime reference to vanilla-source.
    /// </summary>
    internal sealed class FinishDungeonPaintRng
    {
        private const int MBIG = int.MaxValue;
        private const int MSEED = 161803398;
        private readonly int[] _seedArray = new int[56];
        private uint _inext;

        public FinishDungeonPaintRng(int seed)
        {
            for (int i = 0; i < _seedArray.Length; i++) _seedArray[i] = 0;
            int num = seed == int.MinValue ? int.MaxValue : Math.Abs(seed);
            int num2 = MSEED - num;
            _seedArray[55] = num2;
            int num3 = 1;
            for (int j = 1; j < 55; j++)
            {
                int num4 = 21 * j % 55;
                _seedArray[num4] = num3;
                num3 = num2 - num3;
                if (num3 < 0) num3 += MBIG;
                num2 = _seedArray[num4];
            }
            for (int k = 1; k < 5; k++)
            {
                for (int l = 1; l < 56; l++)
                {
                    _seedArray[l] -= _seedArray[1 + (l + 30) % 55];
                    if (_seedArray[l] < 0) _seedArray[l] += MBIG;
                }
            }
            _inext = 0;
        }

        private int InternalSample()
        {
            uint num = _inext + 1;
            if (num > 55) num = 1;
            uint num2 = num + 21;
            if (num2 > 55) num2 -= 55;
            int num3 = _seedArray[num] - _seedArray[num2];
            if (num3 == MBIG) num3--;
            num3 = _seedArray[num] = num3 + ((num3 >> 31) & 0x7FFFFFFF);
            _inext = num;
            return num3;
        }

        private double Sample() => InternalSample() * 4.656612875245797E-10;

        public int NextRange(int minInclusive, int maxInclusive) =>
            minInclusive + (int)(Sample() * (maxInclusive - minInclusive + 1));
    }

    /// <summary>
    /// Vanilla WorldGen.FinishDrunkGen / FinishGetGoodWorld scans active dungeon tiles
    /// (Main.tileDungeon: Blue 41, Green 43, Pink 44) and picks one paint color 13..24.
    /// Each encountered brick re-rolls the color according to its style:
    /// Pink -> 13..14 or (1/2) 23..24; Green -> 15..18; Blue -> 19..22.
    /// FinishGetGoodWorld stops after the first scanned column containing dungeon bricks,
    /// while FinishDrunkGen scans all columns. Compressed 3D mapping: x ascending, then
    /// vertical top-to-bottom (Y descending), then z ascending. Vanilla genRand state
    /// after full 2D worldgen cannot be replayed in this compressed 3D world, so a
    /// UnifiedRandom clone seeded from the world seed + mode salt drives the draws.
    /// </summary>
    public static (int Color, string FinalStyle, int ScannedBricks) ComputeFinishDungeonPaintColor(
        IEnumerable<DungeonPaintSample> samples, FinishDungeonPaintMode mode, int seed, uint salt)
    {
        var bricks = new List<DungeonPaintSample>();
        foreach (var sample in samples)
        {
            if (sample.BrickId is "BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick")
                bricks.Add(sample);
        }
        bricks.Sort(static (a, b) =>
        {
            int c = a.X.CompareTo(b.X);
            if (c != 0) return c;
            c = b.Y.CompareTo(a.Y);
            if (c != 0) return c;
            return a.Z.CompareTo(b.Z);
        });

        var rng = new FinishDungeonPaintRng(unchecked((int)HashSeed(seed, salt)));
        int color = rng.NextRange(13, 24);
        string finalStyle = string.Empty;
        int scanned = 0;
        int currentX = 0;
        bool hasColumn = false;
        for (int i = 0; i < bricks.Count; i++)
        {
            var brick = bricks[i];
            if (mode == FinishDungeonPaintMode.GetGood && hasColumn && brick.X != currentX) break;
            currentX = brick.X;
            hasColumn = true;
            switch (brick.BrickId)
            {
                case "PinkDungeonBrick":
                    color = rng.NextRange(13, 14);
                    if (rng.NextRange(0, 1) == 0)
                        color = rng.NextRange(23, 24);
                    break;
                case "GreenDungeonBrick":
                    color = rng.NextRange(15, 18);
                    break;
                case "BlueDungeonBrick":
                    color = rng.NextRange(19, 22);
                    break;
            }
            finalStyle = brick.BrickId;
            scanned++;
        }
        return (color, finalStyle, scanned);
    }

    /// <summary>Vanilla FinishDrunkGen paints LihzahrdBrick (TileID 226) with color 16.</summary>
    public const int DrunkTemplePaintColor = 16;
    /// <summary>Vanilla FinishGetGoodWorld paints LihzahrdBrick (TileID 226) color 17.</summary>
    public const int GetGoodTemplePaintColor = 17;
    /// <summary>Vanilla FinishRemixWorld paints dungeon/cracked bricks and Lihzahrd temple
    /// bricks DeepPurple (22) on Corruption worlds and DeepRed (13) on Crimson worlds.</summary>
    public const int RemixFinishCorruptionPaintColor = 22;
    public const int RemixFinishCrimsonPaintColor = 13;
    public const int NotTheBeesDungeonPaintColor = 14;
    public const int StructureBlackWallPaintColor = 25;

    /// <summary>Vanilla WorldGen setup rolls GenVars.crimsonLeft from genRand.Next(2);
    /// deterministic compressed equivalent from the world seed.</summary>
    public static bool RemixCrimsonLeftFor(int seed) => (HashSeed(seed, 0xC41Fu) & 1u) != 0;

    /// <summary>FinishRemixWorld splits Drunk+Remix dungeon/temple paint and sky cloud
    /// conversion by world X half: (crimsonLeft &amp;&amp; k &lt; maxTilesX/2) ||
    /// (!crimsonLeft &amp;&amp; k &gt; maxTilesX/2). Compressed macro world x=0 is the center
    /// column (left x&lt;0, right x&gt;0). Non-Drunk Remix worlds use WorldPlan.Evil.</summary>
    public static bool IsRemixFinishCrimsonSide(int worldX, string evil, bool drunk, int seed)
    {
        if (drunk)
        {
            bool crimsonLeft = RemixCrimsonLeftFor(seed);
            return crimsonLeft ? worldX < 0 : worldX > 0;
        }
        return evil == "Crimson";
    }

    public static int RemixFinishPaintColorForX(int worldX, string evil, bool drunk, int seed) =>
        IsRemixFinishCrimsonSide(worldX, evil, drunk, seed)
            ? RemixFinishCrimsonPaintColor
            : RemixFinishCorruptionPaintColor;

    public static string RemixEvilCloudBlockIdForX(int worldX, string evil, bool drunk, int seed) =>
        IsRemixFinishCrimsonSide(worldX, evil, drunk, seed)
            ? "FleshBlock"
            : "LesionBlock";

    /// <summary>Vanilla FinishRemixWorld converts background walls CloudWall (WallID 73)
    /// and DiscWall (WallID 82) to FleshBlockWall (77) on Crimson worlds or
    /// LesionBlockWall (233) on Corruption worlds; Drunk+Remix splits by world X half.</summary>
    public const string RemixFinishCrimsonWallId = "FleshBlockWall";
    public const string RemixFinishCorruptionWallId = "LesionBlockWall";

    public static string RemixFinishWallIdForX(int worldX, string evil, bool drunk, int seed) =>
        IsRemixFinishCrimsonSide(worldX, evil, drunk, seed)
            ? RemixFinishCrimsonWallId
            : RemixFinishCorruptionWallId;
    /// <summary>Vanilla WorldGen.FinishRemixWorld / SpreadingGrass remix pass converts
    /// active terrain above Main.worldSurface (global deepest surface + 25 tiles) across
    /// the whole map. Compressed 3D mapping: world Y grows upward, so cells above the
    /// horizontal line OceanSeabedFloorY - 14 are converted. OceanSeabedFloorY (20) is the
    /// lowest generated surface height; the vanilla 25-tile worldSurface buffer scales with
    /// the compressed inverted roof ratio (~192/350 ≈ 0.55) to 14 voxel blocks, giving
    /// line Y=6. Below the line, the vanilla surface conversion has no active base cells
    /// in the Remix overhead except sky islands, which are converted by their own pass.</summary>
    public const int RemixWorldSurfaceBuffer = 14;
    public static int RemixFinishWorldSurfaceLineY => OceanSeabedFloorY - RemixWorldSurfaceBuffer;

    /// <summary>SpreadingGrass remix pass also converts the outer maxTilesX/7 strips at
    /// every depth (WorldGen.cs:15264-15285). The 4200-tile reference maxTilesX/7 = 600
    /// maps to the compressed 360-wide macro world as |x| >= ceil(180 * 5 / 7) = 129.</summary>
    public const int RemixOuterEvilStripMinAbsX = 129;

    public static bool IsInRemixOuterEvilStrip(int worldX) =>
        Math.Abs(worldX) >= RemixOuterEvilStripMinAbsX;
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
    /// <summary>Vanilla Main.notTheBeesWorld (WorldSeedOption_NotTheBees).</summary>
    public static bool NotTheBeesWorld { get; private set; }
    /// <summary>Vanilla Main.noTrapsWorld (WorldSeedOption_NoTraps).</summary>
    public static bool NoTrapsWorld { get; private set; }
    /// <summary>Vanilla Main.tenthAnniversaryWorld (WorldSeedOption_Anniversary).</summary>
    public static bool TenthAnniversaryWorld { get; private set; }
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

    public readonly record struct SpecialSeedFlags(
        bool Drunk,
        bool GetGood,
        bool Remix,
        bool NotTheBees,
        bool NoTraps,
        bool TenthAnniversary);

    /// <summary>
    /// Canonical vanilla special-seed text detection. Returns Drunk, For the Worthy
    /// (GetGood), Remix, Not the Bees, No Traps and Tenth Anniversary flags.
    /// Get Fixed Boi / Everything / Zenith enables all dependency options, including
    /// NoTraps and Anniversary; Mechdusa = GetGood + Remix.
    /// </summary>
    public static SpecialSeedFlags DetectSpecialSeedFlags(string? seedText, uint? numericSeed = null)
    {
        string norm = NormalizeSecretSeedText(seedText);
        bool drunk = norm is "05162020" or "drunk" || numericSeed == 5162020u;
        bool getGood = norm is "fortheworthy";
        bool remix = norm is "dontdigup" or "remix";
        bool notTheBees = norm is "notthebees";
        bool noTraps = norm is "notraps";
        bool tenthAnniversary = norm is "celebrationmk10" ||
            numericSeed is 5162021u or 5162011u;
        if (norm is "getfixedboi" or "everything" or "zenith")
        {
            getGood = true;
            remix = true;
            notTheBees = true;
            noTraps = true;
            tenthAnniversary = true;
        }
        return new SpecialSeedFlags(drunk, getGood, remix, notTheBees, noTraps, tenthAnniversary);
    }

    /// <summary>Legacy 4-tuple view used by existing UI/test callers.</summary>
    public static (bool Drunk, bool GetGood, bool Remix, bool NotTheBees) DetectSpecialSeedText(
        string? seedText, uint? numericSeed = null)
    {
        var f = DetectSpecialSeedFlags(seedText, numericSeed);
        return (f.Drunk, f.GetGood, f.Remix, f.NotTheBees);
    }

    public static void SetSpecialSeedFlags(bool drunk, bool getGood, bool remix, bool notTheBees = false,
        bool noTraps = false, bool tenthAnniversary = false)
    {
        DrunkWorld = drunk;
        GetGoodWorld = getGood;
        RemixWorld = remix;
        NotTheBeesWorld = notTheBees;
        NoTrapsWorld = noTraps;
        TenthAnniversaryWorld = tenthAnniversary;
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
        bool getGoodWorld = false, bool remixWorld = false, bool notTheBeesWorld = false,
        bool noTrapsWorld = false, bool tenthAnniversaryWorld = false)
    {
        Seed = seed;
        Evil = evil == "Crimson" ? "Crimson" : "Corruption";
        HardmodeActive = false;
        // Snapshot the worldgen layout at world load. Runtime seed-flag toggles used by
        // Mechdusa tests do not reshape an already-loaded world.
        RemixTerrainActive = remixWorld;
        SetSpecialSeedFlags(drunkWorld, getGoodWorld, remixWorld, notTheBeesWorld,
            noTrapsWorld, tenthAnniversaryWorld);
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
                "GolfGrass" => "GolfGrassHallowed",
                "Grass" or "CorruptGrass" or "CrimsonGrass" or
                    "JungleGrass" => "HallowedGrass",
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
                "Grass" or "HallowedGrass" or "CrimsonGrass" or
                    "GolfGrass" or "GolfGrassHallowed" => "CorruptGrass",
                "JungleGrass" or "CrimsonJungleGrass" => "CorruptJungleGrass",
                "JungleThorns" or "CrimsonThorns" or "PlanteraThorns" => "CorruptThorns",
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
                "Grass" or "HallowedGrass" or "CorruptGrass" or
                    "GolfGrass" or "GolfGrassHallowed" => "CrimsonGrass",
                "JungleGrass" or "CorruptJungleGrass" => "CrimsonJungleGrass",
                "JungleThorns" or "CorruptThorns" or "PlanteraThorns" => "CrimsonThorns",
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
        "Hallow" => id is "HallowedGrass" or "GolfGrassHallowed" or "Pearlstone" or "Pearlsand" or "PinkIceBlock"
            or "HallowSandstone" or "HallowHardenedSand",
        "Corruption" => id is "CorruptGrass" or "CorruptJungleGrass" or "Ebonstone" or "PurpleIceBlock"
            or "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand",
        "Crimson" => id is "CrimsonGrass" or "CrimsonJungleGrass" or "Crimstone" or "FleshBlock" or "RedIceBlock"
            or "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand",
        _ => false,
    };

    public static bool IsGrassSource(string id) =>
        id is "HallowedGrass" or "CorruptGrass" or "CrimsonGrass" or
            "GolfGrass" or "GolfGrassHallowed" or "CorruptJungleGrass" or "CrimsonJungleGrass";

    public static bool IsSpreadCandidate(string id) => id is
        "Grass" or "GolfGrass" or "GolfGrassHallowed" or
        "Dirt" or "Stone" or "Sand" or "Sandstone" or "HardenedSand" or "Snow" or "Ice" or "Mud" or
        "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" or
        "Pearlstone" or "Pearlsand" or "HallowedGrass" or "HallowSandstone" or "HallowHardenedSand" or
        "Ebonstone" or "CorruptGrass" or "CorruptJungleGrass" or "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand" or
        "Crimstone" or "FleshBlock" or "CrimsonGrass" or "CrimsonJungleGrass" or "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand" or
        "JungleThorns" or "PlanteraThorns";
}
