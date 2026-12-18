using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Biome torch items referenced by TorchGodCatalog.StyleItemId for Torch God
/// biome swapping, placed torch icons and journey research.</summary>
internal static class VanillaBiomeTorchItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("DemonTorch", new ItemType(DisplayName: "Demon Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("IceTorch", new ItemType(DisplayName: "Ice Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("BoneTorch", new ItemType(DisplayName: "Bone Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("DesertTorch", new ItemType(DisplayName: "Desert Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("CorruptTorch", new ItemType(DisplayName: "Corrupt Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("CrimsonTorch", new ItemType(DisplayName: "Crimson Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("HallowedTorch", new ItemType(DisplayName: "Hallowed Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("JungleTorch", new ItemType(DisplayName: "Jungle Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("MushroomTorch", new ItemType(DisplayName: "Mushroom Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("ShimmerTorch", new ItemType(DisplayName: "Aether Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
    }
}
