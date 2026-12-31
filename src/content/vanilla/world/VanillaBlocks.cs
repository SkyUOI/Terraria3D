using Terraria3D.world;

namespace Terraria3D.content.vanilla.world;

/// <summary>Block gameplay metadata for terrain, ores, plants and world-evil/hallowed tiles.</summary>
internal static class VanillaBlocks
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddBlock("Trunk", new BlockInfo("Trunk", Hardness: 1.2f, CanPlace: false));
        // Vanilla TileID 191 LivingWood: solid block (not a Main.tileAxe trunk) mined with a pickaxe.
        mod.AddBlock("LivingWood", new BlockInfo("LivingWood", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("Leaves", new BlockInfo("Leaves", Hardness: 0.1f, CanPlace: false));
        mod.AddBlock("Wood", new BlockInfo("Wood", Hardness: 1f));
        foreach (string ore in new[] { "CopperOre", "IronOre", "SilverOre", "GoldOre" })
            mod.AddBlock(ore, new BlockInfo(ore, Hardness: 2.5f));
        mod.AddBlock("MythrilOre", new BlockInfo("MythrilOre", Hardness: 3.0f));
        mod.AddBlock("OrichalcumOre", new BlockInfo("OrichalcumOre", Hardness: 3.0f));
        mod.AddBlock("CobaltOre", new BlockInfo("CobaltOre", Hardness: 3.0f));
        mod.AddBlock("PalladiumOre", new BlockInfo("PalladiumOre", Hardness: 3.0f));
        mod.AddBlock("AdamantiteOre", new BlockInfo("AdamantiteOre", Hardness: 3.5f));
        mod.AddBlock("TitaniumOre", new BlockInfo("TitaniumOre", Hardness: 3.5f));
        mod.AddBlock("Meteorite", new BlockInfo("Meteorite", Hardness: 3.0f));
        mod.AddBlock("MeteoriteBrick", new BlockInfo("MeteoriteBrick", Hardness: 2.5f));

        mod.AddBlock("Air", new BlockInfo("Air",
            Hardness: 0f, IsSolid: false, CanPlace: false));

        mod.AddBlock("Dirt", new BlockInfo("Dirt",
            Hardness: 0.5f, BiomeAffiliation: "Forest"));

        mod.AddBlock("Grass", new BlockInfo("Grass",
            Hardness: 0.6f, BiomeAffiliation: "Forest"));

        mod.AddBlock("Stone", new BlockInfo("Stone",
            Hardness: 2.0f));

        mod.AddBlock("Sand", new BlockInfo("Sand",
            Hardness: 0.3f, BiomeAffiliation: "Desert"));

        mod.AddBlock("Sandstone", new BlockInfo("Sandstone",
            Hardness: 1.5f, BiomeAffiliation: "Desert"));

        mod.AddBlock("Snow", new BlockInfo("Snow",
            Hardness: 0.2f, BiomeAffiliation: "Snow"));

        mod.AddBlock("Ice", new BlockInfo("Ice",
            Hardness: 1.0f, BiomeAffiliation: "Snow"));
        mod.AddBlock("PurpleIceBlock", new BlockInfo("PurpleIceBlock",
            Hardness: 1.0f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("PinkIceBlock", new BlockInfo("PinkIceBlock",
            Hardness: 1.0f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("RedIceBlock", new BlockInfo("RedIceBlock",
            Hardness: 1.0f, BiomeAffiliation: "Crimson"));

        mod.AddBlock("Mud", new BlockInfo("Mud",
            Hardness: 0.5f, BiomeAffiliation: "Jungle"));

        mod.AddBlock("Obsidian", new BlockInfo("Obsidian",
            Hardness: 4.0f));
        mod.AddBlock("HoneyBlock", new BlockInfo("HoneyBlock", Hardness: 1.5f));
        mod.AddBlock("CrispyHoneyBlock", new BlockInfo("CrispyHoneyBlock", Hardness: 2.0f));
        mod.AddBlock("Ebonstone", new BlockInfo("Ebonstone", Hardness: 2.5f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("Crimstone", new BlockInfo("Crimstone", Hardness: 2.5f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("FleshBlock", new BlockInfo("FleshBlock", Hardness: 2.0f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("BlueDungeonBrick", new BlockInfo("BlueDungeonBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("PinkDungeonBrick", new BlockInfo("PinkDungeonBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("GreenDungeonBrick", new BlockInfo("GreenDungeonBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("CrackedBlueBrick", new BlockInfo("CrackedBlueBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("CrackedGreenBrick", new BlockInfo("CrackedGreenBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("CrackedPinkBrick", new BlockInfo("CrackedPinkBrick", Hardness: 4.0f, BiomeAffiliation: "Dungeon"));
        mod.AddBlock("LihzahrdBrick", new BlockInfo("LihzahrdBrick", Hardness: 5.0f, BiomeAffiliation: "Temple"));
        mod.AddBlock("WoodPlatform", new BlockInfo("WoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("TallGrass", new BlockInfo("TallGrass", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("YellowMarigold", new BlockInfo("YellowMarigold", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("SkyBlueFlower", new BlockInfo("SkyBlueFlower", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("AbigailsFlower", new BlockInfo("AbigailsFlower", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("JungleRose", new BlockInfo("JungleRose", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("Vines", new BlockInfo("Vines", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("JungleVines", new BlockInfo("JungleVines", Hardness: 0f, IsSolid: false, CanPlace: false));
        // Vanilla Main.tileRope climbable tiles (Rope/Chain/VineRope/SilkRope/WebRope/Streamers).
        foreach (var rope in RopeRules.RopeDefinitions)
            mod.AddBlock(rope.BlockId, new BlockInfo(rope.BlockId, Hardness: 0f, IsSolid: false));
        mod.AddBlock("Larva", new BlockInfo("Larva", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("HallowedPlants", new BlockInfo("HallowedPlants", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("MushroomPlants", new BlockInfo("MushroomPlants", Hardness: 0f, IsSolid: false, CanPlace: false, BiomeAffiliation: "Mushroom"));
        mod.AddBlock("GoldenPlatform", new BlockInfo("GoldenPlatform", Hardness: 0.4f, IsSolid: false));
        // Vanilla TileID 733 Radio Thing monolith (placed by ItemID 5113 DontStarveShaderItem).
        mod.AddBlock("RadioThingMonolith", new BlockInfo("RadioThingMonolith", Hardness: 2.0f));
        mod.AddBlock("Pearlstone", new BlockInfo("Pearlstone", Hardness: 2.0f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("Pearlsand", new BlockInfo("Pearlsand", Hardness: 0.3f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("HallowedGrass", new BlockInfo("HallowedGrass", Hardness: 0.6f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("CorruptGrass", new BlockInfo("CorruptGrass", Hardness: 0.6f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("CrimsonGrass", new BlockInfo("CrimsonGrass", Hardness: 0.6f, BiomeAffiliation: "Crimson"));
        foreach (string evilPlant in new[]
                 {
                     "CorruptPlants", "CorruptThorns", "CorruptVines",
                     "CrimsonPlants", "CrimsonThorns", "CrimsonVines",
                 })
            mod.AddBlock(evilPlant, new BlockInfo(evilPlant, Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("ShimmerBlock", new BlockInfo("ShimmerBlock", Hardness: 2.0f, BiomeAffiliation: "Aether"));
        mod.AddBlock("GrayBrick", new BlockInfo("GrayBrick", Hardness: 2.0f));
        mod.AddBlock("RedBrick", new BlockInfo("RedBrick", Hardness: 2.0f));
        mod.AddBlock("CopperBrick", new BlockInfo("CopperBrick", Hardness: 2.0f));
        mod.AddBlock("SilverBrick", new BlockInfo("SilverBrick", Hardness: 2.0f));
        mod.AddBlock("GoldBrick", new BlockInfo("GoldBrick", Hardness: 2.0f));
        mod.AddBlock("TinBrick", new BlockInfo("TinBrick", Hardness: 2.0f));
        mod.AddBlock("TungstenBrick", new BlockInfo("TungstenBrick", Hardness: 2.0f));
        mod.AddBlock("PlatinumBrick", new BlockInfo("PlatinumBrick", Hardness: 2.0f));
        mod.AddBlock("IronBrick", new BlockInfo("IronBrick", Hardness: 2.0f));
        mod.AddBlock("LeadBrick", new BlockInfo("LeadBrick", Hardness: 2.0f));
        mod.AddBlock("ObsidianBrick", new BlockInfo("ObsidianBrick", Hardness: 2.0f));
        mod.AddBlock("HellstoneBrick", new BlockInfo("HellstoneBrick", Hardness: 2.0f));
        mod.AddBlock("SnowBrick", new BlockInfo("SnowBrick", Hardness: 2.0f));
        mod.AddBlock("IceBrick", new BlockInfo("IceBrick", Hardness: 2.0f));
        mod.AddBlock("SandstoneBrick", new BlockInfo("SandstoneBrick", Hardness: 2.0f));
        mod.AddBlock("PearlstoneBrick", new BlockInfo("PearlstoneBrick", Hardness: 2.0f));
        mod.AddBlock("EbonstoneBrick", new BlockInfo("EbonstoneBrick", Hardness: 2.0f));
        mod.AddBlock("MudstoneBlock", new BlockInfo("MudstoneBlock", Hardness: 2.0f));
        mod.AddBlock("CobaltBrick", new BlockInfo("CobaltBrick", Hardness: 2.0f));
        mod.AddBlock("MythrilBrick", new BlockInfo("MythrilBrick", Hardness: 2.0f));
        mod.AddBlock("AdamantiteBeam", new BlockInfo("AdamantiteBeam", Hardness: 2.0f));
        mod.AddBlock("PalladiumColumn", new BlockInfo("PalladiumColumn", Hardness: 2.0f));
        mod.AddBlock("BubblegumBlock", new BlockInfo("BubblegumBlock", Hardness: 2.0f));
        mod.AddBlock("TitanstoneBlock", new BlockInfo("TitanstoneBlock", Hardness: 2.0f));
        mod.AddBlock("LunarBrick", new BlockInfo("LunarBrick", Hardness: 2.0f));
        mod.AddBlock("CrystalBlock", new BlockInfo("CrystalBlock", Hardness: 2.0f));
        mod.AddBlock("AshBlock", new BlockInfo("AshBlock", Hardness: 2.0f));
        mod.AddBlock("EbonsandBlock", new BlockInfo("EbonsandBlock", Hardness: 2.0f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("IridescentBrick", new BlockInfo("IridescentBrick", Hardness: 2.0f));
        mod.AddBlock("DemoniteBrick", new BlockInfo("DemoniteBrick", Hardness: 2.0f));
        mod.AddBlock("CandyCaneBlock", new BlockInfo("CandyCaneBlock", Hardness: 2.0f));
        mod.AddBlock("GreenCandyCaneBlock", new BlockInfo("GreenCandyCaneBlock", Hardness: 2.0f));
        mod.AddBlock("RainbowBrick", new BlockInfo("RainbowBrick", Hardness: 2.0f));
        mod.AddBlock("Cloud", new BlockInfo("Cloud", Hardness: 2.0f));
        mod.AddBlock("SlimeBlock", new BlockInfo("SlimeBlock", Hardness: 2.0f));
        mod.AddBlock("RainCloud", new BlockInfo("RainCloud", Hardness: 2.0f));
        mod.AddBlock("BoneBlock", new BlockInfo("BoneBlock", Hardness: 2.0f));
        mod.AddBlock("FrozenSlimeBlock", new BlockInfo("FrozenSlimeBlock", Hardness: 2.0f));
        mod.AddBlock("AsphaltBlock", new BlockInfo("AsphaltBlock", Hardness: 2.0f));
        mod.AddBlock("SunplateBlock", new BlockInfo("SunplateBlock", Hardness: 2.0f));
        mod.AddBlock("CrimsandBlock", new BlockInfo("CrimsandBlock", Hardness: 2.0f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("AmethystGemsparkBlock", new BlockInfo("AmethystGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("TopazGemsparkBlock", new BlockInfo("TopazGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("SapphireGemsparkBlock", new BlockInfo("SapphireGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("EmeraldGemsparkBlock", new BlockInfo("EmeraldGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("RubyGemsparkBlock", new BlockInfo("RubyGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("DiamondGemsparkBlock", new BlockInfo("DiamondGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("AmberGemsparkBlock", new BlockInfo("AmberGemsparkBlock", Hardness: 2.0f));
        mod.AddBlock("StoneSlab", new BlockInfo("StoneSlab", Hardness: 2.0f));
        mod.AddBlock("SandstoneSlab", new BlockInfo("SandstoneSlab", Hardness: 2.0f));
        mod.AddBlock("CopperPlating", new BlockInfo("CopperPlating", Hardness: 2.0f));
        mod.AddBlock("CoralstoneBlock", new BlockInfo("CoralstoneBlock", Hardness: 2.0f));
        mod.AddBlock("TinPlating", new BlockInfo("TinPlating", Hardness: 2.0f));
        mod.AddBlock("WaterfallBlock", new BlockInfo("WaterfallBlock", Hardness: 2.0f));
        mod.AddBlock("LavafallBlock", new BlockInfo("LavafallBlock", Hardness: 2.0f));
        mod.AddBlock("ConfettiBlock", new BlockInfo("ConfettiBlock", Hardness: 2.0f));
        mod.AddBlock("ConfettiBlockBlack", new BlockInfo("ConfettiBlockBlack", Hardness: 2.0f));
        mod.AddBlock("HoneyfallBlock", new BlockInfo("HoneyfallBlock", Hardness: 2.0f));
        mod.AddBlock("Marble", new BlockInfo("Marble", Hardness: 2.0f));
        mod.AddBlock("Granite", new BlockInfo("Granite", Hardness: 2.0f));
        mod.AddBlock("PinkSlimeBlock", new BlockInfo("PinkSlimeBlock", Hardness: 2.0f));
        mod.AddBlock("SandFallBlock", new BlockInfo("SandFallBlock", Hardness: 2.0f));
        mod.AddBlock("SnowFallBlock", new BlockInfo("SnowFallBlock", Hardness: 2.0f));
        mod.AddBlock("SnowCloudBlock", new BlockInfo("SnowCloudBlock", Hardness: 2.0f));
        mod.AddBlock("LavaCloud", new BlockInfo("LavaCloud", Hardness: 2.0f));
        mod.AddBlock("StarCloud", new BlockInfo("StarCloud", Hardness: 2.0f));
        mod.AddBlock("RainbowCloud", new BlockInfo("RainbowCloud", Hardness: 2.0f));
        mod.AddBlock("SiltBlock", new BlockInfo("SiltBlock", Hardness: 2.0f));
        mod.AddBlock("RedStucco", new BlockInfo("RedStucco", Hardness: 2.0f));
        mod.AddBlock("YellowStucco", new BlockInfo("YellowStucco", Hardness: 2.0f));
        mod.AddBlock("GreenStucco", new BlockInfo("GreenStucco", Hardness: 2.0f));
        mod.AddBlock("GrayStucco", new BlockInfo("GrayStucco", Hardness: 2.0f));
        mod.AddBlock("LivingFireBlock", new BlockInfo("LivingFireBlock", Hardness: 2.0f));
        mod.AddBlock("LivingCursedFireBlock", new BlockInfo("LivingCursedFireBlock", Hardness: 2.0f));
        mod.AddBlock("LivingDemonFireBlock", new BlockInfo("LivingDemonFireBlock", Hardness: 2.0f));
        mod.AddBlock("LivingFrostFireBlock", new BlockInfo("LivingFrostFireBlock", Hardness: 2.0f));
        mod.AddBlock("LivingIchorBlock", new BlockInfo("LivingIchorBlock", Hardness: 2.0f));
        mod.AddBlock("LivingUltrabrightFireBlock", new BlockInfo("LivingUltrabrightFireBlock", Hardness: 2.0f));
        mod.AddBlock("ActiveStoneBlock", new BlockInfo("ActiveStoneBlock", Hardness: 2.0f));
        mod.AddBlock("InactiveStoneBlock", new BlockInfo("InactiveStoneBlock", Hardness: 2.0f));
        mod.AddBlock("CorruptSandstone", new BlockInfo("CorruptSandstone", Hardness: 2.0f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("CrimsonSandstone", new BlockInfo("CrimsonSandstone", Hardness: 2.0f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("HallowSandstone", new BlockInfo("HallowSandstone", Hardness: 2.0f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("CorruptHardenedSand", new BlockInfo("CorruptHardenedSand", Hardness: 1.2f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("CrimsonHardenedSand", new BlockInfo("CrimsonHardenedSand", Hardness: 1.2f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("HallowHardenedSand", new BlockInfo("HallowHardenedSand", Hardness: 1.2f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("LesionBlock", new BlockInfo("LesionBlock", Hardness: 2.0f));
        mod.AddBlock("TeamBlockRed", new BlockInfo("TeamBlockRed", Hardness: 2.0f));
        mod.AddBlock("TeamBlockPink", new BlockInfo("TeamBlockPink", Hardness: 2.0f));
        mod.AddBlock("TeamBlockWhite", new BlockInfo("TeamBlockWhite", Hardness: 2.0f));
        mod.AddBlock("PineTreeBlock", new BlockInfo("PineTreeBlock", Hardness: 2.0f));
        mod.AddBlock("EbonwoodPlatform", new BlockInfo("EbonwoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("RichMahoganyPlatform", new BlockInfo("RichMahoganyPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("PearlwoodPlatform", new BlockInfo("PearlwoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("BonePlatform", new BlockInfo("BonePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("ShadewoodPlatform", new BlockInfo("ShadewoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("BlueBrickPlatform", new BlockInfo("BlueBrickPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("PinkBrickPlatform", new BlockInfo("PinkBrickPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("GreenBrickPlatform", new BlockInfo("GreenBrickPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MetalShelf", new BlockInfo("MetalShelf", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("BrassShelf", new BlockInfo("BrassShelf", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("WoodShelf", new BlockInfo("WoodShelf", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("DungeonShelf", new BlockInfo("DungeonShelf", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("ObsidianPlatform", new BlockInfo("ObsidianPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("GlassPlatform", new BlockInfo("GlassPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("PumpkinPlatform", new BlockInfo("PumpkinPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SpookyPlatform", new BlockInfo("SpookyPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("PalmWoodPlatform", new BlockInfo("PalmWoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MushroomPlatform", new BlockInfo("MushroomPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("BorealWoodPlatform", new BlockInfo("BorealWoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SlimePlatform", new BlockInfo("SlimePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SteampunkPlatform", new BlockInfo("SteampunkPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SkywarePlatform", new BlockInfo("SkywarePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("LivingWoodPlatform", new BlockInfo("LivingWoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("HoneyPlatform", new BlockInfo("HoneyPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("CactusPlatform", new BlockInfo("CactusPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MartianPlatform", new BlockInfo("MartianPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MeteoritePlatform", new BlockInfo("MeteoritePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("GranitePlatform", new BlockInfo("GranitePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MarblePlatform", new BlockInfo("MarblePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SpiderPlatform", new BlockInfo("SpiderPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("LesionPlatform", new BlockInfo("LesionPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("MarbleBlock", new BlockInfo("MarbleBlock", Hardness: 2.0f));
        mod.AddBlock("GraniteBlock", new BlockInfo("GraniteBlock", Hardness: 2.0f));
        mod.AddBlock("SpiderBlock", new BlockInfo("SpiderBlock", Hardness: 2.0f));
        mod.AddBlock("ChlorophyteBrick", new BlockInfo("ChlorophyteBrick", Hardness: 2.0f));
        mod.AddBlock("CrimtaneBrick", new BlockInfo("CrimtaneBrick", Hardness: 2.0f));
        mod.AddBlock("ShroomitePlating", new BlockInfo("ShroomitePlating", Hardness: 2.0f));
        mod.AddBlock("CrimstoneBrick", new BlockInfo("CrimstoneBrick", Hardness: 2.0f));
        mod.AddBlock("SmoothSandstone", new BlockInfo("SmoothSandstone", Hardness: 2.0f));
        mod.AddBlock("SolarBrick", new BlockInfo("SolarBrick", Hardness: 2.0f));
        mod.AddBlock("VortexBrick", new BlockInfo("VortexBrick", Hardness: 2.0f));
        mod.AddBlock("NebulaBrick", new BlockInfo("NebulaBrick", Hardness: 2.0f));
        mod.AddBlock("StardustBrick", new BlockInfo("StardustBrick", Hardness: 2.0f));
        mod.AddBlock("GoldStarryGlassBlock", new BlockInfo("GoldStarryGlassBlock", Hardness: 2.0f));
        mod.AddBlock("BlueStarryGlassBlock", new BlockInfo("BlueStarryGlassBlock", Hardness: 2.0f));
        mod.AddBlock("AmethystStoneBlock", new BlockInfo("AmethystStoneBlock", Hardness: 2.0f));
        mod.AddBlock("TopazStoneBlock", new BlockInfo("TopazStoneBlock", Hardness: 2.0f));
        mod.AddBlock("SapphireStoneBlock", new BlockInfo("SapphireStoneBlock", Hardness: 2.0f));
        mod.AddBlock("EmeraldStoneBlock", new BlockInfo("EmeraldStoneBlock", Hardness: 2.0f));
        mod.AddBlock("RubyStoneBlock", new BlockInfo("RubyStoneBlock", Hardness: 2.0f));
        mod.AddBlock("DiamondStoneBlock", new BlockInfo("DiamondStoneBlock", Hardness: 2.0f));
        mod.AddBlock("AmberStoneBlock", new BlockInfo("AmberStoneBlock", Hardness: 2.0f));
        mod.AddBlock("ShimmerBrick", new BlockInfo("ShimmerBrick", Hardness: 2.0f));
        mod.AddBlock("FallenStarBlock", new BlockInfo("FallenStarBlock", Hardness: 2.0f));
        mod.AddBlock("HallowedBrick", new BlockInfo("HallowedBrick", Hardness: 2.0f));
        mod.AddBlock("GothicBrick", new BlockInfo("GothicBrick", Hardness: 2.0f));
        mod.AddBlock("OfficeBlock", new BlockInfo("OfficeBlock", Hardness: 2.0f));
        mod.AddBlock("ForbiddenBlock", new BlockInfo("ForbiddenBlock", Hardness: 2.0f));
        mod.AddBlock("WaterBlock", new BlockInfo("WaterBlock", Hardness: 2.0f));
        mod.AddBlock("LunarBlockSolar", new BlockInfo("LunarBlockSolar", Hardness: 2.0f));
        mod.AddBlock("LunarBlockVortex", new BlockInfo("LunarBlockVortex", Hardness: 2.0f));
        mod.AddBlock("LunarBlockNebula", new BlockInfo("LunarBlockNebula", Hardness: 2.0f));
        mod.AddBlock("LunarBlockStardust", new BlockInfo("LunarBlockStardust", Hardness: 2.0f));
        mod.AddBlock("CrystalPlatform", new BlockInfo("CrystalPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("LihzahrdPlatform", new BlockInfo("LihzahrdPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("FleshPlatform", new BlockInfo("FleshPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("FrozenPlatform", new BlockInfo("FrozenPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("StonePlatform", new BlockInfo("StonePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("AshWoodPlatform", new BlockInfo("AshWoodPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("CloudPlatform", new BlockInfo("CloudPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("DemonitePlatform", new BlockInfo("DemonitePlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("SnowPlatform", new BlockInfo("SnowPlatform", Hardness: 0.4f, IsSolid: false));
        mod.AddBlock("PinePlatform", new BlockInfo("PinePlatform", Hardness: 0.4f, IsSolid: false));

        // Vanilla 1.4.6.2 terrain overhaul blocks (appended after legacy palette).
        mod.AddBlock("JungleGrass", new BlockInfo("JungleGrass", Hardness: 0.6f, BiomeAffiliation: "Jungle"));
        mod.AddBlock("MushroomGrass", new BlockInfo("MushroomGrass", Hardness: 0.6f, BiomeAffiliation: "Mushroom"));
        mod.AddBlock("AshGrass", new BlockInfo("AshGrass", Hardness: 0.8f));
        mod.AddBlock("AshPlants", new BlockInfo("AshPlants", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("HellstoneOre", new BlockInfo("HellstoneOre", Hardness: 4.0f));
        mod.AddBlock("ClayBlock", new BlockInfo("ClayBlock", Hardness: 0.6f));
        mod.AddBlock("SlushBlock", new BlockInfo("SlushBlock", Hardness: 0.5f, BiomeAffiliation: "Snow"));
        mod.AddBlock("HardenedSand", new BlockInfo("HardenedSand", Hardness: 1.2f, BiomeAffiliation: "Desert"));
        mod.AddBlock("HiveBlock", new BlockInfo("HiveBlock", Hardness: 1.2f, BiomeAffiliation: "Jungle"));
        mod.AddBlock("TinOre", new BlockInfo("TinOre", Hardness: 2.5f));
        mod.AddBlock("LeadOre", new BlockInfo("LeadOre", Hardness: 2.5f));
        mod.AddBlock("TungstenOre", new BlockInfo("TungstenOre", Hardness: 2.5f));
        mod.AddBlock("PlatinumOre", new BlockInfo("PlatinumOre", Hardness: 2.5f));
        mod.AddBlock("DemoniteOre", new BlockInfo("DemoniteOre", Hardness: 3.0f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("CrimtaneOre", new BlockInfo("CrimtaneOre", Hardness: 3.0f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("CactusBlock", new BlockInfo("CactusBlock", Hardness: 0.7f, BiomeAffiliation: "Desert"));
        mod.AddBlock("LifeCrystalBlock", new BlockInfo("LifeCrystalBlock", Hardness: 1.8f, CanPlace: false));
        mod.AddBlock("GlowingMushroomBlock", new BlockInfo("GlowingMushroomBlock", Hardness: 0.5f, BiomeAffiliation: "Mushroom", CanPlace: false));
        mod.AddBlock("BorealTrunk", new BlockInfo("BorealTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("MahoganyTrunk", new BlockInfo("MahoganyTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("PalmTrunk", new BlockInfo("PalmTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("EbonwoodTrunk", new BlockInfo("EbonwoodTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("ShadewoodTrunk", new BlockInfo("ShadewoodTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("AshTrunk", new BlockInfo("AshTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("PearlwoodTrunk", new BlockInfo("PearlwoodTrunk", Hardness: 1.2f, CanPlace: false));
        mod.AddBlock("CobwebBlock", new BlockInfo("CobwebBlock", Hardness: 0.1f, IsSolid: false));
        // Vanilla TileID 314/315/316 minecart rails: non-solid placeable track voxels.
        mod.AddBlock("MinecartTrack", new BlockInfo("MinecartTrack", Hardness: 0.5f, IsSolid: false));
        mod.AddBlock("PressureTrack", new BlockInfo("PressureTrack", Hardness: 0.5f, IsSolid: false));
        mod.AddBlock("BoosterTrack", new BlockInfo("BoosterTrack", Hardness: 0.5f, IsSolid: false));
        // Vanilla Echo Block (TileID 541): full solid block, hidden unless echo sight is active.
        mod.AddBlock("EchoBlock", new BlockInfo("EchoBlock", Hardness: 2.0f));

        // Vanilla TileID.Sets.Moss tiles (11 colors): full solid blocks that spread over Stone.
        foreach (string moss in new[]
                 {
                     "GreenMoss", "BrownMoss", "RedMoss", "BlueMoss", "PurpleMoss",
                     "LavaMoss", "KryptonMoss", "XenonMoss", "ArgonMoss", "VioletMoss", "RainbowMoss",
                 })
            mod.AddBlock(moss, new BlockInfo(moss, Hardness: 0.6f));
        // Vanilla TileID.Sets.MossBrick conversion counterparts: mined moss bricks drop GrayBrick.
        foreach (string mossBrick in new[]
                 {
                     "GreenMossBrick", "BrownMossBrick", "RedMossBrick", "BlueMossBrick",
                     "PurpleMossBrick", "LavaMossBrick", "KryptonMossBrick", "XenonMossBrick",
                     "ArgonMossBrick", "VioletMossBrick", "RainbowMossBrick",
                 })
            mod.AddBlock(mossBrick, new BlockInfo(mossBrick, Hardness: 2.0f));
        // Vanilla TileID 184 LongMoss cutout fronds (generated by 1/6 adjacent moss growth).
        mod.AddBlock("LongMoss", new BlockInfo("LongMoss", Hardness: 0f, IsSolid: false, CanPlace: false));
        // Vanilla crafted moss blocks (TileID 687..692), placed from LavaMossBlock..RainbowMossBlock.
        foreach (string mossBlock in new[]
                 {
                     "LavaMossBlock", "ArgonMossBlock", "KryptonMossBlock", "XenonMossBlock",
                     "VioletMossBlock", "RainbowMossBlock",
                 })
            mod.AddBlock(mossBlock, new BlockInfo(mossBlock, Hardness: 2.0f));
        // Vanilla Chlorophyte Ore (TileID 211): Hardmode-only 200%-pickaxe ore that grows through Mud.
        mod.AddBlock("ChlorophyteOre", new BlockInfo("ChlorophyteOre", Hardness: 4.0f));
        // Vanilla alchemy herbs (TileIDs 82 Immature / 83 Mature / 84 Blooming), 7 styles.
        foreach (string herb in new[]
                 {
                     "Daybloom", "Moonglow", "Blinkroot", "Deathweed",
                     "Waterleaf", "Fireblossom", "Shiverthorn",
                 })
            foreach (string suffix in new[] { "Immature", "Mature", "Blooming" })
                mod.AddBlock(herb + suffix,
                    new BlockInfo(herb + suffix, Hardness: 0f, IsSolid: false, CanPlace: false));

        // Vanilla TileID 477/492 mowed GolfGrass/GolfGrassHallowed and TileID 661/662
        // Corrupt/CrimsonJungleGrass, plus TileID 69 JungleThorns and 655 PlanteraThorns.
        mod.AddBlock("GolfGrass", new BlockInfo("GolfGrass", Hardness: 0.6f, BiomeAffiliation: "Forest"));
        mod.AddBlock("GolfGrassHallowed", new BlockInfo("GolfGrassHallowed", Hardness: 0.6f, BiomeAffiliation: "Hallow"));
        mod.AddBlock("CorruptJungleGrass", new BlockInfo("CorruptJungleGrass", Hardness: 0.6f, BiomeAffiliation: "Corruption"));
        mod.AddBlock("CrimsonJungleGrass", new BlockInfo("CrimsonJungleGrass", Hardness: 0.6f, BiomeAffiliation: "Crimson"));
        mod.AddBlock("JungleThorns", new BlockInfo("JungleThorns", Hardness: 0f, IsSolid: false, CanPlace: false));
        mod.AddBlock("PlanteraThorns", new BlockInfo("PlanteraThorns", Hardness: 0f, IsSolid: false, CanPlace: false));

        // Vanilla common saplings (TileIDs 20/590/595/615) rendered as 2-voxel tall cutouts.
        foreach (string sapling in new[]
                 {
                     "ForestSapling", "SnowSapling", "JungleSapling", "CorruptSapling",
                     "CrimsonSapling", "HallowedSapling", "PalmSapling", "PalmHallowedSapling",
                     "PalmCrimsonSapling", "PalmCorruptSapling", "AshSapling",
                     "TopazGemSapling", "AmethystGemSapling", "SapphireGemSapling",
                     "EmeraldGemSapling", "RubyGemSapling", "DiamondGemSapling",
                     "AmberGemSapling", "SakuraSapling", "WillowSapling",
                 })
            mod.AddBlock(sapling, new BlockInfo(sapling, Hardness: 0f, IsSolid: false, CanPlace: false));

        // Vanilla gem tree (TileIDs 583..589) and vanity tree (596/616) trunk/foliage cubes.
        foreach (string trunk in new[]
                 {
                     "TopazGemTreeTrunk", "AmethystGemTreeTrunk", "SapphireGemTreeTrunk",
                     "EmeraldGemTreeTrunk", "RubyGemTreeTrunk", "DiamondGemTreeTrunk",
                     "AmberGemTreeTrunk", "SakuraTrunk", "WillowTrunk",
                 })
            mod.AddBlock(trunk, new BlockInfo(trunk, Hardness: 1.2f, CanPlace: false));
        foreach (string leaves in new[]
                 {
                     "TopazGemTreeLeaves", "AmethystGemTreeLeaves", "SapphireGemTreeLeaves",
                     "EmeraldGemTreeLeaves", "RubyGemTreeLeaves", "DiamondGemTreeLeaves",
                     "AmberGemTreeLeaves", "SakuraLeaves", "WillowLeaves",
                 })
            mod.AddBlock(leaves, new BlockInfo(leaves, Hardness: 0.1f, CanPlace: false));
    }
}
