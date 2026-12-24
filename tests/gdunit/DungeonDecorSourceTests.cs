using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DUNGEON-HELL-DECOR-SOURCES: 10 remaining dungeon/Underworld vases,
/// lamps, chandeliers and candelabras have registered items, models and sites.
/// </summary>
[TestSuite]
public partial class DungeonDecorSourceTests
{
    private static readonly string[] ExpectedDecor =
    [
        "BlueDungeonVase", "GreenDungeonVase", "PinkDungeonVase", "ObsidianVase",
        "BlueDungeonLamp", "GreenDungeonChandelier", "PinkDungeonChandelier", "ObsidianChandelier",
        "GreenDungeonCandelabra", "PinkDungeonCandelabra",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void DungeonAndObsidianDecorHaveRegisteredItemsAndWorldSites()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(DungeonDecorRules.Sites.Length).IsEqual(10);
        var ids = DungeonDecorRules.AllItemIds;
        AssertInt(ids.Length).IsEqual(10);
        AssertInt(ids.Distinct(StringComparer.Ordinal).Count()).IsEqual(10);
        AssertInt(ids.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(ExpectedDecor.OrderBy(x => x, StringComparer.Ordinal))
            ? 1 : 0).OverrideFailureMessage("Dungeon decor list mismatch").IsEqual(1);
        AssertInt(DungeonDecorRules.Sites.Select(s => (s.X, s.Y, s.Z)).Distinct().Count()).IsEqual(10);

        foreach (var site in DungeonDecorRules.Sites)
        {
            string id = site.ItemId;
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Terraria3D.items.ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing decor model {id}").IsTrue();
            AssertBool(PlacedHouseItem.MeshFor(id) != null).OverrideFailureMessage($"Missing decor mesh {id}").IsTrue();
            AssertBool(PlacedHouseItem.FloorSize(id) == Vector2I.Zero)
                .OverrideFailureMessage($"{id} should use the single-cell small decor path").IsTrue();
            int support = Blocks.Model(site.SupportBlock);
            AssertInt(support).OverrideFailureMessage($"Missing support block {site.SupportBlock}").IsGreater(0);
            AssertBool(Blocks.IsPlatformModel(support) || Blocks.IsSolidModel(support))
                .OverrideFailureMessage($"{site.SupportBlock} must support {id}").IsTrue();
        }
    }
}
