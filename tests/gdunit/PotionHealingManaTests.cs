using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-HEALING-MANA-FULL-BATCH.</summary>
[TestSuite]
public partial class PotionHealingManaTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaHealingManaPotionsAndManaSickness()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("ManaSickness", out var manaSickness))
            .OverrideFailureMessage("missing ManaSickness buff").IsTrue();
        if (manaSickness != null)
        {
            AssertString(manaSickness.Name).IsEqual("Mana Sickness");
            AssertBool(manaSickness.Category == BuffCategory.Debuff).IsTrue();
            AssertBool(Math.Abs(manaSickness.DefaultDuration - 5f) < 0.001f).IsTrue();
            AssertBool(manaSickness.Cancelable).IsFalse();
        }

        // Vanilla Item.cs potion cases: healLife/healMana + buffType/delay ticks / 60.
        var potions = new (string Id, int NumericId, int Heal, int Mana, string Buff, float Duration, int Stack)[]
        {
            ("LesserHealingPotion", 28, 50, 0, "PotionSickness", 60f, 30),
            ("HealingPotion", 188, 100, 0, "PotionSickness", 60f, 30),
            ("GreaterHealingPotion", 499, 150, 0, "PotionSickness", 60f, 30),
            ("SuperHealingPotion", 3544, 200, 0, "PotionSickness", 60f, 30),
            ("BottledWater", 126, 30, 0, "PotionSickness", 45f, 30),
            ("Mushroom", 5, 15, 0, "PotionSickness", 30f, 999),
            ("RestorationPotion", 227, 90, 0, "PotionSickness", 45f, 30),
            ("LifeFruitHealingPotion", 5496, 180, 0, "PotionSickness", 60f, 30),
            ("LesserManaPotion", 110, 0, 50, "ManaSickness", 5f, 30),
            ("ManaPotion", 189, 0, 100, "ManaSickness", 5f, 30),
            ("GreaterManaPotion", 500, 0, 200, "ManaSickness", 5f, 30),
            ("SuperManaPotion", 2209, 0, 400, "ManaSickness", 5f, 30),
        };

        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (var (id, numericId, heal, mana, buffId, duration, stack) in potions)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(id, out var item))
                        .OverrideFailureMessage($"missing potion item {id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).OverrideFailureMessage(id + " category").IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).OverrideFailureMessage(id + " IsConsumable").IsTrue();
                    AssertInt(item.MaxStack).OverrideFailureMessage(id + " max stack").IsEqual(stack);
                    AssertInt(item.HealAmount).OverrideFailureMessage(id + " heal").IsEqual(heal);
                    AssertInt(item.ManaAmount).OverrideFailureMessage(id + " mana").IsEqual(mana);
                    AssertString(item.BuffOnUse ?? string.Empty).OverrideFailureMessage(id + " buff").IsEqual(buffId);
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - duration) < 0.001f)
                        .OverrideFailureMessage($"{id} duration expected {duration} got {item.BuffDuration}").IsTrue();
                    AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{numericId}.png")).IsTrue();
                    string nameKey = $"Items.ItemName.{id}";
                    string name = TranslationServer.Translate(nameKey).ToString();
                    AssertBool(name != nameKey && name.Length > 0)
                        .OverrideFailureMessage($"missing potion name ({locale}): {nameKey}").IsTrue();
                }
                foreach (string key in new[]
                {
                    "Items.CommonItemTooltip.RestoresLife",
                    "Items.CommonItemTooltip.RestoresMana",
                    "Items.ItemTooltip.RestorationPotion",
                    "Items.ItemTooltip.LifeFruitHealingPotion",
                    "Game.BuffName.ManaSickness",
                    "Game.BuffDescription.ManaSickness",
                    "Game.BuffName.PotionSickness",
                    "Game.BuffDescription.PotionSickness",
                })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing potion localization ({locale}): {key}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }

        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_94.png"))
            .OverrideFailureMessage("missing vanilla Buff_94.png icon").IsTrue();
        AssertBool(ModLoader.Content.Items.TryGetValue("LesserRestorationPotion", out var legacy)).IsTrue();
        if (legacy != null)
        {
            AssertBool(legacy.IsConsumable)
                .OverrideFailureMessage("Legacy LesserRestorationPotion 226 is now modeled (vanilla 226 aliases 227)")
                .IsTrue();
            AssertInt(legacy.HealAmount).IsEqual(90);
            AssertString(legacy.BuffOnUse ?? string.Empty).IsEqual("PotionSickness");
        }
    }
}
