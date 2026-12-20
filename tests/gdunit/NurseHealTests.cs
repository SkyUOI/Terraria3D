using System;
using GdUnit4;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-NURSE-HEAL-COST-SERVICE-BATCH.</summary>
[TestSuite]
public partial class NurseHealTests
{
    private static int Cost(
        int missing = 0, int debuffs = 0, bool golem = false, bool plantera = false, bool mech = false,
        bool hardmode = false, bool boss3 = false, bool queenBee = false, bool boss2 = false, bool boss1 = false,
        bool expert = false, bool discount = false, float adjustment = 1f) =>
        NurseHealSystem.CalculateHealCost(missing, debuffs, golem, plantera, mech, hardmode, boss3, queenBee,
            boss2, boss1, expert, discount, adjustment);

    [TestCase]
    public void VanillaNurseHealCostMultipliersDebuffsAndRemovalSet()
    {
        AssertInt(Cost()).IsEqual(0);
        AssertInt(Cost(missing: 50)).IsEqual(50);
        AssertInt(Cost(missing: -10)).IsEqual(0);
        AssertInt(Cost(missing: 50, boss1: true)).IsEqual(150);
        AssertInt(Cost(missing: 50, boss2: true)).IsEqual(500);
        AssertInt(Cost(missing: 50, boss3: true)).IsEqual(1250);
        AssertInt(Cost(missing: 50, queenBee: true)).IsEqual(1250);
        AssertInt(Cost(missing: 50, hardmode: true)).IsEqual(3000);
        AssertInt(Cost(missing: 50, hardmode: true, mech: true)).IsEqual(5000);
        AssertInt(Cost(missing: 50, hardmode: true, mech: true, plantera: true)).IsEqual(7500);
        AssertInt(Cost(missing: 50, hardmode: true, mech: true, plantera: true, golem: true)).IsEqual(10000);
        // Tier priority: Golem > Plantera > any mech > Hardmode > Skeletron/Queen Bee > Eater/Brain > Eye.
        AssertInt(Cost(missing: 1, boss1: true, boss2: true, boss3: true, hardmode: true,
            mech: true, plantera: true, golem: true)).IsEqual(200);
        AssertInt(Cost(missing: 1, boss1: true, boss2: true, queenBee: true, hardmode: true)).IsEqual(60);
        AssertInt(Cost(missing: 50, expert: true)).IsEqual(100);
        AssertInt(Cost(missing: 50, discount: true)).IsEqual(40);
        AssertInt(Cost(missing: 50, adjustment: 1.5f)).IsEqual(75);
        AssertInt(Cost(missing: 0, debuffs: 2)).IsEqual(200);
        AssertInt(Cost(missing: 0, debuffs: 1, expert: true)).IsEqual(200);
        AssertInt(Cost(missing: 50, debuffs: 1, adjustment: 1.5f)).IsEqual(225);
        AssertInt(Cost(missing: 0, debuffs: 1, boss3: true, adjustment: 0f)).IsEqual(2500);

        // Vanilla BuffID.Sets.NurseCannotRemoveDebuff entries are never removed/counted.
        foreach (string blocked in new[]
        {
            "Werewolf", "Merfolk", "Campfire", "HeartLamp", "PotionSickness", "WaterCandle",
            "NoBuilding", "NeutralHunger", "Hunger", "Starving", "DryadsWard", "Sunflower",
            "Honey", "StarInBottle", "PeaceCandle", "ShadowCandle", "CatBast", "MonsterBanner",
            "BrainOfConfusionBuff", "PaladinsShield",
        })
            AssertBool(NurseHealSystem.IsRemovableByNurse(blocked))
                .OverrideFailureMessage($"nurse must not remove {blocked}").IsFalse();
        foreach (string removable in new[] { "OnFire", "Poisoned", "BrokenArmor", "Slow", "Frozen", "Blackout", "MoonBite" })
            AssertBool(NurseHealSystem.IsRemovableByNurse(removable))
                .OverrideFailureMessage($"nurse should remove {removable}").IsTrue();
    }
}
