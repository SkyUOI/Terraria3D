using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-WORMHOLE-RED-BATCH (Wormhole Potion / Red Potion).</summary>
[TestSuite]
public partial class PotionWormholeRedTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWormholeAndRedPotionMetadataDebuffsAndLocalization()
    {
        ModLoader.Initialize();
        string prev = TranslationServer.GetLocale();
        try
        {
            var entries = new (string ItemId, int Icon, string En, string Zh)[]
            {
                ("WormholePotion", 2997, "Wormhole Potion", "虫洞药水"),
                ("RedPotion", 678, "Red Potion", "红药水"),
            };
            foreach (var e in entries)
            {
                AssertBool(ModLoader.Content.Items.TryGetValue(e.ItemId, out var item)).IsTrue();
                if (item != null)
                {
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertBool(string.IsNullOrEmpty(item.BuffOnUse)).IsTrue();
                }
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{e.Icon}.png")).IsTrue();
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool en = locale == "en-US";
                    AssertString(TranslationServer.Translate($"Items.ItemName.{e.ItemId}").ToString())
                        .IsEqual(en ? e.En : e.Zh);
                    string tipKey = $"Items.ItemTooltip.{e.ItemId}";
                    string tip = TranslationServer.Translate(tipKey).ToString();
                    AssertBool(tip != tipKey && tip.Length > 0).IsTrue();
                }
            }

            var debuffs = new (string Key, int Icon, string En, string Zh)[]
            {
                ("Darkness", 22, "Darkness", "黑暗"),
                ("Cursed", 23, "Cursed", "诅咒"),
                ("Bleeding", 30, "Bleeding", "流血"),
                ("Confused", 31, "Confused", "困惑"),
                ("Weak", 33, "Weak", "虚弱"),
                ("Silenced", 35, "Silenced", "沉默"),
                ("Suffocation", 68, "Suffocation", "窒息"),
            };
            foreach (var (key, icon, en, zh) in debuffs)
            {
                AssertBool(ModLoader.Content.Buffs.TryGetValue(key, out var buff))
                    .OverrideFailureMessage($"missing RedPotion debuff {key}").IsTrue();
                if (buff != null)
                {
                    AssertBool(buff.Category == BuffCategory.Debuff).IsTrue();
                    AssertBool(Math.Abs(buff.DefaultDuration - 3600f) < 0.001f).IsTrue();
                }
                AssertBool(ResourceLoader.Exists($"res://resources/images/Buff_{icon}.png"))
                    .OverrideFailureMessage($"missing Buff_{icon}.png").IsTrue();
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool english = locale == "en-US";
                    AssertString(TranslationServer.Translate($"Game.BuffName.{key}").ToString())
                        .IsEqual(english ? en : zh);
                    string descKey = $"Game.BuffDescription.{key}";
                    string desc = TranslationServer.Translate(descKey).ToString();
                    AssertBool(desc != descKey && desc.Length > 0).IsTrue();
                }
            }
            foreach (int icon in new[] { 20, 24, 32, 36 })
                AssertBool(ResourceLoader.Exists($"res://resources/images/Buff_{icon}.png")).IsTrue();
        }
        finally
        {
            TranslationServer.SetLocale(prev);
        }
    }
}
