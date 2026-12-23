using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-GLOBAL-DROPS-HALLOWEEN-MOTHRON: verifies vanilla ItemDropDatabase global
/// Halloween weapons (BloodyMachete / BladedGlove) and Mothron's Plantera-gated
/// The Eye of Cthulhu (3292) drop metadata, assets and eligibility gates.
/// </summary>
[TestSuite]
public partial class GlobalDropSourcesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HalloweenGlobalWeaponsAndMothronEyeOfCthulhuSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId, damage) in new[]
                 {
                     ("BloodyMachete", 1825, 20),
                     ("BladedGlove", 1827, 14),
                     ("TheEyeOfCthulhu", 3292, 115),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Weapon).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(1);
            AssertInt(items[id].Damage).OverrideFailureMessage($"{id} damage").IsEqual(damage);
        }

        // Conditions.HalloweenWeapons / GameDifficultyData curves.
        AssertInt(HalloweenDropRules.RollDenominator).IsEqual(2000);
        AssertFloat(HalloweenDropRules.BaseValueCap).IsEqual(500f);
        AssertFloat(HalloweenDropRules.BaseDamageCap).IsEqual(40f);
        AssertInt(HalloweenDropRules.MaxDefense).IsEqual(20);
        AssertFloat(HalloweenDropRules.EnemyDamageMultiplier("Journey")).IsEqual(0.5f);
        AssertFloat(HalloweenDropRules.EnemyDamageMultiplier("Classic")).IsEqual(1f);
        AssertFloat(HalloweenDropRules.EnemyDamageMultiplier("Expert")).IsEqual(2f);
        AssertFloat(HalloweenDropRules.EnemyDamageMultiplier("Master")).IsEqual(3f);
        AssertFloat(HalloweenDropRules.EnemyDamageMultiplier("Legendary")).IsEqual(5.3333335f);
        AssertFloat(HalloweenDropRules.EnemyMoneyDropMultiplier("Journey")).IsEqual(1f);
        AssertFloat(HalloweenDropRules.EnemyMoneyDropMultiplier("Classic")).IsEqual(1f);
        AssertFloat(HalloweenDropRules.EnemyMoneyDropMultiplier("Expert")).IsEqual(2.5f);
        AssertFloat(HalloweenDropRules.EnemyMoneyDropMultiplier("Master")).IsEqual(2.5f);
        AssertFloat(HalloweenDropRules.EnemyMoneyDropMultiplier("Legendary")).IsEqual(3.5f);
        AssertBool(HalloweenDropRules.CanDrop(null, null)).IsFalse();

        // ItemDropDatabase.RegisterEclipse: Mothron 477 1/3 after Plantera (Expert rerolls approximated).
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue("Mothron", out var entries))
            .OverrideFailureMessage("Missing Mothron loot table").IsTrue();
        if (!tables.TryGetValue("Mothron", out entries)) return;
        var eye = entries.FirstOrDefault(e => e.ItemId == "TheEyeOfCthulhu");
        AssertObject(eye).OverrideFailureMessage("Mothron missing TheEyeOfCthulhu drop").IsNotNull();
        if (eye == null) return;
        AssertBool(MathF.Abs(eye.DropChance - 1f / 3f) < 0.0001f)
            .OverrideFailureMessage($"Mothron eye chance {eye.DropChance} != 1/3").IsTrue();
        AssertInt(eye.MinAmount).IsEqual(1);
        AssertInt(eye.MaxAmount).IsEqual(1);
        AssertString(eye.BossDefeated).IsEqual("Plantera");
        AssertBool(LootComponent.IsEntryEligible(eye, hardmode: true, difficulty: "Classic", worldEvil: null,
                isBossDefeated: _ => false))
            .OverrideFailureMessage("Mothron eye must be gated before Plantera").IsFalse();
        AssertBool(LootComponent.IsEntryEligible(eye, hardmode: true, difficulty: "Classic", worldEvil: null,
                isBossDefeated: id => id == "Plantera"))
            .OverrideFailureMessage("Mothron eye must be eligible after Plantera").IsTrue();
        AssertBool(LootComponent.IsEntryEligible(eye, hardmode: true, difficulty: "Expert", worldEvil: null,
                isBossDefeated: id => id == "Plantera"))
            .OverrideFailureMessage("Mothron eye remains eligible in Expert").IsTrue();

        // Existing Mothron entries stay ungated.
        foreach (string other in new[] { "BrokenHeroSword", "WingsofEvil" })
        {
            var entry = entries.First(e => e.ItemId == other);
            AssertBool(string.IsNullOrEmpty(entry.BossDefeated)).IsTrue();
            AssertBool(LootComponent.IsEntryEligible(entry, hardmode: true, difficulty: "Classic", worldEvil: null,
                isBossDefeated: _ => false)).IsTrue();
        }
    }
}
