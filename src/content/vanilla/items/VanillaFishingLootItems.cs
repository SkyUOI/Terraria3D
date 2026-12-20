using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// All fish, quest fish, junk, jellyfish bait and fishing treasure from vanilla
/// 1.4.8.5 GameContent/FishDropRules/GameContentFishDropPopulator.cs. Names match
/// Localization Items.json; icons are the original Item_*.png sprites. Quest fish
/// are inventory data only until the Angler quest system exists. Special
/// consumables/tools whose effects need Player.cs are stored as Material to avoid
/// the legacy consumable branch deleting them.
/// </summary>
internal static class VanillaFishingLootItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Trout", new ItemType(DisplayName: "Trout", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Salmon", new ItemType(DisplayName: "Salmon", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AtlanticCod", new ItemType(DisplayName: "Atlantic Cod", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Tuna", new ItemType(DisplayName: "Tuna", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedSnapper", new ItemType(DisplayName: "Red Snapper", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("NeonTetra", new ItemType(DisplayName: "Neon Tetra", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ArmoredCavefish", new ItemType(DisplayName: "Armored Cavefish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Damselfish", new ItemType(DisplayName: "Damselfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CrimsonTigerfish", new ItemType(DisplayName: "Crimson Tigerfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FrostMinnow", new ItemType(DisplayName: "Frost Minnow", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PrincessFish", new ItemType(DisplayName: "Princess Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldenCarp", new ItemType(DisplayName: "Golden Carp", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SpecularFish", new ItemType(DisplayName: "Specular Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Prismite", new ItemType(DisplayName: "Prismite", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VariegatedLardfish", new ItemType(DisplayName: "Variegated Lardfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FlarefinKoi", new ItemType(DisplayName: "Flarefin Koi", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DoubleCod", new ItemType(DisplayName: "Double Cod", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Honeyfin", new ItemType(DisplayName: "Honeyfin", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Obsidifish", new ItemType(DisplayName: "Obsidifish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Shrimp", new ItemType(DisplayName: "Shrimp", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ChaosFish", new ItemType(DisplayName: "Chaos Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Ebonkoi", new ItemType(DisplayName: "Ebonkoi", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Hemopiranha", new ItemType(DisplayName: "Hemopiranha", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Rockfish", new ItemType(DisplayName: "Rockfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Stinkfish", new ItemType(DisplayName: "Stinkfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PurpleClubberfish", new ItemType(DisplayName: "Purple Clubberfish", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("ObsidianSwordfish", new ItemType(DisplayName: "Obsidian Swordfish", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70, CritBonus: 20));
        mod.AddItem("Swordfish", new ItemType(DisplayName: "Swordfish", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("OldShoe", new ItemType(DisplayName: "Old Shoe", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FishingSeaweed", new ItemType(DisplayName: "Seaweed", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TinCan", new ItemType(DisplayName: "Tin Can", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ZephyrFish", new ItemType(DisplayName: "Zephyr Fish", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FrogLeg", new ItemType(DisplayName: "Frog Leg", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ScalyTruffle", new ItemType(DisplayName: "Scaly Truffle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlueJellyfish", new ItemType(DisplayName: "Blue Jellyfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GreenJellyfish", new ItemType(DisplayName: "Green Jellyfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PinkJellyfish", new ItemType(DisplayName: "Pink Jellyfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Batfish", new ItemType(DisplayName: "Batfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BumblebeeTuna", new ItemType(DisplayName: "Bumblebee Tuna", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Catfish", new ItemType(DisplayName: "Catfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Cloudfish", new ItemType(DisplayName: "Cloudfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Cursedfish", new ItemType(DisplayName: "Cursedfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Dirtfish", new ItemType(DisplayName: "Dirtfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DynamiteFish", new ItemType(DisplayName: "Dynamite Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("EaterofPlankton", new ItemType(DisplayName: "Eater of Plankton", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FallenStarfish", new ItemType(DisplayName: "Fallen Starfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TheFishofCthulu", new ItemType(DisplayName: "The Fish of Cthulhu", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Fishotron", new ItemType(DisplayName: "Fishotron", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Harpyfish", new ItemType(DisplayName: "Harpyfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Hungerfish", new ItemType(DisplayName: "Hungerfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Ichorfish", new ItemType(DisplayName: "Ichorfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Jewelfish", new ItemType(DisplayName: "Jewelfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MirageFish", new ItemType(DisplayName: "Mirage Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MutantFlinxfin", new ItemType(DisplayName: "Mutant Flinxfin", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Pengfish", new ItemType(DisplayName: "Pengfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Pixiefish", new ItemType(DisplayName: "Pixiefish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Spiderfish", new ItemType(DisplayName: "Spiderfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TundraTrout", new ItemType(DisplayName: "Tundra Trout", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("UnicornFish", new ItemType(DisplayName: "Unicorn Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GuideVoodooFish", new ItemType(DisplayName: "Guide Voodoo Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Wyverntail", new ItemType(DisplayName: "Wyverntail", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ZombieFish", new ItemType(DisplayName: "Zombie Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AmanitaFungifin", new ItemType(DisplayName: "Amanita Fungifin", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Angelfish", new ItemType(DisplayName: "Angelfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BloodyManowar", new ItemType(DisplayName: "Bloody Manowar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Bonefish", new ItemType(DisplayName: "Bonefish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Bunnyfish", new ItemType(DisplayName: "Bunnyfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CapnTunabeard", new ItemType(DisplayName: "Cap'n Tunabeard", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Clownfish", new ItemType(DisplayName: "Clownfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DemonicHellfish", new ItemType(DisplayName: "Demonic Hellfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Derpfish", new ItemType(DisplayName: "Derpfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Fishron", new ItemType(DisplayName: "Fishron", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("InfectedScabbardfish", new ItemType(DisplayName: "Infected Scabbardfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Mudfish", new ItemType(DisplayName: "Mudfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Slimefish", new ItemType(DisplayName: "Slimefish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TropicalBarracuda", new ItemType(DisplayName: "Tropical Barracuda", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BewitchingTable", new ItemType(DisplayName: "Bewitching Table", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("AlchemyTable", new ItemType(DisplayName: "Alchemy Table", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("BombFish", new ItemType(DisplayName: "Bomb Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FrostDaggerfish", new ItemType(DisplayName: "Frost Daggerfish", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 17));
        mod.AddItem("CrystalSerpent", new ItemType(DisplayName: "Crystal Serpent", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("Toxikarp", new ItemType(DisplayName: "Toxikarp", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43));
        mod.AddItem("Bladetongue", new ItemType(DisplayName: "Bladetongue", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("BalloonPufferfish", new ItemType(DisplayName: "Balloon Pufferfish", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CombatBook", new ItemType(DisplayName: "Advanced Combat Techniques", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("ScarabFish", new ItemType(DisplayName: "Scarab Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ScorpioFish", new ItemType(DisplayName: "Scorpio Fish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Flounder", new ItemType(DisplayName: "Flounder", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RockLobster", new ItemType(DisplayName: "Rock Lobster", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Oyster", new ItemType(DisplayName: "Oyster", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DemonConch", new ItemType(DisplayName: "Demon Conch", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BottomlessLavaBucket", new ItemType(DisplayName: "Bottomless Lava Bucket", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("LavaAbsorbantSponge", new ItemType(DisplayName: "Lava Absorbant Sponge", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("DreadoftheRedSea", new ItemType(DisplayName: "Dread of the Red Sea", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("LadyOfTheLake", new ItemType(DisplayName: "Lady Of The Lake", Category: ItemCategory.Block, MaxStack: 99));
        // Vanilla Item 5275 SetFoodDefaults: DefaultToFood(22, 22, buff 26 Well Fed, 7200 ticks = 120 s).
        mod.AddItem("JojaCola", new ItemType(
            DisplayName: "Joja Cola",
            Category: ItemCategory.Consumable,
            MaxStack: 999,
            IsConsumable: true,
            BuffOnUse: "WellFed1",
            BuffDuration: 120f));
        mod.AddItem("DeadCellsBarnacleSummonItem", new ItemType(DisplayName: "Barnacle Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 33));
        mod.AddItem("PaintingItsScragglinTime", new ItemType(DisplayName: "It's Scragglin' Time", Category: ItemCategory.Block, MaxStack: 99));
    }
}
