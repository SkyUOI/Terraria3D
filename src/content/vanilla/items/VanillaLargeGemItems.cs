using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Capture-the-Gem large gem items (Item.cs large gem defaults) with exact
/// Recipe.cs 15-gem Iron Anvil recipes; 3D drop models are wired by the item
/// art pipeline catalog.
/// </summary>
internal static class VanillaLargeGemItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("LargeAmethyst", new ItemType(DisplayName: "Large Amethyst", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeTopaz", new ItemType(DisplayName: "Large Topaz", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeSapphire", new ItemType(DisplayName: "Large Sapphire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeEmerald", new ItemType(DisplayName: "Large Emerald", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeRuby", new ItemType(DisplayName: "Large Ruby", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeDiamond", new ItemType(DisplayName: "Large Diamond", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LargeAmber", new ItemType(DisplayName: "Large Amber", Category: ItemCategory.Material, MaxStack: 999));
    }
}
