using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Placeable terrain items whose voxel blocks and textures already exist in
/// BlockPalette/BlockInfo. Item names match Localization Items.json; placement
/// and mining drops are wired in Blocks.BlockIdFromItem/DropItemId.
/// </summary>
internal static class VanillaPlaceableTerrainItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Sandstone", new ItemType(DisplayName: "Sandstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshBlock", new ItemType(DisplayName: "Flesh Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdBrick", new ItemType(DisplayName: "Lihzahrd Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerBlock", new ItemType(DisplayName: "Aetherium Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlsandBlock", new ItemType(DisplayName: "Pearlsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueBrick", new ItemType(DisplayName: "Blue Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenBrick", new ItemType(DisplayName: "Green Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkBrick", new ItemType(DisplayName: "Pink Brick", Category: ItemCategory.Block, MaxStack: 999));
    }
}
