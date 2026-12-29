using System;
using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// TASK-0030 pure coverage for vanilla thorn hazard rules:
/// TileIDs 32 (CorruptThorns), 69 (JungleThorns), 352 (CrimsonThorns) and 655
/// (PlanteraThorns): TouchDamageImmediate values, TouchDamageDestroyTile,
/// Main.tileLavaDeath and WorldGen.SpawnPlanteraThorns ranges.
/// </summary>
[TestSuite]
public partial class ThornRulesTests
{
    [TestCase]
    public void ThornTileTouchDamageLavaDeathAndPlanteraSpawnRulesMatchVanilla()
    {
        AssertBool(ThornRules.IsThornTile(32)).IsTrue();
        AssertBool(ThornRules.IsThornTile(69)).IsTrue();
        AssertBool(ThornRules.IsThornTile(352)).IsTrue();
        AssertBool(ThornRules.IsThornTile(655)).IsTrue();
        AssertBool(ThornRules.IsThornTile(80)).IsFalse();
        AssertBool(ThornRules.IsThornTile(0)).IsFalse();

        AssertInt(ThornRules.TouchDamage(32)).IsEqual(10);
        AssertInt(ThornRules.TouchDamage(69)).IsEqual(17);
        AssertInt(ThornRules.TouchDamage(352)).IsEqual(10);
        AssertInt(ThornRules.TouchDamage(655)).IsEqual(100);
        AssertInt(ThornRules.TouchDamage(80)).IsEqual(0);

        foreach (int tile in new[] { 32, 69, 352, 655 })
        {
            AssertBool(ThornRules.DestroysTileOnTouch(tile)).OverrideFailureMessage($"tile {tile}").IsTrue();
            AssertBool(ThornRules.HasLavaDeath(tile)).OverrideFailureMessage($"lava death {tile}").IsTrue();
        }
        AssertBool(ThornRules.DestroysTileOnTouch(80)).IsFalse();
        AssertBool(ThornRules.HasLavaDeath(80)).IsFalse();

        AssertString(ThornRules.BlockIdForTile(32) ?? string.Empty).IsEqual("CorruptThorns");
        AssertString(ThornRules.BlockIdForTile(69) ?? string.Empty).IsEqual("JungleThorns");
        AssertString(ThornRules.BlockIdForTile(352) ?? string.Empty).IsEqual("CrimsonThorns");
        AssertString(ThornRules.BlockIdForTile(655) ?? string.Empty).IsEqual("PlanteraThorns");
        AssertString(ThornRules.BlockIdForTile(80) ?? string.Empty).IsEqual(string.Empty);

        AssertInt(ThornRules.PlanteraThornMinLines).IsEqual(3);
        AssertInt(ThornRules.PlanteraThornMaxLinesExclusive).IsEqual(6);
        AssertInt(ThornRules.PlanteraThornMinLength).IsEqual(15);
        AssertInt(ThornRules.PlanteraThornMaxLengthExclusive).IsEqual(31);
        AssertInt(ThornRules.PlanteraThornDirectionChangeDenominator).IsEqual(5);
    }

    [TestCase]
    public void DamageVarianceMatchesMainDamageVarAndLuckBranching()
    {
        static Func<int, int, int> Rolls(params int[] rolls)
        {
            int index = 0;
            return (min, maxExclusive) =>
                Math.Clamp(rolls[Math.Min(index++, rolls.Length - 1)], min, maxExclusive - 1);
        }

        // Baseline no-luck roll: ±15% with banker's Math.Round; float NextFloat is not drawn.
        AssertInt(DamageVariance.Roll(10f, 0f, Rolls(0), () => 0.5f)).IsEqual(10);
        AssertInt(DamageVariance.Roll(10f, 0f, Rolls(15), () => 0.5f)).IsEqual(12); // 11.5 -> 12
        AssertInt(DamageVariance.Roll(10f, 0f, Rolls(-15), () => 0.5f)).IsEqual(8); // 8.5 -> 8

        int rollCalls = 0, floatCalls = 0;
        DamageVariance.Roll(10f, 0f,
            (min, maxExclusive) => { rollCalls++; return 0; },
            () => { floatCalls++; return 0.0f; });
        AssertInt(rollCalls).IsEqual(1);
        AssertInt(floatCalls).IsEqual(0);

        // Positive luck (here input +0.5) may roll a second spread and keeps the higher roll.
        rollCalls = 0;
        floatCalls = 0;
        int positive = DamageVariance.Roll(10f, 0.5f,
            (min, maxExclusive) => { rollCalls++; return rollCalls == 1 ? 15 : -15; },
            () => { floatCalls++; return 0.2f; });
        AssertInt(positive).IsEqual(12); // max(11.5, 8.5)
        AssertInt(rollCalls).IsEqual(2);
        AssertInt(floatCalls).IsEqual(1);

        // Positive luck proc miss does not roll the second spread.
        rollCalls = 0;
        int positiveMiss = DamageVariance.Roll(10f, 0.5f,
            (min, maxExclusive) => { rollCalls++; return 15; },
            () => 0.5f);
        AssertInt(positiveMiss).IsEqual(12);
        AssertInt(rollCalls).IsEqual(1);

        // Negative luck (input -0.5) may roll second spread and keeps the lower roll.
        rollCalls = 0;
        int negative = DamageVariance.Roll(10f, -0.5f,
            (min, maxExclusive) => { rollCalls++; return rollCalls == 1 ? -15 : 15; },
            () => 0.2f);
        AssertInt(negative).IsEqual(8); // min(8.5, 11.5)
        AssertInt(rollCalls).IsEqual(2);

        // Negative luck proc miss keeps first roll.
        rollCalls = 0;
        int negativeMiss = DamageVariance.Roll(10f, -0.5f,
            (min, maxExclusive) => { rollCalls++; return -15; },
            () => 0.5f);
        AssertInt(negativeMiss).IsEqual(8);
        AssertInt(rollCalls).IsEqual(1);
    }

    [TestCase]
    public void PlanteraThornDirectionsRemainInVanillaVerticalPlane()
    {
        // Vanilla horizontal start maps to ±X (XY plane) or ±Z (YZ plane); vertical maps ±Y.
        ThornRules.GridStep xyRight = ThornRules.InitialPlanteraThornDirection(false, 1, false);
        ThornRules.GridStep xyLeft = ThornRules.InitialPlanteraThornDirection(false, -1, false);
        ThornRules.GridStep yzBack = ThornRules.InitialPlanteraThornDirection(false, 1, true);
        ThornRules.GridStep yzForward = ThornRules.InitialPlanteraThornDirection(false, -1, true);
        ThornRules.GridStep up = ThornRules.InitialPlanteraThornDirection(true, 1, false);
        ThornRules.GridStep down = ThornRules.InitialPlanteraThornDirection(true, -1, true);
        AssertInt(xyRight.X).IsEqual(1); AssertInt(xyRight.Z).IsEqual(0);
        AssertInt(xyLeft.X).IsEqual(-1); AssertInt(xyLeft.Z).IsEqual(0);
        AssertInt(yzBack.Z).IsEqual(1); AssertInt(yzBack.X).IsEqual(0);
        AssertInt(yzForward.Z).IsEqual(-1); AssertInt(yzForward.X).IsEqual(0);
        AssertInt(up.Y).IsEqual(1);
        AssertInt(down.Y).IsEqual(-1);

        // Every switch toggles between vertical and the line's fixed horizontal axis.
        ThornRules.GridStep xyTurnFromVertical = ThornRules.PerpendicularPlanteraThornDirection(up, -1, false);
        AssertInt(xyTurnFromVertical.X).IsEqual(-1); AssertInt(xyTurnFromVertical.Y).IsEqual(0); AssertInt(xyTurnFromVertical.Z).IsEqual(0);
        ThornRules.GridStep xyTurnFromHorizontal = ThornRules.PerpendicularPlanteraThornDirection(xyRight, -1, false);
        AssertInt(xyTurnFromHorizontal.Y).IsEqual(-1); AssertInt(xyTurnFromHorizontal.X).IsEqual(0); AssertInt(xyTurnFromHorizontal.Z).IsEqual(0);
        ThornRules.GridStep yzTurnFromVertical = ThornRules.PerpendicularPlanteraThornDirection(down, 1, true);
        AssertInt(yzTurnFromVertical.Z).IsEqual(1); AssertInt(yzTurnFromVertical.X).IsEqual(0); AssertInt(yzTurnFromVertical.Y).IsEqual(0);
        ThornRules.GridStep yzTurnFromHorizontal = ThornRules.PerpendicularPlanteraThornDirection(yzBack, 1, true);
        AssertInt(yzTurnFromHorizontal.Y).IsEqual(1); AssertInt(yzTurnFromHorizontal.X).IsEqual(0); AssertInt(yzTurnFromHorizontal.Z).IsEqual(0);
    }
}
