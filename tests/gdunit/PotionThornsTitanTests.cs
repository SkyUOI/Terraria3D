using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-THORNS-TITAN-BATCH.</summary>
[TestSuite]
public partial class PotionThornsTitanTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaThornsAndTitanBuffItemsMetadata()
    {
        ModLoader.Initialize();
        var buffs = new (string Id, int Icon, string Name, float Duration)[]
        {
            ("Thorns", 14, "Thorns", 480f),
            ("Titan", 108, "Titan", 480f),
        };
        var items = new (string Id, int NumericId, string BuffId, float Duration)[]
        {
            ("ThornsPotion", 301, "Thorns", 480f),
            ("TitanPotion", 2326, "Titan", 480f),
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
                        $"Game.BuffName.{b.Id}", $"Game.BuffDescription.{b.Id}",
                    })
                    {
                        string text = TranslationServer.Translate(key).ToString();
                        AssertBool(text != key && text.Length > 0)
                            .OverrideFailureMessage($"missing buff localization ({locale}): {key}").IsTrue();
                    }
                }
                foreach (var row in items)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(row.Id, out var item))
                        .OverrideFailureMessage($"missing item {row.Id} ({locale})").IsTrue();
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
