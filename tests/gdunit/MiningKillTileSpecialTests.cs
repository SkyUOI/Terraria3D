using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-KILLTILE-SPECIAL-SIDE-EFFECTS: pure WorldGen.KillTile rule audit for
/// tile 51 cobweb/wall 62, tile 225 hive, tile 58/230 lava and tile 57 For the Worthy Ash.
/// </summary>
[TestSuite]
public partial class MiningKillTileSpecialTests
{
    [TestCase]
    public void CobwebWall62SuppressionAndLavaRulesMatchVanilla()
    {
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(false, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(false, 1)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(true, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(true, 1)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(true, 2)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldSuppressCobwebItem(true, 3)).IsTrue();
        AssertString(MiningKillTileRules.SpiderWallId).IsEqual("SpiderWallUnsafe");
        AssertString(MiningKillTileRules.CobwebBlockId).IsEqual("CobwebBlock");

        AssertBool(MiningKillTileRules.ShouldFillLavaOnHellstoneBreak(true)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldFillLavaOnHellstoneBreak(false)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldFillLavaOnCrispyHoneyBreak(true, 0)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldFillLavaOnCrispyHoneyBreak(true, 1)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldFillLavaOnCrispyHoneyBreak(false, 0)).IsFalse();
        AssertInt(MiningKillTileRules.LavaFillLevel).IsEqual(4);
        AssertInt(MiningKillTileRules.HoneyFillLevel).IsEqual(8);
    }

    [TestCase]
    public void HiveHoneyBeesAshCascadeAndLogicLampRulesMatchVanilla()
    {
        AssertBool(MiningKillTileRules.ShouldHiveConvertToHoney(0)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldHiveConvertToHoney(1)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldHiveConvertToHoney(2)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldHiveSpawnBees(0)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldHiveSpawnBees(1)).IsFalse();
        AssertInt(MiningKillTileRules.HiveBeeCount(0)).IsEqual(2);
        AssertInt(MiningKillTileRules.HiveBeeCount(1)).IsEqual(1);
        AssertInt(MiningKillTileRules.HiveBeeCount(2)).IsEqual(1);
        AssertString(MiningKillTileRules.HiveBeeType(0)).IsEqual("Bee");
        AssertString(MiningKillTileRules.HiveBeeType(1)).IsEqual("BeeSmall");

        AssertBool(MiningKillTileRules.ShouldAshCascade(true, true, false, 0)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldAshCascade(true, true, false, 1)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldAshCascade(true, true, true, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldAshCascade(true, false, false, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldAshCascade(false, true, false, 0)).IsFalse();

        foreach (string lamp in new[] { "LogicGateLamp_Off", "LogicGateLamp_On", "LogicGateLamp_Faulty" })
            AssertBool(MiningKillTileRules.IsLogicGateLampType(lamp)).OverrideFailureMessage(lamp).IsTrue();
        foreach (string other in new[] { "LogicGate_AND", "Lamp", "Switch", "", null })
            AssertBool(MiningKillTileRules.IsLogicGateLampType(other))
                .OverrideFailureMessage($"unexpected logic lamp '{other ?? "null"}'").IsFalse();
    }

    [TestCase]
    public void RemixIceWaterRefillRulesMatchVanilla()
    {
        foreach (string id in new[]
                 {
                     "Snow", "SlushBlock", "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock",
                 })
            AssertBool(MiningKillTileRules.IsRemixIceWaterBlock(id)).OverrideFailureMessage(id).IsTrue();
        foreach (string other in new[] { "Sand", "Stone", "Dirt", "SnowBrick", "IceBrick", "", null })
            AssertBool(MiningKillTileRules.IsRemixIceWaterBlock(other)).IsFalse();

        AssertBool(MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(true, true, false, 0)).IsTrue();
        AssertBool(MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(true, true, false, 1)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(false, true, false, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(true, false, false, 0)).IsFalse();
        AssertBool(MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(true, true, true, 0)).IsFalse();
        AssertInt(MiningKillTileRules.RemixIceWaterFillLevel).IsEqual(2);
    }
}
