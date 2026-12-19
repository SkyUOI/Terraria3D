using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining placeable extras parsed from vanilla Recipe.cs main recipe table: echo walls, EchoPlatform,
/// BambooFence, hanging pots, jars, cages, boulders, furniture/station items and required support items.
/// Block/Material placeholders with original Items.json names and Item_*.png icons until integration.
/// </summary>
internal static class VanillaRemainingPlaceableExtrasItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("GoblinBattleStandard", new ItemType(DisplayName: "Goblin Battle Standard", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FairyBell", new ItemType(DisplayName: "Fairy Bell", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshCloningVaat", new ItemType(DisplayName: "Flesh Cloning Vat", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Seashell", new ItemType(DisplayName: "Seashell", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianHolobookcase", new ItemType(DisplayName: "Martian Holobookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EnchantedNightcrawler", new ItemType(DisplayName: "Enchanted Nightcrawler", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CageEnchantedNightcrawler", new ItemType(DisplayName: "Enchanted Nightcrawler Cage", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CageBuggy", new ItemType(DisplayName: "Buggy Cage", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CageGrubby", new ItemType(DisplayName: "Grubby Cage", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CageSluggy", new ItemType(DisplayName: "Sluggy Cage", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FairyCritterPink", new ItemType(DisplayName: "Pink Fairy", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FairyCritterGreen", new ItemType(DisplayName: "Green Fairy", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FairyCritterBlue", new ItemType(DisplayName: "Blue Fairy", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShellPileBlock", new ItemType(DisplayName: "Shell Pile", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LesionStation", new ItemType(DisplayName: "Decay Chamber", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenMoss", new ItemType(DisplayName: "Green Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BrownMoss", new ItemType(DisplayName: "Brown Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedMoss", new ItemType(DisplayName: "Red Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueMoss", new ItemType(DisplayName: "Blue Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PurpleMoss", new ItemType(DisplayName: "Purple Moss", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderStatue", new ItemType(DisplayName: "Boulder Statue", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmethystEcho", new ItemType(DisplayName: "Amethyst Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TopazEcho", new ItemType(DisplayName: "Topaz Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SapphireEcho", new ItemType(DisplayName: "Sapphire Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmeraldEcho", new ItemType(DisplayName: "Emerald Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RubyEcho", new ItemType(DisplayName: "Ruby Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiamondEcho", new ItemType(DisplayName: "Diamond Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave1Echo", new ItemType(DisplayName: "Green Mossy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave2Echo", new ItemType(DisplayName: "Brown Mossy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave3Echo", new ItemType(DisplayName: "Red Mossy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave4Echo", new ItemType(DisplayName: "Blue Mossy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave5Echo", new ItemType(DisplayName: "Purple Mossy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmberStoneWallEcho", new ItemType(DisplayName: "Amber Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkFairyJar", new ItemType(DisplayName: "Pink Fairy Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenFairyJar", new ItemType(DisplayName: "Green Fairy Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueFairyJar", new ItemType(DisplayName: "Blue Fairy Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooFence", new ItemType(DisplayName: "Bamboo Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HellButterfly", new ItemType(DisplayName: "Hell Butterfly", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HellButterflyJar", new ItemType(DisplayName: "Hell Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lavafly", new ItemType(DisplayName: "Lavafly", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaflyinaBottle", new ItemType(DisplayName: "Lavafly in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspended", new ItemType(DisplayName: "Hanging Pot", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedDaybloom", new ItemType(DisplayName: "Hanging Daybloom", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedMoonglow", new ItemType(DisplayName: "Hanging Moonglow", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedWaterleaf", new ItemType(DisplayName: "Hanging Waterleaf", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedShiverthorn", new ItemType(DisplayName: "Hanging Shiverthorn", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedBlinkroot", new ItemType(DisplayName: "Hanging Blinkroot", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedDeathweedCorrupt", new ItemType(DisplayName: "Hanging Corrupt Deathweed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedDeathweedCrimson", new ItemType(DisplayName: "Hanging Crimson Deathweed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PotSuspendedFireblossom", new ItemType(DisplayName: "Hanging Fireblossom", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BrazierSuspended", new ItemType(DisplayName: "Hanging Brazier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VolcanoSmall", new ItemType(DisplayName: "Mini Volcano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VolcanoLarge", new ItemType(DisplayName: "Large Volcano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EchoPlatform", new ItemType(DisplayName: "Echo Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TNTBarrel", new ItemType(DisplayName: "TNT Barrel", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EchoMonolith", new ItemType(DisplayName: "Echo Chamber", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Shimmerfly", new ItemType(DisplayName: "Faeling", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerflyinaBottle", new ItemType(DisplayName: "Faeling in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BouncyBoulder", new ItemType(DisplayName: "Bouncy Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LifeCrystalBoulder", new ItemType(DisplayName: "Life Crystal Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowBoulder", new ItemType(DisplayName: "Rainbow Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Poulder", new ItemType(DisplayName: "Poo Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaBoulder", new ItemType(DisplayName: "Lava Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderBoulder", new ItemType(DisplayName: "Spider Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Ghoulder", new ItemType(DisplayName: "Ghoulder", Category: ItemCategory.Block, MaxStack: 999));
    }
}
