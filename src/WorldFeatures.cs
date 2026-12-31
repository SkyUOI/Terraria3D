using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>Features are sampled in world space, independent of worker and chunk order.</summary>
internal static partial class WorldFeatures
{
    private static uint _seed;
    private static readonly FastNoiseLite Caverns = new() { Frequency = 0.036f, FractalOctaves = 2 };
    private static readonly FastNoiseLite TunnelA = new() { Frequency = 0.022f, FractalOctaves = 2 };
    private static readonly FastNoiseLite TunnelB = new() { Frequency = 0.024f, FractalOctaves = 2 };
    private static readonly FastNoiseLite RockLayerNoise = new() { Frequency = 0.015f, FractalOctaves = 2 };
    private static readonly FastNoiseLite PocketNoise = new() { Frequency = 0.048f, FractalOctaves = 2 };
    private static readonly FastNoiseLite SurfaceCaveNoise = new() { Frequency = 0.019f, FractalOctaves = 2 };
    private static readonly FastNoiseLite UnderworldCeilingNoise = new() { Frequency = 0.026f, FractalOctaves = 2 };
    private static readonly FastNoiseLite UnderworldFloorNoise = new() { Frequency = 0.020f, FractalOctaves = 3 };

    public static int SkyIslandCenterX => WorldPlan.SkyIslandX;
    public static int SkyIslandCenterZ => WorldPlan.SkyIslandZ;
    public static int SkyIslandTopY { get; private set; } = 240;
    public static int SkyIsland2TopY { get; private set; } = 248;
    public static int SkyIsland3TopY { get; private set; } = 244;
    private static int[] _extraSkyIslandTopYs = Array.Empty<int>();
    private static int[] _extraSkyLakeTopYs = Array.Empty<int>();
    public static IReadOnlyList<int> ExtraSkyIslandTopYs => _extraSkyIslandTopYs;
    public static IReadOnlyList<int> ExtraSkyLakeTopYs => _extraSkyLakeTopYs;

    public static int SkyLakeCenterX => WorldPlan.SkyLakeX;
    public static int SkyLakeCenterZ => WorldPlan.SkyLakeZ;
    public static int SkyLakeTopY { get; private set; } = 245;
    public static int SkyLake2TopY { get; private set; } = 250;

    public static int LivingTreeCenterX => WorldPlan.LivingTreeX;
    public static int LivingTreeCenterZ => WorldPlan.LivingTreeZ;
    public static int LivingTreeSurfaceY { get; private set; } = 50;

    public static int PyramidCenterX => WorldPlan.PyramidX;
    public static int PyramidCenterZ => WorldPlan.PyramidZ;
    public static int PyramidSurfaceY { get; private set; } = 48;

    public static int SwordShrineCenterX => WorldPlan.SwordShrineX;
    public static int SwordShrineCenterZ => WorldPlan.SwordShrineZ;
    public static int SwordShrineSurfaceY { get; private set; } = 52;

    public static int MushroomCenterX => WorldPlan.MushroomX;
    public static int MushroomCenterZ => WorldPlan.MushroomZ;
    public static int MushroomCenterY { get; private set; } = -46;

    public static int PondCenterX => WorldPlan.PondX;
    public static int PondCenterZ => WorldPlan.PondZ;
    public const int PondHalfX = 3; // interior cells 11..17 (7 blocks)
    public const int PondHalfZ = 2; // interior cells 10..14 (5 blocks)
    public static int PondTopY { get; private set; } = 50;

    public static int DungeonCenterX => WorldPlan.DungeonX;
    public static int DungeonCenterZ => WorldPlan.DungeonZ;
    public static int TempleCenterX => WorldPlan.TempleX;
    public static int TempleCenterZ => WorldPlan.TempleZ;
    public static int CorruptionCenterX => WorldPlan.CorruptionX;
    public static int CorruptionCenterZ => WorldPlan.CorruptionZ;
    public static int CrimsonCenterX => WorldPlan.CrimsonX;
    public static int CrimsonCenterZ => WorldPlan.CrimsonZ;

    // Vanilla Aether/Shimmer cavern: Pearlstone shell and floor around a recessed Shimmer pool.
    public const int AetherPoolHalfXZ = 10;
    public const int AetherPoolDepth = 4;
    public static int AetherCenterX => WorldPlan.AetherX;
    public static int AetherCenterZ => WorldPlan.AetherZ;
    public static int AetherFloorY { get; private set; } = -48;

    public static int HiveCenterX => WorldPlan.HiveX;
    public static int HiveCenterZ => WorldPlan.HiveZ;
    public static int MarbleCenterX => WorldPlan.MarbleX;
    public static int MarbleCenterZ => WorldPlan.MarbleZ;
    public static int GraniteCenterX => WorldPlan.GraniteX;
    public static int GraniteCenterZ => WorldPlan.GraniteZ;
    public static int SpiderCenterX => WorldPlan.SpiderX;
    public static int SpiderCenterZ => WorldPlan.SpiderZ;
    public static int HellFortCenterX => WorldPlan.HellFortX;
    public static int HellFortCenterZ => WorldPlan.HellFortZ;

    public static int DungeonSurfaceY { get; private set; } = 55;
    /// <summary>Floor Y of the Dungeon entrance hall. Drunk worlds bury the whole
    /// Dungeon by WorldPlan.DrunkDungeonTopDepth (vanilla worldSurface+70 tiles).</summary>
    public static int DungeonTopY { get; private set; } = 55;
    /// <summary>Subterranean roof Y of the Jungle Temple buried inside Underground Jungle.</summary>
    public static int TempleTopY { get; private set; } = -20;
    public static int TempleSurfaceY { get; private set; } = 55;
    public static int CorruptionSurfaceY { get; private set; } = 55;
    public static int CrimsonSurfaceY { get; private set; } = 55;
    public static int HiveCenterY { get; private set; } = -28;
    public static int MarbleCenterY { get; private set; } = -42;
    public static int GraniteCenterY { get; private set; } = -54;
    public static int SpiderCenterY { get; private set; } = -38;
    public static int HellFortFloorY { get; private set; } = -406;
    /// <summary>Top solid Ash floor cell of the compressed Remix Underworld starting mound.</summary>
    public static int RemixSpawnFloorY { get; private set; } = -406;
    public const int RemixMoundHalfX = 11;
    public const int RemixMoundHalfZ = 10;

    // Vanilla WorldGen.FinishRemixWorld central Underworld clearing loop
    // (WorldGen.cs:22043-22091): x from 38% to 62% of the 4200-tile reference width
    // plus the +15 tile right skirt maps to voxel X -43..44; y maxTilesY-200 .. -125
    // maps to the compressed Underworld vault down through spawnFloorY-18 (covering
    // the spawnY-15..+10 dry window and vanilla's below-mound skirt). Tile 58
    // Hellstone becomes Ash (57); Obsidian (56), CrispyHoneyBlock (230) and
    // ShimmerBlock (659) are killed; liquids in the band are drained.
    public const int RemixCentralClearMinX = -43;
    public const int RemixCentralClearMaxX = 44;
    public const int RemixCentralClearBottomBelowSpawn = 18;

    public static bool IsInRemixCentralClearedCell(int worldX, int worldY, int worldZ)
    {
        if (!WorldPlan.RemixTerrainActive) return false;
        if (worldX < RemixCentralClearMinX || worldX > RemixCentralClearMaxX) return false;
        if (worldY < RemixSpawnFloorY - RemixCentralClearBottomBelowSpawn) return false;
        int depth = BiomeDetector.GetSurfaceHeight(worldX, worldZ) - worldY;
        return depth >= WorldPlan.RemixMushroomHighDepth;
    }

    /// <summary>Playable surface elevation: normal world surface, or the relocated Don't Dig Up
    /// surface cavern ground.</summary>
    public static int GetPlayableSurfaceY(int x, int z) => BiomeDetector.GetPlayableSurfaceHeight(x, z);

    /// <summary>Ground height for player respawn: normal/remix surface band in normal worlds,
    /// compressed Underworld starting mound in Remix worlds.</summary>
    public static int GetSpawnGroundHeight(int x, int z) =>
        WorldPlan.RemixTerrainActive ? RemixSpawnFloorY : GetPlayableSurfaceY(x, z);

    // Cached ushort block models populated on main thread in Seed() for fast thread-safe worker generation.
    private static ushort _dirt, _stone, _wood, _clay, _silt, _slush, _hardenedSand, _mud, _mushroomGrass;
    private static ushort _ash, _ashGrass, _obsidian, _hellstoneOre, _lifeCrystal, _lifeCrystalPart;
    private static readonly ushort[] _ashPlantFrames = new ushort[BlockPalette.AshPlantFrameCount];
    private static ushort _crispyHoneyBlock, _shimmerBlock;
    private static ushort _jungleGrass, _hiveBlock, _honeyBlock, _sandModel, _sandstoneModel;
    private static ushort _corruptGrass, _crimsonGrass, _hellstoneBrick;
    private static ushort _corruptJungleGrass, _crimsonJungleGrass;
    private static readonly ushort[] _mossModels = new ushort[11];
    private static readonly ushort[] _mossBrickModels = new ushort[11];
    private static readonly ushort[] _longMossModels = new ushort[11 * 6 * 3];
    private static readonly ushort[] _herbModels = new ushort[HerbRules.StyleCount * HerbRules.StageCount];
    private static readonly System.Collections.Generic.Dictionary<ushort, int> _herbSupportStyle = new();
    private static int _primaryMossColor0, _primaryMossColor1, _primaryMossColor2;
    private static int _neonMossStyle;
    private static ushort _vines, _jungleVines;
    private static readonly System.Collections.Generic.Dictionary<ushort, byte> _notTheBeesMap = new();
    private static ushort _tier1Ore, _tier2Ore, _tier3Ore, _tier4Ore, _demoniteOre, _crimtaneOre;
    private static ushort _amethyst, _topaz, _sapphire, _emerald, _ruby, _diamond, _amber;
    private static readonly System.Collections.Generic.Dictionary<ushort, ushort> _remixEvilCorruption = new();
    private static readonly System.Collections.Generic.Dictionary<ushort, ushort> _remixEvilCrimson = new();

    public static void Seed(int seed)
    {
        _seed = (uint)seed;
        Caverns.Seed = seed ^ 0x6c91;
        TunnelA.Seed = seed ^ 0x13b7;
        TunnelB.Seed = seed ^ 0x4f29;
        RockLayerNoise.Seed = seed ^ 0x71a3;
        PocketNoise.Seed = seed ^ 0x2d85;
        SurfaceCaveNoise.Seed = seed ^ 0x59e1;
        UnderworldCeilingNoise.Seed = seed ^ 0x3b4d;
        UnderworldFloorNoise.Seed = seed ^ 0x61c9;

        // Vanilla WorldGen.randMoss: three distinct primary colors among Green..Purple
        // (one per X third) plus one neon moss style among Argon/Xenon/Krypton/Violet.
        uint mossHash = WorldPlan.HashSeed(seed, 0x4D05u);
        _primaryMossColor0 = (int)(mossHash % 5u);
        _primaryMossColor1 = (_primaryMossColor0 + 1 + (int)((mossHash >> 4) % 4u)) % 5;
        int third = (_primaryMossColor0 + 1 + (int)((mossHash >> 8) % 4u)) % 5;
        while (third == _primaryMossColor0 || third == _primaryMossColor1)
            third = (third + 1) % 5;
        _primaryMossColor2 = third;
        int[] neonStyles = [8, 7, 6, 9]; // TileID 539 Argon, 536 Xenon, 534 Krypton, 625 Violet
        _neonMossStyle = neonStyles[(int)((mossHash >> 12) % 4u)];

        RefreshBlockCache();

        // Vanilla WorldGen.FloatingIslands (lines 10925, 10940):
        // 185..225 blocks above local surface, well clear of spawn & inside FishingSystem high sky (>= 180).
        SkyIslandTopY = BiomeDetector.GetSurfaceHeight(SkyIslandCenterX, SkyIslandCenterZ)
            + 185 + (int)(WorldPlan.HashSeed(seed, 0x51A1u) % 36u);
        SkyIsland2TopY = BiomeDetector.GetSurfaceHeight(WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z)
            + 188 + (int)(WorldPlan.HashSeed(seed, 0x51A3u) % 34u);
        SkyIsland3TopY = BiomeDetector.GetSurfaceHeight(WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z)
            + 186 + (int)(WorldPlan.HashSeed(seed, 0x51A4u) % 36u);
        SkyLakeTopY = BiomeDetector.GetSurfaceHeight(SkyLakeCenterX, SkyLakeCenterZ)
            + 190 + (int)(WorldPlan.HashSeed(seed, 0x51A2u) % 35u);
        SkyLake2TopY = BiomeDetector.GetSurfaceHeight(WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z)
            + 192 + (int)(WorldPlan.HashSeed(seed, 0x51A5u) % 33u);

        var extraIslands = WorldPlan.ExtraSkyIslands;
        _extraSkyIslandTopYs = new int[extraIslands.Count];
        for (int i = 0; i < extraIslands.Count; i++)
        {
            var site = extraIslands[i];
            _extraSkyIslandTopYs[i] = BiomeDetector.GetSurfaceHeight(site.X, site.Z)
                + 186 + (int)(WorldPlan.HashSeed(seed, 0x51B0u + (uint)i * 17u) % 36u);
        }
        var extraLakes = WorldPlan.ExtraSkyLakes;
        _extraSkyLakeTopYs = new int[extraLakes.Count];
        for (int i = 0; i < extraLakes.Count; i++)
        {
            var site = extraLakes[i];
            _extraSkyLakeTopYs[i] = BiomeDetector.GetSurfaceHeight(site.X, site.Z)
                + 190 + (int)(WorldPlan.HashSeed(seed, 0x51D0u + (uint)i * 19u) % 34u);
        }

        // Vanilla Remix moves ordinary surface biomes/structures into the compressed
        // remixSurfaceLayer band above the mushroom layer, while the Underworld stays at the
        // bottom. In normal worlds GetPlayableSurfaceY == BiomeDetector.GetSurfaceHeight.
        LivingTreeSurfaceY = GetPlayableSurfaceY(LivingTreeCenterX, LivingTreeCenterZ);
        PyramidSurfaceY = GetPlayableSurfaceY(PyramidCenterX, PyramidCenterZ);
        SwordShrineSurfaceY = GetPlayableSurfaceY(SwordShrineCenterX, SwordShrineCenterZ);
        MushroomCenterY = WorldPlan.RemixTerrainActive
            ? BiomeDetector.GetSurfaceHeight(MushroomCenterX, MushroomCenterZ)
                - (WorldPlan.RemixMushroomLowDepth + 28)
            : BiomeDetector.GetSurfaceHeight(MushroomCenterX, MushroomCenterZ) - 96;
        PondTopY = GetPlayableSurfaceY(PondCenterX, PondCenterZ);
        DungeonSurfaceY = GetPlayableSurfaceY(DungeonCenterX, DungeonCenterZ);
        DungeonTopY = DungeonSurfaceY - (WorldPlan.DrunkWorld ? WorldPlan.DrunkDungeonTopDepth : 0);
        TempleSurfaceY = GetPlayableSurfaceY(TempleCenterX, TempleCenterZ);
        TempleTopY = TempleSurfaceY - WorldPlan.TempleTopDepth;
        CorruptionSurfaceY = GetPlayableSurfaceY(CorruptionCenterX, CorruptionCenterZ);
        CrimsonSurfaceY = GetPlayableSurfaceY(CrimsonCenterX, CrimsonCenterZ);
        HiveCenterY = GetPlayableSurfaceY(HiveCenterX, HiveCenterZ) - 78;
        MarbleCenterY = GetPlayableSurfaceY(MarbleCenterX, MarbleCenterZ) - 92;
        GraniteCenterY = GetPlayableSurfaceY(GraniteCenterX, GraniteCenterZ) - 104;
        SpiderCenterY = GetPlayableSurfaceY(SpiderCenterX, SpiderCenterZ) - 88;
        HellFortFloorY = BiomeDetector.GetSurfaceHeight(HellFortCenterX, HellFortCenterZ) - WorldPlan.UnderworldBaseDepth;
        RemixSpawnFloorY = BiomeDetector.GetSurfaceHeight(0, 0) - WorldPlan.UnderworldBaseDepth;
        WorldPlan.AetherCenterY = GetPlayableSurfaceY(WorldPlan.AetherX, WorldPlan.AetherZ)
            - WorldPlan.AetherSurfaceDepth;
        AetherFloorY = WorldPlan.AetherCenterY - WorldPlan.AetherRadiusY / 2;
        WorldSiteRegistry.Reset();
    }

    private static void RefreshBlockCache()
    {
        _dirt = (ushort)Blocks.Model("Dirt");
        _stone = (ushort)Blocks.Model("Stone");
        _wood = (ushort)Blocks.Model("Wood");
        _clay = (ushort)Blocks.Model("ClayBlock");
        _silt = (ushort)Blocks.Model("SiltBlock");
        _slush = (ushort)Blocks.Model("SlushBlock");
        _hardenedSand = (ushort)Blocks.Model("HardenedSand");
        _mud = (ushort)Blocks.Model("Mud");
        _mushroomGrass = (ushort)Blocks.Model("MushroomGrass");
        _ash = (ushort)Blocks.Model("AshBlock");
        _ashGrass = (ushort)Blocks.Model("AshGrass");
        _obsidian = (ushort)Blocks.Model("Obsidian");
        _hellstoneOre = (ushort)Blocks.Model("HellstoneOre");
        _lifeCrystal = (ushort)Blocks.Model("LifeCrystalBlock");
        _lifeCrystalPart = (ushort)Blocks.Model("LifeCrystalBlockPart");
        _ashPlantFrames[0] = (ushort)Blocks.Model("AshPlants");
        for (int frame = 1; frame < BlockPalette.AshPlantFrameCount; frame++)
            _ashPlantFrames[frame] = (ushort)Blocks.Model($"ashplants_f{frame}");
        _crispyHoneyBlock = (ushort)Blocks.Model("CrispyHoneyBlock");
        _shimmerBlock = (ushort)Blocks.Model("ShimmerBlock");
        _jungleGrass = (ushort)Blocks.Model("JungleGrass");
        _hiveBlock = (ushort)Blocks.Model("HiveBlock");
        _honeyBlock = (ushort)Blocks.Model("HoneyBlock");
        _sandModel = (ushort)Blocks.Model("Sand");
        _sandstoneModel = (ushort)Blocks.Model("Sandstone");
        string[] mossIds =
        [
            "GreenMoss", "BrownMoss", "RedMoss", "BlueMoss", "PurpleMoss", "LavaMoss",
            "KryptonMoss", "XenonMoss", "ArgonMoss", "VioletMoss", "RainbowMoss",
        ];
        for (int i = 0; i < 11; i++)
        {
            _mossModels[i] = (ushort)Blocks.Model(mossIds[i]);
            _mossBrickModels[i] = (ushort)Blocks.Model(mossIds[i] + "Brick");
        }
        for (int style = 0; style < 11; style++)
            for (int face = 0; face < 6; face++)
                for (int variant = 0; variant < 3; variant++)
                    _longMossModels[(style * 6 + face) * 3 + variant] =
                        (ushort)Blocks.LongMossModel(style, face, variant);
        for (int style = 0; style < HerbRules.StyleCount; style++)
            for (int stage = 0; stage < HerbRules.StageCount; stage++)
                _herbModels[style * HerbRules.StageCount + stage] =
                    (ushort)Blocks.HerbModel(style, stage);
        _herbSupportStyle.Clear();
        void MapHerbSupport(int style, params string[] ids)
        {
            foreach (string id in ids)
            {
                ushort model = (ushort)Blocks.Model(id);
                if (model != 0) _herbSupportStyle[model] = style;
            }
        }
        MapHerbSupport(0, "Grass", "HallowedGrass", "GolfGrass", "GolfGrassHallowed");
        MapHerbSupport(1, "JungleGrass");
        MapHerbSupport(2, "Dirt", "Mud");
        MapHerbSupport(3, "CorruptGrass", "CrimsonGrass", "CorruptJungleGrass", "CrimsonJungleGrass", "Ebonstone", "Crimstone");
        MapHerbSupport(4, "Sand", "Pearlsand");
        MapHerbSupport(5, "AshBlock", "AshGrass");
        MapHerbSupport(6, "Snow", "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock");
        _corruptGrass = (ushort)Blocks.Model("CorruptGrass");
        _crimsonGrass = (ushort)Blocks.Model("CrimsonGrass");
        _corruptJungleGrass = (ushort)Blocks.Model("CorruptJungleGrass");
        _crimsonJungleGrass = (ushort)Blocks.Model("CrimsonJungleGrass");
        _hellstoneBrick = (ushort)Blocks.Model("HellstoneBrick");
        _vines = (ushort)Blocks.Model("Vines");
        _jungleVines = (ushort)Blocks.Model("JungleVines");
        _tier1Ore = (ushort)Blocks.Model(WorldPlan.Tier1Ore);
        _tier2Ore = (ushort)Blocks.Model(WorldPlan.Tier2Ore);
        _tier3Ore = (ushort)Blocks.Model(WorldPlan.Tier3Ore);
        _tier4Ore = (ushort)Blocks.Model(WorldPlan.Tier4Ore);
        _demoniteOre = (ushort)Blocks.Model("DemoniteOre");
        _crimtaneOre = (ushort)Blocks.Model("CrimtaneOre");
        _amethyst = (ushort)Blocks.Model("AmethystStoneBlock");
        _topaz = (ushort)Blocks.Model("TopazStoneBlock");
        _sapphire = (ushort)Blocks.Model("SapphireStoneBlock");
        _emerald = (ushort)Blocks.Model("EmeraldStoneBlock");
        _ruby = (ushort)Blocks.Model("RubyStoneBlock");
        _diamond = (ushort)Blocks.Model("DiamondStoneBlock");
        _amber = (ushort)Blocks.Model("AmberStoneBlock");

        // Vanilla TileID.Sets.Conversion mappings for type 1 (Corruption) and 4 (Crimson)
        // used by FinishRemixWorld / SpreadingGrass. Dirt, Mud, Snow and ores/gems are not
        // in the vanilla conversion sets and intentionally stay unchanged. JungleGrass
        // converts to the evil JungleGrass variants (661/662).
        _remixEvilCorruption.Clear();
        _remixEvilCrimson.Clear();
        void MapRemixEvil(string corruptId, string crimsonId, params string[] sourceIds)
        {
            int corruptModel = Blocks.Model(corruptId);
            int crimsonModel = Blocks.Model(crimsonId);
            foreach (string sourceId in sourceIds)
            {
                int sourceModel = Blocks.Model(sourceId);
                if (sourceModel == 0) continue;
                if (corruptModel != 0 && sourceModel != corruptModel)
                    _remixEvilCorruption[(ushort)sourceModel] = (ushort)corruptModel;
                if (crimsonModel != 0 && sourceModel != crimsonModel)
                    _remixEvilCrimson[(ushort)sourceModel] = (ushort)crimsonModel;
            }
        }
        MapRemixEvil("CorruptGrass", "CrimsonGrass",
            "Grass", "CorruptGrass", "CrimsonGrass", "HallowedGrass",
            "GolfGrass", "GolfGrassHallowed");
        MapRemixEvil("CorruptJungleGrass", "CrimsonJungleGrass",
            "JungleGrass", "CorruptJungleGrass", "CrimsonJungleGrass");
        MapRemixEvil("Ebonstone", "Crimstone",
            "Stone", "Ebonstone", "Crimstone", "Pearlstone");
        MapRemixEvil("PurpleIceBlock", "RedIceBlock",
            "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock");
        MapRemixEvil("EbonsandBlock", "CrimsandBlock",
            "Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand");
        MapRemixEvil("CorruptHardenedSand", "CrimsonHardenedSand",
            "HardenedSand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand");
        MapRemixEvil("CorruptSandstone", "CrimsonSandstone",
            "Sandstone", "CorruptSandstone", "CrimsonSandstone", "HallowSandstone");

        // Vanilla WorldGen.NotTheBees block conversion classes:
        // 1 grass -> JungleGrass (upper) / MushroomGrass (below lavaLine)
        // 2 Dirt/Mud -> Mud
        // 3 SlushBlock -> HoneyBlock
        // 4 common Stone/Ice/Pearlstone -> HiveBlock (upper) / CrispyHoneyBlock (lava band)
        _notTheBeesMap.Clear();
        void MapNotTheBees(byte kind, params string[] ids)
        {
            foreach (string id in ids)
            {
                int model = Blocks.Model(id);
                if (model > 0) _notTheBeesMap[(ushort)model] = kind;
            }
        }
        MapNotTheBees(1, "Grass", "JungleGrass", "MushroomGrass", "CorruptGrass",
            "CrimsonGrass", "HallowedGrass");
        MapNotTheBees(2, "Dirt", "Mud");
        MapNotTheBees(3, "SlushBlock");
        MapNotTheBees(4, "Stone", "Pearlstone", "Sandstone", "HardenedSand", "Snow", "Ice",
            "PurpleIceBlock", "PinkIceBlock", "RedIceBlock", "EbonsandBlock", "CrimsandBlock",
            "Pearlsand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand",
            "CorruptSandstone", "CrimsonSandstone", "HallowSandstone");
    }

    /// <summary>Compressed 3D Not the Bees depth bands: vanilla lavaLine maps to depth
    /// 360 and num2=(lavaLine+maxTilesY-180)/2 maps to depth 408. Above lavaLine solid
    /// terrain becomes HiveBlock; between lavaLine and num2 becomes CrispyHoneyBlock;
    /// deeper terrain is left untouched.</summary>
    public const int NotTheBeesLavaLineDepth = 360;
    public const int NotTheBeesCrispyBottomDepth = 408;
    /// <summary>Vanilla NotTheBees keeps central 20% of world width water; compressed map
    /// 360 wide -> x in [-36, 36] stays water, outer non-ocean water becomes honey.</summary>
    public const int NotTheBeesCentralWaterHalfWidth = 36;
}
