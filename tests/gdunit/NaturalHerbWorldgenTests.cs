using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// TASK-0027 synthetic regression for natural alchemy herb worldgen:
/// PlaceNaturalHerbs maps the exact PlaceSuitableHerbHere soil blocks to all 7 styles,
/// hashes deterministic Immature/Mature/Blooming stages, skips occupied/ocean cells,
/// and ignores unsupported ground.
/// </summary>
[TestSuite]
public partial class NaturalHerbWorldgenTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void NaturalHerbPlacementCoversStylesStagesSupportsAndExclusions()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);
        WorldFeatures.Seed(2026);

        const int styleWidth = 24;
        const int sx = styleWidth * 7;
        const int sy = 4;
        const int sz = 16;
        var origin = new Vector3I(0, 40, 0);
        var size = new Vector3I(sx, sy, sz);
        string[] supports =
        [
            "Grass", "JungleGrass", "Dirt", "Ebonstone", "Sand", "AshBlock", "Snow",
        ];
        var data = new ushort[sx * sy * sz];
        for (int style = 0; style < 7; style++)
            for (int dx = 0; dx < styleWidth; dx++)
                for (int z = 0; z < sz; z++)
                {
                    int x = style * styleWidth + dx;
                    data[(z * sx + x) * sy] = (ushort)Blocks.Model(supports[style]);
                }

        WorldFeatures.PlaceNaturalHerbs(data, origin, size);

        int[] styleCounts = new int[7];
        bool[] stageSeen = new bool[3];
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
                for (int y = 1; y < sy; y++)
                {
                    ushort model = data[(z * sx + x) * sy + y];
                    if (model == 0) continue;
                    AssertBool(Blocks.TryGetHerbVariant(model, out int style, out int stage))
                        .OverrideFailureMessage($"cell ({x},{y},{z}) is not an alchemy herb").IsTrue();
                    AssertInt(style).OverrideFailureMessage(
                        $"style at x={x} must come from support column {x / styleWidth}").IsEqual(x / styleWidth);
                    AssertInt(stage).IsBetween(0, 2);
                    string id = Blocks.Id(model);
                    AssertInt(Blocks.TileId(id)).IsEqual(82 + stage);
                    AssertString(id).IsEqual(HerbRules.BlockIdFor(style, stage));
                    AssertInt(data[(z * sx + x) * sy + y - 1]).OverrideFailureMessage(
                        $"herb at ({x},{y},{z}) must be placed directly on its support").IsEqual(
                            Blocks.Model(supports[style]));
                    styleCounts[style]++;
                    stageSeen[stage] = true;
                }
        for (int style = 0; style < 7; style++)
            AssertInt(styleCounts[style]).OverrideFailureMessage(
                $"expected natural {supports[style]} herb style {style}").IsGreater(0);
        AssertInt(styleCounts[0] + styleCounts[1] + styleCounts[2] + styleCounts[3] +
                  styleCounts[4] + styleCounts[5] + styleCounts[6]).IsGreater(40);
        for (int stage = 0; stage < 3; stage++)
            AssertBool(stageSeen[stage]).OverrideFailureMessage(
                $"expected all 82/83/84 stages in synthetic sample (stage {stage})").IsTrue();

        // Occupied cell above support (solid cover) must not receive an herb.
        var covered = new ushort[sx * sy * sz];
        for (int style = 0; style < 7; style++)
            for (int dx = 0; dx < styleWidth; dx++)
                for (int z = 0; z < sz; z++)
                {
                    int x = style * styleWidth + dx;
                    covered[(z * sx + x) * sy] = (ushort)Blocks.Model(supports[style]);
                    covered[(z * sx + x) * sy + 2] = (ushort)Blocks.Model("Stone");
                }
        WorldFeatures.PlaceNaturalHerbs(covered, origin, size);
        for (int i = 0; i < covered.Length; i++)
            if (i % sy == 1)
                AssertInt(covered[i]).OverrideFailureMessage("covered air cell must stay empty").IsEqual(0);

        // Unsupported Stone ground and submerged ocean Sand must not spawn herbs.
        var stone = new ushort[sx * sy * sz];
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
                stone[(z * sx + x) * sy] = (ushort)Blocks.Model("Stone");
        WorldFeatures.PlaceNaturalHerbs(stone, origin, size);
        foreach (ushort model in stone)
            AssertInt(model == Blocks.Model("Stone") ? 0 : model).IsEqual(0);

        const int ox = WorldPlan.OceanWaterStartX;
        var oceanSize = new Vector3I(24, sy, sz);
        var ocean = new ushort[oceanSize.X * sy * sz];
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < oceanSize.X; x++)
                ocean[(z * oceanSize.X + x) * sy] = (ushort)Blocks.Model("Sand");
        WorldFeatures.PlaceNaturalHerbs(ocean, new Vector3I(ox, 40, 0), oceanSize);
        for (int i = 0; i < ocean.Length; i++)
            if (i % sy > 0)
                AssertInt(ocean[i]).OverrideFailureMessage("submerged ocean sand must not spawn herbs").IsEqual(0);
    }
}
