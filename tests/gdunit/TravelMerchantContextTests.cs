using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.npcs;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-TRAVELING-MERCHANT-WORLD-CONTEXT-LUCK regression:
/// - BuildTravelShopContext mirrors WorldPlan.GetGoodWorld / TenthAnniversaryWorld.
/// - GenerateStock applies Player.Luck via vanilla Luck.RollLuck positive/negative branches.
/// - Default luck=0 deterministic stock remains unchanged.
/// </summary>
[TestSuite]
public partial class TravelMerchantContextTests
{
    private static int RollSequence(int[] sequence, ref int index) =>
        index < sequence.Length ? sequence[index++] : 0;

    [TestCase]
    public void RollLuckMatchesVanillaPositiveAndNegativeBranches()
    {
        // luck == 0: plain Next(range).
        int index = 0;
        int[] plain = [73, 0, 0];
        AssertInt(TravelingMerchantShop.RollLuckWithLuck(
            max => RollSequence(plain, ref index), 0f, 100)).IsEqual(73);
        AssertInt(index).IsEqual(1);

        // Positive luck: NextFloat(10000)=0 < 0.5 -> bound Next(50)=0 -> 50 + Next(50)=7 -> result 7.
        index = 0;
        int[] positive = [0, 0, 7, 0, 0];
        AssertInt(TravelingMerchantShop.RollLuckWithLuck(
            max => RollSequence(positive, ref index), 0.5f, 100)).IsEqual(7);
        AssertInt(index).IsEqual(3);

        // Negative luck: NextFloat(10000)=0 < 0.5 -> bound Next(100)=0 -> 100 + Next(100)=25 -> result 25.
        index = 0;
        int[] negative = [0, 0, 25, 0, 0];
        AssertInt(TravelingMerchantShop.RollLuckWithLuck(
            max => RollSequence(negative, ref index), -0.5f, 100)).IsEqual(25);
        AssertInt(index).IsEqual(3);

        // Failed luck check consumes only the NextFloat call plus the normal roll.
        index = 0;
        int[] failedPositive = [9000, 44, 0];
        AssertInt(TravelingMerchantShop.RollLuckWithLuck(
            max => RollSequence(failedPositive, ref index), 0.5f, 100)).IsEqual(44);
        AssertInt(index).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LiveWorldFlagsFlowIntoTravelShopContextAndStock()
    {
        bool supportsAnniversary = typeof(WorldPlan)
            .GetProperty("TenthAnniversaryWorld",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) != null;
        try
        {
            TownNpcSystem.SetTravelShopWorldFlagsForTest(false, false);
            var baseline = TownNpcSystem.BuildTravelShopContextForTest(null);
            AssertBool(baseline.GetGoodWorld).IsFalse();
            AssertBool(baseline.TenthAnniversaryWorld).IsFalse();
            AssertFloat(baseline.PlayerLuck).IsEqual(0f);
            var baseStock = TravelingMerchantShop.GenerateStock(777, baseline);

            TownNpcSystem.SetTravelShopWorldFlagsForTest(true, true);
            var anniversary = TownNpcSystem.BuildTravelShopContextForTest(null);
            AssertBool(anniversary.GetGoodWorld).IsTrue();
            if (supportsAnniversary)
            {
                AssertBool(anniversary.TenthAnniversaryWorld).IsTrue();
                var anniversaryStock = TravelingMerchantShop.GenerateStock(777, anniversary);
                AssertInt(anniversaryStock.Count).OverrideFailureMessage(
                    "Tenth Anniversary adds a base slot to seed 777 stock").IsGreater(baseStock.Count);
            }
            else
            {
                AssertBool(anniversary.TenthAnniversaryWorld).IsFalse();
            }

            // PlayerLuck is carried into the deterministic roll stream (positive luck can add slots).
            var lucky = new TravelShopContext { PlayerLuck = 1f };
            var luckyStock = TravelingMerchantShop.GenerateStock(777, lucky);
            AssertInt(luckyStock.Count).OverrideFailureMessage(
                "Luck 1.0 should change seed 777 stock vs luck 0").IsNotEqual(baseStock.Count);
        }
        finally
        {
            TownNpcSystem.SetTravelShopWorldFlagsForTest(false, false);
        }
    }

    [TestCase]
    public void AnniversaryStockPairsRemainDedupedAndRegisteredShape()
    {
        var context = new TravelShopContext
        {
            TenthAnniversaryWorld = true,
            GetGoodWorld = false,
            ExpertMode = true,
            Hardmode = true,
            DownedBoss1 = true,
            DownedBoss3 = true,
            DownedMechBoss1 = true,
            DownedMechBoss2 = true,
            DownedMechBoss3 = true,
            DownedQueenBee = true,
            DownedMoonLord = true,
            DownedMartians = true,
            DownedFrost = true,
            ShadowOrbSmashed = true,
        };
        var stock = TravelingMerchantShop.GenerateStock(424242, context);
        AssertBool(stock.Count >= 6).OverrideFailureMessage($"Expected >=6 rolls, got {stock.Count}").IsTrue();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in stock)
        {
            AssertBool(!string.IsNullOrWhiteSpace(id)).IsTrue();
            AssertBool(seen.Add(id)).OverrideFailureMessage($"Duplicate travel stock {id}").IsTrue();
        }
    }
}
