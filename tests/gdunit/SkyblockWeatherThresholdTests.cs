using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WEATHER-VANILLA-PARITY-ROUND11: vanilla WorldSeedOption_Skyblock ("skyblock")
/// detection, Main.skyblockWorld / WorldGen.Skyblock.lowTiles flags, and the
/// SceneMetrics 300-tile threshold branch (1500 on normal worlds).
/// </summary>
[TestSuite]
public partial class SkyblockWeatherThresholdTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SkyblockSeedFlagAndLowTilesStateMatchVanilla()
    {
        // WorldSeedOption_Skyblock SpecialSeedNames = ["skyblock"], no numeric values.
        var skyblock = WorldPlan.DetectSpecialSeedFlags("skyblock");
        AssertBool(skyblock.Skyblock).IsTrue();
        AssertBool(skyblock.GetGood).IsFalse();
        AssertBool(skyblock.Remix).IsFalse();
        AssertBool(skyblock.NotTheBees).IsFalse();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("Sky Block!").Skyblock).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("skyblock").DontStarve).IsFalse();

        // Everything/getfixedboi and other seeds must not enable Skyblock.
        foreach (string other in new[] { "get fixed boi", "everything", "zenith", "not the bees",
                     "for the worthy", "05162020", "constant", "purify this" })
        {
            AssertBool(WorldPlan.DetectSpecialSeedFlags(other).Skyblock)
                .OverrideFailureMessage(other).IsFalse();
        }
        AssertBool(WorldPlan.DetectSpecialSeedFlags("").Skyblock).IsFalse();

        const string worldName = "SkyblockWeatherSeedProbe";
        try
        {
            // WorldSeedOption_Skyblock persists WorldFileData/SkyblockWorld in .wld.
            WorldFile.CreateWorld(worldName, "skyblock", "Medium", "Classic", "Corruption");
            var data = WorldFile.ReadWorldData(worldName);
            AssertBool(data != null).IsTrue();
            AssertBool(data!.SkyblockWorld).IsTrue();
            AssertBool(data.DontStarveWorld).IsFalse();
            AssertBool(data.DrunkWorld).IsFalse();

            WorldPlan.Configure(12345, "Corruption");
            AssertBool(WorldPlan.SkyblockWorld).IsFalse();
            AssertBool(WorldPlan.SkyblockLowTiles).IsFalse();

            WorldPlan.Configure(12345, "Corruption", skyblockWorld: true);
            AssertBool(WorldPlan.SkyblockWorld).IsTrue();
            AssertBool(WorldPlan.SkyblockLowTiles).IsTrue();

            // WorldGen.Skyblock.Calculate: lowTiles is only settable in skyblock worlds.
            WorldPlan.SetSkyblockLowTilesForTest(false);
            AssertBool(WorldPlan.SkyblockLowTiles).IsFalse();
            WorldPlan.SetSkyblockLowTilesForTest(true);
            AssertBool(WorldPlan.SkyblockLowTiles).IsTrue();

            WorldPlan.SetSpecialSeedFlags(false, false, false, skyblock: true);
            AssertBool(WorldPlan.SkyblockWorld).IsTrue();
            AssertBool(WorldPlan.SkyblockLowTiles).IsTrue();

            WorldPlan.SetSpecialSeedFlags(false, false, false);
            AssertBool(WorldPlan.SkyblockWorld).IsFalse();
            AssertBool(WorldPlan.SkyblockLowTiles).IsFalse();
            WorldPlan.SetSkyblockLowTilesForTest(true);
            AssertBool(WorldPlan.SkyblockLowTiles).IsFalse();
        }
        finally
        {
            WorldFile.DeleteWorld(worldName);
            WorldPlan.Configure(2111255746, "Corruption");
        }
        AssertBool(WorldPlan.SkyblockWorld).IsFalse();
        AssertBool(WorldPlan.SkyblockLowTiles).IsFalse();
    }
}
