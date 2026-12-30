using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Pure-logic unit tests for WORLDGEN-VANILLA-DUNGEON-ENTRANCES-3D:
/// verifies vanilla 1.4.6.2 Legacy / Dome / Tower entrance selection probabilities,
/// brick/glass/door/lantern style pairings, Skeletron &amp; Moon Lord mosaic wall layouts,
/// Wrought Iron Fence railings, Campfire braziers, Old Man spawn coordinates,
/// Drunk buried mode, and Remix color rules.
/// </summary>
[TestSuite]
public partial class DungeonEntranceTests
{
    [TestCase]
    public void VanillaEntranceRollProducesLegacyDomeAndTowerDistribution()
    {
        WorldPlan.Configure(2026, "Corruption", false, false, false);
        DungeonEntranceBuilder.ResetTestOverrides();
        try
        {
            int legacy = 0, dome = 0, tower = 0;
            int blue = 0, green = 0, pink = 0;
            int regular = 0, skeletron = 0, moonLord = 0;
            int domeWithTrees = 0;

            const int samples = 900;
            for (int seed = 1; seed <= samples; seed++)
            {
                var spec = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, seed);
                switch (spec.Style)
                {
                    case DungeonEntranceStyle.Legacy: legacy++; break;
                    case DungeonEntranceStyle.Dome:
                        dome++;
                        if (spec.DomeHasPillarTrees) domeWithTrees++;
                        break;
                    case DungeonEntranceStyle.Tower: tower++; break;
                }
                switch (spec.Color)
                {
                    case DungeonColorPalette.Blue: blue++; break;
                    case DungeonColorPalette.Green: green++; break;
                    case DungeonColorPalette.Pink: pink++; break;
                }
                switch (spec.WindowStyle)
                {
                    case DungeonWindowStyle.RegularWindows: regular++; break;
                    case DungeonWindowStyle.SkeletronMosaic: skeletron++; break;
                    case DungeonWindowStyle.MoonLordMosaic: moonLord++; break;
                }
            }

            // Vanilla DungeonCrawler.cs:179-185: Legacy 4/9 (~400), Dome 2/9 (~200), Tower 3/9 (~300).
            AssertInt(legacy).IsBetween(310, 490);
            AssertInt(dome).IsBetween(130, 270);
            AssertInt(tower).IsBetween(220, 380);
            // Colors and window types spread across all 3 vanilla options.
            AssertInt(blue).IsGreater(200);
            AssertInt(green).IsGreater(200);
            AssertInt(pink).IsGreater(200);
            AssertInt(regular).IsGreater(200);
            AssertInt(skeletron).IsGreater(200);
            AssertInt(moonLord).IsGreater(200);
            // Vanilla DomeDungeonEntrance.cs:53: 3/4 have overgrown pillar trees.
            AssertInt(domeWithTrees).IsGreater(dome / 2);
        }
        finally
        {
            DungeonEntranceBuilder.ResetTestOverrides();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RemixAndDrunkFollowVanillaColorAndBuriedInvariants()
    {
        try
        {
            WorldPlan.Configure(5162020, "Corruption", drunkWorld: true);
            var drunkSpec = DungeonEntranceBuilder.Resolve(118, -26, 32, 60, 5162020);
            AssertBool(drunkSpec.IsDrunkBuried).IsTrue();
            AssertInt((int)drunkSpec.Style).IsEqual((int)DungeonEntranceStyle.Legacy);
            AssertInt((int)drunkSpec.Color).IsEqual((int)DungeonColorPalette.Blue);
            var drunkOldMan = DungeonEntranceBuilder.GetOldManSpawnVoxel(drunkSpec);
            AssertInt(Math.Abs(drunkOldMan.X - 118)).IsEqual(3);
            AssertInt(drunkOldMan.Y).IsEqual(33);
            AssertInt(drunkOldMan.Z).IsEqual(-29);
            var (_, drunkSize) = DungeonEntranceBuilder.GetPaintRegion(drunkSpec);
            AssertBool(drunkSize == new Vector3I(33, 83, 33)).IsTrue();

            // Vanilla DungeonCrawler.cs:52-53: Remix forces Corruption -> Blue, Crimson -> Pink.
            WorldPlan.Configure(2026, "Corruption", remixWorld: true);
            var remixCorrupt = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, 999);
            AssertInt((int)remixCorrupt.Color).IsEqual((int)DungeonColorPalette.Blue);

            WorldPlan.Configure(2026, "Crimson", remixWorld: true);
            var remixCrimson = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, 999);
            AssertInt((int)remixCrimson.Color).IsEqual((int)DungeonColorPalette.Pink);
        }
        finally
        {
            DungeonEntranceBuilder.ResetTestOverrides();
            WorldPlan.Configure(2026, "Corruption");
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AllThreeEntrancesEmitValidVanillaWallGlassFencesDoorsAndLighting()
    {
        WorldPlan.Configure(2026, "Corruption");
        try
        {
            // 1. Legacy Blue entrance: stained glass lancets, BlueDungeonDoor, WaterCandles, lanterns, Old Man on porch.
            DungeonEntranceBuilder.EntranceStyleOverrideForTest = (int)DungeonEntranceStyle.Legacy;
            DungeonEntranceBuilder.ColorOverrideForTest = (int)DungeonColorPalette.Blue;
            DungeonEntranceBuilder.WindowStyleOverrideForTest = (int)DungeonWindowStyle.RegularWindows;
            var legacy = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, 2026);
            var walls = new List<DungeonEntranceWall>();
            var props = new List<DungeonEntranceProp>();
            var torches = new List<Vector3I>();
            DungeonEntranceBuilder.CollectEntranceDetails(legacy, walls, props, torches);

            AssertInt(walls.Count(w => w.WallId == "GreenStainedGlass")).IsGreater(30);
            AssertBool(props.Any(p => p.IsDoor && p.ItemId == "BlueDungeonDoor")).IsTrue();
            AssertBool(props.Any(p => p.ItemId == "WaterCandle")).IsTrue();
            AssertBool(torches.Count >= 4).IsTrue();
            var legacyOldMan = DungeonEntranceBuilder.GetOldManSpawnVoxel(legacy);
            AssertInt(Math.Abs(legacyOldMan.X - 118)).IsEqual(25);
            AssertInt(legacyOldMan.Y).IsEqual(61);

            // 2. Tower Green entrance with Skeletron Mosaic: 6 Campfires, WroughtIronFence, YellowStainedGlass skull!
            DungeonEntranceBuilder.EntranceStyleOverrideForTest = (int)DungeonEntranceStyle.Tower;
            DungeonEntranceBuilder.ColorOverrideForTest = (int)DungeonColorPalette.Green;
            DungeonEntranceBuilder.WindowStyleOverrideForTest = (int)DungeonWindowStyle.SkeletronMosaic;
            var tower = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, 2026);
            walls.Clear(); props.Clear(); torches.Clear();
            DungeonEntranceBuilder.CollectEntranceDetails(tower, walls, props, torches);

            AssertInt(props.Count(p => p.ItemId == "Campfire")).IsEqual(6);
            AssertBool(props.Any(p => p.IsDoor && p.ItemId == "GreenDungeonDoor")).IsTrue();
            AssertInt(walls.Count(w => w.WallId == "WroughtIronFence")).IsGreater(80);
            AssertInt(walls.Count(w => w.WallId == "YellowStainedGlass")).IsGreater(100);
            AssertInt(walls.Count(w => w.WallId == "RedStainedGlass")).IsGreater(40);
            AssertBool(DungeonEntranceBuilder.GetOldManSpawnVoxel(tower) == new Vector3I(118, 61, -26)).IsTrue();

            // 3. Dome Pink entrance with Moon Lord Mosaic: GreenStainedGlass 5-eye pattern, PinkDungeonDoor.
            DungeonEntranceBuilder.EntranceStyleOverrideForTest = (int)DungeonEntranceStyle.Dome;
            DungeonEntranceBuilder.ColorOverrideForTest = (int)DungeonColorPalette.Pink;
            DungeonEntranceBuilder.WindowStyleOverrideForTest = (int)DungeonWindowStyle.MoonLordMosaic;
            var dome = DungeonEntranceBuilder.Resolve(118, -26, 60, 60, 2026);
            walls.Clear(); props.Clear(); torches.Clear();
            DungeonEntranceBuilder.CollectEntranceDetails(dome, walls, props, torches);

            AssertInt(walls.Count(w => w.WallId == "GreenStainedGlass")).IsGreater(20);
            AssertBool(props.Any(p => p.IsDoor && p.ItemId == "PinkDungeonDoor")).IsTrue();
            AssertBool(DungeonEntranceBuilder.GetOldManSpawnVoxel(dome) == new Vector3I(118, 61, -26)).IsTrue();

            // Every emitted WallId must be a valid registered WallCatalog entry.
            foreach (var w in walls)
                AssertBool(WallCatalog.IsKnownWall(w.WallId)).OverrideFailureMessage($"Unknown wall {w.WallId}").IsTrue();
        }
        finally
        {
            DungeonEntranceBuilder.ResetTestOverrides();
        }
    }
}
