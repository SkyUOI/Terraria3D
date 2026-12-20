using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining simple main-table craftable items: tools, accessories, vanity, consumables, minecarts,
/// sensors, mechanisms and supporting items as Block/Material/Tool/Accessory/Vanity/Weapon placeholders
/// with original Items.json names and Item_*.png icons until Player.cs integration.
/// </summary>
internal static class VanillaRemainingMainRecipeItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("BlueWrench", new ItemType(DisplayName: "Blue Wrench", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("GreenWrench", new ItemType(DisplayName: "Green Wrench", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("MarshmallowonaStick", new ItemType(DisplayName: "Marshmallow on a Stick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LifeFruit", new ItemType(DisplayName: "Life Fruit", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SpectrePaintbrush", new ItemType(DisplayName: "Spectre Paintbrush", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("SpectrePaintRoller", new ItemType(DisplayName: "Spectre Paint Roller", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("SpectrePaintScraper", new ItemType(DisplayName: "Spectre Paint Scraper", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("BugNet", new ItemType(DisplayName: "Bug Net", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("Minecart", new ItemType(DisplayName: "Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("BottomlessBucket", new ItemType(DisplayName: "Bottomless Water Bucket", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("SuperAbsorbantSponge", new ItemType(DisplayName: "Super Absorbant Sponge", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("MagicWaterDropper", new ItemType(DisplayName: "Magic Water Dropper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MagicLavaDropper", new ItemType(DisplayName: "Magic Lava Dropper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MagicHoneyDropper", new ItemType(DisplayName: "Magic Honey Dropper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmptyDropper", new ItemType(DisplayName: "Empty Dropper", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BrownString", new ItemType(DisplayName: "Brown String", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("RainbowString", new ItemType(DisplayName: "Rainbow String", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("WireKite", new ItemType(DisplayName: "The Grand Design", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("YellowWrench", new ItemType(DisplayName: "Yellow Wrench", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("MulticolorWrench", new ItemType(DisplayName: "Multicolor Wrench", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("LogicSensor_Water", new ItemType(DisplayName: "Liquid Sensor (Water)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Lava", new ItemType(DisplayName: "Liquid Sensor (Lava)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Honey", new ItemType(DisplayName: "Liquid Sensor (Honey)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Liquid", new ItemType(DisplayName: "Liquid Sensor (Any)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonTiedPink", new ItemType(DisplayName: "Silly Tied Balloon (Pink)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonTiedPurple", new ItemType(DisplayName: "Silly Tied Balloon (Purple)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonTiedGreen", new ItemType(DisplayName: "Silly Tied Balloon (Green)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PartyBundleOfBalloonTile", new ItemType(DisplayName: "Silly Tied Bundle of Balloons", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MagicSandDropper", new ItemType(DisplayName: "Magic Sand Dropper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GolfBall", new ItemType(DisplayName: "Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MaidHead", new ItemType(DisplayName: "Maid Bonnet", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("MaidShirt", new ItemType(DisplayName: "Maid Dress", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("MaidPants", new ItemType(DisplayName: "Maid Shoes", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("VoidLens", new ItemType(DisplayName: "Void Bag", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("GolfBallDyedBlack", new ItemType(DisplayName: "Black Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedBlue", new ItemType(DisplayName: "Blue Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedBrown", new ItemType(DisplayName: "Brown Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedCyan", new ItemType(DisplayName: "Cyan Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedGreen", new ItemType(DisplayName: "Green Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedLimeGreen", new ItemType(DisplayName: "Lime Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedOrange", new ItemType(DisplayName: "Orange Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedPink", new ItemType(DisplayName: "Pink Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedPurple", new ItemType(DisplayName: "Purple Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedRed", new ItemType(DisplayName: "Red Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedSkyBlue", new ItemType(DisplayName: "Sky Blue Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedTeal", new ItemType(DisplayName: "Teal Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedViolet", new ItemType(DisplayName: "Violet Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfBallDyedYellow", new ItemType(DisplayName: "Yellow Golf Ball", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MagicConch", new ItemType(DisplayName: "Magic Conch", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldGoldfish", new ItemType(DisplayName: "Gold Goldfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldGoldfishBowl", new ItemType(DisplayName: "Gold Fish Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaMoss", new ItemType(DisplayName: "Lava Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Pupfish", new ItemType(DisplayName: "Pupfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("KryptonMoss", new ItemType(DisplayName: "Krypton Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("XenonMoss", new ItemType(DisplayName: "Xenon Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ArgonMoss", new ItemType(DisplayName: "Argon Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PupfishBowl", new ItemType(DisplayName: "Pupfish Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WhitePearl", new ItemType(DisplayName: "White Pearl", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlackPearl", new ItemType(DisplayName: "Black Pearl", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AmethystMinecart", new ItemType(DisplayName: "Amethyst Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("TopazMinecart", new ItemType(DisplayName: "Topaz Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("SapphireMinecart", new ItemType(DisplayName: "Sapphire Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("EmeraldMinecart", new ItemType(DisplayName: "Emerald Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("RubyMinecart", new ItemType(DisplayName: "Ruby Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("DiamondMinecart", new ItemType(DisplayName: "Diamond Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("AmberMinecart", new ItemType(DisplayName: "Amber Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("BeetleMinecart", new ItemType(DisplayName: "Beetle Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("LuckPotionLesser", new ItemType(DisplayName: "Lesser Luck Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "LesserLucky", BuffDuration: 300f)); // ItemID 4477 buff 257, 18000 ticks = +0.1 luck
        mod.AddItem("LuckPotion", new ItemType(DisplayName: "Luck Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Lucky", BuffDuration: 600f)); // ItemID 4478 buff 257, 36000 ticks = +0.2 luck
        mod.AddItem("LuckPotionGreater", new ItemType(DisplayName: "Greater Luck Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "GreaterLucky", BuffDuration: 900f)); // ItemID 4479 buff 257, 54000 ticks = +0.3 luck
        mod.AddItem("SuperHeroCostume", new ItemType(DisplayName: "Superhero Costume", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("SuperHeroTights", new ItemType(DisplayName: "Superhero Tights", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("CoffinMinecart", new ItemType(DisplayName: "Coffin Minecart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("DontHurtCrittersBook", new ItemType(DisplayName: "Guide to Critter Companionship", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FireproofBugNet", new ItemType(DisplayName: "Lavaproof Bug Net", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("PotionOfReturn", new ItemType(DisplayName: "Potion of Return", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 4870 recall home + one round-trip return portal
        mod.AddItem("WilsonBeardShort", new ItemType(DisplayName: "Gentleman's Beard", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("WilsonBeardLong", new ItemType(DisplayName: "Gentleman's Long Beard", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("WilsonBeardMagnificent", new ItemType(DisplayName: "Gentleman's Magnificent Beard", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("FartMinecart", new ItemType(DisplayName: "Fart Kart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("VioletMoss", new ItemType(DisplayName: "Neon Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowMoss", new ItemType(DisplayName: "Helium Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Flymeal", new ItemType(DisplayName: "Flymeal", Category: ItemCategory.Weapon, MaxStack: 999));
        mod.AddItem("ResplendentDessert", new ItemType(DisplayName: "Resplendent Dessert", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("StinkbugHousingBlocker", new ItemType(DisplayName: "Stinkbug Blocker", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StinkbugHousingBlockerEcho", new ItemType(DisplayName: "Ghostly Stinkbug Blocker", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FishingBobber", new ItemType(DisplayName: "Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingStar", new ItemType(DisplayName: "Glowing Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingLava", new ItemType(DisplayName: "Lava Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingKrypton", new ItemType(DisplayName: "Krypton Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingXenon", new ItemType(DisplayName: "Xenon Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingArgon", new ItemType(DisplayName: "Argon Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingViolet", new ItemType(DisplayName: "Neon Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("FishingBobberGlowingRainbow", new ItemType(DisplayName: "Helium Moss Fishing Bobber", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("TerraFartMinecart", new ItemType(DisplayName: "Terra Fart Kart", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("HoneyAbsorbantSponge", new ItemType(DisplayName: "Honey Absorbant Sponge", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("UltraAbsorbantSponge", new ItemType(DisplayName: "Ultra Absorbant Sponge", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("DontHurtNatureBook", new ItemType(DisplayName: "Guide to Environmental Preservation", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("DontHurtComboBook", new ItemType(DisplayName: "Guide to Peaceful Coexistence", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("MechdusaSummon", new ItemType(DisplayName: "Ocram's Razor", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BottomlessShimmerBucket", new ItemType(DisplayName: "Bottomless Shimmer Bucket", Category: ItemCategory.Tool, MaxStack: 999));
        mod.AddItem("ShellphoneDummy", new ItemType(DisplayName: "Shellphone", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Fertilizer", new ItemType(DisplayName: "Fertilizer", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DeadCellsBeheadedHead", new ItemType(DisplayName: "The Beheaded's Head", Category: ItemCategory.Vanity, MaxStack: 999));
        mod.AddItem("LifeFruitHealingPotion", new ItemType(DisplayName: "Jungle Juice", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 60f, HealAmount: 180)); // ItemID 5496 healLife 180
        mod.AddItem("PufferfishPet", new ItemType(DisplayName: "Puffer Shrimp", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ChippysWings", new ItemType(DisplayName: "Chippy's Cloak", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("ScryingOrb", new ItemType(DisplayName: "Scrying Orb", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HeroicisWings", new ItemType(DisplayName: "Heroicis' Wings", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("HeroicisWingsInactive", new ItemType(DisplayName: "Heroicis' Wings (Inactive)", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldMinionCattiva", new ItemType(DisplayName: "Cattiva", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldMinionFoxsparks", new ItemType(DisplayName: "Foxparks", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldPetChillet", new ItemType(DisplayName: "Chillet", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldPetChilletIgnis", new ItemType(DisplayName: "Chillet Ignis", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldDigtoise", new ItemType(DisplayName: "Digtoise", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ChippysWingsInactive", new ItemType(DisplayName: "Chippy's Cloak (Inactive)", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DamagingSpikeBlock", new ItemType(DisplayName: "Sharp Spike Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalworldMinionTrustyCattiva", new ItemType(DisplayName: "Trusty Cattiva", Category: ItemCategory.Weapon, MaxStack: 999));
        mod.AddItem("PalworldMinionTrustyFoxsparks", new ItemType(DisplayName: "Trusty Foxparks", Category: ItemCategory.Weapon, MaxStack: 999));
        mod.AddItem("PalworldMountTrustyChillet", new ItemType(DisplayName: "Trusty Chillet", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("PalworldMountTrustyChilletIgnis", new ItemType(DisplayName: "Trusty Chillet Ignis", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("PalworldTrustyDigtoise", new ItemType(DisplayName: "Trusty Digtoise", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("OldStyleParkourBook", new ItemType(DisplayName: "Guide to Old World Parkour", Category: ItemCategory.Accessory, MaxStack: 999));
        mod.AddItem("PalworldLittleKinshipPeach", new ItemType(DisplayName: "Little Kinship Peach", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PalworldKinshipPeach", new ItemType(DisplayName: "Kinship Peach", Category: ItemCategory.Material, MaxStack: 999));
    }
}
