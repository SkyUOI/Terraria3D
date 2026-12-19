using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining vanilla Halloween/event/NPC vanity costume pieces (Goodie Bag, Christmas, NPC/event and
/// developer-style outfits) with original Items.json names and Item_*.png icons. Vanity placeholders
/// until Player.cs/equipment rendering integration.
/// </summary>
internal static class VanillaRemainingVanityCostumeItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("TheDoctorsShirt", new ItemType(DisplayName: "The Doctor's Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TheDoctorsPants", new ItemType(DisplayName: "The Doctor's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CatPants", new ItemType(DisplayName: "Cat Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GhostShirt", new ItemType(DisplayName: "Ghost Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PumpkinShirt", new ItemType(DisplayName: "Pumpkin Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PumpkinPants", new ItemType(DisplayName: "Pumpkin Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RobotShirt", new ItemType(DisplayName: "Robot Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RobotPants", new ItemType(DisplayName: "Robot Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("UnicornShirt", new ItemType(DisplayName: "Unicorn Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("UnicornPants", new ItemType(DisplayName: "Unicorn Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("VampireShirt", new ItemType(DisplayName: "Vampire Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("VampirePants", new ItemType(DisplayName: "Vampire Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LeprechaunShirt", new ItemType(DisplayName: "Leprechaun Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LeprechaunPants", new ItemType(DisplayName: "Leprechaun Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PixieShirt", new ItemType(DisplayName: "Pixie Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PixiePants", new ItemType(DisplayName: "Pixie Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrincessDressNew", new ItemType(DisplayName: "Princess Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WitchDress", new ItemType(DisplayName: "Witch Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BrideofFrankensteinDress", new ItemType(DisplayName: "Bride of Frankenstein Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("KarateTortoiseShirt", new ItemType(DisplayName: "Karate Tortoise Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("KarateTortoisePants", new ItemType(DisplayName: "Karate Tortoise Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ReaperHood", new ItemType(DisplayName: "Reaper Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FoxShirt", new ItemType(DisplayName: "Fox Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FoxPants", new ItemType(DisplayName: "Fox Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SpaceCreatureShirt", new ItemType(DisplayName: "Space Creature Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SpaceCreaturePants", new ItemType(DisplayName: "Space Creature Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WolfShirt", new ItemType(DisplayName: "Wolf Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WolfPants", new ItemType(DisplayName: "Wolf Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TreasureHunterShirt", new ItemType(DisplayName: "Treasure Hunter Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TreasureHunterPants", new ItemType(DisplayName: "Treasure Hunter Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MrsClauseShirt", new ItemType(DisplayName: "Mrs. Claus Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ParkaHood", new ItemType(DisplayName: "Parka Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ParkaPants", new ItemType(DisplayName: "Parka Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TreeShirt", new ItemType(DisplayName: "Tree Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FishCostumeShirt", new ItemType(DisplayName: "Fish Costume Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WhiteLunaticHood", new ItemType(DisplayName: "Solar Cultist Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BlueLunaticHood", new ItemType(DisplayName: "Lunar Cultist Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TaxCollectorPants", new ItemType(DisplayName: "Tax Collector's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ClothierPants", new ItemType(DisplayName: "Clothier's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FallenTuxedoShirt", new ItemType(DisplayName: "Fallen Tuxedo Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FallenTuxedoPants", new ItemType(DisplayName: "Fallen Tuxedo Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TheBrideDress", new ItemType(DisplayName: "Wedding Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FlowerBoyShirt", new ItemType(DisplayName: "Silly Sunflower Tops", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FlowerBoyPants", new ItemType(DisplayName: "Silly Sunflower Bottoms", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GolfShirt", new ItemType(DisplayName: "Country Club Vest", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GolfPants", new ItemType(DisplayName: "Country Club Trousers", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GameMasterShirt", new ItemType(DisplayName: "Master Gamer's Jacket", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GameMasterPants", new ItemType(DisplayName: "Master Gamer's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("StarPrincessDress", new ItemType(DisplayName: "Star Princess Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ChefShirt", new ItemType(DisplayName: "Chef Uniform", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ChefPants", new ItemType(DisplayName: "Chef Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrettyPinkDressSkirt", new ItemType(DisplayName: "Pretty Pink Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrettyPinkDressPants", new ItemType(DisplayName: "Pretty Pink Stockings", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FuneralPants", new ItemType(DisplayName: "Funeral Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("VictorianGothDress", new ItemType(DisplayName: "Victorian Goth Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ButcherPants", new ItemType(DisplayName: "Butcher's Bloodstained Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MushroomPants", new ItemType(DisplayName: "Mushroom Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoyalDressBottom", new ItemType(DisplayName: "Royal Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrincePants", new ItemType(DisplayName: "Prince Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LincolnsPants", new ItemType(DisplayName: "Raynbro's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LincolnsHood", new ItemType(DisplayName: "Raynbro's Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ChippysHead", new ItemType(DisplayName: "Chippy's Helmet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ChippysLegs", new ItemType(DisplayName: "Chippy's Greaves", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HeroicisHead", new ItemType(DisplayName: "Heroicis' Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HeroicisLegs", new ItemType(DisplayName: "Heroicis' Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LilacDuskHead", new ItemType(DisplayName: "Lilac Dusk Hairclip", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LilacDuskBody", new ItemType(DisplayName: "Lilac Dusk Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PalworldPalMetalArmorLegs", new ItemType(DisplayName: "Pal Metal Leggings", Category: ItemCategory.Vanity, MaxStack: 1));
    }
}
