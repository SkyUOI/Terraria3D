using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-POTION-MOVEMENT-BATCH (Water Walking / Gravitation potions).</summary>
[TestSuite]
public partial class PotionMovementTests
{
    private static readonly (string ItemId, string BuffId, int ItemIcon, int BuffIcon,
        string EnItem, string ZhItem, string EnBuff, string ZhBuff)[] Potions =
    {
        ("WaterWalkingPotion", "WaterWalking", 302, 15,
            "Water Walking Potion", "水上漂药水", "Water Walking", "水上漂"),
        ("GravitationPotion", "Gravitation", 305, 18,
            "Gravitation Potion", "重力药水", "Gravitation", "重力"),
    };

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWaterWalkingAndGravitationPotionsMetadataAndInputAction()
    {
        ModLoader.Initialize();
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (var (itemId, buffId, itemIcon, buffIcon,
                enItem, zhItem, enBuff, zhBuff) in Potions)
            {
                float expectedBuffSeconds = buffId == "WaterWalking" ? 600f : 180f;
                AssertBool(ModLoader.Content.Buffs.TryGetValue(buffId, out var buff))
                    .OverrideFailureMessage($"missing buff {buffId}").IsTrue();
                if (buff != null)
                {
                    AssertString(buff.Name).IsEqual(enBuff);
                    AssertBool(buff.Category == BuffCategory.Buff).IsTrue();
                    AssertBool(Math.Abs(buff.DefaultDuration - expectedBuffSeconds) < 0.001f)
                        .OverrideFailureMessage($"{buffId} duration mismatch").IsTrue();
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
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - expectedBuffSeconds) < 0.001f).IsTrue();
                }
            }

            // Up-arrow action used by Gravitation (vanilla controlUp) is registered in project InputMap.
            AssertBool(InputMap.HasAction("reverse_gravity"))
                .OverrideFailureMessage("missing reverse_gravity input action").IsTrue();
            bool hasUpKey = false;
            foreach (var ev in InputMap.ActionGetEvents("reverse_gravity"))
            {
                if (ev is InputEventKey key && key.PhysicalKeycode == Key.Up)
                {
                    hasUpKey = true;
                    break;
                }
            }
            AssertBool(hasUpKey).OverrideFailureMessage("reverse_gravity must bind Key.Up").IsTrue();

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
