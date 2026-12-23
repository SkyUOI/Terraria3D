using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining accessory/wing and vanity accessory/costume items (movement/functional accessories, wings,
/// counterweights, cosmetic tails/ears/hats, event/NPC/developer-style costume pieces) with original
/// Items.json names and Item_*.png icons. Accessory/Vanity placeholders until Player.cs integration.
/// </summary>
internal static class VanillaRemainingAccessoryCosmeticItems
{
    public static void Register(TerrariaMod mod)
    {
        // Vanilla Item.cs 208: accessory+vanity, faceSlot 8, value 100, maxStack 1.
        mod.AddItem("JungleRose", new ItemType(DisplayName: "Jungle Rose", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Jetpack", new ItemType(DisplayName: "Jetpack", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MushroomCap", new ItemType(DisplayName: "Mushroom Cap", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TamOShanter", new ItemType(DisplayName: "Tam O' Shanter", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SteampunkWings", new ItemType(DisplayName: "Steampunk Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LeafWings", new ItemType(DisplayName: "Leaf Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Beanie", new ItemType(DisplayName: "Beanie", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SteampunkGoggles", new ItemType(DisplayName: "Steampunk Goggles", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CatEars", new ItemType(DisplayName: "Cat Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DryadCoverings", new ItemType(DisplayName: "Dryad Coverings", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DryadLoincloth", new ItemType(DisplayName: "Dryad Loincloth", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ReindeerAntlers", new ItemType(DisplayName: "Reindeer Antlers", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Toolbox", new ItemType(DisplayName: "Toolbox", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MrsClauseHeels", new ItemType(DisplayName: "Mrs. Claus Heels", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ParkaCoat", new ItemType(DisplayName: "Parka Coat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("UglySweater", new ItemType(DisplayName: "Ugly Sweater", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TreeTrunks", new ItemType(DisplayName: "Tree Trunks", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AngelHalo", new ItemType(DisplayName: "Angel Halo", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Fez", new ItemType(DisplayName: "Fez", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Kimono", new ItemType(DisplayName: "Kimono", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CrimsonCloak", new ItemType(DisplayName: "Crimson Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SeashellHairpin", new ItemType(DisplayName: "Seashell Hairpin", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MermaidAdornment", new ItemType(DisplayName: "Mermaid Adornment", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MermaidTail", new ItemType(DisplayName: "Mermaid Tail", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FinWings", new ItemType(DisplayName: "Fin Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FishCostumeFinskirt", new ItemType(DisplayName: "Fish Costume Finskirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GingerBeard", new ItemType(DisplayName: "Ginger Beard", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MothronWings", new ItemType(DisplayName: "Mothron Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HiTekSunglasses", new ItemType(DisplayName: "HiTek Sunglasses", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CordageGuide", new ItemType(DisplayName: "Guide to Plant Fiber Cordage", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RoyalGel", new ItemType(DisplayName: "Royal Gel", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TaxCollectorSuit", new ItemType(DisplayName: "Tax Collector's Suit", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ClothierJacket", new ItemType(DisplayName: "Clothier's Jacket", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DyeTraderTurban", new ItemType(DisplayName: "Dye Trader's Turban", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BlackCounterweight", new ItemType(DisplayName: "Black Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlueCounterweight", new ItemType(DisplayName: "Blue Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GreenCounterweight", new ItemType(DisplayName: "Green Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PurpleCounterweight", new ItemType(DisplayName: "Purple Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RedCounterweight", new ItemType(DisplayName: "Red Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("YellowCounterweight", new ItemType(DisplayName: "Yellow Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PartyBalloonAnimal", new ItemType(DisplayName: "Balloon Animal", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AviatorSunglasses", new ItemType(DisplayName: "0x33's Aviators", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GolfVisor", new ItemType(DisplayName: "Country Club Visor", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("StarPrincessCrown", new ItemType(DisplayName: "Star Princess Crown", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FloatingTube", new ItemType(DisplayName: "Inner Tube", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SpectreGoggles", new ItemType(DisplayName: "Spectre Goggles", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DemonHorns", new ItemType(DisplayName: "Demon Horns", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("StarHairpin", new ItemType(DisplayName: "Star Hairpin", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HeartHairpin", new ItemType(DisplayName: "Heart Hairpin", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BunnyEars", new ItemType(DisplayName: "Bunny Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DevilHorns", new ItemType(DisplayName: "Devil Horns", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Fedora", new ItemType(DisplayName: "Fedora", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrettyPinkRibbon", new ItemType(DisplayName: "Pretty Pink Ribbon", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("UndertakerCoat", new ItemType(DisplayName: "Gravedigger Coat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FuneralCoat", new ItemType(DisplayName: "Funeral Coat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DrManFlyLabCoat", new ItemType(DisplayName: "Dr. Man Fly's Lab Coat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ButcherApron", new ItemType(DisplayName: "Butcher's Bloodstained Apron", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HunterCloak", new ItemType(DisplayName: "Hunter Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CritterShampoo", new ItemType(DisplayName: "Critter Shampoo", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DogEars", new ItemType(DisplayName: "Dog Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DogTail", new ItemType(DisplayName: "Dog Tail", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FoxEars", new ItemType(DisplayName: "Fox Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FoxTail", new ItemType(DisplayName: "Fox Tail", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LizardEars", new ItemType(DisplayName: "Lizard Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LizardTail", new ItemType(DisplayName: "Lizard Tail", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PandaEars", new ItemType(DisplayName: "Panda Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BunnyTail", new ItemType(DisplayName: "Bunny Tail", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MushroomVest", new ItemType(DisplayName: "Mushroom Vest", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RabbitOrder", new ItemType(DisplayName: "Rabbit Perch", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CreativeWings", new ItemType(DisplayName: "Fledgling Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GraduationCapBlue", new ItemType(DisplayName: "Blue Graduation Cap", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraduationCapMaroon", new ItemType(DisplayName: "Maroon Graduation Cap", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraduationCapBlack", new ItemType(DisplayName: "Black Graduation Cap", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraduationGownBlue", new ItemType(DisplayName: "Blue Graduation Gown", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraduationGownMaroon", new ItemType(DisplayName: "Maroon Graduation Gown", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraduationGownBlack", new ItemType(DisplayName: "Black Graduation Gown", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CapricornLegs", new ItemType(DisplayName: "Capricorn Hooves", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoyalTiara", new ItemType(DisplayName: "Royal Tiara", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoyalDressTop", new ItemType(DisplayName: "Royal Blouse", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoyalScepter", new ItemType(DisplayName: "Royal Scepter", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GlassSlipper", new ItemType(DisplayName: "Glass Slipper", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PrinceUniform", new ItemType(DisplayName: "Prince Uniform", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("VulkelfEar", new ItemType(DisplayName: "Vulkelf Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("JimsCap", new ItemType(DisplayName: "Jim's Cap", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GoblorcEar", new ItemType(DisplayName: "Goblorc Ears", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ShimmerCloak", new ItemType(DisplayName: "Chromatic Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LincolnsHoodie", new ItemType(DisplayName: "Raynbro's Hoodie", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("JimsDroneVisor", new ItemType(DisplayName: "FPV Goggles", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DeadCellsRamRune", new ItemType(DisplayName: "Ram Rune", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MoonLordBody", new ItemType(DisplayName: "Moon Lord Torso", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("StressBall", new ItemType(DisplayName: "Stress Ball", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ChippysBody", new ItemType(DisplayName: "Chippy's Chestplate", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ChippysHeadband", new ItemType(DisplayName: "Chippy's Headband", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HeroicisBody", new ItemType(DisplayName: "Heroicis' Coat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LilacDuskLegs", new ItemType(DisplayName: "Lilac Dusk Skirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PalworldPalMetalArmorBody", new ItemType(DisplayName: "Pal Metal Chestplate", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AmmoCyclerNoCycle", new ItemType(DisplayName: "Chaos Cylinder (Simple)", Category: ItemCategory.Accessory, MaxStack: 1));
    }
}
