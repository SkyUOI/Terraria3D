using System;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DEADMAN-CLOCK-DETONATOR-SOURCES: DeadMan's Sweater, Obsidian Clock
/// and Detonator have registered items and deterministic world source helpers.
/// </summary>
[TestSuite]
public partial class SpecialWorldSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpecialWorldSourcesHaveRegisteredItemsAndModels()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (string id in new[] { "DeadMansSweater", "ObsidianClock", "Detonator" })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Terraria3D.items.ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
        }
        AssertBool(PlacedChest.IsStorage("DeadMansChest"))
            .OverrideFailureMessage("DeadMansChest must be a storage chest model").IsTrue();
        AssertBool(PlacedHouseItem.HasModel("ObsidianClock"))
            .OverrideFailureMessage("ObsidianClock must have a placed model").IsTrue();
        AssertBool(WiringSystem.IsWiringDeviceItem("Detonator"))
            .OverrideFailureMessage("Detonator must be a wiring device item").IsTrue();
        AssertBool(WorldSpecialRules.DeadMansChestSite != WorldSpecialRules.DetonatorSite).IsTrue();
        AssertBool(WorldFeatures.TryGetUnderworldRuinedHouse(out var ruinedHouse))
            .OverrideFailureMessage("No procedural Underworld ruined house found").IsTrue();
        AssertBool(ruinedHouse.Y < -350).IsTrue();
    }
}
