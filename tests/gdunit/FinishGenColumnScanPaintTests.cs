using System.Collections.Generic;
using GdUnit4;
using Terraria3D;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-FINISHGEN-COLUMN-SCAN-PAINT-AND-DRUNK-TEMPLE-COLOR: verifies vanilla
/// 1.4.5.8 WorldGen.FinishDrunkGen / FinishGetGoodWorld dungeon paint color selection.
/// FinishDrunkGen scans every x column; FinishGetGoodWorld stops after the first x
/// column containing dungeon bricks. Pink -> 13..14 or (1/2) 23..24, Green -> 15..18,
/// Blue -> 19..22. Compressed 3D order is x ascending, Y descending (top-to-bottom),
/// z ascending using a UnifiedRandom-compatible Knuth subtractive generator.
/// </summary>
[TestSuite]
public partial class FinishGenColumnScanPaintTests
{
    private const uint DrunkSalt = 0xD0F1u;
    private const uint GetGoodSalt = 0x600Du;

    [TestCase]
    public void FinishDungeonPaintRngMatchesVanillaUnifiedRandom()
    {
        (int Seed, int[] Expected)[] vectors =
        [
            (12345, [13, 13, 22, 19, 22]),
            (0, [21, 22, 22, 19, 15]),
            (2026, [14, 16, 24, 24, 23]),
            (5162020, [20, 20, 22, 15, 20]),
        ];
        foreach (var (seed, expected) in vectors)
        {
            var rng = new WorldPlan.FinishDungeonPaintRng(seed);
            for (int i = 0; i < expected.Length; i++)
                AssertInt(rng.NextRange(13, 24))
                    .OverrideFailureMessage($"seed {seed} draw {i}")
                    .IsEqual(expected[i]);
        }
    }

    [TestCase]
    public void FinishDungeonPaintScanOrderRangesAndEarlyStopMatchVanilla()
    {
        var samples = new List<WorldPlan.DungeonPaintSample>
        {
            new(20, 5, 2, "PinkDungeonBrick"),
            new(10, 10, 1, "BlueDungeonBrick"),
            new(20, 8, 1, "GreenDungeonBrick"),
            new(10, 20, 1, "BlueDungeonBrick"),
            new(20, 5, 1, "GreenDungeonBrick"),
            new(10, 15, 1, "BlueDungeonBrick"),
            new(0, 30, 0, "CrackedBlueBrick"),
            new(30, 30, 0, "NotABrick"),
        };
        var reversed = new List<WorldPlan.DungeonPaintSample>(samples);
        reversed.Reverse();

        // Seed 2026 + Drunk salt: reference sequence drawn in compressed 3D order
        // (x=10 blue y=20/15/10, then x=20 green y=8, green y=5 z=1, pink y=5 z=2).
        int seed = 2026;
        var drunkRng = new WorldPlan.FinishDungeonPaintRng(unchecked((int)WorldPlan.HashSeed(seed, DrunkSalt)));
        drunkRng.NextRange(13, 24); // initial color before scanning
        for (int i = 0; i < 3; i++) drunkRng.NextRange(19, 22);
        drunkRng.NextRange(15, 18); // x=20 y=8 green
        drunkRng.NextRange(15, 18); // x=20 y=5 z=1 green
        int expectedDrunk = drunkRng.NextRange(13, 14);
        if (drunkRng.NextRange(0, 1) == 0)
            expectedDrunk = drunkRng.NextRange(23, 24);
        var drunk = WorldPlan.ComputeFinishDungeonPaintColor(
            samples, WorldPlan.FinishDungeonPaintMode.Drunk, seed, DrunkSalt);
        var drunkReversed = WorldPlan.ComputeFinishDungeonPaintColor(
            reversed, WorldPlan.FinishDungeonPaintMode.Drunk, seed, DrunkSalt);
        AssertInt(drunk.Color).OverrideFailureMessage("Drunk final pink range color").IsEqual(expectedDrunk);
        AssertString(drunk.FinalStyle).IsEqual("PinkDungeonBrick");
        AssertInt(drunk.ScannedBricks).OverrideFailureMessage("Drunk must scan all columns").IsEqual(6);
        AssertInt(drunkReversed.Color).OverrideFailureMessage("Input order must not affect scan").IsEqual(drunk.Color);
        AssertString(drunkReversed.FinalStyle).IsEqual(drunk.FinalStyle);
        AssertInt(drunkReversed.ScannedBricks).IsEqual(drunk.ScannedBricks);

        // GetGood stops after the first x column (x=10) that contains dungeon bricks,
        // even though x=20 has more bricks and cracked bricks exist outside that column.
        var goodRng = new WorldPlan.FinishDungeonPaintRng(unchecked((int)WorldPlan.HashSeed(seed, GetGoodSalt)));
        goodRng.NextRange(13, 24);
        int expectedGood = 0;
        for (int i = 0; i < 3; i++) expectedGood = goodRng.NextRange(19, 22);
        var good = WorldPlan.ComputeFinishDungeonPaintColor(
            samples, WorldPlan.FinishDungeonPaintMode.GetGood, seed, GetGoodSalt);
        var goodReversed = WorldPlan.ComputeFinishDungeonPaintColor(
            reversed, WorldPlan.FinishDungeonPaintMode.GetGood, seed, GetGoodSalt);
        AssertInt(good.Color).OverrideFailureMessage("GetGood first-column blue range color").IsEqual(expectedGood);
        AssertBool(good.Color is >= 19 and <= 22).OverrideFailureMessage("Blue column must end in 19..22").IsTrue();
        AssertString(good.FinalStyle).IsEqual("BlueDungeonBrick");
        AssertInt(good.ScannedBricks).OverrideFailureMessage("GetGood must stop after first dungeon column").IsEqual(3);
        AssertInt(goodReversed.ScannedBricks).IsEqual(good.ScannedBricks);
        AssertInt(goodReversed.Color).IsEqual(good.Color);

        // Cracked bricks alone never trigger a scan or style re-roll (TileID 481..483 are
        // in TileID.Sets.CrackedBricks, not Main.tileDungeon).
        var crackedOnly = new List<WorldPlan.DungeonPaintSample>
        {
            new(0, 0, 0, "CrackedBlueBrick"),
            new(1, 0, 0, "CrackedGreenBrick"),
            new(2, 0, 0, "CrackedPinkBrick"),
        };
        var none = WorldPlan.ComputeFinishDungeonPaintColor(
            crackedOnly, WorldPlan.FinishDungeonPaintMode.GetGood, seed, GetGoodSalt);
        AssertInt(none.ScannedBricks).IsEqual(0);
        AssertString(none.FinalStyle).IsEqual(string.Empty);
        AssertBool(none.Color is >= 13 and <= 24).IsTrue();

        // Style ranges hold across seeds, and GetGood/Cracked ordering never leaks a
        // later column into the final color.
        for (int s = 0; s < 80; s++)
        {
            var pink = WorldPlan.ComputeFinishDungeonPaintColor(
                [new(1, 1, 1, "PinkDungeonBrick")], WorldPlan.FinishDungeonPaintMode.Drunk, s, DrunkSalt);
            AssertBool(pink.Color is 13 or 14 or 23 or 24).OverrideFailureMessage($"seed {s} pink {pink.Color}").IsTrue();
            var green = WorldPlan.ComputeFinishDungeonPaintColor(
                [new(1, 1, 1, "GreenDungeonBrick")], WorldPlan.FinishDungeonPaintMode.Drunk, s, DrunkSalt);
            AssertBool(green.Color is >= 15 and <= 18).OverrideFailureMessage($"seed {s} green {green.Color}").IsTrue();
            var blue = WorldPlan.ComputeFinishDungeonPaintColor(
                [new(1, 1, 1, "BlueDungeonBrick")], WorldPlan.FinishDungeonPaintMode.GetGood, s, GetGoodSalt);
            AssertBool(blue.Color is >= 19 and <= 22).OverrideFailureMessage($"seed {s} blue {blue.Color}").IsTrue();
            var twoColumns = WorldPlan.ComputeFinishDungeonPaintColor(
                [new(2, 1, 1, "GreenDungeonBrick"), new(1, 1, 1, "BlueDungeonBrick")],
                WorldPlan.FinishDungeonPaintMode.GetGood, s, GetGoodSalt);
            AssertString(twoColumns.FinalStyle).IsEqual("BlueDungeonBrick");
            AssertInt(twoColumns.ScannedBricks).IsEqual(1);
            var empty = WorldPlan.ComputeFinishDungeonPaintColor(
                [], WorldPlan.FinishDungeonPaintMode.GetGood, s, GetGoodSalt);
            AssertBool(empty.Color is >= 13 and <= 24).IsTrue();
            AssertInt(empty.ScannedBricks).IsEqual(0);
        }
    }
}
