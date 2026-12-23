using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Herbs, seeds, saplings and alchemy/crafting materials. Display names match
/// vanilla Items.ItemName and icons are the original Item_*.png sprites.
/// Planting/growth and herb harvesting systems are not implemented yet; these
/// items are registered as Material stacks for recipes and Journey/GiveItem.
/// </summary>
internal static class VanillaFloraAlchemyItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Acorn", new ItemType(DisplayName: "Acorn", Category: ItemCategory.Material, MaxStack: 999));

        // Herbs.
        mod.AddItem("Moonglow", new ItemType(DisplayName: "Moonglow", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Blinkroot", new ItemType(DisplayName: "Blinkroot", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Deathweed", new ItemType(DisplayName: "Deathweed", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Waterleaf", new ItemType(DisplayName: "Waterleaf", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Fireblossom", new ItemType(DisplayName: "Fireblossom", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Shiverthorn", new ItemType(DisplayName: "Shiverthorn", Category: ItemCategory.Material, MaxStack: 999));

        // Crafting / alchemy materials.
        mod.AddItem("WormTooth", new ItemType(DisplayName: "Worm Tooth", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlackLens", new ItemType(DisplayName: "Black Lens", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Leather", new ItemType(DisplayName: "Leather", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SharkFin", new ItemType(DisplayName: "Shark Fin", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Feather", new ItemType(DisplayName: "Feather", Category: ItemCategory.Material, MaxStack: 999));

        // Grass and herb seeds.
        mod.AddItem("GrassSeeds", new ItemType(DisplayName: "Grass Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MushroomGrassSeeds", new ItemType(DisplayName: "Mushroom Grass Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("JungleGrassSeeds", new ItemType(DisplayName: "Jungle Grass Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DaybloomSeeds", new ItemType(DisplayName: "Daybloom Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MoonglowSeeds", new ItemType(DisplayName: "Moonglow Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlinkrootSeeds", new ItemType(DisplayName: "Blinkroot Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DeathweedSeeds", new ItemType(DisplayName: "Deathweed Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("WaterleafSeeds", new ItemType(DisplayName: "Waterleaf Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FireblossomSeeds", new ItemType(DisplayName: "Fireblossom Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("HallowedSeeds", new ItemType(DisplayName: "Hallowed Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ShiverthornSeeds", new ItemType(DisplayName: "Shiverthorn Seeds", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PumpkinSeed", new ItemType(DisplayName: "Pumpkin Seed", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AshGrassSeeds", new ItemType(DisplayName: "Ash Grass Seeds", Category: ItemCategory.Material, MaxStack: 999));

        // Gemcorn seeds and vanity tree saplings.
        mod.AddItem("GemTreeTopazSeed", new ItemType(DisplayName: "Topaz Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeAmethystSeed", new ItemType(DisplayName: "Amethyst Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeSapphireSeed", new ItemType(DisplayName: "Sapphire Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeEmeraldSeed", new ItemType(DisplayName: "Emerald Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeRubySeed", new ItemType(DisplayName: "Ruby Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeDiamondSeed", new ItemType(DisplayName: "Diamond Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GemTreeAmberSeed", new ItemType(DisplayName: "Amber Gemcorn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VanityTreeSakuraSeed", new ItemType(DisplayName: "Sakura Sapling", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VanityTreeYellowWillowSeed", new ItemType(DisplayName: "Yellow Willow Sapling", Category: ItemCategory.Material, MaxStack: 999));

        mod.AddItem("SkyBlueFlower", new ItemType(DisplayName: "Sky Blue Flower", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Hay", new ItemType(DisplayName: "Hay", Category: ItemCategory.Material, MaxStack: 999));
    }
}
