using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// 26 craftable brick / crafted-stone terrain blocks with exact Recipe.cs recipes.
/// Voxel cube models and atlas rows are appended in BlockPalette.TerrainRows;
/// Blocks.BlockIdFromItem/DropItemId provide placement and mining drops.
/// </summary>
internal static class VanillaTerrainBrickItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("GrayBrick", new ItemType(DisplayName: "Gray Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedBrick", new ItemType(DisplayName: "Red Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperBrick", new ItemType(DisplayName: "Copper Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SilverBrick", new ItemType(DisplayName: "Silver Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldBrick", new ItemType(DisplayName: "Gold Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinBrick", new ItemType(DisplayName: "Tin Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TungstenBrick", new ItemType(DisplayName: "Tungsten Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlatinumBrick", new ItemType(DisplayName: "Platinum Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IronBrick", new ItemType(DisplayName: "Iron Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LeadBrick", new ItemType(DisplayName: "Lead Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianBrick", new ItemType(DisplayName: "Obsidian Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HellstoneBrick", new ItemType(DisplayName: "Hellstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowBrick", new ItemType(DisplayName: "Snow Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IceBrick", new ItemType(DisplayName: "Ice Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneBrick", new ItemType(DisplayName: "Sandstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlstoneBrick", new ItemType(DisplayName: "Pearlstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonstoneBrick", new ItemType(DisplayName: "Ebonstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MudstoneBlock", new ItemType(DisplayName: "Mudstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CobaltBrick", new ItemType(DisplayName: "Cobalt Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MythrilBrick", new ItemType(DisplayName: "Mythril Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AdamantiteBeam", new ItemType(DisplayName: "Adamantite Beam", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalladiumColumn", new ItemType(DisplayName: "Palladium Column", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BubblegumBlock", new ItemType(DisplayName: "Bubblegum Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TitanstoneBlock", new ItemType(DisplayName: "Titanstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBrick", new ItemType(DisplayName: "Luminite Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalBlock", new ItemType(DisplayName: "Crystal Block", Category: ItemCategory.Block, MaxStack: 999));
    }
}
