using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CRITTER-BUGNET-SOURCES: all 34 remaining critter items have natural
/// AmbientCritter catalog entries, vanilla sprites and catchItem mappings.
/// </summary>
[TestSuite]
public partial class CritterBugNetSourceTests
{
    private static readonly string[] ExpectedCritters =
    [
        "Goldfish", "Firefly", "Mouse", "LightningBug", "Snail", "GlowingSnail", "Bird", "Squirrel",
        "Bunny", "Frog", "Duck", "Scorpion", "Penguin", "Grasshopper", "Grubby", "Sluggy", "Buggy",
        "SquirrelRed", "BlackDragonfly", "BlueDragonfly", "GreenDragonfly", "OrangeDragonfly",
        "RedDragonfly", "YellowDragonfly", "GoldDragonfly", "Seagull", "Owl", "Turtle", "TurtleJungle",
        "ScarletMacaw", "BlueMacaw", "Toucan", "YellowCockatiel", "GrayCockatiel",
        "GoldGoldfish", "Grebe",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void CritterCatalogCoversAllRemainingCritterItemsAndSprites()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(CritterCatalog.All.Length).IsEqual(40);
        var itemIds = CritterCatalog.AllItemIds;
        AssertInt(itemIds.Length).IsEqual(36);
        AssertInt(itemIds.Distinct(StringComparer.Ordinal).Count()).IsEqual(36);
        AssertInt(CritterCatalog.All.Select(c => c.TypeId).Distinct(StringComparer.Ordinal).Count()).IsEqual(40);
        AssertInt(itemIds.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(ExpectedCritters.OrderBy(x => x, StringComparer.Ordinal))
            ? 1 : 0).OverrideFailureMessage("Critter item list mismatch").IsEqual(1);

        foreach (var info in CritterCatalog.All)
        {
            AssertBool(Terraria3D.items.ItemRegistry.Exists(info.ItemId) || !info.Catchable || info.TypeId == "BoundTownSlimeYellow")
                .OverrideFailureMessage($"Missing item {info.ItemId} for {info.TypeId}").IsTrue();
            if (!string.IsNullOrEmpty(info.ItemId))
            {
                AssertBool(items.ContainsKey(info.ItemId)).OverrideFailureMessage($"Missing item {info.ItemId}").IsTrue();
                AssertBool(CritterCatalog.TryGetByItem(info.ItemId, out var byItem) && byItem.ItemId == info.ItemId).IsTrue();
            }
            AssertBool(CritterCatalog.TryGetByType(info.TypeId, out var byType) && byType.ItemId == info.ItemId).IsTrue();
            AssertInt(info.Frames).OverrideFailureMessage($"Invalid frames for {info.TypeId}").IsGreater(0);
            AssertInt(info.WidthPx).OverrideFailureMessage($"Invalid width for {info.TypeId}").IsGreater(0);
            AssertInt(info.HeightPx).OverrideFailureMessage($"Invalid height for {info.TypeId}").IsGreater(0);
            AssertBool(info.Biomes.Length > 0).OverrideFailureMessage($"Missing biomes for {info.TypeId}").IsTrue();
            AssertBool(info.Depths.Length > 0).OverrideFailureMessage($"Missing depths for {info.TypeId}").IsTrue();
            AssertObject(LocalAssets.Image($"NPC_{info.Sheet}"))
                .OverrideFailureMessage($"Missing vanilla sprite NPC_{info.Sheet} for {info.TypeId}").IsNotNull();
        }
    }
}
