using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DUNGEON-HELL-FURNITURE-SOURCES: Blue/Pink/Green Dungeon and Underworld
/// Obsidian furniture sets are generated as PlacedHouseItem models and recovered by mining.
/// </summary>
[TestSuite]
public partial class DungeonFurnitureSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DungeonAndObsidianFurnitureSetsHaveRegisteredItemsAndModels()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(DungeonFurnitureRules.AllSets.Count).IsEqual(4);
        var all = DungeonFurnitureRules.AllSets.SelectMany(s => s).ToArray();
        AssertInt(all.Length).IsEqual(32);
        AssertInt(all.Distinct(StringComparer.Ordinal).Count()).IsEqual(32);
        foreach (string[] set in DungeonFurnitureRules.AllSets)
        {
            AssertInt(set.Length).IsEqual(8);
            foreach (string id in set)
            {
                AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
                AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
                AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing placed model {id}").IsTrue();
                if (PlacedChest.IsDresserItem(id))
                    AssertBool(PlacedChest.IsStorage(id)).OverrideFailureMessage($"{id} should be storage dresser").IsTrue();
                else
                    AssertBool(PlacedHouseItem.FloorSize(id) != Vector2I.Zero)
                        .OverrideFailureMessage($"{id} must have a floor footprint").IsTrue();
            }
        }
    }
}
