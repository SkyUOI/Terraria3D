using System;
using System.Collections.Generic;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla 1.4.8.5 ItemDropDatabase.RegisterBloodMoonFishing drops for Blood Moon
/// fishing enemies (NPC 586, 587, 618, 620, 621).
/// </summary>
public static class BloodMoonFishingDropCatalog
{
    public static IReadOnlyList<(string ItemId, int Amount)> RollEnemyDrops(
        int npcId, string difficulty, Func<int, int> nextRoll)
    {
        var drops = new List<(string ItemId, int Amount)>();
        if (nextRoll == null) return drops;
        int Roll(int maxExclusive) => maxExclusive <= 1 ? 0 : Math.Clamp(nextRoll(maxExclusive), 0, maxExclusive - 1);
        void Common(string itemId, int chanceDenominator, int minimum = 1, int maximum = 1)
        {
            if (Roll(chanceDenominator) != 0) return;
            int amount = minimum + Roll(maximum - minimum + 1);
            drops.Add((itemId, amount));
        }
        void NormalVsExpert(string itemId)
        {
            bool expert = difficulty is "Expert" or "Master" or "Legendary";
            Common(itemId, expert ? 1 : 2);
        }

        switch (npcId)
        {
            case 586:
            case 587:
                Common("ChumBucket", 2, 4, 6);
                Common("VampireFrogStaff", 8);
                Common("BloodRainBow", 8);
                Common("BloodFishingRod", 8);
                Common("MoneyTrough", 15);
                Common("BloodMoonStarter", 25);
                break;
            case 620:
                Common("ChumBucket", 2, 7, 10);
                Common("SharpTears", 8);
                Common("BloodHamaxe", 8);
                Common("BloodMoonStarter", 25);
                break;
            case 621:
                Common("ChumBucket", 2, 7, 10);
                Common("DripplerFlail", 8);
                Common("BloodHamaxe", 8);
                Common("BloodMoonStarter", 25);
                break;
            case 618:
                Common("ChumBucket", 2, 7, 10);
                NormalVsExpert("SanguineStaff");
                Common("BloodMoonMonolith", 10);
                NormalVsExpert("BloodMoonStarter");
                break;
        }
        return drops;
    }
}
