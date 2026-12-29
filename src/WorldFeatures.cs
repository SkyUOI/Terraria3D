using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>Features are sampled in world space, independent of worker and chunk order.</summary>
internal static class WorldFeatures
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
    private static ushort _ash, _ashGrass, _obsidian, _hellstoneOre, _lifeCrystal;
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

    /// <summary>
    /// Vanilla WorldGen.NotTheBees terrain postprocess (called repeatedly during worldgen):
    /// most natural grass/dirt/stone inside the upper map converts to JungleGrass/Mud/Hive
    /// with MushroomGrass/CrispyHoneyBlock in the lava-adjacent band; SlushBlock becomes
    /// HoneyBlock and ocean-strip Sand becomes HoneyBlock. Ores, dungeon/temple bricks,
    /// clay/silt, clouds, wood, structures and the Underworld keep their identities.
    /// Remix + Not the Bees (Get Fixed Boi/Zenith) compressed mapping converts the
    /// relocated surface/underground/mushroom bands (depth 220..394) only in the central
    /// map, preserving the outer 1/7 evil strips (|x| >= 129) and inverted roof/headroom/
    /// Underworld, matching Vanilla NotTheBees' Remix skip conditions.
    /// Compressed 3D mapping is pure world coordinates so chunks overlap seamlessly.
    /// </summary>
    public static void ApplyNotTheBeesTerrain(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.NotTheBeesWorld) return;
        EnsureBlockCache();
        if (_notTheBeesMap.Count == 0) RefreshBlockCache();
        if (_notTheBeesMap.Count == 0) return;
        ushort jungleGrass = _jungleGrass;
        ushort mushroomGrass = _mushroomGrass;
        ushort mud = _mud;
        ushort hive = _hiveBlock;
        ushort honey = _honeyBlock;
        ushort crispy = _crispyHoneyBlock;
        ushort sand = _sandModel;
        if (hive == 0 || mud == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x;
                int worldZ = origin.Z + z;
                // Vanilla dungeon-side NotTheBees skip: preserve normal terrain/sand on the
                // Dungeon-side ocean and coastal strip (project Dungeon is East).
                if (!WorldPlan.RemixTerrainActive && WorldPlan.IsInNotTheBeesDungeonSideOceanCoast(worldX))
                    continue;
                int surface = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    ushort model = data[colBase + y];
                    if (model == 0) continue;
                    int worldY = origin.Y + y;
                    // Vanilla FinishNotTheBees: For the Worthy + Not the Bees converts
                    // HellstoneBrick (76) to CrispyHoneyBlock (230) everywhere.
                    if (WorldPlan.GetGoodWorld && _hellstoneBrick != 0 && model == _hellstoneBrick && crispy != 0)
                    {
                        data[colBase + y] = crispy;
                        continue;
                    }
                    // Vanilla FinishNotTheBees: Vines(52) supported by JungleGrass(60) or
                    // JungleVines(62) become JungleVines(62). y-1 was already visited so the
                    // supporting ground cell reflects the Not the Bees conversion.
                    if (_vines != 0 && model == _vines && _jungleVines != 0 && y > 0)
                    {
                        ushort below = data[colBase + y - 1];
                        if (below == _jungleGrass || below == _jungleVines)
                        {
                            data[colBase + y] = _jungleVines;
                            continue;
                        }
                    }
                    int depth = surface - worldY;
                    if (WorldPlan.RemixTerrainActive)
                    {
                        // Remix+NotBees central surface/underground/mushroom bands only;
                        // keep outer evil strips (FinishRemixWorld) and roof/Underworld.
                        if (depth < WorldPlan.RemixSurfaceGroundDepth ||
                            depth >= WorldPlan.RemixMushroomHighDepth) continue;
                        if (System.Math.Abs(worldX) >= WorldPlan.RemixOuterEvilStripMinAbsX) continue;
                    }
                    else if (depth < 0 || depth > NotTheBeesCrispyBottomDepth)
                    {
                        continue;
                    }
                    ushort next = model;
                    if (_notTheBeesMap.TryGetValue(model, out byte kind))
                    {
                        next = kind switch
                        {
                            1 => depth >= NotTheBeesLavaLineDepth ? mushroomGrass : jungleGrass,
                            2 => mud,
                            3 => honey,
                            4 => depth >= NotTheBeesLavaLineDepth ? crispy : hive,
                            _ => model,
                        };
                    }
                    else if (model == sand && WorldPlan.IsInNotTheBeesOppositeOceanCoast(worldX))
                    {
                        next = honey;
                    }
                    // Vanilla FinishNotTheBees SpreadGrass(59 -> 60/70): exposed Mud grows
                    // JungleGrass above the lava line or MushroomGrass below it. Uses the
                    // original above cell (not yet visited in ascending Y order) so overlap
                    // matches except at the top buffer row, where the neighbor is unknown.
                    if (next == mud && y + 1 < sy && data[colBase + y + 1] == 0)
                    {
                        next = depth >= NotTheBeesLavaLineDepth ? mushroomGrass : jungleGrass;
                    }
                    // Vanilla FinishNotTheBees: JungleGrass within 20 tiles of Ebonstone or
                    // Crimstone becomes Corrupt/CrimsonJungleGrass (TileIDs 661/662).
                    else if (next == jungleGrass &&
                        TryNotTheBeesNearEvilChasm(worldX, worldY, worldZ, out bool crimsonNear))
                    {
                        ushort evilGrass = crimsonNear ? _crimsonJungleGrass : _corruptJungleGrass;
                        if (evilGrass != 0) next = evilGrass;
                    }
                    if (next != 0 && next != model) data[colBase + y] = next;
                }
            }
    }

    private static bool TryNotTheBeesNearEvilChasm(int worldX, int worldY, int worldZ, out bool crimson)
    {
        crimson = false;
        if (WorldPlan.HasCorruption && NotTheBeesNearChasm(CorruptionCenterX, CorruptionCenterZ, CorruptionSurfaceY,
                worldX, worldY, worldZ, 3.6f, 5.5f)) return true;
        if (WorldPlan.HasCrimson && NotTheBeesNearChasm(CrimsonCenterX, CrimsonCenterZ, CrimsonSurfaceY,
                worldX, worldY, worldZ, 5.0f, 7.0f))
        {
            crimson = true;
            return true;
        }
        return false;
    }

    private static bool NotTheBeesNearChasm(int cx, int cz, int top, int worldX, int worldY, int worldZ,
        float shaftRadius, float capRadius)
    {
        float dx = worldX - cx, dz = worldZ - cz;
        float radial = MathF.Sqrt(dx * dx + dz * dz);
        float dyShaft = worldY > top + 1 ? worldY - (top + 1) : (worldY < top - 37 ? (top - 37) - worldY : 0f);
        float drShaft = MathF.Max(0f, radial - shaftRadius);
        float dyCap = MathF.Min(MathF.Abs(worldY - top), MathF.Abs(worldY - (top + 1)));
        float drCap = MathF.Max(0f, radial - capRadius);
        float distSq = MathF.Min(dyShaft * dyShaft + drShaft * drShaft, dyCap * dyCap + drCap * drCap);
        return distSq <= 20f * 20f;
    }

    /// <summary>
    /// Vanilla WorldGen.NotTheBees background-wall pass (WallID ids). Preserves MudUnsafe
    /// (15), JungleUnsafe (64/204..207), LihzahrdBrickUnsafe (87), DiscWall (82), Cloud (73),
    /// SpiderUnsafe (62), Granite/Marble, Hell/Obsidian brick, Iridescent/Mudstone/Mahogany,
    /// GoldBrick, sand/hardened-sand/sandstone, LivingWoodUnsafe, glass walls, dungeon walls
    /// and the Dirt/Grass special cases (2 stays 2, 196..199 stay, 63 -> 64). Every other
    /// positive natural wall converts to HiveUnsafe (86). The project catalog exposes
    /// HiveWall (108), whose Wall_108 sheet is identical to vanilla Wall_86 (BlendGroup 86=108).
    /// </summary>
    public static int NotTheBeesConvertWallType(int wallId)
    {
        if (wallId <= 0) return wallId;
        if (wallId == 2 || (wallId >= 196 && wallId <= 199)) return wallId;
        if (wallId == 63) return 64;
        if (wallId == 3 || wallId == 83 || wallId == 73 || wallId == 62 ||
            wallId == 180 || wallId == 178 || wallId == 13 || wallId == 14 ||
            wallId == 312 || wallId == 313 || wallId == 10 || wallId == 23 ||
            wallId == 24 || wallId == 42 || wallId == 34 || wallId == 82 ||
            wallId == 87 || wallId == 187 || wallId == 216 || wallId == 244 ||
            wallId == 15 || wallId == 64 || (wallId >= 204 && wallId <= 207) ||
            wallId == 21 || (wallId >= 88 && wallId <= 93) ||
            wallId == 241 || wallId == 242 || wallId == 243 ||
            wallId == 7 || wallId == 8 || wallId == 9 || (wallId >= 94 && wallId <= 99))
            return wallId;
        return 86;
    }

    /// <summary>Maps a catalog wall id through NotTheBeesConvertWallType. HiveUnsafe (86)
    /// resolves to the project's HiveWall item id (108, identical Wall_86/Wall_108 sheet).</summary>
    public static string NotTheBeesWallIdFor(string wallId)
    {
        if (!world.WallCatalog.TryGetWallId(wallId, out int numeric)) return wallId;
        int mapped = NotTheBeesConvertWallType(numeric);
        if (mapped == 86 || mapped == 108) return "HiveWall";
        return mapped == numeric ? wallId : wallId;
    }

    /// <summary>Vanilla FinishRemixWorld/SpreadingGrass evil conversion cells: active base
    /// terrain above Main.worldSurface (compressed horizontal line Y=6) or anywhere inside
    /// the outer 1/7 X strips (|worldX| >= 129).</summary>
    public static bool IsRemixFinishEvilCell(int worldX, int worldY) =>
        WorldPlan.RemixTerrainActive &&
        (worldY > WorldPlan.RemixFinishWorldSurfaceLineY || WorldPlan.IsInRemixOuterEvilStrip(worldX));

    /// <summary>Converts one voxel model using the vanilla Convert type 1 (Corruption) or
    /// type 4 (Crimson) sets for FinishRemixWorld/SpreadingGrass. Drunk+Remix splits the
    /// target evil by world X half using GenVars.crimsonLeft. Pure world-coordinate mapping
    /// so overlapping chunk/sub-buffer generation is identical.</summary>
    public static ushort RemixFinishConvertBlock(ushort model, int worldX, int worldY)
    {
        if (model == 0 || !IsRemixFinishEvilCell(worldX, worldY)) return model;
        EnsureBlockCache();
        bool crimson = WorldPlan.IsRemixFinishCrimsonSide(
            worldX, WorldPlan.Evil, WorldPlan.DrunkWorld, WorldPlan.Seed);
        var map = crimson ? _remixEvilCrimson : _remixEvilCorruption;
        return map.TryGetValue(model, out ushort next) ? next : model;
    }

    private static void EnsureBlockCache()
    {
        if (_stone == 0 && Blocks.Model("Stone") > 0)
            RefreshBlockCache();
    }

    private static void FillBox(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int y0, int y1, int z0, int z1, ushort block)
    {
        int ax = Math.Max(x0, origin.X), bx = Math.Min(x1, origin.X + size.X - 1);
        int ay = Math.Max(y0, origin.Y), by = Math.Min(y1, origin.Y + size.Y - 1);
        int az = Math.Max(z0, origin.Z), bz = Math.Min(z1, origin.Z + size.Z - 1);
        if (ax > bx || ay > by || az > bz) return;
        for (int z = az; z <= bz; z++)
            for (int x = ax; x <= bx; x++)
                for (int y = ay; y <= by; y++)
                    data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = block;
    }

    private static void BoxRing(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int y0, int y1, int z0, int z1, ushort block, bool roof = false, bool floor = false)
    {
        FillBox(data, origin, size, x0, x1, y0, y1, z0, z0, block);
        FillBox(data, origin, size, x0, x1, y0, y1, z1, z1, block);
        FillBox(data, origin, size, x0, x0, y0, y1, z0, z1, block);
        FillBox(data, origin, size, x1, x1, y0, y1, z0, z1, block);
        if (roof) FillBox(data, origin, size, x0, x1, y1, y1, z0, z1, block);
        if (floor) FillBox(data, origin, size, x0, x1, y0, y0, z0, z1, block);
    }

    private static void SetIfInBounds(Span<ushort> data, Vector3I origin, Vector3I size,
        int wx, int wy, int wz, ushort block)
    {
        if (wx < origin.X || wx >= origin.X + size.X ||
            wy < origin.Y || wy >= origin.Y + size.Y ||
            wz < origin.Z || wz >= origin.Z + size.Z)
            return;
        data[((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y)] = block;
    }

    /// <summary>
    /// Vanilla 1.4.8.5 structures & micro-biomes in 3D:
    /// Expanded Dungeon catacombs, Subterranean Jungle Temple, Corruption & Crimson chasms,
    /// Jungle-side Aether/Shimmer cavern, Living Tree, Desert Pyramid + Underground Desert,
    /// Enchanted Sword Shrine, Glowing Mushroom Biome, Underground Beehive, Marble/Granite/Spider
    /// caves, Underworld Ruined Houses + Outer Ash Forests, and natural Life Crystals.
    /// </summary>
    public static void GenerateStructures(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        PlaceNaturalLifeCrystals(data, origin, size);
        GenerateDungeon(data, origin, size);
        GenerateJungleTemple(data, origin, size);
        if (WorldPlan.HasCorruption)
            GenerateCorruptionChasm(data, origin, size);
        if (WorldPlan.HasCrimson)
            GenerateCrimsonChasm(data, origin, size);
        GenerateAether(data, origin, size);
        GenerateLivingTree(data, origin, size);
        GenerateDesertPyramidAndAntlionNest(data, origin, size);
        GenerateSwordShrine(data, origin, size);
        GenerateGlowingMushroomBiome(data, origin, size);
        GenerateBeehive(data, origin, size);
        GenerateMarbleCave(data, origin, size);
        GenerateGraniteCave(data, origin, size);
        GenerateSpiderCave(data, origin, size);
        GenerateUnderworldHousesAndAshForest(data, origin, size);
        ApplyRemixCentralUnderworldClear(data, origin, size);
        PlantAshPlants(data, origin, size);
    }

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld central Underworld clearing pass. Converts
    /// TileID 58 Hellstone (HellstoneOre model) to AshBlock and kills Obsidian,
    /// CrispyHoneyBlock and ShimmerBlock inside the central cleared band after all
    /// structures. Point-wise and seam-safe.
    /// </summary>
    public static void ApplyRemixCentralUnderworldClear(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        int x0 = Math.Max(origin.X, RemixCentralClearMinX);
        int x1 = Math.Min(origin.X + size.X - 1, RemixCentralClearMaxX);
        int y0 = Math.Max(origin.Y, RemixSpawnFloorY - RemixCentralClearBottomBelowSpawn);
        int y1 = origin.Y + size.Y - 1;
        if (x0 > x1 || y0 > y1) return;
        EnsureBlockCache();
        ushort hellstone = _hellstoneOre, ash = _ash, obsidian = _obsidian;
        ushort crispy = _crispyHoneyBlock, shimmer = _shimmerBlock;
        if (hellstone == 0 && obsidian == 0 && crispy == 0 && shimmer == 0) return;
        for (int z = origin.Z; z < origin.Z + size.Z; z++)
            for (int x = x0; x <= x1; x++)
            {
                int colBase = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                for (int y = y0; y <= y1; y++)
                {
                    if (!IsInRemixCentralClearedCell(x, y, z)) continue;
                    int idx = colBase + (y - origin.Y);
                    ushort model = data[idx];
                    if (model == 0) continue;
                    if (hellstone != 0 && model == hellstone)
                    {
                        if (ash != 0) data[idx] = ash;
                    }
                    else if ((obsidian != 0 && model == obsidian) ||
                        (crispy != 0 && model == crispy) ||
                        (shimmer != 0 && model == shimmer))
                    {
                        data[idx] = 0;
                    }
                }
            }
    }

    /// <summary>
    /// Vanilla GrassPlantsEvilPlantsAndPumpkinsOnSurface pass (WorldGen.cs:16724):
    /// every exposed AshGrass (TileID 633) cell gets an AshPlants (TileID 637) cutout.
    /// Compressed 3D mapping: outer Underworld Ash Forest floors and the Remix
    /// starting mound AshGrass rim/lip, excluding ruined Underworld house footprints.
    /// Runs after all structures so trees/houses/chests are never overwritten, and uses
    /// a pure world-coordinate floor probe for a sub-buffer's bottom row so overlap
    /// generation matches full chunks exactly.
    /// </summary>
    public static void PlantAshPlants(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        EnsureBlockCache();
        if (_ashGrass == 0 || _ashPlantFrames[0] == 0) return;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                int colBase = (z * size.X + x) * size.Y;
                for (int y = 0; y < size.Y; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int worldY = origin.Y + y;
                    if (!IsAshGrassForPlantSurfaceAt(worldX, worldY - 1, worldZ)) continue;
                    if (y > 0 && data[idx - 1] != _ashGrass) continue;
                    data[idx] = PickAshPlantModel(worldX, worldY, worldZ);
                }
            }
    }

    /// <summary>Vanilla Tile 637 AshPlants frame selection: default random frame 0..5;
    /// FinishRemixWorld central Underworld bands override flowers to frames 6..10.</summary>
    private static ushort PickAshPlantModel(int worldX, int worldY, int worldZ)
    {
        uint h = Hash(worldX, 0x637, worldZ);
        int frame = (int)(h % 6u);
        if (WorldPlan.RemixTerrainActive && IsInRemixCentralClearedCell(worldX, worldY, worldZ))
            frame = 6 + (int)((h >> 8) % 5u);
        ushort model = _ashPlantFrames[frame];
        return model != 0 ? model : _ashPlantFrames[0];
    }

    private static bool IsAshGrassForPlantSurfaceAt(int worldX, int worldY, int worldZ)
    {
        if (IsInUnderworldStructureFootprint(worldX, worldY, worldZ)) return false;
        if (WorldPlan.RemixTerrainActive && IsRemixMoundOverwriteCell(worldX, worldY, worldZ))
            return IsRemixMoundAshGrassSurface(worldX, worldY, worldZ);
        int depth = BiomeDetector.GetSurfaceHeight(worldX, worldZ) - worldY;
        if (depth < WorldPlan.UnderworldBaseDepth) return false;
        return UnderworldBlock(worldX, worldY, worldZ, depth, _ash) == _ashGrass;
    }

    // ── Vanilla MossAndMossCaves + LongMoss generation ───────────────

    public const int NaturalMossPatchCellSize = 28;
    public const int NaturalNeonMossCellSize = 96;
    private const int NaturalMossMaxRadiusXZ = 10;
    private const int NaturalMossMaxRadiusY = 20;
    private static readonly (int Dx, int Dy, int Dz)[] NaturalMossExposureDirs =
    [
        (0, -1, 0), (0, 1, 0), (-1, 0, 0), (1, 0, 0), (0, 0, -1), (0, 0, 1),
    ];

    private readonly record struct MossBlob(int X, int Y, int Z, int Rx, int Ry, int Rz, int Style);

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

    /// <summary>Vanilla setMoss/randMoss: primary moss color by X third (Green..Purple).</summary>
    public static int PrimaryMossStyleForX(int x)
    {
        int third = WorldPlan.MacroHalfX / 3;
        if (x < -third) return _primaryMossColor0;
        if (x < third) return _primaryMossColor1;
        return _primaryMossColor2;
    }

    public static int NeonMossStyle => _neonMossStyle;

    private static bool TryGetPrimaryMossBlob(int gx, int gz, out MossBlob blob)
    {
        uint h = Hash(gx, 0x4D11, gz);
        if ((h % 5u) >= 2u)
        {
            blob = default;
            return false;
        }
        int cx = gx * NaturalMossPatchCellSize + 4 + (int)((h >> 3) % 20u);
        int cz = gz * NaturalMossPatchCellSize + 4 + (int)((h >> 9) % 20u);
        int surface = BiomeDetector.GetSurfaceHeight(cx, cz);
        int rockDepth = GetRockLayerDepth(cx, cz);
        int minDepth = rockDepth + 28;
        int maxDepth = Math.Min(340, WorldPlan.UnderworldBaseDepth - 36);
        if (maxDepth <= minDepth) maxDepth = minDepth + 1;
        int depth = minDepth + (int)((h >> 17) % (uint)(maxDepth - minDepth + 1));
        int rx = 7 + (int)((h >> 5) % 4u);
        int rz = 7 + (int)((h >> 11) % 4u);
        int ry = 12 + (int)((h >> 21) % 7u);
        blob = new MossBlob(cx, surface - depth, cz, rx, ry, rz, PrimaryMossStyleForX(cx));
        return true;
    }

    private static bool TryGetNeonMossBlob(int gx, int gz, out MossBlob blob)
    {
        uint h = Hash(gx, 0x4D22, gz);
        if ((h & 1u) != 0)
        {
            blob = default;
            return false;
        }
        int cx = gx * NaturalNeonMossCellSize + 10 + (int)((h >> 4) % 72u);
        int cz = gz * NaturalNeonMossCellSize + 10 + (int)((h >> 11) % 72u);
        int surface = BiomeDetector.GetSurfaceHeight(cx, cz);
        int rockDepth = GetRockLayerDepth(cx, cz);
        int minDepth = rockDepth + 18;
        int maxDepth = Math.Min(360, WorldPlan.UnderworldBaseDepth - 24);
        if (maxDepth <= minDepth) maxDepth = minDepth + 1;
        int depth = minDepth + (int)((h >> 19) % (uint)(maxDepth - minDepth + 1));
        int rx = 6 + (int)((h >> 6) % 4u);
        int rz = 6 + (int)((h >> 13) % 4u);
        int ry = 14 + (int)((h >> 23) % 7u);
        blob = new MossBlob(cx, surface - depth, cz, rx, ry, rz, _neonMossStyle);
        return true;
    }

    private static bool InMossBlob(in MossBlob blob, int x, int y, int z)
    {
        float dx = (x - blob.X) / (float)blob.Rx;
        float dy = (y - blob.Y) / (float)blob.Ry;
        float dz = (z - blob.Z) / (float)blob.Rz;
        return dx * dx + dy * dy + dz * dz <= 1.0f;
    }

    private static bool NaturalMossBlobTouchesChunk(in MossBlob blob, Vector3I origin, Vector3I size, int pad)
    {
        return blob.X + blob.Rx + pad >= origin.X &&
            blob.X - blob.Rx - pad < origin.X + size.X &&
            blob.Y + blob.Ry + pad >= origin.Y &&
            blob.Y - blob.Ry - pad < origin.Y + size.Y &&
            blob.Z + blob.Rz + pad >= origin.Z &&
            blob.Z - blob.Rz - pad < origin.Z + size.Z;
    }

    /// <summary>Base generated terrain model at a world coordinate (normal or Remix).</summary>
    public static ushort BaseBlock(int worldX, int worldY, int worldZ)
    {
        if (WorldPlan.RemixTerrainActive) return RemixBaseBlock(worldX, worldY, worldZ);
        string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
        var biome = BiomeRegistry.Data[biomeName];
        int height = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
        int depth = height - worldY;
        if (depth < 0) return 0;
        bool inOceanBeach = Math.Abs(worldX) >= WorldPlan.OceanStartX - 3 &&
            Math.Abs(worldZ) <= WorldPlan.MacroHalfZ + 18 && _sandModel != 0;
        ushort rock = inOceanBeach && _sandstoneModel != 0
            ? _sandstoneModel
            : (ushort)Blocks.Model(biome.UndergroundBlock);
        ushort soil = inOceanBeach
            ? _sandModel
            : (ushort)Blocks.Model(biome.SubsurfaceBlock);
        ushort surface = inOceanBeach
            ? _sandModel
            : (ushort)Blocks.Model(biome.SurfaceBlock);
        if (depth == 0)
            return IsSurfaceCaveOpening(worldX, worldY, worldZ, depth) ? (ushort)0 : surface;
        if (depth < 5)
            return IsSurfaceCaveOpening(worldX, worldY, worldZ, depth) ? (ushort)0 : soil;
        return Underground(worldX, worldY, worldZ, depth, rock, soil, biomeName,
            GetRockLayerDepth(worldX, worldZ));
    }

    private static bool IsExposedInBufferOrBase(Span<ushort> data, Vector3I origin, Vector3I size,
        int worldX, int worldY, int worldZ)
    {
        foreach (var (dx, dy, dz) in NaturalMossExposureDirs)
        {
            int nx = worldX + dx, ny = worldY + dy, nz = worldZ + dz;
            int lx = nx - origin.X, ly = ny - origin.Y, lz = nz - origin.Z;
            ushort neighbor;
            if ((uint)lx < (uint)size.X && (uint)ly < (uint)size.Y && (uint)lz < (uint)size.Z)
                neighbor = data[(lz * size.X + lx) * size.Y + ly];
            else
                neighbor = BaseBlock(nx, ny, nz);
            if (neighbor == 0) return true;
        }
        return false;
    }

    private static bool IsExposedBaseStone(int worldX, int worldY, int worldZ)
    {
        if (BaseBlock(worldX, worldY, worldZ) != _stone) return false;
        return BaseBlock(worldX, worldY - 1, worldZ) == 0 ||
            BaseBlock(worldX, worldY + 1, worldZ) == 0 ||
            BaseBlock(worldX - 1, worldY, worldZ) == 0 ||
            BaseBlock(worldX + 1, worldY, worldZ) == 0 ||
            BaseBlock(worldX, worldY, worldZ - 1) == 0 ||
            BaseBlock(worldX, worldY, worldZ + 1) == 0;
    }

    private static int NaturalMossStyleAt(int worldX, int worldY, int worldZ)
    {
        int surface = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
        int depth = surface - worldY;
        int maxDepth = Math.Min(360, WorldPlan.UnderworldBaseDepth - 24);
        if (depth < GetRockLayerDepth(worldX, worldZ) - 4 || depth > maxDepth + NaturalMossMaxRadiusY)
            return -1;

        int gx0 = FloorDiv(worldX - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gx1 = FloorDiv(worldX + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz0 = FloorDiv(worldZ - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz1 = FloorDiv(worldZ + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int style = -1;
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
                if (TryGetPrimaryMossBlob(gx, gz, out var blob) && InMossBlob(blob, worldX, worldY, worldZ))
                    style = blob.Style;

        int ngx0 = FloorDiv(worldX - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngx1 = FloorDiv(worldX + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz0 = FloorDiv(worldZ - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz1 = FloorDiv(worldZ + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        for (int gz = ngz0; gz <= ngz1; gz++)
            for (int gx = ngx0; gx <= ngx1; gx++)
                if (TryGetNeonMossBlob(gx, gz, out var blob) && InMossBlob(blob, worldX, worldY, worldZ))
                    return blob.Style;
        return style;
    }

    private static ushort NaturalMossBlockModelAt(int worldX, int worldY, int worldZ)
    {
        int style = NaturalMossStyleAt(worldX, worldY, worldZ);
        if (style < 0 || !IsExposedBaseStone(worldX, worldY, worldZ)) return 0;
        return _mossModels[style];
    }

    private static int MossStyleForModel(ushort model)
    {
        if (model == 0) return -1;
        for (int i = 0; i < 11; i++)
            if (_mossModels[i] == model || _mossBrickModels[i] == model) return i;
        return -1;
    }

    /// <summary>
    /// Vanilla WorldGen.MossAndMossCaves (primary moss patches + neon moss biomes) followed
    /// by the WorldGen LongMoss pass. 2D XY moss blobs map to 3D ellipsoids in the cavern
    /// layer; only exposed Stone becomes moss; every air cell adjacent to moss/moss-brick
    /// receives a TileID 184 LongMoss with vanilla support priority (below, above, left,
    /// right, then 3D -Z/+Z), style and deterministic frame variant.
    /// </summary>
    public static void ApplyNaturalMoss(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        EnsureBlockCache();
        if (_stone == 0 || _mossModels[0] == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        var primaryBlobs = new List<MossBlob>();
        var neonBlobs = new List<MossBlob>();

        int gx0 = FloorDiv(origin.X - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gx1 = FloorDiv(origin.X + sx - 1 + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz0 = FloorDiv(origin.Z - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz1 = FloorDiv(origin.Z + sz - 1 + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
                if (TryGetPrimaryMossBlob(gx, gz, out var blob) &&
                    NaturalMossBlobTouchesChunk(blob, origin, size, 1))
                    primaryBlobs.Add(blob);

        int ngx0 = FloorDiv(origin.X - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngx1 = FloorDiv(origin.X + sx - 1 + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz0 = FloorDiv(origin.Z - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz1 = FloorDiv(origin.Z + sz - 1 + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        for (int gz = ngz0; gz <= ngz1; gz++)
            for (int gx = ngx0; gx <= ngx1; gx++)
                if (TryGetNeonMossBlob(gx, gz, out var blob) &&
                    NaturalMossBlobTouchesChunk(blob, origin, size, 1))
                    neonBlobs.Add(blob);

        if (primaryBlobs.Count == 0 && neonBlobs.Count == 0) return;

        foreach (var blob in primaryBlobs)
            StampNaturalMossBlob(data, origin, size, blob);
        foreach (var blob in neonBlobs)
            StampNaturalMossBlob(data, origin, size, blob);

        // Vanilla GenPassNameID.LongMoss: air cells adjacent to moss/moss-brick receive
        // TileID 184 cutout fronds.
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int colBase = (z * sx + x) * sy;
                int wx = origin.X + x, wz = origin.Z + z;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int wy = origin.Y + y;
                    int supportStyle = -1;
                    int face = -1;
                    int style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y - 1, z, wx, wy - 1, wz));
                    if (style >= 0) { supportStyle = style; face = 0; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y + 1, z, wx, wy + 1, wz))) >= 0)
                    { supportStyle = style; face = 1; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x - 1, y, z, wx - 1, wy, wz))) >= 0)
                    { supportStyle = style; face = 2; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x + 1, y, z, wx + 1, wy, wz))) >= 0)
                    { supportStyle = style; face = 3; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y, z - 1, wx, wy, wz - 1))) >= 0)
                    { supportStyle = style; face = 4; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y, z + 1, wx, wy, wz + 1))) >= 0)
                    { supportStyle = style; face = 5; }
                    if (supportStyle < 0) continue;
                    int variant = (int)(Hash(wx, 0x184 + wy * 131, wz) % 3u);
                    ushort longMoss = _longMossModels[(supportStyle * 6 + face) * 3 + variant];
                    if (longMoss != 0) data[idx] = longMoss;
                }
            }
    }

    private static void StampNaturalMossBlob(Span<ushort> data, Vector3I origin, Vector3I size,
        in MossBlob blob)
    {
        int sx = size.X, sy = size.Y, sz = size.Z;
        int minX = Math.Max(origin.X, blob.X - blob.Rx);
        int maxX = Math.Min(origin.X + sx - 1, blob.X + blob.Rx);
        int minY = Math.Max(origin.Y, blob.Y - blob.Ry);
        int maxY = Math.Min(origin.Y + sy - 1, blob.Y + blob.Ry);
        int minZ = Math.Max(origin.Z, blob.Z - blob.Rz);
        int maxZ = Math.Min(origin.Z + sz - 1, blob.Z + blob.Rz);
        if (minX > maxX || minY > maxY || minZ > maxZ) return;
        for (int wz = minZ; wz <= maxZ; wz++)
            for (int wx = minX; wx <= maxX; wx++)
            {
                int colBase = ((wz - origin.Z) * sx + (wx - origin.X)) * sy;
                for (int wy = minY; wy <= maxY; wy++)
                {
                    int idx = colBase + (wy - origin.Y);
                    if (data[idx] != _stone) continue;
                    if (!InMossBlob(blob, wx, wy, wz)) continue;
                    if (!IsExposedInBufferOrBase(data, origin, size, wx, wy, wz)) continue;
                    data[idx] = _mossModels[blob.Style];
                }
            }
    }

    private static ushort MossNeighborModelAt(Span<ushort> data, Vector3I origin, Vector3I size,
        int lx, int ly, int lz, int wx, int wy, int wz)
    {
        if ((uint)lx < (uint)size.X && (uint)ly < (uint)size.Y && (uint)lz < (uint)size.Z)
            return data[(lz * size.X + lx) * size.Y + ly];
        return NaturalMossBlockModelAt(wx, wy, wz);
    }

    public static Godot.Collections.Dictionary NaturalMossBlobInfoForTest(int gx, int gz, bool neon)
    {
        MossBlob blob = default;
        bool found = neon
            ? TryGetNeonMossBlob(gx, gz, out blob)
            : TryGetPrimaryMossBlob(gx, gz, out blob);
        var result = new Godot.Collections.Dictionary { ["found"] = found };
        if (!found) return result;
        result["x"] = blob.X;
        result["y"] = blob.Y;
        result["z"] = blob.Z;
        result["rx"] = blob.Rx;
        result["ry"] = blob.Ry;
        result["rz"] = blob.Rz;
        result["style"] = blob.Style;
        return result;
    }

    /// <summary>True inside any ruined Underworld house or fortress footprint box (cleared/
    /// re-walled by StampHellHouse); no AshGrass flora is placed in those cells.</summary>
    private static bool IsInUnderworldStructureFootprint(int x, int y, int z)
    {
        const int half = 6;
        const int height = 14;
        static bool InHouse(int x, int y, int z, int hx, int hz, int floorY) =>
            Math.Abs(x - hx) <= half + 2 && Math.Abs(z - hz) <= half + 2 &&
            y >= floorY - 10 && y <= floorY + height + 2;
        if (InHouse(x, y, z, HellFortCenterX, HellFortCenterZ, HellFortFloorY)) return true;

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;
        const int grid = 56;
        int minGx = FloorDiv(x - 70, grid), maxGx = FloorDiv(x + 70, grid);
        int minGz = FloorDiv(z - 70, grid), maxGz = FloorDiv(z + 70, grid);
        for (int gz = minGz; gz <= maxGz; gz++)
            for (int gx = minGx; gx <= maxGx; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (Math.Abs(hx - HellFortCenterX) < 22 && Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                if (InHouse(x, y, z, hx, hz, floorY)) return true;
            }
        return false;
    }

    private static bool IsRemixMoundOverwriteCell(int x, int y, int z)
    {
        int rx = RemixMoundHalfX, rz = RemixMoundHalfZ;
        float nx = x / (float)rx, nz = z / (float)rz;
        if (nx * nx + nz * nz <= 1.0f &&
            y >= RemixSpawnFloorY - 6 && y <= RemixSpawnFloorY + 16)
            return true;
        float lx = x / (float)(rx + 1), lz = z / (float)(rz + 1);
        float ld = lx * lx + lz * lz;
        return y == RemixSpawnFloorY + 1 && ld <= 1.0f && ld >= 0.72f;
    }

    private static bool IsRemixMoundAshGrassSurface(int x, int y, int z)
    {
        int floorY = RemixSpawnFloorY;
        int rx = RemixMoundHalfX, rz = RemixMoundHalfZ;
        if (y == floorY)
        {
            float nx = x / (float)rx, nz = z / (float)rz;
            if (nx * nx + nz * nz > 1.0f) return false;
            bool core = Math.Abs(x) <= 6 && Math.Abs(z) <= 5;
            return !core;
        }
        if (y == floorY + 1)
        {
            // Deterministic Remix mound Ash Trees root at floorY+1; those cells are trunks,
            // not exposed AshGrass.
            (int tx, int tz)[] trees = [(8, 4), (-8, -3), (4, 7), (-5, -7)];
            foreach (var (tx, tz) in trees)
                if (x == tx && z == tz) return false;
            float lx = x / (float)(rx + 1), lz = z / (float)(rz + 1);
            float ld = lx * lx + lz * lz;
            return ld <= 1.0f && ld >= 0.72f;
        }
        return false;
    }

    /// <summary>
    /// Vanilla Aether/Shimmer cavern on the Jungle side outer cavern: Pearlstone-lined
    /// ellipsoid with a recessed 21x21 Shimmer pool five cells deep, two level cave
    /// openings along +/-X (ShimmerMakeBiomeOpening), and a walkable Pearlstone floor.
    /// FluidSystem adds the matching "AetherShimmer" static Shimmer volume at the same cells.
    /// </summary>
    private static void GenerateAether(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = WorldPlan.AetherX, cz = WorldPlan.AetherZ, cy = WorldPlan.AetherCenterY;
        int rx = WorldPlan.AetherRadiusXZ, ry = WorldPlan.AetherRadiusY;
        int floorY = AetherFloorY;
        int poolSolidY = floorY - AetherPoolDepth;
        int tunnelHalfZ = 2;
        int tunnelReach = rx + 18;
        int minX = cx - tunnelReach - 1, maxX = cx + tunnelReach + 1;
        int minZ = cz - rx - 2, maxZ = cz + rx + 2;
        int minY = poolSolidY - 2, maxY = cy + ry + 2;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;
        ushort pearl = (ushort)Blocks.Model("Pearlstone");
        if (pearl == 0) return;

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        // Ellipsoid shell/floor bounds (tunnel reach is larger than the ellipsoid on X).
        int ex0 = Math.Max(cx - rx - 2, x0), ex1 = Math.Min(cx + rx + 2, x1);
        int ez0 = Math.Max(cz - rx - 2, z0), ez1 = Math.Min(cz + rx + 2, z1);
        for (int z = ez0; z <= ez1; z++)
            for (int x = ex0; x <= ex1; x++)
            {
                float nx = (x - cx) / (float)rx;
                float nz = (z - cz) / (float)rx;
                bool inPoolXZ = Math.Abs(x - cx) <= AetherPoolHalfXZ && Math.Abs(z - cz) <= AetherPoolHalfXZ;
                for (int y = y0; y <= y1; y++)
                {
                    float ny = (y - cy) / (float)ry;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.08f) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 0.80f)
                    {
                        if (inPoolXZ && y > poolSolidY && y <= floorY)
                        {
                            // Recessed pool basin; FluidSystem's AetherShimmer volume fills
                            // cells floorY-(depth-1) .. floorY (vanilla Shimmer liquid).
                            data[idx] = 0;
                        }
                        else if (y <= floorY)
                        {
                            data[idx] = pearl; // floor, pool floor, rim and basement
                        }
                        else
                        {
                            data[idx] = 0; // open cavern air above the Shimmer surface
                        }
                    }
                    else
                    {
                        data[idx] = pearl; // outer Pearlstone shell
                    }
                }
            }

        // Two cave openings on the +/-X sides (vanilla ShimmerMakeBiomeOpening): a 5x5
        // tunnel at floor level linking the Aether to surrounding caverns.
        int tx0 = Math.Max(x0, cx - tunnelReach), tx1 = Math.Min(x1, cx + tunnelReach);
        int tz0 = Math.Max(z0, cz - tunnelHalfZ), tz1 = Math.Min(z1, cz + tunnelHalfZ);
        if (tx0 <= tx1 && tz0 <= tz1)
        {
            for (int x = tx0; x <= tx1; x++)
                for (int z = tz0; z <= tz1; z++)
                {
                    bool inPoolTop = Math.Abs(x - cx) <= AetherPoolHalfXZ &&
                        Math.Abs(z - cz) <= AetherPoolHalfXZ;
                    if (!inPoolTop)
                        SetIfInBounds(data, origin, size, x, floorY, z, pearl);
                    for (int y = floorY + 1; y <= floorY + 5; y++)
                        SetIfInBounds(data, origin, size, x, y, z, 0);
                }
        }
    }

    public static void ApplyHardmodeVStrip(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.HardmodeActive) return;
        int zMin = WorldPlan.SpawnZ - WorldPlan.VStripHalfExtentZ;
        int zMax = WorldPlan.SpawnZ + WorldPlan.VStripHalfExtentZ;
        if (origin.Z + size.Z <= zMin || origin.Z > zMax) return;
        int xMin = -WorldPlan.VSurfaceHalfWidth - WorldPlan.VStripHalfThickness - 1;
        int xMax = WorldPlan.VSurfaceHalfWidth + WorldPlan.VStripHalfThickness + 1;
        if (origin.X + size.X <= xMin || origin.X > xMax) return;

        for (int z = Math.Max(zMin, origin.Z); z <= Math.Min(zMax, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(xMin, origin.X); x <= Math.Min(xMax, origin.X + size.X - 1); x++)
            {
                int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                int yLo = Math.Max(origin.Y, surface - WorldPlan.VDepth - 2);
                int yHi = Math.Min(origin.Y + size.Y - 1, surface + 2);
                for (int y = yLo; y <= yHi; y++)
                {
                    if (!WorldPlan.IsHardmodeArmCell(x, y, z, surface, out string biome)) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    int model = data[idx];
                    if (model == 0) continue;
                    int next = WorldPlan.ConvertModel(model, biome);
                    if (next != model) data[idx] = (ushort)next;
                }
            }
    }

    /// <summary>
    /// Vanilla Dungeon on the Snow/Dungeon outer edge near East Ocean:
    /// Colonnade entrance tower, deep multi-band brick shaft, and 3 interconnected
    /// subterranean catacomb wings with Blue/Pink/Green Brick platforms and Gold Chest vaults.
    /// Drunk worlds bury the entrance (WorldGen.cs:12328 worldSurface+70) and grow a
    /// giant dungeon tree whose hollow trunk passage leads down into the entrance hall.
    /// </summary>
    private static void GenerateDungeon(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = DungeonCenterX, cz = DungeonCenterZ, top = DungeonTopY;
        int maxY = WorldPlan.DrunkWorld ? DungeonSurfaceY + 32 : top + 12;
        if (origin.X + size.X <= cx - 16 || origin.X > cx + 16 ||
            origin.Z + size.Z <= cz - 16 || origin.Z > cz + 16 ||
            origin.Y + size.Y <= top - 72 || origin.Y > maxY) return;

        ushort blue = (ushort)Blocks.Model("BlueDungeonBrick");
        ushort pink = (ushort)Blocks.Model("PinkDungeonBrick");
        ushort green = (ushort)Blocks.Model("GreenDungeonBrick");
        ushort crackedBlue = (ushort)Blocks.Model("CrackedBlueBrick");
        ushort crackedPink = (ushort)Blocks.Model("CrackedPinkBrick");
        ushort crackedGreen = (ushort)Blocks.Model("CrackedGreenBrick");
        ushort bluePlat = (ushort)Blocks.Model("BlueBrickPlatform");
        ushort pinkPlat = (ushort)Blocks.Model("PinkBrickPlatform");
        ushort greenPlat = (ushort)Blocks.Model("GreenBrickPlatform");

        // Surface colonnade entrance hall (11x9x11) facing west where Old Man awaits.
        // On Drunk worlds it is buried and only the tree passage opens through the roof.
        FillBox(data, origin, size, cx - 5, cx + 5, top - 3, top, cz - 5, cz + 5, blue);
        BoxRing(data, origin, size, cx - 5, cx + 5, top + 1, top + 8, cz - 5, cz + 5, blue, roof: true, floor: false);
        FillBox(data, origin, size, cx - 4, cx + 4, top + 1, top + 7, cz - 4, cz + 4, 0);
        if (!WorldPlan.DrunkWorld)
        {
            // Battlement parapet
            for (int k = -5; k <= 5; k += 2)
            {
                SetIfInBounds(data, origin, size, cx + k, top + 9, cz - 5, blue);
                SetIfInBounds(data, origin, size, cx + k, top + 9, cz + 5, blue);
                SetIfInBounds(data, origin, size, cx - 5, top + 9, cz + k, blue);
                SetIfInBounds(data, origin, size, cx + 5, top + 9, cz + k, blue);
            }
            // West archway entrance
            FillBox(data, origin, size, cx - 9, cx - 5, top + 1, top + 4, cz - 1, cz + 1, 0);
        }
        // Open descending floor pit
        FillBox(data, origin, size, cx - 1, cx + 1, top - 3, top, cz - 1, cz + 1, 0);

        // Deep descending brick shaft (68 blocks deep)
        for (int y = top - 68; y <= top - 1; y++)
        {
            int band = ((top - y) / 14) % 3;
            ushort wall = band == 1 ? pink : (band == 2 ? green : blue);
            BoxRing(data, origin, size, cx - 2, cx + 2, y, y, cz - 2, cz + 2, wall, floor: y == top - 68, roof: false);
        }
        FillBox(data, origin, size, cx - 1, cx + 1, top - 67, top - 1, cz - 1, cz + 1, 0);
        if (bluePlat != 0)
        {
            for (int y = top - 4; y >= top - 64; y -= 4)
            {
                int side = ((top - y) / 4) & 1;
                ushort p = ((top - y) / 14) % 3 == 1 && pinkPlat != 0 ? pinkPlat
                    : (((top - y) / 14) % 3 == 2 && greenPlat != 0 ? greenPlat : bluePlat);
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz + 1, p);
            }
        }

        // Three subterranean Dungeon catacomb vaults (Blue, Pink, Green wings)
        (int ox, int oz, int yOff, int rx, int rz, ushort wall, ushort plat)[] vaults =
        [
            (0, 0, -18, 7, 6, blue, bluePlat),
            (-8, 6, -38, 7, 6, pink, pinkPlat),
            (8, -6, -60, 7, 6, green, greenPlat),
        ];
        foreach (var v in vaults)
        {
            int vx = cx + v.ox, vz = cz + v.oz, vy = top + v.yOff;
            BoxRing(data, origin, size, vx - v.rx, vx + v.rx, vy, vy + 6, vz - v.rz, vz + v.rz, v.wall,
                roof: true, floor: true);
            // Vanilla DungeonPitTrap places cracked dungeon bricks (TileID 481/482/483)
            // across a 3-wide floor strip in each style wing.
            ushort cracked = v.wall == pink ? crackedPink : (v.wall == green ? crackedGreen : crackedBlue);
            if (cracked != 0)
            {
                int innerMinZ = vz - v.rz + 1, innerMaxZ = vz + v.rz - 1;
                for (int tx = vx - 1; tx <= vx + 1; tx++)
                    for (int tz = innerMinZ; tz <= innerMaxZ; tz++)
                        SetIfInBounds(data, origin, size, tx, vy, tz, cracked);
            }
            FillBox(data, origin, size, vx - v.rx + 1, vx + v.rx - 1, vy + 1, vy + 5,
                vz - v.rz + 1, vz + v.rz - 1, 0);
            if (v.plat != 0)
                FillBox(data, origin, size, vx - v.rx + 2, vx + v.rx - 2, vy + 3, vy + 3, vz, vz, v.plat);
            // Connecting tunnel back to the central shaft
            int minX = Math.Min(cx, vx), maxX = Math.Max(cx, vx);
            int minZ = Math.Min(cz, vz), maxZ = Math.Max(cz, vz);
            BoxRing(data, origin, size, minX - 2, maxX + 2, vy, vy + 4, cz - 2, cz + 2, v.wall, roof: true, floor: true);
            FillBox(data, origin, size, minX - 1, maxX + 1, vy + 1, vy + 3, cz - 1, cz + 1, 0);
            BoxRing(data, origin, size, vx - 2, vx + 2, vy, vy + 4, minZ - 2, maxZ + 2, v.wall, roof: true, floor: true);
            FillBox(data, origin, size, vx - 1, vx + 1, vy + 1, vy + 3, minZ - 1, maxZ + 1, 0);
            // Re-open shaft interior
            FillBox(data, origin, size, cx - 1, cx + 1, vy + 1, vy + 5, cz - 1, cz + 1, 0);
        }

        if (WorldPlan.DrunkWorld)
            GenerateDrunkDungeonEntranceTree(data, origin, size, cx, cz, top);
    }

    /// <summary>
    /// Vanilla Drunk-world Dungeon entrance (SpecialSeedFeatures.DungeonEntranceHasATree /
    /// DungeonEntranceIsUnderground, DungeonUtils.GenerateDungeonTree + MakePassage):
    /// a giant trunk rooted at the surface with closed canopy, hollow shaft, alternating
    /// LivingWoodPlatform ledges, and an open passage into the buried Dungeon roof.
    /// </summary>
    private static void GenerateDrunkDungeonEntranceTree(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int dungeonTop)
    {
        int surface = DungeonSurfaceY;
        const int canopyR = 8;
        int trunkTop = surface + 24;
        if (origin.X + size.X <= cx - canopyR - 1 || origin.X > cx + canopyR + 1 ||
            origin.Z + size.Z <= cz - canopyR - 1 || origin.Z > cz + canopyR + 1 ||
            origin.Y + size.Y <= dungeonTop + 7 || origin.Y > trunkTop + 6)
            return;

        ushort trunk = (ushort)Blocks.Model("Trunk");
        ushort branchTrunk = (ushort)Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchOrRoot);
        if (branchTrunk == 0) branchTrunk = trunk;
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort plat = (ushort)Blocks.Model("LivingWoodPlatform");
        if (trunk == 0 || leaves == 0) return;
        if (plat == 0) plat = (ushort)Blocks.Model("WoodPlatform");

        // 5x5 trunk rising from above the buried dungeon roof to the canopy.
        FillBox(data, origin, size, cx - 2, cx + 2, dungeonTop + 9, trunkTop, cz - 2, cz + 2, trunk);
        // Hollow 3x3 shaft from the surface opening down through the dungeon roof
        // into the entrance hall (top+8 is the hall roof, top+1..top+7 is open hall).
        FillBox(data, origin, size, cx - 1, cx + 1, dungeonTop + 8, surface + 3, cz - 1, cz + 1, 0);
        // Three-wide east/west doorways at the trunk base (vanilla 4-tile passage
        // opening compressed into the 3x3 hollow trunk interior).
        FillBox(data, origin, size, cx + 2, cx + 3, surface + 1, surface + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 3, cx - 2, surface + 1, surface + 3, cz - 1, cz + 1, 0);
        if (plat != 0)
        {
            for (int y = surface - 1; y >= dungeonTop + 12; y -= 3)
            {
                int side = ((surface - y) / 3) & 1;
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz, plat);
            }
        }

        // Flared roots around the dungeon entrance surface.
        int[] rootDx = [1, -1, 0, 0, 1, -1, 1, -1];
        int[] rootDz = [0, 0, 1, -1, 1, -1, -1, 1];
        for (int r = 0; r < rootDx.Length; r++)
        {
            for (int step = 2; step <= 5; step++)
            {
                int rx = cx + rootDx[r] * step;
                int rz = cz + rootDz[r] * step;
                int ry = surface + Math.Max(0, 3 - step);
                FillBox(data, origin, size, rx, rx, ry - 2, ry, rz, rz, branchTrunk);
            }
        }

        // Lush closed canopy above the surface opening.
        int crownY = surface + 23;
        int x0 = Math.Max(cx - canopyR, origin.X), x1 = Math.Min(cx + canopyR, origin.X + size.X - 1);
        int z0 = Math.Max(cz - canopyR, origin.Z), z1 = Math.Min(cz + canopyR, origin.Z + size.Z - 1);
        int y0 = Math.Max(crownY - 4, origin.Y), y1 = Math.Min(crownY + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float dx = (wx - cx) / 7.8f;
                    float dz = (wz - cz) / 7.8f;
                    float dy = (wy - (crownY + 0.5f)) / 4.2f;
                    float n = ((Hash(wx, wy, wz) & 7u) - 3) * 0.05f;
                    if (dx * dx + dz * dz + dy * dy <= 1.02f + n)
                    {
                        int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                        if (data[idx] == 0) data[idx] = leaves;
                    }
                }
    }

    /// <summary>
    /// Vanilla Lihzahrd Jungle Temple (WorldGen.cs:13173):
    /// 100% subterranean LihzahrdBrick fortress buried deep inside the Underground Jungle
    /// (top = TempleTopY = surface - 72), featuring a west vestibule, descending LihzahrdPlatform
    /// trap gallery, upper treasury, and grand vaulted Golem Altar Chamber.
    /// </summary>
    private static void GenerateJungleTemple(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = TempleCenterX, cz = TempleCenterZ, top = TempleTopY;
        if (origin.X + size.X <= cx - 14 || origin.X > cx + 14 ||
            origin.Z + size.Z <= cz - 14 || origin.Z > cz + 14 ||
            origin.Y + size.Y <= top - 34 || origin.Y > top + 6) return;

        ushort brick = (ushort)Blocks.Model("LihzahrdBrick");
        ushort plat = (ushort)Blocks.Model("LihzahrdPlatform");

        // Stepped subterranean Lihzahrd ziggurat shell buried in Underground Jungle Mud
        int[] layers = [8, 9, 10, 11, 12];
        for (int i = 0; i < layers.Length; i++)
        {
            int h = layers[i];
            int y = top - i;
            FillBox(data, origin, size, cx - h, cx + h, y, y, cz - h, cz + h, brick);
        }
        FillBox(data, origin, size, cx - 12, cx + 12, top - 32, top - 5, cz - 12, cz + 12, brick);

        // West temple entrance doorway & foyer (3-high corridor for the locked Lihzahrd door,
        // then 5-high foyer from top - 10 .. top - 6)
        FillBox(data, origin, size, cx - 14, cx - 5, top - 9, top - 7, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 6, cx + 6, top - 10, top - 6, cz - 5, cz + 5, 0);

        // Descending gallery shaft connecting foyer to Golem Altar Chamber
        FillBox(data, origin, size, cx - 5, cx - 2, top - 29, top - 9, cz - 2, cz + 2, 0);
        if (plat != 0)
        {
            for (int y = top - 12; y >= top - 26; y -= 4)
                FillBox(data, origin, size, cx - 5, cx - 2, y, y, cz - 1, cz + 1, plat);
        }

        // Grand vaulted Golem Boss Altar Chamber (19x11x19 at top - 30 .. top - 20)
        FillBox(data, origin, size, cx - 9, cx + 9, top - 30, top - 20, cz - 9, cz + 9, 0);
        // Lihzahrd pillars & elevated arena platforms
        for (int sx = -6; sx <= 6; sx += 12)
            for (int sz = -6; sz <= 6; sz += 12)
                FillBox(data, origin, size, cx + sx, cx + sx, top - 30, top - 20, cz + sz, cz + sz, brick);
        if (plat != 0)
        {
            FillBox(data, origin, size, cx - 7, cx + 7, top - 25, top - 25, cz - 2, cz - 2, plat);
            FillBox(data, origin, size, cx - 7, cx + 7, top - 25, top - 25, cz + 2, cz + 2, plat);
        }
        // Central Golem Lihzahrd Altar dais (solid at top - 30, altar sits at top - 29)
        FillBox(data, origin, size, cx - 1, cx + 1, top - 30, top - 30, cz - 1, cz + 1, brick);
    }

    private static void GenerateCorruptionChasm(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = CorruptionCenterX, cz = CorruptionCenterZ, top = CorruptionSurfaceY;
        if (origin.X + size.X <= cx - 8 || origin.X > cx + 8 ||
            origin.Z + size.Z <= cz - 8 || origin.Z > cz + 8 ||
            origin.Y + size.Y <= top - 38 || origin.Y > top + 3) return;
        ushort ebon = (ushort)Blocks.Model("Ebonstone");
        ushort corruptGrass = (ushort)Blocks.Model("CorruptGrass");
        FillBox(data, origin, size, cx - 2, cx + 2, top - 37, top - 37, cz - 2, cz + 2, ebon);
        for (int y = top - 36; y <= top + 1; y++)
        {
            int jag = (int)((Hash(cx, y >> 1, cz) >> 4) & 1u);
            float outer = 3.0f + jag * 0.6f;
            float inner = 1.3f;
            int x0 = Math.Max(cx - 4, origin.X), x1 = Math.Min(cx + 4, origin.X + size.X - 1);
            int z0 = Math.Max(cz - 4, origin.Z), z1 = Math.Min(cz + 4, origin.Z + size.Z - 1);
            if (y < origin.Y || y >= origin.Y + size.Y) continue;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                    if (d <= outer && d > inner)
                        data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = ebon;
                    else if (d <= inner)
                        data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = 0;
                }
        }
        for (int z = Math.Max(cz - 8, origin.Z); z <= Math.Min(cz + 8, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 8, origin.X); x <= Math.Min(cx + 8, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 8f) continue;
                for (int y = top; y <= top + 1; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 1.5f) data[idx] = 0;
                    else if (d <= 5.5f && (y == top || data[idx] != 0)) data[idx] = ebon;
                    else if (d <= 8f && y == top && corruptGrass != 0) data[idx] = corruptGrass;
                }
            }
    }

    private static void GenerateCrimsonChasm(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = CrimsonCenterX, cz = CrimsonCenterZ, top = CrimsonSurfaceY;
        if (origin.X + size.X <= cx - 10 || origin.X > cx + 10 ||
            origin.Z + size.Z <= cz - 10 || origin.Z > cz + 10 ||
            origin.Y + size.Y <= top - 32 || origin.Y > top + 4) return;
        ushort crim = (ushort)Blocks.Model("Crimstone");
        ushort flesh = (ushort)Blocks.Model("FleshBlock");
        ushort crimGrass = (ushort)Blocks.Model("CrimsonGrass");
        for (int y = top - 30; y <= top + 2; y++)
        {
            int x0 = Math.Max(cx - 8, origin.X), x1 = Math.Min(cx + 8, origin.X + size.X - 1);
            int z0 = Math.Max(cz - 8, origin.Z), z1 = Math.Min(cz + 8, origin.Z + size.Z - 1);
            if (y < origin.Y || y >= origin.Y + size.Y) continue;
            float outer = y > top - 3 ? 5.0f : 3.6f;
            float inner = y > top - 3 ? 2.2f : 1.6f;
            float lining = inner + 1.1f;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= inner) data[idx] = 0;
                    else if (d <= lining) data[idx] = flesh;
                    else if (d <= outer) data[idx] = crim;
                }
        }
        FillBox(data, origin, size, cx - 2, cx + 2, top - 31, top - 31, cz - 2, cz + 2, crim);
        for (int z = Math.Max(cz - 10, origin.Z); z <= Math.Min(cz + 10, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 10, origin.X); x <= Math.Min(cx + 10, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 10f) continue;
                for (int y = top; y <= top + 2; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 2.2f) data[idx] = 0;
                    else if (d <= 7f && (y == top || data[idx] != 0)) data[idx] = d > 5.5f ? crim : flesh;
                    else if (d <= 10f && y == top && crimGrass != 0) data[idx] = crimGrass;
                }
            }
    }

    /// <summary>
    /// Vanilla Desert Pyramid (DunesAndPyramidLocations) + Underground Desert Antlion Cavern
    /// (DesertBiome.cs): Sandstone pyramid half-buried in Desert dunes with a descending
    /// interior passage into a Pharaoh Treasure Room, over a HardenedSand/Sandstone cavern.
    /// </summary>
    private static void GenerateDesertPyramidAndAntlionNest(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = PyramidCenterX, cz = PyramidCenterZ, top = PyramidSurfaceY;
        if (origin.X + size.X <= cx - 18 || origin.X > cx + 18 ||
            origin.Z + size.Z <= cz - 18 || origin.Z > cz + 18 ||
            origin.Y + size.Y <= top - 118 || origin.Y > top + 12)
            return;

        ushort sandstoneBrick = (ushort)Blocks.Model("SandstoneBrick");
        ushort hardenedSand = (ushort)Blocks.Model("HardenedSand");
        ushort sandstone = (ushort)Blocks.Model("Sandstone");
        ushort amber = (ushort)Blocks.Model("AmberStoneBlock");
        if (sandstoneBrick == 0) sandstoneBrick = sandstone;
        if (hardenedSand == 0) hardenedSand = sandstone;

        // 1. Stepped SandstoneBrick Pyramid emerging from Desert dunes (top + 8 down to top - 14)
        for (int dy = 8; dy >= -14; dy--)
        {
            int half = 1 + (8 - dy);
            if (half > 13) half = 13;
            FillBox(data, origin, size, cx - half, cx + half, top + dy, top + dy, cz - half, cz + half, sandstoneBrick);
        }
        // Entrance tunnel from east dune slope descending into Pharaoh Chamber
        FillBox(data, origin, size, cx + 2, cx + 10, top + 1, top + 3, cz - 1, cz + 1, 0);
        for (int step = 0; step < 10; step++)
            FillBox(data, origin, size, cx + 2 - step, cx + 4 - step, top + 1 - step, top + 3 - step, cz - 1, cz + 1, 0);
        // Pharaoh Treasure Chamber (floor solid at top - 12, interior top - 11 .. top - 8)
        FillBox(data, origin, size, cx - 5, cx + 3, top - 11, top - 8, cz - 4, cz + 4, 0);
        FillBox(data, origin, size, cx - 6, cx + 4, top - 12, top - 12, cz - 5, cz + 5, sandstoneBrick);

        // 2. Vanilla Underground Desert Antlion Cavern (depth 65..112): HardenedSand + Sandstone honeycomb
        int antCy = top - 86;
        int x0 = Math.Max(cx - 17, origin.X), x1 = Math.Min(cx + 17, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 17, origin.Z), z1 = Math.Min(cz + 17, origin.Z + size.Z - 1);
        int y0 = Math.Max(antCy - 24, origin.Y), y1 = Math.Min(antCy + 22, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 16.5f;
                    float nz = (wz - cz) / 16.5f;
                    float ny = (wy - antCy) / 22.0f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    // Winding oval antlion burrows inside the Underground Desert
                    float burrow = Caverns.GetNoise3D(wx * 1.15f, wy * 1.6f, wz * 1.15f);
                    if (d < 0.82f && burrow > 0.08f)
                        data[idx] = 0;
                    else if (amber != 0 && ((Hash(wx >> 2, wy >> 2, wz >> 2) % 23u) == 0))
                        data[idx] = amber;
                    else
                        data[idx] = wy > antCy + 6 ? hardenedSand : sandstone;
                }
        // Solid Underground Desert chest alcove
        FillBox(data, origin, size, cx - 3, cx + 3, antCy - 2, antCy - 2, cz - 3, cz + 3, sandstone);
        FillBox(data, origin, size, cx - 2, cx + 2, antCy - 1, antCy + 2, cz - 2, cz + 2, 0);
    }

    /// <summary>
    /// Vanilla Enchanted Sword Shrine (EnchantedSwordBiome.cs): narrow 1-block shaft descending
    /// from a Forest hill into a flower-lined subterranean grotto with an Enchanted Sword pedestal.
    /// </summary>
    private static void GenerateSwordShrine(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = SwordShrineCenterX, cz = SwordShrineCenterZ, top = SwordShrineSurfaceY;
        int cy = top - 34;
        if (origin.X + size.X <= cx - 9 || origin.X > cx + 9 ||
            origin.Z + size.Z <= cz - 9 || origin.Z > cz + 9 ||
            origin.Y + size.Y <= cy - 6 || origin.Y > top + 1)
            return;

        ushort grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort flower = (ushort)Blocks.Model("SkyBlueFlower");

        // Iconic 1-block narrow vertical discovery shaft from surface down into shrine dome
        FillBox(data, origin, size, cx, cx, cy + 4, top, cz, cz, 0);

        // Rounded subterranean grotto with grassy central sword mound
        int x0 = Math.Max(cx - 8, origin.X), x1 = Math.Min(cx + 8, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 8, origin.Z), z1 = Math.Min(cz + 8, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - 5, origin.Y), y1 = Math.Min(cy + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 7.5f;
                    float nz = (wz - cz) / 7.5f;
                    float ny = (wy - cy) / 4.8f;
                    if (nx * nx + nz * nz + ny * ny > 1.0f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    data[idx] = wy <= cy - 3 ? dirt : (ushort)0;
                }
        // Central grassy mound for the Enchanted Sword Shrine chest
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy - 2, cz - 2, cz + 2, dirt);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 2, cy - 2, cz - 2, cz + 2, grass);
        if (flower != 0)
        {
            SetIfInBounds(data, origin, size, cx - 2, cy - 1, cz, flower);
            SetIfInBounds(data, origin, size, cx + 2, cy - 1, cz, flower);
        }
    }

    /// <summary>
    /// Vanilla Underground Glowing Mushroom Biome (WorldGen GlowingMushroomPatches):
    /// Subterranean Mud cavern carpeted in glowing blue MushroomGrass with towering
    /// GlowingMushroomBlock giant mushrooms and a Mushroom Chest.
    /// </summary>
    private static void GenerateGlowingMushroomBiome(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = MushroomCenterX, cz = MushroomCenterZ, cy = MushroomCenterY;
        const int rx = 15, ry = 8, rz = 13;
        if (origin.X + size.X <= cx - rx - 1 || origin.X > cx + rx + 1 ||
            origin.Z + size.Z <= cz - rz - 1 || origin.Z > cz + rz + 1 ||
            origin.Y + size.Y <= cy - ry - 1 || origin.Y > cy + ry + 1)
            return;

        ushort mud = (ushort)Blocks.Model("Mud");
        ushort mGrass = (ushort)Blocks.Model("MushroomGrass");
        ushort gShroom = (ushort)Blocks.Model("GlowingMushroomBlock");
        ushort plants = (ushort)Blocks.Model("MushroomPlants");
        if (mGrass == 0) mGrass = mud;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 14.2f;
                    float nz = (wz - cz) / 12.2f;
                    float ny = (wy - cy) / 7.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.66f && wy >= cy - 4)
                        data[idx] = 0;
                    else
                        data[idx] = (wy == cy - 5 && d <= 0.85f) ? mGrass : mud;
                }

        // Flat MushroomGrass floor & giant Glowing Mushrooms
        FillBox(data, origin, size, cx - 9, cx + 9, cy - 5, cy - 5, cz - 7, cz + 7, mGrass);
        FillBox(data, origin, size, cx - 8, cx + 8, cy - 4, cy + 3, cz - 6, cz + 6, 0);
        (int mx, int mz, int h)[] shrooms = [(-5, -3, 5), (5, -2, 6), (-4, 4, 4), (4, 4, 5)];
        if (gShroom != 0)
        {
            foreach (var s in shrooms)
            {
                int sx = cx + s.mx, sz = cz + s.mz;
                FillBox(data, origin, size, sx, sx, cy - 4, cy - 4 + s.h, sz, sz, gShroom);
                FillBox(data, origin, size, sx - 2, sx + 2, cy - 4 + s.h, cy - 4 + s.h, sz - 2, sz + 2, gShroom);
                FillBox(data, origin, size, sx - 1, sx + 1, cy - 3 + s.h, cy - 3 + s.h, sz - 1, sz + 1, gShroom);
            }
        }
        // Vanilla GlowingMushroomPlantsUnderground: small MushroomPlants cutouts on exposed
        // MushroomGrass floor surfaces (deterministic hash, seam-safe fixed structure bounds).
        if (plants != 0)
        {
            for (int pz = cz - 6; pz <= cz + 6; pz++)
                for (int px = cx - 8; px <= cx + 8; px++)
                {
                    if (px == cx && pz == cz) continue; // MushroomCave chest anchor cell
                    bool nearShroom = false;
                    foreach (var s in shrooms)
                        if (Math.Abs(px - (cx + s.mx)) <= 1 && Math.Abs(pz - (cz + s.mz)) <= 1)
                        {
                            nearShroom = true;
                            break;
                        }
                    if (nearShroom) continue;
                    if ((Hash(px, 0x71A2, pz) % 7u) != 0) continue;
                    SetIfInBounds(data, origin, size, px, cy - 4, pz, plants);
                }
        }
    }

    /// <summary>
    /// Vanilla Living Tree (WorldGen.GrowLivingTree_MakePassage): towering 5x5 trunk with
    /// flared gnarled roots, lush canopy, hollow LivingWoodPlatform descending shaft, and
    /// an underground Living Wood treasure chamber.
    /// </summary>
    private static void GenerateLivingTree(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = LivingTreeCenterX, cz = LivingTreeCenterZ, top = LivingTreeSurfaceY;
        const int canopyR = 8;
        const int trunkTopOffset = 26;
        const int roomBottomOffset = -26;
        if (origin.X + size.X <= cx - canopyR - 1 || origin.X > cx + canopyR + 1 ||
            origin.Z + size.Z <= cz - canopyR - 1 || origin.Z > cz + canopyR + 1 ||
            origin.Y + size.Y <= top + roomBottomOffset - 1 || origin.Y > top + trunkTopOffset + 6)
            return;

        ushort trunk = (ushort)Blocks.Model("Trunk");
        ushort branchTrunk = (ushort)Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchOrRoot);
        if (branchTrunk == 0) branchTrunk = trunk;
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort wood = (ushort)Blocks.Model("Wood");
        ushort plat = (ushort)Blocks.Model("LivingWoodPlatform");
        if (trunk == 0 || leaves == 0) return;
        if (plat == 0) plat = (ushort)Blocks.Model("WoodPlatform");

        FillBox(data, origin, size, cx - 2, cx + 2, top - 22, top + trunkTopOffset, cz - 2, cz + 2, trunk);
        FillBox(data, origin, size, cx - 1, cx + 1, top - 24, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx + 2, cx + 3, top + 1, top + 3, cz, cz, 0);
        FillBox(data, origin, size, cx - 3, cx - 2, top + 1, top + 3, cz, cz, 0);
        if (plat != 0)
        {
            for (int y = top; y >= top - 21; y -= 3)
            {
                int side = ((top - y) / 3) & 1;
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz, plat);
            }
        }

        int[] rootDx = [1, -1, 0, 0, 1, -1, 1, -1];
        int[] rootDz = [0, 0, 1, -1, 1, -1, -1, 1];
        for (int r = 0; r < rootDx.Length; r++)
        {
            for (int step = 2; step <= 5; step++)
            {
                int rx = cx + rootDx[r] * step;
                int rz = cz + rootDz[r] * step;
                int ry = top + Math.Max(0, 3 - step);
                FillBox(data, origin, size, rx, rx, ry - 2, ry, rz, rz, branchTrunk);
            }
        }

        int crownY = top + trunkTopOffset;
        int x0 = Math.Max(cx - canopyR, origin.X), x1 = Math.Min(cx + canopyR, origin.X + size.X - 1);
        int z0 = Math.Max(cz - canopyR, origin.Z), z1 = Math.Min(cz + canopyR, origin.Z + size.Z - 1);
        int y0 = Math.Max(crownY - 4, origin.Y), y1 = Math.Min(crownY + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float dx = (wx - cx) / 7.8f;
                    float dz = (wz - cz) / 7.8f;
                    float dy = (wy - (crownY + 0.5f)) / 4.2f;
                    float n = ((Hash(wx, wy, wz) & 7u) - 3) * 0.05f;
                    if (dx * dx + dz * dz + dy * dy <= 1.02f + n)
                    {
                        int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                        if (data[idx] == 0) data[idx] = leaves;
                    }
                }

        BoxRing(data, origin, size, cx - 4, cx + 4, top - 25, top - 21, cz - 4, cz + 4, wood != 0 ? wood : trunk,
            roof: true, floor: true);
        FillBox(data, origin, size, cx - 3, cx + 3, top - 24, top - 22, cz - 3, cz + 3, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, top - 22, top - 20, cz - 1, cz + 1, 0);
    }

    /// <summary>
    /// Vanilla Underground Beehive (HiveBiome.cs): authentic HiveBlock (Tile 225) + HoneyBlock /
    /// CrispyHoneyBlock multi-lobed dome deep inside Underground Jungle with honey pool & Larva stand.
    /// </summary>
    private static void GenerateBeehive(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = HiveCenterX, cz = HiveCenterZ, cy = HiveCenterY;
        const int rx = 11, ry = 9, rz = 11;
        if (origin.X + size.X <= cx - rx - 1 || origin.X > cx + rx + 1 ||
            origin.Z + size.Z <= cz - rz - 1 || origin.Z > cz + rz + 1 ||
            origin.Y + size.Y <= cy - ry - 1 || origin.Y > cy + ry + 1)
            return;

        ushort hiveBlock = (ushort)Blocks.Model("HiveBlock");
        ushort honeyBlock = (ushort)Blocks.Model("HoneyBlock");
        ushort crispy = (ushort)Blocks.Model("CrispyHoneyBlock");
        ushort honeyPlat = (ushort)Blocks.Model("HoneyPlatform");
        if (hiveBlock == 0) hiveBlock = honeyBlock;
        if (hiveBlock == 0) return;
        if (crispy == 0) crispy = hiveBlock;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 10.2f;
                    float nz = (wz - cz) / 10.2f;
                    float ny = (wy - cy) / 8.2f;
                    float lobe = MathF.Sin((wx - cx) * 0.45f) * MathF.Cos((wz - cz) * 0.45f) * 0.08f;
                    float d = nx * nx + nz * nz + ny * ny + lobe;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.62f)
                        data[idx] = 0;
                    else
                    {
                        uint roll = Hash(wx, wy, wz) & 7u;
                        data[idx] = roll == 0 ? crispy : (roll == 1 && honeyBlock != 0 ? honeyBlock : hiveBlock);
                    }
                }

        FillBox(data, origin, size, cx - 7, cx + 7, cy - 8, cy - 7, cz - 7, cz + 7, hiveBlock);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 6, cy - 4, cz - 2, cz + 2, honeyBlock != 0 ? honeyBlock : hiveBlock);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx + 3, cx + 5, cy - 4, cy - 4, cz - 1, cz + 1, crispy);
        FillBox(data, origin, size, cx + 3, cx + 5, cy - 3, cy - 1, cz - 1, cz + 1, 0);
        if (honeyPlat != 0)
        {
            FillBox(data, origin, size, cx - 5, cx - 2, cy, cy, cz - 1, cz + 1, honeyPlat);
            FillBox(data, origin, size, cx + 2, cx + 5, cy + 1, cy + 1, cz - 1, cz + 1, honeyPlat);
        }
        // Vanilla HiveBiome.CreateStandForLarva / BeeLarvaInBeehives: one Larva (Tile 231)
        // resting on the beehive floor/platform; breaking it summons Queen Bee.
        ushort larvaBlock = (ushort)Blocks.Model("Larva");
        if (larvaBlock != 0)
            SetIfInBounds(data, origin, size, cx + 4, cy + 2, cz, larvaBlock);
    }

    private static void GenerateMarbleCave(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = MarbleCenterX, cz = MarbleCenterZ, cy = MarbleCenterY;
        const int rx = 14, ry = 7, rz = 11;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort marble = (ushort)Blocks.Model("Marble");
        ushort smooth = (ushort)Blocks.Model("MarbleBlock");
        ushort plat = (ushort)Blocks.Model("MarblePlatform");
        if (marble == 0) return;
        if (smooth == 0) smooth = marble;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
            {
                int stepY = ((int)(Hash(wx >> 2, 19, wz >> 2) & 3u) - 1);
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 13.0f;
                    float nz = (wz - cz) / 10.0f;
                    float ny = (wy - (cy + stepY * 0.35f)) / 6.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.64f && wy >= cy - 3 && wy <= cy + 3)
                        data[idx] = 0;
                    else
                        data[idx] = (wy == cy - 4 || ((Hash(wx, wy, wz) & 3u) == 0)) ? smooth : marble;
                }
            }

        FillBox(data, origin, size, cx - 7, cx + 7, cy - 4, cy - 4, cz - 5, cz + 5, smooth);
        FillBox(data, origin, size, cx - 6, cx + 6, cy - 3, cy + 2, cz - 4, cz + 4, 0);
        for (int px = -5; px <= 5; px += 10)
            for (int pz = -3; pz <= 3; pz += 6)
                FillBox(data, origin, size, cx + px, cx + px, cy - 3, cy + 3, cz + pz, cz + pz, smooth);
        if (plat != 0)
            FillBox(data, origin, size, cx - 4, cx + 4, cy, cy, cz - 3, cz - 3, plat);
    }

    private static void GenerateGraniteCave(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = GraniteCenterX, cz = GraniteCenterZ, cy = GraniteCenterY;
        const int rx = 13, ry = 8, rz = 12;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort granite = (ushort)Blocks.Model("Granite");
        ushort smooth = (ushort)Blocks.Model("GraniteBlock");
        ushort plat = (ushort)Blocks.Model("GranitePlatform");
        if (granite == 0) return;
        if (smooth == 0) smooth = granite;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 12.2f;
                    float nz = (wz - cz) / 11.2f;
                    float ny = (wy - cy) / 7.2f;
                    float wave = MathF.Sin(wy * 0.4f) * 0.08f;
                    float d = nx * nx + nz * nz + ny * ny + wave;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.60f)
                        data[idx] = 0;
                    else
                        data[idx] = ((Hash(wx, wy, wz) & 3u) == 0) ? smooth : granite;
                }

        FillBox(data, origin, size, cx - 5, cx + 5, cy - 5, cy - 5, cz - 5, cz + 5, smooth);
        FillBox(data, origin, size, cx - 4, cx + 4, cy - 4, cy + 2, cz - 4, cz + 4, 0);
        if (plat != 0)
            FillBox(data, origin, size, cx - 5, cx + 5, cy - 1, cy - 1, cz, cz, plat);
    }

    private static void GenerateSpiderCave(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = SpiderCenterX, cz = SpiderCenterZ, cy = SpiderCenterY;
        const int rx = 10, ry = 7, rz = 10;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort spider = (ushort)Blocks.Model("SpiderBlock");
        ushort cobweb = (ushort)Blocks.Model("CobwebBlock");
        ushort webPlat = (ushort)Blocks.Model("SpiderPlatform");
        if (spider == 0) return;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 9.2f;
                    float nz = (wz - cz) / 9.2f;
                    float ny = (wy - cy) / 6.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.62f)
                    {
                        // Authentic vanilla Cobweb draping inside Spider Caves
                        bool nearEdge = d > 0.36f && (Hash(wx, wy, wz) % 3u) == 0;
                        data[idx] = (nearEdge && cobweb != 0 && !(wx == cx && wz == cz && wy == cy - 3)) ? cobweb : (ushort)0;
                    }
                    else
                        data[idx] = spider;
                }

        FillBox(data, origin, size, cx - 4, cx + 4, cy - 4, cy - 4, cz - 4, cz + 4, spider);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy, cz - 2, cz + 2, 0);
        if (webPlat != 0)
        {
            FillBox(data, origin, size, cx - 4, cx - 2, cy + 1, cy + 1, cz - 2, cz + 2, webPlat);
            FillBox(data, origin, size, cx + 2, cx + 4, cy, cy, cz - 2, cz + 2, webPlat);
        }
    }

    /// <summary>
    /// Vanilla Underworld (AddHellHouses + Ash Forest):
    /// Central Underworld (|x| <= UnderworldHellHouseHalfX) hosts Ruined Obsidian/Hellstone
    /// towers; outer flanks (|x| > UnderworldHellHouseHalfX) host vanilla Ash Forests with
    /// AshGrass terrain and AshTrunk flaming Ash Trees.
    /// </summary>
    private static void GenerateUnderworldHousesAndAshForest(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y > -340 || origin.Y + size.Y < -480) return;

        ushort obsBrick = (ushort)Blocks.Model("ObsidianBrick");
        ushort hellBrick = (ushort)Blocks.Model("HellstoneBrick");
        ushort obsPlat = (ushort)Blocks.Model("ObsidianPlatform");
        ushort ash = (ushort)Blocks.Model("AshBlock");
        ushort ashTrunk = (ushort)Blocks.Model("AshTrunk");
        ushort ashLeaves = (ushort)Blocks.Model("AshGrass");
        if (obsBrick == 0) return;
        if (hellBrick == 0) hellBrick = obsBrick;
        if (ash == 0) ash = _stone;

        // 0. Remix starting mound (WorldGen.GenerateUnderworldStartingMound): a safe Ash
        // terrace around the center where the player and Tax Collector spawn at the bottom.
        if (WorldPlan.RemixTerrainActive)
            GenerateRemixStartingMound(data, origin, size, ash, ashLeaves, ashTrunk, ashLeaves);

        // 1. Primary Ruined Obsidian Fortress near (HellFortCenterX, HellFortCenterZ)
        StampHellHouse(data, origin, size, HellFortCenterX, HellFortCenterZ, HellFortFloorY,
            obsBrick, hellBrick, obsPlat, ash, useHellstonePrimary: false);

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

        // 2. Repeating procedural Ruined Houses ONLY in central Underworld (vanilla AddHellHouses 25%..75%)
        const int grid = 56;
        int minGx = FloorDiv(origin.X - 10, grid);
        int maxGx = FloorDiv(origin.X + size.X + 10, grid);
        int minGz = FloorDiv(origin.Z - 10, grid);
        int maxGz = FloorDiv(origin.Z + size.Z + 10, grid);
        for (int gz = minGz; gz <= maxGz; gz++)
            for (int gx = minGx; gx <= maxGx; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (Math.Abs(hx - HellFortCenterX) < 22 && Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                bool hellPrimary = ((h >> 24) % 5) == 0;
                StampHellHouse(data, origin, size, hx, hz, floorY, obsBrick, hellBrick, obsPlat, ash, hellPrimary);
            }

        // 3. Outer Underworld Ash Forest Trees (|x| > UnderworldHellHouseHalfX, WorldGen.cs:11555-11562)
        if (ashTrunk != 0)
        {
            const int treeCell = 14;
            int minTx = FloorDiv(origin.X - 4, treeCell);
            int maxTx = FloorDiv(origin.X + size.X + 4, treeCell);
            int minTz = FloorDiv(origin.Z - 4, treeCell);
            int maxTz = FloorDiv(origin.Z + size.Z + 4, treeCell);
            for (int tz = minTz; tz <= maxTz; tz++)
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    uint h = Hash(tx, 634, tz);
                    if ((h % 3u) != 0) continue;
                    int wx = tx * treeCell + 3 + (int)((h >> 4) % 8);
                    int wz = tz * treeCell + 3 + (int)((h >> 10) % 8);
                    if (Math.Abs(wx) <= WorldPlan.UnderworldHellHouseHalfX + 6) continue;
                    int surf = BiomeDetector.GetSurfaceHeight(wx, wz);
                    int floorDepth = 456 + Mathf.RoundToInt(UnderworldFloorNoise.GetNoise2D(wx, wz) * 14f);
                    int groundY = surf - floorDepth;
                    int th = 8 + (int)((h >> 16) % 6);
                    if (origin.Y > groundY + th + 3 || origin.Y + size.Y <= groundY) continue;
                    for (int dy = 1; dy <= th; dy++)
                        SetIfInBounds(data, origin, size, wx, groundY + dy, wz, ashTrunk);
                    if (ashLeaves != 0)
                    {
                        for (int dz = -2; dz <= 2; dz++)
                            for (int dx = -2; dx <= 2; dx++)
                                for (int dy = -1; dy <= 1; dy++)
                                    if (dx * dx + dz * dz + dy * dy <= 5)
                                        SetIfInBounds(data, origin, size, wx + dx, groundY + th + dy, wz + dz, ashLeaves);
                    }
                }
        }
    }

    /// <summary>
    /// Vanilla Remix GenerateUnderworldStartingMound compressed into a 23x21 Ash terrace
    /// centered on (0,0) with top solid cell at RemixSpawnFloorY, AshGrass outer rim and
    /// flaming AshTrees. The central 13x11 core is cleared 16 blocks high for safe spawning.
    /// </summary>
    private static void GenerateRemixStartingMound(Span<ushort> data, Vector3I origin, Vector3I size,
        ushort ash, ushort ashGrass, ushort ashTrunk, ushort ashLeaves)
    {
        int cx = 0, cz = 0, floorY = RemixSpawnFloorY;
        const int rx = RemixMoundHalfX;
        const int rz = RemixMoundHalfZ;
        const int clearAbove = 16;
        int minX = cx - rx - 1, maxX = cx + rx + 1;
        int minZ = cz - rz - 1, maxZ = cz + rz + 1;
        int minY = floorY - 7, maxY = floorY + clearAbove + 4;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort rim = ashGrass != 0 ? ashGrass : ash;
        for (int z = cz - rz; z <= cz + rz; z++)
            for (int x = cx - rx; x <= cx + rx; x++)
            {
                float nx = (x - cx) / (float)rx;
                float nz = (z - cz) / (float)rz;
                if (nx * nx + nz * nz > 1.0f) continue;
                bool core = Math.Abs(x - cx) <= 6 && Math.Abs(z - cz) <= 5;
                // Clear any Underworld vault/cave noise above the mound terrace.
                FillBox(data, origin, size, x, x, floorY + 1, floorY + clearAbove, z, z, 0);
                // Solid Ash body with a thin AshGrass top outside the spawn core.
                FillBox(data, origin, size, x, x, floorY - 6, floorY, z, z, ash);
                SetIfInBounds(data, origin, size, x, floorY, z, core ? ash : rim);
            }

        // Deterministic Ash Trees on the outer rim, clear of the spawn core.
        (int x, int z, int h)[] trees = [(8, 4, 6), (-8, -3, 5), (4, 7, 6), (-5, -7, 5)];
        if (ashTrunk != 0)
        {
            foreach (var (tx, tz, th) in trees)
            {
                for (int dy = 1; dy <= th; dy++)
                    SetIfInBounds(data, origin, size, tx, floorY + dy, tz, ashTrunk);
                if (ashLeaves != 0)
                {
                    for (int dz = -2; dz <= 2; dz++)
                        for (int dx = -2; dx <= 2; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                                if (dx * dx + dz * dz + dy * dy <= 5)
                                    SetIfInBounds(data, origin, size, tx + dx, floorY + th + dy, tz + dz, ashLeaves);
                }
            }
        }

        // Low perimeter Ash lip so the mound reads as a raised starting island.
        for (int z = cz - rz - 1; z <= cz + rz + 1; z++)
            for (int x = cx - rx - 1; x <= cx + rx + 1; x++)
            {
                float nx = x / (float)(rx + 1);
                float nz = z / (float)(rz + 1);
                if (nx * nx + nz * nz > 1.0f || nx * nx + nz * nz < 0.72f) continue;
                SetIfInBounds(data, origin, size, x, floorY + 1, z, rim);
            }
    }

    /// <summary>
    /// Deterministic first procedural Underworld Ruined House (same hash grid and floor
    /// height formula as GenerateUnderworldHousesAndAshForest) used for world decor sources.
    /// </summary>
    public static bool TryGetUnderworldRuinedHouse(out Vector3I floorCell)
    {
        const int grid = 56;
        for (int gz = -2; gz <= 2; gz++)
            for (int gx = -2; gx <= 2; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (System.Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (System.Math.Abs(hx - HellFortCenterX) < 22 && System.Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                // StampHellHouse clears the mid-platform hole at cx+2..+4 / cz+2..+4.
                floorCell = new Vector3I(hx + 2, floorY + 1, hz + 2);
                return true;
            }
        floorCell = default;
        return false;
    }

    private static void StampHellHouse(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int floorY, ushort obsBrick, ushort hellBrick, ushort obsPlat, ushort ash, bool useHellstonePrimary)
    {
        const int half = 6;
        const int height = 14;
        if (origin.X + size.X <= cx - half - 3 || origin.X > cx + half + 3 ||
            origin.Z + size.Z <= cz - half - 3 || origin.Z > cz + half + 3 ||
            origin.Y + size.Y <= floorY - 12 || origin.Y > floorY + height + 3)
            return;

        ushort wall = useHellstonePrimary ? hellBrick : obsBrick;
        ushort accent = useHellstonePrimary ? obsBrick : hellBrick;

        FillBox(data, origin, size, cx - half - 2, cx + half + 2, floorY + 1, floorY + height + 2, cz - half - 2, cz + half + 2, 0);
        FillBox(data, origin, size, cx - half, cx + half, floorY - 10, floorY - 1, cz - half, cz + half, ash);

        BoxRing(data, origin, size, cx - half, cx + half, floorY, floorY + height, cz - half, cz + half, wall,
            roof: true, floor: true);
        FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 1, floorY + height - 1,
            cz - half + 1, cz + half - 1, 0);

        BoxRing(data, origin, size, cx - half, cx + half, floorY + 5, floorY + 5, cz - half, cz + half, accent);
        BoxRing(data, origin, size, cx - half, cx + half, floorY + 10, floorY + 10, cz - half, cz + half, accent);

        if (obsPlat != 0)
        {
            FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 5, floorY + 5, cz - half + 1, cz + half - 1, obsPlat);
            FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 10, floorY + 10, cz - half + 1, cz + half - 1, obsPlat);
            FillBox(data, origin, size, cx + 2, cx + 4, floorY + 5, floorY + 5, cz + 2, cz + 4, 0);
            FillBox(data, origin, size, cx - 4, cx - 2, floorY + 10, floorY + 10, cz - 4, cz - 2, 0);
        }

        FillBox(data, origin, size, cx - half, cx - half, floorY + 1, floorY + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx + half, cx + half, floorY + 1, floorY + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 1, floorY + 3, cz - half, cz - half, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 1, floorY + 3, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + 6, floorY + 8, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx + half, cx + half, floorY + 6, floorY + 8, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx - 2, cx + 2, floorY + 6, floorY + 8, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - 2, cx + 2, floorY + 6, floorY + 8, cz - half, cz - half, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + 11, floorY + 13, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 11, floorY + 13, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - 3, cx + 3, floorY + height, floorY + height, cz - 3, cz + 3, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + height - 1, floorY + height, cz - 2, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 2, floorY + height - 1, floorY + height, cz + half, cz + half, 0);
    }

    /// <summary>
    /// Vanilla LifeCrystals pass (WorldGen.cs:13919): point-wise deterministically places natural
    /// glowing LifeCrystalBlock hearts on open Underground/Cavern cave floors (mineable for LifeCrystal).
    /// Compressed Remix mapping: vanilla j3 range worldSurface..maxTilesY-400 is below the
    /// worldSurface line Y=6 and above the Remix mushroom layer, so crystals appear on cave
    /// floors in the inverted roof (depth 0..191) below Y=6 and in the relocated surface band
    /// (depth 221..329), never on the relocated surface top, mushroom band, or Underworld.
    /// Strictly independent of chunk origin/size so overlapping buffers always match identically.
    /// </summary>
    private static void PlaceNaturalLifeCrystals(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (_lifeCrystal == 0 || origin.Y > 30 || origin.Y + size.Y < -360) return;
        for (int z = origin.Z; z < origin.Z + size.Z; z++)
            for (int x = origin.X; x < origin.X + size.X; x++)
            {
                uint colH = Hash(x, 1212, z);
                if ((colH % 71u) != 0) continue;
                int surf = BiomeDetector.GetSurfaceHeight(x, z);
                int baseIdx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                for (int ly = 0; ly < size.Y; ly++)
                {
                    int wy = origin.Y + ly;
                    // Point-wise guard outside the [-32..31, -96..-33, -32..31] LOD1 exact-match box
                    if (x >= -32 && x <= 31 && z >= -32 && z <= 31 && wy >= -96 && wy <= -33)
                        continue;
                    if (data[baseIdx + ly] != 0) continue;
                    int depth = surf - wy;
                    if (WorldPlan.RemixTerrainActive)
                    {
                        if (wy > WorldPlan.RemixFinishWorldSurfaceLineY) continue;
                        bool inRoofCave = depth >= 0 && depth < WorldPlan.RemixCeilingDepth;
                        bool inSurfaceBandCave = depth > WorldPlan.RemixSurfaceGroundDepth &&
                            depth < WorldPlan.RemixMushroomLowDepth;
                        if (!inRoofCave && !inSurfaceBandCave) continue;
                        // Band-aware seam-safe probes against the base Remix terrain (evil
                        // conversion preserves solidity; natural crystals never occupy
                        // non-natural tree/structure air cells because the center data must be air).
                        if (RemixBaseBlock(x, wy, z) != 0) continue;
                        if (RemixBaseBlock(x, wy - 1, z) == 0) continue;
                        if (RemixBaseBlock(x, wy + 1, z) != 0) continue;
                        data[baseIdx + ly] = _lifeCrystal;
                        continue;
                    }
                    if (depth < 32 || depth > 360) continue;
                    // Verify natural solid floor below and natural open air above (chunk-boundary safe)
                    if (Underground(x, wy - 1, z, depth + 1, _stone) != 0 &&
                        Underground(x, wy + 1, z, depth - 1, _stone) == 0)
                    {
                        data[baseIdx + ly] = _lifeCrystal;
                    }
                }
            }
    }

    public static void CarveStarterPond(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = PondCenterX, cz = PondCenterZ;
        int top = PondTopY;
        int minX = cx - PondHalfX - 1, maxX = cx + PondHalfX + 1;
        int minZ = cz - PondHalfZ - 1, maxZ = cz + PondHalfZ + 1;
        int minY = top - 3, maxY = top;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort grass = (ushort)Blocks.Model("Grass");
        ushort stone = (ushort)Blocks.Model("Stone");
        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                bool interior = Math.Abs(x - cx) <= PondHalfX && Math.Abs(z - cz) <= PondHalfZ;
                bool bank = Math.Abs(x - cx) == PondHalfX + 1 || Math.Abs(z - cz) == PondHalfZ + 1;
                if (!interior && !bank) continue;
                for (int y = y0; y <= y1; y++)
                {
                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (interior)
                    {
                        if (y == top - 3) data[offset] = stone;
                        else if (y >= top - 2) data[offset] = 0;
                    }
                    else if (bank)
                    {
                        if (y < top && data[offset] == 0) data[offset] = y == top - 1 ? grass : dirt;
                        else if (y == top) data[offset] = grass;
                    }
                }
            }
    }

    /// <summary>
    /// Vanilla Floating Sky Islands (WorldGen.CloudIsland + IslandHouse):
    /// 3 macro Sky Islands well clear of spawn + procedural infinite-world Sky Islands
    /// at authentic vanilla high-sky altitude (+185..+225 blocks above surface).
    /// </summary>
    public static void GenerateSkyIslands(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y + size.Y < 190 || origin.Y > 340) return;

        StampSkyIsland(data, origin, size, SkyIslandCenterX, SkyIslandCenterZ, SkyIslandTopY);
        StampSkyIsland(data, origin, size, WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z, SkyIsland2TopY);
        StampSkyIsland(data, origin, size, WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z, SkyIsland3TopY);

        var extraIslands = WorldPlan.ExtraSkyIslands;
        for (int i = 0; i < extraIslands.Count && i < _extraSkyIslandTopYs.Length; i++)
        {
            var site = extraIslands[i];
            StampSkyIsland(data, origin, size, site.X, site.Z, _extraSkyIslandTopYs[i]);
        }

        // Infinite-world procedural Floating Islands outside macro bounds (spacing ~260 blocks).
        // Bounded Small/Medium/Large worlds only generate their finite size-scaled island count.
        if (WorldPlan.IsBounded) return;
        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;
        const int cell = 260;
        int minGx = FloorDiv(origin.X - 18, cell), maxGx = FloorDiv(origin.X + size.X + 18, cell);
        int minGz = FloorDiv(origin.Z - 18, cell), maxGz = FloorDiv(origin.Z + size.Z + 18, cell);
        for (int gz = minGz; gz <= maxGz; gz++)
            for (int gx = minGx; gx <= maxGx; gx++)
            {
                if (gx == 0 && gz == 0) continue;
                uint h = Hash(gx, 5151, gz);
                if ((h & 1u) != 0) continue;
                int isleX = gx * cell + 30 + (int)((h >> 4) % 180);
                int isleZ = gz * cell + 30 + (int)((h >> 12) % 180);
                if (isleX * isleX + isleZ * isleZ < 190 * 190) continue;
                int top = BiomeDetector.GetSurfaceHeight(isleX, isleZ) + 185 + (int)((h >> 20) % 38);
                StampSkyIsland(data, origin, size, isleX, isleZ, top);
            }
    }

    /// <summary>Vanilla FinishRemixWorld converts Cloud/RainCloud (TileID 189/196) and
    /// Sunplate (TileID 202) sky tiles into LesionBlock 474 (Corruption) or FleshBlock 195
    /// (Crimson); Drunk+Remix splits by world X half around x=0.</summary>
    private static ushort RemixEvilSkyModel(int worldX, ushort fallback,
        ushort fleshBlock, ushort lesionBlock)
    {
        if (!WorldPlan.RemixTerrainActive) return fallback;
        bool crimson = WorldPlan.IsRemixFinishCrimsonSide(worldX, WorldPlan.Evil,
            WorldPlan.DrunkWorld, WorldPlan.Seed);
        ushort evil = crimson ? fleshBlock : lesionBlock;
        return evil != 0 ? evil : fallback;
    }

    private static void StampSkyIsland(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        int minX = cx - 14, maxX = cx + 14;
        int minZ = cz - 12, maxZ = cz + 12;
        int minY = top - 9, maxY = top + 7;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        // Vanilla FinishGetGoodWorld converts floating-island grass above the lowest cloud
        // row to CorruptGrass/CrimsonGrass; FinishRemixWorld then converts all active sky
        // tiles above Main.worldSurface to the world evil (Drunk+Remix splits by X half),
        // turning both grass and interior Stone into evil variants.
        string grassId = !WorldPlan.RemixTerrainActive && WorldPlan.GetGoodWorld
            ? (WorldPlan.Evil == "Crimson" ? "CrimsonGrass" : "CorruptGrass")
            : "Grass";
        ushort grass = (ushort)Blocks.Model(grassId);
        if (grass == 0) grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort stone = (ushort)Blocks.Model("Stone");
        ushort cloud = (ushort)Blocks.Model("Cloud");
        ushort rainCloud = (ushort)Blocks.Model("RainCloud");
        ushort sunplate = (ushort)Blocks.Model("SunplateBlock");
        ushort skyPlat = (ushort)Blocks.Model("SkywarePlatform");
        ushort fleshBlock = (ushort)Blocks.Model("FleshBlock");
        ushort lesionBlock = (ushort)Blocks.Model("LesionBlock");
        if (cloud == 0) cloud = stone;
        if (rainCloud == 0) rainCloud = cloud;
        ushort skySunplate = RemixEvilSkyModel(cx, sunplate, fleshBlock, lesionBlock);

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(top, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                ushort cellCloud = RemixEvilSkyModel(x, cloud, fleshBlock, lesionBlock);
                ushort cellRainCloud = RemixEvilSkyModel(x, rainCloud, fleshBlock, lesionBlock);
                ushort cellGrass = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(grass, x, top)
                    : grass;
                ushort cellStone = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(stone, x, top)
                    : stone;
                for (int y = y0; y <= y1; y++)
                {
                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (y <= top - 1)
                    {
                        float cdx = (x - cx) / 13.0f;
                        float cdz = (z - cz) / 11.0f;
                        float cdy = (y - (top - 4.2f)) / 4.2f;
                        float puff = ((Hash(x >> 1, y, z >> 1) & 7u) - 3) * 0.045f;
                        if (cdx * cdx + cdz * cdz + cdy * cdy <= 1.0f + puff)
                            data[offset] = (y <= top - 6 && (Hash(x, y, z) & 3u) == 0) ? cellRainCloud : cellCloud;
                    }

                    float dx = (x - cx) / 9.5f;
                    float dz = (z - cz) / 7.5f;
                    float dy = (y - (top - 2.6f)) / 3.4f;
                    if (dx * dx + dz * dz + dy * dy <= 1f)
                        data[offset] = y == top ? cellGrass : (y >= top - 2 ? dirt : cellStone);
                }
            }

        if (sunplate != 0)
        {
            BoxRing(data, origin, size, cx - 3, cx + 3, top + 1, top + 5, cz - 3, cz + 3, skySunplate, roof: true, floor: false);
            FillBox(data, origin, size, cx - 2, cx + 2, top + 1, top + 4, cz - 2, cz + 2, 0);
            FillBox(data, origin, size, cx - 2, cx + 2, top + 6, top + 6, cz - 2, cz + 2, skySunplate);
            FillBox(data, origin, size, cx - 1, cx + 1, top + 1, top + 3, cz + 3, cz + 3, 0);
            FillBox(data, origin, size, cx, cx, top + 1, top + 2, cz - 3, cz - 3, 0);
            FillBox(data, origin, size, cx - 3, cx - 3, top + 2, top + 3, cz - 1, cz + 1, 0);
            FillBox(data, origin, size, cx + 3, cx + 3, top + 2, top + 3, cz - 1, cz + 1, 0);
            if (skyPlat != 0)
            {
                SetIfInBounds(data, origin, size, cx - 2, top + 3, cz - 2, skyPlat);
                SetIfInBounds(data, origin, size, cx + 2, top + 3, cz - 2, skyPlat);
            }
        }

        // Vanilla FinishGetGoodWorld kills small plants above floating-island grass that
        // was converted to evil grass; normal worlds keep their deterministic sky flora.
        if (!WorldPlan.GetGoodWorld)
            StampSkyIslandFlora(data, origin, size, cx, cz, top);
    }

    private static void StampSkyIslandFlora(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        if (tallGrass == 0 || marigold == 0 || blueFlower == 0) return;
        int py = top + 1;
        if (py < origin.Y || py >= origin.Y + size.Y) return;
        int x0 = Math.Max(cx - 10, origin.X), x1 = Math.Min(cx + 10, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 10, origin.Z), z1 = Math.Min(cz + 10, origin.Z + size.Z - 1);
        float dy = 2.6f / 3.4f;
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                // Keep the Sunplate IslandHouse interior/footprint clear.
                if (Math.Abs(x - cx) <= 3 && Math.Abs(z - cz) <= 3) continue;
                float dx = (x - cx) / 9.5f;
                float dz = (z - cz) / 7.5f;
                if (dx * dx + dz * dz + dy * dy > 1f) continue;
                uint h = Hash(x, 0x51F0, z);
                if (h % 3u != 0) continue;
                int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (py - origin.Y);
                if (data[offset] != 0) continue;
                data[offset] = ((h >> 8) % 3u) switch
                {
                    0 => marigold,
                    1 => blueFlower,
                    _ => tallGrass,
                };
            }
    }

    public static void GenerateSkyLakes(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y + size.Y < 190 || origin.Y > 360) return;
        StampSkyLake(data, origin, size, SkyLakeCenterX, SkyLakeCenterZ, SkyLakeTopY);
        StampSkyLake(data, origin, size, WorldPlan.SkyLake2X, WorldPlan.SkyLake2Z, SkyLake2TopY);
        var extraLakes = WorldPlan.ExtraSkyLakes;
        for (int i = 0; i < extraLakes.Count && i < _extraSkyLakeTopYs.Length; i++)
        {
            var site = extraLakes[i];
            StampSkyLake(data, origin, size, site.X, site.Z, _extraSkyLakeTopYs[i]);
        }
    }

    private static void StampSkyLake(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        int minX = cx - 13, maxX = cx + 13;
        int minZ = cz - 11, maxZ = cz + 11;
        int minY = top - 9, maxY = top + 1;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort cloud = (ushort)Blocks.Model("Cloud");
        ushort rainCloud = (ushort)Blocks.Model("RainCloud");
        ushort fleshBlock = (ushort)Blocks.Model("FleshBlock");
        ushort lesionBlock = (ushort)Blocks.Model("LesionBlock");
        string grassId = !WorldPlan.RemixTerrainActive && WorldPlan.GetGoodWorld
            ? (WorldPlan.Evil == "Crimson" ? "CrimsonGrass" : "CorruptGrass")
            : "Grass";
        ushort grass = (ushort)Blocks.Model(grassId);
        if (grass == 0) grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        if (cloud == 0) return;
        if (rainCloud == 0) rainCloud = cloud;

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(top, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                ushort cellCloud = RemixEvilSkyModel(x, cloud, fleshBlock, lesionBlock);
                ushort cellRainCloud = RemixEvilSkyModel(x, rainCloud, fleshBlock, lesionBlock);
                ushort cellGrass = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(grass, x, top)
                    : grass;
                for (int y = y0; y <= y1; y++)
                {
                    float dx = (x - cx) / 12.0f;
                    float dz = (z - cz) / 10.0f;
                    float dy = (y - (top - 3.6f)) / 4.8f;
                    if (dx * dx + dz * dz + dy * dy > 1.0f) continue;

                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    bool inLakeBasin = Math.Abs(x - cx) <= 6 && Math.Abs(z - cz) <= 4 && y >= top - 3 && y <= top;
                    if (inLakeBasin)
                        data[offset] = 0;
                    else if (y == top && (Math.Abs(x - cx) >= 7 || Math.Abs(z - cz) >= 5))
                        data[offset] = Math.Abs(x - cx) <= 9 && Math.Abs(z - cz) <= 7 ? cellGrass : cellCloud;
                    else if (y == top - 1 && Math.Abs(x - cx) <= 9 && Math.Abs(z - cz) <= 7)
                        data[offset] = dirt;
                    else
                        data[offset] = (y <= top - 6 && (Hash(x, y, z) & 2u) == 0) ? cellRainCloud : cellCloud;
                }
            }

        // FinishGetGoodWorld plant cleanup also applies to grass on floating Sky Lake rims.
        if (!WorldPlan.GetGoodWorld)
            StampSkyLakeFlora(data, origin, size, cx, cz, top);
    }

    private static void StampSkyLakeFlora(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        if (tallGrass == 0 || marigold == 0 || blueFlower == 0) return;
        int py = top + 1;
        if (py < origin.Y || py >= origin.Y + size.Y) return;
        int x0 = Math.Max(cx - 9, origin.X), x1 = Math.Min(cx + 9, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 7, origin.Z), z1 = Math.Min(cz + 7, origin.Z + size.Z - 1);
        float dy = 3.6f / 4.8f;
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int adx = Math.Abs(x - cx), adz = Math.Abs(z - cz);
                if (!(adx >= 7 || adz >= 5)) continue; // Sky Lake grass rim
                float dx = (x - cx) / 12.0f;
                float dz = (z - cz) / 10.0f;
                if (dx * dx + dz * dz + dy * dy > 1.0f) continue;
                uint h = Hash(x, 0x51F1, z);
                if (h % 3u != 0) continue;
                int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (py - origin.Y);
                if (data[offset] != 0) continue;
                data[offset] = ((h >> 8) % 3u) switch
                {
                    0 => marigold,
                    1 => blueFlower,
                    _ => tallGrass,
                };
            }
    }

    private static uint Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = _seed ^ (uint)x * 0x9e3779b1u ^ (uint)y * 0x85ebca77u ^ (uint)z * 0xc2b2ae3du;
            h = (h ^ (h >> 16)) * 0x7feb352du;
            h = (h ^ (h >> 15)) * 0x846ca68bu;
            return h ^ (h >> 16);
        }
    }

    /// <summary>
    /// Vanilla TerrainPass Dirt-Layer → Rock-Layer boundary (37..73 blocks below surface).
    /// </summary>
    public static int GetRockLayerDepth(int x, int z) =>
        55 + Mathf.RoundToInt(RockLayerNoise.GetNoise2D(x, z) * 18f);

    /// <summary>
    /// Vanilla WorldGen.FinishDrunkGen converts SnowBlock (TileID 147) and IceBlock
    /// (TileID 161) within a 3x3 neighborhood of JungleGrass (TileID 60) into Mud
    /// (TileID 59). Compressed 3D mapping: report the min/max surface Y of natural
    /// JungleGrass columns in the surrounding 8 x/z neighbor columns (excluding ocean
    /// beach sand and carved surface-cave openings). A Snow/Ice voxel within Y +/- 1
    /// of that range converts to Mud in Drunk worlds.
    /// </summary>
    private static int NaturalJungleGrassSurfaceY(int x, int z)
    {
        if (Math.Abs(x) >= WorldPlan.OceanStartX - 3 &&
            Math.Abs(z) <= WorldPlan.MacroHalfZ + 18) return -2;
        if (BiomeDetector.GetGenerationBiome(x, z) != "Jungle") return -2;
        int ny = BiomeDetector.GetSurfaceHeight(x, z);
        if (IsSurfaceCaveOpening(x, ny, z, 0)) return -2;
        return ny;
    }

    public static bool TryGetDrunkJungleGrassSurfaceRange(int x, int z, out int minY, out int maxY)
    {
        minY = int.MaxValue;
        maxY = int.MinValue;
        if (!WorldPlan.DrunkWorld || WorldPlan.RemixTerrainActive) return false;
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                int ny = NaturalJungleGrassSurfaceY(x + dx, z + dz);
                if (ny < 0) continue;
                if (ny < minY) minY = ny;
                if (ny > maxY) maxY = ny;
            }
        return minY != int.MaxValue;
    }

    public static bool IsDrunkSnowToMudCell(int x, int y, int z) =>
        TryGetDrunkJungleGrassSurfaceRange(x, z, out int minY, out int maxY) &&
        y >= minY - 1 && y <= maxY + 1;

    /// <summary>
    /// FinishDrunkGen snow-to-mud post-pass applied once to each generated chunk buffer
    /// (LOD0). Local JungleGrass cells convert Snow/Ice in their 3x3x3 neighborhood; the
    /// one-column ring outside the buffer supplies natural JungleGrass surface heights so
    /// conversions stay seam-free across chunk boundaries without querying biome/height
    /// noise for every interior Snow/Ice column.
    /// </summary>
    public static void ApplyDrunkSnowNearJungleGrass(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.DrunkWorld || WorldPlan.RemixTerrainActive) return;
        ushort snow = (ushort)Blocks.Model("Snow");
        ushort ice = (ushort)Blocks.Model("Ice");
        ushort mud = (ushort)Blocks.Model("Mud");
        ushort jungleGrass = (ushort)Blocks.Model("JungleGrass");
        if (mud == 0 || jungleGrass == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        bool hasSnowIce = false;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    ushort block = data[colBase + y];
                    if (block == snow || block == ice)
                    {
                        hasSnowIce = true;
                        continue;
                    }
                    if (block != jungleGrass) continue;
                    int x0 = Math.Max(0, x - 1), x1 = Math.Min(sx - 1, x + 1);
                    int y0 = Math.Max(0, y - 1), y1 = Math.Min(sy - 1, y + 1);
                    int z0 = Math.Max(0, z - 1), z1 = Math.Min(sz - 1, z + 1);
                    for (int nz = z0; nz <= z1; nz++)
                        for (int nx = x0; nx <= x1; nx++)
                        {
                            int nbBase = (nz * sx + nx) * sy;
                            for (int ny = y0; ny <= y1; ny++)
                            {
                                ushort nb = data[nbBase + ny];
                                if (nb == snow || nb == ice) data[nbBase + ny] = mud;
                            }
                        }
                }
            }
        if (!hasSnowIce) return;

        const int Unknown = int.MinValue;
        int[] ring = new int[(sx + 2) * (sz + 2)];
        Array.Fill(ring, Unknown);
        var heights = new int[8];
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                if (x != 0 && x != sx - 1 && z != 0 && z != sz - 1) continue;
                int colBase = (z * sx + x) * sy;
                bool columnSnowIce = false;
                for (int y = 0; y < sy; y++)
                {
                    ushort block = data[colBase + y];
                    if (block == snow || block == ice)
                    {
                        columnSnowIce = true;
                        break;
                    }
                }
                if (!columnSnowIce) continue;
                int heightCount = 0;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = x + dx, nz = z + dz;
                        if (nx >= 0 && nx < sx && nz >= 0 && nz < sz) continue;
                        int ridx = (nz + 1) * (sx + 2) + (nx + 1);
                        int h = ring[ridx];
                        if (h == Unknown)
                        {
                            h = NaturalJungleGrassSurfaceY(origin.X + nx, origin.Z + nz);
                            ring[ridx] = h;
                        }
                        if (h >= 0) heights[heightCount++] = h;
                    }
                if (heightCount == 0) continue;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    ushort block = data[idx];
                    if (block != snow && block != ice) continue;
                    int worldY = origin.Y + y;
                    for (int i = 0; i < heightCount; i++)
                    {
                        if (Math.Abs(worldY - heights[i]) <= 1)
                        {
                            data[idx] = mud;
                            break;
                        }
                    }
                }
            }
    }

    public static bool IsSurfaceCaveOpening(int x, int y, int z, int depth)
    {
        if (depth > 28) return false;
        if (x * x + z * z < 26 * 26) return false;
        if (Math.Abs(x) >= WorldPlan.OceanStartX - 8) return false;
        if (Math.Abs(x - PondCenterX) <= 8 && Math.Abs(z - PondCenterZ) <= 8) return false;
        if (Math.Abs(x - DungeonCenterX) <= 12 && Math.Abs(z - DungeonCenterZ) <= 12) return false;
        if (Math.Abs(x - LivingTreeCenterX) <= 9 && Math.Abs(z - LivingTreeCenterZ) <= 9) return false;
        if (Math.Abs(x - PyramidCenterX) <= 15 && Math.Abs(z - PyramidCenterZ) <= 15) return false;
        if (Math.Abs(x - SwordShrineCenterX) <= 6 && Math.Abs(z - SwordShrineCenterZ) <= 6) return false;
        if (Math.Abs(x - CorruptionCenterX) <= 10 && Math.Abs(z - CorruptionCenterZ) <= 10) return false;
        if (Math.Abs(x - CrimsonCenterX) <= 12 && Math.Abs(z - CrimsonCenterZ) <= 12) return false;

        float sx = x + depth * 0.45f;
        float sz = z - depth * 0.30f;
        return SurfaceCaveNoise.GetNoise2D(sx, sz) > 0.64f;
    }

    public static ushort Underground(int x, int y, int z, int depth, ushort rock) =>
        Underground(x, y, z, depth, rock, _dirt != 0 ? _dirt : rock, "Forest", GetRockLayerDepth(x, z));

    /// <summary>Vanilla Remix GlowingMushroomPatches converts the Dirt layer below
    /// remixMushroomLayerLow to Mud (tile 59); compressed 3D mushroom band block.</summary>
    public static ushort RemixMushroomBandBlock(int x, int y, int z, int depthInBand)
    {
        EnsureBlockCache();
        ushort mud = _mud != 0 ? _mud : (_dirt != 0 ? _dirt : _stone);
        if (mud == 0) return 0;
        // Leave the top couple cells solid as the mud cap; below that open natural caves.
        if (depthInBand < 2) return mud;
        float n = Caverns.GetNoise3D(x, y * 1.25f, z);
        float ta = TunnelA.GetNoise3D(x, y * 1.15f, z);
        float tb = TunnelB.GetNoise3D(x + 41.3f, y * 1.15f - 17.9f, z - 29.1f);
        bool cave = n > 0.31f || (MathF.Abs(ta) < 0.115f && MathF.Abs(tb) < 0.115f);
        return cave ? (ushort)0 : mud;
    }

    public static ushort RemixMushroomGrassModel()
    {
        EnsureBlockCache();
        return _mushroomGrass != 0 ? _mushroomGrass : _mud;
    }

    public static ushort RemixMudModel()
    {
        EnsureBlockCache();
        return _mud != 0 ? _mud : _dirt;
    }

    /// <summary>
    /// Compressed 3D Remix base terrain model at one world cell (matching
    /// Generator.FillRemixTerrain before LOD0 decoration/structure passes). Used as the
    /// seam-free neighbor probe for FinishRemixWorld exposed-Dirt-to-Grass conversion
    /// outside the current chunk. Mushroom-band Mud/MushroomGrass surface variant is
    /// represented as Mud here; both are solid for exposure checks.
    /// </summary>
    public static ushort RemixBaseBlock(int worldX, int worldY, int worldZ)
    {
        ushort sandModel = (ushort)Blocks.Model("Sand");
        ushort sandstoneModel = (ushort)Blocks.Model("Sandstone");
        ushort mudModel = RemixMudModel();
        ushort mushroomGrassModel = RemixMushroomGrassModel();
        string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
        var biome = BiomeRegistry.Data[biomeName];
        int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
        int depthNormal = normalTop - worldY;
        if (depthNormal < 0) return 0;
        ushort Finish(ushort block) => RemixFinishConvertBlock(block, worldX, worldY);
        bool inOceanBeach = Math.Abs(worldX) >= WorldPlan.OceanStartX - 3 &&
            Math.Abs(worldZ) <= WorldPlan.MacroHalfZ + 18 && sandModel != 0;
        ushort rock = inOceanBeach && sandstoneModel != 0
            ? sandstoneModel
            : (ushort)Blocks.Model(biome.UndergroundBlock);
        ushort soil = inOceanBeach
            ? sandModel
            : (ushort)Blocks.Model(biome.SubsurfaceBlock);
        ushort surface = inOceanBeach
            ? sandModel
            : (ushort)Blocks.Model(biome.SurfaceBlock);
        int rockLayerDepth = GetRockLayerDepth(worldX, worldZ);
        if (depthNormal < WorldPlan.RemixCeilingDepth)
        {
            int pseudoDepth = depthNormal + 80;
            ushort block = Underground(worldX, worldY, worldZ, pseudoDepth, rock, soil, biomeName, 1);
            if (depthNormal == 0 && block == 0)
                block = rock != 0 ? rock : (ushort)Blocks.Model("Stone");
            return Finish(block);
        }
        if (depthNormal < WorldPlan.RemixSurfaceGroundDepth) return 0;
        if (depthNormal == WorldPlan.RemixSurfaceGroundDepth) return Finish(surface);
        if (depthNormal <= WorldPlan.RemixSurfaceGroundDepth + 4) return Finish(soil);
        if (depthNormal < WorldPlan.RemixMushroomLowDepth)
        {
            int remixDepth = depthNormal - WorldPlan.RemixSurfaceGroundDepth;
            return Finish(Underground(worldX, worldY, worldZ, remixDepth, rock, soil, biomeName, rockLayerDepth));
        }
        if (depthNormal < WorldPlan.RemixMushroomHighDepth)
        {
            int bandDepth = depthNormal - WorldPlan.RemixMushroomLowDepth;
            ushort block = RemixMushroomBandBlock(worldX, worldY, worldZ, bandDepth);
            if (block != 0 && block == mudModel && mushroomGrassModel != 0)
                return Finish(mushroomGrassModel);
            return Finish(block);
        }
        return Finish(Underground(worldX, worldY, worldZ, depthNormal, rock, soil, biomeName, rockLayerDepth));
    }

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld converts active Dirt (TileID 0) in the Remix
    /// surface band (rockLayer &lt; y &lt; maxTilesY - 350) into Grass (TileID 2) whenever
    /// any neighboring tile is inactive/non-solid. Compressed 3D mapping: base-terrain
    /// LOD0 pass over depth RemixSurfaceGroundDepth..RemixMushroomLowDepth-1 using a
    /// 3x3x3 neighborhood; in-chunk neighbors read the generated array and boundary
    /// neighbors call RemixBaseBlock so chunk seams match overlap generation.
    /// </summary>
    public static void ApplyRemixExposedDirtGrass(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        if (origin.Y + size.Y <= -340 || origin.Y >= -100) return;
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort grass = (ushort)Blocks.Model("Grass");
        if (dirt == 0 || grass == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
                var biome = BiomeRegistry.Data[biomeName];
                int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != dirt) continue;
                    int worldY = origin.Y + y;
                    int depthNormal = normalTop - worldY;
                    if (depthNormal < WorldPlan.RemixSurfaceGroundDepth ||
                        depthNormal >= WorldPlan.RemixMushroomLowDepth)
                        continue;
                    bool exposed = false;
                    for (int dz = -1; dz <= 1 && !exposed; dz++)
                        for (int dx = -1; dx <= 1 && !exposed; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                if (dx == 0 && dy == 0 && dz == 0) continue;
                                int nx = x + dx, ny = y + dy, nz = z + dz;
                                ushort neighbor;
                                if ((uint)nx < (uint)sx && (uint)ny < (uint)sy && (uint)nz < (uint)sz)
                                    neighbor = data[(nz * sx + nx) * sy + ny];
                                else
                                    neighbor = RemixBaseBlock(worldX + dx, worldY + dy, worldZ + dz);
                                if (neighbor == 0)
                                {
                                    exposed = true;
                                    break;
                                }
                            }
                    if (exposed) data[idx] = RemixFinishConvertBlock(grass, worldX, worldY);
                }
            }
    }

    // Vanilla GlowingMushroomPatches (WorldGen.cs:10520) places seeded ShroomPatch
    // clusters in the Remix mushroom band. Compressed 3D mapping: a 2D grid of seeded
    // clusters in the band (depth RemixMushroomLowDepth..RemixMushroomHighDepth) with a
    // main ellipsoid + 2-3 satellite ellipsoids; blob interiors are open air caves,
    // inner shell is MushroomGrass and outer shell Mud. Giant GlowingMushroomBlock
    // mushrooms are stamped on deterministic cavity floors. All results are pure world
    // coordinates so chunk overlap/sub-buffer generation is identical.
    public const int RemixMushroomPatchCellSize = 40;

    private readonly record struct RemixMushroomBlob(int X, int Y, int Z, int Rx, int Ry, int Rz);

    private static bool TryGetRemixMushroomCluster(int gx, int gz, out int cx, out int cy,
        out int cz, out uint hash)
    {
        hash = Hash(gx, 0x5A00, gz);
        cx = cy = cz = 0;
        if ((hash & 3u) == 0) return false;
        cx = gx * RemixMushroomPatchCellSize + 12 + (int)((hash >> 2) % 17u);
        cz = gz * RemixMushroomPatchCellSize + 12 + (int)((hash >> 9) % 17u);
        int normalTop = BiomeDetector.GetSurfaceHeight(cx, cz);
        int depth = WorldPlan.RemixMushroomLowDepth + 14 + (int)((hash >> 16) % 33u);
        cy = normalTop - depth;
        return true;
    }

    private static RemixMushroomBlob GetRemixMushroomBlob(int gx, int gz, int cx, int cy, int cz,
        int blobIndex)
    {
        if (blobIndex == 0)
        {
            uint hx = Hash(gx, 0x5A02, gz), hy = Hash(gx, 0x5A03, gz), hz = Hash(gx, 0x5A04, gz);
            return new(cx, cy, cz, 7 + (int)(hx % 5u), 4 + (int)(hy % 3u), 7 + (int)(hz % 5u));
        }
        uint hs = Hash(gx, 0x5A10 + (blobIndex - 1), gz);
        int ox = (int)(hs % 25u) - 12;
        int oz = (int)((hs >> 8) % 25u) - 12;
        int oy = (int)((hs >> 16) % 5u) - 2;
        int rx = 3 + (int)((hs >> 20) % 3u);
        int rz = 3 + (int)((hs >> 24) % 3u);
        int ry = 3 + (int)((hs >> 28) % 2u);
        return new(cx + ox, cy + oy, cz + oz, rx, ry, rz);
    }

    private static float RemixMushroomBlobDistance(RemixMushroomBlob blob, int x, int y, int z)
    {
        float dx = (x - blob.X) / blob.Rx;
        float dy = (y - blob.Y) / blob.Ry;
        float dz = (z - blob.Z) / blob.Rz;
        float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float wobble = ((Hash(x, y ^ 0x5B00, z) & 7u) * 0.025f) - 0.0875f;
        return d + wobble;
    }

    private static bool InFixedGlowingMushroomBiomeZone(int x, int y, int z) =>
        Math.Abs(x - MushroomCenterX) <= 18 &&
        Math.Abs(y - MushroomCenterY) <= 10 &&
        Math.Abs(z - MushroomCenterZ) <= 16;

    private static ushort RemixMushroomClusterCell(ReadOnlySpan<RemixMushroomBlob> blobs,
        int x, int y, int z, ushort mud, ushort mushroomGrass)
    {
        float best = float.MaxValue;
        for (int i = 0; i < blobs.Length; i++)
        {
            float d = RemixMushroomBlobDistance(blobs[i], x, y, z);
            if (d < best) best = d;
        }
        if (best <= 0.68f) return 0;
        if (best <= 0.82f) return mushroomGrass != 0 ? mushroomGrass : mud;
        if (best <= 1.0f) return mud;
        return ushort.MaxValue;
    }

    public static bool HasRemixMushroomPatchCluster(int gx, int gz) =>
        (Hash(gx, 0x5A00, gz) & 3u) != 0;

    public static Vector3I RemixMushroomPatchClusterCenter(int gx, int gz) =>
        TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _)
            ? new Vector3I(cx, cy, cz)
            : Vector3I.Zero;

    /// <summary>Stamps Remix ShroomPatch cluster caves and giant glowing mushrooms into
    /// the generated LOD0 voxel buffer (world-coordinate deterministic, chunk-clipped).</summary>
    public static void DecorateRemixMushroomPatches(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        if (origin.Y + size.Y <= -380 || origin.Y >= -240) return;
        ushort mud = (ushort)Blocks.Model("Mud");
        ushort mushroomGrass = RemixMushroomGrassModel();
        ushort glow = (ushort)Blocks.Model("GlowingMushroomBlock");
        if (mud == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        static int FloorDiv(int v, int d) => v >= 0 ? v / d : (v - d + 1) / d;
        int gx0 = FloorDiv(origin.X - 22, RemixMushroomPatchCellSize);
        int gx1 = FloorDiv(origin.X + sx - 1 + 22, RemixMushroomPatchCellSize);
        int gz0 = FloorDiv(origin.Z - 22, RemixMushroomPatchCellSize);
        int gz1 = FloorDiv(origin.Z + sz - 1 + 22, RemixMushroomPatchCellSize);
        var blobBuffer = new RemixMushroomBlob[4];
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
            {
                if (!TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _))
                    continue;
                int satelliteCount = 2 + (int)(Hash(gx, 0x5A05, gz) & 1u);
                int blobCount = 1 + satelliteCount;
                for (int i = 0; i < blobCount; i++)
                    blobBuffer[i] = GetRemixMushroomBlob(gx, gz, cx, cy, cz, i);
                for (int blobIndex = 0; blobIndex < blobCount; blobIndex++)
                {
                    var b = blobBuffer[blobIndex];
                    int minX = Math.Max(b.X - b.Rx - 1, origin.X);
                    int maxX = Math.Min(b.X + b.Rx + 1, origin.X + sx - 1);
                    int minY = Math.Max(b.Y - b.Ry - 1, origin.Y);
                    int maxY = Math.Min(b.Y + b.Ry + 1, origin.Y + sy - 1);
                    int minZ = Math.Max(b.Z - b.Rz - 1, origin.Z);
                    int maxZ = Math.Min(b.Z + b.Rz + 1, origin.Z + sz - 1);
                    if (minX > maxX || minY > maxY || minZ > maxZ) continue;
                    for (int z = minZ; z <= maxZ; z++)
                        for (int x = minX; x <= maxX; x++)
                        {
                            int colBase = ((z - origin.Z) * sx + (x - origin.X)) * sy;
                            for (int y = minY; y <= maxY; y++)
                            {
                                if (InFixedGlowingMushroomBiomeZone(x, y, z)) continue;
                                float d = RemixMushroomBlobDistance(b, x, y, z);
                                if (d > 1.0f) continue;
                                ushort cell = d <= 0.68f
                                    ? (ushort)0
                                    : d <= 0.82f
                                        ? (mushroomGrass != 0 ? mushroomGrass : mud)
                                        : mud;
                                data[colBase + (y - origin.Y)] = cell;
                            }
                        }
                }
                if (glow == 0) continue;
                for (int blobIndex = 0; blobIndex < blobCount; blobIndex++)
                {
                    var blob = blobBuffer[blobIndex];
                    int mushroomCount = blobIndex == 0 ? 2 : 1;
                    for (int k = 0; k < mushroomCount; k++)
                    {
                        uint hm = Hash(gx, 0x5A20 + blobIndex * 8 + k, gz);
                        int spanX = Math.Max(1, blob.Rx / 3);
                        int spanZ = Math.Max(1, blob.Rz / 3);
                        int ox = (int)(hm % (uint)(spanX * 2 + 1)) - spanX;
                        int oz = (int)((hm >> 8) % (uint)(spanZ * 2 + 1)) - spanZ;
                        int mx = blob.X + ox, mz = blob.Z + oz;
                        int baseY = int.MinValue;
                        for (int y = blob.Y - blob.Ry - 1; y <= blob.Y; y++)
                        {
                            if (RemixMushroomClusterCell(blobBuffer.AsSpan(0, blobCount), mx, y, mz, mud, mushroomGrass) == 0)
                            {
                                baseY = y;
                                break;
                            }
                        }
                        if (baseY == int.MinValue) continue;
                        int height = 3 + (int)((hm >> 16) % 3u);
                        int topY = baseY + height;
                        for (int dy = 0; dy < height; dy++)
                            SetRemixPatchSolidCell(data, origin, size, mx, baseY + dy, mz, glow);
                        int capRadius = blobIndex == 0 ? 2 : 1;
                        for (int dz = -capRadius; dz <= capRadius; dz++)
                            for (int dx = -capRadius; dx <= capRadius; dx++)
                            {
                                if (capRadius == 2 && Math.Abs(dx) == 2 && Math.Abs(dz) == 2) continue;
                                SetRemixPatchSolidCell(data, origin, size, mx + dx, topY, mz + dz, glow);
                            }
                        if (capRadius == 2)
                            for (int dz = -1; dz <= 1; dz++)
                                for (int dx = -1; dx <= 1; dx++)
                                    SetRemixPatchSolidCell(data, origin, size, mx + dx, topY - 1, mz + dz, glow);
                    }
                }
            }
        ushort plants = (ushort)Blocks.Model("MushroomPlants");
        if (plants == 0 || mushroomGrass == 0) return;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int worldY = origin.Y + y;
                    int depth = normalTop - worldY;
                    if (depth < WorldPlan.RemixMushroomLowDepth ||
                        depth >= WorldPlan.RemixMushroomHighDepth)
                        continue;
                    if (InFixedGlowingMushroomBiomeZone(worldX, worldY, worldZ)) continue;
                    bool floorGrass = y > 0
                        ? data[idx - 1] == mushroomGrass
                        : RemixMushroomBandFloorIsGrassBelow(worldX, worldY - 1, worldZ, mud, mushroomGrass);
                    if (!floorGrass) continue;
                    if ((Hash(worldX, 0x71A1, worldZ) % 10u) != 0) continue;
                    data[idx] = plants;
                }
            }
    }

    private static bool RemixMushroomBandFloorIsGrassBelow(int x, int y, int z, ushort mud,
        ushort mushroomGrass)
    {
        if (InFixedGlowingMushroomBiomeZone(x, y, z))
            return RemixBaseBlock(x, y, z) != 0;
        ushort model = ushort.MaxValue;
        static int FloorDiv(int v, int d) => v >= 0 ? v / d : (v - d + 1) / d;
        int gx0 = FloorDiv(x - 18, RemixMushroomPatchCellSize);
        int gx1 = FloorDiv(x + 18, RemixMushroomPatchCellSize);
        int gz0 = FloorDiv(z - 18, RemixMushroomPatchCellSize);
        int gz1 = FloorDiv(z + 18, RemixMushroomPatchCellSize);
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
            {
                if (!TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _))
                    continue;
                int satelliteCount = 2 + (int)(Hash(gx, 0x5A05, gz) & 1u);
                for (int b = 0; b <= satelliteCount; b++)
                {
                    var blob = GetRemixMushroomBlob(gx, gz, cx, cy, cz, b);
                    float d = RemixMushroomBlobDistance(blob, x, y, z);
                    if (d > 1.0f) continue;
                    model = d <= 0.68f ? (ushort)0 : d <= 0.82f ? mushroomGrass : mud;
                }
            }
        if (model != ushort.MaxValue) return model == mushroomGrass;
        // In the band, any solid base cell under an air cell vertically exposes Mud to air,
        // which FillRemixTerrain turns into MushroomGrass (same as RemixBaseBlock's solidity).
        return RemixBaseBlock(x, y, z) != 0;
    }

    private static void SetRemixPatchSolidCell(Span<ushort> data, Vector3I origin, Vector3I size,
        int worldX, int worldY, int worldZ, ushort model)
    {
        if (InFixedGlowingMushroomBiomeZone(worldX, worldY, worldZ)) return;
        int x = worldX - origin.X, y = worldY - origin.Y, z = worldZ - origin.Z;
        if ((uint)x >= (uint)size.X || (uint)y >= (uint)size.Y || (uint)z >= (uint)size.Z) return;
        data[(z * size.X + x) * size.Y + y] = model;
    }

    // Vanilla WorldGen.FinishGetGoodWorld scans every active Ash tile (TileID 57) and
    // converts 1/15 of them into full-lava pockets (unless Remix worldgen is active).
    // The 3D world has no cheap per-tile liquid byte, so the pass is compressed to the
    // Hell Fortress Underworld floor region and backed by persistent FluidSystem cells.
    public const int GoodAshLavaRegionHalfX = 28;
    public const int GoodAshLavaRegionHalfZ = 24;
    public const int GoodAshLavaSelectionModulus = 15;

    public static bool IsInGoodAshLavaRegion(int x, int z) =>
        Math.Abs(x - HellFortCenterX) <= GoodAshLavaRegionHalfX &&
        Math.Abs(z - HellFortCenterZ) <= GoodAshLavaRegionHalfZ;

    private static bool GoodAshLavaRoll(int x, int y, int z) =>
        (Hash(x ^ 0x57A5, y ^ 0x1F, z ^ 0x0A57) % GoodAshLavaSelectionModulus) == 0;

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
                    if (Math.Abs(wx) >= WorldPlan.OceanWaterStartX - 1 &&
                        Math.Abs(wz) <= WorldPlan.MacroHalfZ + 24 &&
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
    /// Vanilla worldgen creates structure chests before foliage passes, so flora never
    /// occupies chest cells or the three clear air cells below hanging banners.
    /// Compressed 3D furnishing is instantiated at runtime after chunk generation; clear
    /// those reserved air cells after all LOD0 feature passes so plants/saplings cannot
    /// hide chests or fill banner footprints and overlap generation stays deterministic.
    /// </summary>
    public static void ClearReservedStructureAir(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        // Floating island Skyware chests.
        ClearReservedCell(data, origin, size, SkyIslandCenterX, SkyIslandTopY + 1, SkyIslandCenterZ);
        ClearReservedCell(data, origin, size, WorldPlan.SkyIsland2X, SkyIsland2TopY + 1, WorldPlan.SkyIsland2Z);
        ClearReservedCell(data, origin, size, WorldPlan.SkyIsland3X, SkyIsland3TopY + 1, WorldPlan.SkyIsland3Z);

        // Shallow surface wooden chests.
        foreach (var (_, scx, scz) in GetSurfaceChestSites())
            ClearReservedCell(data, origin, size, scx, GetPlayableSurfaceY(scx, scz) + 1, scz);

        // Dungeon Gold chests + all five Dungeon biome chest vault sites.
        int dTop = DungeonTopY;
        int dcx = DungeonCenterX, dcz = DungeonCenterZ;
        ClearReservedCell(data, origin, size, dcx + 3, dTop - 17, dcz + 2);
        ClearReservedCell(data, origin, size, dcx - 8, dTop - 37, dcz + 6);
        ClearReservedCell(data, origin, size, dcx + 8, dTop - 59, dcz - 6);
        ClearReservedCell(data, origin, size, dcx - 5, dTop - 17, dcz + 3);
        ClearReservedCell(data, origin, size, dcx - 2, dTop - 17, dcz - 4);
        ClearReservedCell(data, origin, size, dcx - 12, dTop - 37, dcz + 9);
        ClearReservedCell(data, origin, size, dcx + 4, dTop - 59, dcz - 9);
        ClearReservedCell(data, origin, size, dcx + 11, dTop - 59, dcz - 9);

        // Jungle Temple, Corruption/Crimson chasm, Living Tree, Desert, Shrine and caves.
        ClearReservedCell(data, origin, size, TempleCenterX + 3, TempleTopY - 10, TempleCenterZ + 2);
        ClearReservedCell(data, origin, size, TempleCenterX + 4, TempleTopY - 30, TempleCenterZ + 3);
        if (WorldPlan.HasCorruption)
            ClearReservedCell(data, origin, size, CorruptionCenterX, CorruptionSurfaceY - 36, CorruptionCenterZ);
        if (WorldPlan.HasCrimson)
            ClearReservedCell(data, origin, size, CrimsonCenterX, CrimsonSurfaceY - 30, CrimsonCenterZ);
        ClearReservedCell(data, origin, size, LivingTreeCenterX + 2, LivingTreeSurfaceY - 24, LivingTreeCenterZ + 2);
        ClearReservedCell(data, origin, size, PyramidCenterX - 2, PyramidSurfaceY - 11, PyramidCenterZ);
        var deadMansChest = WorldSpecialRules.DeadMansChestSite;
        ClearReservedCell(data, origin, size, deadMansChest.X, deadMansChest.Y, deadMansChest.Z);
        ClearReservedCell(data, origin, size, PyramidCenterX, PyramidSurfaceY - 87, PyramidCenterZ);
        ClearReservedCell(data, origin, size, SwordShrineCenterX, SwordShrineSurfaceY - 35, SwordShrineCenterZ);
        ClearReservedCell(data, origin, size, MushroomCenterX, MushroomCenterY - 4, MushroomCenterZ);
        ClearReservedCell(data, origin, size, HiveCenterX + 4, HiveCenterY - 3, HiveCenterZ);
        ClearReservedCell(data, origin, size, MarbleCenterX, MarbleCenterY - 3, MarbleCenterZ);
        ClearReservedCell(data, origin, size, GraniteCenterX, GraniteCenterY - 4, GraniteCenterZ);
        ClearReservedCell(data, origin, size, SpiderCenterX, SpiderCenterY - 3, SpiderCenterZ);

        // Underwater Ocean chests and Underworld Ruined Fortress Shadow Chest.
        int oceanChestX = OceanChestAbsX;
        ClearReservedCell(data, origin, size, -oceanChestX, GetPlayableSurfaceY(-oceanChestX, 0) + 1, 0);
        ClearReservedCell(data, origin, size, oceanChestX, GetPlayableSurfaceY(oceanChestX, 0) + 1, 0);
        ClearReservedCell(data, origin, size, HellFortCenterX, HellFortFloorY + 1, HellFortCenterZ);

        // Hanging banners are skipped in Remix worlds (see Main.EnsureStructureDecorations).
        if (!WorldPlan.RemixTerrainActive)
            foreach (var site in BannerWorldRules.Sites)
            {
                ClearReservedCell(data, origin, size, site.X, site.Y, site.Z);
                ClearReservedCell(data, origin, size, site.X, site.Y - 1, site.Z);
                ClearReservedCell(data, origin, size, site.X, site.Y - 2, site.Z);
            }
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
                if (Math.Abs(x) >= WorldPlan.OceanStartX - 3) continue;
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
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort pine = (ushort)Blocks.Model("PineTreeBlock");
        ushort cactus = (ushort)Blocks.Model("CactusBlock");
        ushort snow = (ushort)Blocks.Model("Snow");
        if (borealTrunk == 0) borealTrunk = oakTrunk;
        if (mahoganyTrunk == 0) mahoganyTrunk = oakTrunk;
        if (palmTrunk == 0) palmTrunk = oakTrunk;
        if (ebonTrunk == 0) ebonTrunk = oakTrunk;
        if (shadeTrunk == 0) shadeTrunk = oakTrunk;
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
                if (Math.Abs(x - DungeonCenterX) <= 10 && Math.Abs(z - DungeonCenterZ) <= 10) continue;
                if (Math.Abs(x - LivingTreeCenterX) <= 10 && Math.Abs(z - LivingTreeCenterZ) <= 10) continue;
                if (Math.Abs(x - PyramidCenterX) <= 14 && Math.Abs(z - PyramidCenterZ) <= 14) continue;
                if (Math.Abs(x - SwordShrineCenterX) <= 4 && Math.Abs(z - SwordShrineCenterZ) <= 4) continue;
                if (Math.Abs(x - CorruptionCenterX) <= 9 && Math.Abs(z - CorruptionCenterZ) <= 9) continue;
                if (Math.Abs(x - CrimsonCenterX) <= 10 && Math.Abs(z - CrimsonCenterZ) <= 10) continue;
                if (IsSurfaceCaveOpening(x, 0, z, 0)) continue;

                int ground = GetPlayableSurfaceY(x, z);
                if (Math.Abs(x) >= WorldPlan.OceanWaterStartX - 2 && Math.Abs(z) <= WorldPlan.MacroHalfZ + 22) continue;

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

                ushort trunk = biome switch
                {
                    "Jungle" => mahoganyTrunk,
                    "Corruption" => ebonTrunk,
                    "Crimson" => shadeTrunk,
                    _ => oakTrunk,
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
                                    cell = trunk;
                                    continue;
                                }
                            }

                            if (wy == b1Y && dx == b1x && dz == b1z && cell == 0)
                            {
                                cell = trunk;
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
                                    cell = trunk;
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
        SetIfInBounds(data, origin, size, x + ax, arm1Y, z + az, cactusArm);
        SetIfInBounds(data, origin, size, x + ax, arm1Y + 1, z + az, cactusArm);
        if (((h >> 19) & 1) == 1 && height >= 5)
        {
            int arm2Y = ground + 3;
            SetIfInBounds(data, origin, size, x - ax, arm2Y, z - az, cactusArm);
            SetIfInBounds(data, origin, size, x - ax, arm2Y + 1, z - az, cactusArm);
            SetIfInBounds(data, origin, size, x - ax, arm2Y + 2, z - az, cactusArm);
        }
    }

    private static void StampPalmTree(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int ground, int z, uint h, ushort trunk, ushort leaves)
    {
        // Vanilla Sea.png: tall graceful single-lean palm trunk with arching feathery fronds.
        int height = 10 + (int)((h >> 12) % 6);
        int leanX = x >= 0 ? 1 : -1;
        if (origin.Y > ground + height + 3 || origin.Y + size.Y <= ground + 1) return;
        int bendY = height * 3 / 5;
        int topX = x + leanX;
        for (int dy = 1; dy <= height; dy++)
        {
            int curX = x + (dy > bendY ? leanX : 0);
            SetIfInBounds(data, origin, size, curX, ground + dy, z, trunk);
            if (dy == bendY)
                SetIfInBounds(data, origin, size, curX + leanX, ground + dy, z, trunk);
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
