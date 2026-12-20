using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-PET-JUNIMO-BEHAVIOR-BATCH.</summary>
[TestSuite]
public partial class JunimoPetTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaJunimoPetItemAndProjectile994Assets()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Items.TryGetValue("JunimoPetItem", out var item))
            .OverrideFailureMessage("JunimoPetItem must be registered").IsTrue();
        if (item != null)
        {
            AssertString(item.DisplayName).IsEqual("Stardrop");
            AssertInt((int)item.Category).IsEqual((int)ItemCategory.Material);
            AssertInt(item.MaxStack).IsEqual(1);
        }

        AssertBool(ModLoader.Content.Buffs.TryGetValue("JunimoPet", out var buff))
            .OverrideFailureMessage("JunimoPet buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Junimo");
            AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
            AssertBool(Math.Abs(buff.DefaultDuration) < 0.001f).IsTrue();
            AssertBool(buff.Cancelable).IsFalse();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_345.png"))
            .OverrideFailureMessage("missing vanilla Buff_345.png").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Projectile_994.png"))
            .OverrideFailureMessage("missing vanilla Junimo pet sprite Projectile_994.png").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_5276.png"))
            .OverrideFailureMessage("missing vanilla Stardrop icon Item_5276.png").IsTrue();
        var sheet = LocalAssets.Image("Projectile_994");
        AssertObject(sheet).OverrideFailureMessage("Projectile_994 raw image missing").IsNotNull();
        if (sheet != null)
        {
            AssertInt(sheet.GetWidth()).IsEqual(40);
            AssertInt(sheet.GetHeight()).IsEqual(672);
            AssertInt(sheet.GetHeight() / 16).IsEqual(42);
        }

        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[]
                {
                    "Items.ItemName.JunimoPetItem",
                    "Items.ItemTooltip.JunimoPetItem",
                    "Game.BuffName.JunimoPet",
                    "Game.BuffDescription.JunimoPet",
                })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing Junimo localization ({locale}): {key}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
    }
}
