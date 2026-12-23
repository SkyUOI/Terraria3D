using System;
using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SURFACE-CHEST-PRIMARY-SOURCES:
/// Vanilla WorldGen.AddBuriedChest surface chest primary pool (num15 = genRand.Next(11)):
/// Spear 280, Blowpipe 281, WoodenBoomerang 284, Aglet 285, ClimbingClaws 953,
/// Umbrella 946, CordageGuide 3068, WandofSparking 3069, Radar 3084,
/// PortableStool 4341, PoisonBarb 6165.
/// </summary>
[TestSuite]
public partial class SurfaceChestLootTests
{
    private static readonly string[] Pool =
    [
        "Spear", "Blowpipe", "WoodenBoomerang", "Aglet", "ClimbingClaws", "Umbrella",
        "CordageGuide", "WandofSparking", "Radar", "PortableStool", "PoisonBarb",
    ];

    [TestCase]
    public void SurfaceChestPrimaryHelperCoversVanillaPoolAndTargetSeeds()
    {
        for (int chest = 0; chest < 3; chest++)
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 128; seed++)
            {
                string pick = Main.SurfaceChestPrimaryForSeed(seed, chest);
                AssertBool(Array.IndexOf(Pool, pick) >= 0)
                    .OverrideFailureMessage($"surface chest {chest} seed {seed} unexpected {pick}").IsTrue();
                seen.Add(pick);
            }
            foreach (string item in Pool)
                AssertBool(seen.Contains(item))
                    .OverrideFailureMessage($"surface chest {chest} missing outcome {item} across seeds 0..127").IsTrue();
        }
        AssertString(Main.SurfaceChestPrimaryForSeed(8, 0))
            .OverrideFailureMessage("Seed 8 surface chest 0 should select Spear").IsEqual("Spear");
        AssertString(Main.SurfaceChestPrimaryForSeed(5, 0))
            .OverrideFailureMessage("Seed 5 surface chest 0 should select Blowpipe").IsEqual("Blowpipe");
        AssertString(Main.SurfaceChestPrimaryForSeed(0, 0))
            .OverrideFailureMessage("Seed 0 surface chest 0 should select Umbrella").IsEqual("Umbrella");
        AssertString(Main.SurfaceChestPrimaryForSeed(0, 3))
            .OverrideFailureMessage("Invalid surface chest index must be empty").IsEqual(string.Empty);
    }
}
