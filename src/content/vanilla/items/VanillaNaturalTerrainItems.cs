using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Natural and crafted specialty terrain blocks with exact Item.cs placement and Recipe.cs recipes.
/// Voxel cube models and atlas rows are appended after the first terrain-brick batch in BlockPalette.TerrainRows.
/// </summary>
internal static class VanillaNaturalTerrainItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("AshBlock", new ItemType(DisplayName: "Ash Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonsandBlock", new ItemType(DisplayName: "Ebonsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IridescentBrick", new ItemType(DisplayName: "Iridescent Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteBrick", new ItemType(DisplayName: "Demonite Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CandyCaneBlock", new ItemType(DisplayName: "Candy Cane Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenCandyCaneBlock", new ItemType(DisplayName: "Green Candy Cane Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowBrick", new ItemType(DisplayName: "Rainbow Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cloud", new ItemType(DisplayName: "Cloud", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeBlock", new ItemType(DisplayName: "Slime Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainCloud", new ItemType(DisplayName: "Rain Cloud", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneBlock", new ItemType(DisplayName: "Bone Block", Category: ItemCategory.Block, MaxStack: 999));
        // WorldGen.KillTile_GetItemDrops case 40: ClayBlock drops ClayBlock item 133.
        mod.AddItem("ClayBlock", new ItemType(DisplayName: "Clay Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenSlimeBlock", new ItemType(DisplayName: "Frozen Slime Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AsphaltBlock", new ItemType(DisplayName: "Asphalt Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SunplateBlock", new ItemType(DisplayName: "Sunplate Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsandBlock", new ItemType(DisplayName: "Crimsand Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmethystGemsparkBlock", new ItemType(DisplayName: "Amethyst Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TopazGemsparkBlock", new ItemType(DisplayName: "Topaz Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SapphireGemsparkBlock", new ItemType(DisplayName: "Sapphire Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmeraldGemsparkBlock", new ItemType(DisplayName: "Emerald Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RubyGemsparkBlock", new ItemType(DisplayName: "Ruby Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiamondGemsparkBlock", new ItemType(DisplayName: "Diamond Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmberGemsparkBlock", new ItemType(DisplayName: "Amber Gemspark Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneSlab", new ItemType(DisplayName: "Stone Slab", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneSlab", new ItemType(DisplayName: "Sandstone Slab", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperPlating", new ItemType(DisplayName: "Copper Plating", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CoralstoneBlock", new ItemType(DisplayName: "Coralstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinPlating", new ItemType(DisplayName: "Tin Plating", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterfallBlock", new ItemType(DisplayName: "Waterfall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavafallBlock", new ItemType(DisplayName: "Lavafall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConfettiBlock", new ItemType(DisplayName: "Confetti Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConfettiBlockBlack", new ItemType(DisplayName: "Midnight Confetti Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyfallBlock", new ItemType(DisplayName: "Honeyfall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Marble", new ItemType(DisplayName: "Marble Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Granite", new ItemType(DisplayName: "Granite Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkSlimeBlock", new ItemType(DisplayName: "Pink Slime Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandFallBlock", new ItemType(DisplayName: "Sandfall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowFallBlock", new ItemType(DisplayName: "Snowfall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowCloudBlock", new ItemType(DisplayName: "Snow Cloud", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaCloud", new ItemType(DisplayName: "Lava Cloud", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarCloud", new ItemType(DisplayName: "Star Cloud", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowCloud", new ItemType(DisplayName: "Rainbow Cloud", Category: ItemCategory.Block, MaxStack: 999));
    }
}
