using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// 53 town, seasonal and holiday vanity costume pieces (Clothier/Halloween/
/// Christmas outfits plus Wizard/Nurse/Cyborg/Steampunk/Cowboy/Pirate sets).
/// Sold/event sources and vanity slots are not yet wired; inert Vanity data.
/// </summary>
internal static class VanillaVanityOutfitItems2
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("TopHat", new ItemType(DisplayName: "Top Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TuxedoShirt", new ItemType(DisplayName: "Tuxedo Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TuxedoPants", new ItemType(DisplayName: "Tuxedo Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SummerHat", new ItemType(DisplayName: "Summer Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RedHat", new ItemType(DisplayName: "Red Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlumbersHat", new ItemType(DisplayName: "Plumber's Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlumbersShirt", new ItemType(DisplayName: "Plumber's Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlumbersPants", new ItemType(DisplayName: "Plumber's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HerosHat", new ItemType(DisplayName: "Hero's Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HerosShirt", new ItemType(DisplayName: "Hero's Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HerosPants", new ItemType(DisplayName: "Hero's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FamiliarShirt", new ItemType(DisplayName: "Familiar Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FamiliarPants", new ItemType(DisplayName: "Familiar Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FamiliarWig", new ItemType(DisplayName: "Familiar Wig", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MimeMask", new ItemType(DisplayName: "Mime Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ClownHat", new ItemType(DisplayName: "Clown Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ClownShirt", new ItemType(DisplayName: "Clown Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ClownPants", new ItemType(DisplayName: "Clown Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SantaHat", new ItemType(DisplayName: "Santa Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SantaShirt", new ItemType(DisplayName: "Santa Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SantaPants", new ItemType(DisplayName: "Santa Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SteampunkHat", new ItemType(DisplayName: "Steampunk Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SteampunkShirt", new ItemType(DisplayName: "Steampunk Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SteampunkPants", new ItemType(DisplayName: "Steampunk Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PharaohsMask", new ItemType(DisplayName: "Pharaoh's Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PharaohsRobe", new ItemType(DisplayName: "Pharaoh's Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Tiara", new ItemType(DisplayName: "Tiara", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrincessDress", new ItemType(DisplayName: "Princess Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CowboyHat", new ItemType(DisplayName: "Cowboy Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CowboyJacket", new ItemType(DisplayName: "Cowboy Jacket", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CowboyPants", new ItemType(DisplayName: "Cowboy Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PirateHat", new ItemType(DisplayName: "Pirate Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PirateShirt", new ItemType(DisplayName: "Pirate Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PiratePants", new ItemType(DisplayName: "Pirate Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BallaHat", new ItemType(DisplayName: "Balla Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GangstaHat", new ItemType(DisplayName: "Gangsta Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WhiteTuxedoShirt", new ItemType(DisplayName: "White Tuxedo Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WhiteTuxedoPants", new ItemType(DisplayName: "White Tuxedo Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SWATHelmet", new ItemType(DisplayName: "SWAT Helmet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("NurseHat", new ItemType(DisplayName: "Nurse Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("NurseShirt", new ItemType(DisplayName: "Nurse Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("NursePants", new ItemType(DisplayName: "Nurse Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WizardsHat", new ItemType(DisplayName: "Wizard's Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GuyFawkesMask", new ItemType(DisplayName: "Guy Fawkes Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DyeTraderRobe", new ItemType(DisplayName: "Dye Trader Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CyborgHelmet", new ItemType(DisplayName: "Cyborg Helmet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CyborgShirt", new ItemType(DisplayName: "Cyborg Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CyborgPants", new ItemType(DisplayName: "Cyborg Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CreeperMask", new ItemType(DisplayName: "Creeper Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CreeperShirt", new ItemType(DisplayName: "Creeper Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CreeperPants", new ItemType(DisplayName: "Creeper Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CatMask", new ItemType(DisplayName: "Cat Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CatShirt", new ItemType(DisplayName: "Cat Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
    }
}
