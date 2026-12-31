using System;
using System.Collections.Generic;
using System.Text;

namespace Terraria3D;

/// <summary>
/// Deterministic macro world plan and Hardmode conversion rules derived from Terraria 1.4.6.2:
/// fixed legacy-compatible structure anchors, a seed-selected Aether/Shimmer site,
/// the Hardmode V-strip (Hallow vs world evil) and biome spread conversion tables.
/// </summary>
public static class WorldPlan
{
    public const int BaseMacroHalfX = 180;
    public const int BaseMacroHalfZ = 150;
    public const int BaseUnderworldDepth = 456;

    // Vanilla 1.4.6.2 world sizes (4200x1200 / 6400x1800 / 8400x2400 -> 1.0 : 1.5 : 2.0)
    // mapped to compressed bounded 3D volumes centered on Medium = 1.0x baseline, plus
    // "Infinite" preserving the unbounded 3D streaming world with a 360x300 macro core.
    public static string WorldSize { get; private set; } = "Medium";
    public static bool IsBounded { get; private set; } = true;
    public static float HorizontalScale { get; private set; } = 1.0f;
    public static float VerticalScale { get; private set; } = 1.0f;

    public static int MacroHalfX { get; private set; } = BaseMacroHalfX;
    public static int MacroHalfZ { get; private set; } = BaseMacroHalfZ;
    public static int BoundHalfX { get; private set; } = 212;
    public static int BoundHalfZ { get; private set; } = 174;
    public static int SkyCeilingY { get; private set; } = 340;
    public static int MinWorldY { get; private set; } = -512;

    public static int MinWorldX => -BoundHalfX;
    public static int MaxWorldX => BoundHalfX;
    public static int MinWorldZ => -BoundHalfZ;
    public static int MaxWorldZ => BoundHalfZ;

    // Vanilla Conditions.PirateMap uses 380-tile left/right ocean strips of a 4200-tile
    // world. Scaled cleanly across Small (22) / Medium (33) / Large (44) / Infinite (33).
    public const int VanillaOceanMapWidthTiles = 4200;
    public const int VanillaOceanDropBandTiles = 380;
    public static int OceanBandWidthVoxels { get; private set; } = 33;
    public static int OceanStartX { get; private set; } = 147;
    public static int OceanWaterStartX { get; private set; } = 167;
    public const int OceanWaterLevelY = 44;
    public const int OceanSeabedFloorY = 20;

    /// <summary>
    /// Outer X limit of the core Region (0,0) coastal Ocean strait.
    /// Bounded worlds end at <see cref="BoundHalfX"/>; Infinite worlds cross the core
    /// Ocean strait (<see cref="OceanStartX"/>..<c>MacroHalfX + 84</c>) onto endless outer continents.
    /// </summary>
    public static int OceanOuterEndX => IsBounded ? BoundHalfX : MacroHalfX + 84;

    public static bool IsInOceanBandVoxelX(float voxelX)
    {
        float absX = MathF.Abs(voxelX);
        return IsBounded
            ? absX >= OceanStartX
            : absX >= OceanStartX && absX <= OceanOuterEndX + 12;
    }

    public static bool IsInOceanBeachStrip(int worldX, int worldZ)
    {
        int absX = Math.Abs(worldX);
        int outerLimit = IsBounded ? int.MaxValue : OceanOuterEndX + 14;
        return absX >= OceanStartX - 3 && absX <= outerLimit && Math.Abs(worldZ) <= MacroHalfZ + 18;
    }

    public static bool IsInOceanWaterStrip(int worldX, int worldZ)
    {
        int absX = Math.Abs(worldX);
        int outerLimit = IsBounded ? int.MaxValue : OceanOuterEndX + 2;
        return absX >= OceanWaterStartX - 1 && absX <= outerLimit && Math.Abs(worldZ) <= MacroHalfZ + 22;
    }

    public static bool IsWithinHorizontalBounds(int worldX, int worldZ) =>
        !IsBounded || (worldX >= -BoundHalfX && worldX <= BoundHalfX && worldZ >= -BoundHalfZ && worldZ <= BoundHalfZ);

    public static bool IsWithinWorldBounds(int worldX, int worldY, int worldZ) =>
        !IsBounded || (worldX >= -BoundHalfX && worldX <= BoundHalfX &&
            worldZ >= -BoundHalfZ && worldZ <= BoundHalfZ &&
            worldY >= MinWorldY && worldY <= SkyCeilingY);

    /// <summary>Chunk-aligned (16-voxel) AABB for Godot VoxelTerrain.Bounds on bounded worlds.</summary>
    public static Godot.Aabb GetVoxelTerrainBounds()
    {
        static int FloorChunk(int v) => (v >= 0 ? v / 16 : -((-v + 15) / 16)) * 16;
        static int CeilChunk(int v) => ((v >= 0 ? (v + 15) / 16 : -((-v) / 16)) + 1) * 16;
        int minX = FloorChunk(-BoundHalfX);
        int maxX = CeilChunk(BoundHalfX);
        int minY = FloorChunk(MinWorldY);
        int maxY = CeilChunk(SkyCeilingY);
        int minZ = FloorChunk(-BoundHalfZ);
        int maxZ = CeilChunk(BoundHalfZ);
        return new Godot.Aabb(
            new Godot.Vector3(minX, minY, minZ),
            new Godot.Vector3(maxX - minX, maxY - minY, maxZ - minZ));
    }

    // Vanilla WorldGen.NotTheBees dungeon-side branch (dungeonSide compare) skips the
    // ocean/coastal strip on the Dungeon side, preserving normal sand/stone/dirt and water.
    public const int NotTheBeesCoastMarginVoxels = 3;
    public static bool IsInNotTheBeesDungeonSideOceanCoast(int worldX) =>
        DungeonX >= 0
            ? worldX >= OceanStartX - NotTheBeesCoastMarginVoxels
            : worldX <= -(OceanStartX - NotTheBeesCoastMarginVoxels);
    public static bool IsInNotTheBeesOppositeOceanCoast(int worldX) =>
        DungeonX >= 0
            ? worldX <= -(OceanStartX - NotTheBeesCoastMarginVoxels)
            : worldX >= OceanStartX - NotTheBeesCoastMarginVoxels;

    // In bounded Small/Medium/Large worlds, vanilla generates only the selected Evil biome
    // unless DrunkWorld is enabled. Infinite worlds keep both Corruption and Crimson.
    public static bool DualEvilCoexists => !IsBounded || DrunkWorld;
    public static bool HasCorruption => DualEvilCoexists || Evil == "Corruption";
    public static bool HasCrimson => DualEvilCoexists || Evil == "Crimson";

    // Seed-driven vanilla world orientation:
    // DungeonSide (-1 West or +1 East) mirrors vanilla GenVars.dungeonSide:
    // Dungeon & Snow/Ice live on DungeonSide; Jungle, Temple, Beehive & Aether live on -DungeonSide.
    public static int DungeonSide { get; private set; } = 1;
    public static int NorthFlip { get; private set; } = 1;
    public static int SpawnBaseY { get; private set; } = 50;

    // Seed-driven macro biome sector centers (scaled with HorizontalScale and oriented by DungeonSide/NorthFlip).
    public static float JungleSectorX { get; private set; } = -86f;
    public static float JungleSectorZ { get; private set; } = -66f;
    public static float SnowSectorX { get; private set; } = 76f;
    public static float SnowSectorZ { get; private set; } = -72f;
    public static float DesertSectorX { get; private set; } = -74f;
    public static float DesertSectorZ { get; private set; } = 82f;

    // Size-scaled and seed-varied structure anchor coordinates.
    public static int DungeonX { get; private set; } = 118;
    public static int DungeonZ { get; private set; } = -26;
    public const int DrunkDungeonTopDepth = 28;
    public enum FinishDungeonPaintMode
    {
        Drunk,
        GetGood,
    }

    public readonly record struct DungeonPaintSample(int X, int Y, int Z, string BrickId);

    /// <summary>
    /// Terraria 1.4.6.2 WorldGen.genRand is a UnifiedRandom: a Knuth subtractive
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
    /// every depth (WorldGen.cs:15264-15285): |x| >= ceil(MacroHalfX * 5 / 7).</summary>
    public static int RemixOuterEvilStripMinAbsX { get; private set; } = 129;

    public static bool IsInRemixOuterEvilStrip(int worldX) =>
        Math.Abs(worldX) >= RemixOuterEvilStripMinAbsX;

    public static int TempleX { get; private set; } = -90;
    public static int TempleZ { get; private set; } = -70;
    public static int TempleTopDepth { get; private set; } = 72;
    public static int CorruptionX { get; private set; } = 140;
    public static int CorruptionZ { get; private set; } = 40;
    public static int CrimsonX { get; private set; } = -140;
    public static int CrimsonZ { get; private set; } = 40;
    public static int SkyIslandX { get; private set; } = 96;
    public static int SkyIslandZ { get; private set; } = -96;
    public static int SkyIsland2X { get; private set; } = -112;
    public static int SkyIsland2Z { get; private set; } = 92;
    public static int SkyIsland3X { get; private set; } = 108;
    public static int SkyIsland3Z { get; private set; } = 104;
    public static int PondX { get; private set; } = 18;
    public static int PondZ { get; private set; } = 14;
    public const int SpawnZ = 0;

    public static int SkyLakeX { get; private set; } = -104;
    public static int SkyLakeZ { get; private set; } = -24;
    public static int SkyLake2X { get; private set; } = 12;
    public static int SkyLake2Z { get; private set; } = 118;
    public static int LivingTreeX { get; private set; } = -42;
    public static int LivingTreeZ { get; private set; } = 18;
    public static int PyramidX { get; private set; } = -74;
    public static int PyramidZ { get; private set; } = 82;
    public static int SwordShrineX { get; private set; } = 64;
    public static int SwordShrineZ { get; private set; } = 34;
    public static int MushroomX { get; private set; } = 32;
    public static int MushroomZ { get; private set; } = 72;
    public static int HiveX { get; private set; } = -74;
    public static int HiveZ { get; private set; } = -40;
    public static int MarbleX { get; private set; } = 54;
    public static int MarbleZ { get; private set; } = -44;
    public static int GraniteX { get; private set; } = -54;
    public static int GraniteZ { get; private set; } = 62;
    public static int SpiderX { get; private set; } = 48;
    public static int SpiderZ { get; private set; } = 92;
    public static int HellFortX { get; private set; } = 18;
    public static int HellFortZ { get; private set; } = 0;
    public static int UnderworldBaseDepth { get; private set; } = BaseUnderworldDepth;
    public static int UnderworldHellHouseHalfX { get; private set; } = 110; // Vanilla AddHellHouses: central 50%, outer flanks are Ash Forest

    public readonly record struct ExtraSkySite(string Key, int X, int Z, string PrimaryLoot);
    private static readonly List<ExtraSkySite> _extraSkyIslands = new();
    private static readonly List<ExtraSkySite> _extraSkyLakes = new();
    public static IReadOnlyList<ExtraSkySite> ExtraSkyIslands => _extraSkyIslands;
    public static IReadOnlyList<ExtraSkySite> ExtraSkyLakes => _extraSkyLakes;
    public static int TotalSkyIslandCount => 3 + _extraSkyIslands.Count;
    public static int TotalSkyLakeCount => 2 + _extraSkyLakes.Count;

    // Vanilla Don't Dig Up / Remix vertical layers scaled with UnderworldBaseDepth.
    public static int RemixCeilingDepth { get; private set; } = 192;
    public static int RemixSurfaceGroundDepth { get; private set; } = 220;
    public static int RemixHeadroom => RemixSurfaceGroundDepth - RemixCeilingDepth; // 28 at Medium
    public static int RemixMushroomLowDepth { get; private set; } = 330;
    public static int RemixMushroomHighDepth { get; private set; } = 395;
    public static bool RemixTerrainActive { get; private set; }
    public static int RemixOceanWaterLevelY => OceanWaterLevelY - RemixSurfaceGroundDepth;
    public static int RemixOceanSeabedFloorY => OceanSeabedFloorY - RemixSurfaceGroundDepth;

    // Vanilla Hardmode V-strip (WorldGen.initializeHardMode/GERunner) scaled to active world size.
    public static int VSurfaceHalfWidth { get; private set; } = 72;
    public static int VDepth { get; private set; } = 150;
    public const int VStripHalfThickness = 2;
    public const int VStripHalfExtentZ = 4;

    public const int AetherRadiusXZ = 22;
    public const int AetherRadiusY = 12;
    public static int AetherSurfaceDepth { get; private set; } = 92;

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
    /// <summary>Vanilla GenVars/Main.infectedSeed: worldIsInfected secret seed ("purify this").</summary>
    public static bool InfectedSeed { get; private set; }
    /// <summary>Vanilla Main.dontStarveWorld: The Constant (Don't Starve) secret seed darkness damage.</summary>
    public static bool DontStarveWorld { get; private set; }
    /// <summary>Vanilla Main.vampireSeed: Vampirism secret seed ("what a horrible night to have a curse").</summary>
    public static bool VampireWorld { get; private set; }
    /// <summary>Vanilla SecretSeed.rainsForAYear ("bring a towel"): neverending rain world.</summary>
    public static bool RainsForAYearWorld { get; private set; }
    /// <summary>Vanilla Main.moreLightningSeed (SecretSeed.moreLightning "electric boogaloo").</summary>
    public static bool MoreLightningWorld { get; private set; }
    /// <summary>Vanilla Main.noLightningSeed (SecretSeed.noLightning "calm before the storm").</summary>
    public static bool NoLightningWorld { get; private set; }
    /// <summary>Vanilla Main.skyblockWorld (WorldSeedOption_Skyblock).</summary>
    public static bool SkyblockWorld { get; private set; }
    /// <summary>Vanilla WorldGen.Skyblock.lowTiles: Skyblock worlds with active tile density below 10%.</summary>
    public static bool SkyblockLowTiles { get; private set; }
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
        bool TenthAnniversary,
        bool Infected,
        bool DontStarve,
        bool Skyblock,
        bool Vampire = false,
        bool RainsForAYear = false,
        bool MoreLightning = false,
        bool NoLightning = false);

    /// <summary>
    /// Canonical vanilla special-seed text detection. Returns Drunk, For the Worthy
    /// (GetGood), Remix, Not the Bees, No Traps and Tenth Anniversary flags.
    /// Get Fixed Boi / Everything / Zenith enables all dependency options, including
    /// NoTraps and Anniversary; Mechdusa = GetGood + Remix.
    /// </summary>
    public static SpecialSeedFlags DetectSpecialSeedFlags(string? seedText, uint? numericSeed = null)
    {
        if (!string.IsNullOrWhiteSpace(seedText) && seedText.Contains('|'))
        {
            bool any = false;
            var combined = default(SpecialSeedFlags);
            foreach (string rawPart in seedText.Split('|'))
            {
                string part = rawPart.Trim();
                if (part.Length == 0) continue;
                uint? partNumeric = uint.TryParse(part, out uint parsed) ? parsed : null;
                var f = DetectSpecialSeedFlagsSingle(part, partNumeric ?? numericSeed);
                combined = new SpecialSeedFlags(
                    combined.Drunk || f.Drunk,
                    combined.GetGood || f.GetGood,
                    combined.Remix || f.Remix,
                    combined.NotTheBees || f.NotTheBees,
                    combined.NoTraps || f.NoTraps,
                    combined.TenthAnniversary || f.TenthAnniversary,
                    combined.Infected || f.Infected,
                    combined.DontStarve || f.DontStarve,
                    combined.Skyblock || f.Skyblock,
                    combined.Vampire || f.Vampire,
                    combined.RainsForAYear || f.RainsForAYear,
                    combined.MoreLightning || f.MoreLightning,
                    combined.NoLightning || f.NoLightning);
                any = true;
            }
            if (any) return combined;
        }
        return DetectSpecialSeedFlagsSingle(seedText, numericSeed);
    }

    private static SpecialSeedFlags DetectSpecialSeedFlagsSingle(string? seedText, uint? numericSeed)
    {
        string norm = NormalizeSecretSeedText(seedText);
        bool drunk = norm is "05162020" or "drunk" || numericSeed == 5162020u;
        bool getGood = norm is "fortheworthy";
        bool remix = norm is "dontdigup" or "remix";
        bool notTheBees = norm is "notthebees";
        bool noTraps = norm is "notraps";
        bool tenthAnniversary = norm is "celebrationmk10" ||
            numericSeed is 5162021u or 5162011u;
        bool infected = norm == "purifythis";
        // WorldSeedOption_DontStarve SpecialSeedNames: constant, theconstant, eye4aneye, eyeforaneye.
        bool dontStarve = norm is "constant" or "theconstant" or "eye4aneye" or "eyeforaneye";
        // WorldSeedOption_Skyblock SpecialSeedNames: skyblock (no numeric SpecialSeedValues).
        bool skyblock = norm == "skyblock";
        // Vanilla SecretSeed.vampirism plaintext normalized from "what a horrible night to have a curse".
        bool vampire = norm == "whatahorriblenighttohaveacurse";
        // Vanilla SecretSeed.rainsForAYear ("bring a towel"): DoRainsForAYear world flag.
        bool rainsForAYear = norm == "bringatowel";
        // Vanilla SecretSeed.moreLightning / noLightning secret seed phrases.
        bool moreLightning = norm == "electricboogaloo";
        bool noLightning = norm == "calmbeforethestorm";
        if (norm is "getfixedboi" or "everything" or "zenith")
        {
            getGood = true;
            remix = true;
            notTheBees = true;
            noTraps = true;
            tenthAnniversary = true;
            dontStarve = true;
        }
        return new SpecialSeedFlags(drunk, getGood, remix, notTheBees, noTraps, tenthAnniversary, infected,
            dontStarve, skyblock, vampire, rainsForAYear, moreLightning, noLightning);
    }

    /// <summary>Legacy 4-tuple view used by existing UI/test callers.</summary>
    public static (bool Drunk, bool GetGood, bool Remix, bool NotTheBees) DetectSpecialSeedText(
        string? seedText, uint? numericSeed = null)
    {
        var f = DetectSpecialSeedFlags(seedText, numericSeed);
        return (f.Drunk, f.GetGood, f.Remix, f.NotTheBees);
    }

    public static void SetSpecialSeedFlags(bool drunk, bool getGood, bool remix, bool notTheBees = false,
        bool noTraps = false, bool tenthAnniversary = false, bool infectedSeed = false, bool dontStarve = false,
        bool skyblock = false, bool vampire = false, bool rainsForAYear = false, bool moreLightning = false,
        bool noLightning = false)
    {
        DrunkWorld = drunk;
        GetGoodWorld = getGood;
        RemixWorld = remix;
        NotTheBeesWorld = notTheBees;
        NoTrapsWorld = noTraps;
        TenthAnniversaryWorld = tenthAnniversary;
        InfectedSeed = infectedSeed;
        DontStarveWorld = dontStarve;
        SetSkyblockWorld(skyblock);
        VampireWorld = vampire;
        RainsForAYearWorld = rainsForAYear;
        MoreLightningWorld = moreLightning;
        NoLightningWorld = noLightning;
    }

    public static void SetVampireWorld(bool enabled) => VampireWorld = enabled;
    public static void SetVampireWorldForTest(bool enabled) => VampireWorld = enabled;

    public static void SetRainsForAYearWorld(bool enabled) => RainsForAYearWorld = enabled;
    public static void SetRainsForAYearWorldForTest(bool enabled) => RainsForAYearWorld = enabled;

    public static void SetMoreLightningWorld(bool enabled) => MoreLightningWorld = enabled;
    public static void SetMoreLightningWorldForTest(bool enabled) => MoreLightningWorld = enabled;
    public static void SetNoLightningWorld(bool enabled) => NoLightningWorld = enabled;
    public static void SetNoLightningWorldForTest(bool enabled) => NoLightningWorld = enabled;

    public static void SetDontStarveWorldForTest(bool enabled) => DontStarveWorld = enabled;
    /// <summary>
    /// Set vanilla Main.skyblockWorld and WorldGen.Skyblock.lowTiles. Vanilla derives lowTiles from
    /// a world-wide active-tile scan (&lt;10% density in a Skyblock world); Terraria3D has no
    /// full-world tile scan, so a Skyblock world defaults to lowTiles = true.
    /// </summary>
    public static void SetSkyblockWorld(bool skyblockWorld, bool lowTiles = true)
    {
        SkyblockWorld = skyblockWorld;
        SkyblockLowTiles = skyblockWorld && lowTiles;
    }

    public static void SetSkyblockLowTilesForTest(bool lowTiles) =>
        SkyblockLowTiles = SkyblockWorld && lowTiles;
    public static void SetGetGoodWorldForTest(bool enabled) => GetGoodWorld = enabled;
    public static void SetBoundedForTest(bool bounded) => IsBounded = bounded;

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

    private static (string Id, int X, int Z, int Radius)[] _anchorSites = BuildAnchorSites();

    public static IReadOnlyList<(string Id, int X, int Z, int Radius)> FixedSites => _anchorSites;

    private static (string Id, int X, int Z, int Radius)[] BuildAnchorSites() =>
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

    public static string NormalizeWorldSize(string? worldSize) => worldSize switch
    {
        "Small" => "Small",
        "Large" => "Large",
        "Infinite" => "Infinite",
        _ => "Medium",
    };

    private static int ScaleX(int baseCoord) => (int)MathF.Round(baseCoord * HorizontalScale);
    private static int ScaleZ(int baseCoord) => (int)MathF.Round(baseCoord * HorizontalScale);
    private static int ScaleY(int baseDepth) => (int)MathF.Round(baseDepth * VerticalScale);

    private static void ApplyWorldSizeProfile(string? worldSize)
    {
        WorldSize = NormalizeWorldSize(worldSize);
        switch (WorldSize)
        {
            case "Small":
                IsBounded = true;
                HorizontalScale = 2f / 3f;
                VerticalScale = 2f / 3f;
                MacroHalfX = 120;
                MacroHalfZ = 100;
                BoundHalfX = 148;
                BoundHalfZ = 120;
                OceanBandWidthVoxels = 22;
                OceanStartX = 98;
                OceanWaterStartX = 111;
                UnderworldBaseDepth = 304;
                SkyCeilingY = 300;
                MinWorldY = -360;
                break;
            case "Large":
                IsBounded = true;
                HorizontalScale = 4f / 3f;
                VerticalScale = 4f / 3f;
                MacroHalfX = 240;
                MacroHalfZ = 200;
                BoundHalfX = 276;
                BoundHalfZ = 228;
                OceanBandWidthVoxels = 44;
                OceanStartX = 196;
                OceanWaterStartX = 222;
                UnderworldBaseDepth = 608;
                SkyCeilingY = 380;
                MinWorldY = -664;
                break;
            case "Infinite":
                IsBounded = false;
                HorizontalScale = 1.0f;
                VerticalScale = 1.0f;
                MacroHalfX = BaseMacroHalfX;
                MacroHalfZ = BaseMacroHalfZ;
                BoundHalfX = 212;
                BoundHalfZ = 174;
                OceanBandWidthVoxels = 33;
                OceanStartX = 147;
                OceanWaterStartX = 167;
                UnderworldBaseDepth = BaseUnderworldDepth;
                SkyCeilingY = 340;
                MinWorldY = -512;
                break;
            default: // "Medium"
                IsBounded = true;
                HorizontalScale = 1.0f;
                VerticalScale = 1.0f;
                MacroHalfX = BaseMacroHalfX;
                MacroHalfZ = BaseMacroHalfZ;
                BoundHalfX = 212;
                BoundHalfZ = 174;
                OceanBandWidthVoxels = 33;
                OceanStartX = 147;
                OceanWaterStartX = 167;
                UnderworldBaseDepth = BaseUnderworldDepth;
                SkyCeilingY = 340;
                MinWorldY = -512;
                break;
        }

        RemixOuterEvilStripMinAbsX = (int)MathF.Ceiling(MacroHalfX * 5f / 7f);
        RemixCeilingDepth = ScaleY(192);
        RemixSurfaceGroundDepth = ScaleY(220);
        RemixMushroomLowDepth = ScaleY(330);
        RemixMushroomHighDepth = ScaleY(395);

        DungeonX = ScaleX(118); DungeonZ = ScaleZ(-26);
        TempleX = ScaleX(-90); TempleZ = ScaleZ(-70);
        TempleTopDepth = Math.Max(48, ScaleY(72));
        CorruptionX = ScaleX(140); CorruptionZ = ScaleZ(40);
        CrimsonX = ScaleX(-140); CrimsonZ = ScaleZ(40);
        SkyIslandX = ScaleX(96); SkyIslandZ = ScaleZ(-96);
        SkyIsland2X = ScaleX(-112); SkyIsland2Z = ScaleZ(92);
        SkyIsland3X = ScaleX(108); SkyIsland3Z = ScaleZ(104);
        SkyLakeX = ScaleX(-104); SkyLakeZ = ScaleZ(-24);
        SkyLake2X = ScaleX(12); SkyLake2Z = ScaleZ(118);
        LivingTreeX = ScaleX(-42); LivingTreeZ = ScaleZ(18);
        PyramidX = ScaleX(-74); PyramidZ = ScaleZ(82);
        SwordShrineX = ScaleX(64); SwordShrineZ = ScaleZ(34);
        MushroomX = ScaleX(32); MushroomZ = ScaleZ(72);
        HiveX = ScaleX(-74); HiveZ = ScaleZ(-40);
        MarbleX = ScaleX(54); MarbleZ = ScaleZ(-44);
        GraniteX = ScaleX(-54); GraniteZ = ScaleZ(62);
        SpiderX = ScaleX(48); SpiderZ = ScaleZ(92);
        HellFortX = ScaleX(18); HellFortZ = 0;
        UnderworldHellHouseHalfX = ScaleX(110);
        VSurfaceHalfWidth = ScaleX(72);
        VDepth = ScaleY(150);
        AetherSurfaceDepth = Math.Max(60, ScaleY(92));

        _anchorSites = BuildAnchorSites();
    }

    private static int SeedJitter(int seed, uint salt, int maxAbs)
    {
        if (maxAbs <= 0) return 0;
        uint span = (uint)(maxAbs * 2 + 1);
        return (int)(HashSeed(seed, salt) % span) - maxAbs;
    }

    private static int ClampInlandX(int x, int margin = 16)
    {
        int limit = Math.Max(32, OceanStartX - margin);
        return Math.Clamp(x, -limit, limit);
    }

    private static int ClampMacroZ(int z, int margin = 18)
    {
        int limit = Math.Max(32, MacroHalfZ - margin);
        return Math.Clamp(z, -limit, limit);
    }

    public static void Configure(int seed, string evil, bool drunkWorld = false,
        bool getGoodWorld = false, bool remixWorld = false, bool notTheBeesWorld = false,
        bool noTrapsWorld = false, bool tenthAnniversaryWorld = false, string worldSize = "Medium",
        bool infectedWorld = false, bool dontStarveWorld = false, bool skyblockWorld = false)
    {
        ApplyWorldSizeProfile(worldSize);
        Seed = seed;
        Evil = evil == "Crimson" ? "Crimson" : "Corruption";
        HardmodeActive = false;
        // Snapshot the worldgen layout at world load. Runtime seed-flag toggles used by
        // Mechdusa tests do not reshape an already-loaded world.
        RemixTerrainActive = remixWorld;
        SetSpecialSeedFlags(drunkWorld, getGoodWorld, remixWorld, notTheBeesWorld,
            noTrapsWorld, tenthAnniversaryWorld, infectedWorld, dontStarveWorld, skyblockWorld);
        VHallowRight = (HashSeed(seed, 0x56A1u) & 1u) == 0;

        // Vanilla 50/50 alt-ore rolls per tier (WorldGen.cs:9431-9455).
        HasTin = (HashSeed(seed, 0x0E01u) & 1u) != 0;
        HasLead = (HashSeed(seed, 0x0E02u) & 1u) != 0;
        HasTungsten = (HashSeed(seed, 0x0E03u) & 1u) != 0;
        HasPlatinum = (HashSeed(seed, 0x0E04u) & 1u) != 0;

        // Vanilla GenVars.dungeonSide (-1 West or +1 East) + Z-hemisphere flip + natural spawn elevation.
        DungeonSide = (HashSeed(seed, 0xD051u) & 1u) == 0 ? 1 : -1;
        NorthFlip = (HashSeed(seed, 0x5E2Bu) & 1u) == 0 ? 1 : -1;
        SpawnBaseY = 46 + (int)(HashSeed(seed, 0x50A1u) % 9u);

        int ds = DungeonSide;
        int nf = NorthFlip;

        // Seed-oriented biome sector centers:
        // - Jungle (Temple/Hive/Aether) on -DungeonSide
        // - Snow/Ice (Dungeon) on +DungeonSide
        // - Desert (Pyramid/Antlion) on -DungeonSide opposite Z from Jungle
        JungleSectorX = ClampInlandX(-ds * ScaleX(86 + SeedJitter(seed, 0xB101u, 10)), 28);
        JungleSectorZ = ClampMacroZ(-nf * ScaleZ(66 + SeedJitter(seed, 0xB102u, 10)), 28);
        SnowSectorX = ClampInlandX(ds * ScaleX(76 + SeedJitter(seed, 0xB103u, 10)), 28);
        SnowSectorZ = ClampMacroZ(-nf * ScaleZ(72 + SeedJitter(seed, 0xB104u, 10)), 28);
        DesertSectorX = ClampInlandX(-ds * ScaleX(74 + SeedJitter(seed, 0xB105u, 10)), 28);
        DesertSectorZ = ClampMacroZ(nf * ScaleZ(82 + SeedJitter(seed, 0xB106u, 8)), 28);

        // Seed-oriented & jittered structure anchors, staying inside biome sectors and inland of oceans.
        DungeonX = ClampInlandX(ds * ScaleX(118 + SeedJitter(seed, 0xA001u, 8)), 16);
        DungeonZ = ClampMacroZ(-nf * ScaleZ(26 + SeedJitter(seed, 0xA002u, 12)), 24);
        TempleX = ClampInlandX((int)MathF.Round(JungleSectorX) - ds * ScaleX(4) + SeedJitter(seed, 0xA003u, 6), 24);
        TempleZ = ClampMacroZ((int)MathF.Round(JungleSectorZ) - nf * ScaleZ(4) + SeedJitter(seed, 0xA004u, 6), 24);
        HiveX = ClampInlandX((int)MathF.Round(JungleSectorX) + ds * ScaleX(12) + SeedJitter(seed, 0xA005u, 6), 24);
        HiveZ = ClampMacroZ((int)MathF.Round(JungleSectorZ) + nf * ScaleZ(22) + SeedJitter(seed, 0xA006u, 6), 24);
        PyramidX = ClampInlandX((int)MathF.Round(DesertSectorX) + SeedJitter(seed, 0xA007u, 6), 24);
        PyramidZ = ClampMacroZ((int)MathF.Round(DesertSectorZ) + SeedJitter(seed, 0xA008u, 6), 24);

        CorruptionX = ClampInlandX(ds * ScaleX(124 + SeedJitter(seed, 0xA009u, 8)), 12);
        CorruptionZ = ClampMacroZ(nf * ScaleZ(42 + SeedJitter(seed, 0xA00Au, 12)), 22);
        CrimsonX = ClampInlandX(-ds * ScaleX(124 + SeedJitter(seed, 0xA00Bu, 8)), 12);
        CrimsonZ = ClampMacroZ(nf * ScaleZ(38 + SeedJitter(seed, 0xA00Cu, 12)), 22);

        LivingTreeX = ClampInlandX(-ds * ScaleX(42 + SeedJitter(seed, 0xA00Du, 8)), 28);
        LivingTreeZ = ClampMacroZ(nf * ScaleZ(20 + SeedJitter(seed, 0xA00Eu, 8)), 28);
        SwordShrineX = ClampInlandX(ds * ScaleX(64 + SeedJitter(seed, 0xA00Fu, 10)), 24);
        SwordShrineZ = ClampMacroZ(nf * ScaleZ(34 + SeedJitter(seed, 0xA010u, 10)), 24);
        MushroomX = ClampInlandX(ds * ScaleX(34 + SeedJitter(seed, 0xA011u, 10)), 28);
        MushroomZ = ClampMacroZ(nf * ScaleZ(72 + SeedJitter(seed, 0xA012u, 10)), 24);
        MarbleX = ClampInlandX(ds * ScaleX(54 + SeedJitter(seed, 0xA013u, 8)), 28);
        MarbleZ = ClampMacroZ(-nf * ScaleZ(44 + SeedJitter(seed, 0xA014u, 8)), 28);
        GraniteX = ClampInlandX(-ds * ScaleX(54 + SeedJitter(seed, 0xA015u, 8)), 28);
        GraniteZ = ClampMacroZ(nf * ScaleZ(58 + SeedJitter(seed, 0xA016u, 8)), 28);
        SpiderX = ClampInlandX(ds * ScaleX(48 + SeedJitter(seed, 0xA017u, 10)), 28);
        SpiderZ = ClampMacroZ(nf * ScaleZ(92 + SeedJitter(seed, 0xA018u, 10)), 22);
        HellFortX = ClampInlandX(ds * Math.Max(20, ScaleX(24 + SeedJitter(seed, 0xA019u, 6))), 44);
        HellFortZ = SeedJitter(seed, 0xA01Au, 8);

        // Seed-placed Forest meadow pond near spawn (18..26 blocks away, never fixed at one spot).
        float pondAngle = (HashSeed(seed, 0xA01Bu) % 360u) * (MathF.PI / 180f);
        float pondDist = 18f + (HashSeed(seed, 0xA01Cu) % 9u);
        PondX = (int)MathF.Round(MathF.Cos(pondAngle) * pondDist);
        PondZ = (int)MathF.Round(MathF.Sin(pondAngle) * pondDist);

        // Seed-oriented primary Floating Islands & Sky Lakes (clear of spawn and oceans).
        SkyIslandX = ClampInlandX(ds * ScaleX(96 + SeedJitter(seed, 0xA01Du, 10)), 20);
        SkyIslandZ = ClampMacroZ(-nf * ScaleZ(96 + SeedJitter(seed, 0xA01Eu, 10)), 20);
        SkyIsland2X = ClampInlandX(-ds * ScaleX(108 + SeedJitter(seed, 0xA01Fu, 10)), 20);
        SkyIsland2Z = ClampMacroZ(nf * ScaleZ(92 + SeedJitter(seed, 0xA020u, 10)), 20);
        SkyIsland3X = ClampInlandX(ds * ScaleX(104 + SeedJitter(seed, 0xA021u, 10)), 20);
        SkyIsland3Z = ClampMacroZ(nf * ScaleZ(100 + SeedJitter(seed, 0xA022u, 10)), 20);
        SkyLakeX = ClampInlandX(-ds * ScaleX(100 + SeedJitter(seed, 0xA023u, 10)), 20);
        SkyLakeZ = ClampMacroZ(-nf * ScaleZ(24 + SeedJitter(seed, 0xA024u, 10)), 24);
        SkyLake2X = ClampInlandX(ds * ScaleX(14 + SeedJitter(seed, 0xA025u, 10)), 28);
        SkyLake2Z = ClampMacroZ(nf * ScaleZ(112 + SeedJitter(seed, 0xA026u, 8)), 20);

        _anchorSites = BuildAnchorSites();

        // Scale Floating Island & Sky Lake count by vanilla Small(3/2) / Medium(5/2) / Large(7/3).
        _extraSkyIslands.Clear();
        _extraSkyLakes.Clear();
        int extraIslands = WorldSize switch
        {
            "Medium" => 2,
            "Large" => 4,
            _ => 0,
        };
        int extraLakes = WorldSize == "Large" ? 1 : 0;
        string[] extraLootPool = ["Starfury", "ShinyRedBalloon", "LuckyHorseshoe", "CelestialMagnet"];
        int skyMinX = -(OceanStartX - 20), skyMaxX = OceanStartX - 20;
        int skyMinZ = -(MacroHalfZ - 20), skyMaxZ = MacroHalfZ - 20;
        var usedSky = new List<(int X, int Z)>
        {
            (0, 0),
            (SkyIslandX, SkyIslandZ),
            (SkyIsland2X, SkyIsland2Z),
            (SkyIsland3X, SkyIsland3Z),
            (SkyLakeX, SkyLakeZ),
            (SkyLake2X, SkyLake2Z),
        };
        for (int i = 0; i < extraIslands; i++)
        {
            int chosenX = ScaleX(i % 2 == 0 ? -96 : 64) * ds;
            int chosenZ = ScaleZ(i < 2 ? -108 : 56) * nf;
            for (int attempt = 0; attempt < 256; attempt++)
            {
                uint h = HashSeed(unchecked(seed + (i + 1) * 1301 + attempt * 3571), 0x5E1Du);
                int cx = skyMinX + (int)(h % (uint)Math.Max(1, skyMaxX - skyMinX + 1));
                int cz = skyMinZ + (int)((h >> 16) % (uint)Math.Max(1, skyMaxZ - skyMinZ + 1));
                if (cx * cx + cz * cz < 52 * 52) continue;
                bool ok = true;
                foreach (var (ux, uz) in usedSky)
                {
                    int dx = cx - ux, dz = cz - uz;
                    if (dx * dx + dz * dz < 42 * 42) { ok = false; break; }
                }
                if (!ok) continue;
                chosenX = cx;
                chosenZ = cz;
                break;
            }
            usedSky.Add((chosenX, chosenZ));
            _extraSkyIslands.Add(new ExtraSkySite(
                $"Skyware{4 + i}", chosenX, chosenZ, extraLootPool[i % extraLootPool.Length]));
        }
        for (int i = 0; i < extraLakes; i++)
        {
            int chosenX = ScaleX(118) * ds;
            int chosenZ = ScaleZ(16) * nf;
            for (int attempt = 0; attempt < 256; attempt++)
            {
                uint h = HashSeed(unchecked(seed + (i + 1) * 2903 + attempt * 4099), 0x5A4Eu);
                int cx = skyMinX + (int)(h % (uint)Math.Max(1, skyMaxX - skyMinX + 1));
                int cz = skyMinZ + (int)((h >> 16) % (uint)Math.Max(1, skyMaxZ - skyMinZ + 1));
                if (cx * cx + cz * cz < 52 * 52) continue;
                bool ok = true;
                foreach (var (ux, uz) in usedSky)
                {
                    int dx = cx - ux, dz = cz - uz;
                    if (dx * dx + dz * dz < 40 * 40) { ok = false; break; }
                }
                if (!ok) continue;
                chosenX = cx;
                chosenZ = cz;
                break;
            }
            usedSky.Add((chosenX, chosenZ));
            _extraSkyLakes.Add(new ExtraSkySite($"SkyLake{3 + i}", chosenX, chosenZ, string.Empty));
        }

        // Vanilla Aether placement: always on the Jungle side (-DungeonSide) outer cavern near Ocean.
        int jungleSide = -DungeonSide;
        int aetherOuterAbs = Math.Max(48, OceanStartX - 6);
        int aetherInnerAbs = Math.Max(32, ScaleX(108));
        if (aetherInnerAbs > aetherOuterAbs) aetherInnerAbs = aetherOuterAbs;
        int aetherSpanX = Math.Max(12, aetherOuterAbs - aetherInnerAbs + 1);
        int aetherMinZ = ScaleZ(-126);
        int aetherSpanZ = Math.Max(20, ScaleZ(-27) - aetherMinZ + 1);
        AetherX = jungleSide * ScaleX(124);
        AetherZ = -nf * ScaleZ(108);
        int spawnClear = Math.Max(24, ScaleX(32)) + AetherRadiusXZ + 3;
        for (int attempt = 0; attempt < 512; attempt++)
        {
            uint h = HashSeed(unchecked(seed + attempt * 7919), 0xA37E1u);
            int xMag = aetherInnerAbs + (int)(h % (uint)aetherSpanX);
            int x = jungleSide * xMag;
            int z = nf * (aetherMinZ + (int)((h >> 16) % (uint)aetherSpanZ));
            if (Math.Abs(x) < spawnClear && Math.Abs(z) < spawnClear) continue;
            bool clear = true;
            foreach (var site in _anchorSites)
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
        world.WorldSiteRegistry.Reset();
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
