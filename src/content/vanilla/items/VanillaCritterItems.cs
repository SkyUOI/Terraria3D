using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Captured vanilla critter items referenced by statues/bug netting plus the four
/// seasonal Heart/Star statue pickup treats. Bait powers (17 critters) are read by
/// FishingLoot/FishingSystem; critter release/caging and seasonal statue selection
/// are not implemented yet.
/// </summary>
internal static class VanillaCritterItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Bird", new ItemType(DisplayName: "Bird", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlackDragonfly", new ItemType(DisplayName: "Black Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlueDragonfly", new ItemType(DisplayName: "Blue Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlueMacaw", new ItemType(DisplayName: "Blue Macaw", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Buggy", new ItemType(DisplayName: "Buggy", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Bunny", new ItemType(DisplayName: "Bunny", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CandyApple", new ItemType(DisplayName: "Candy Apple", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("CandyCane", new ItemType(DisplayName: "Candy Cane", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("Duck", new ItemType(DisplayName: "Duck", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Firefly", new ItemType(DisplayName: "Firefly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Frog", new ItemType(DisplayName: "Frog", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GlowingSnail", new ItemType(DisplayName: "Glowing Snail", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldDragonfly", new ItemType(DisplayName: "Gold Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Goldfish", new ItemType(DisplayName: "Goldfish", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Grasshopper", new ItemType(DisplayName: "Grasshopper", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GrayCockatiel", new ItemType(DisplayName: "Gray Cockatiel", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GreenDragonfly", new ItemType(DisplayName: "Green Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Grubby", new ItemType(DisplayName: "Grubby", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LightningBug", new ItemType(DisplayName: "Lightning Bug", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Mouse", new ItemType(DisplayName: "Mouse", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("OrangeDragonfly", new ItemType(DisplayName: "Orange Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Owl", new ItemType(DisplayName: "Owl", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Penguin", new ItemType(DisplayName: "Penguin", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedDragonfly", new ItemType(DisplayName: "Red Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ScarletMacaw", new ItemType(DisplayName: "Scarlet Macaw", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Scorpion", new ItemType(DisplayName: "Scorpion", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Seagull", new ItemType(DisplayName: "Seagull", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Sluggy", new ItemType(DisplayName: "Sluggy", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Snail", new ItemType(DisplayName: "Snail", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SoulCake", new ItemType(DisplayName: "Soul Cake", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("Squirrel", new ItemType(DisplayName: "Squirrel", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SquirrelRed", new ItemType(DisplayName: "Red Squirrel", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SugarPlum", new ItemType(DisplayName: "Sugar Plum", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("Toucan", new ItemType(DisplayName: "Toucan", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Turtle", new ItemType(DisplayName: "Turtle", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TurtleJungle", new ItemType(DisplayName: "Jungle Turtle", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Worm", new ItemType(DisplayName: "Worm", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("YellowCockatiel", new ItemType(DisplayName: "Yellow Cockatiel", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("YellowDragonfly", new ItemType(DisplayName: "Yellow Dragonfly", Category: ItemCategory.Material, MaxStack: 999));
    }
}
