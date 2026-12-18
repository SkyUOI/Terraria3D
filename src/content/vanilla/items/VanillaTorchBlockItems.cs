using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Block items used as ingredients for the remaining vanilla biome torch recipes.</summary>
internal static class VanillaTorchBlockItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("IceBlock", new ItemType(DisplayName: "Ice Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PurpleIceBlock", new ItemType(DisplayName: "Purple Ice Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkIceBlock", new ItemType(DisplayName: "Pink Ice Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedIceBlock", new ItemType(DisplayName: "Red Ice Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HardenedSand", new ItemType(DisplayName: "Hardened Sand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptHardenedSand", new ItemType(DisplayName: "Hardened Ebonsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonHardenedSand", new ItemType(DisplayName: "Hardened Crimsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowHardenedSand", new ItemType(DisplayName: "Hardened Pearlsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonstoneBlock", new ItemType(DisplayName: "Ebonstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimstoneBlock", new ItemType(DisplayName: "Crimstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlstoneBlock", new ItemType(DisplayName: "Pearlstone Block", Category: ItemCategory.Block, MaxStack: 999));
    }
}
