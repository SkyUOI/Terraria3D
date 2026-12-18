using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Pre-Hardmode armor sets and their crafting materials: biome wood sets,
/// alternate metal ore sets (Tin/Lead/Tungsten/Platinum), Cactus, Pumpkin,
/// Spider, Ninja, Snow/Pink Snow and Rain. Defense follows Item.cs SetDefaults;
/// set bonuses follow ArmorSetBonuses.Benefits.
/// </summary>
internal static class VanillaPreHardmodeArmorItems
{
    public static void Register(TerrariaMod mod)
    {
        // Materials for the wood, alt-metal, cactus, spider and pink snow sets.
        foreach (var (id, display) in new[]
        {
            ("Ebonwood", "Ebonwood"),
            ("RichMahogany", "Rich Mahogany"),
            ("Pearlwood", "Pearlwood"),
            ("Shadewood", "Shadewood"),
            ("BorealWood", "Boreal Wood"),
            ("PalmWood", "Palm Wood"),
            ("TinOre", "Tin Ore"),
            ("LeadOre", "Lead Ore"),
            ("TungstenOre", "Tungsten Ore"),
            ("PlatinumOre", "Platinum Ore"),
            ("TinBar", "Tin Bar"),
            ("LeadBar", "Lead Bar"),
            ("TungstenBar", "Tungsten Bar"),
            ("PlatinumBar", "Platinum Bar"),
            ("Cactus", "Cactus"),
            ("SpiderFang", "Spider Fang"),
            ("PinkThread", "Pink Thread"),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Material, 999));

        // Biome wood armor sets (defense 1/2/1 or 1/1/1; set bonus +1 defense).
        AddPiece(mod, "EbonwoodHelmet", "Ebonwood Helmet", 1);
        AddPiece(mod, "EbonwoodBreastplate", "Ebonwood Breastplate", 2);
        AddPiece(mod, "EbonwoodGreaves", "Ebonwood Greaves", 1);
        AddPiece(mod, "RichMahoganyHelmet", "Rich Mahogany Helmet", 1);
        AddPiece(mod, "RichMahoganyBreastplate", "Rich Mahogany Breastplate", 1);
        AddPiece(mod, "RichMahoganyGreaves", "Rich Mahogany Greaves", 1);
        AddPiece(mod, "PearlwoodHelmet", "Pearlwood Helmet", 2);
        AddPiece(mod, "PearlwoodBreastplate", "Pearlwood Breastplate", 3);
        AddPiece(mod, "PearlwoodGreaves", "Pearlwood Greaves", 2);
        AddPiece(mod, "ShadewoodHelmet", "Shadewood Helmet", 1);
        AddPiece(mod, "ShadewoodBreastplate", "Shadewood Breastplate", 2);
        AddPiece(mod, "ShadewoodGreaves", "Shadewood Greaves", 1);
        AddPiece(mod, "BorealWoodHelmet", "Boreal Wood Helmet", 1);
        AddPiece(mod, "BorealWoodBreastplate", "Boreal Wood Breastplate", 1);
        AddPiece(mod, "BorealWoodGreaves", "Boreal Wood Greaves", 1);
        AddPiece(mod, "PalmWoodHelmet", "Palm Wood Helmet", 1);
        AddPiece(mod, "PalmWoodBreastplate", "Palm Wood Breastplate", 1);
        AddPiece(mod, "PalmWoodGreaves", "Palm Wood Greaves", 1);

        // Alternate metal armor sets (set bonus +2 / +3 / +3 / +4 defense).
        AddPiece(mod, "TinHelmet", "Tin Helmet", 2);
        AddPiece(mod, "TinChainmail", "Tin Chainmail", 2);
        AddPiece(mod, "TinGreaves", "Tin Greaves", 1);
        AddPiece(mod, "LeadHelmet", "Lead Helmet", 3);
        AddPiece(mod, "LeadChainmail", "Lead Chainmail", 3);
        AddPiece(mod, "LeadGreaves", "Lead Greaves", 2);
        AddPiece(mod, "TungstenHelmet", "Tungsten Helmet", 4);
        AddPiece(mod, "TungstenChainmail", "Tungsten Chainmail", 5);
        AddPiece(mod, "TungstenGreaves", "Tungsten Greaves", 3);
        AddPiece(mod, "PlatinumHelmet", "Platinum Helmet", 5);
        AddPiece(mod, "PlatinumChainmail", "Platinum Chainmail", 6);
        AddPiece(mod, "PlatinumGreaves", "Platinum Greaves", 5);

        // Cactus armor (set bonus: thorns).
        AddPiece(mod, "CactusHelmet", "Cactus Helmet", 1);
        AddPiece(mod, "CactusBreastplate", "Cactus Breastplate", 1);
        AddPiece(mod, "CactusLeggings", "Cactus Leggings", 1);

        // Pumpkin armor (set bonus: +10% all damage).
        AddPiece(mod, "PumpkinHelmet", "Pumpkin Helmet", 2);
        AddPiece(mod, "PumpkinBreastplate", "Pumpkin Breastplate", 3);
        AddPiece(mod, "PumpkinLeggings", "Pumpkin Leggings", 2);

        // Spider armor (set bonus: +12% summon damage).
        AddPiece(mod, "SpiderMask", "Spider Mask", 5);
        AddPiece(mod, "SpiderBreastplate", "Spider Breastplate", 8);
        AddPiece(mod, "SpiderGreaves", "Spider Greaves", 7);

        // Ninja armor (set bonus: +20% movement speed).
        AddPiece(mod, "NinjaHood", "Ninja Hood", 2);
        AddPiece(mod, "NinjaShirt", "Ninja Shirt", 4);
        AddPiece(mod, "NinjaPants", "Ninja Pants", 3);

        // Snow armor and its Pink Snow dye variant (set bonus: chilled/frozen immunity).
        AddPiece(mod, "EskimoHood", "Snow Hood", 3);
        AddPiece(mod, "EskimoCoat", "Snow Coat", 3);
        AddPiece(mod, "EskimoPants", "Snow Pants", 3);
        AddPiece(mod, "PinkEskimoHood", "Pink Snow Hood", 3);
        AddPiece(mod, "PinkEskimoCoat", "Pink Snow Coat", 3);
        AddPiece(mod, "PinkEskimoPants", "Pink Snow Pants", 3);

        // Rain armor (no set bonus).
        AddPiece(mod, "RainHat", "Rain Hat", 1);
        AddPiece(mod, "RainCoat", "Rain Coat", 2);
    }

    private static void AddPiece(TerrariaMod mod, string id, string display, int defense) =>
        mod.AddItem(id, new ItemType(
            DisplayName: display,
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: defense));
}
