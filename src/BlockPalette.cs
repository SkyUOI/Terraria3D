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
internal static partial class BlockPalette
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

    /// <summary>Legacy appended generic model aliases carrying branch/root or arm frame metadata.</summary>
    public static IEnumerable<(string ResourceName, string BlockId, TileFrameKind FrameKind)> TreeCactusFrameAliases
    {
        get
        {
            foreach (string trunkId in FrameVariantTrunkIds)
                yield return (trunkId.ToLowerInvariant() + "_branch", trunkId, TileFrameKind.TreeBranchOrRoot);
            yield return ("cactusblock_arm", "CactusBlock", TileFrameKind.CactusArm);
        }
    }

    /// <summary>
    /// Directional frame aliases appended after every legacy model so old numeric voxel IDs
    /// remain unchanged. Each thin mesh is anchored to the trunk/stalk-facing cell face.
    /// </summary>
    public static IEnumerable<(string ResourceName, string BlockId, TileFrameKind FrameKind)> DirectionalTreeCactusFrameAliases
    {
        get
        {
            foreach (string trunkId in FrameVariantTrunkIds)
            {
                string prefix = trunkId.ToLowerInvariant();
                yield return (prefix + "_branch_pos_x", trunkId, TileFrameKind.TreeBranchPosX);
                yield return (prefix + "_branch_neg_x", trunkId, TileFrameKind.TreeBranchNegX);
                yield return (prefix + "_branch_pos_z", trunkId, TileFrameKind.TreeBranchPosZ);
                yield return (prefix + "_branch_neg_z", trunkId, TileFrameKind.TreeBranchNegZ);
                yield return (prefix + "_root_pos_x", trunkId, TileFrameKind.TreeRootPosX);
                yield return (prefix + "_root_neg_x", trunkId, TileFrameKind.TreeRootNegX);
                yield return (prefix + "_root_pos_z", trunkId, TileFrameKind.TreeRootPosZ);
                yield return (prefix + "_root_neg_z", trunkId, TileFrameKind.TreeRootNegZ);
            }
            yield return ("cactusblock_arm_pos_x", "CactusBlock", TileFrameKind.CactusArmPosX);
            yield return ("cactusblock_arm_neg_x", "CactusBlock", TileFrameKind.CactusArmNegX);
            yield return ("cactusblock_arm_pos_z", "CactusBlock", TileFrameKind.CactusArmPosZ);
            yield return ("cactusblock_arm_neg_z", "CactusBlock", TileFrameKind.CactusArmNegZ);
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

    private static Color _tileColorTint = Colors.White;
    public static Color TileColorTintForTest => _tileColorTint;

    /// <summary>AuroraSky.ModifyTileColor / Main.tileColor ratio applied to block
    /// materials. The ratio is 1,1,1 when no sky tint is active and encodes the
    /// vanilla lerp toward Aurora _lastSkyColor when the aurora is visible.</summary>
    public static void SetTileColorTint(Color tint)
    {
        _tileColorTint = tint;
        var value = new Vector3(tint.R, tint.G, tint.B);
        foreach (var material in LightingMaterials)
            material.SetShaderParameter("tile_color_tint", value);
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
        // Directional branch/root/cactus-arm aliases are appended after every legacy model
        // so all existing numeric voxel IDs (including track/echo models) remain unchanged.
        AppendDirectionalTreeCactusFrameVariantModels(library);
        RegisterPropLodSpecs(library, propMaterial, cutoutMaterial, coatedPropMaterial, coatedCutoutMaterial);
        library.Bake();
        _installed = true;
    }
}
