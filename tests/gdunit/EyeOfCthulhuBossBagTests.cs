using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-EOC-SHIELD-BOSS-BAG: verifies vanilla 1.4.5.8 Shield of Cthulhu
/// (EoCShield 3097) source: Player.OpenBossBag case 3319 (EyeOfCthulhuBossBag)
/// grants it 100%, plus EyeMask 1/7, Binoculars 1/30, 30-90 ore (three 10-30
/// rolls), seeds 1-3 and UnholyArrow 20-50, with no coin/potion/wooden arrow.
/// </summary>
[TestSuite]
public partial class EyeOfCthulhuBossBagTests
{
    private static int Count(Player player, string itemId) => player.CountInventoryItem(itemId);

    [TestCase]
    [RequireGodotRuntime]
    public void EoCShieldRegistrationAndEyeBagLootMatchVanillaOpenBossBag3319()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("EoCShield")).OverrideFailureMessage("Missing registered item EoCShield").IsTrue();
        AssertObject(ItemIcons.Icon("EoCShield")).OverrideFailureMessage("Missing EoCShield icon").IsNotNull();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_3097.png"))
            .OverrideFailureMessage("Missing vanilla icon Item_3097.png").IsTrue();
        string nameKey = "Items.ItemName.EoCShield";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                   !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized name for EoCShield").IsTrue();
        AssertBool(items["EoCShield"].Category == ItemCategory.Accessory).IsTrue();
        AssertInt(items["EoCShield"].MaxStack).IsEqual(1);
        AssertInt(items["EoCShield"].Defense).OverrideFailureMessage(
            "Vanilla Item.cs EoCShield defense 2").IsEqual(2);

        var originalEvil = BiomeDetector.WorldEvil;
        try
        {
            const int OpenCount = 700;
            GD.Seed(20261223);
            foreach (string evil in new[] { "Corruption", "Crimson" })
            {
                BiomeDetector.WorldEvil = evil;
                string ore = evil == "Crimson" ? "CrimtaneOre" : "DemoniteOre";
                string otherOre = evil == "Crimson" ? "DemoniteOre" : "CrimtaneOre";
                string seeds = evil == "Crimson" ? "CrimsonSeeds" : "CorruptSeeds";
                string otherSeeds = evil == "Crimson" ? "CorruptSeeds" : "CrimsonSeeds";
                int eyeMask = 0;
                int binoculars = 0;

                for (int i = 0; i < OpenCount; i++)
                {
                    var player = new Player();
                    try
                    {
                        AssertBool(BossCatalog.OpenBossBag("EyeOfCthulhuBossBag", player))
                            .OverrideFailureMessage("EyeOfCthulhuBossBag must be a supported bag").IsTrue();

                        AssertInt(Count(player, "EoCShield")).OverrideFailureMessage(
                            "OpenBossBag case 3319 must always grant 3097 EoCShield").IsEqual(1);
                        int arrows = Count(player, "UnholyArrow");
                        AssertBool(arrows is >= 20 and <= 50).OverrideFailureMessage(
                            $"OpenBossBag case 3319 UnholyArrow 47 count {arrows}").IsTrue();
                        int oreCount = Count(player, ore);
                        AssertBool(oreCount is >= 30 and <= 90).OverrideFailureMessage(
                            $"OpenBossBag case 3319 {(evil == "Crimson" ? 880 : 56)} count (3x 10-30) {oreCount}").IsTrue();
                        AssertInt(Count(player, otherOre)).OverrideFailureMessage(
                            "Eye bag must only grant the world evil ore").IsEqual(0);
                        int seedCount = Count(player, seeds);
                        AssertBool(seedCount is >= 1 and <= 3).OverrideFailureMessage(
                            $"OpenBossBag case 3319 seeds count 1-3 got {seedCount}").IsTrue();
                        AssertInt(Count(player, otherSeeds)).OverrideFailureMessage(
                            "Eye bag must only grant the world evil seeds").IsEqual(0);
                        AssertInt(Count(player, "GoldCoin")).OverrideFailureMessage(
                            "OpenBossBag case 3319 does not grant coins").IsEqual(0);
                        AssertInt(Count(player, "LesserHealingPotion")).OverrideFailureMessage(
                            "OpenBossBag case 3319 does not grant potions").IsEqual(0);
                        AssertInt(Count(player, "WoodenArrow")).OverrideFailureMessage(
                            "OpenBossBag case 3319 does not grant WoodenArrow").IsEqual(0);
                        // Independent vanilla 1/7 mask and 1/30 Binoculars rolls (0 or 1).
                        int masks = Count(player, "EyeMask");
                        int binoc = Count(player, "Binoculars");
                        AssertBool(masks is 0 or 1 && binoc is 0 or 1)
                            .OverrideFailureMessage($"Eye bag bonus rolls must be single copies (mask={masks}, binoc={binoc})").IsTrue();
                        eyeMask += masks;
                        binoculars += binoc;
                    }
                    finally
                    {
                        player.Free();
                    }
                }

                // Vanilla Main.rand.Next(7)==0 / Next(30)==0: expected 100 and 23.3 of 700.
                AssertBool(eyeMask is >= 45 and <= 175).OverrideFailureMessage(
                    $"{evil} EyeMask 1/7 count {eyeMask}/{OpenCount}").IsTrue();
                AssertBool(binoculars is >= 4 and <= 60).OverrideFailureMessage(
                    $"{evil} Binoculars 1/30 count {binoculars}/{OpenCount}").IsTrue();
            }
        }
        finally
        {
            BiomeDetector.WorldEvil = originalEvil;
        }
    }
}
