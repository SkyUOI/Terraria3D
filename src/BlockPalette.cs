using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>Vanilla hammer shapes. Slope numbers follow Terraria Tile.slope() 1..4.</summary>
public enum BlockShape
{
    Full = 0,
    Half = 1,
    Slope1 = 2,
    Slope2 = 3,
    Slope3 = 4,
    Slope4 = 5,
}

/// <summary>One shared material. Column 0 is the side, 1 the top, 2 the bottom.</summary>
internal static class BlockPalette
{
    // Indices already in blocks_library.tres stay fixed. Append new entries to
    // keep the numeric model IDs of player edits stable across sessions.
    private static readonly (string Id, int Tile, string Color)[] Palette =
    [
        ("Dirt", 0, "96634c"),
        ("Grass", 2, "60af38"),
        ("Stone", 1, "81818b"),
        ("Sand", 53, "eacc83"),
        ("Sandstone", 396, "d38f59"),
        ("Snow", 147, "d5f0ff"),
        ("Ice", 161, "789deb"),
        ("Mud", 59, "644532"),
        ("Trunk", 191, "885234"),
        ("Leaves", 192, "368b3b"),
        ("Wood", 30, "c48852"),
        ("CopperOre", 7, "be7342"),
        ("IronOre", 6, "9c897b"),
        ("SilverOre", 9, "becace"),
        ("GoldOre", 8, "edbd46"),
        ("Obsidian", 56, "3c3157"),
        ("HoneyBlock", 229, "e6a52c"),
        ("CrispyHoneyBlock", 230, "c98732"),
        ("Ebonstone", 25, "4b3a5e"),
        ("Crimstone", 203, "7a2c38"),
        ("FleshBlock", 195, "8f3340"),
        ("BlueDungeonBrick", 41, "3b5a94"),
        ("PinkDungeonBrick", 44, "b35b86"),
        ("GreenDungeonBrick", 43, "4f8860"),
        ("LihzahrdBrick", 226, "a06c36")
    ];

    private enum ExtraKind
    {
        Platform,
        CutoutPlant,
    }

    // Appended after the original palette models and all legacy hammer variants so
    // previously saved model IDs never shift.
    private static readonly (string Id, int Tile, string Color, ExtraKind Kind, int SourceCol)[] ExtraRows =
    [
        ("WoodPlatform", 19, "c48852", ExtraKind.Platform, 0),
        ("TallGrass", 3, "60af38", ExtraKind.CutoutPlant, 5),
        ("YellowMarigold", 3, "e1b443", ExtraKind.CutoutPlant, 8),
        ("SkyBlueFlower", 3, "4a9bd8", ExtraKind.CutoutPlant, 20),
        // Vanilla tile 624 (Abigail's Flower): graveyard grass decoration.
        ("AbigailsFlower", 624, "c7a6d9", ExtraKind.CutoutPlant, 0),
        // Vanilla tile 61 frameX 108..126 (Jungle Rose jungle plant), appended to keep model IDs stable.
        ("JungleRose", 61, "b65a5e", ExtraKind.CutoutPlant, 6),
        // Vanilla tile 52 Vines (case 52/62/382 CordageGuide rope source), appended last.
        ("Vines", 52, "55a844", ExtraKind.CutoutPlant, 0),
        // Vanilla tile 73 Plants2 frameX<108 (Hallowed grass plants, Lucky Clover 1/1000 source), appended last.
        ("HallowedPlants", 73, "7ac95a", ExtraKind.CutoutPlant, 0),
    ];

    // Vanilla tile 73 Plants2 frameX>=108 flower styles share block ID HallowedPlants
    // in 2D but need a distinct 3D cutout mesh/atlas row for FlowerBoots and no Lucky Clover.
    public const string HallowedPlantFlowerAlias = "hallowedplants_flower";
    public const int HallowedPlantFlowerAtlasRows = 1;
    private static readonly int[] HallowedPlantFlowerSourceCols = [6, 12, 21];

    // Cumulative progression blocks appended after VOX-01/plant models so legacy IDs stay stable.
    private static readonly (string Id, int Tile, string Color)[] PostRows =
    [
        ("Pearlstone", 117, "85758c"),
        ("Pearlsand", 116, "cec1c5"),
        ("HallowedGrass", 109, "4ec1e3"),
        ("CorruptGrass", 23, "8d89df"),
        ("CrimsonGrass", 199, "b74544"),
        ("ShimmerBlock", 659, "f1a7dc"),
        ("MythrilOre", 108, "52c9c0"),
        ("OrichalcumOre", 222, "d65f9a"),
        ("CobaltOre", 107, "3f7fd6"),
        ("PalladiumOre", 221, "d7813b"),
        ("AdamantiteOre", 111, "c13f52"),
        ("TitaniumOre", 223, "cfd7e3"),
        ("Meteorite", 37, "b08a6e"),
        ("MeteoriteBrick", 370, "6c64a8"),
    ];

    // Appended after every existing cube/platform/plant model so legacy voxel IDs stay fixed.
    private static readonly (string Id, int Tile, string Color, ExtraKind Kind, int SourceCol, int SourceRow)[] LateExtraRows =
    [
        // Vanilla TileID.Platforms style 31 row (frameY = 31 * 18) of Tiles_19.png.
        ("GoldenPlatform", 19, "e2b94c", ExtraKind.Platform, 0, 31),
    ];

    // Appended after every existing model so legacy numeric voxel IDs stay stable.
    private static readonly (string Id, int Tile, string Color)[] TerrainRows =
    [
        ("GrayBrick", 38, "7b7b84"),
        ("RedBrick", 39, "a64e43"),
        ("CopperBrick", 47, "b66a45"),
        ("SilverBrick", 46, "aeb8bf"),
        ("GoldBrick", 45, "d4aa3a"),
        ("TinBrick", 175, "9ea7ad"),
        ("TungstenBrick", 176, "8e9ea8"),
        ("PlatinumBrick", 177, "b8c4d0"),
        ("IronBrick", 472, "9c897b"),
        ("LeadBrick", 473, "7f858d"),
        ("ObsidianBrick", 75, "3c3157"),
        ("HellstoneBrick", 76, "8f3d2e"),
        ("SnowBrick", 148, "e6f2ff"),
        ("IceBrick", 206, "9bc8f0"),
        ("SandstoneBrick", 151, "c99a63"),
        ("PearlstoneBrick", 118, "b5a7bd"),
        ("EbonstoneBrick", 152, "4b3a5e"),
        ("MudstoneBlock", 120, "6d5c4f"),
        ("CobaltBrick", 121, "3f6fb5"),
        ("MythrilBrick", 122, "53b7b2"),
        ("AdamantiteBeam", 150, "b6485a"),
        ("PalladiumColumn", 248, "d38045"),
        ("BubblegumBlock", 249, "d67ba6"),
        ("TitanstoneBlock", 250, "9aa6b5"),
        ("LunarBrick", 409, "5b7f8c"),
        ("CrystalBlock", 385, "8ad6e8"),
        ("AshBlock", 57, "46434e"),
        ("EbonsandBlock", 112, "5f5672"),
        ("IridescentBrick", 119, "3e334c"),
        ("DemoniteBrick", 140, "51507c"),
        ("CandyCaneBlock", 145, "d66c82"),
        ("GreenCandyCaneBlock", 146, "6ad990"),
        ("RainbowBrick", 160, "999999"),
        ("Cloud", 189, "e0faff"),
        ("SlimeBlock", 193, "3978f9"),
        ("RainCloud", 196, "8482a0"),
        ("BoneBlock", 194, "707051"),
        ("FrozenSlimeBlock", 197, "5dc5dc"),
        ("AsphaltBlock", 198, "202122"),
        ("SunplateBlock", 202, "08337f"),
        ("CrimsandBlock", 234, "454139"),
        ("AmethystGemsparkBlock", 262, "dd4fff"),
        ("TopazGemsparkBlock", 263, "faff4f"),
        ("SapphireGemsparkBlock", 264, "4f66ff"),
        ("EmeraldGemsparkBlock", 265, "4fff59"),
        ("RubyGemsparkBlock", 266, "ff4f4f"),
        ("DiamondGemsparkBlock", 267, "f0f0f7"),
        ("AmberGemsparkBlock", 268, "ff914f"),
        ("StoneSlab", 273, "7a7a7a"),
        ("SandstoneSlab", 274, "cbbd68"),
        ("CopperPlating", 284, "ac5219"),
        ("CoralstoneBlock", 315, "927c6a"),
        ("TinPlating", 325, "847f60"),
        ("WaterfallBlock", 326, "2557c9"),
        ("LavafallBlock", 327, "fd3403"),
        ("ConfettiBlock", 328, "879479"),
        ("ConfettiBlockBlack", 329, "181a16"),
        ("HoneyfallBlock", 345, "fea90f"),
        ("Marble", 367, "a6b0c8"),
        ("Granite", 368, "1d1b42"),
        ("PinkSlimeBlock", 371, "f765bc"),
        ("SandFallBlock", 458, "a0964b"),
        ("SnowFallBlock", 459, "b7d6ec"),
        ("SnowCloudBlock", 460, "7e88a7"),
        ("LavaCloud", 717, "5d4247"),
        ("StarCloud", 718, "efe0ef"),
        ("RainbowCloud", 719, "f5dcd9"),
        ("SiltBlock", 123, "545050"),
        ("RedStucco", 153, "e18375"),
        ("YellowStucco", 154, "c0b464"),
        ("GreenStucco", 155, "6ca27d"),
        ("GrayStucco", 156, "b4b5a8"),
        ("LivingFireBlock", 336, "eb5d08"),
        ("LivingCursedFireBlock", 340, "77ed08"),
        ("LivingDemonFireBlock", 341, "6b31c5"),
        ("LivingFrostFireBlock", 342, "20bde6"),
        ("LivingIchorBlock", 343, "f9c935"),
        ("LivingUltrabrightFireBlock", 344, "6afbda"),
        ("ActiveStoneBlock", 130, "747474"),
        ("InactiveStoneBlock", 131, "2f2f2f"),
        ("CorruptSandstone", 400, "58446c"),
        ("CrimsonSandstone", 401, "503f37"),
        ("HallowSandstone", 403, "8d709b"),
        ("LesionBlock", 474, "6a5557"),
        ("TeamBlockRed", 426, "99323f"),
        ("TeamBlockPink", 433, "732f99"),
        ("TeamBlockWhite", 434, "7f8195"),
        ("PineTreeBlock", 170, "165542"),
        ("MarbleBlock", 357, "afb9d1"),
        ("GraniteBlock", 369, "1b1941"),
        ("SpiderBlock", 498, "725549"),
        ("ChlorophyteBrick", 346, "2c672c"),
        ("CrimtaneBrick", 347, "4c2f36"),
        ("ShroomitePlating", 348, "3030ba"),
        ("CrimstoneBrick", 478, "9e5051"),
        ("SmoothSandstone", 479, "bf7649"),
        ("SolarBrick", 500, "6f363a"),
        ("VortexBrick", 501, "5c5864"),
        ("NebulaBrick", 502, "5d839d"),
        ("StardustBrick", 503, "b1733b"),
        ("GoldStarryGlassBlock", 507, "100719"),
        ("BlueStarryGlassBlock", 508, "090721"),
        ("AmethystStoneBlock", 67, "695d70"),
        ("TopazStoneBlock", 66, "6e6658"),
        ("SapphireStoneBlock", 63, "5b6472"),
        ("EmeraldStoneBlock", 65, "586e61"),
        ("RubyStoneBlock", 64, "725d62"),
        ("DiamondStoneBlock", 68, "5e6c6e"),
        ("AmberStoneBlock", 566, "786756"),
        ("ShimmerBrick", 667, "c3d9dc"),
        ("FallenStarBlock", 722, "bba736"),
        ("HallowedBrick", 735, "748780"),
        ("GothicBrick", 737, "1d231e"),
        ("OfficeBlock", 746, "46282f"),
        ("ForbiddenBlock", 747, "ac891d"),
        ("WaterBlock", 748, "03255f"),
        ("LunarBlockSolar", 415, "c85a1b"),
        ("LunarBlockVortex", 416, "1f9d8b"),
        ("LunarBlockNebula", 417, "8258bf"),
        ("LunarBlockStardust", 418, "497dc3"),
    ];

    // Appended after TerrainRows cubes so all legacy platform/terrain model indices stay fixed.
    private static readonly (string Id, int SourceRow, string Color)[] TerrainPlatformRows =
    [
        ("EbonwoodPlatform", 1, "494457"),
        ("RichMahoganyPlatform", 2, "663b3e"),
        ("PearlwoodPlatform", 3, "635a44"),
        ("BonePlatform", 4, "646449"),
        ("ShadewoodPlatform", 5, "3c4855"),
        ("BlueBrickPlatform", 6, "363e4e"),
        ("PinkBrickPlatform", 7, "5a2c45"),
        ("GreenBrickPlatform", 8, "3c4c48"),
        ("MetalShelf", 9, "59554b"),
        ("BrassShelf", 10, "3e3a35"),
        ("WoodShelf", 11, "42413e"),
        ("DungeonShelf", 12, "4f473e"),
        ("ObsidianPlatform", 13, "332121"),
        ("GlassPlatform", 14, "4c7589"),
        ("PumpkinPlatform", 15, "a16312"),
        ("SpookyPlatform", 16, "523e56"),
        ("PalmWoodPlatform", 17, "695333"),
        ("MushroomPlatform", 18, "514f5b"),
        ("BorealWoodPlatform", 19, "443a36"),
        ("SlimePlatform", 20, "3061bf"),
        ("SteampunkPlatform", 21, "70644c"),
        ("SkywarePlatform", 22, "60634d"),
        ("LivingWoodPlatform", 23, "413822"),
        ("HoneyPlatform", 24, "996e16"),
        ("CactusPlatform", 25, "2a5520"),
        ("MartianPlatform", 26, "677176"),
        ("MeteoritePlatform", 27, "674553"),
        ("GranitePlatform", 28, "232750"),
        ("MarblePlatform", 29, "69675b"),
        ("SpiderPlatform", 36, "788075"),
        ("LesionPlatform", 37, "513f41"),
        ("CrystalPlatform", 30, "552e7c"),
        ("LihzahrdPlatform", 33, "431710"),
        ("FleshPlatform", 34, "803139"),
        ("FrozenPlatform", 35, "5482be"),
        ("StonePlatform", 43, "595959"),
        ("AshWoodPlatform", 47, "504752"),
        ("CloudPlatform", 49, "b8dff0"),
        ("DemonitePlatform", 55, "424164"),
        ("SnowPlatform", 57, "7d97b7"),
        ("PinePlatform", 59, "4f2d1e"),
    ];

    // Appended after TerrainPlatformRows so all legacy numeric voxel IDs remain fixed.
    // Authentic vanilla 1.4.6.2 terrain cubes: grass variants, alt/evil/hellstone ores,
    // underground desert/slush/clay/hive/mushroom/cactus/life-crystal, and biome wood trunks.
    private static readonly (string Id, int Tile, string Color)[] VanillaOverhaulRows =
    [
        ("JungleGrass", 60, "58c437"),
        ("MushroomGrass", 70, "2e7cff"),
        ("AshGrass", 633, "e65529"),
        ("HellstoneOre", 58, "c74224"),
        ("ClayBlock", 40, "a66957"),
        ("SlushBlock", 224, "8db0c4"),
        ("HardenedSand", 397, "d6a468"),
        ("HiveBlock", 225, "c47b27"),
        ("TinOre", 166, "a79f79"),
        ("LeadOre", 167, "4e5e6e"),
        ("TungstenOre", 168, "8ba69a"),
        ("PlatinumOre", 169, "b8c7d9"),
        ("DemoniteOre", 22, "6b5ca8"),
        ("CrimtaneOre", 204, "a8333f"),
        ("CactusBlock", 80, "3d9936"),
        ("LifeCrystalBlock", 12, "f23873"),
        ("GlowingMushroomBlock", 72, "2f66e0"),
        ("BorealTrunk", 191, "6b5748"),
        ("MahoganyTrunk", 191, "8c4b45"),
        ("PalmTrunk", 191, "b89356"),
        ("EbonwoodTrunk", 191, "5c5273"),
        ("ShadewoodTrunk", 191, "5e4d57"),
        ("AshTrunk", 191, "524952"),
        ("CobwebBlock", 51, "e8edf2"),
        ("PearlwoodTrunk", 191, "d8c7e8"),
    ];

    // Minecart track voxel blocks (TileID 314/315/316). Appended after every existing row so
    // atlas rows and numeric voxel model IDs remain stable. Shapes are built per neighbor mask.
    private static readonly (string Id, string AccentColor)[] TrackRows =
    [
        ("MinecartTrack", "5c626d"),
        ("PressureTrack", "e0b83f"),
        ("BoosterTrack", "ee5e24"),
    ];

    // Vanilla Echo Block (TileID 541) appended after every legacy/track row so numeric voxel
    // model IDs remain stable. Authentic Tiles_541 sampling with shader-driven echo hiding.
    private static readonly (string Id, int Tile, string Color)[] EchoRows =
    [
        ("EchoBlock", 541, "3b8ea8"),
    ];

    // Vanilla infected ice blocks (TileID 163 CorruptIce / 164 HallowedIce / 200 FleshIce),
    // appended after every echo model so existing voxel model IDs and echo-coated aliases stay fixed.
    private static readonly (string Id, int Tile, string Color)[] TintedIceRows =
    [
        ("PurpleIceBlock", 163, "7e63c9"),
        ("PinkIceBlock", 164, "d68ed8"),
        ("RedIceBlock", 200, "cf4a58"),
    ];

    // Vanilla infected hardened sand blocks (TileID 398 HardenedEbonsand /
    // 399 HardenedCrimsand / 402 HardenedPearlsand), appended after tinted ice so every
    // pre-existing voxel model ID and echo-coated alias stays fixed.
    private static readonly (string Id, int Tile, string Color)[] InfectedHardenedSandRows =
    [
        ("CorruptHardenedSand", 398, "5c4f70"),
        ("CrimsonHardenedSand", 399, "5a3f3a"),
        ("HallowHardenedSand", 402, "a98cc0"),
    ];

    // Vanilla cracked dungeon bricks (TileID 481 CrackedBlue / 482 CrackedGreen /
    // 483 CrackedPink), appended after infected hardened sand so every pre-existing
    // voxel model ID and echo-coated alias stays fixed.
    private static readonly (string Id, int Tile, string Color)[] CrackedBrickRows =
    [
        ("CrackedBlueBrick", 481, "3b5a94"),
        ("CrackedGreenBrick", 482, "4f8860"),
        ("CrackedPinkBrick", 483, "b35b86"),
    ];

    // Vanilla TileID 71 MushroomPlants (small glowing mushroom cutout plant),
    // appended after cracked bricks so every pre-existing voxel model ID stays fixed.
    private static readonly (string Id, int Tile, string Color)[] GlowPlantRows =
    [
        ("MushroomPlants", 71, "5f8cff"),
    ];

    // Vanilla TileID 637 AshPlants (Underworld AshGrass cutout flora), appended after
    // MushroomPlants so every pre-existing voxel model ID stays fixed.
    private static readonly (string Id, int Tile, string Color)[] AshPlantRows =
    [
        ("AshPlants", 637, "e65529"),
    ];
    // Vanilla Tiles_637 strip has 11 frames: default placement picks 0..5; FinishRemixWorld
    // central Underworld bands override to flower frames 6..10. Every frame gets its own
    // appended atlas row/model alias mapped back to block id AshPlants.
    public const int AshPlantFrameCount = 11;

    // Vanilla TileID 62 JungleVines (FinishNotTheBees converts supported Vines to this),
    // appended after every AshPlants frame so all existing model IDs remain stable.
    private static readonly (string Id, int Tile, string Color)[] LatePlantRows =
    [
        ("JungleVines", 62, "3f7a2f"),
        ("Larva", 231, "6b5a2a"),
    ];

    // Vanilla 11 moss tiles (TileID.Sets.Moss / Main.tileMoss: 179..183, 381, 534, 536,
    // 539, 625, 627), their 11 moss-brick conversions (TileID.Sets.MossBrick: 512..517,
    // 535, 537, 540, 626, 628), the 6 crafted moss blocks (687..692) and Chlorophyte Ore
    // (TileID 211). Appended last so every legacy model ID and echo-coated alias stays fixed.
    private static readonly (string Id, int Tile, string Color)[] MossAndChlorophyteRows =
    [
        ("GreenMoss", 179, "586864"),
        ("BrownMoss", 180, "676858"),
        ("RedMoss", 181, "685a58"),
        ("BlueMoss", 182, "576069"),
        ("PurpleMoss", 183, "655868"),
        ("LavaMoss", 381, "7e6154"),
        ("KryptonMoss", 534, "697e59"),
        ("XenonMoss", 536, "547579"),
        ("ArgonMoss", 539, "79586f"),
        ("VioletMoss", 625, "8f5992"),
        ("RainbowMoss", 627, "878787"),
        ("GreenMossBrick", 512, "42675e"),
        ("BrownMossBrick", 513, "696b57"),
        ("RedMossBrick", 514, "6d5f5b"),
        ("BlueMossBrick", 515, "505d68"),
        ("PurpleMossBrick", 516, "6d6177"),
        ("LavaMossBrick", 517, "7d6d65"),
        ("KryptonMossBrick", 535, "657064"),
        ("XenonMossBrick", 537, "5f6f72"),
        ("ArgonMossBrick", 540, "7b6474"),
        ("VioletMossBrick", 626, "855689"),
        ("RainbowMossBrick", 628, "7f7f7f"),
        ("LavaMossBlock", 687, "982904"),
        ("ArgonMossBlock", 688, "871161"),
        ("KryptonMossBlock", 689, "20823c"),
        ("XenonMossBlock", 690, "086888"),
        ("VioletMossBlock", 691, "561373"),
        ("RainbowMossBlock", 692, "484848"),
        ("ChlorophyteOre", 211, "42872b"),
    ];

    // Vanilla TileID 184 LongMoss. 11 moss color styles (22px frameX columns) x 4 texture
    // attachment groups (frameY rows 0/54/108/162) x 3 random frame variants. Every atlas row
    // and cutout model is appended after the moss/Chlorophyte rows so existing model IDs stay
    // fixed. The 2D four-way attachment maps to six 3D support faces: the -Z/+Z faces reuse the
    // left/right texture groups with rotated horizontal-plane geometry.
    public const int LongMossTileId = 184;
    public const int LongMossStyleCount = 11;
    public const int LongMossAttachmentGroupCount = 4;
    public const int LongMossFrameVariantCount = 3;
    public const int LongMossFaceCount = 6;
    public const int LongMossAtlasRowCount =
        LongMossStyleCount * LongMossAttachmentGroupCount * LongMossFrameVariantCount;

    /// <summary>Texture attachment group for a 3D support face (0 -Y, 1 +Y, 2 -X, 3 +X, 4 -Z, 5 +Z).</summary>
    public static int LongMossAttachmentGroup(int supportFace) => supportFace switch
    {
        0 => 0,
        1 => 1,
        2 or 4 => 2,
        3 or 5 => 3,
        _ => 0,
    };

    public static string LongMossModelResourceName(int style, int supportFace, int frameVariant)
    {
        int s = Mathf.Clamp(style, 0, LongMossStyleCount - 1);
        int f = ((supportFace % LongMossFaceCount) + LongMossFaceCount) % LongMossFaceCount;
        int v = ((frameVariant % LongMossFrameVariantCount) + LongMossFrameVariantCount) % LongMossFrameVariantCount;
        return s == 0 && f == 0 && v == 0
            ? "longmoss"
            : $"longmoss_s{s}_f{f}_v{v}";
    }

    public static IEnumerable<(string ResourceName, int Style, int SupportFace, int FrameVariant)> LongMossModelAliases
    {
        get
        {
            for (int style = 0; style < LongMossStyleCount; style++)
                for (int face = 0; face < LongMossFaceCount; face++)
                    for (int variant = 0; variant < LongMossFrameVariantCount; variant++)
                        yield return (LongMossModelResourceName(style, face, variant), style, face, variant);
        }
    }

    // Vanilla Corrupt/Crimson surface flora and chasm growth cutouts (TileIDs 24, 32, 636,
    // 201, 352, 205), appended after LongMoss so all previous model IDs stay fixed. These
    // are also the real blocks killed by WorldGen.Convert case 9 purify cleanup.
    private static readonly (string Id, int Tile, string Color)[] EvilPlantRows =
    [
        ("CorruptPlants", 24, "8978c7"),
        ("CorruptThorns", 32, "8978c7"),
        ("CorruptVines", 636, "8978c7"),
        ("CrimsonPlants", 201, "b74544"),
        ("CrimsonThorns", 352, "b74544"),
        ("CrimsonVines", 205, "b74544"),
    ];

    // Vanilla alchemy herbs Immature/Mature/Blooming (TileIDs 82/83/84), 7 style columns
    // each, appended after EvilPlantRows so every earlier numeric model ID stays fixed.
    private static readonly (string Id, int Tile, string Color, int Style, int Stage)[] HerbRows =
    [
        ("DaybloomImmature", 82, "e8c84a", 0, 0),
        ("DaybloomMature", 83, "e8c84a", 0, 1),
        ("DaybloomBlooming", 84, "e8c84a", 0, 2),
        ("MoonglowImmature", 82, "5d80e8", 1, 0),
        ("MoonglowMature", 83, "5d80e8", 1, 1),
        ("MoonglowBlooming", 84, "5d80e8", 1, 2),
        ("BlinkrootImmature", 82, "d7b14c", 2, 0),
        ("BlinkrootMature", 83, "d7b14c", 2, 1),
        ("BlinkrootBlooming", 84, "d7b14c", 2, 2),
        ("DeathweedImmature", 82, "7d4a9c", 3, 0),
        ("DeathweedMature", 83, "7d4a9c", 3, 1),
        ("DeathweedBlooming", 84, "7d4a9c", 3, 2),
        ("WaterleafImmature", 82, "4b91d8", 4, 0),
        ("WaterleafMature", 83, "4b91d8", 4, 1),
        ("WaterleafBlooming", 84, "4b91d8", 4, 2),
        ("FireblossomImmature", 82, "e66b2f", 5, 0),
        ("FireblossomMature", 83, "e66b2f", 5, 1),
        ("FireblossomBlooming", 84, "e66b2f", 5, 2),
        ("ShiverthornImmature", 82, "8bcbe8", 6, 0),
        ("ShiverthornMature", 83, "8bcbe8", 6, 1),
        ("ShiverthornBlooming", 84, "8bcbe8", 6, 2),
    ];

    // Vanilla TileID 477/492 mowed GolfGrass/GolfGrassHallowed and TileID 661/662
    // Corrupt/CrimsonJungleGrass cubes, appended after HerbRows so numeric model IDs stay fixed.
    private static readonly (string Id, int Tile, string Color, bool OnMud)[] FrontierGrassRows =
    [
        ("GolfGrass", 477, "60af38", false),
        ("GolfGrassHallowed", 492, "4ec1e3", false),
        ("CorruptJungleGrass", 661, "8978c7", true),
        ("CrimsonJungleGrass", 662, "b74544", true),
    ];

    // Vanilla TileID 69 JungleThorns and TileID 655 PlanteraThorns cutouts, appended after
    // FrontierGrassRows so every earlier numeric model ID stays fixed.
    private static readonly (string Id, int Tile, string Color)[] ThornRows =
    [
        ("JungleThorns", 69, "a8794a"),
        ("PlanteraThorns", 655, "c26bc4"),
    ];

    // Vanilla TileID 191 LivingWood terrain cubes (Living Tree / Drunk dungeon tree), appended
    // after every earlier row so legacy numeric voxel model IDs stay fixed.
    private static readonly (string Id, int Tile, string Color)[] LivingWoodRows =
    [
        ("LivingWood", 191, "8a5a3c"),
    ];

    // Vanilla common sapling tile sheets (TileIDs 20/590/595/615), appended after LivingWood
    // so every legacy model index remains fixed. Each row renders as a 16x32 (2-voxel tall)
    // crossed cutout mesh built from two 16x16 atlas rows (lower/upper cell of the vanilla 1x2 tile).
    private static readonly (string Id, int Tile, int Style, int SourceCol)[] SaplingRows =
    [
        ("ForestSapling", 20, 0, 0),
        ("SnowSapling", 20, 1, 3),
        ("JungleSapling", 20, 2, 6),
        ("CorruptSapling", 20, 3, 9),
        ("CrimsonSapling", 20, 4, 12),
        ("HallowedSapling", 20, 5, 15),
        ("PalmSapling", 20, 6, 18),
        ("PalmHallowedSapling", 20, 7, 21),
        ("PalmCrimsonSapling", 20, 8, 24),
        ("PalmCorruptSapling", 20, 9, 27),
        ("AshSapling", 20, 10, 30),
        ("TopazGemSapling", 590, 0, 0),
        ("AmethystGemSapling", 590, 1, 3),
        ("SapphireGemSapling", 590, 2, 6),
        ("EmeraldGemSapling", 590, 3, 9),
        ("RubyGemSapling", 590, 4, 12),
        ("DiamondGemSapling", 590, 5, 15),
        ("AmberGemSapling", 590, 6, 18),
        ("SakuraSapling", 595, 0, 0),
        ("WillowSapling", 615, 0, 0),
    ];

    // Vanilla gem tree (TileIDs 583..589) and Sakura/Willow (596/616) 3D trunk + foliage cubes.
    // Appended after sapling rows so all earlier model indices stay unchanged.
    private static readonly (string Id, int Tile, string Color, bool Leaves)[] SaplingTreeRows =
    [
        ("TopazGemTreeTrunk", 583, "b08a3e", false),
        ("TopazGemTreeLeaves", 583, "f0cf57", true),
        ("AmethystGemTreeTrunk", 584, "75518f", false),
        ("AmethystGemTreeLeaves", 584, "b779e6", true),
        ("SapphireGemTreeTrunk", 585, "4a6195", false),
        ("SapphireGemTreeLeaves", 585, "5f8ee6", true),
        ("EmeraldGemTreeTrunk", 586, "4b7a56", false),
        ("EmeraldGemTreeLeaves", 586, "50c879", true),
        ("RubyGemTreeTrunk", 587, "87404d", false),
        ("RubyGemTreeLeaves", 587, "db455d", true),
        ("DiamondGemTreeTrunk", 588, "80949c", false),
        ("DiamondGemTreeLeaves", 588, "b9e4ef", true),
        ("AmberGemTreeTrunk", 589, "9a6d37", false),
        ("AmberGemTreeLeaves", 589, "e69a3b", true),
        ("SakuraTrunk", 596, "6d4a50", false),
        ("SakuraLeaves", 596, "ee8fb0", true),
        ("WillowTrunk", 616, "6a5836", false),
        ("WillowLeaves", 616, "d9c75c", true),
    ];

    // Vanilla Main.tileRope climbable tiles appended after every existing atlas row and
    // voxel model so all legacy numeric model IDs remain stable.
    private static readonly (string Id, int Tile, string Color)[] RopeRows =
    [
        ("Rope", 213, "9c7a3c"),
        ("Chain", 214, "77777f"),
        ("VineRope", 353, "2fa83a"),
        ("SilkRope", 365, "7b72c9"),
        ("WebRope", 366, "c9cfd8"),
        ("SillyStreamerBlue", 449, "2f8be0"),
        ("SillyStreamerGreen", 450, "55c84a"),
        ("SillyStreamerPink", 451, "d84a9a"),
    ];

    public static string HerbBlockId(int style, int stage) =>
        style >= 0 && style < 7 && stage >= 0 && stage < 3
            ? HerbRows[style * 3 + stage].Id : string.Empty;

    public static bool TryGetHerbBlockVariant(string? id, out int style, out int stage)
    {
        style = -1;
        stage = -1;
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < HerbRows.Length; i++)
            if (HerbRows[i].Id == id)
            {
                style = HerbRows[i].Style;
                stage = HerbRows[i].Stage;
                return true;
            }
        return false;
    }

    private static bool _echoBlocksVisible;
    public static bool EchoBlocksVisible => _echoBlocksVisible;
    private static readonly Dictionary<int, int> EchoCoatedByBase = new();
    private static readonly Dictionary<int, int> EchoBaseByCoated = new();

    // Vanilla TileID for each voxel block ID (used by Player.PickTile / GetPickaxeDamage parity).
    // Platforms all sample Tiles_19 (TileID 19) while TerrainPlatformRows stores their source row;
    // the three minecart-rail blocks share TileID 314 (3D maps pressure/booster rails onto it).
    private static readonly Dictionary<string, int> TileIdsById = new(StringComparer.Ordinal);
    private static bool _tileIdsPopulated;

    private static void EnsureTileIds()
    {
        if (_tileIdsPopulated) return;
        _tileIdsPopulated = true;
        foreach (var row in Palette) TileIdsById[row.Id] = row.Tile;
        foreach (var row in ExtraRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in PostRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in LateExtraRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in TerrainRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in TerrainPlatformRows) TileIdsById[row.Id] = 19;
        foreach (var row in VanillaOverhaulRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in TrackRows) TileIdsById[row.Id] = 314;
        foreach (var row in EchoRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in TintedIceRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in InfectedHardenedSandRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in CrackedBrickRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in GlowPlantRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in AshPlantRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in LatePlantRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in MossAndChlorophyteRows) TileIdsById[row.Id] = row.Tile;
        TileIdsById["LongMoss"] = LongMossTileId;
        foreach (var row in EvilPlantRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in HerbRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in FrontierGrassRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in ThornRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in LivingWoodRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in SaplingRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in SaplingTreeRows) TileIdsById[row.Id] = row.Tile;
        foreach (var row in RopeRows) TileIdsById[row.Id] = row.Tile;
        TileIdsById["RadioThingMonolith"] = 733;
    }

    /// <summary>Vanilla TileID for a voxel block ID, or -1 when unmapped (e.g. Air).</summary>
    public static int TileIdOf(string id)
    {
        EnsureTileIds();
        return TileIdsById.TryGetValue(id, out int tile) ? tile : -1;
    }

    public static IReadOnlyDictionary<string, int> AllTileIds
    {
        get
        {
            EnsureTileIds();
            return TileIdsById;
        }
    }

    private static readonly Dictionary<string, int> PlatformRowById = new(StringComparer.Ordinal);
    private static bool _platformRowsPopulated;

    private static void EnsurePlatformRows()
    {
        if (_platformRowsPopulated) return;
        _platformRowsPopulated = true;
        PlatformRowById["WoodPlatform"] = 0;
        PlatformRowById["GoldenPlatform"] = 31;
        foreach (var row in TerrainPlatformRows)
            PlatformRowById[row.Id] = row.SourceRow;
    }

    /// <summary>Tiles_19 platform style row (Tile.frameY / 18) for a platform block, or -1.</summary>
    public static int PlatformRowOf(string id)
    {
        EnsurePlatformRows();
        return PlatformRowById.TryGetValue(id, out int row) ? row : -1;
    }

    public static int CoatedModel(int baseModel) =>
        EchoCoatedByBase.TryGetValue(baseModel, out int coated) ? coated : 0;

    public static int BaseModel(int model) =>
        EchoBaseByCoated.TryGetValue(model, out int baseModel) ? baseModel : model;

    public static bool IsCoatedModel(int model) => EchoBaseByCoated.ContainsKey(model);

    public static IEnumerable<(int Coated, int Base)> CoatedModelAliases
    {
        get
        {
            foreach (var (baseModel, coated) in EchoCoatedByBase)
                yield return (coated, baseModel);
        }
    }

    private static readonly string[] FrameVariantTrunkIds =
    [
        "Trunk", "BorealTrunk", "MahoganyTrunk", "PalmTrunk",
        "EbonwoodTrunk", "ShadewoodTrunk", "AshTrunk", "PearlwoodTrunk",
        "LivingWood",
    ];

    /// <summary>Appended model aliases carrying equivalent 2D branch/root or arm frame metadata.</summary>
    public static IEnumerable<(string ResourceName, string BlockId, TileFrameKind FrameKind)> TreeCactusFrameAliases
    {
        get
        {
            foreach (string trunkId in FrameVariantTrunkIds)
                yield return (trunkId.ToLowerInvariant() + "_branch", trunkId, TileFrameKind.TreeBranchOrRoot);
            yield return ("cactusblock_arm", "CactusBlock", TileFrameKind.CactusArm);
        }
    }

    public static IEnumerable<(string ResourceName, string BlockId)> PlantVariantModelAliases
    {
        get
        {
            foreach (var row in AshPlantRows)
                for (int frame = 1; frame < AshPlantFrameCount; frame++)
                    yield return ($"{row.Id.ToLowerInvariant()}_f{frame}", row.Id);
            foreach (var alias in LongMossModelAliases)
                if (alias.ResourceName != "longmoss")
                    yield return (alias.ResourceName, "LongMoss");
            yield return (HallowedPlantFlowerAlias, "HallowedPlants");
        }
    }

    public static void SetEchoBlocksVisible(bool visible)
    {
        if (_echoBlocksVisible == visible) return;
        _echoBlocksVisible = visible;
        foreach (var material in LightingMaterials)
            material.SetShaderParameter("show_echo_blocks", visible);
    }

    public const int TrackConnectPosX = 1;
    public const int TrackConnectNegX = 2;
    public const int TrackConnectPosZ = 4;
    public const int TrackConnectNegZ = 8;

    public sealed class PropLodSpec
    {
        public required int ModelIndex { get; init; }
        public required string ResourceName { get; init; }
        public required Mesh Lod0Mesh { get; init; }
        public required Mesh Lod1Mesh { get; init; }
        public required ShaderMaterial Lod0Material { get; init; }
        public required ShaderMaterial Lod1Material { get; init; }
        public required bool IsEchoCoated { get; init; }
        public required bool IsHeroProp { get; init; }
    }

    private const int AtlasVariants = 3;
    private static bool _installed;
    private static readonly List<ShaderMaterial> LightingMaterials = new();
    private static readonly Dictionary<string, (Mesh Lod0, Mesh Lod1)> StagedPropLods = new();
    private static readonly Dictionary<int, PropLodSpec> _propLodByModelIndex = new();
    private static readonly Dictionary<string, PropLodSpec> _propLodByName = new();

    public static IReadOnlyDictionary<int, PropLodSpec> PropLodByModelIndex => _propLodByModelIndex;
    public static IReadOnlyDictionary<string, PropLodSpec> PropLodByName => _propLodByName;
    public static ShaderMaterial? PropLod0Material { get; private set; }
    public static ShaderMaterial? PropLod1Material { get; private set; }
    public static ShaderMaterial? CoatedPropLod0Material { get; private set; }
    public static ShaderMaterial? CoatedPropLod1Material { get; private set; }

    /// <summary>Update the shared voxel light volume sampled by every terrain material.</summary>
    /// <summary>
    /// Build an inactive-tile ghost material using the block_atlas-compatible shader and
    /// register it with the shared lighting/fog/biome-tint update list.
    /// </summary>
    public static ShaderMaterial CreateInactiveGhostMaterial(VoxelBlockyModel model)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_inactive.gdshader"),
        };
        if (model.GetMaterialOverride(0) is ShaderMaterial source)
        {
            foreach (string param in InactiveCopiedParams)
                material.SetShaderParameter(param, source.GetShaderParameter(param));
        }
        material.SetShaderParameter("inactive_tint", 0.4f);
        material.SetShaderParameter("inactive_alpha", 0.62f);
        LightingMaterials.Add(material);
        return material;
    }

    private static readonly string[] InactiveCopiedParams =
    [
        "atlas", "atlas_size", "atlas_variants", "grass_row", "leaf_row",
        "echo_block_row", "show_echo_blocks", "hide_when_echo_hidden",
        "light_volume", "light_volume_enabled", "light_origin", "light_size",
        "far_sun_exposure", "far_sun_min_y", "sun_light", "ambient_light",
        "sun_direction", "biome_tint_map", "biome_tint_enabled",
        "biome_tint_origin", "biome_tint_size", "horizon_fog_color",
        "horizon_fog_start", "horizon_fog_end", "horizon_fog_strength",
    ];

    public static void SetLightVolume(Texture3D volume, Vector3 origin, Vector3 size, float farSunMinY = 32f)
    {
        foreach (var material in LightingMaterials)
        {
            material.SetShaderParameter("light_volume", volume);
            material.SetShaderParameter("light_origin", origin);
            material.SetShaderParameter("light_size", size);
            material.SetShaderParameter("far_sun_min_y", farSunMinY);
            material.SetShaderParameter("light_volume_enabled", true);
        }
    }

    /// <summary>Update dynamic sunlight color, sun direction and ambient light without rebuilding the grid.</summary>
    public static void SetSkyLight(Color sunLight, Color ambientLight, Vector3 sunDirection)
    {
        var sun = new Vector3(sunLight.R, sunLight.G, sunLight.B);
        var ambient = new Vector3(ambientLight.R, ambientLight.G, ambientLight.B);
        foreach (var material in LightingMaterials)
        {
            material.SetShaderParameter("sun_light", sun);
            material.SetShaderParameter("ambient_light", ambient);
            material.SetShaderParameter("sun_direction", sunDirection);
        }
    }

    /// <summary>Update the world-space biome foliage tint map sampled by Leaves blocks.</summary>
    public static void SetBiomeTintMap(Texture2D map, Vector2 origin, Vector2 size)
    {
        foreach (var material in LightingMaterials)
        {
            material.SetShaderParameter("biome_tint_map", map);
            material.SetShaderParameter("biome_tint_origin", origin);
            material.SetShaderParameter("biome_tint_size", size);
            material.SetShaderParameter("biome_tint_enabled", true);
        }
    }

    /// <summary>Update seamless shader-space aerial horizon haze and outside-volume sun exposure.</summary>
    public static void SetHorizonFog(Color color, float start, float end, float strength, float farSunExposure)
    {
        var fogCol = new Vector3(color.R, color.G, color.B);
        foreach (var material in LightingMaterials)
        {
            material.SetShaderParameter("horizon_fog_color", fogCol);
            material.SetShaderParameter("horizon_fog_start", start);
            material.SetShaderParameter("horizon_fog_end", end);
            material.SetShaderParameter("horizon_fog_strength", strength);
            material.SetShaderParameter("far_sun_exposure", farSunExposure);
        }
    }

    /// <summary>Update wind speed for gentle vanilla TilesSwayInWind flora animation.</summary>
    public static void SetWindSpeed(float windSpeed)
    {
        foreach (var material in LightingMaterials)
            material.SetShaderParameter("wind_speed", windSpeed);
    }

    private static void SetAtlasCell(Image atlas, int variant, int col, int row, int x, int y, Color color, int pixels = 16)
    {
        atlas.SetPixel((variant * 3 + col) * pixels + x, row * pixels + y, color);
    }

    private static Image? LoadWorldStyleImage(string name)
    {
        string path = $"res://resources/images/world_style/{name}.png";
        if (!ResourceLoader.Exists(path)) return null;
        var tex = GD.Load<Texture2D>(path);
        var img = tex?.GetImage();
        if (img == null || img.IsEmpty()) return null;
        if (img.IsCompressed()) img.Decompress();
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        return img;
    }

    /// <summary>Sample one of the 3 authentic vanilla interior variants (18,18), (36,18), (54,18).</summary>
    private static Color SampleInterior(Image? source, int variant, int x, int y, Color fallback)
    {
        if (source == null) return fallback;
        int sx = (1 + (variant % 3)) * 18 + x;
        int sy = 18 + y;
        if (sx < source.GetWidth() && sy < source.GetHeight())
        {
            var c = source.GetPixel(sx, sy);
            if (c.A >= 0.5f) return c;
        }
        return Sample(source, 18 + x, 18 + y, fallback);
    }

    /// <summary>Sample authentic vanilla surface grass overhang from row 0 cols 1..3 without black top-border dots.</summary>
    private static Color SampleGrassSide(Image? source, int variant, int x, int y, Color fallbackTop, Color fallbackBottom)
    {
        Color fallback = y <= 5 + (x * 7 % 3) ? fallbackTop : fallbackBottom;
        if (source == null) return fallback;
        int sx = (1 + (variant % 3)) * 18 + x;
        if (sx >= source.GetWidth()) sx = 18 + x;
        // Vanilla row 0 y=0..3 contains the 2D silhouette outline; rows y=4..15 are the lush
        // hanging grass blades blending smoothly into dirt/mud/ash below.
        int sy = y < 12 ? y + 4 : y;
        if (y >= 12) return fallbackBottom;
        if (sx < source.GetWidth() && sy < source.GetHeight())
        {
            var c = source.GetPixel(sx, sy);
            if (c.A >= 0.5f)
            {
                // Subtle crisp shaded top lip on y=0 without harsh black polka-dot dashes.
                if (y == 0) return c.Darkened(0.18f);
                return c;
            }
        }
        return fallbackBottom;
    }

    /// <summary>Build a seamless waffle-free, outline-free grass turf top surface directly from row 0 y=4..9 turf pixels.</summary>
    private static Color SampleSeamlessGrassTop(Image? source, int variant, int x, int y, Color fallback)
    {
        if (source == null) return fallback;
        // Vanilla grass tiles use 2x2 pixel blocks; y=0..3 carry the black top outline, while
        // y=4..9 across cols 1..3 are 100% pure sunlit/midtone/shaded grass turf (0 dark outline pixels).
        int blockY = y >> 1;
        int blockX = x >> 1;
        int hash = ((blockX * 37 + blockY * 73 + variant * 19) & 0x7FFFFFFF);
        int colVariant = (variant + (hash % 3)) % 3;
        int u = ((blockX * 2 + (blockY % 4) * 4 + variant * 6) & 14) + (x & 1);
        // Weight toward sunlit highlight (y=4..5) and rich midtone (y=6..7) with organic shaded tufts (y=8..9).
        int shadeBand = (hash >> 3) % 5;
        int sy = shadeBand switch
        {
            0 or 1 => 4 + (y & 1),
            2 or 3 => 6 + (y & 1),
            _ => 8 + (y & 1),
        };
        int sx = (1 + colVariant) * 18 + u;
        if (sx < source.GetWidth() && sy < source.GetHeight())
        {
            var c = source.GetPixel(sx, sy);
            if (c.A >= 0.5f) return c;
        }
        return Sample(source, 18 + x, 5, fallback);
    }

    /// <summary>Sample authentic vanilla tree bark from Tiles_5.png (groups 0..7) or Tiles_323.png (Palm) without 2D black outer bars.</summary>
    private static Color SampleTreeBark(Image? tiles5, Image? tiles323, string id, int variant, int x, int y, Color fallback)
    {
        // Map 0..15 across the pure inner 12px bark grain (x=4..15 inside the 20px frame) so
        // wide Living Trees and slender trunks both have crisp wood grain without black border seams.
        int innerX = 4 + (x * 12) / 16;
        float edgeShade = (x == 0 || x == 15) ? 0.88f : 1.0f;
        if (id == "PalmTrunk" && tiles323 != null)
        {
            int sx = (variant % 3) * 22 + innerX;
            int sy = 2 + y;
            if (sx < tiles323.GetWidth() && sy < tiles323.GetHeight())
            {
                var c = tiles323.GetPixel(sx, sy);
                if (c.A >= 0.5f) return new Color(c.R * edgeShade, c.G * edgeShade, c.B * edgeShade, 1f);
            }
        }
        int group = id switch
        {
            "Trunk" => 0,
            "EbonwoodTrunk" => 1,
            "MahoganyTrunk" => 2,
            "PearlwoodTrunk" => 3,
            "BorealTrunk" => 4,
            "ShadewoodTrunk" => 5,
            "GlowingMushroomBlock" => 7,
            _ => -1,
        };
        if (group >= 0 && tiles5 != null)
        {
            int sx = group * 176 + innerX;
            int sy = (variant % 3) * 22 + 2 + y;
            if (sx < tiles5.GetWidth() && sy < tiles5.GetHeight())
            {
                var c = tiles5.GetPixel(sx, sy);
                if (c.A >= 0.5f) return new Color(c.R * edgeShade, c.G * edgeShade, c.B * edgeShade, 1f);
            }
        }
        return fallback;
    }

    public static void Install(VoxelBlockyLibrary library)
    {
        if (_installed) return;
        const int pixels = 16;
        _echoBlocksVisible = false;
        var size = new Vector2I(3, Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length + TrackRows.Length + EchoRows.Length + TintedIceRows.Length + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length + HerbRows.Length + FrontierGrassRows.Length + ThornRows.Length + HallowedPlantFlowerAtlasRows + LivingWoodRows.Length + SaplingRows.Length * 2 + SaplingTreeRows.Length + RopeRows.Length);
        int ropeRowStart = size.Y - RopeRows.Length;
        int trailingSaplingRows = SaplingRows.Length * 2 + SaplingTreeRows.Length;
        int hallowedPlantFlowerRow = size.Y - RopeRows.Length - trailingSaplingRows - LivingWoodRows.Length - HallowedPlantFlowerAtlasRows;
        int livingWoodRowStart = size.Y - RopeRows.Length - trailingSaplingRows - LivingWoodRows.Length;
        int saplingRowStart = livingWoodRowStart + LivingWoodRows.Length;
        int saplingTreeRowStart = saplingRowStart + SaplingRows.Length * 2;
        int echoRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length + TrackRows.Length;
        using var atlas = Image.CreateEmpty(size.X * AtlasVariants * pixels, size.Y * pixels, false, Image.Format.Rgba8);
        using var tiles5 = LoadWorldStyleImage("Tiles_5");
        using var tiles323 = LoadWorldStyleImage("Tiles_323");
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_atlas.gdshader"),
        };
        material.SetShaderParameter("atlas_size", (Vector2)size);
        material.SetShaderParameter("atlas_variants", (float)AtlasVariants);
        material.SetShaderParameter("grass_row", (float)Array.FindIndex(Palette, p => p.Id == "Grass"));
        material.SetShaderParameter("leaf_row", (float)Array.FindIndex(Palette, p => p.Id == "Leaves"));
        material.SetShaderParameter("echo_block_row", (float)echoRowStart);
        material.SetShaderParameter("show_echo_blocks", false);
        LightingMaterials.Add(material);

        for (int row = 0; row < Palette.Length; row++)
        {
            var (id, tile, color) = Palette[row];
            string name = id.ToLowerInvariant();
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }

            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallbackBase = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + (y + variant * 3) * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fallback = new Color(
                            Mathf.Clamp(fallbackBase.R + variation, 0f, 1f),
                            Mathf.Clamp(fallbackBase.G + variation, 0f, 1f),
                            Mathf.Clamp(fallbackBase.B + variation, 0f, 1f));
                        Color pixel = SampleInterior(source, variant, x, y, fallback);
                        if (id == "Leaves")
                        {
                            // Keep authentic Tiles_192 emerald palette while lifting near-black crevices
                            // into rich shaded woodland green matching Forest.png tree crowns.
                            float r = Mathf.Clamp(pixel.R * 1.18f + 0.045f, 0.05f, 1f);
                            float g = Mathf.Clamp(pixel.G * 1.18f + 0.145f, 0.19f, 1f);
                            float b = Mathf.Clamp(pixel.B * 1.12f + 0.055f, 0.07f, 1f);
                            pixel = new Color(r, g, b);
                        }
                        var side = pixel;
                        var top = pixel;
                        var bottom = pixel;
                        if (id == "Trunk")
                        {
                            // Authentic vanilla Forest tree bark (Tiles_5 group 0) matching Forest.png.
                            var bark = SampleTreeBark(tiles5, tiles323, id, variant, x, y, pixel);
                            side = bark;
                            top = bark.Darkened(0.10f);
                            bottom = bark.Darkened(0.16f);
                        }
                        else if (id == "Grass")
                        {
                            bottom = atlas.GetPixel((variant * 3 + 0) * pixels + x, y);
                            top = SampleSeamlessGrassTop(source, variant, x, y, fallback);
                            side = SampleGrassSide(source, variant, x, y, top, bottom);
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
        FillExtraAtlasRows(atlas, pixels);
        FillPostAtlasRows(atlas, pixels);
        FillLateExtraAtlasRows(atlas, pixels);
        FillTerrainAtlasRows(atlas, pixels);
        FillTerrainPlatformAtlasRows(atlas, pixels);
        FillVanillaOverhaulAtlasRows(atlas, pixels, tiles5, tiles323);
        FillTrackAtlasRows(atlas, pixels);
        FillEchoAtlasRows(atlas, pixels);
        FillTintedIceAtlasRows(atlas, pixels);
        FillInfectedHardenedSandAtlasRows(atlas, pixels);
        FillCrackedBrickAtlasRows(atlas, pixels);
        FillGlowPlantAtlasRows(atlas, pixels);
        FillAshPlantAtlasRows(atlas, pixels);
        FillLatePlantAtlasRows(atlas, pixels);
        FillMossAndChlorophyteAtlasRows(atlas, pixels);
        FillLongMossAtlasRows(atlas, pixels);
        FillEvilPlantAtlasRows(atlas, pixels);
        FillHerbAtlasRows(atlas, pixels);
        FillFrontierGrassAtlasRows(atlas, pixels);
        FillThornAtlasRows(atlas, pixels);
        FillHallowedPlantFlowerAtlasRow(atlas, pixels, hallowedPlantFlowerRow);
        FillLivingWoodAtlasRows(atlas, pixels, livingWoodRowStart);
        FillSaplingAtlasRows(atlas, pixels, saplingRowStart);
        FillSaplingTreeAtlasRows(atlas, pixels, saplingTreeRowStart);
        FillRopeAtlasRows(atlas, pixels, ropeRowStart);
        var atlasTexture = ImageTexture.CreateFromImage(atlas);
        material.SetShaderParameter("atlas", atlasTexture);
        var cutoutMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_atlas_cutout.gdshader"),
        };
        cutoutMaterial.SetShaderParameter("atlas", atlasTexture);
        cutoutMaterial.SetShaderParameter("atlas_size", (Vector2)size);
        cutoutMaterial.SetShaderParameter("atlas_variants", (float)AtlasVariants);
        cutoutMaterial.SetShaderParameter("grass_row", (float)Array.FindIndex(Palette, p => p.Id == "Grass"));
        cutoutMaterial.SetShaderParameter("leaf_row", (float)Array.FindIndex(Palette, p => p.Id == "Leaves"));
        cutoutMaterial.SetShaderParameter("echo_block_row", (float)echoRowStart);
        cutoutMaterial.SetShaderParameter("show_echo_blocks", false);
        LightingMaterials.Add(cutoutMaterial);

        var coatedMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_atlas.gdshader"),
        };
        coatedMaterial.SetShaderParameter("atlas", atlasTexture);
        coatedMaterial.SetShaderParameter("atlas_size", (Vector2)size);
        coatedMaterial.SetShaderParameter("atlas_variants", (float)AtlasVariants);
        coatedMaterial.SetShaderParameter("grass_row", (float)Array.FindIndex(Palette, p => p.Id == "Grass"));
        coatedMaterial.SetShaderParameter("leaf_row", (float)Array.FindIndex(Palette, p => p.Id == "Leaves"));
        coatedMaterial.SetShaderParameter("echo_block_row", (float)echoRowStart);
        coatedMaterial.SetShaderParameter("show_echo_blocks", false);
        coatedMaterial.SetShaderParameter("hide_when_echo_hidden", true);
        LightingMaterials.Add(coatedMaterial);
        var coatedCutoutMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_atlas_cutout.gdshader"),
        };
        coatedCutoutMaterial.SetShaderParameter("atlas", atlasTexture);
        coatedCutoutMaterial.SetShaderParameter("atlas_size", (Vector2)size);
        coatedCutoutMaterial.SetShaderParameter("atlas_variants", (float)AtlasVariants);
        coatedCutoutMaterial.SetShaderParameter("grass_row", (float)Array.FindIndex(Palette, p => p.Id == "Grass"));
        coatedCutoutMaterial.SetShaderParameter("leaf_row", (float)Array.FindIndex(Palette, p => p.Id == "Leaves"));
        coatedCutoutMaterial.SetShaderParameter("echo_block_row", (float)echoRowStart);
        coatedCutoutMaterial.SetShaderParameter("show_echo_blocks", false);
        coatedCutoutMaterial.SetShaderParameter("hide_when_echo_hidden", true);
        LightingMaterials.Add(coatedCutoutMaterial);

        var propPalette = GD.Load<Texture2D>("res://resources/tiles/models/props_palette.png");
        var propMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_voxel_prop.gdshader"),
        };
        if (propPalette != null)
            propMaterial.SetShaderParameter("prop_palette", propPalette);
        propMaterial.SetShaderParameter("show_echo_blocks", false);
        propMaterial.SetShaderParameter("hide_when_echo_hidden", false);
        LightingMaterials.Add(propMaterial);

        var coatedPropMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_voxel_prop.gdshader"),
        };
        if (propPalette != null)
            coatedPropMaterial.SetShaderParameter("prop_palette", propPalette);
        coatedPropMaterial.SetShaderParameter("show_echo_blocks", false);
        coatedPropMaterial.SetShaderParameter("hide_when_echo_hidden", true);
        LightingMaterials.Add(coatedPropMaterial);

        PropLod0Material = propMaterial;
        PropLod1Material = cutoutMaterial;
        CoatedPropLod0Material = coatedPropMaterial;
        CoatedPropLod1Material = coatedCutoutMaterial;
        StagedPropLods.Clear();
        _propLodByModelIndex.Clear();
        _propLodByName.Clear();

        // Append legacy shaped variants after every base cube so existing voxel model IDs never shift.
        for (int row = 0; row < Palette.Length; row++)
        {
            string id = Palette[row].Id;
            if (!SupportsShaping(id)) continue;
            string baseName = id.ToLowerInvariant();
            for (int shape = 1; shape <= 5; shape++)
            {
                string name = baseName + ShapeSuffix(shape);
                if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                var model = new VoxelBlockyModelMesh
                {
                    ResourceName = name,
                    Mesh = BuildShapeMesh(shape, row, size),
                    CollisionAabbs = BuildShapeCollisionAabbs(shape),
                    CollisionMask = 1,
                    CullsNeighbors = false,
                };
                model.SetMaterialOverride(0, material);
                library.AddModel(model);
            }
        }

        // Append platforms and decorative cutout plants after all legacy variants.
        for (int extraIndex = 0; extraIndex < ExtraRows.Length; extraIndex++)
        {
            var extra = ExtraRows[extraIndex];
            int row = Palette.Length + extraIndex;
            string baseName = extra.Id.ToLowerInvariant();
            if (extra.Kind == ExtraKind.Platform)
            {
                for (int shape = 0; shape <= 3; shape++)
                {
                    string name = baseName + ShapeSuffix(shape);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildPlatformMesh(shape, row, size),
                        CollisionAabbs = BuildPlatformCollisionAabbs(shape),
                        CollisionMask = 1,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
            else
            {
                if (library.GetModelIndexFromResourceName(baseName) >= 0) continue;
                var mesh = LoadOrBuildPlantMesh(baseName, row, size, propMaterial, cutoutMaterial, out var plantMat);
                var model = new VoxelBlockyModelMesh
                {
                    ResourceName = baseName,
                    Mesh = mesh,
                    CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                    CollisionMask = 1,
                    CullsNeighbors = false,
                    TransparencyIndex = 1,
                    LodSkirtsEnabled = false,
                };
                model.SetMeshCollisionEnabled(0, false);
                model.SetMaterialOverride(0, plantMat);
                library.AddModel(model);
            }
        }
        // Append Hardmode/Aether progression cubes after all platform/plant models.
        for (int postIndex = 0; postIndex < PostRows.Length; postIndex++)
        {
            var (id, tile, color) = PostRows[postIndex];
            int row = Palette.Length + ExtraRows.Length + postIndex;
            string name = id.ToLowerInvariant();
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
        }
        // Append late platform models (GoldenPlatform) after all existing progression cubes.
        int lateRowStart = Palette.Length + ExtraRows.Length + PostRows.Length;
        for (int lateIndex = 0; lateIndex < LateExtraRows.Length; lateIndex++)
        {
            var extra = LateExtraRows[lateIndex];
            int row = lateRowStart + lateIndex;
            string baseName = extra.Id.ToLowerInvariant();
            if (extra.Kind == ExtraKind.Platform)
            {
                for (int shape = 0; shape <= 3; shape++)
                {
                    string name = baseName + ShapeSuffix(shape);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildPlatformMesh(shape, row, size),
                        CollisionAabbs = BuildPlatformCollisionAabbs(shape),
                        CollisionMask = 1,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
        }
        // Radio Thing monolith (TileID 733): the voxel slot is an invisible full-cube
        // collider; SpecialEquipmentController renders the authentic Tiles_733 3x3
        // billboard at the placed cell and drives the sepia screen shader.
        if (library.GetModelIndexFromResourceName("radiothingmonolith") < 0)
        {
            var monolith = new VoxelBlockyModelMesh
            {
                ResourceName = "radiothingmonolith",
                Mesh = BuildPlaceholderCubeMesh(),
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                LodSkirtsEnabled = false,
            };
            monolith.SetMaterialOverride(0, new StandardMaterial3D
            {
                AlbedoColor = new Color(0, 0, 0, 0),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            });
            library.AddModel(monolith);
        }
        // Append terrain brick/crafted-stone cubes after all preceding models so every legacy
        // numeric voxel model index remains stable.
        int terrainRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length;
        for (int terrainIndex = 0; terrainIndex < TerrainRows.Length; terrainIndex++)
        {
            var (id, tile, color) = TerrainRows[terrainIndex];
            int row = terrainRowStart + terrainIndex;
            string name = id.ToLowerInvariant();
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
        }
        // Append platform/shelf models after all terrain cubes so legacy numeric voxel IDs stay fixed.
        int terrainPlatformRowStart = terrainRowStart + TerrainRows.Length;
        for (int platformIndex = 0; platformIndex < TerrainPlatformRows.Length; platformIndex++)
        {
            var (id, sourceRow, color) = TerrainPlatformRows[platformIndex];
            int row = terrainPlatformRowStart + platformIndex;
            string baseName = id.ToLowerInvariant();
            for (int shape = 0; shape <= 3; shape++)
            {
                string name = baseName + ShapeSuffix(shape);
                if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                var model = new VoxelBlockyModelMesh
                {
                    ResourceName = name,
                    Mesh = BuildPlatformMesh(shape, row, size),
                    CollisionAabbs = BuildPlatformCollisionAabbs(shape),
                    CollisionMask = 1,
                    CullsNeighbors = false,
                    LodSkirtsEnabled = false,
                };
                model.SetMaterialOverride(0, material);
                library.AddModel(model);
            }
        }
        // Append vanilla overhaul terrain cubes & cutout cobweb after all preceding models.
        int overhaulRowStart = terrainPlatformRowStart + TerrainPlatformRows.Length;
        for (int overhaulIndex = 0; overhaulIndex < VanillaOverhaulRows.Length; overhaulIndex++)
        {
            var (id, tile, color) = VanillaOverhaulRows[overhaulIndex];
            int row = overhaulRowStart + overhaulIndex;
            string name = id.ToLowerInvariant();
            if (id == "CobwebBlock")
            {
                if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                var webMesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var webMat);
                var web = new VoxelBlockyModelMesh
                {
                    ResourceName = name,
                    Mesh = webMesh,
                    CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                    CollisionMask = 1,
                    CullsNeighbors = false,
                    TransparencyIndex = 1,
                    LodSkirtsEnabled = false,
                };
                web.SetMeshCollisionEnabled(0, false);
                web.SetMaterialOverride(0, webMat);
                library.AddModel(web);
                continue;
            }
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
        }
        // Append hammer shapes for all remaining cube blocks (PostRows, TerrainRows and
        // VanillaOverhaulRows were previously unshapeable: Blocks.Model(id, shape) returned 0).
        // Keep them after every legacy model so existing saved voxel model IDs never shift.
        int postRowStart = Palette.Length + ExtraRows.Length;
        for (int postIndex = 0; postIndex < PostRows.Length; postIndex++)
            AppendShapeVariants(library, material, size, PostRows[postIndex].Id, postRowStart + postIndex);
        for (int terrainIndex = 0; terrainIndex < TerrainRows.Length; terrainIndex++)
            AppendShapeVariants(library, material, size, TerrainRows[terrainIndex].Id, terrainRowStart + terrainIndex);
        for (int overhaulIndex = 0; overhaulIndex < VanillaOverhaulRows.Length; overhaulIndex++)
            AppendShapeVariants(library, material, size, VanillaOverhaulRows[overhaulIndex].Id,
                overhaulRowStart + overhaulIndex);
        // Append minecart track models (16 connection masks per track block) after all shapes.
        int trackRowStart = overhaulRowStart + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            string baseName = TrackRows[trackIndex].Id.ToLowerInvariant();
            int row = trackRowStart + trackIndex;
            for (int mask = 0; mask < 16; mask++)
            {
                string name = mask == 0 ? baseName : baseName + "_m" + mask;
                if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                var model = new VoxelBlockyModelMesh
                {
                    ResourceName = name,
                    Mesh = BuildTrackMesh(mask, row, size),
                    CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                    CollisionMask = 0,
                    CullsNeighbors = false,
                    LodSkirtsEnabled = false,
                };
                model.SetMeshCollisionEnabled(0, false);
                model.SetMaterialOverride(0, material);
                library.AddModel(model);
            }
        }
        // Append EchoBlock cube + hammer shapes after every track model so legacy IDs stay fixed.
        int echoModelRowStart = trackRowStart + TrackRows.Length;
        for (int echoIndex = 0; echoIndex < EchoRows.Length; echoIndex++)
        {
            var (id, tile, color) = EchoRows[echoIndex];
            int row = echoModelRowStart + echoIndex;
            string name = id.ToLowerInvariant();
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
        }
        for (int echoIndex = 0; echoIndex < EchoRows.Length; echoIndex++)
            AppendShapeVariants(library, material, size, EchoRows[echoIndex].Id, echoModelRowStart + echoIndex);
        AppendEchoCoatedVariants(library, material, cutoutMaterial, propMaterial,
            coatedMaterial, coatedCutoutMaterial, coatedPropMaterial);
        // Append tinted infected ice cubes + hammer shapes after all echo/coated models so
        // every pre-existing voxel model ID and coated alias remains stable.
        int tintedRowStart = echoRowStart + EchoRows.Length;
        for (int tintedIndex = 0; tintedIndex < TintedIceRows.Length; tintedIndex++)
        {
            string id = TintedIceRows[tintedIndex].Id;
            int row = tintedRowStart + tintedIndex;
            string name = id.ToLowerInvariant();
            int existingIndex = library.GetModelIndexFromResourceName(name);
            var cube = existingIndex >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existingIndex)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existingIndex < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append infected hardened sand cubes + hammer shapes after tinted ice so every
        // pre-existing voxel model ID/echo-coated alias remains stable.
        int hardenedRowStart = tintedRowStart + TintedIceRows.Length;
        for (int hardenedIndex = 0; hardenedIndex < InfectedHardenedSandRows.Length; hardenedIndex++)
        {
            string id = InfectedHardenedSandRows[hardenedIndex].Id;
            int row = hardenedRowStart + hardenedIndex;
            string name = id.ToLowerInvariant();
            int existingIndex = library.GetModelIndexFromResourceName(name);
            var cube = existingIndex >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existingIndex)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existingIndex < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append cracked dungeon brick cubes + hammer shapes after infected hardened sand
        // so every pre-existing voxel model ID/echo-coated alias remains stable.
        int crackedRowStart = hardenedRowStart + InfectedHardenedSandRows.Length;
        for (int crackedIndex = 0; crackedIndex < CrackedBrickRows.Length; crackedIndex++)
        {
            string id = CrackedBrickRows[crackedIndex].Id;
            int row = crackedRowStart + crackedIndex;
            string name = id.ToLowerInvariant();
            int existingIndex = library.GetModelIndexFromResourceName(name);
            var cube = existingIndex >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existingIndex)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existingIndex < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append MushroomPlants (TileID 71) and AshPlants (TileID 637) as cutout plants
        // after every existing model so all legacy numeric voxel model IDs and echo-coated
        // aliases remain stable.
        int glowPlantRowStart = crackedRowStart + CrackedBrickRows.Length;
        for (int glowPlantIndex = 0; glowPlantIndex < GlowPlantRows.Length; glowPlantIndex++)
        {
            string id = GlowPlantRows[glowPlantIndex].Id;
            int row = glowPlantRowStart + glowPlantIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = mesh,
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, plantMat);
            library.AddModel(model);
        }
        int ashPlantRowStart = glowPlantRowStart + GlowPlantRows.Length;
        for (int ashPlantIndex = 0; ashPlantIndex < AshPlantRows.Length; ashPlantIndex++)
        {
            string id = AshPlantRows[ashPlantIndex].Id;
            string baseName = id.ToLowerInvariant();
            for (int frame = 0; frame < AshPlantFrameCount; frame++)
            {
                int row = ashPlantRowStart + ashPlantIndex * AshPlantFrameCount + frame;
                string name = frame == 0 ? baseName : $"{baseName}_f{frame}";
                if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
                var model = new VoxelBlockyModelMesh
                {
                    ResourceName = name,
                    Mesh = mesh,
                    CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                    CollisionMask = 1,
                    CullsNeighbors = false,
                    TransparencyIndex = 1,
                    LodSkirtsEnabled = false,
                };
                model.SetMeshCollisionEnabled(0, false);
                model.SetMaterialOverride(0, plantMat);
                library.AddModel(model);
            }
        }
        int latePlantRowStart = ashPlantRowStart + AshPlantRows.Length * AshPlantFrameCount;
        for (int latePlantIndex = 0; latePlantIndex < LatePlantRows.Length; latePlantIndex++)
        {
            string id = LatePlantRows[latePlantIndex].Id;
            int row = latePlantRowStart + latePlantIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = mesh,
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, plantMat);
            library.AddModel(model);
        }
        // Append moss/moss-brick/crafted moss/Chlorophyte Ore cubes + hammer shapes after all
        // existing models so every legacy numeric model ID and echo-coated alias stays fixed.
        int mossAndChlorophyteRowStart = latePlantRowStart + LatePlantRows.Length;
        for (int rowIndex = 0; rowIndex < MossAndChlorophyteRows.Length; rowIndex++)
        {
            string id = MossAndChlorophyteRows[rowIndex].Id;
            int row = mossAndChlorophyteRowStart + rowIndex;
            string name = id.ToLowerInvariant();
            int existingIndex = library.GetModelIndexFromResourceName(name);
            var cube = existingIndex >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existingIndex)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existingIndex < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append TileID 184 LongMoss cutout models for all 11 moss styles x 6 3D support faces
        // x 3 random frame variants after every existing model so numeric model IDs stay stable.
        int longMossRowStart = mossAndChlorophyteRowStart + MossAndChlorophyteRows.Length;
        for (int style = 0; style < LongMossStyleCount; style++)
            for (int supportFace = 0; supportFace < LongMossFaceCount; supportFace++)
                for (int frameVariant = 0; frameVariant < LongMossFrameVariantCount; frameVariant++)
                {
                    string name = LongMossModelResourceName(style, supportFace, frameVariant);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    int frameRow = LongMossAttachmentGroup(supportFace) * LongMossFrameVariantCount + frameVariant;
                    int row = longMossRowStart +
                        style * (LongMossAttachmentGroupCount * LongMossFrameVariantCount) + frameRow;
                    var mesh = LoadOrBuildLongMossPlantMesh(name, row, supportFace, size,
                        propMaterial, cutoutMaterial, out var plantMat);
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = mesh,
                        CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                        CollisionMask = 1,
                        CullsNeighbors = false,
                        TransparencyIndex = 1,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMeshCollisionEnabled(0, false);
                    model.SetMaterialOverride(0, plantMat);
                    library.AddModel(model);
                }
        // Append Corrupt/Crimson flora cutout models after every earlier model.
        int evilPlantRowStart = longMossRowStart + LongMossAtlasRowCount;
        for (int evilIndex = 0; evilIndex < EvilPlantRows.Length; evilIndex++)
        {
            string id = EvilPlantRows[evilIndex].Id;
            int row = evilPlantRowStart + evilIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = mesh,
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, plantMat);
            library.AddModel(model);
        }
        // Append alchemy herb cutouts (7 styles x 3 growth stages) after every earlier model.
        int herbRowStart = evilPlantRowStart + EvilPlantRows.Length;
        for (int herbIndex = 0; herbIndex < HerbRows.Length; herbIndex++)
        {
            string id = HerbRows[herbIndex].Id;
            int row = herbRowStart + herbIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = mesh,
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, plantMat);
            library.AddModel(model);
        }
        // Append mowed/evil jungle grass cubes + hammer shapes after every earlier model so
        // all legacy numeric model IDs remain fixed.
        int frontierGrassRowStart = herbRowStart + HerbRows.Length;
        for (int grassIndex = 0; grassIndex < FrontierGrassRows.Length; grassIndex++)
        {
            string id = FrontierGrassRows[grassIndex].Id;
            int row = frontierGrassRowStart + grassIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var cube = new VoxelBlockyModelCube { ResourceName = name };
            library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append JungleThorns/PlanteraThorns cutout models after all earlier models.
        int thornRowStart = frontierGrassRowStart + FrontierGrassRows.Length;
        for (int thornIndex = 0; thornIndex < ThornRows.Length; thornIndex++)
        {
            string id = ThornRows[thornIndex].Id;
            int row = thornRowStart + thornIndex;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var mesh = LoadOrBuildPlantMesh(name, row, size, propMaterial, cutoutMaterial, out var plantMat);
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = mesh,
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, plantMat);
            library.AddModel(model);
        }
        AppendTreeCactusFrameVariantModels(library);
        AppendHallowedPlantFlowerModel(library, propMaterial, cutoutMaterial, size,
            hallowedPlantFlowerRow);
        // Append LivingWood cube + hammer shapes after every earlier model so legacy
        // numeric model IDs stay fixed, then add its branch/root geometry alias.
        for (int livingWoodIndex = 0; livingWoodIndex < LivingWoodRows.Length; livingWoodIndex++)
        {
            string id = LivingWoodRows[livingWoodIndex].Id;
            int row = livingWoodRowStart + livingWoodIndex;
            string name = id.ToLowerInvariant();
            int existingIndex = library.GetModelIndexFromResourceName(name);
            var cube = existingIndex >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existingIndex)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existingIndex < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
            AppendShapeVariants(library, material, size, id, row);
        }
        // Append gem/vanity tree trunk + foliage cubes, then tall sapling cutout models.
        for (int treeIndex = 0; treeIndex < SaplingTreeRows.Length; treeIndex++)
        {
            var (id, _, _, _) = SaplingTreeRows[treeIndex];
            int row = saplingTreeRowStart + treeIndex;
            string name = id.ToLowerInvariant();
            int existing = library.GetModelIndexFromResourceName(name);
            var cube = existing >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)existing)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (existing < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0,
                };
                cube.SetTile(side, new Vector2I(col, row));
            }
        }
        for (int saplingIndex = 0; saplingIndex < SaplingRows.Length; saplingIndex++)
        {
            var sapling = SaplingRows[saplingIndex];
            string name = sapling.Id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            int lowerRow = saplingRowStart + saplingIndex * 2;
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = BuildTallPlantMesh(lowerRow, lowerRow + 1, size),
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, cutoutMaterial);
            library.AddModel(model);
        }
        AppendTreeCactusFrameVariantModels(library);
        AppendTrackFrameModels(library, material, size);
        // Append climbable rope-family cutout models after every earlier model so existing
        // voxel model IDs, atlas rows and echo-coated aliases stay fixed.
        for (int ropeIndex = 0; ropeIndex < RopeRows.Length; ropeIndex++)
        {
            string id = RopeRows[ropeIndex].Id;
            string name = id.ToLowerInvariant();
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            int row = ropeRowStart + ropeIndex;
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = BuildPlantMesh(row, size),
                CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
                CollisionMask = 1,
                CullsNeighbors = false,
                TransparencyIndex = 1,
                LodSkirtsEnabled = false,
            };
            model.SetMeshCollisionEnabled(0, false);
            model.SetMaterialOverride(0, cutoutMaterial);
            library.AddModel(model);
        }
        AppendEchoCoatedTrackFrameVariants(library, coatedMaterial);
        // Paired FrontTrack/BackTrack models are appended after every existing track/rope/echo model
        // so every earlier numeric voxel model ID stays unchanged.
        AppendPairedTrackFrameModels(library, material, size);
        AppendEchoCoatedPairedTrackFrameVariants(library, coatedMaterial);
        AppendCornerPairedTrackFrameModels(library, material, size);
        AppendEchoCoatedCornerPairedTrackFrameVariants(library, coatedMaterial);
        RegisterPropLodSpecs(library, propMaterial, cutoutMaterial, coatedPropMaterial, coatedCutoutMaterial);
        library.Bake();
        _installed = true;
    }

    private static Aabb FrameVariantBounds(TileFrameKind frameKind)
    {
        float half = frameKind == TileFrameKind.CactusArm ? 0.275f : 0.31f;
        float x0 = 0.5f - half;
        float side = half * 2f;
        return new Aabb(x0, 0f, x0, side, 1f, side);
    }

    private static ArrayMesh BuildFrameVariantMesh(TileFrameKind frameKind, int row, Vector2I atlasSize)
    {
        Aabb bounds = FrameVariantBounds(frameKind);
        float x0 = bounds.Position.X, x1 = bounds.End.X;
        float z0 = bounds.Position.Z, z1 = bounds.End.Z;
        const float y0 = 0f, y1 = 1f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int SideCol = 0, TopCol = 1, BottomCol = 2;

        void BoxFace(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            bool alongZ)
        {
            Func<Vector3, Vector2> uv = col == TopCol || col == BottomCol
                ? TopUv
                : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        BoxFace(TopCol, new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1),
            Vector3.Up, true);
        BoxFace(BottomCol, new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1),
            Vector3.Down, true);
        BoxFace(SideCol, new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1),
            Vector3.Left, true);
        BoxFace(SideCol, new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1),
            Vector3.Right, true);
        BoxFace(SideCol, new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0),
            new Vector3(0, 0, -1), false);
        BoxFace(SideCol, new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1),
            new Vector3(0, 0, 1), false);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTreeCactusFrameVariantModels(VoxelBlockyLibrary library)
    {
        foreach (var (resourceName, blockId, frameKind) in TreeCactusFrameAliases)
        {
            if (library.GetModelIndexFromResourceName(resourceName) >= 0) continue;
            int baseIndex = library.GetModelIndexFromResourceName(blockId.ToLowerInvariant());
            if (baseIndex < 0) continue;
            if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelCube baseCube) continue;
            Vector2I baseTile = baseCube.GetTile(VoxelBlockyModel.Side.PositiveY);
            var variant = new VoxelBlockyModelMesh
            {
                ResourceName = resourceName,
                Mesh = BuildFrameVariantMesh(frameKind, baseTile.Y, baseCube.AtlasSizeInTiles),
                CollisionAabbs = new Godot.Collections.Array<Aabb> { FrameVariantBounds(frameKind) },
                CollisionMask = 1,
                CullsNeighbors = false,
                LodSkirtsEnabled = false,
            };
            variant.SetMaterialOverride(0, baseCube.GetMaterialOverride(0));
            library.AddModel(variant);
        }
    }

    private static void AppendHallowedPlantFlowerModel(VoxelBlockyLibrary library,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial, Vector2I atlasSize, int row)
    {
        if (library.GetModelIndexFromResourceName(HallowedPlantFlowerAlias) >= 0) return;
        var mesh = LoadOrBuildPlantMesh(HallowedPlantFlowerAlias, row, atlasSize,
            propMaterial, cutoutMaterial, out var plantMat);
        var model = new VoxelBlockyModelMesh
        {
            ResourceName = HallowedPlantFlowerAlias,
            Mesh = mesh,
            CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
            CollisionMask = 1,
            CullsNeighbors = false,
            TransparencyIndex = 1,
            LodSkirtsEnabled = false,
        };
        model.SetMeshCollisionEnabled(0, false);
        model.SetMaterialOverride(0, plantMat);
        library.AddModel(model);
    }

    private static void RegisterPropLodSpecs(VoxelBlockyLibrary library,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial,
        ShaderMaterial coatedPropMaterial, ShaderMaterial coatedCutoutMaterial)
    {
        _propLodByModelIndex.Clear();
        _propLodByName.Clear();
        foreach (var (name, pair) in StagedPropLods)
        {
            int idx = library.GetModelIndexFromResourceName(name);
            if (idx <= 0) continue;
            bool isHero = name == "larva";
            var spec = new PropLodSpec
            {
                ModelIndex = idx,
                ResourceName = name,
                Lod0Mesh = pair.Lod0,
                Lod1Mesh = pair.Lod1,
                Lod0Material = propMaterial,
                Lod1Material = cutoutMaterial,
                IsEchoCoated = false,
                IsHeroProp = isHero,
            };
            _propLodByModelIndex[idx] = spec;
            _propLodByName[name] = spec;

            if (EchoCoatedByBase.TryGetValue(idx, out int coatedIdx) && coatedIdx > 0)
            {
                string coatedName = name + "_echo_coated";
                var coatedSpec = new PropLodSpec
                {
                    ModelIndex = coatedIdx,
                    ResourceName = coatedName,
                    Lod0Mesh = pair.Lod0,
                    Lod1Mesh = pair.Lod1,
                    Lod0Material = coatedPropMaterial,
                    Lod1Material = coatedCutoutMaterial,
                    IsEchoCoated = true,
                    IsHeroProp = isHero,
                };
                _propLodByModelIndex[coatedIdx] = coatedSpec;
                _propLodByName[coatedName] = coatedSpec;
            }
        }
    }

    /// <summary>
    /// Duplicate every atlas-backed voxel model with a shader that discards the cell when
    /// Echo Sight is hidden and !show_echo_blocks. Blocking/collision/shape identity stays
    /// identical, and Blocks.Id maps coated variants back to their original block ID.
    /// </summary>
    private static void AppendEchoCoatedVariants(VoxelBlockyLibrary library, Material baseBlockMaterial,
        Material baseCutoutMaterial, Material basePropMaterial, Material coatedBlockMaterial,
        Material coatedCutoutMaterial, Material coatedPropMaterial)
    {
        EchoCoatedByBase.Clear();
        EchoBaseByCoated.Clear();
        var existing = library.Models;
        int baseCount = existing.Count;
        for (int index = 1; index < baseCount; index++)
        {
            var baseModel = existing[index];
            if (baseModel == null || baseModel is VoxelBlockyModelEmpty) continue;
            var baseMaterial = baseModel.GetMaterialOverride(0);
            Material coatedMaterial;
            if (baseMaterial == baseBlockMaterial) coatedMaterial = coatedBlockMaterial;
            else if (baseMaterial == baseCutoutMaterial) coatedMaterial = coatedCutoutMaterial;
            else if (baseMaterial == basePropMaterial) coatedMaterial = coatedPropMaterial;
            else continue; // Non-atlas helper models (Radio Thing placeholder) are not coatable.

            VoxelBlockyModel clone;
            if (baseModel is VoxelBlockyModelCube cube)
            {
                var copy = new VoxelBlockyModelCube
                {
                    ResourceName = cube.ResourceName + "_echo_coated",
                    MeshOrthoRotationIndex = cube.MeshOrthoRotationIndex,
                    AtlasSizeInTiles = cube.AtlasSizeInTiles,
                    Height = cube.Height,
                    Color = cube.Color,
                    TransparencyIndex = cube.TransparencyIndex,
                    CullsNeighbors = cube.CullsNeighbors,
                    LodSkirtsEnabled = cube.LodSkirtsEnabled,
                    CollisionAabbs = cube.CollisionAabbs,
                    CollisionMask = cube.CollisionMask,
                };
                for (int side = 0; side < 6; side++)
                    copy.SetTile((VoxelBlockyModel.Side)side, cube.GetTile((VoxelBlockyModel.Side)side));
                copy.SetMaterialOverride(0, coatedMaterial);
                clone = copy;
            }
            else if (baseModel is VoxelBlockyModelMesh meshModel && meshModel.Mesh != null)
            {
                var copy = new VoxelBlockyModelMesh
                {
                    ResourceName = meshModel.ResourceName + "_echo_coated",
                    Mesh = meshModel.Mesh,
                    MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                    SideVertexTolerance = meshModel.SideVertexTolerance,
                    SideCutoutEnabled = meshModel.SideCutoutEnabled,
                    Color = meshModel.Color,
                    TransparencyIndex = meshModel.TransparencyIndex,
                    CullsNeighbors = meshModel.CullsNeighbors,
                    LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                    CollisionAabbs = meshModel.CollisionAabbs,
                    CollisionMask = meshModel.CollisionMask,
                };
                for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                    copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                copy.SetMaterialOverride(0, coatedMaterial);
                clone = copy;
            }
            else
            {
                continue;
            }
            int coatedIndex = library.AddModel(clone);
            EchoCoatedByBase[index] = coatedIndex;
            EchoBaseByCoated[coatedIndex] = index;
        }
    }

    private static void AppendShapeVariants(VoxelBlockyLibrary library, ShaderMaterial material,
        Vector2I atlasSize, string id, int row)
    {
        if (!SupportsShaping(id)) return;
        string baseName = id.ToLowerInvariant();
        for (int shape = 1; shape <= 5; shape++)
        {
            string name = baseName + ShapeSuffix(shape);
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = BuildShapeMesh(shape, row, atlasSize),
                CollisionAabbs = BuildShapeCollisionAabbs(shape),
                CollisionMask = 1,
                CullsNeighbors = false,
            };
            model.SetMaterialOverride(0, material);
            library.AddModel(model);
        }
    }

    private static void FillTrackAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int i = 0; i < TrackRows.Length; i++)
        {
            var (id, accentHex) = TrackRows[i];
            int row = rowStart + i;
            var accent = new Color(accentHex);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    // Col 0: steel rail pixels with dark edge seams.
                    float railShade = (x % 8 == 0 || y % 8 == 0) ? 0.72f : 1.0f;
                    if ((x + y) % 7 == 0) railShade *= 0.9f;
                    var metal = new Color(0.66f, 0.70f, 0.76f) * railShade;
                    // Col 1: wooden track ties with alternating plank grain.
                    float woodVar = ((x * 7 + y * 13) % 5 - 2) * 0.025f;
                    var wood = new Color(0.45f + woodVar, 0.31f + woodVar * 0.7f, 0.19f + woodVar * 0.4f);
                    // Col 2: per-track accent (plain iron / pressure gold / booster orange).
                    var accentPixel = accent;
                    if (id == "BoosterTrack" && (x + y) % 4 < 2)
                        accentPixel = new Color(1.0f, 0.84f, 0.28f);
                    else if (id == "PressureTrack" && (x % 4 == 0 || y % 4 == 0))
                        accentPixel = accent * 0.78f;
                    else
                        accentPixel *= 0.94f + 0.06f * Mathf.Sin((x + y) * 1.7f);
                    accentPixel.A = 1f;
                    for (int variant = 0; variant < AtlasVariants; variant++)
                    {
                        SetAtlasCell(atlas, variant, 0, row, x, y, metal, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, wood, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, accentPixel, pixels);
                    }
                }
        }
    }

    private static void FillLateExtraAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length;
        for (int i = 0; i < LateExtraRows.Length; i++)
        {
            var extra = LateExtraRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{extra.Tile}")?.GetImage();
            var fallback = new Color(extra.Color);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                    var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                    if (source != null)
                    {
                        // Sample the authentic vanilla platform frame interior (16px of the
                        // 18px frame) and repeat its plank highlight/seam rows vertically.
                        int sx = extra.SourceCol * 18 + x;
                        int sy = extra.SourceRow * 18 + (y % 8) switch
                        {
                            0 => 0,      // dark plank seam
                            1 or 2 => 2, // bright gold face
                            3 => 3,
                            4 or 5 => 4, // warm gold grain
                            6 => 5,
                            _ => 2,
                        };
                        if (sx < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(sx, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                    }
                    for (int variant = 0; variant < AtlasVariants; variant++)
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                }
        }
    }

    private static void FillPostAtlasRows(Image atlas, int pixels)
    {
        for (int i = 0; i < PostRows.Length; i++)
        {
            var (id, tile, color) = PostRows[i];
            int row = Palette.Length + ExtraRows.Length + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            bool grass = id is "HallowedGrass" or "CorruptGrass" or "CrimsonGrass";
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color side, top, bottom;
                        if (grass)
                        {
                            bottom = atlas.GetPixel((variant * 3 + 0) * pixels + x, y); // Dirt row 0 variant
                            top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                            side = SampleGrassSide(source, variant, x, y, top, bottom);
                        }
                        else
                        {
                            var pixel = SampleInterior(source, variant, x, y, fb);
                            side = pixel;
                            top = pixel;
                            bottom = pixel;
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillTerrainAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length;
        for (int i = 0; i < TerrainRows.Length; i++)
        {
            var (id, tile, color) = TerrainRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillTerrainPlatformAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length + TerrainRows.Length;
        for (int i = 0; i < TerrainPlatformRows.Length; i++)
        {
            var (id, sourceRow, color) = TerrainPlatformRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image("Tiles_19")?.GetImage();
            var fallback = new Color(color);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                    var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                    if (source != null)
                    {
                        int sy = sourceRow * 18 + (y % 8) switch
                        {
                            0 => 0,
                            1 or 2 => 2,
                            3 => 3,
                            4 or 5 => 4,
                            6 => 5,
                            _ => 2,
                        };
                        if (x < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(x, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                    }
                    for (int variant = 0; variant < AtlasVariants; variant++)
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                }
        }
    }

    private static void FillVanillaOverhaulAtlasRows(Image atlas, int pixels, Image? tiles5, Image? tiles323)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length + TerrainRows.Length + TerrainPlatformRows.Length;
        int mudRow = Array.FindIndex(Palette, p => p.Id == "Mud");
        int ashRow = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + Array.FindIndex(TerrainRows, p => p.Id == "AshBlock");
        for (int i = 0; i < VanillaOverhaulRows.Length; i++)
        {
            var (id, tile, color) = VanillaOverhaulRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            bool isGrass = id is "JungleGrass" or "MushroomGrass" or "AshGrass";
            bool isTrunk = id is "BorealTrunk" or "MahoganyTrunk" or "PalmTrunk" or "EbonwoodTrunk" or "ShadewoodTrunk" or "AshTrunk" or "PearlwoodTrunk";
            bool isWeb = id == "CobwebBlock";
            int baseUnderRow = id == "AshGrass" ? ashRow : mudRow;

            if (isWeb)
            {
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int col = 0; col < 3; col++)
                        for (int y = 0; y < pixels; y++)
                            for (int x = 0; x < pixels; x++)
                                SetAtlasCell(atlas, variant, col, row, x, y, new Color(0, 0, 0, 0), pixels);
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = variant * 18 + x;
                            if (source != null && sx >= source.GetWidth()) sx = x;
                            var sample = source != null && sx < source.GetWidth() && y < source.GetHeight()
                                ? source.GetPixel(sx, y)
                                : ((x == y || x + y == pixels - 1 || x == 8 || y == 8) ? new Color(0.92f, 0.94f, 0.96f, 0.9f) : new Color(0, 0, 0, 0));
                            SetAtlasCell(atlas, variant, 0, row, x, y, sample, pixels);
                        }
                continue;
            }

            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color side, top, bottom;
                        if (isGrass)
                        {
                            bottom = baseUnderRow >= 0
                                ? atlas.GetPixel((variant * 3 + 0) * pixels + x, baseUnderRow * pixels + y)
                                : new Color("644532");
                            top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                            side = SampleGrassSide(source, variant, x, y, top, bottom);
                        }
                        else if (isTrunk)
                        {
                            Color bark;
                            if (id == "AshTrunk")
                            {
                                var sampled = SampleInterior(source, variant, x, y, fb);
                                float lum = Mathf.Clamp(sampled.R * 0.35f + sampled.G * 0.45f + sampled.B * 0.20f, 0.35f, 1.35f);
                                bark = new Color(
                                    Mathf.Clamp(fallback.R * (lum * 1.15f) + variation, 0f, 1f),
                                    Mathf.Clamp(fallback.G * (lum * 1.15f) + variation, 0f, 1f),
                                    Mathf.Clamp(fallback.B * (lum * 1.15f) + variation, 0f, 1f));
                            }
                            else
                            {
                                bark = SampleTreeBark(tiles5, tiles323, id, variant, x, y, fb);
                            }
                            side = bark;
                            top = bark.Darkened(0.10f);
                            bottom = bark.Darkened(0.16f);
                        }
                        else if (id == "CactusBlock")
                        {
                            // Vanilla Tiles_80 col 0 row 1 (y=18..33, x=2..13) is a seamless vertical ribbed cactus stalk.
                            int cx = 2 + (x * 12) / pixels;
                            int cy = 18 + ((y + variant * 5) & 15);
                            Color stalk = source != null && cx < source.GetWidth() && cy < source.GetHeight()
                                ? Sample(source, cx, cy, fb)
                                : fb;
                            // Top cap uses clean vertical rib center without black outer border.
                            int tx = 2 + ((x * 10) / pixels + 1);
                            int ty = 18 + ((y * 10) / pixels + 3);
                            Color cap = source != null && tx < source.GetWidth() && ty < source.GetHeight()
                                ? Sample(source, tx, ty, fb)
                                : fb;
                            side = stalk;
                            top = cap.Lightened(0.08f);
                            bottom = cap.Darkened(0.15f);
                        }
                        else if (id == "GlowingMushroomBlock")
                        {
                            // Authentic giant glowing mushroom stalk (Tiles_5 group 7) & luminous blue spotted cap.
                            var stem = SampleTreeBark(tiles5, tiles323, id, variant, x, y,
                                new Color(0.76f + variation, 0.75f + variation, 0.62f + variation));
                            bool spot = (((x + variant * 3) * 5 + (y + variant * 2) * 11) % 19) < 3;
                            var cap = spot
                                ? new Color(0.62f, 0.88f, 1.0f)
                                : new Color(0.16f + variation, 0.36f + variation, 0.94f + variation);
                            side = y < 4 ? cap : stem;
                            top = cap;
                            bottom = stem.Darkened(0.12f);
                        }
                        else
                        {
                            Color pixel;
                            if (id == "LifeCrystalBlock" && source != null)
                                pixel = Sample(source, x, y, fb);
                            else
                                pixel = SampleInterior(source, variant, x, y, fb);
                            side = pixel;
                            top = pixel;
                            bottom = pixel;
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillEchoAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length + TrackRows.Length;
        for (int i = 0; i < EchoRows.Length; i++)
        {
            var (id, tile, color) = EchoRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            // Tiles_541 stores visible EchoBlock faces in the top 13x5 framing grid; the
            // isolated-block variants are selfFrame8Way frames (9,3), (10,3), (11,3).
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                            var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                            if (source != null)
                            {
                                int sx = (9 + ((col + variant) % 3)) * 18 + x;
                                int sy = 3 * 18 + y;
                                if (sx < source.GetWidth() && sy < source.GetHeight())
                                {
                                    var sample = source.GetPixel(sx, sy);
                                    if (sample.A >= 0.5f) pixel = sample;
                                }
                            }
                            SetAtlasCell(atlas, variant, col, row, x, y, pixel, pixels);
                        }
        }
    }

    private static void FillTintedIceAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length;
        for (int i = 0; i < TintedIceRows.Length; i++)
        {
            var (_, tile, color) = TintedIceRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillInfectedHardenedSandAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length;
        for (int i = 0; i < InfectedHardenedSandRows.Length; i++)
        {
            var (_, tile, color) = InfectedHardenedSandRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillCrackedBrickAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length + InfectedHardenedSandRows.Length;
        for (int i = 0; i < CrackedBrickRows.Length; i++)
        {
            var (_, tile, color) = CrackedBrickRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillGlowPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length;
        for (int i = 0; i < GlowPlantRows.Length; i++)
        {
            var (_, tile, _) = GlowPlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        // Tiles_71.png is a 5-frame horizontal strip (18x20 frames); sample frames 0, 1, 2.
                        int sx = variant * 18 + x;
                        if (sx >= source.GetWidth()) sx = x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillAshPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length;
        for (int i = 0; i < AshPlantRows.Length; i++)
        {
            var (_, tile, _) = AshPlantRows[i];
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            for (int frame = 0; frame < AshPlantFrameCount; frame++)
            {
                int row = rowStart + i * AshPlantFrameCount + frame;
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        // Tiles_637.png is an 11-frame horizontal strip (18x20 frames).
                        int sx = frame * 18 + x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        var px = source.GetPixel(sx, sy);
                        for (int variant = 0; variant < AtlasVariants; variant++)
                            SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                    }
            }
        }
    }

    private static void FillLatePlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount;
        for (int i = 0; i < LatePlantRows.Length; i++)
        {
            var (_, tile, _) = LatePlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            if (tile == 231)
            {
                // Tiles_231.png is a 7-frame vertical strip of 54x54 (3x3 tile) Larva frames;
                // compress frame 0 into the single 16x16 cutout atlas cell.
                using var frame = source.GetRegion(new Rect2I(0, 0, Math.Min(54, source.GetWidth()), Math.Min(54, source.GetHeight())));
                if (frame != null)
                {
                    frame.Resize(pixels, pixels, Image.Interpolation.Nearest);
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            var px = frame.GetPixel(x, y);
                            for (int variant = 0; variant < AtlasVariants; variant++)
                                SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                        }
                }
                continue;
            }
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = variant * 18 + x;
                        if (sx >= source.GetWidth()) sx = x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillMossAndChlorophyteAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length;
        for (int i = 0; i < MossAndChlorophyteRows.Length; i++)
        {
            var (_, tile, color) = MossAndChlorophyteRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillLongMossAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length;
        using var source = LocalAssets.Image("Tiles_184")?.GetImage();
        if (source == null) return;
        for (int style = 0; style < LongMossStyleCount; style++)
            for (int group = 0; group < LongMossAttachmentGroupCount; group++)
                for (int frameVariant = 0; frameVariant < LongMossFrameVariantCount; frameVariant++)
                {
                    int frameRow = group * LongMossFrameVariantCount + frameVariant;
                    int row = rowStart +
                        style * (LongMossAttachmentGroupCount * LongMossFrameVariantCount) + frameRow;
                    // Tiles_184.png cells are 22x18 with 16px of visible content inside the
                    // vanilla 20x16 draw rectangle. Crop each attachment group into the 16x16
                    // cutout atlas cell while keeping the frond anchored to its support edge.
                    int xOffset = group switch { 0 or 1 => 2, 2 => 0, _ => 4 };
                    int sxBase = style * 22 + xOffset;
                    int syBase = frameRow * 18;
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = sxBase + x;
                            int sy = syBase + y;
                            if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                            var px = source.GetPixel(sx, sy);
                            for (int variant = 0; variant < AtlasVariants; variant++)
                                SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                        }
                }
    }

    private static void FillEvilPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount;
        for (int i = 0; i < EvilPlantRows.Length; i++)
        {
            var (_, tile, _) = EvilPlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            bool horizontalStrip = tile is 24 or 201;
            int[] frameCols = horizontalStrip ? [0, 3, 6] : [0, 1, 2];
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = frameCols[variant % frameCols.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        int sy = horizontalStrip ? Mathf.Min(19, y * 20 / pixels) : y;
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        var px = source.GetPixel(sx, sy);
                        SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                    }
            }
        }
    }

    private static void FillHerbAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length;
        for (int i = 0; i < HerbRows.Length; i++)
        {
            var rowInfo = HerbRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{rowInfo.Tile}")?.GetImage();
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = rowInfo.Style * 18 + x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillFrontierGrassAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length
            + HerbRows.Length;
        int dirtRow = Array.FindIndex(Palette, p => p.Id == "Dirt");
        int mudRow = Array.FindIndex(Palette, p => p.Id == "Mud");
        for (int i = 0; i < FrontierGrassRows.Length; i++)
        {
            var rowInfo = FrontierGrassRows[i];
            int row = rowStart + i;
            int baseRow = rowInfo.OnMud ? mudRow : dirtRow;
            using var source = LocalAssets.Image($"Tiles_{rowInfo.Tile}")?.GetImage();
            var fallback = new Color(rowInfo.Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var bottom = baseRow >= 0
                            ? atlas.GetPixel((variant * 3 + 0) * pixels + x, baseRow * pixels + y)
                            : new Color("644532");
                        var top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                        var side = SampleGrassSide(source, variant, x, y, top, bottom);
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillThornAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length
            + HerbRows.Length + FrontierGrassRows.Length;
        for (int i = 0; i < ThornRows.Length; i++)
        {
            var (_, tile, _) = ThornRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            int[] frameCols = [0, 1, 2];
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = frameCols[variant % frameCols.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        if (sx >= source.GetWidth() || y >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, y), pixels);
                    }
            }
        }
    }

    private static void FillLivingWoodAtlasRows(Image atlas, int pixels, int rowStart)
    {
        // Tiles_191 (TileID.LivingWood) 18px frames: use the mossy-bordered interior cells
        // so Living Wood remains visually distinct from normal tree bark trunks.
        (int Col, int Row)[] frames = [(2, 5), (2, 6), (3, 5)];
        using var source = LocalAssets.Image("Tiles_191")?.GetImage();
        for (int i = 0; i < LivingWoodRows.Length; i++)
        {
            int row = rowStart + i;
            var fallback = new Color(LivingWoodRows[i].Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                var (frameCol, frameRow) = frames[variant % frames.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color pixel = fb;
                        if (source != null)
                        {
                            int sx = frameCol * 18 + 1 + x;
                            int sy = frameRow * 18 + 1 + y;
                            if (sx < source.GetWidth() && sy < source.GetHeight())
                            {
                                var c = source.GetPixel(sx, sy);
                                if (c.A >= 0.5f) pixel = c;
                            }
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
            }
        }
    }

    private static void FillSaplingAtlasRows(Image atlas, int pixels, int rowStart)
    {
        for (int i = 0; i < SaplingRows.Length; i++)
        {
            var row = SaplingRows[i];
            int lowerRow = rowStart + i * 2;
            int upperRow = lowerRow + 1;
            using var source = LocalAssets.Image($"Tiles_{row.Tile}")?.GetImage();
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            SetAtlasCell(atlas, variant, col, lowerRow, x, y, new Color(0, 0, 0, 0), pixels);
                            SetAtlasCell(atlas, variant, col, upperRow, x, y, new Color(0, 0, 0, 0), pixels);
                        }
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = Math.Min(row.SourceCol + variant, source.GetWidth() / 18 - 1);
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        if (sx >= source.GetWidth()) continue;
                        // Vanilla 1x2 sapling sheets have frameY 0 (upper half) and 18 (lower half).
                        int topY = y;
                        int bottomY = 18 + y;
                        if (topY < source.GetHeight())
                            SetAtlasCell(atlas, variant, 0, upperRow, x, y,
                                source.GetPixel(sx, topY), pixels);
                        if (bottomY < source.GetHeight())
                            SetAtlasCell(atlas, variant, 0, lowerRow, x, y,
                                source.GetPixel(sx, bottomY), pixels);
                    }
            }
        }
    }

    private static void FillSaplingTreeAtlasRows(Image atlas, int pixels, int rowStart)
    {
        using var barkSource = LocalAssets.Image("Tiles_191")?.GetImage();
        using var leafSource = LocalAssets.Image("Tiles_192")?.GetImage();
        for (int i = 0; i < SaplingTreeRows.Length; i++)
        {
            var row = SaplingTreeRows[i];
            int atlasRow = rowStart + i;
            var fallback = new Color(row.Color);
            Image? source = row.Leaves ? leafSource : barkSource;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        Color sample = source != null && variant * 18 + x < source.GetWidth() &&
                            y < source.GetHeight() ? source.GetPixel(variant * 18 + x, y) : fallback;
                        float lum = Mathf.Clamp(sample.R * 0.3f + sample.G * 0.59f + sample.B * 0.11f, 0.15f, 0.85f);
                        float factor = 0.55f + lum * 0.9f;
                        var pixel = new Color(
                            Mathf.Clamp(fallback.R * factor + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G * factor + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B * factor + variation, 0f, 1f));
                        var side = pixel;
                        var top = pixel.Lightened(0.08f);
                        var bottom = pixel.Darkened(0.14f);
                        SetAtlasCell(atlas, variant, 0, atlasRow, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, atlasRow, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, atlasRow, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillRopeAtlasRows(Image atlas, int pixels, int rowStart)
    {
        for (int i = 0; i < RopeRows.Length; i++)
        {
            var row = RopeRows[i];
            int atlasRow = rowStart + i;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                            SetAtlasCell(atlas, variant, col, atlasRow, x, y, new Color(0, 0, 0, 0), pixels);
            using var source = LocalAssets.Image($"Tiles_{row.Tile}")?.GetImage();
            if (source == null) continue;
            // Tiles_213/214/353/365/366/449-451 store rope frames as 18px cells; column 5
            // rows 0..2 are the three vertical segment braid variants (DrawTile_BackRope).
            var fallback = new Color(row.Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcX0 = 5 * 18;
                int srcY0 = variant * 18;
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcX0 + x;
                        int sy = srcY0 + y;
                        Color pixel = new Color(0, 0, 0, 0);
                        if (sx < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(sx, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                        else if (sx - srcX0 < 8 && x >= 4)
                        {
                            pixel = fallback;
                        }
                        SetAtlasCell(atlas, variant, 0, atlasRow, x, y, pixel, pixels);
                    }
            }
        }
    }

    private static void FillExtraAtlasRows(Image atlas, int pixels)
    {
        for (int i = 0; i < ExtraRows.Length; i++)
        {
            var extra = ExtraRows[i];
            int row = Palette.Length + i;
            using var source = LocalAssets.Image($"Tiles_{extra.Tile}")?.GetImage();
            if (extra.Kind == ExtraKind.Platform)
            {
                var fallback = new Color(extra.Color);
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                        var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        if (source != null)
                        {
                            int sx = extra.SourceCol * 18 + x;
                            // Use the vanilla platform frame's wood interior with one dark plank seam
                            // per 8 pixels instead of repeating its outer outline across the tile.
                            int sy = (y % 8) switch
                            {
                                0 => 0,      // dark plank seam
                                1 or 2 => 2, // light plank face
                                3 => 3,
                                4 or 5 => 4, // medium wood grain
                                6 => 5,
                                _ => 2,
                            };
                            if (sx < source.GetWidth() && sy < source.GetHeight())
                            {
                                var sample = source.GetPixel(sx, sy);
                                if (sample.A >= 0.5f) pixel = sample;
                            }
                        }
                        for (int variant = 0; variant < AtlasVariants; variant++)
                            SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                    }
            }
            else
            {
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int col = 0; col < 3; col++)
                        for (int y = 0; y < pixels; y++)
                            for (int x = 0; x < pixels; x++)
                                SetAtlasCell(atlas, variant, col, row, x, y, new Color(0, 0, 0, 0), pixels);
                if (source == null) continue;
                // Sample 3 authentic plant/flower variants per cutout plant row from vanilla strip.
                int[] variantCols = extra.Id switch
                {
                    "TallGrass" => [0, 3, 5],
                    "YellowMarigold" => [7, 8, 12],
                    "SkyBlueFlower" => [10, 14, 20],
                    "JungleRose" => [6, 7, 8],
                    "Vines" => [0, 1, 2],
                    "HallowedPlants" => [0, 2, 4],
                    _ => [extra.SourceCol, extra.SourceCol, extra.SourceCol],
                };
                for (int variant = 0; variant < AtlasVariants; variant++)
                {
                    int srcCol = variantCols[variant];
                    if (srcCol * 18 + pixels > source.GetWidth()) srcCol = extra.SourceCol;
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = srcCol * 18 + x;
                            int sy = Mathf.Min(19, y * 20 / pixels);
                            if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                            SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                        }
                }
            }
        }
    }

    private static void FillHallowedPlantFlowerAtlasRow(Image atlas, int pixels, int row)
    {
        using var source = LocalAssets.Image("Tiles_73")?.GetImage();
        if (source == null) return;
        for (int variant = 0; variant < AtlasVariants; variant++)
        {
            int srcCol = HallowedPlantFlowerSourceCols[variant % HallowedPlantFlowerSourceCols.Length];
            if (srcCol * 18 + pixels > source.GetWidth()) srcCol = HallowedPlantFlowerSourceCols[0];
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    int sx = srcCol * 18 + x;
                    int sy = Mathf.Min(19, y * 20 / pixels);
                    if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                    SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                }
        }
    }

    public static bool SupportsShaping(string id) =>
        !id.EndsWith("Trunk", StringComparison.Ordinal) &&
        !id.EndsWith("Leaves", StringComparison.Ordinal) &&
        !id.EndsWith("Sapling", StringComparison.Ordinal) &&
        !TryGetHerbBlockVariant(id, out _, out _) &&
        id is not ("Leaves" or "Air" or "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "AbigailsFlower" or
            "JungleRose" or "Vines" or "JungleVines" or "HallowedPlants" or "MushroomPlants" or "AshPlants" or "LongMoss" or
            "CorruptPlants" or "CorruptThorns" or "CorruptVines" or "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" or
            "JungleThorns" or "PlanteraThorns" or
            "Larva" or "RadioThingMonolith" or "CobwebBlock" or "MinecartTrack" or "PressureTrack" or "BoosterTrack");

    public static bool IsTrackBlock(string id) => id is "MinecartTrack" or "PressureTrack" or "BoosterTrack";

    public static string TrackFrameResourceName(string id, bool alongZ, int frame) =>
        $"{id.ToLowerInvariant()}_{(alongZ ? "z" : "x")}{frame}";

    /// <summary>Append-only resource name for a paired FrontTrack/BackTrack voxel model.</summary>
    public static string TrackPairedFrameResourceName(string id, bool alongZ, int front, int back) =>
        $"{id.ToLowerInvariant()}_{(alongZ ? "z" : "x")}{front}_b{back}";

    /// <summary>Append-only resource name for a 3D dual-axis corner carrying a paired track state.</summary>
    public static string TrackCornerPairedResourceName(string id, bool alongZ, int cornerMask, int front, int back) =>
        $"{id.ToLowerInvariant()}_c{cornerMask}_{(alongZ ? "z" : "x")}{front}_b{back}";

    /// <summary>Paired back layers render slightly below the front rail to avoid coplanar z-fighting.</summary>
    public const float PairedBackLayerYOffset = -0.012f;

    private static void AppendTrackFrameModels(VoxelBlockyLibrary library, Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int row = trackRowStart + trackIndex;
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                for (int frame = 0; frame < MinecartTrackRules.FrameCount; frame++)
                {
                    string name = TrackFrameResourceName(id, alongZ, frame);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildTrackFrameMesh(id, alongZ, frame, row, atlasSize),
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = 0,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMeshCollisionEnabled(0, false);
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
        }
    }

    /// <summary>
    /// Append echo-coated clones of the 36-frame minecart track models after every
    /// existing model so legacy numeric model IDs stay fixed (the main echo coated
    /// pass ran before tracks were appended). Coated models share the frame mesh and
    /// decode back to the same track/frame through Blocks.BaseModel.
    /// </summary>
    private static void AppendEchoCoatedTrackFrameVariants(VoxelBlockyLibrary library, Material coatedMaterial)
    {
        foreach (var (id, _) in TrackRows)
        {
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                for (int frame = 0; frame < MinecartTrackRules.FrameCount; frame++)
                {
                    string name = TrackFrameResourceName(id, alongZ, frame);
                    int baseIndex = library.GetModelIndexFromResourceName(name);
                    if (baseIndex <= 0 || EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                    if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                        meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                    string coatedName = name + "_echo_coated";
                    int existingCoated = library.GetModelIndexFromResourceName(coatedName);
                    if (existingCoated > 0)
                    {
                        EchoCoatedByBase[baseIndex] = existingCoated;
                        EchoBaseByCoated[existingCoated] = baseIndex;
                        continue;
                    }
                    var copy = new VoxelBlockyModelMesh
                    {
                        ResourceName = coatedName,
                        Mesh = meshModel.Mesh,
                        MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                        SideVertexTolerance = meshModel.SideVertexTolerance,
                        SideCutoutEnabled = meshModel.SideCutoutEnabled,
                        Color = meshModel.Color,
                        TransparencyIndex = meshModel.TransparencyIndex,
                        CullsNeighbors = meshModel.CullsNeighbors,
                        LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = meshModel.CollisionMask,
                    };
                    for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                        copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                    copy.SetMaterialOverride(0, coatedMaterial);
                    int coatedIndex = library.AddModel(copy);
                    EchoCoatedByBase[baseIndex] = coatedIndex;
                    EchoBaseByCoated[coatedIndex] = baseIndex;
                }
            }
        }
    }

    private static void AppendPairedTrackFrameModels(VoxelBlockyLibrary library, Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            int row = trackRowStart + trackIndex;
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string name = TrackPairedFrameResourceName(id, alongZ, pair.FrontFrame, pair.BackFrame);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildPairedTrackFrameMesh(alongZ, pair.FrontFrame, pair.BackFrame, row, atlasSize),
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = 0,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMeshCollisionEnabled(0, false);
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
        }
    }

    private static void AppendEchoCoatedPairedTrackFrameVariants(VoxelBlockyLibrary library, Material coatedMaterial)
    {
        foreach (var (id, _) in TrackRows)
        {
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string name = TrackPairedFrameResourceName(id, alongZ, pair.FrontFrame, pair.BackFrame);
                    int baseIndex = library.GetModelIndexFromResourceName(name);
                    if (baseIndex <= 0 || EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                    if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                        meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                    string coatedName = name + "_echo_coated";
                    int existingCoated = library.GetModelIndexFromResourceName(coatedName);
                    if (existingCoated > 0)
                    {
                        EchoCoatedByBase[baseIndex] = existingCoated;
                        EchoBaseByCoated[existingCoated] = baseIndex;
                        continue;
                    }
                    var copy = new VoxelBlockyModelMesh
                    {
                        ResourceName = coatedName,
                        Mesh = meshModel.Mesh,
                        MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                        SideVertexTolerance = meshModel.SideVertexTolerance,
                        SideCutoutEnabled = meshModel.SideCutoutEnabled,
                        Color = meshModel.Color,
                        TransparencyIndex = meshModel.TransparencyIndex,
                        CullsNeighbors = meshModel.CullsNeighbors,
                        LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = meshModel.CollisionMask,
                    };
                    for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                        copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                    copy.SetMaterialOverride(0, coatedMaterial);
                    int coatedIndex = library.AddModel(copy);
                    EchoCoatedByBase[baseIndex] = coatedIndex;
                    EchoBaseByCoated[coatedIndex] = baseIndex;
                }
            }
        }
    }

    private static Dictionary<string, int> BuildModelNameIndex(VoxelBlockyLibrary library)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var models = library.Models;
        for (int i = 0; i < models.Count; i++)
        {
            var model = models[i];
            if (model == null) continue;
            string name = model.ResourceName;
            if (!string.IsNullOrEmpty(name)) index[name] = i;
        }
        return index;
    }

    private static HashSet<string> BuildModelNameSet(VoxelBlockyLibrary library) =>
        new(BuildModelNameIndex(library).Keys, StringComparer.Ordinal);

    private static void AppendCornerPairedTrackFrameModels(VoxelBlockyLibrary library,
        Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            int row = trackRowStart + trackIndex;
            var meshCache = new Dictionary<(int Mask, bool AlongZ, int Front, int Back), ArrayMesh>();
            var existingNames = BuildModelNameSet(library);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                foreach (int cornerMask in MinecartTrackRules.CornerMasks)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        bool alongZ = axis == 1;
                        string name = TrackCornerPairedResourceName(
                            id, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        if (existingNames.Contains(name)) continue;
                        var meshKey = (cornerMask, alongZ, pair.FrontFrame, pair.BackFrame);
                        if (!meshCache.TryGetValue(meshKey, out var mesh))
                        {
                            mesh = BuildCornerPairedTrackFrameMesh(alongZ, cornerMask,
                                pair.FrontFrame, pair.BackFrame, row, atlasSize);
                            meshCache[meshKey] = mesh;
                        }
                        var model = new VoxelBlockyModelMesh
                        {
                            ResourceName = name,
                            Mesh = mesh,
                            CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                            CollisionMask = 0,
                            CullsNeighbors = false,
                            LodSkirtsEnabled = false,
                        };
                        model.SetMeshCollisionEnabled(0, false);
                        model.SetMaterialOverride(0, material);
                        library.AddModel(model);
                    }
                }
            }
        }
    }

    private static void AppendEchoCoatedCornerPairedTrackFrameVariants(VoxelBlockyLibrary library,
        Material coatedMaterial)
    {
        var modelNameIndex = BuildModelNameIndex(library);
        foreach (var (id, _) in TrackRows)
        {
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                foreach (int cornerMask in MinecartTrackRules.CornerMasks)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        bool alongZ = axis == 1;
                        string name = TrackCornerPairedResourceName(
                            id, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        if (!modelNameIndex.TryGetValue(name, out int baseIndex) || baseIndex <= 0 ||
                            EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                        if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                            meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                        string coatedName = name + "_echo_coated";
                        if (modelNameIndex.TryGetValue(coatedName, out int existingCoated) && existingCoated > 0)
                        {
                            EchoCoatedByBase[baseIndex] = existingCoated;
                            EchoBaseByCoated[existingCoated] = baseIndex;
                            continue;
                        }
                        var copy = new VoxelBlockyModelMesh
                        {
                            ResourceName = coatedName,
                            Mesh = meshModel.Mesh,
                            MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                            SideVertexTolerance = meshModel.SideVertexTolerance,
                            SideCutoutEnabled = meshModel.SideCutoutEnabled,
                            Color = meshModel.Color,
                            TransparencyIndex = meshModel.TransparencyIndex,
                            CullsNeighbors = meshModel.CullsNeighbors,
                            LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                            CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                            CollisionMask = meshModel.CollisionMask,
                        };
                        for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                            copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                        copy.SetMaterialOverride(0, coatedMaterial);
                        int coatedIndex = library.AddModel(copy);
                        EchoCoatedByBase[baseIndex] = coatedIndex;
                        EchoBaseByCoated[coatedIndex] = baseIndex;
                    }
                }
            }
        }
    }

    public static bool IsCutoutPlant(string id) =>
        id.EndsWith("Sapling", StringComparison.Ordinal) ||
        TryGetHerbBlockVariant(id, out _, out _) ||
        id is "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "AbigailsFlower" or "JungleRose" or "Vines" or "JungleVines" or "HallowedPlants" or "MushroomPlants" or "AshPlants" or "LongMoss" or "CorruptPlants" or "CorruptThorns" or "CorruptVines" or "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" or "JungleThorns" or "PlanteraThorns" or "CobwebBlock";

    public static string ShapeSuffix(int shape) => shape switch
    {
        1 => "_half",
        2 => "_slope1",
        3 => "_slope2",
        4 => "_slope3",
        5 => "_slope4",
        _ => "",
    };

    private static Vector2 AtlasUv(int col, float u, float v, int row, Vector2I atlasSize)
    {
        const float margin = 0.004f;
        u = Mathf.Clamp(u, margin, 1f - margin);
        v = Mathf.Clamp(v, margin, 1f - margin);
        return new Vector2((col + u) / atlasSize.X, (row + v) / atlasSize.Y);
    }

    private static void AddVertex(SurfaceTool st, Vector3 pos, Vector3 normal, Vector2 uv)
    {
        st.SetNormal(normal);
        st.SetUV(uv);
        st.AddVertex(pos);
    }

    private static void AddTriangle(SurfaceTool st, int col, int row, Vector2I atlasSize,
        Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        // Voxel Tools expects the same clockwise front-face convention as its cube sides.
        if ((b - a).Cross(c - a).Dot(normal) > 0f)
        {
            (b, c) = (c, b);
            (ub, uc) = (uc, ub);
        }
        AddVertex(st, a, normal, AtlasUv(col, ua.X, ua.Y, row, atlasSize));
        AddVertex(st, b, normal, AtlasUv(col, ub.X, ub.Y, row, atlasSize));
        AddVertex(st, c, normal, AtlasUv(col, uc.X, uc.Y, row, atlasSize));
    }

    private static void AddQuad(SurfaceTool st, int col, int row, Vector2I atlasSize,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        AddTriangle(st, col, row, atlasSize, a, b, c, normal, ua, ub, uc);
        AddTriangle(st, col, row, atlasSize, a, c, d, normal, ua, uc, ud);
    }

    private static Vector2 SideUv(Vector3 p, bool alongZ) =>
        alongZ ? new Vector2(p.X, 1f - p.Y) : new Vector2(p.Z, 1f - p.Y);

    private static Vector2 TopUv(Vector3 p) => new Vector2(p.X, p.Z);

    private static ArrayMesh BuildShapeMesh(int shape, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int SideCol = 0, TopCol = 1, BottomCol = 2;

        void Quad(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n,
            bool alongZ = true, Func<Vector3, Vector2>? uv = null)
        {
            if (uv == null)
                uv = col == TopCol || col == BottomCol ? TopUv : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, n, uv(a), uv(b), uv(c), uv(d));
        }
        void TriEnd(int col, Vector3 a, Vector3 b, Vector3 c, float z, Vector3 n)
        {
            Vector3 pa = new(a.X, a.Y, z), pb = new(b.X, b.Y, z), pc = new(c.X, c.Y, z);
            Func<Vector3, Vector2> uv = p => new Vector2(p.X, 1f - p.Y);
            AddTriangle(st, col, row, atlasSize, pa, pb, pc, n, uv(pa), uv(pb), uv(pc));
        }

        Vector3 PosZ = new(0, 0, 1);
        Vector3 NegZ = new(0, 0, -1);
        if (shape == 1)
        {
            const float h = 0.5f;
            // Top / bottom
            Quad(TopCol, new(0, h, 0), new(1, h, 0), new(1, h, 1), new(0, h, 1), Vector3.Up, uv: TopUv);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            // Vertical sides
            Quad(SideCol, new(0, 0, 0), new(0, h, 0), new(0, h, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            Quad(SideCol, new(1, 0, 0), new(1, h, 0), new(1, h, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            Quad(SideCol, new(0, 0, 0), new(1, 0, 0), new(1, h, 0), new(0, h, 0), NegZ);
            Quad(SideCol, new(0, 0, 1), new(1, 0, 1), new(1, h, 1), new(0, h, 1), PosZ);
        }
        else if (shape == 2)
        {
            // Terraria slope 1: solid bottom-left wedge (top surface descends to +X).
            Vector3 A = new(0, 0, 0), B = new(1, 0, 0), C = new(0, 1, 0);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            Quad(SideCol, new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(1, 1, 0).Normalized();
            Quad(TopCol, new(1, 0, 0), new(1, 0, 1), new(0, 1, 1), new(0, 1, 0), n);
        }
        else if (shape == 3)
        {
            // Terraria slope 2: solid bottom-right wedge (top surface rises to +X).
            Vector3 A = new(1, 0, 0), B = new(1, 1, 0), C = new(0, 0, 0);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            Quad(SideCol, new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(-1, 1, 0).Normalized();
            Quad(TopCol, new(0, 0, 0), new(0, 0, 1), new(1, 1, 1), new(1, 1, 0), n);
        }
        else if (shape == 4)
        {
            // Terraria slope 3: solid top-left wedge (underside descends to -X).
            Vector3 A = new(0, 1, 0), B = new(1, 1, 0), C = new(0, 0, 0);
            Quad(TopCol, new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1), Vector3.Up, uv: TopUv);
            Quad(SideCol, new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(1, -1, 0).Normalized();
            Quad(BottomCol, new(0, 0, 0), new(0, 0, 1), new(1, 1, 1), new(1, 1, 0), n);
        }
        else
        {
            // Terraria slope 4: solid top-right wedge (underside descends to +X).
            Vector3 A = new(0, 1, 0), B = new(1, 1, 0), C = new(1, 0, 0);
            Quad(TopCol, new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1), Vector3.Up, uv: TopUv);
            Quad(SideCol, new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(-1, -1, 0).Normalized();
            Quad(BottomCol, new(0, 1, 0), new(0, 1, 1), new(1, 0, 1), new(1, 0, 0), n);
        }

        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildTrackMesh(int mask, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackMeshGeometry(st, mask, row, atlasSize);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildCornerPairedTrackFrameMesh(bool alongZ, int mask,
        int frontFrame, int backFrame, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // Stored-axis Front/Back layers use their real vanilla frame profiles.
        if (frontFrame >= 0)
            AppendTrackFrameMeshGeometry(st, alongZ, frontFrame, row, atlasSize, 0f);
        if (backFrame >= 0)
            AppendTrackFrameMeshGeometry(st, alongZ, backFrame, row, atlasSize, PairedBackLayerYOffset);
        // Draw only the perpendicular connectivity branch from the legacy mask; the
        // stored-axis mask bits are already represented by the Front/Back frames.
        int perpendicularMask = alongZ ? mask & 0x3 : mask & 0xC;
        if (perpendicularMask != 0)
            AppendTrackMeshGeometry(st, perpendicularMask, row, atlasSize);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTrackMeshGeometry(SurfaceTool st, int mask, int row, Vector2I atlasSize)
    {
        const int MetalCol = 0, WoodCol = 1, AccentCol = 2;
        const float RailBottom = 0.085f, RailTop = 0.14f;
        const float Gauge = 0.14f, RailHalf = 0.032f;
        const float TieTop = 0.045f;

        void Box(int col, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 a = new(x0, y1, z0), b = new(x1, y1, z0), c = new(x1, y1, z1), d = new(x0, y1, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Up, TopUv(a), TopUv(b), TopUv(c), TopUv(d));
            a = new(x0, y0, z0); b = new(x1, y0, z0); c = new(x1, y0, z1); d = new(x0, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Down, TopUv(a), TopUv(b), TopUv(c), TopUv(d));
            a = new(x0, y0, z0); b = new(x0, y1, z0); c = new(x0, y1, z1); d = new(x0, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Left,
                SideUv(a, true), SideUv(b, true), SideUv(c, true), SideUv(d, true));
            a = new(x1, y0, z0); b = new(x1, y1, z0); c = new(x1, y1, z1); d = new(x1, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Right,
                SideUv(a, true), SideUv(b, true), SideUv(c, true), SideUv(d, true));
            a = new(x0, y0, z0); b = new(x1, y0, z0); c = new(x1, y1, z0); d = new(x0, y1, z0);
            AddQuad(st, col, row, atlasSize, a, b, c, d, new Vector3(0, 0, -1),
                SideUv(a, false), SideUv(b, false), SideUv(c, false), SideUv(d, false));
            a = new(x0, y0, z1); b = new(x1, y0, z1); c = new(x1, y1, z1); d = new(x0, y1, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, new Vector3(0, 0, 1),
                SideUv(a, false), SideUv(b, false), SideUv(c, false), SideUv(d, false));
        }

        void XSegment(float x0, float x1)
        {
            Box(MetalCol, x0, x1, RailBottom, RailTop, 0.5f - Gauge - RailHalf, 0.5f - Gauge + RailHalf);
            Box(MetalCol, x0, x1, RailBottom, RailTop, 0.5f + Gauge - RailHalf, 0.5f + Gauge + RailHalf);
        }
        void ZSegment(float z0, float z1)
        {
            Box(MetalCol, 0.5f - Gauge - RailHalf, 0.5f - Gauge + RailHalf, RailBottom, RailTop, z0, z1);
            Box(MetalCol, 0.5f + Gauge - RailHalf, 0.5f + Gauge + RailHalf, RailBottom, RailTop, z0, z1);
        }
        void XTie(float x)
        {
            Box(WoodCol, x - 0.035f, x + 0.035f, 0f, TieTop, 0.5f - 0.33f, 0.5f + 0.33f);
        }
        void ZTie(float z)
        {
            Box(WoodCol, 0.5f - 0.33f, 0.5f + 0.33f, 0f, TieTop, z - 0.035f, z + 0.035f);
        }

        if (mask == 0)
        {
            XSegment(0.3f, 0.7f);
            XTie(0.36f);
            XTie(0.64f);
        }
        else
        {
            if ((mask & TrackConnectPosX) != 0) { XSegment(0.5f, 1.02f); XTie(0.75f); }
            if ((mask & TrackConnectNegX) != 0) { XSegment(-0.02f, 0.5f); XTie(0.25f); }
            if ((mask & TrackConnectPosZ) != 0) { ZSegment(0.5f, 1.02f); ZTie(0.75f); }
            if ((mask & TrackConnectNegZ) != 0) { ZSegment(-0.02f, 0.5f); ZTie(0.25f); }
        }
        // Accent plate between the rails: plain dark iron / gold pressure plate / booster pad.
        Box(AccentCol, 0.5f - 0.22f, 0.5f + 0.22f, 0.035f, 0.075f, 0.5f - 0.22f, 0.5f + 0.22f);
    }

    private static ArrayMesh BuildTrackFrameMesh(string trackId, bool alongZ, int frame, int row,
        Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackFrameMeshGeometry(st, alongZ, frame, row, atlasSize, 0f);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static float TrackFrameBoundaryHeight(int connection) => 0.14f + (6 - connection switch
    {
        0 => 0,
        1 => 6,
        2 => 16,
        _ => 6,
    }) / 16f;

    private static float TrackFrameHeightFromPixels(int pixels) => 0.14f + (6 - pixels) / 16f;

    private static ArrayMesh BuildPairedTrackFrameMesh(bool alongZ, int frontFrame, int backFrame,
        int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackFrameMeshGeometry(st, alongZ, frontFrame, row, atlasSize, 0f);
        if (backFrame >= 0 && backFrame != frontFrame)
            AppendTrackFrameMeshGeometry(st, alongZ, backFrame, row, atlasSize, PairedBackLayerYOffset);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTrackFrameMeshGeometry(SurfaceTool st, bool alongZ, int frame,
        int row, Vector2I atlasSize, float yOffset)
    {
        const int MetalCol = 0, WoodCol = 1, AccentCol = 2;
        const float RailHalfWidth = 0.032f;
        const float RailThickness = 0.055f;
        const float Gauge = 0.14f;
        Vector3 latUnit = alongZ ? Vector3.Right : Vector3.Back;

        Vector3 P(float s, float y, float lateral = 0f) =>
            alongZ ? new Vector3(0.5f + lateral, y + yOffset, s) : new Vector3(s, y + yOffset, 0.5f + lateral);

        float HeightFromPixels(int h) => TrackFrameHeightFromPixels(h);
        float BoundaryHeight(int connection) => TrackFrameBoundaryHeight(connection);

        int[] heights = VanillaTrackFrames.TileHeight[frame];
        var pts = new List<(float S, float Y)>(10);
        int leftConn = VanillaTrackFrames.LeftConnection[frame];
        int rightConn = VanillaTrackFrames.RightConnection[frame];
        if (leftConn >= 0) pts.Add((0f, BoundaryHeight(leftConn)));
        for (int i = 0; i < 8; i++)
        {
            if (heights[i] < 0) continue;
            pts.Add(((i + 0.5f) / 8f, HeightFromPixels(heights[i])));
        }
        if (rightConn >= 0) pts.Add((1f, BoundaryHeight(rightConn)));
        if (pts.Count == 0) return;

        void Quad(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, bool top)
        {
            Func<Vector3, Vector2> uv = top
                ? TopUv
                : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        void RailSegment(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            Vector3 topN = latUnit.Cross(d);
            if (topN.LengthSquared() < 1e-8f) topN = Vector3.Up;
            else
            {
                topN = topN.Normalized();
                if (topN.Y < 0f) topN = -topN;
            }
            Vector3 down = Vector3.Down * RailThickness;
            Vector3 aL = a - latUnit * RailHalfWidth, aR = a + latUnit * RailHalfWidth;
            Vector3 bL = b - latUnit * RailHalfWidth, bR = b + latUnit * RailHalfWidth;
            Quad(MetalCol, aL, bL, bR, aR, topN, true);
            Quad(MetalCol, aL + down, bL + down, aL, bL, -latUnit, false);
            Quad(MetalCol, aR + down, bR + down, aR, bR, latUnit, false);
            Quad(MetalCol, aL + down, bL + down, bR + down, aR + down, -topN, false);
        }

        void TieBox(float s, float y)
        {
            float halfAlong = 0.035f, halfLat = 0.33f, halfY = 0.0225f;
            Vector3 center = P(s, y - 0.085f);
            Vector3 alongUnit = alongZ ? Vector3.Back : Vector3.Right;
            // Eight corners of an axis-aligned wooden tie.
            Vector3 p000 = center - alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p100 = center + alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p010 = center - alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p110 = center + alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p001 = center - alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p101 = center + alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p011 = center - alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p111 = center + alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Quad(WoodCol, p001, p101, p111, p011, Vector3.Up, true);
            Quad(WoodCol, p000, p100, p101, p001, -latUnit, false);
            Quad(WoodCol, p010, p110, p111, p011, latUnit, false);
            Quad(WoodCol, p001, p011, p111, p101, alongUnit, false);
            Quad(WoodCol, p000, p010, p110, p100, -alongUnit, false);
        }

        float InterpolatedY(float s)
        {
            if (s <= pts[0].S) return pts[0].Y;
            for (int i = 1; i < pts.Count; i++)
            {
                if (s > pts[i].S) continue;
                float t = (s - pts[i - 1].S) / Mathf.Max(0.0001f, pts[i].S - pts[i - 1].S);
                return Mathf.Lerp(pts[i - 1].Y, pts[i].Y, t);
            }
            return pts[^1].Y;
        }

        // Steel rails follow every contiguous height-profile column and both boundary connections.
        for (int i = 1; i < pts.Count; i++)
        {
            if (pts[i].S <= pts[i - 1].S) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                float lateral = side * Gauge;
                Vector3 a = P(pts[i - 1].S, pts[i - 1].Y, lateral);
                Vector3 b = P(pts[i].S, pts[i].Y, lateral);
                RailSegment(a, b);
            }
        }

        // Wooden ties at quarter-cell intervals where the track profile exists.
        float sMin = pts[0].S, sMax = pts[^1].S;
        for (float s = 0.125f; s < 0.999f; s += 0.25f)
        {
            if (s < sMin - 0.001f || s > sMax + 0.001f) continue;
            bool hasTrack = false;
            for (int i = 1; i < pts.Count; i++)
                if (s >= pts[i - 1].S && s <= pts[i].S) { hasTrack = true; break; }
            if (!hasTrack) continue;
            TieBox(s, InterpolatedY(s));
        }

        // Accent bed: plain iron / gold pressure plate / orange booster strip between the rails.
        int trackType = MinecartTrackRules.TrackTypeOfFrame(frame);
        bool boostLeft = MinecartTrackRules.BoostLeftOfFrame(frame);
        for (int i = 1; i < pts.Count; i++)
        {
            float span = pts[i].S - pts[i - 1].S;
            if (span <= 0.001f) continue;
            float sMid = (pts[i - 1].S + pts[i].S) * 0.5f;
            float yMid = (pts[i - 1].Y + pts[i].Y) * 0.5f - 0.075f;
            float halfAlong = Mathf.Min(0.22f, span * 0.45f);
            float halfLat = trackType == MinecartTrackRules.PressureTrackType ? 0.22f : 0.17f;
            Vector3 alongUnit = alongZ ? Vector3.Back : Vector3.Right;
            Vector3 center = P(sMid, yMid);
            // Keep booster arrows directional by offsetting accent blocks slightly along boost direction.
            if (trackType == MinecartTrackRules.BoosterTrackType)
                center += alongUnit * (boostLeft ? -0.02f : 0.02f);
            const float halfY = 0.018f;
            Vector3 p000 = center - alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p100 = center + alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p010 = center - alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p110 = center + alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p001 = center - alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p101 = center + alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p011 = center - alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p111 = center + alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Quad(AccentCol, p001, p101, p111, p011, Vector3.Up, true);
            Quad(AccentCol, p000, p100, p101, p001, -latUnit, false);
            Quad(AccentCol, p010, p110, p111, p011, latUnit, false);
            Quad(AccentCol, p001, p011, p111, p101, alongUnit, false);
            Quad(AccentCol, p000, p010, p110, p100, -alongUnit, false);
        }
    }

    private static ArrayMesh BuildPlatformMesh(int shape, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Func<Vector3, Vector2>? uv = null)
        {
            uv ??= TopUv;
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        void Slab(float bottom, float top)
        {
            Quad(new(0, top, 0), new(1, top, 0), new(1, top, 1), new(0, top, 1), Vector3.Up, TopUv);
            Quad(new(0, bottom, 0), new(1, bottom, 0), new(1, bottom, 1), new(0, bottom, 1), Vector3.Down, TopUv);
            Quad(new(0, bottom, 0), new(0, top, 0), new(0, top, 1), new(0, bottom, 1), Vector3.Left,
                p => SideUv(p, true));
            Quad(new(1, bottom, 0), new(1, top, 0), new(1, top, 1), new(1, bottom, 1), Vector3.Right,
                p => SideUv(p, true));
            Quad(new(0, bottom, 0), new(1, bottom, 0), new(1, top, 0), new(0, top, 0), new Vector3(0, 0, -1),
                p => SideUv(p, false));
            Quad(new(0, bottom, 1), new(1, bottom, 1), new(1, top, 1), new(0, top, 1), new Vector3(0, 0, 1),
                p => SideUv(p, false));
        }

        if (shape == 0)
        {
            Slab(0.75f, 1f);
        }
        else if (shape == 1)
        {
            Slab(0.25f, 0.5f);
        }
        else
        {
            bool mirror = shape == 3;
            Vector3 M(float x, float y, float z) => new(mirror ? 1f - x : x, y, z);
            Vector3 N(Vector3 n) => mirror ? new Vector3(-n.X, n.Y, n.Z) : n;
            const float thickness = 0.25f;
            const float breakX = 1f - thickness;

            Vector3 slopeNormal = N(new Vector3(1, 1, 0).Normalized());
            Quad(M(0, 1, 0), M(1, 0, 0), M(1, 0, 1), M(0, 1, 1), slopeNormal, TopUv);
            Vector3 undersideNormal = N(new Vector3(-1, -1, 0).Normalized());
            Quad(M(0, 1f - thickness, 0), M(breakX, 0, 0), M(breakX, 0, 1), M(0, 1f - thickness, 1),
                undersideNormal, TopUv);
            Quad(M(breakX, 0, 0), M(1, 0, 0), M(1, 0, 1), M(breakX, 0, 1), Vector3.Down, TopUv);
            Quad(M(0, 1f - thickness, 0), M(0, 1, 0), M(0, 1, 1), M(0, 1f - thickness, 1),
                N(Vector3.Left), p => SideUv(p, true));
            Quad(M(0, 1, 0), M(1, 0, 0), M(breakX, 0, 0), M(0, 1f - thickness, 0),
                new Vector3(0, 0, -1), p => SideUv(p, false));
            Quad(M(0, 1, 1), M(1, 0, 1), M(breakX, 0, 1), M(0, 1f - thickness, 1),
                new Vector3(0, 0, 1), p => SideUv(p, false));
        }

        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static Godot.Collections.Array<Aabb> BuildPlatformCollisionAabbs(int shape)
    {
        var aabbs = new Godot.Collections.Array<Aabb>();
        if (shape == 0)
        {
            aabbs.Add(new Aabb(0, 0.75f, 0, 1, 0.25f, 1));
            return aabbs;
        }
        if (shape == 1)
        {
            aabbs.Add(new Aabb(0, 0.25f, 0, 1, 0.25f, 1));
            return aabbs;
        }
        const int slices = 8;
        for (int i = 0; i < slices; i++)
        {
            float x0 = i / (float)slices;
            float width = 1f / slices;
            float mid = x0 + width * 0.5f;
            float top = shape == 2 ? 1f - mid : mid;
            float bottom = Mathf.Max(0f, top - 0.25f);
            if (top > bottom)
                aabbs.Add(new Aabb(x0, bottom, 0, width, top - bottom, 1));
        }
        return aabbs;
    }

    private static ArrayMesh BuildPlaceholderCubeMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float s = 0.004f;
        var c = new Vector3(0.5f, 0.5f, 0.5f);
        Vector3[] p =
        [
            c + new Vector3(-s, -s, -s), c + new Vector3(s, -s, -s),
            c + new Vector3(s, s, -s), c + new Vector3(-s, s, -s),
            c + new Vector3(-s, -s, s), c + new Vector3(s, -s, s),
            c + new Vector3(s, s, s), c + new Vector3(-s, s, s),
        ];
        int[] faces = [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5];
        foreach (int i in faces)
            AddVertex(st, p[i], Vector3.Up, Vector2.Zero);
        st.Index();
        return st.Commit();
    }

    private static Mesh LoadOrBuildPlantMesh(string resourceName, int row, Vector2I atlasSize,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial, out ShaderMaterial chosenMaterial)
    {
        string path = $"res://resources/tiles/models/{resourceName}.res";
        if (ResourceLoader.Exists(path) && GD.Load<Mesh>(path) is { } bakedMesh && bakedMesh.GetSurfaceCount() > 0)
        {
            chosenMaterial = propMaterial;
            // High-poly 3D voxel props are rendered via chunked distance-LOD meshes in PropLodSystem
            // (LOD0 = full 3D .res mesh, LOD1 = crossed-quad cutout, LOD2 = horizon cull).
            // Return EmptyPropMesh here so VoxelMesherBlocky bakes 0 terrain triangles while preserving
            // voxel IDs, CollisionAabbs, raycasting, mining, lighting and echo-coated variants.
            StagedPropLods[resourceName] = (bakedMesh, BuildPlantMesh(row, atlasSize));
            return new ArrayMesh();
        }
        chosenMaterial = cutoutMaterial;
        return BuildPlantMesh(row, atlasSize);
    }

    private static Mesh LoadOrBuildLongMossPlantMesh(string resourceName, int row, int supportFace,
        Vector2I atlasSize, ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial,
        out ShaderMaterial chosenMaterial)
    {
        string path = $"res://resources/tiles/models/{resourceName}.res";
        if (ResourceLoader.Exists(path) && GD.Load<Mesh>(path) is { } bakedMesh && bakedMesh.GetSurfaceCount() > 0)
        {
            chosenMaterial = propMaterial;
            return bakedMesh;
        }
        chosenMaterial = cutoutMaterial;
        return BuildLongMossPlantMesh(row, supportFace, atlasSize);
    }

    private static ArrayMesh BuildLongMossPlantMesh(int row, int supportFace, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        static Vector2 U(float u, float v) => new(u, v);

        void FaceUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal, ua, ub, uc, ud);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) =>
            FaceUv(a, b, c, d, normal, U(0, 1), U(1, 1), U(1, 0), U(0, 0));

        // supportFace 0 = support below (-Y), 1 = above (+Y), 2 = -X, 3 = +X,
        // 4 = -Z, 5 = +Z. Each LongMoss frond is rendered as two crossed cutout planes;
        // the transparent atlas padding hugs the supporting face at 1:1 tile pixel scale.
        if (supportFace is 0 or 1)
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0, 0, 0.5f), new(1, 0, 0.5f), new(1, 1, 0.5f), new(0, 1, 0.5f),
                    new Vector3(0, 0, sign));
                Face(new(0.5f, 0, 0), new(0.5f, 0, 1), new(0.5f, 1, 1), new(0.5f, 1, 0),
                    new Vector3(sign, 0, 0));
            }
        }
        else if (supportFace is 2 or 3)
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0, 0, 0.5f), new(1, 0, 0.5f), new(1, 1, 0.5f), new(0, 1, 0.5f),
                    new Vector3(0, 0, sign));
                Face(new(0, 0.5f, 0), new(1, 0.5f, 0), new(1, 0.5f, 1), new(0, 0.5f, 1),
                    new Vector3(0, sign, 0));
            }
        }
        else
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0.5f, 0, 0), new(0.5f, 0, 1), new(0.5f, 1, 1), new(0.5f, 1, 0),
                    new Vector3(sign, 0, 0));
                // Rotate the horizontal plane so texture U follows +Z (anchored to -Z support).
                FaceUv(new(0, 0.5f, 0), new(0, 0.5f, 1), new(1, 0.5f, 1), new(1, 0.5f, 0),
                    new Vector3(0, sign, 0),
                    U(0, 1), U(1, 1), U(1, 0), U(0, 0));
            }
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildPlantMesh(int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float inset = 0.12f;
        const float far = 0.88f;
        Vector2 U(float u, float v) => new(u, v);

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal,
                U(0, 1), U(1, 1), U(1, 0), U(0, 0));
        }

        // Two crossed alpha-cutout planes, each doubled so lighting is correct from both sides.
        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 normalZ = new(0, 0, sign);
            Face(new(inset, 0, 0.5f), new(far, 0, 0.5f), new(far, 1, 0.5f), new(inset, 1, 0.5f), normalZ);
            Vector3 normalX = new(sign, 0, 0);
            Face(new(0.5f, 0, inset), new(0.5f, 0, far), new(0.5f, 1, far), new(0.5f, 1, inset), normalX);
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildTallPlantMesh(int lowerRow, int upperRow, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float inset = 0.12f;
        const float far = 0.88f;
        Vector2 U(float u, float v) => new(u, v);

        void Face(int row, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal,
                U(0, 1), U(1, 1), U(1, 0), U(0, 0));
        }

        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 normalZ = new(0, 0, sign);
            Vector3 normalX = new(sign, 0, 0);
            // Lower half occupies y 0..1 and upper half y 1..2 (vanilla 1x2 sapling sprite).
            Face(lowerRow, new(inset, 0, 0.5f), new(far, 0, 0.5f),
                new(far, 1, 0.5f), new(inset, 1, 0.5f), normalZ);
            Face(upperRow, new(inset, 1, 0.5f), new(far, 1, 0.5f),
                new(far, 2, 0.5f), new(inset, 2, 0.5f), normalZ);
            Face(lowerRow, new(0.5f, 0, inset), new(0.5f, 0, far),
                new(0.5f, 1, far), new(0.5f, 1, inset), normalX);
            Face(upperRow, new(0.5f, 1, inset), new(0.5f, 1, far),
                new(0.5f, 2, far), new(0.5f, 2, inset), normalX);
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static Godot.Collections.Array<Aabb> BuildShapeCollisionAabbs(int shape)
    {
        var aabbs = new Godot.Collections.Array<Aabb>();
        if (shape == 1)
        {
            aabbs.Add(new Aabb(0, 0, 0, 1, 0.5f, 1));
            return aabbs;
        }
        // Approximate wedges for VoxelTool raycasts/box-mover; physics uses the true triangle mesh.
        const int slices = 8;
        for (int i = 0; i < slices; i++)
        {
            float x0 = i / (float)slices;
            float width = 1f / slices;
            float mid = x0 + width * 0.5f;
            switch (shape)
            {
                case 2: // height 1-x
                    aabbs.Add(new Aabb(x0, 0, 0, width, 1f - mid, 1));
                    break;
                case 3: // height x
                    aabbs.Add(new Aabb(x0, 0, 0, width, mid, 1));
                    break;
                case 4: // y >= x
                    aabbs.Add(new Aabb(x0, mid, 0, width, 1f - mid, 1));
                    break;
                case 5: // y >= 1-x
                    aabbs.Add(new Aabb(x0, 1f - mid, 0, width, mid, 1));
                    break;
            }
        }
        return aabbs;
    }

    private static Color Sample(Image image, int x, int y, Color fallback)
    {
        if (x >= image.GetWidth() || y >= image.GetHeight()) return fallback;
        var sample = image.GetPixel(x, y);
        return sample.A < 0.5f ? fallback : sample;
    }
}
