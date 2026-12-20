using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-SIGHT-BATCH (Spelunker/Hunter/Dangersense/Biome Sight).</summary>
[TestSuite]
public partial class PotionSightTests
{
    private static readonly (string ItemId, string BuffId, int ItemIcon, int BuffIcon,
        string EnItem, string ZhItem, string EnBuff, string ZhBuff)[] Potions =
    {
        ("SpelunkerPotion", "Spelunker", 296, 9,
            "Spelunker Potion", "洞穴探险药水", "Spelunker", "洞穴探险"),
        ("HunterPotion", "Hunter", 304, 17,
            "Hunter Potion", "狩猎药水", "Hunter", "猎人"),
        ("TrapsightPotion", "Dangersense", 2329, 111,
            "Dangersense Potion", "危险感药水", "Dangersense", "危险感"),
        ("BiomeSightPotion", "BiomeSight", 5211, 343,
            "Biome Sight Potion", "生物群系视觉药水", "Biome Sight", "生物群系视觉"),
    };

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaSightPotionsBuffsIconsAndLocalization()
    {
        ModLoader.Initialize();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (var (itemId, buffId, itemIcon, buffIcon,
                enItem, zhItem, enBuff, zhBuff) in Potions)
            {
                float expectedSeconds = buffId switch
                {
                    "Spelunker" => 300f,
                    "Hunter" => 480f,
                    "Dangersense" => 600f,
                    "BiomeSight" => 300f,
                    _ => 0f,
                };
                AssertBool(ModLoader.Content.Buffs.TryGetValue(buffId, out var buff))
                    .OverrideFailureMessage($"missing buff {buffId}").IsTrue();
                if (buff != null)
                {
                    AssertString(buff.Name).IsEqual(enBuff);
                    AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
                    AssertBool(Math.Abs(buff.DefaultDuration - expectedSeconds) < 0.001f).IsTrue();
                }
                AssertBool(ResourceLoader.Exists($"res://resources/images/Buff_{buffIcon}.png"))
                    .OverrideFailureMessage($"missing vanilla Buff_{buffIcon}.png").IsTrue();
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{itemIcon}.png"))
                    .OverrideFailureMessage($"missing vanilla Item_{itemIcon}.png").IsTrue();

                AssertBool(ModLoader.Content.Items.TryGetValue(itemId, out var item))
                    .OverrideFailureMessage($"missing item {itemId}").IsTrue();
                if (item != null)
                {
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertString(item.BuffOnUse ?? string.Empty).IsEqual(buffId);
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - expectedSeconds) < 0.001f).IsTrue();
                }
            }

            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                bool english = locale == "en-US";
                foreach (var (itemId, buffId, _, _, enItem, zhItem, enBuff, zhBuff) in Potions)
                {
                    string buffNameKey = $"Game.BuffName.{buffId}";
                    string buffDescKey = $"Game.BuffDescription.{buffId}";
                    AssertString(TranslationServer.Translate(buffNameKey).ToString())
                        .OverrideFailureMessage($"wrong buff name ({locale}) for {buffId}")
                        .IsEqual(english ? enBuff : zhBuff);
                    string desc = TranslationServer.Translate(buffDescKey).ToString();
                    AssertBool(desc != buffDescKey && desc.Length > 0).IsTrue();
                    string itemNameKey = $"Items.ItemName.{itemId}";
                    string itemTooltipKey = $"Items.ItemTooltip.{itemId}";
                    AssertString(TranslationServer.Translate(itemNameKey).ToString())
                        .OverrideFailureMessage($"wrong item name ({locale}) for {itemId}")
                        .IsEqual(english ? enItem : zhItem);
                    string tooltip = TranslationServer.Translate(itemTooltipKey).ToString();
                    AssertBool(tooltip != itemTooltipKey && tooltip.Length > 0).IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
    }
}
