using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable terrain blocks and platforms with real textured cube/platform voxel models,
/// exact Recipe.cs recipes and original Item_*.png icons. Appended to BlockPalette after existing rows so legacy IDs stay fixed.
/// </summary>
internal static class VanillaRemainingTerrainModelItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("ChlorophyteBrick", new ItemType(DisplayName: "Chlorophyte Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneBrick", new ItemType(DisplayName: "Crimtane Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShroomitePlating", new ItemType(DisplayName: "Shroomite Plating", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimstoneBrick", new ItemType(DisplayName: "Crimstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SmoothSandstone", new ItemType(DisplayName: "Smooth Sandstone", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarBrick", new ItemType(DisplayName: "Solar Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexBrick", new ItemType(DisplayName: "Vortex Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaBrick", new ItemType(DisplayName: "Nebula Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustBrick", new ItemType(DisplayName: "Stardust Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldStarryGlassBlock", new ItemType(DisplayName: "Gold Starry Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueStarryGlassBlock", new ItemType(DisplayName: "Blue Starry Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmethystStoneBlock", new ItemType(DisplayName: "Amethyst Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TopazStoneBlock", new ItemType(DisplayName: "Topaz Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SapphireStoneBlock", new ItemType(DisplayName: "Sapphire Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmeraldStoneBlock", new ItemType(DisplayName: "Emerald Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RubyStoneBlock", new ItemType(DisplayName: "Ruby Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiamondStoneBlock", new ItemType(DisplayName: "Diamond Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmberStoneBlock", new ItemType(DisplayName: "Amber Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerBrick", new ItemType(DisplayName: "Aetherium Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarBlock", new ItemType(DisplayName: "Fallen Star Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedBrick", new ItemType(DisplayName: "Hallowed Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicBrick", new ItemType(DisplayName: "Gothic Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeBlock", new ItemType(DisplayName: "Office Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenBlock", new ItemType(DisplayName: "Forbidden Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterBlock", new ItemType(DisplayName: "Aquarium Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBlockSolar", new ItemType(DisplayName: "Solar Fragment Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBlockVortex", new ItemType(DisplayName: "Vortex Fragment Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBlockNebula", new ItemType(DisplayName: "Nebula Fragment Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBlockStardust", new ItemType(DisplayName: "Stardust Fragment Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalPlatform", new ItemType(DisplayName: "Crystal Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdPlatform", new ItemType(DisplayName: "Lihzahrd Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshPlatform", new ItemType(DisplayName: "Flesh Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenPlatform", new ItemType(DisplayName: "Frozen Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StonePlatform", new ItemType(DisplayName: "Stone Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodPlatform", new ItemType(DisplayName: "Ash Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudPlatform", new ItemType(DisplayName: "Cloud Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemonitePlatform", new ItemType(DisplayName: "Demonite Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowPlatform", new ItemType(DisplayName: "Snow Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinePlatform", new ItemType(DisplayName: "Pine Platform", Category: ItemCategory.Block, MaxStack: 999));
    }
}
