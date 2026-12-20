using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-JUNIMO-BUFF-WARMTH-POTION-BATCH.</summary>
[TestSuite]
public partial class PotionWarmthTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWarmthPotionBuffItemAndColdDamageType()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Warmth", out var buff))
            .OverrideFailureMessage("Warmth buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Warmth");
            AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
            AssertBool(Math.Abs(buff.DefaultDuration - 900f) < 0.001f).IsTrue();
        }
        AssertInt((int)Terraria3D.entities.DamageType.Cold).IsEqual(7);
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_124.png"))
            .OverrideFailureMessage("missing vanilla Buff_124.png").IsTrue();

        var items = new (string Id, int NumericId, string? BuffId, float Duration)[]
        {
            ("WarmthPotion", 2359, "Warmth", 900f),
        };
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[] { "Game.BuffName.Warmth", "Game.BuffDescription.Warmth" })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing buff localization ({locale}): {key}").IsTrue();
                }
                foreach (var row in items)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(row.Id, out var item))
                        .OverrideFailureMessage($"missing item {row.Id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual(row.BuffId ?? string.Empty);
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
    }
}
