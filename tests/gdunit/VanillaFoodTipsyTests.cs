using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-FOOD-TIPSY-AND-REMAINING-FOODS-BATCH.</summary>
[TestSuite]
public partial class VanillaFoodTipsyTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaTipsyBuffAleSakeEggnogAndPotionDelay()
    {
        ModLoader.Initialize();

        // BuffEffect carries melee-only damage/crit fields for vanilla Tipsy (buff 25).
        var combined = new BuffEffect(MeleeDamageBonus: 0.10f, MeleeCritBonus: 2)
            + new BuffEffect(MeleeDamageBonus: 0.05f, MeleeCritBonus: 1);
        AssertBool(Math.Abs(combined.MeleeDamageBonus - 0.15f) < 0.0001f).IsTrue();
        AssertInt(combined.MeleeCritBonus).IsEqual(3);
        AssertBool(combined.IsEmpty).IsFalse();
        AssertBool(new BuffEffect().IsEmpty).IsTrue();

        // Equipment maps buff melee fields onto melee stats only.
        var equipment = new Equipment();
        equipment.ApplyBuffEffects(new BuffEffect(
            DefenseBonus: -4, MeleeDamageBonus: 0.10f, MeleeCritBonus: 2, MeleeSpeedBonus: 0.10f));
        AssertBool(Math.Abs(equipment.TotalMeleeDamageBonus - 0.10f) < 0.0001f).IsTrue();
        AssertInt(equipment.TotalMeleeCritBonus).IsEqual(2);
        AssertBool(Math.Abs(equipment.TotalMeleeSpeedBonus - 0.10f) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(equipment.TotalRangedDamageBonus) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(equipment.TotalMagicDamageBonus) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(equipment.TotalSummonDamageBonus) < 0.0001f).IsTrue();
        AssertInt(equipment.TotalRangedCritBonus).IsEqual(0);
        AssertInt(equipment.TotalMagicCritBonus).IsEqual(0);

        // Vanilla Player.cs buffType 25: tipsy=true; defense -4; meleeCrit +2;
        // meleeDamage +10%; meleeSpeed +10%; Main.debuff[25] is true.
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Tipsy", out var tipsy))
            .OverrideFailureMessage("missing Tipsy buff").IsTrue();
        if (tipsy != null)
        {
            AssertString(tipsy.Name).IsEqual("Tipsy");
            AssertBool(tipsy.Category == BuffCategory.Debuff)
                .OverrideFailureMessage("Tipsy is a debuff (Main.debuff[25])").IsTrue();
            AssertBool(Math.Abs(tipsy.DefaultDuration - 120f) < 0.001f).IsTrue();
            AssertObject(tipsy.Effects).IsNotNull();
            if (tipsy.Effects != null)
            {
                AssertInt(tipsy.Effects.DefenseBonus).IsEqual(-4);
                AssertBool(Math.Abs(tipsy.Effects.MeleeDamageBonus - 0.10f) < 0.0001f).IsTrue();
                AssertInt(tipsy.Effects.MeleeCritBonus).IsEqual(2);
                AssertBool(Math.Abs(tipsy.Effects.MeleeSpeedBonus - 0.10f) < 0.0001f).IsTrue();
                AssertBool(Math.Abs(tipsy.Effects.DamageMultiplier) < 0.0001f).IsTrue();
                AssertInt(tipsy.Effects.CritBonus).IsEqual(0);
            }
        }

        var foods = new (string Id, int NumericId, string? BuffId, float Duration, int Heal, int PoisonTicks)[]
        {
            ("Ale", 353, "Tipsy", 120f, 0, 0),             // Item.cs SetFoodDefaults 7200 ticks = 120s
            ("Sake", 2266, "Tipsy", 240f, 0, 0),           // 14400 ticks = 240s
            ("Eggnog", 1912, "PotionSickness", 40f, 80, 2400), // DefaultToHealingPotion 80; eggnogDelay 2400 ticks = 40s
        };
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (var (id, numericId, buffId, duration, heal, poisonTicks) in foods)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(id, out var item))
                        .OverrideFailureMessage($"missing vanilla food item {id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).OverrideFailureMessage(id + " category").IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).OverrideFailureMessage(id + " IsConsumable").IsTrue();
                    AssertInt(item.MaxStack).OverrideFailureMessage(id + " max stack").IsEqual(999);
                    AssertString(item.BuffOnUse ?? string.Empty).OverrideFailureMessage(id + " buff").IsEqual(buffId ?? string.Empty);
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - duration) < 0.001f)
                        .OverrideFailureMessage($"{id} duration expected {duration} got {item.BuffDuration}").IsTrue();
                    AssertInt(item.HealAmount).OverrideFailureMessage(id + " heal amount").IsEqual(heal);
                    if (poisonTicks > 0)
                        AssertBool(Math.Abs((item.BuffDuration ?? 0f) - poisonTicks / 60f) < 0.001f).IsTrue();
                    AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{numericId}.png")).IsTrue();
                    var raw = LocalAssets.Image($"Item_{numericId}");
                    var icon = ItemIcons.Icon(id);
                    AssertObject(raw).OverrideFailureMessage($"raw sprite null: {id}").IsNotNull();
                    AssertObject(icon).OverrideFailureMessage($"icon null: {id}").IsNotNull();
                    if (raw != null && icon != null)
                    {
                        AssertInt(raw.GetHeight() % 3).OverrideFailureMessage($"{id} should be 3-frame").IsEqual(0);
                        AssertInt(icon.GetWidth()).IsEqual(raw.GetWidth());
                        AssertInt(icon.GetHeight()).IsEqual(raw.GetHeight() / 3);
                    }
                    string nameKey = $"Items.ItemName.{id}";
                    string itemName = TranslationServer.Translate(nameKey).ToString();
                    AssertBool(itemName != nameKey && itemName.Length > 0)
                        .OverrideFailureMessage($"missing item name ({locale}): {nameKey}").IsTrue();
                }
                foreach (string key in new[]
                {
                    "Items.ItemTooltip.Ale", "Items.ItemTooltip.Sake",
                    "Items.CommonItemTooltip.TipsyStats",
                    "Items.CommonItemTooltip.RestoresLife",
                    "Game.BuffName.Tipsy", "Game.BuffDescription.Tipsy",
                    "Game.BuffName.PotionSickness", "Game.BuffDescription.PotionSickness",
                })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing localization ({locale}): {key}").IsTrue();
                }
                AssertBool(TranslationServer.Translate("Items.ItemTooltip.Ale").ToString()
                        .Contains("{$CommonItemTooltip.TipsyStats}"))
                    .OverrideFailureMessage("Ale tooltip must reference CommonItemTooltip.TipsyStats").IsTrue();
                AssertBool(TranslationServer.Translate("Items.ItemTooltip.Sake").ToString()
                        .Contains("{$CommonItemTooltip.TipsyStats}"))
                    .OverrideFailureMessage("Sake tooltip must reference CommonItemTooltip.TipsyStats").IsTrue();
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
        AssertBool(ModLoader.Content.Items.TryGetValue("LesserHealingPotion", out var lesser)).IsTrue();
        if (lesser != null)
        {
            AssertInt(lesser.HealAmount).IsEqual(50);
            AssertString(lesser.BuffOnUse ?? string.Empty).IsEqual("PotionSickness");
            AssertBool(Math.Abs((lesser.BuffDuration ?? 0f) - 60f) < 0.001f).IsTrue();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_25.png"))
            .OverrideFailureMessage("missing vanilla Buff_25.png icon").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_21.png"))
            .OverrideFailureMessage("missing vanilla Buff_21.png icon").IsTrue();
    }
}
