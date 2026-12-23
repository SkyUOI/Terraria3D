using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Base accessory components and stackable upgrades: angler/fishing tackle,
/// ninja gear, yoyo bags/strings, builder gizmo pack + Hand of Creation, fish finder,
/// shark/stinger necklace and new 1.4.8.5 barb/band/sash accessories. Recipes live
/// in VanillaRecipes (Tinkerer's Workshop mapped to IronAnvil). Special accessory
/// effects remain data-only until Player.cs work lands.
/// </summary>
internal static class VanillaAccessoryUpgradeItems2
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("HighTestFishingLine", new ItemType(DisplayName: "High Test Fishing Line", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AnglerEarring", new ItemType(DisplayName: "Angler Earring", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TackleBox", new ItemType(DisplayName: "Tackle Box", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LavaFishingHook", new ItemType(DisplayName: "Lavaproof Fishing Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlackBelt", new ItemType(DisplayName: "Black Belt", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Tabi", new ItemType(DisplayName: "Tabi", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("YoYoGlove", new ItemType(DisplayName: "Yoyo Glove", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("StrungCounterweight", new ItemType(DisplayName: "Strung Counterweight", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MagicString", new ItemType(DisplayName: "Magic String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BrickLayer", new ItemType(DisplayName: "Brick Layer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ExtendoGrip", new ItemType(DisplayName: "Extendo Grip", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PaintSprayer", new ItemType(DisplayName: "Paint Sprayer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PortableCementMixer", new ItemType(DisplayName: "Portable Cement Mixer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TreasureMagnet", new ItemType(DisplayName: "Treasure Magnet", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PortableStool", new ItemType(DisplayName: "Step Stool", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AncientChisel", new ItemType(DisplayName: "Ancient Chisel", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FishermansGuide", new ItemType(DisplayName: "Fisherman's Pocket Guide", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WeatherRadio", new ItemType(DisplayName: "Weather Radio", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Sextant", new ItemType(DisplayName: "Sextant", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SharkToothNecklace", new ItemType(DisplayName: "Shark Tooth Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MobiusStrip", new ItemType(DisplayName: "Mobius Strip", Category: ItemCategory.Accessory, MaxStack: 1, WhipRangeBonus: 0.1f));
        mod.AddItem("SharpBarb", new ItemType(DisplayName: "Razortip", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PoisonBarb", new ItemType(DisplayName: "Poison Barb", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TimerCrit", new ItemType(DisplayName: "Enchanted Timer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlyingCarpet", new ItemType(DisplayName: "Flying Carpet", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HandWarmer", new ItemType(DisplayName: "Hand Warmer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AnglerTackleBag", new ItemType(DisplayName: "Angler Tackle Bag", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LavaproofTackleBag", new ItemType(DisplayName: "Lavaproof Tackle Bag", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MasterNinjaGear", new ItemType(DisplayName: "Master Ninja Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("YoyoBag", new ItemType(DisplayName: "Yoyo Bag", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MagicYoyoBag", new ItemType(DisplayName: "Magic Yoyo Bag", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ArchitectGizmoPack", new ItemType(DisplayName: "Architect Gizmo Pack", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HandOfCreation", new ItemType(DisplayName: "Hand Of Creation", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FishFinder", new ItemType(DisplayName: "Fish Finder", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("StingerNecklace", new ItemType(DisplayName: "Stinger Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("OuroborosRing", new ItemType(DisplayName: "Ouroboros Ring", Category: ItemCategory.Accessory, MaxStack: 1, WhipRangeBonus: 0.1f));
        mod.AddItem("SweetBarb", new ItemType(DisplayName: "Sweet Barb", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CatalystBand", new ItemType(DisplayName: "Catalyst Band", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MysticArtsSash", new ItemType(DisplayName: "Mystic Arts Sash", Category: ItemCategory.Accessory, MaxStack: 1, LifeRegenBonus: 2f));
    }
}
