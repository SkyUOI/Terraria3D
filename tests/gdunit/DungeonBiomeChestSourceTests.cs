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
/// ITEM-STUB-DUNGEON-BIOME-CHEST-WEAPONS: vanilla DungeonGlobalBiomeChests places
/// Jungle/evil/Hallow/Frozen/Desert biome chests holding PiranhaGun, ScourgeoftheCorruptor
/// or VampireKnives, RainbowGun, StaffoftheFrostHydra and StormTigerStaff.
/// </summary>
[TestSuite]
public partial class DungeonBiomeChestSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DungeonBiomeChestRulesWeaponsAndStorageModelsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (var (id, iconId) in new[]
                 {
                     ("PiranhaGun", 1156), ("RainbowGun", 1260), ("VampireKnives", 1569),
                     ("ScourgeoftheCorruptor", 1571), ("StaffoftheFrostHydra", 1572),
                     ("StormTigerStaff", 4607),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        var corruption = DungeonBiomeChestRules.WorldChests("Corruption");
        AssertInt(corruption.Count).IsEqual(5);
        AssertString(corruption[0].ChestKey).IsEqual("JungleChest");
        AssertString(corruption[0].WeaponItemId).IsEqual("PiranhaGun");
        AssertString(corruption[1].ChestKey).IsEqual("CorruptionChest");
        AssertString(corruption[1].WeaponItemId).IsEqual("ScourgeoftheCorruptor");
        AssertString(corruption[2].ChestKey).IsEqual("HallowedChest");
        AssertString(corruption[2].WeaponItemId).IsEqual("RainbowGun");
        AssertString(corruption[3].ChestKey).IsEqual("FrozenChest");
        AssertString(corruption[3].WeaponItemId).IsEqual("StaffoftheFrostHydra");
        AssertString(corruption[4].ChestKey).IsEqual("DungeonDesertChest");
        AssertString(corruption[4].WeaponItemId).IsEqual("StormTigerStaff");

        var crimson = DungeonBiomeChestRules.WorldChests("Crimson");
        AssertString(crimson[1].ChestKey).IsEqual("CrimsonChest");
        AssertString(crimson[1].WeaponItemId).IsEqual("VampireKnives");
        AssertBool(crimson.Any(c => c.ChestKey == "CorruptionChest")).IsFalse();

        foreach (string chestKey in new[]
                 {
                     "JungleChest", "CorruptionChest", "CrimsonChest", "HallowedChest",
                     "FrozenChest", "DungeonDesertChest",
                 })
        {
            AssertBool(PlacedChest.IsStorage(chestKey)).OverrideFailureMessage(
                $"{chestKey} should be a storage biome chest").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(chestKey)).OverrideFailureMessage(
                $"{chestKey} chest model missing").IsTrue();
            AssertString(PlacedChest.DropItemId(chestKey)).IsEqual(chestKey);
        }
    }
}
