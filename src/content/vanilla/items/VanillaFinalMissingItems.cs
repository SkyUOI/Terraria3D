using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Last 14 vanilla 1.4.8.5 items that were still missing from the registry (placeable furniture
/// and mechanism items, Ruler, Music Box, Seaweed, Yellow Marigold, Explosive Bunny, Shellphone
/// and the placeable Demon Altar) with original Items.json names and Item_*.png sprites.
/// </summary>
internal static class VanillaFinalMissingItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Bathtub", new ItemType(DisplayName: "Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Candelabra", new ItemType(DisplayName: "Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Toilet", new ItemType(DisplayName: "Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Ruler", new ItemType(DisplayName: "Ruler", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("MusicBox", new ItemType(DisplayName: "Music Box", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Seaweed", new ItemType(DisplayName: "Seaweed", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("Cannon", new ItemType(DisplayName: "Cannon", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cannonball", new ItemType(DisplayName: "Cannonball", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowMarigold", new ItemType(DisplayName: "Yellow Marigold", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ExplosiveBunny", new ItemType(DisplayName: "Explosive Bunny", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TargetDummy", new ItemType(DisplayName: "Target Dummy", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Bubble", new ItemType(DisplayName: "Bubble", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Shellphone", new ItemType(DisplayName: "Shellphone (Home)", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("DemonAltar", new ItemType(DisplayName: "Demon Altar", Category: ItemCategory.Block, MaxStack: 999));
    }
}
