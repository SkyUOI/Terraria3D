using System.Collections.Generic;

namespace Terraria3D.items;

public enum DeveloperItemKind
{
    Head,
    Body,
    Legs,
    Accessory,
    Dye,
    Weapon,
}

public sealed record DeveloperItemDef(
    string ItemId,
    string DisplayName,
    int VanillaId,
    DeveloperItemKind Kind,
    int ArmorRow,
    string? SpriteName,
    int Damage,
    int Quantity)
{
    public int MaxStack => Kind == DeveloperItemKind.Dye ? 99 : 1;
}

public sealed record DeveloperSetDef(int Index, string Key, string[] ItemIds);

/// <summary>
/// Vanilla 1.4.8.5 developer vanity sets and items from Player.TryGettingDevArmor (21 sets,
/// 89 unique item IDs). All head/body/legs pieces are vanity armor (0 defense) and use the
/// authentic Armor_Head_/Armor/Armor_/Armor_Legs_ slot sprites for the third-person paper-doll.
/// </summary>
public static class DeveloperArmorCatalog
{
    private static DeveloperItemDef H(string id, int vanillaId, int slot) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Head, 0, $"Armor_Head_{slot}", 0, 1);
    private static DeveloperItemDef B(string id, int vanillaId, int slot) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Body, 1, $"Armor/Armor_{slot}", 0, 1);
    private static DeveloperItemDef L(string id, int vanillaId, int slot) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Legs, 2, $"Armor_Legs_{slot}", 0, 1);
    private static DeveloperItemDef A(string id, int vanillaId) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Accessory, -1, null, 0, 1);
    private static DeveloperItemDef D(string id, int vanillaId) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Dye, -1, null, 0, 4);
    private static DeveloperItemDef W(string id, int vanillaId, int damage) =>
        new(id, DisplayNames[id], vanillaId, DeveloperItemKind.Weapon, -1, null, damage, 1);

    private static readonly Dictionary<string, string> DisplayNames = new()
    {
        ["RedsHelmet"] = "Red's Helmet",
        ["RedsBreastplate"] = "Red's Breastplate",
        ["RedsLeggings"] = "Red's Leggings",
        ["RedsWings"] = "Red's Wings",
        ["RedsYoyo"] = "Red's Throw",
        ["CenxsTiara"] = "Cenx's Tiara",
        ["CenxsBreastplate"] = "Cenx's Breastplate",
        ["CenxsLeggings"] = "Cenx's Leggings",
        ["CenxsWings"] = "Cenx's Wings",
        ["CenxsDress"] = "Cenx's Dress",
        ["CenxsDressPants"] = "Cenx's Dress Pants",
        ["CrownosMask"] = "Crowno's Mask",
        ["CrownosBreastplate"] = "Crowno's Breastplate",
        ["CrownosLeggings"] = "Crowno's Leggings",
        ["CrownosWings"] = "Crowno's Wings",
        ["WillsHelmet"] = "Will's Helmet",
        ["WillsBreastplate"] = "Will's Breastplate",
        ["WillsLeggings"] = "Will's Leggings",
        ["WillsWings"] = "Will's Wings",
        ["JimsHelmet"] = "Jim's Helmet",
        ["JimsBreastplate"] = "Jim's Breastplate",
        ["JimsLeggings"] = "Jim's Leggings",
        ["JimsWings"] = "Jim's Wings",
        ["AaronsHelmet"] = "Aaron's Helmet",
        ["AaronsBreastplate"] = "Aaron's Breastplate",
        ["AaronsLeggings"] = "Aaron's Leggings",
        ["DTownsHelmet"] = "D-Town's Helmet",
        ["DTownsBreastplate"] = "D-Town's Breastplate",
        ["DTownsLeggings"] = "D-Town's Leggings",
        ["DTownsWings"] = "D-Town's Wings",
        ["BejeweledValkyrieHead"] = "Lazure's Valkyrie Circlet",
        ["BejeweledValkyrieBody"] = "Lazure's Valkyrie Cloak",
        ["BejeweledValkyrieWing"] = "Lazure's Barrier Platform",
        ["ValkyrieYoyo"] = "Valkyrie Yoyo",
        ["Yoraiz0rHead"] = "Yoraiz0r's Recolored Goggles",
        ["Yoraiz0rShirt"] = "Yoraiz0r's Uniform",
        ["Yoraiz0rPants"] = "Yoraiz0r's Skirt",
        ["Yoraiz0rWings"] = "Yoraiz0r's Spell",
        ["Yoraiz0rDarkness"] = "Yoraiz0r's Scowl",
        ["SkiphsHelm"] = "Skiphs' Mask",
        ["SkiphsShirt"] = "Skiphs' Skin",
        ["SkiphsPants"] = "Skiphs' Bear Butt",
        ["SkiphsWings"] = "Skiphs' Paws",
        ["DevDye"] = "Skiphs' Blood",
        ["LokisHelm"] = "Loki's Helmet",
        ["LokisShirt"] = "Loki's Breastplate",
        ["LokisPants"] = "Loki's Greaves",
        ["LokisWings"] = "Loki's Wings",
        ["LokisDye"] = "Loki's Dye",
        ["Arkhalis"] = "Arkhalis",
        ["ArkhalisHat"] = "Arkhalis' Hood",
        ["ArkhalisShirt"] = "Arkhalis' Bodice",
        ["ArkhalisPants"] = "Arkhalis' Tights",
        ["ArkhalisWings"] = "Arkhalis' Lightwings",
        ["LeinforsHat"] = "Leinfors' Hair Protector",
        ["LeinforsShirt"] = "Leinfors' Excessive Style",
        ["LeinforsPants"] = "Leinfors' Fancypants",
        ["LeinforsWings"] = "Leinfors' Prehensile Cloak",
        ["LeinforsAccessory"] = "Leinfors' Luxury Shampoo",
        ["GhostarSkullPin"] = "Ghostar's Soul Jar",
        ["GhostarShirt"] = "Ghostar's Garb",
        ["GhostarPants"] = "Ghostar's Tights",
        ["GhostarsWings"] = "Ghostar's Infinity Eight",
        ["SafemanSunHair"] = "Safeman's Sunny Day",
        ["SafemanSunDress"] = "Safeman's Sun Dress",
        ["SafemanDressLeggings"] = "Safeman's Pink Leggings",
        ["SafemanWings"] = "Safeman's Blanket Cape",
        ["FoodBarbarianHelm"] = "FoodBarbarian's Horned Helm",
        ["FoodBarbarianArmor"] = "FoodBarbarian's Wild Wolf Spaulders",
        ["FoodBarbarianGreaves"] = "FoodBarbarian's Savage Greaves",
        ["FoodBarbarianWings"] = "FoodBarbarian's Tattered Dragon Wings",
        ["GroxTheGreatHelm"] = "Grox The Great's Horned Cowl",
        ["GroxTheGreatArmor"] = "Grox The Great's Chestplate",
        ["GroxTheGreatGreaves"] = "Grox The Great's Greaves",
        ["GroxTheGreatWings"] = "Grox The Great's Wings",
        ["ChickenBonesHead"] = "Chicken Bones' Visor",
        ["ChickenBonesBody"] = "Chicken Bones' Vest",
        ["ChickenBonesLegs"] = "Chicken Bones' Pants",
        ["ChickenBonesWings"] = "Chicken Bones' Wings",
        ["ChickenBonesRobe"] = "Chicken Bones' Robe",
        ["KazzymodusHood"] = "Kazzymodus' Hood",
        ["KazzymodusChestpiece"] = "Kazzymodus' Chestpiece",
        ["KazzymodusLeggings"] = "Kazzymodus' Leggings",
        ["KazzymodusWings"] = "Kazzymodus' Wings",
        ["LunasHead"] = "Luna's Runic Pixie Hood",
        ["LunasBody"] = "Luna's Runic Pixie Shirt",
        ["LunasLegs"] = "Luna's Runic Pixie Pants",
        ["LunasWings"] = "Luna's Runic Pixie Wings",
        ["LunasCloak"] = "Luna's Runic Pixie Cloak",
    };

    public static readonly IReadOnlyDictionary<string, DeveloperItemDef> ItemsById = BuildItems();

    public static readonly DeveloperSetDef[] Sets =
    [
        new(0, "Red", ["RedsHelmet", "RedsBreastplate", "RedsLeggings", "RedsWings", "RedsYoyo"]),
        new(1, "Cenx", ["CenxsTiara", "CenxsBreastplate", "CenxsLeggings", "CenxsWings"]),
        new(2, "CenxDress", ["CenxsTiara", "CenxsDress", "CenxsDressPants", "CenxsWings"]),
        new(3, "Crowno", ["CrownosMask", "CrownosBreastplate", "CrownosLeggings", "CrownosWings"]),
        new(4, "Will", ["WillsHelmet", "WillsBreastplate", "WillsLeggings", "WillsWings"]),
        new(5, "Jim", ["JimsHelmet", "JimsBreastplate", "JimsLeggings", "JimsWings"]),
        new(6, "Aaron", ["AaronsHelmet", "AaronsBreastplate", "AaronsLeggings"]),
        new(7, "DTown", ["DTownsHelmet", "DTownsBreastplate", "DTownsLeggings", "DTownsWings"]),
        new(8, "Lazure", ["BejeweledValkyrieHead", "BejeweledValkyrieBody", "BejeweledValkyrieWing", "ValkyrieYoyo"]),
        new(9, "Yoraiz0r", ["Yoraiz0rHead", "Yoraiz0rDarkness", "Yoraiz0rShirt", "Yoraiz0rPants", "Yoraiz0rWings"]),
        new(10, "Skiphs", ["SkiphsHelm", "SkiphsShirt", "SkiphsPants", "SkiphsWings", "DevDye"]),
        new(11, "Loki", ["LokisHelm", "LokisShirt", "LokisPants", "LokisWings", "LokisDye"]),
        new(12, "Arkhalis", ["Arkhalis", "ArkhalisHat", "ArkhalisShirt", "ArkhalisPants", "ArkhalisWings"]),
        new(13, "Leinfors", ["LeinforsHat", "LeinforsShirt", "LeinforsPants", "LeinforsWings", "LeinforsAccessory"]),
        new(14, "Ghostar", ["GhostarSkullPin", "GhostarShirt", "GhostarPants", "GhostarsWings"]),
        new(15, "Safeman", ["SafemanSunHair", "SafemanSunDress", "SafemanDressLeggings", "SafemanWings"]),
        new(16, "FoodBarbarian", ["FoodBarbarianHelm", "FoodBarbarianArmor", "FoodBarbarianGreaves", "FoodBarbarianWings"]),
        new(17, "GroxTheGreat", ["GroxTheGreatHelm", "GroxTheGreatArmor", "GroxTheGreatGreaves", "GroxTheGreatWings"]),
        new(18, "ChickenBones", ["ChickenBonesHead", "ChickenBonesBody", "ChickenBonesLegs", "ChickenBonesWings", "ChickenBonesRobe"]),
        new(19, "Kazzymodus", ["KazzymodusHood", "KazzymodusChestpiece", "KazzymodusLeggings", "KazzymodusWings"]),
        new(20, "Luna", ["LunasHead", "LunasBody", "LunasLegs", "LunasWings", "LunasCloak"]),
    ];

    public static IEnumerable<DeveloperItemDef> UniqueItems => ItemsById.Values;

    private static Dictionary<string, DeveloperItemDef> BuildItems()
    {
        var items = new Dictionary<string, DeveloperItemDef>();
        void Add(DeveloperItemDef def) => items[def.ItemId] = def;

        Add(H("RedsHelmet", 666, 45));
        Add(H("CenxsTiara", 1554, 106));
        Add(H("CrownosMask", 1557, 107));
        Add(H("WillsHelmet", 1560, 108));
        Add(H("JimsHelmet", 1563, 109));
        Add(H("AaronsHelmet", 1566, 110));
        Add(H("DTownsHelmet", 1580, 111));
        Add(H("BejeweledValkyrieHead", 3226, 181));
        Add(H("Yoraiz0rHead", 3583, 191));
        Add(H("SkiphsHelm", 3585, 192));
        Add(H("LokisHelm", 3589, 193));
        Add(H("ArkhalisHat", 3921, 214));
        Add(H("LeinforsHat", 3925, 215));
        Add(H("GhostarSkullPin", 4732, 235));
        Add(H("SafemanSunHair", 4747, 238));
        Add(H("FoodBarbarianHelm", 4751, 239));
        Add(H("GroxTheGreatHelm", 4755, 240));
        Add(H("ChickenBonesHead", 5583, 284));
        Add(H("KazzymodusHood", 5683, 291));
        Add(H("LunasHead", 6137, 292));
        Add(B("RedsBreastplate", 667, 26));
        Add(B("CenxsBreastplate", 1555, 68));
        Add(B("CenxsDress", 1587, 74));
        Add(B("CrownosBreastplate", 1558, 69));
        Add(B("WillsBreastplate", 1561, 70));
        Add(B("JimsBreastplate", 1564, 71));
        Add(B("AaronsBreastplate", 1567, 72));
        Add(B("DTownsBreastplate", 1581, 73));
        Add(B("BejeweledValkyrieBody", 3227, 183));
        Add(B("Yoraiz0rShirt", 3578, 192));
        Add(B("SkiphsShirt", 3586, 193));
        Add(B("LokisShirt", 3590, 194));
        Add(B("ArkhalisShirt", 3922, 208));
        Add(B("LeinforsShirt", 3926, 209));
        Add(B("GhostarShirt", 4733, 222));
        Add(B("SafemanSunDress", 4748, 225));
        Add(B("FoodBarbarianArmor", 4752, 226));
        Add(B("GroxTheGreatArmor", 4756, 227));
        Add(B("ChickenBonesBody", 5584, 250));
        Add(B("KazzymodusChestpiece", 5684, 259));
        Add(B("LunasBody", 6138, 261));
        Add(L("RedsLeggings", 668, 25));
        Add(L("CenxsLeggings", 1556, 57));
        Add(L("CenxsDressPants", 1588, 63));
        Add(L("CrownosLeggings", 1559, 58));
        Add(L("WillsLeggings", 1562, 59));
        Add(L("JimsLeggings", 1565, 60));
        Add(L("AaronsLeggings", 1568, 61));
        Add(L("DTownsLeggings", 1582, 62));
        Add(L("Yoraiz0rPants", 3579, 132));
        Add(L("SkiphsPants", 3587, 133));
        Add(L("LokisPants", 3591, 134));
        Add(L("ArkhalisPants", 3923, 158));
        Add(L("LeinforsPants", 3927, 159));
        Add(L("GhostarPants", 4734, 203));
        Add(L("SafemanDressLeggings", 4749, 208));
        Add(L("FoodBarbarianGreaves", 4753, 209));
        Add(L("GroxTheGreatGreaves", 4757, 210));
        Add(L("ChickenBonesLegs", 5585, 237));
        Add(L("KazzymodusLeggings", 5685, 251));
        Add(L("LunasLegs", 6139, 253));
        Add(A("RedsWings", 665));
        Add(A("CenxsWings", 1586));
        Add(A("CrownosWings", 1585));
        Add(A("WillsWings", 1584));
        Add(A("JimsWings", 3582));
        Add(A("DTownsWings", 1583));
        Add(A("BejeweledValkyrieWing", 3228));
        Add(A("Yoraiz0rDarkness", 3581));
        Add(A("Yoraiz0rWings", 3580));
        Add(A("SkiphsWings", 3588));
        Add(A("LokisWings", 3592));
        Add(A("ArkhalisWings", 3924));
        Add(A("LeinforsWings", 3928));
        Add(A("LeinforsAccessory", 3929));
        Add(A("GhostarsWings", 4730));
        Add(A("SafemanWings", 4746));
        Add(A("FoodBarbarianWings", 4750));
        Add(A("GroxTheGreatWings", 4754));
        Add(A("ChickenBonesWings", 5586));
        Add(A("ChickenBonesRobe", 5587));
        Add(A("KazzymodusWings", 5686));
        Add(A("LunasWings", 6140));
        Add(A("LunasCloak", 6141));
        Add(D("DevDye", 3024));
        Add(D("LokisDye", 3599));
        Add(W("RedsYoyo", 3287, 70));
        Add(W("ValkyrieYoyo", 3288, 70));
        Add(W("Arkhalis", 3368, 25));
        return items;
    }

    public static bool TryGet(string? itemId, out DeveloperItemDef? def)
    {
        def = null;
        if (string.IsNullOrEmpty(itemId)) return false;
        return ItemsById.TryGetValue(itemId, out def);
    }

    public static bool IsDeveloperItemId(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && ItemsById.ContainsKey(itemId);

    /// <summary>0 = head, 1 = body, 2 = legs, -1 = not a vanity armor piece.</summary>
    public static int ArmorRow(string? itemId) =>
        TryGet(itemId, out var def) ? def!.ArmorRow : -1;

    public static string? ArmorSprite(string? itemId) =>
        TryGet(itemId, out var def) ? def!.SpriteName : null;

    public static DeveloperSetDef? SetAt(int index) =>
        index >= 0 && index < Sets.Length ? Sets[index] : null;
}
