using System;

namespace Terraria3D.items;

/// <summary>Vanilla Projectile.FishingAttempt drop-level flags.</summary>
public readonly record struct FishingDropLevels(
    bool Common,
    bool Uncommon,
    bool Rare,
    bool VeryRare,
    bool Legendary,
    bool Crate);

/// <summary>
/// Data rules ported from vanilla 1.4.8.5 Item.cs (fishingPole/bait powers),
/// Player.GetFishingConditions / Fishing_GetPowerMultiplier,
/// Projectile.FishingCheck_RollDropLevels and
/// GameContent/FishDropRules/GameContentFishDropPopulator.cs (LavaDrops/CrateDrops).
/// Moon phases, buffs, luck, water size, chum and CratePotion are not available
/// yet and are left out; the caller passes only weather/time/blood-moon inputs.
/// </summary>
public static class FishingLoot
{
    public static int GetPolePower(string? itemId) => itemId switch
    {
        "WoodFishingPole" => 5,
        "ReinforcedFishingPole" => 15,
        "FisherofSouls" => 20,
        "Fleshcatcher" => 22,
        "BloodFishingRod" => 25,
        "FiberglassFishingPole" => 30,
        "ScarabFishingRod" => 30,
        "MechanicsRod" => 35,
        "SittingDucksFishingRod" => 40,
        "HotlineFishingHook" => 45,
        "GoldenFishingRod" => 50,
        _ => 0,
    };

    public static int GetBaitPower(string? itemId) => itemId switch
    {
        "ApprenticeBait" => 15,
        "JourneymanBait" => 30,
        "MasterBait" => 50,
        _ => 0,
    };

    /// <summary>
    /// Player.Fishing_GetBestFishingPole: the selected item wins when it is a pole,
    /// otherwise the strongest pole anywhere in the main inventory is used.
    /// </summary>
    public static int GetBestPolePower(Inventory inventory, out string? poleId)
    {
        var selected = inventory.SelectedItem;
        int power = GetPolePower(selected?.ItemId);
        poleId = selected?.ItemId;
        if (power > 0) return power;
        foreach (var stack in inventory.Main)
        {
            if (stack.IsEmpty) continue;
            int candidate = GetPolePower(stack.ItemId);
            if (candidate > power)
            {
                power = candidate;
                poleId = stack.ItemId;
            }
        }
        return power;
    }

    /// <summary>
    /// Player.GetFishingConditions: base pole + bait powers scaled by the
    /// implementable parts of Fishing_GetPowerMultiplier (rain, dawn/dusk 1.3,
    /// day midday 0.8, night 0.8, Blood Moon 1.1). Minutes use 24h clock
    /// (day is 4:30-19:30, matching DayCycle.IsNight).
    /// </summary>
    public static int ComputeFishingLevel(
        int polePower,
        int baitPower,
        bool raining,
        double minutes,
        bool bloodMoon)
    {
        float multiplier = 1f;
        if (raining) multiplier *= 1.2f;
        bool day = minutes >= 270.0 && minutes < 1170.0;
        if (day && (minutes < 360.0 || minutes > 1080.0)) multiplier *= 1.3f;
        if (day && minutes > 540.0 && minutes < 900.0) multiplier *= 0.8f;
        if (!day && ((minutes > 1278.0) || (minutes < 162.0))) multiplier *= 0.8f;
        if (bloodMoon) multiplier *= 1.1f;
        return (int)((polePower + baitPower) * multiplier);
    }

    /// <summary>
    /// Projectile.FishingCheck_RollDropLevels: exact 150/300/1050/2250/4500
    /// denominators with 2/3/4/5/6 floors and 10% crate chance (25% with
    /// Crate Potion). Roll order matches vanilla.
    /// </summary>
    public static FishingDropLevels RollDropLevels(int fishingLevel, bool cratePotion, Func<int, int> nextInt)
    {
        if (fishingLevel <= 0) fishingLevel = 1;
        int num = Math.Max(2, 150 / fishingLevel);
        int num2 = Math.Max(3, 150 * 2 / fishingLevel);
        int num3 = Math.Max(4, 150 * 7 / fishingLevel);
        int num4 = Math.Max(5, 150 * 15 / fishingLevel);
        int num5 = Math.Max(6, 150 * 30 / fishingLevel);
        int num6 = 10 + (cratePotion ? 15 : 0);
        bool common = nextInt(num) == 0;
        bool uncommon = nextInt(num2) == 0;
        bool rare = nextInt(num3) == 0;
        bool veryRare = nextInt(num4) == 0;
        bool legendary = nextInt(num5) == 0;
        bool crate = nextInt(100) < num6;
        return new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
    }

    /// <summary>
    /// Player.ItemCheck_CheckFishingBobber_ConsumeBait (without Tackle Box):
    /// bait is consumed when NextFloat() * (1 + baitPower / 6) &lt; 1.
    /// </summary>
    public static bool RollBaitConsumption(int baitPower, float roll) =>
        roll * (1f + baitPower / 6f) < 1f;

    public static bool CanFishInLava(string? poleId) => poleId == "HotlineFishingHook";

    /// <summary>
    /// GameContentFishDropPopulator.CrateDrops in exact rule order. Each matching
    /// biome/classic-or-hardmode rule draws a 1/10 chance roll before its rarity
    /// check (as FishDropRule.Attempt does), then the Legendary/VeryRare golden,
    /// Rare/Uncommon iron and finally Any wooden crate rules. A crate flag always
    /// resolves to a crate because the Wooden rule has denominator 1.
    /// </summary>
    public static string? SelectCrateItem(
        bool hardMode,
        string biome,
        int heightLevel,
        FishingDropLevels levels,
        Func<int, int> nextInt)
    {
        if (!levels.Crate) return null;

        if (biome == "Dungeon" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "DungeonFishingCrateHard" : "DungeonFishingCrate";
        if (biome == "Ocean" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "OceanCrateHard" : "OceanCrate";
        if (biome == "Corruption" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "CorruptFishingCrateHard" : "CorruptFishingCrate";
        if (biome == "Crimson" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "CrimsonFishingCrateHard" : "CrimsonFishingCrate";
        if (biome == "Hallow" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "HallowedFishingCrateHard" : "HallowedFishingCrate";
        if (biome == "Jungle" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "JungleFishingCrateHard" : "JungleFishingCrate";
        if (biome == "Snow" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "FrozenCrateHard" : "FrozenCrate";
        if (biome == "Desert" && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "OasisCrateHard" : "OasisCrate";
        if (heightLevel == 0 && nextInt(10) == 0 && levels.Rare)
            return hardMode ? "FloatingIslandFishingCrateHard" : "FloatingIslandFishingCrate";

        if (nextInt(10) == 0 && levels.Legendary)
            return hardMode ? "GoldenCrateHard" : "GoldenCrate";
        if (nextInt(10) == 0 && levels.VeryRare)
            return hardMode ? "GoldenCrateHard" : "GoldenCrate";
        if (nextInt(10) == 0 && levels.Rare)
            return hardMode ? "IronCrateHard" : "IronCrate";
        if (nextInt(10) == 0 && levels.Uncommon)
            return hardMode ? "IronCrateHard" : "IronCrate";
        nextInt(1);
        return hardMode ? "WoodenCrateHard" : "WoodenCrate";
    }

    /// <summary>
    /// GameContentFishDropPopulator.LavaDrops crate rule:
    /// AddWithHardmode(Rarity.Any, 6, 4877, 4878, InLava, CanFishInLava, Crate).
    /// </summary>
    public static string? SelectLavaCrate(bool hardMode, bool canFishInLava, bool crate, int rollSix)
    {
        if (!crate || !canFishInLava) return null;
        if (rollSix != 0) return null;
        return hardMode ? "LavaCrateHard" : "LavaCrate";
    }
}
