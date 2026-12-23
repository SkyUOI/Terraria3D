using System;
using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLD-DUNGEON-CHEST-LOOT-VANILLA-SOURCES:
/// Vanilla WorldGen.GetDungeonLootAndChestStyle rolls Muramasa, Cobalt Shield,
/// Aqua Scepter, Blue Moon, Magic Missile (ItemID 113), Valor, Golden Key and Handgun.
/// The shared dungeon wing helper must expose MagicMissile for selectable seeds and
/// keep every wing outcome inside its expected pool.
/// </summary>
[TestSuite]
public partial class DungeonChestLootTests
{
    private static readonly string[] Wing0 = ["Muramasa", "CobaltShield", "AquaScepter"];
    private static readonly string[] Wing1 = ["BlueMoon", "Handgun", "Valor"];
    private static readonly string[] Wing2 = ["CobaltShield", "AquaScepter", "Muramasa", "MagicMissile"];

    private static void AssertWingOutcomes(int wing, string[] allowed)
    {
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 64; seed++)
        {
            string pick = Main.DungeonChestPrimaryForSeed(seed, wing);
            AssertBool(Array.IndexOf(allowed, pick) >= 0)
                .OverrideFailureMessage($"wing {wing} seed {seed} picked unexpected {pick}").IsTrue();
            seen.Add(pick);
        }
        foreach (string item in allowed)
            AssertBool(seen.Contains(item))
                .OverrideFailureMessage($"wing {wing} never produced {item} across seeds 0..63").IsTrue();
    }

    [TestCase]
    public void DungeonWingsCoverVanillaPoolsIncludingMagicMissile()
    {
        AssertWingOutcomes(0, Wing0);
        AssertWingOutcomes(1, Wing1);
        AssertWingOutcomes(2, Wing2);
        AssertString(Main.DungeonChestPrimaryForSeed(7, 2))
            .OverrideFailureMessage("Seed 7 wing 2 should select MagicMissile").IsEqual("MagicMissile");
        AssertString(Main.DungeonChestPrimaryForSeed(4, 2))
            .OverrideFailureMessage("Seed 4 wing 2 should select AquaScepter").IsEqual("AquaScepter");
        AssertString(Main.DungeonChestPrimaryForSeed(8, 2))
            .OverrideFailureMessage("Seed 8 wing 2 should select Muramasa").IsEqual("Muramasa");
    }
}
