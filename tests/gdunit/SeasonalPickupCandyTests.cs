using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SEASONAL-PICKUP-CANDIES: verifies vanilla 1.4.8.5 Item.NewItem
/// Heart(58)/Star(184) seasonal substitution into CandyApple(1734),
/// SoulCake(1735), CandyCane(1867) and SugarPlum(1868), plus registered assets.
/// </summary>
[TestSuite]
public partial class SeasonalPickupCandyTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SeasonalHeartStarSubstitutionAndCandyItemsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId) in new[]
                 {
                     ("CandyApple", 1734), ("SoulCake", 1735),
                     ("CandyCane", 1867), ("SugarPlum", 1868),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Material).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} MaxStack 1").IsEqual(1);
        }

        // No season: Heart and Star remain unchanged; unrelated items never transform.
        foreach (string id in new[] { "Heart", "Star", "Gel", "CopperCoin", "CandyApple" })
            AssertString(SeasonalPickupRules.Resolve(id, false, false)).IsEqual(id);

        // Halloween only (Item.NewItem Main.halloween).
        AssertString(SeasonalPickupRules.Resolve("Heart", true, false)).IsEqual("CandyApple");
        AssertString(SeasonalPickupRules.Resolve("Star", true, false)).IsEqual("SoulCake");
        AssertString(SeasonalPickupRules.Resolve("Gel", true, false)).IsEqual("Gel");
        AssertString(SeasonalPickupRules.Resolve("Gel", false, true)).IsEqual("Gel");

        // Christmas only (Item.NewItem Main.xMas).
        AssertString(SeasonalPickupRules.Resolve("Heart", false, true)).IsEqual("CandyCane");
        AssertString(SeasonalPickupRules.Resolve("Star", false, true)).IsEqual("SugarPlum");

        // Both seasons: Main.rand.NextFromList picks CandyApple/CandyCane or SoulCake/SugarPlum.
        AssertString(SeasonalPickupRules.Resolve("Heart", true, true, _ => 0)).IsEqual("CandyApple");
        AssertString(SeasonalPickupRules.Resolve("Heart", true, true, _ => 1)).IsEqual("CandyCane");
        AssertString(SeasonalPickupRules.Resolve("Star", true, true, _ => 0)).IsEqual("SoulCake");
        AssertString(SeasonalPickupRules.Resolve("Star", true, true, _ => 1)).IsEqual("SugarPlum");
        AssertString(SeasonalPickupRules.Resolve("Wood", true, true, _ => 1)).IsEqual("Wood");

        // Both supplied indexes must be reachable across repeated mixed rolls.
        bool sawApple = false, sawCane = false, sawCake = false, sawPlum = false;
        GD.Seed(20261224);
        for (int i = 0; i < 400; i++)
        {
            string heart = SeasonalPickupRules.Resolve("Heart", true, true);
            string star = SeasonalPickupRules.Resolve("Star", true, true);
            sawApple |= heart == "CandyApple";
            sawCane |= heart == "CandyCane";
            sawCake |= star == "SoulCake";
            sawPlum |= star == "SugarPlum";
        }
        AssertBool(sawApple && sawCane).OverrideFailureMessage("Mixed season Heart must yield both candies").IsTrue();
        AssertBool(sawCake && sawPlum).OverrideFailureMessage("Mixed season Star must yield both candies").IsTrue();
    }
}
