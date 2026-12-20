using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-STEALTH-LUCK-UTILITY-BATCH.</summary>
[TestSuite]
public partial class PotionStealthUtilityTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaStealthLightLuckTorchBlessingAndStrangeBrewItems()
    {
        ModLoader.Initialize();
        var buffs = new (string Id, int Icon, string LocKey, string Name, float Duration)[]
        {
            ("Featherfall", 8, "Featherfall", "Featherfall", 600f),
            ("Invisibility", 10, "Invisibility", "Invisibility", 180f),
            ("Shine", 11, "Shine", "Shine", 600f),
            ("NightOwl", 12, "NightOwl", "Night Owl", 600f),
            ("LesserLucky", 257, "Lucky", "Lucky", 300f),
            ("Lucky", 257, "Lucky", "Lucky", 600f),
            ("GreaterLucky", 257, "Lucky", "Lucky", 900f),
            ("TorchGodPotion", 376, "TorchGodPotion", "Torch Blessing", 480f),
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
                    }
                    foreach (string key in new[]
                    {
                        $"Game.BuffName.{b.LocKey}", $"Game.BuffDescription.{b.LocKey}",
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

        var items = new (string Id, int NumericId, string? BuffId, float Duration, int HealAmount)[]
        {
            ("FeatherfallPotion", 295, "Featherfall", 600f, 0),
            ("InvisibilityPotion", 297, "Invisibility", 180f, 0),
            ("ShinePotion", 298, "Shine", 600f, 0),
            ("NightOwlPotion", 299, "NightOwl", 600f, 0),
            ("StrangeBrew", 3001, null, 0f, 70),
            ("TorchGodPotion", 5573, "TorchGodPotion", 480f, 0),
            ("LuckPotionLesser", 4477, "LesserLucky", 300f, 0),
            ("LuckPotion", 4478, "Lucky", 600f, 0),
            ("LuckPotionGreater", 4479, "GreaterLucky", 900f, 0),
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
                    AssertInt(item.HealAmount).IsEqual(row.HealAmount);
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
    }
}
