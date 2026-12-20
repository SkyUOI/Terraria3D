using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-UTILITY-BUFFS-BATCH.</summary>
[TestSuite]
public partial class PotionUtilityBuffTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaUtilityBuffPotionsItemsAndFishingMath()
    {
        ModLoader.Initialize();
        var combined = new BuffEffect(ArrowDamageBonus: 0.05f, FishingPowerBonus: 5)
            + new BuffEffect(ArrowDamageBonus: 0.05f, FishingPowerBonus: 10);
        AssertBool(Math.Abs(combined.ArrowDamageBonus - 0.10f) < 0.0001f).IsTrue();
        AssertInt(combined.FishingPowerBonus).IsEqual(15);
        AssertBool(combined.IsEmpty).IsFalse();

        var buffs = new (string Id, int Icon, string Name, float Duration, float ArrowDamage, int FishingPower)[]
        {
            ("ObsidianSkin", 1, "Obsidian Skin", 360f, 0f, 0),
            ("Gills", 4, "Gills", 240f, 0f, 0),
            ("Battle", 13, "Battle", 420f, 0f, 0),
            ("Archery", 16, "Archery", 480f, 0.10f, 0),
            ("Heartreach", 105, "Heartreach", 480f, 0f, 0),
            ("Calm", 106, "Calm", 720f, 0f, 0),
            ("Flipper", 109, "Flipper", 480f, 0f, 0),
            ("Fishing", 121, "Fishing", 480f, 0f, 15),
            ("Sonar", 122, "Sonar", 480f, 0f, 0),
            ("Crate", 123, "Crate", 240f, 0f, 0),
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
                        .OverrideFailureMessage($"missing buff {b.Id} ({locale})").IsTrue();
                    if (buff != null)
                    {
                        AssertString(buff.Name).IsEqual(b.Name);
                        AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
                        AssertBool(Math.Abs(buff.DefaultDuration - b.Duration) < 0.001f).IsTrue();
                        float arrowDamage = buff.Effects?.ArrowDamageBonus ?? 0f;
                        int fishingPower = buff.Effects?.FishingPowerBonus ?? 0;
                        AssertBool(Math.Abs(arrowDamage - b.ArrowDamage) < 0.0001f).IsTrue();
                        AssertInt(fishingPower).IsEqual(b.FishingPower);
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

        var items = new (string Id, int NumericId, string? BuffId, float Duration)[]
        {
            ("ObsidianSkinPotion", 288, "ObsidianSkin", 360f),
            ("GillsPotion", 291, "Gills", 240f),
            ("BattlePotion", 300, "Battle", 420f),
            ("ArcheryPotion", 303, "Archery", 480f),
            ("HeartreachPotion", 2323, "Heartreach", 480f),
            ("CalmingPotion", 2324, "Calm", 720f),
            ("FlipperPotion", 2327, "Flipper", 480f),
            ("FishingPotion", 2354, "Fishing", 480f),
            ("SonarPotion", 2355, "Sonar", 480f),
            ("CratePotion", 2356, "Crate", 240f),
            ("RecallPotion", 2350, null, 0f),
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
                        .OverrideFailureMessage($"missing item {row.Id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual(row.BuffId ?? string.Empty);
                    if (row.Duration > 0f)
                        AssertBool(Math.Abs((item.BuffDuration ?? -1f) - row.Duration) < 0.001f).IsTrue();
                    AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{row.NumericId}.png")).IsTrue();
                    foreach (string key in new[]
                    {
                        $"Items.ItemName.{row.Id}", $"Items.ItemTooltip.{row.Id}",
                    })
                    {
                        string text = TranslationServer.Translate(key).ToString();
                        AssertBool(text != key && text.Length > 0)
                            .OverrideFailureMessage($"missing item localization ({locale}): {key}").IsTrue();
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

        // Player.GetFishingConditions: Fishing Potion adds flat +15 fishingSkill before the weather multiplier.
        AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, false)).IsEqual(80);
        AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, false, 15)).IsEqual(92);

        // Projectile.FishingCheck_RollDropLevels: Crate Potion raises crate threshold from 10 to 25.
        FishingDropLevels Roll(bool cratePotion)
        {
            int step = 0;
            int NextInt(int maxExclusive)
            {
                step++;
                return step == 6 ? 20 : maxExclusive - 1;
            }
            return FishingLoot.RollDropLevels(80, cratePotion, NextInt);
        }
        AssertBool(Roll(false).Crate).IsFalse();
        AssertBool(Roll(true).Crate).IsTrue();
    }
}
