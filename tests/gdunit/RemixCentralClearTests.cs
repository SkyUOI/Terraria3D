using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-REMIX-CENTRAL-UNDERWORLD-CLEAR: verifies the vanilla FinishRemixWorld
/// central Underworld clearing rectangle and the generated-cell pass
/// (TileID 58 Hellstone -> Ash, Obsidian/CrispyHoneyBlock/ShimmerBlock killed).
/// </summary>
[TestSuite]
public partial class RemixCentralClearTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void RemixCentralClearRegionAndCellConversionsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        Terraria3D.BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        BiomeDetector.WorldEvil = "Corruption";
        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: true);
        AssertBool(WorldPlan.RemixTerrainActive).OverrideFailureMessage("Remix flags active").IsTrue();

        int floorY = WorldFeatures.RemixSpawnFloorY;
        int surface0 = BiomeDetector.GetSurfaceHeight(0, 0);
        AssertInt(floorY).IsEqual(-406);
        AssertInt(surface0).IsEqual(50);

        // Vanilla loop x range (38%..62% of 4200 tiles + 15 right skirt) maps to -43..44;
        // depth band covers Underworld (depth >= 395) down to spawnFloorY-18.
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(-43, floorY - 5, 0)).IsTrue();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(44, floorY - 5, 0)).IsTrue();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(-44, floorY - 5, 0)).IsFalse();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(45, floorY - 5, 0)).IsFalse();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, floorY - 18, 0)).IsTrue();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, floorY - 19, 0)).IsFalse();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, surface0 - 395, 0)).IsTrue();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, surface0 - 394, 0)).IsFalse();
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, floorY - 5, 999)).IsTrue();

        ushort hellstone = (ushort)Blocks.Model("HellstoneOre");
        ushort ash = (ushort)Blocks.Model("AshBlock");
        ushort obsidian = (ushort)Blocks.Model("Obsidian");
        ushort crispy = (ushort)Blocks.Model("CrispyHoneyBlock");
        ushort shimmer = (ushort)Blocks.Model("ShimmerBlock");
        ushort stone = (ushort)Blocks.Model("Stone");
        AssertInt(hellstone).IsNotEqual(0);
        AssertInt(ash).IsNotEqual(0);
        AssertInt(obsidian).IsNotEqual(0);
        AssertInt(crispy).IsNotEqual(0);
        AssertInt(shimmer).IsNotEqual(0);

        var origin = new Vector3I(-46, floorY - 20, 0);
        var size = new Vector3I(93, 84, 1);
        var data = new ushort[size.X * size.Y];
        int Index(int x, int y) => (x - origin.X) * size.Y + (y - origin.Y);
        void Put(int x, int y, ushort model) => data[Index(x, y)] = model;
        foreach (int x in new[] { -43, 0, 44 })
        {
            Put(x, floorY - 18, hellstone);
            Put(x, floorY - 5, obsidian);
            Put(x, floorY, crispy);
            Put(x, floorY + 5, shimmer);
            Put(x, floorY + 10, stone);
        }
        // Outside every boundary: x -44/45, y below bottom, y above Underworld depth.
        Put(-44, floorY - 5, hellstone);
        Put(45, floorY - 5, hellstone);
        Put(0, floorY - 19, hellstone);
        Put(0, surface0 - 394, hellstone);

        WorldFeatures.ApplyRemixCentralUnderworldClear(data, origin, size);
        foreach (int x in new[] { -43, 0, 44 })
        {
            AssertInt(data[Index(x, floorY - 18)]).OverrideFailureMessage("Hellstone -> Ash").IsEqual(ash);
            AssertInt(data[Index(x, floorY - 5)]).OverrideFailureMessage("Obsidian killed").IsEqual(0);
            AssertInt(data[Index(x, floorY)]).OverrideFailureMessage("CrispyHoneyBlock killed").IsEqual(0);
            AssertInt(data[Index(x, floorY + 5)]).OverrideFailureMessage("ShimmerBlock killed").IsEqual(0);
            AssertInt(data[Index(x, floorY + 10)]).OverrideFailureMessage("Stone untouched").IsEqual(stone);
        }
        AssertInt(data[Index(-44, floorY - 5)]).OverrideFailureMessage("Outside left x untouched").IsEqual(hellstone);
        AssertInt(data[Index(45, floorY - 5)]).OverrideFailureMessage("Outside right x untouched").IsEqual(hellstone);
        AssertInt(data[Index(0, floorY - 19)]).OverrideFailureMessage("Below clearing bottom untouched").IsEqual(hellstone);
        AssertInt(data[Index(0, surface0 - 394)]).OverrideFailureMessage("Above Underworld depth untouched").IsEqual(hellstone);

        // Non-Remix worlds must not run the clearing pass even on matching coordinates.
        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: false);
        AssertBool(WorldFeatures.IsInRemixCentralClearedCell(0, floorY - 5, 0)).IsFalse();
        Put(0, floorY - 5, hellstone);
        WorldFeatures.ApplyRemixCentralUnderworldClear(data, origin, size);
        AssertInt(data[Index(0, floorY - 5)]).OverrideFailureMessage("Normal world keeps Hellstone").IsEqual(hellstone);

        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: false);
        WorldFeatures.Seed(2026);
    }
}
