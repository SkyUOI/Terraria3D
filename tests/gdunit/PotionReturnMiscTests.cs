using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-RETURN-MISC-BATCH (Teleportation/Potion of Return/Gender Change/Lesser Restoration).</summary>
[TestSuite]
public partial class PotionReturnMiscTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaReturnAndMiscPotionsMetadataAndLocalization()
    {
        ModLoader.Initialize();
        AssertBool(new PlrData("test").Male).OverrideFailureMessage("PlrData.Male must default true").IsTrue();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            var entries = new (string ItemId, int Icon, string En, string Zh, bool RequireTooltip)[]
            {
                ("TeleportationPotion", 2351, "Teleportation Potion", "传送药水", true),
                ("PotionOfReturn", 4870, "Potion of Return", "返回药水", true),
                ("GenderChangePotion", 2756, "Gender Change Potion", "变性药水", false),
                ("LesserRestorationPotion", 226, "Lesser Restoration Potion", "弱效恢复药水", false),
            };
            foreach (var e in entries)
            {
                AssertBool(ModLoader.Content.Items.TryGetValue(e.ItemId, out var item))
                    .OverrideFailureMessage($"missing item {e.ItemId}").IsTrue();
                if (item == null) continue;
                AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                AssertBool(item.IsConsumable).IsTrue();
                AssertInt(item.MaxStack).IsEqual(30);
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{e.Icon}.png")).IsTrue();
                if (e.ItemId == "LesserRestorationPotion")
                {
                    AssertInt(item.HealAmount).IsEqual(90);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual("PotionSickness");
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - 45f) < 0.001f).IsTrue();
                }
                else
                {
                    AssertBool(string.IsNullOrEmpty(item.BuffOnUse)).IsTrue();
                }
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool en = locale == "en-US";
                    string name = TranslationServer.Translate($"Items.ItemName.{e.ItemId}").ToString();
                    AssertString(name).OverrideFailureMessage($"item name {e.ItemId} {locale}").IsEqual(en ? e.En : e.Zh);
                    if (e.RequireTooltip)
                    {
                        string tip = TranslationServer.Translate($"Items.ItemTooltip.{e.ItemId}").ToString();
                        AssertBool(tip != $"Items.ItemTooltip.{e.ItemId}" && tip.Length > 0).IsTrue();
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
