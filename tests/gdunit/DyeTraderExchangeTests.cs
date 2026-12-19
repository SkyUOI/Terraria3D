using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.entities.npcs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-DYETRADER-EXOTIC-PLANT-EXCHANGE-BATCH.</summary>
[TestSuite]
public partial class DyeTraderExchangeTests
{
    [TestCase]
    public void VanillaExoticPlantsAndDyeTraderRewardPoolStages()
    {
        ModLoader.Initialize();
        var plants = new[] { "StrangePlant1", "StrangePlant2", "StrangePlant3", "StrangePlant4" };
        AssertInt(DyeTraderExchange.ExoticPlantIds.Length).IsEqual(plants.Length);
        for (int i = 0; i < plants.Length; i++)
        {
            AssertString(DyeTraderExchange.ExoticPlantIds[i]).IsEqual(plants[i]);
            AssertBool(ModLoader.Content.Items.ContainsKey(plants[i]))
                .OverrideFailureMessage($"exotic plant unregistered: {plants[i]}").IsTrue();
            AssertBool(DyeTraderExchange.IsExoticPlant(plants[i])).IsTrue();
        }
        AssertBool(DyeTraderExchange.IsExoticPlant("Daybloom")).IsFalse();
        AssertBool(DyeTraderExchange.IsExoticPlant(null)).IsFalse();

        var baseExpected = new[]
        {
            "RedAcidDye", "BlueAcidDye", "MushroomDye", "AcidDye", "PurpleOozeDye",
            "ReflectiveDye", "ReflectiveGoldDye", "ReflectiveSilverDye", "ReflectiveObsidianDye",
            "ReflectiveCopperDye", "ReflectiveMetalDye", "NegativeDye", "MirageDye", "ShadowDye",
        };
        var hardmodeExpected = new[]
        {
            "TwilightDye", "HadesDye", "GrimDye", "BurningHadesDye", "ShadowflameHadesDye",
            "PhaseDye", "ShiftingSandsDye", "GelDye",
        };
        var mechExpected = new[] { "ChlorophyteDye", "LivingFlameDye", "LivingOceanDye", "LivingRainbowDye" };
        var planteraExpected = new[] { "WispDye", "PixieDye", "UnicornWispDye", "InfernalWispDye" };
        var martianExpected = new[] { "MartianArmorDye", "MidnightRainbowDye" };
        var moonLordExpected = new[] { "DevDye" };

        AssertBool(DyeTraderExchange.BaseDyes.SequenceEqual(baseExpected)).IsTrue();
        AssertBool(DyeTraderExchange.HardmodeDyes.SequenceEqual(hardmodeExpected)).IsTrue();
        AssertBool(DyeTraderExchange.MechBossDyes.SequenceEqual(mechExpected)).IsTrue();
        AssertBool(DyeTraderExchange.PlanteraDyes.SequenceEqual(planteraExpected)).IsTrue();
        AssertBool(DyeTraderExchange.MartianDyes.SequenceEqual(martianExpected)).IsTrue();
        AssertBool(DyeTraderExchange.MoonLordDyes.SequenceEqual(moonLordExpected)).IsTrue();

        foreach (string dye in baseExpected.Concat(hardmodeExpected).Concat(mechExpected)
                     .Concat(planteraExpected).Concat(martianExpected).Concat(moonLordExpected))
            AssertBool(ModLoader.Content.Items.ContainsKey(dye))
                .OverrideFailureMessage($"DyeTrader reward item unregistered: {dye}").IsTrue();

        // Vanilla GetDyeTraderReward adds the Hardmode block before boss-gated dyes.
        AssertInt(DyeTraderExchange.BuildRewardPool(false, true, true, true, true).Count).IsEqual(14);
        AssertInt(DyeTraderExchange.BuildRewardPool(true, false, false, false, false).Count).IsEqual(22);
        AssertInt(DyeTraderExchange.BuildRewardPool(true, true, false, false, false).Count).IsEqual(26);
        AssertInt(DyeTraderExchange.BuildRewardPool(true, true, true, false, false).Count).IsEqual(30);
        AssertInt(DyeTraderExchange.BuildRewardPool(true, true, true, true, false).Count).IsEqual(32);
        AssertInt(DyeTraderExchange.BuildRewardPool(true, true, true, true, true).Count).IsEqual(33);

        var full = DyeTraderExchange.BuildRewardPool(true, true, true, true, true);
        AssertBool(full.SequenceEqual(baseExpected.Concat(hardmodeExpected).Concat(mechExpected)
            .Concat(planteraExpected).Concat(martianExpected).Concat(moonLordExpected))).IsTrue();
        AssertBool(DyeTraderExchange.IsRarePlantTradeAvailable(false)).IsFalse();
        AssertBool(DyeTraderExchange.IsRarePlantTradeAvailable(true)).IsTrue();
        AssertInt(DyeTraderExchange.RewardStack).IsEqual(6);

        // Uniform selection maps nextInt directly onto the current pool.
        var basePool = DyeTraderExchange.BuildRewardPool(false, false, false, false, false);
        for (int i = 0; i < basePool.Count; i++)
            AssertString(DyeTraderExchange.RollDye(null, _ => i)).IsEqual(basePool[i]);
        AssertString(DyeTraderExchange.RollDye(null, _ => -5)).IsEqual(basePool[0]);
        AssertString(DyeTraderExchange.RollDye(null, _ => 999)).IsEqual(basePool[^1]);
    }
}
