using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Core vanilla materials, placeable blocks/resources, bars and crafting stations.</summary>
internal static class VanillaMaterialItems
{
    public static void Register(TerrariaMod mod)
    {
        // Materials
        mod.AddItem("Gel", new ItemType(
            DisplayName: "Gel",
            Category: ItemCategory.Material,
            MaxStack: 999));

        // Vanilla ItemID 3111 Pink Gel (Pinky 25-50 drop; Item.cs alpha 100, value 15).
        mod.AddItem("PinkGel", new ItemType(
            DisplayName: "Pink Gel",
            Category: ItemCategory.Material,
            MaxStack: 999));

        // Blocks
        mod.AddItem("Wood", new ItemType(
            DisplayName: "Wood",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("DirtBlock", new ItemType(
            DisplayName: "Dirt Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("StoneBlock", new ItemType(
            DisplayName: "Stone Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("SandBlock", new ItemType(
            DisplayName: "Sand Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("SnowBlock", new ItemType(
            DisplayName: "Snow Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("MudBlock", new ItemType(
            DisplayName: "Mud Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("CopperOre", new ItemType(
            DisplayName: "Copper Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("IronOre", new ItemType(
            DisplayName: "Iron Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("SilverOre", new ItemType(
            DisplayName: "Silver Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("GoldOre", new ItemType(
            DisplayName: "Gold Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("MythrilOre", new ItemType(
            DisplayName: "Mythril Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("OrichalcumOre", new ItemType(
            DisplayName: "Orichalcum Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("CobaltOre", new ItemType(
            DisplayName: "Cobalt Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("PalladiumOre", new ItemType(
            DisplayName: "Palladium Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("AdamantiteOre", new ItemType(
            DisplayName: "Adamantite Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("TitaniumOre", new ItemType(
            DisplayName: "Titanium Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("Meteorite", new ItemType(
            DisplayName: "Meteorite",
            Category: ItemCategory.Block,
            MaxStack: 999));

        mod.AddItem("MeteoriteBar", new ItemType(
            DisplayName: "Meteorite Bar",
            Category: ItemCategory.Material,
            MaxStack: 99));

        mod.AddItem("MeteoriteBrick", new ItemType(
            DisplayName: "Meteorite Brick",
            Category: ItemCategory.Block,
            MaxStack: 999));

        // Metal Bars & Crafting Stations
        mod.AddItem("CopperBar", new ItemType(DisplayName: "Copper Bar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("IronBar", new ItemType(DisplayName: "Iron Bar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SilverBar", new ItemType(DisplayName: "Silver Bar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldBar", new ItemType(DisplayName: "Gold Bar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("WorkBench", new ItemType(DisplayName: "Work Bench", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("Furnace", new ItemType(DisplayName: "Furnace", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("IronAnvil", new ItemType(DisplayName: "Iron Anvil", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("Chest", new ItemType(DisplayName: "Chest", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Stores up to 40 stacks of items"));
        mod.AddItem("WoodenTable", new ItemType(DisplayName: "Wooden Table", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Flat surface for NPC housing"));
        mod.AddItem("WoodenChair", new ItemType(DisplayName: "Wooden Chair", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Comfort item for NPC housing"));
        mod.AddItem("WoodenDoor", new ItemType(DisplayName: "Wooden Door", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Entryway for NPC housing"));
        mod.AddItem("WoodWall", new ItemType(DisplayName: "Wood Wall", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Background wall for houses"));
        mod.AddItem("StoneWall", new ItemType(DisplayName: "Stone Wall", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Background wall for houses"));
        mod.AddItem("WoodPlatform", new ItemType(DisplayName: "Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
    }
}
