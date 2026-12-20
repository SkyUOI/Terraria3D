using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-LOVE-STINK-BATCH (thrown Love/Stink potions).</summary>
[TestSuite]
public partial class PotionLoveStinkTests
{
    private static readonly (string ItemId, string BuffId, int ItemIcon, int BuffIcon, int ProjectileIcon,
        string EnItem, string ZhItem, string EnBuff, string ZhBuff)[] Potions =
    {
        ("LovePotion", "Lovestruck", 2352, 119, 370, "Love Potion", "爱情药水", "Lovestruck", "热恋"),
        ("StinkPotion", "Stinky", 2353, 120, 371, "Stink Potion", "臭味药水", "Stinky", "恶臭"),
    };

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaLoveAndStinkPotionsBuffsIconsAndLocalization()
    {
        ModLoader.Initialize();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (var (itemId, buffId, itemIcon, buffIcon, projectileIcon,
                enItem, zhItem, enBuff, zhBuff) in Potions)
            {
                AssertBool(ModLoader.Content.Buffs.TryGetValue(buffId, out var buff))
                    .OverrideFailureMessage($"missing buff {buffId}").IsTrue();
                if (buff != null)
                {
                    AssertString(buff.Name).IsEqual(enBuff);
                    AssertBool(buff.Category == BuffCategory.Debuff).IsTrue();
                    AssertBool(Math.Abs(buff.DefaultDuration - 30f) < 0.001f)
                        .OverrideFailureMessage($"{buffId} duration must be 1800 ticks = 30s").IsTrue();
                }
                AssertBool(ResourceLoader.Exists($"res://resources/images/Buff_{buffIcon}.png"))
                    .OverrideFailureMessage($"missing vanilla Buff_{buffIcon}.png").IsTrue();
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{itemIcon}.png"))
                    .OverrideFailureMessage($"missing vanilla Item_{itemIcon}.png").IsTrue();
                AssertBool(ResourceLoader.Exists($"res://resources/images/Projectile_{projectileIcon}.png"))
                    .OverrideFailureMessage($"missing vanilla Projectile_{projectileIcon}.png").IsTrue();

                AssertBool(ModLoader.Content.Items.TryGetValue(itemId, out var item))
                    .OverrideFailureMessage($"missing item {itemId}").IsTrue();
                if (item != null)
                {
                    AssertInt((int)item.Category).IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).IsTrue();
                    AssertInt(item.MaxStack).IsEqual(30);
                    AssertBool(string.IsNullOrEmpty(item.BuffOnUse))
                        .OverrideFailureMessage($"{itemId} is thrown; buffs come from projectile impact, not BuffOnUse").IsTrue();
                }
            }

            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                bool english = locale == "en-US";
                foreach (var (itemId, buffId, _, _, _, enItem, zhItem, enBuff, zhBuff) in Potions)
                {
                    string buffNameKey = $"Game.BuffName.{buffId}";
                    string buffDescKey = $"Game.BuffDescription.{buffId}";
                    AssertString(TranslationServer.Translate(buffNameKey).ToString())
                        .OverrideFailureMessage($"wrong buff name ({locale}) for {buffId}")
                        .IsEqual(english ? enBuff : zhBuff);
                    string desc = TranslationServer.Translate(buffDescKey).ToString();
                    AssertBool(desc != buffDescKey && desc.Length > 0)
                        .OverrideFailureMessage($"missing buff description localization ({locale}): {buffDescKey}").IsTrue();

                    string itemNameKey = $"Items.ItemName.{itemId}";
                    string itemTooltipKey = $"Items.ItemTooltip.{itemId}";
                    AssertString(TranslationServer.Translate(itemNameKey).ToString())
                        .OverrideFailureMessage($"wrong item name ({locale}) for {itemId}")
                        .IsEqual(english ? enItem : zhItem);
                    string tooltip = TranslationServer.Translate(itemTooltipKey).ToString();
                    AssertBool(tooltip != itemTooltipKey && tooltip.Length > 0)
                        .OverrideFailureMessage($"missing item tooltip localization ({locale}): {itemTooltipKey}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
    }
}
