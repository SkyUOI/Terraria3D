using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-BUILDER-BATCH.</summary>
[TestSuite]
public partial class PotionBuilderTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaBuilderPotionBuffAndItemMetadata()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Builder", out var buff))
            .OverrideFailureMessage("Builder buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Builder");
            AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
            AssertBool(Math.Abs(buff.DefaultDuration - 2700f) < 0.001f).IsTrue();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_107.png"))
            .OverrideFailureMessage("missing vanilla Buff_107.png").IsTrue();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[] { "Game.BuffName.Builder", "Game.BuffDescription.Builder" })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing buff localization ({locale}): {key}").IsTrue();
                }
                AssertBool(ModLoader.Content.Items.TryGetValue("BuilderPotion", out var item))
                    .OverrideFailureMessage($"missing item BuilderPotion ({locale})").IsTrue();
                if (item != null)
                {
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual("Builder");
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - 2700f) < 0.001f).IsTrue();
                    AssertBool(ResourceLoader.Exists("res://resources/images/Item_2325.png")).IsTrue();
                    foreach (string key in new[]
                    {
                        "Items.ItemName.BuilderPotion", "Items.ItemTooltip.BuilderPotion",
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
