using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining miscellaneous vanilla items (kites, golf clubs, keys/molds, flower packets, foods,
/// glowsticks, licenses, voice accessories and utility items) with original Items.json names/icons.
/// </summary>
internal static class VanillaRemainingMiscItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("ShadowKey", new ItemType(DisplayName: "Shadow Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BeachBall", new ItemType(DisplayName: "Beach Ball", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("BoneKey", new ItemType(DisplayName: "Bone Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ParrotCracker", new ItemType(DisplayName: "Parrot Cracker", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("WispinaBottle", new ItemType(DisplayName: "Wisp in a Bottle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AmberMosquito", new ItemType(DisplayName: "Amber Mosquito", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("EyeSpring", new ItemType(DisplayName: "Eye Spring", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("ToySled", new ItemType(DisplayName: "Toy Sled", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("JungleKey", new ItemType(DisplayName: "Jungle Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CorruptionKey", new ItemType(DisplayName: "Corruption Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CrimsonKey", new ItemType(DisplayName: "Crimson Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HallowedKey", new ItemType(DisplayName: "Hallowed Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FrozenKey", new ItemType(DisplayName: "Frozen Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MagicalPumpkinSeed", new ItemType(DisplayName: "Magical Pumpkin Seed", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("JungleKeyMold", new ItemType(DisplayName: "Jungle Key Mold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CorruptionKeyMold", new ItemType(DisplayName: "Corruption Key Mold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CrimsonKeyMold", new ItemType(DisplayName: "Crimson Key Mold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HallowedKeyMold", new ItemType(DisplayName: "Hallowed Key Mold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FrozenKeyMold", new ItemType(DisplayName: "Frozen Key Mold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("UnluckyYarn", new ItemType(DisplayName: "Unlucky Yarn", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("DogWhistle", new ItemType(DisplayName: "Dog Whistle", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("TartarSauce", new ItemType(DisplayName: "Beguiling Lyre", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("NebulaPickup1", new ItemType(DisplayName: "Damage Booster", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("NebulaPickup2", new ItemType(DisplayName: "Life Booster", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("NebulaPickup3", new ItemType(DisplayName: "Mana Booster", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CompanionCube", new ItemType(DisplayName: "Companion Cube", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BBQRibs", new ItemType(DisplayName: "BBQ Ribs", Category: ItemCategory.Consumable, MaxStack: 999, IsConsumable: true, BuffOnUse: "WellFed3", BuffDuration: 1440f)); // ItemID 4013, buff 207, 86400 ticks
        mod.AddItem("IceCream", new ItemType(DisplayName: "Ice Cream", Category: ItemCategory.Consumable, MaxStack: 999, IsConsumable: true, BuffOnUse: "WellFed2", BuffDuration: 840f)); // ItemID 4026, buff 206, 50400 ticks
        mod.AddItem("GolfClubIron", new ItemType(DisplayName: "Golf Club (Iron)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("FlowerPacketBlue", new ItemType(DisplayName: "Blue Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketMagenta", new ItemType(DisplayName: "Magenta Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketPink", new ItemType(DisplayName: "Pink Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketRed", new ItemType(DisplayName: "Red Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketYellow", new ItemType(DisplayName: "Yellow Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketViolet", new ItemType(DisplayName: "Violet Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketWhite", new ItemType(DisplayName: "White Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlowerPacketTallGrass", new ItemType(DisplayName: "Tall Grass Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LawnMower", new ItemType(DisplayName: "Lawn Mower", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("DrumSet", new ItemType(DisplayName: "Drum Set", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinWheel", new ItemType(DisplayName: "Pin Wheel", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GolfClubPutter", new ItemType(DisplayName: "Golf Club (Putter)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubWedge", new ItemType(DisplayName: "Golf Club (Wedge)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubDriver", new ItemType(DisplayName: "Golf Club (Driver)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfWhistle", new ItemType(DisplayName: "Golf Whistle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlowerPacketWild", new ItemType(DisplayName: "Wild Flower Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MysticCoilSnake", new ItemType(DisplayName: "Snake Charmer's Flute", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("PaperAirplaneA", new ItemType(DisplayName: "Paper Airplane", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("PaperAirplaneB", new ItemType(DisplayName: "White Paper Airplane", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("CanOfWorms", new ItemType(DisplayName: "Can Of Worms", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("EncumberingStone", new ItemType(DisplayName: "Encumbering Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("KiteBlue", new ItemType(DisplayName: "Blue Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteBlueAndYellow", new ItemType(DisplayName: "Blue and Yellow Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteRed", new ItemType(DisplayName: "Red Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteRedAndYellow", new ItemType(DisplayName: "Red and Yellow Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteYellow", new ItemType(DisplayName: "Yellow Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("IvyGuitar", new ItemType(DisplayName: "Ivy", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteWyvern", new ItemType(DisplayName: "Wyvern Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubStoneIron", new ItemType(DisplayName: "Worn Golf Club (Iron)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubRustyPutter", new ItemType(DisplayName: "Worn Golf Club (Putter)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubBronzeWedge", new ItemType(DisplayName: "Worn Golf Club (Wedge)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubWoodDriver", new ItemType(DisplayName: "Worn Golf Club (Driver)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubMythrilIron", new ItemType(DisplayName: "Fancy Golf Club (Iron)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubLeadPutter", new ItemType(DisplayName: "Fancy Golf Club (Putter)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubGoldWedge", new ItemType(DisplayName: "Fancy Golf Club (Wedge)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubPearlwoodDriver", new ItemType(DisplayName: "Fancy Golf Club (Driver)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubTitaniumIron", new ItemType(DisplayName: "Premium Golf Club (Iron)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubShroomitePutter", new ItemType(DisplayName: "Premium Golf Club (Putter)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubDiamondWedge", new ItemType(DisplayName: "Premium Golf Club (Wedge)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("GolfClubChlorophyteDriver", new ItemType(DisplayName: "Premium Golf Club (Driver)", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteBoneSerpent", new ItemType(DisplayName: "Bone Serpent Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteWorldFeeder", new ItemType(DisplayName: "World Feeder Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteBunny", new ItemType(DisplayName: "Bunny Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KitePigron", new ItemType(DisplayName: "Pigron Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteManEater", new ItemType(DisplayName: "Man Eater Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteJellyfishBlue", new ItemType(DisplayName: "Blue Jellyfish Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteJellyfishPink", new ItemType(DisplayName: "Pink Jellyfish Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteShark", new ItemType(DisplayName: "Shark Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteSandShark", new ItemType(DisplayName: "Sand Shark Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteBunnyCorrupt", new ItemType(DisplayName: "Corrupt Bunny Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteBunnyCrimson", new ItemType(DisplayName: "Vicious Bunny Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("DrumStick", new ItemType(DisplayName: "Drumstick", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteGoldfish", new ItemType(DisplayName: "Goldfish Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteAngryTrapper", new ItemType(DisplayName: "Angry Trapper Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteKoi", new ItemType(DisplayName: "Koi Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteCrawltipede", new ItemType(DisplayName: "Crawltipede Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteSpectrum", new ItemType(DisplayName: "Spectrum Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("ReleaseDoves", new ItemType(DisplayName: "Release Doves", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("KiteWanderingEye", new ItemType(DisplayName: "Wandering Eye Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("KiteUnicorn", new ItemType(DisplayName: "Unicorn Kite", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("DungeonDesertKey", new ItemType(DisplayName: "Desert Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Football", new ItemType(DisplayName: "Football", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("TreeGlobe", new ItemType(DisplayName: "Tree Globe", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WorldGlobe", new ItemType(DisplayName: "World Globe", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FairyGlowstick", new ItemType(DisplayName: "Fairy Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("JoustingLance", new ItemType(DisplayName: "Jousting Lance", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("ShadowJoustingLance", new ItemType(DisplayName: "Shadow Jousting Lance", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("LicenseCat", new ItemType(DisplayName: "Cat License", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("LicenseDog", new ItemType(DisplayName: "Dog License", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("LicenseBunny", new ItemType(DisplayName: "Bunny License", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("PrincessWeapon", new ItemType(DisplayName: "Resonance Scepter", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("MoonGlobe", new ItemType(DisplayName: "Moon Globe", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ClosedVoidBag", new ItemType(DisplayName: "Closed Void Bag", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ArtisanLoaf", new ItemType(DisplayName: "Artisan Loaf", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CombatBookVolumeTwo", new ItemType(DisplayName: "Advanced Combat Techniques: Volume Two", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AegisCrystal", new ItemType(DisplayName: "Vital Crystal", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ArcaneCrystal", new ItemType(DisplayName: "Arcane Crystal", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GalaxyPearl", new ItemType(DisplayName: "Galaxy Pearl", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Ambrosia", new ItemType(DisplayName: "Ambrosia", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PeddlersSatchel", new ItemType(DisplayName: "Peddler's Satchel", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ShellphoneSpawn", new ItemType(DisplayName: "Shellphone (Spawn)", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("ShellphoneOcean", new ItemType(DisplayName: "Shellphone (Ocean)", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("ShellphoneHell", new ItemType(DisplayName: "Shellphone (Underworld)", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("UncumberingStone", new ItemType(DisplayName: "Uncumbering Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("JimsDrone", new ItemType(DisplayName: "Kwad Racer Drone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DontHurtCrittersBookInactive", new ItemType(DisplayName: "Guide to Critter Companionship (Inactive)", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DontHurtNatureBookInactive", new ItemType(DisplayName: "Guide to Environmental Preservation (Inactive)", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DontHurtComboBookInactive", new ItemType(DisplayName: "Guide to Peaceful Coexistence (Inactive)", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceCowbellItem", new ItemType(DisplayName: "Cow Bell", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceChickenFeetItem", new ItemType(DisplayName: "Chicken Charm", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceFrogItem", new ItemType(DisplayName: "Froggy Neckband", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceGoatItem", new ItemType(DisplayName: "Goat's Tuft", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceRetroItem", new ItemType(DisplayName: "Old Companion Locket", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceCatItem", new ItemType(DisplayName: "Cat Chime", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceDogItem", new ItemType(DisplayName: "Dog Collar", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceTurkeyItem", new ItemType(DisplayName: "Turkey Wattle Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceGoblinItem", new ItemType(DisplayName: "Mean Goblin's Spikes", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceCrowItem", new ItemType(DisplayName: "Crow's Beak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceBalloonItem", new ItemType(DisplayName: "Balloony Beads", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceUndeadItem", new ItemType(DisplayName: "Grim Old Barb", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlayerVoiceVampireItem", new ItemType(DisplayName: "Vampire Pendant", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SuperFertilizer", new ItemType(DisplayName: "Infused Fertilizer", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PlayerVoiceFairyItem", new ItemType(DisplayName: "Fairy Choker", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RainbowGlowstick", new ItemType(DisplayName: "Rainbow Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SoundGun", new ItemType(DisplayName: "The Imploder", Category: ItemCategory.Weapon, MaxStack: 1));
        mod.AddItem("AmmoCyclerFullInv", new ItemType(DisplayName: "Chaos Cylinder (Full)", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AmmoCyclerRandom", new ItemType(DisplayName: "Chaos Cylinder (Random)", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("OldStyleParkourBookInactive", new ItemType(DisplayName: "Guide to Old World Parkour (Inactive)", Category: ItemCategory.Accessory, MaxStack: 1));
        // Vanilla ItemID 4143 (ProjectileID.ManaCloakStar 723 drop): instant +50 mana pickup,
        // no gravity, +300 px grab range, despawns after 300 ticks (WorldItem.UpdateItem).
        mod.AddItem("ManaCloakStar", new ItemType(DisplayName: "Mana Cloak Star", Category: ItemCategory.Material, MaxStack: 1));
        VanillaFoodItems.Register(mod);
    }
}
