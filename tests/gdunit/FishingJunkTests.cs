using System;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-FISHING-JUNK-JOJACOLA-DRYAD-CHAT-BATCH.</summary>
[TestSuite]
public partial class FishingJunkTests
{
    [TestCase]
    public void VanillaWaterQualityAndShortCircuitJunkRolls()
    {
        AssertInt(FishingLoot.BaseWaterNeededToFish).IsEqual(300);
        AssertInt(FishingLoot.ApplyWaterQuality(80, 300, 300)).IsEqual(80);
        AssertInt(FishingLoot.ApplyWaterQuality(80, 600, 300)).IsEqual(80);
        AssertInt(FishingLoot.ApplyWaterQuality(80, 150, 300)).IsEqual(40);
        AssertInt(FishingLoot.ApplyWaterQuality(5, 100, 300)).IsEqual(1);
        AssertInt(FishingLoot.ApplyWaterQuality(0, 100, 300)).IsEqual(0);

        // rand.Next(50) > fishingLevel && rand.Next(50) > fishingLevel && water < needed
        int calls = 0;
        AssertBool(FishingLoot.RollJunk(10, 100, 300, _ => { calls++; return 10; })).IsFalse();
        AssertInt(calls).IsEqual(1); // first roll fails, short-circuit skips second
        calls = 0;
        AssertBool(FishingLoot.RollJunk(10, 100, 300, _ => { calls++; return 11; })).IsTrue();
        AssertInt(calls).IsEqual(2);
        calls = 0;
        int[] rolls = { 11, 10 };
        AssertBool(FishingLoot.RollJunk(10, 100, 300, _ => { calls++; return rolls[calls - 1]; })).IsFalse();
        AssertInt(calls).IsEqual(2); // second roll fails
        calls = 0;
        AssertBool(FishingLoot.RollJunk(10, 300, 300, _ => { calls++; return 11; })).IsFalse();
        AssertInt(calls).IsEqual(2); // water check false still consumes both passing rolls
        calls = 0;
        AssertBool(FishingLoot.RollJunk(49, 100, 300, _ => { calls++; return 49; })).IsFalse();
        AssertInt(calls).IsEqual(1);
    }

    [TestCase]
    public void VanillaMoonPhaseLuckAndHallowDesertFishingRules()
    {
        // Player.Fishing_GetPowerMultiplier moon phase factors at 10:00 midday (base 100 * 0.8).
        int[] expected = [88, 84, 80, 76, 72, 76, 80, 84];
        for (int phase = 0; phase < 8; phase++)
            AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, false, 0, phase))
                .OverrideFailureMessage($"Moon phase {phase} fishing level").IsEqual(expected[phase]);
        // Neutral default preserves prior callers; neutral moon phase index 2/6.
        AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, false)).IsEqual(80);
        AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, false, 15)).IsEqual(92);
        // Full moon + Blood Moon +1.1: 100 * 0.8 * 0.9 * 1.1 = 79.2 -> 79.
        AssertInt(FishingLoot.ComputeFishingLevel(50, 50, false, 600.0, true, 0, 4)).IsEqual(79);

        // Projectile.TryBuildFishingContext luck scaling and NextFloat consumption.
        int floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, 0f, () => { floats++; return 0f; })).IsEqual(80);
        AssertInt(floats).IsEqual(1); // vanilla else-if always draws one roll even at luck 0
        floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, 0.5f, () => { floats++; return floats == 1 ? 0.6f : 0f; })).IsEqual(80);
        AssertInt(floats).IsEqual(1);
        floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, 0.5f, () => { floats++; return floats == 1 ? 0.4f : 0f; })).IsEqual(88);
        AssertInt(floats).IsEqual(2);
        floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, 1f, () => { floats++; return floats == 1 ? 0.0f : 0.5f; })).IsEqual(100);
        floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, -0.5f, () => { floats++; return floats == 1 ? 0.6f : 0f; })).IsEqual(80);
        AssertInt(floats).IsEqual(1);
        floats = 0;
        AssertInt(FishingLoot.ApplyLuck(80, -0.5f, () => { floats++; return floats == 1 ? 0.4f : 0f; })).IsEqual(72);
        AssertInt(floats).IsEqual(2);

        // GameContentFishDropPopulator.HallowedDrops rolledHallowDesert rules
        // (RolledInfectedDesert && ZoneHallow) precede regular Hallow and Desert drops.
        static FishingCatchContext HallowDesert(bool legendary, bool uncommon, string? quest,
            bool infected, bool hallow = true, bool desert = true, bool hard = false) => new(
            HardMode: hard, InWater: true, InLava: false, InHoney: false, CanFishInLava: false,
            Crate: false, Common: false, Uncommon: uncommon, Rare: false, VeryRare: false,
            Legendary: legendary, BloodMoon: false, DidNotUseCombatBook: true, DownedBoss3: false,
            Water1000: false, RolledCorruption: false, RolledCrimson: false,
            RolledJungle: false, RolledSnow: false, RolledDesert: desert, ZoneHallow: hallow,
            ZoneSnow: false, ZoneDesert: desert, ZoneBeach: false, Ocean: false,
            ZoneDungeon: false, GlowingMushrooms: false, HeightLevel: 1, QuestFish: quest,
            Junk: false, Remix: false, RolledInfectedDesert: infected);
        static string? Catch(FishingCatchContext ctx, params int[] rolls)
        {
            int index = 0;
            return FishingLoot.SelectCatch(ctx, max => max <= 1 ? 0 : (index < rolls.Length ? rolls[index++] : 0));
        }
        // RareDrops consumes four rolls: FrogLeg 1/5, BalloonPufferfish 1/5, ZephyrFish 1/10, BombFish 1/5.
        AssertString(Catch(HallowDesert(true, false, null, infected: true), 4, 4, 9, 4))
            .OverrideFailureMessage("Hallow Desert legendary ThisIsCanonNow").IsEqual("ThisIsCanonNow");
        AssertString(Catch(HallowDesert(false, true, null, infected: true), 4, 4, 9, 4))
            .OverrideFailureMessage("Hallow Desert uncommon Oyster").IsEqual("Oyster");
        AssertString(Catch(HallowDesert(false, true, null, infected: false), 4, 4, 9, 4))
            .OverrideFailureMessage("Regular Hallow uncommon remains PrincessFish").IsEqual("PrincessFish");
        AssertString(Catch(HallowDesert(false, true, "ScarabFish", infected: true), 4, 4, 9, 4))
            .OverrideFailureMessage("Hallow Desert quest ScarabFish").IsEqual("ScarabFish");
        AssertString(Catch(HallowDesert(false, true, "ScorpioFish", infected: true), 4, 4, 9, 4))
            .OverrideFailureMessage("Hallow Desert quest ScorpioFish").IsEqual("ScorpioFish");
        AssertString(Catch(HallowDesert(false, false, null, infected: true), 4, 4, 9, 4, 0))
            .OverrideFailureMessage("Hallow Desert 1/3 RockLobster").IsEqual("RockLobster");
        AssertString(Catch(HallowDesert(false, false, null, infected: true), 4, 4, 9, 4, 1))
            .OverrideFailureMessage("Hallow Desert guaranteed Flounder").IsEqual("Flounder");
    }

    [TestCase]
    public void ChumBucketWaterBonusMatchesVanilla()
    {
        AssertInt(FishingLoot.ApplyChum(80, 0)).IsEqual(80);
        AssertInt(FishingLoot.ApplyChum(80, 1)).IsEqual(91);
        AssertInt(FishingLoot.ApplyChum(80, 2)).IsEqual(97);
        AssertInt(FishingLoot.ApplyChum(80, 3)).IsEqual(100);
        AssertInt(FishingLoot.ApplyChum(80, 4)).IsEqual(100);
    }
}
