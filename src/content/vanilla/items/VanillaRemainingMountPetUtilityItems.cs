using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining mount/pet summon items, utility tools and consumable crafting materials with original
/// Items.json names and Item_*.png icons. Accessory/Tool/Material placeholders until integration.
/// </summary>
internal static class VanillaRemainingMountPetUtilityItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Carrot", new ItemType(DisplayName: "Carrot", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Fish", new ItemType(DisplayName: "Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Clentaminator", new ItemType(DisplayName: "Clentaminator", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("GreenSolution", new ItemType(DisplayName: "Green Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlueSolution", new ItemType(DisplayName: "Blue Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PurpleSolution", new ItemType(DisplayName: "Purple Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DarkBlueSolution", new ItemType(DisplayName: "Dark Blue Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedSolution", new ItemType(DisplayName: "Red Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Paintbrush", new ItemType(DisplayName: "Paintbrush", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("PaintRoller", new ItemType(DisplayName: "Paint Roller", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("PaintScraper", new ItemType(DisplayName: "Paint Scraper", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("TealMushroom", new ItemType(DisplayName: "Teal Mushroom", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GreenMushroom", new ItemType(DisplayName: "Green Mushroom", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlueBerries", new ItemType(DisplayName: "Blue Berries", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LimeKelp", new ItemType(DisplayName: "Lime Kelp", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PinkPricklyPear", new ItemType(DisplayName: "Pink Prickly Pear", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("OrangeBloodroot", new ItemType(DisplayName: "Orange Bloodroot", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("StrangeGlowingMushroom", new ItemType(DisplayName: "Strange Glowing Mushroom", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoodieBag", new ItemType(DisplayName: "Goodie Bag", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Present", new ItemType(DisplayName: "Present", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GingerbreadCookie", new ItemType(DisplayName: "Gingerbread Cookie", Category: ItemCategory.Consumable, MaxStack: 999, IsConsumable: true, BuffOnUse: "WellFed3", BuffDuration: 240f)); // ItemID 1920, buff 207, 14400 ticks
        mod.AddItem("BiomeHairDye", new ItemType(DisplayName: "Biome Hair Dye", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HairDyeRemover", new ItemType(DisplayName: "Hair Dye Remover", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SteampunkCup", new ItemType(DisplayName: "Chalice", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FuzzyCarrot", new ItemType(DisplayName: "Fuzzy Carrot", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HardySaddle", new ItemType(DisplayName: "Hardy Saddle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Starfish", new ItemType(DisplayName: "Starfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LockBox", new ItemType(DisplayName: "Golden Lock Box", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HerbBag", new ItemType(DisplayName: "Herb Bag", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldenBugNet", new ItemType(DisplayName: "Golden Bug Net", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("IceMirror", new ItemType(DisplayName: "Ice Mirror", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("BlessedApple", new ItemType(DisplayName: "Blessed Apple", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MinecartMech", new ItemType(DisplayName: "Mechanical Cart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("StrangePlant1", new ItemType(DisplayName: "Strange Plant", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("StrangePlant2", new ItemType(DisplayName: "Strange Plant", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("StrangePlant3", new ItemType(DisplayName: "Strange Plant", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("StrangePlant4", new ItemType(DisplayName: "Strange Plant", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SliceOfCake", new ItemType(DisplayName: "Slice of Cake", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DesertMinecart", new ItemType(DisplayName: "Desert Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FishMinecart", new ItemType(DisplayName: "Minecarp", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("JunoniaShell", new ItemType(DisplayName: "Junonia Shell", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LightningWhelkShell", new ItemType(DisplayName: "Lightning Whelk Shell", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TulipShell", new ItemType(DisplayName: "Tulip Shell", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GolfCart", new ItemType(DisplayName: "Golf Cart Keys", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("EucaluptusSap", new ItemType(DisplayName: "Eucalyptus Sap", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("SharkBait", new ItemType(DisplayName: "Shark Bait", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BeeMinecart", new ItemType(DisplayName: "Bee Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LadybugMinecart", new ItemType(DisplayName: "Ladybug Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PigronMinecart", new ItemType(DisplayName: "Pigron Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SunflowerMinecart", new ItemType(DisplayName: "Sunflower Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HellMinecart", new ItemType(DisplayName: "Demonic Hellcart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ShroomMinecart", new ItemType(DisplayName: "Shroom Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PartyMinecart", new ItemType(DisplayName: "Party Wagon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SteampunkMinecart", new ItemType(DisplayName: "Steampunk Minecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BambooLeaf", new ItemType(DisplayName: "Bamboo Leaf", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("HellCake", new ItemType(DisplayName: "Slice of Hell Cake", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BirdieRattle", new ItemType(DisplayName: "Birdie Rattle", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("ExoticEasternChewToy", new ItemType(DisplayName: "Exotic Chew Toy", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BedazzledNectar", new ItemType(DisplayName: "Bedazzled Nectar", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("GlowPaint", new ItemType(DisplayName: "Illuminant Coating", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MudBud", new ItemType(DisplayName: "Mud Bud", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("MolluskWhistle", new ItemType(DisplayName: "Mollusk Whistle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BallOfFuseWire", new ItemType(DisplayName: "Ball O' Fuse Wire", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("FullMoonSqueakyToy", new ItemType(DisplayName: "Full Moon Squeaky Toy", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("OrnateShadowKey", new ItemType(DisplayName: "Ornate Shadow Key", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("DiggingMoleMinecart", new ItemType(DisplayName: "Digging Molecart", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LightningCarrot", new ItemType(DisplayName: "Lightning Carrot", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("PaintedHorseSaddle", new ItemType(DisplayName: "Dusty Rawhide Saddle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MajesticHorseSaddle", new ItemType(DisplayName: "Royal Gilded Saddle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DarkHorseSaddle", new ItemType(DisplayName: "Black Studded Saddle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PogoStick", new ItemType(DisplayName: "Pogo Stick", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SuperheatedBlood", new ItemType(DisplayName: "Superheated Blood", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ObsidianLockbox", new ItemType(DisplayName: "Obsidian Lock Box", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BerniePetItem", new ItemType(DisplayName: "Bernie's Button", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("GlommerPetItem", new ItemType(DisplayName: "Glommer's Flower", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("PigPetItem", new ItemType(DisplayName: "Monster Meat", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("WolfMountItem", new ItemType(DisplayName: "Lilith's Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Clentaminator2", new ItemType(DisplayName: "Terraformer", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("JunimoPetItem", new ItemType(DisplayName: "Stardrop", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BlueEgg", new ItemType(DisplayName: "Blue Chicken Egg", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BottomlessHoneyBucket", new ItemType(DisplayName: "Bottomless Honey Bucket", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("RubblemakerSmall", new ItemType(DisplayName: "Rubblemaker (Small)", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("RubblemakerMedium", new ItemType(DisplayName: "Rubblemaker (Medium)", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("RubblemakerLarge", new ItemType(DisplayName: "Rubblemaker (Large)", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("GlowTulip", new ItemType(DisplayName: "Glow Tulip", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("RodOfHarmony", new ItemType(DisplayName: "Rod of Harmony", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("AegisFruit", new ItemType(DisplayName: "Aegis Fruit", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GummyWorm", new ItemType(DisplayName: "Gummy Worm", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("EchoCoating", new ItemType(DisplayName: "Echo Coating", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SandSolution", new ItemType(DisplayName: "Yellow Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SnowSolution", new ItemType(DisplayName: "White Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DirtSolution", new ItemType(DisplayName: "Brown Solution", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DirtiestBlock", new ItemType(DisplayName: "The Dirtiest Block", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("DeadCellsSwarmGrenade", new ItemType(DisplayName: "Swarm Grenade", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("AxeFairyPetItem", new ItemType(DisplayName: "Faecorn", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BoulderPet", new ItemType(DisplayName: "Friendly Boulder", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("RatMountItem", new ItemType(DisplayName: "Cursed Piper Flute", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RollerSkatesBlueMountItem", new ItemType(DisplayName: "Blue Roller Skates", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RollerSkatesGreenMountItem", new ItemType(DisplayName: "Green Roller Skates", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RollerSkatesClassicMountItem", new ItemType(DisplayName: "Classic Roller Skates", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RollerSkatesPartyMountItem", new ItemType(DisplayName: "Party Roller Skates", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RainbowBoulderPet", new ItemType(DisplayName: "Friendly Rainbow Boulder", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("EnchantedPixieDust", new ItemType(DisplayName: "Enchanted Pixie Dust", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PalworldChilletEgg", new ItemType(DisplayName: "Huge Dragon Egg", Category: ItemCategory.Material, MaxStack: 999));
    }
}
