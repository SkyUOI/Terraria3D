using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-INFERNO-BATCH.</summary>
[TestSuite]
public partial class PotionInfernoTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaInfernoPotionBuffAndItemMetadata()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Inferno", out var buff))
            .OverrideFailureMessage("Inferno buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Inferno");
            AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
            AssertBool(Math.Abs(buff.DefaultDuration - 240f) < 0.001f).IsTrue();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_116.png"))
            .OverrideFailureMessage("missing vanilla Buff_116.png").IsTrue();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[] { "Game.BuffName.Inferno", "Game.BuffDescription.Inferno" })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing buff localization ({locale}): {key}").IsTrue();
                }
                AssertBool(ModLoader.Content.Items.TryGetValue("InfernoPotion", out var item))
                    .OverrideFailureMessage($"missing item InfernoPotion ({locale})").IsTrue();
                if (item != null)
                {
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual("Inferno");
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - 240f) < 0.001f).IsTrue();
                    AssertBool(ResourceLoader.Exists("res://resources/images/Item_2348.png")).IsTrue();
                    foreach (string key in new[]
                    {
                        "Items.ItemName.InfernoPotion", "Items.ItemTooltip.InfernoPotion",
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
