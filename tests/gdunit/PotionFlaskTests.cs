using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-FLASK-IMBUE-BATCH (8 vanilla weapon-imbue flasks).</summary>
[TestSuite]
public partial class PotionFlaskTests
{
    private static readonly (string ItemId, string BuffId, int ItemIcon, int BuffIcon)[] Flasks =
    {
        ("FlaskofVenom", "WeaponImbueVenom", 1340, 71),
        ("FlaskofCursedFlames", "WeaponImbueCursedFlames", 1353, 73),
        ("FlaskofFire", "WeaponImbueFire", 1354, 74),
        ("FlaskofGold", "WeaponImbueGold", 1355, 75),
        ("FlaskofIchor", "WeaponImbueIchor", 1356, 76),
        ("FlaskofNanites", "WeaponImbueNanites", 1357, 77),
        ("FlaskofParty", "WeaponImbueConfetti", 1358, 78),
        ("FlaskofPoison", "WeaponImbuePoison", 1359, 79),
    };

    private static readonly Dictionary<string, (string En, string Zh)> BuffNames = new()
    {
        ["WeaponImbueVenom"] = ("Weapon Imbue: Potent Venom", "武器灌注：酸性毒液"),
        ["WeaponImbueCursedFlames"] = ("Weapon Imbue: Cursed Flames", "武器灌注：诅咒焰"),
        ["WeaponImbueFire"] = ("Weapon Imbue: Fire", "武器灌注：火焰"),
        ["WeaponImbueGold"] = ("Weapon Imbue: Gold", "武器灌注：金"),
        ["WeaponImbueIchor"] = ("Weapon Imbue: Ichor", "武器灌注：灵液"),
        ["WeaponImbueNanites"] = ("Weapon Imbue: Nanites", "武器灌注：纳米机器人"),
        ["WeaponImbueConfetti"] = ("Weapon Imbue: Confetti", "武器灌注：彩纸"),
        ["WeaponImbuePoison"] = ("Weapon Imbue: Poison", "武器灌注：毒药"),
    };

    private static readonly Dictionary<string, (string En, string Zh)> ItemNames = new()
    {
        ["FlaskofVenom"] = ("Flask of Venom", "毒液药剂"),
        ["FlaskofCursedFlames"] = ("Flask of Cursed Flames", "诅咒焰药剂"),
        ["FlaskofFire"] = ("Flask of Fire", "烈火药剂"),
        ["FlaskofGold"] = ("Flask of Gold", "金药剂"),
        ["FlaskofIchor"] = ("Flask of Ichor", "灵液药剂"),
        ["FlaskofNanites"] = ("Flask of Nanites", "纳米机器人药剂"),
        ["FlaskofParty"] = ("Flask of Party", "派对药剂"),
        ["FlaskofPoison"] = ("Flask of Poison", "毒药剂"),
    };

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWeaponImbueFlasksBuffsIconsAndLocalization()
    {
        ModLoader.Initialize();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (var (itemId, buffId, itemIcon, buffIcon) in Flasks)
            {
                AssertBool(ModLoader.Content.Buffs.TryGetValue(buffId, out var buff))
                    .OverrideFailureMessage($"missing buff {buffId}").IsTrue();
                if (buff != null)
                {
                    AssertString(buff.Name).IsEqual(BuffNames[buffId].En);
                    AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
                    AssertBool(Math.Abs(buff.DefaultDuration - 1200f) < 0.001f)
                        .OverrideFailureMessage($"{buffId} duration must be 72000 ticks = 1200s").IsTrue();
                    AssertString(buff.Group).IsEqual("WeaponImbue");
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
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - 1200f) < 0.001f).IsTrue();
                }
            }

            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                bool english = locale == "en-US";
                foreach (var (itemId, buffId, _, _) in Flasks)
                {
                    string buffNameKey = $"Game.BuffName.{buffId}";
                    string buffDescKey = $"Game.BuffDescription.{buffId}";
                    string expectedBuffName = english ? BuffNames[buffId].En : BuffNames[buffId].Zh;
                    AssertString(TranslationServer.Translate(buffNameKey).ToString())
                        .OverrideFailureMessage($"wrong buff name ({locale}) for {buffId}").IsEqual(expectedBuffName);
                    string desc = TranslationServer.Translate(buffDescKey).ToString();
                    AssertBool(desc != buffDescKey && desc.Length > 0)
                        .OverrideFailureMessage($"missing buff description localization ({locale}): {buffDescKey}").IsTrue();

                    string itemNameKey = $"Items.ItemName.{itemId}";
                    string itemTooltipKey = $"Items.ItemTooltip.{itemId}";
                    string expectedItemName = english ? ItemNames[itemId].En : ItemNames[itemId].Zh;
                    AssertString(TranslationServer.Translate(itemNameKey).ToString())
                        .OverrideFailureMessage($"wrong item name ({locale}) for {itemId}").IsEqual(expectedItemName);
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
