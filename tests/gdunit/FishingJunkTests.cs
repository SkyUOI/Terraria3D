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
}
