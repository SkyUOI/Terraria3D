using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-COMBAT-BUFFS-BATCH.</summary>
[TestSuite]
public partial class PotionCombatBuffTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaCombatUtilityPotionBuffsAndItems()
    {
        ModLoader.Initialize();
        var combined = new BuffEffect(MagicDamageBonus: 0.10f, MaxMinionsBonus: 1, AmmoSaveChance: 0.10f,
                MaxHealthPercentBonus: 0.10f, DamageReduction: 0.05f)
            + new BuffEffect(MagicDamageBonus: 0.10f, MaxMinionsBonus: 1, AmmoSaveChance: 0.10f,
                MaxHealthPercentBonus: 0.10f, DamageReduction: 0.05f);
        AssertBool(Math.Abs(combined.MagicDamageBonus - 0.20f) < 0.0001f).IsTrue();
        AssertInt(combined.MaxMinionsBonus).IsEqual(2);
        AssertBool(Math.Abs(combined.AmmoSaveChance - 0.20f) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(combined.MaxHealthPercentBonus - 0.20f) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(combined.DamageReduction - 0.10f) < 0.0001f).IsTrue();
        AssertBool(combined.IsEmpty).IsFalse();

        var buffs = new (string Id, int Icon, string Name, float Duration,
            float MagicDamage, int MaxMinions, float AmmoSave, float MaxLifePct, float DamageReduction,
            int Crit, float DamageMult, float PickReduction)[]
        {
            ("MagicPower", 7, "Magic Power", 240f, 0.20f, 0, 0f, 0f, 0f, 0, 0f, 0f),
            ("Mining", 104, "Mining", 600f, 0f, 0, 0f, 0f, 0f, 0, 0f, 0.25f),
            ("Summoning", 110, "Summoning", 480f, 0f, 1, 0f, 0f, 0f, 0, 0f, 0f),
            ("AmmoReservation", 112, "Ammo Reservation", 480f, 0f, 0, 0.20f, 0f, 0f, 0, 0f, 0f),
            ("Lifeforce", 113, "Lifeforce", 480f, 0f, 0, 0f, 0.20f, 0f, 0, 0f, 0f),
            ("Endurance", 114, "Endurance", 240f, 0f, 0, 0f, 0f, 0.10f, 0, 0f, 0f),
            ("Rage", 115, "Rage", 240f, 0f, 0, 0f, 0f, 0f, 10, 0f, 0f),
            ("Wrath", 117, "Wrath", 240f, 0f, 0, 0f, 0f, 0f, 0, 0.10f, 0f),
        };
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (var b in buffs)
                {
                    AssertBool(ModLoader.Content.Buffs.TryGetValue(b.Id, out var buff))
                        .OverrideFailureMessage($"missing buff {b.Id}").IsTrue();
                    if (buff != null)
                    {
                        AssertString(buff.Name).IsEqual(b.Name);
                        AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
                        AssertBool(Math.Abs(buff.DefaultDuration - b.Duration) < 0.001f).IsTrue();
                        AssertObject(buff.Effects).IsNotNull();
                        if (buff.Effects != null)
                        {
                            AssertBool(Math.Abs(buff.Effects.MagicDamageBonus - b.MagicDamage) < 0.0001f).IsTrue();
                            AssertInt(buff.Effects.MaxMinionsBonus).IsEqual(b.MaxMinions);
                            AssertBool(Math.Abs(buff.Effects.AmmoSaveChance - b.AmmoSave) < 0.0001f).IsTrue();
                            AssertBool(Math.Abs(buff.Effects.MaxHealthPercentBonus - b.MaxLifePct) < 0.0001f).IsTrue();
                            AssertBool(Math.Abs(buff.Effects.DamageReduction - b.DamageReduction) < 0.0001f).IsTrue();
                            AssertInt(buff.Effects.CritBonus).IsEqual(b.Crit);
                            AssertBool(Math.Abs(buff.Effects.DamageMultiplier - b.DamageMult) < 0.0001f).IsTrue();
                            AssertBool(Math.Abs(buff.Effects.PickSpeedReduction - b.PickReduction) < 0.0001f).IsTrue();
                        }
                    }
                    foreach (string key in new[]
                    {
                        $"Game.BuffName.{b.Id}", $"Game.BuffDescription.{b.Id}",
                    })
                    {
                        string text = TranslationServer.Translate(key).ToString();
                        AssertBool(text != key && text.Length > 0)
                            .OverrideFailureMessage($"missing buff localization ({locale}): {key}").IsTrue();
                    }
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }

        var items = new (string Id, int NumericId, string BuffId, float Duration)[]
        {
            ("MagicPowerPotion", 294, "MagicPower", 240f),
            ("MiningPotion", 2322, "Mining", 600f),
            ("SummoningPotion", 2328, "Summoning", 480f),
            ("AmmoReservationPotion", 2344, "AmmoReservation", 480f),
            ("LifeforcePotion", 2345, "Lifeforce", 480f),
            ("EndurancePotion", 2346, "Endurance", 240f),
            ("RagePotion", 2347, "Rage", 240f),
            ("WrathPotion", 2349, "Wrath", 240f),
        };
        previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (var row in items)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(row.Id, out var item))
                        .OverrideFailureMessage($"missing potion {row.Id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual(row.BuffId);
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - row.Duration) < 0.001f).IsTrue();
                    AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{row.NumericId}.png")).IsTrue();
                    foreach (string key in new[]
                    {
                        $"Items.ItemName.{row.Id}", $"Items.ItemTooltip.{row.Id}",
                    })
                    {
                        string text = TranslationServer.Translate(key).ToString();
                        AssertBool(text != key && text.Length > 0)
                            .OverrideFailureMessage($"missing potion localization ({locale}): {key}").IsTrue();
                    }
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
        foreach (var b in buffs)
        {
            AssertBool(ResourceLoader.Exists($"res://resources/images/Buff_{b.Icon}.png"))
                .OverrideFailureMessage($"missing Buff_{b.Icon}.png").IsTrue();
        }
    }
}
