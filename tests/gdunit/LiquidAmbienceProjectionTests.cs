using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// AUDIO-WATERFALL-SCREEN-SPACE-PROJECTION:
/// Vanilla WaterfallManager.DrawWaterfall and Main.oldDrawWater measure each
/// liquid tile by screen-space distance to the viewport center:
/// factor = 1 - sqrt(dx^2 + dy^2) / (screenWidth * 0.75), inside
/// |dx| &lt; 2*screenWidth and |dy| &lt; 2*screenHeight.
/// These tests drive the pure projection detector with exact screen mappings.
/// </summary>
[TestSuite]
public partial class LiquidAmbienceProjectionTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ScreenFalloffMatchesVanillaWaterfallFormula()
    {
        var viewport = new Vector2(1920f, 1200f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(960f, 600f), viewport)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(1680f, 600f), viewport)).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(2400f, 600f), viewport)).IsEqualApprox(0f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(960f, 1320f), viewport)).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(960f, 600f + 1440f), viewport)).IsEqualApprox(0f, 0.0001f);

        // Vanilla influence box: |dy| < screenHeight * 2 gates even when the
        // 0.75*screenWidth radial term would still be positive on wide screens.
        var wide = new Vector2(4000f, 400f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(2000f, 200f + 900f), wide)).IsEqualApprox(0f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenFalloff(
            new Vector2(2000f, 200f + 700f), wide)).IsEqualApprox(1f - 700f / 3000f, 0.0001f);

        AssertFloat(VanillaLiquidAmbience.ComputeScreenDistance(
            new Vector2(963f, 604f), viewport)).IsEqualApprox(5f, 0.0001f);
        AssertFloat(VanillaLiquidAmbience.ComputeScreenManhattanDistance(
            new Vector2(1060f, 700f), viewport)).IsEqualApprox(200f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProjectedStreamsUseScreenFalloffAndNearestScreenPositions()
    {
        var cells = new Dictionary<Vector3I, FluidType>
        {
            [new Vector3I(0, 0, 0)] = FluidType.Water,
            [new Vector3I(0, -1, 0)] = FluidType.Water,
            [new Vector3I(0, -2, 0)] = FluidType.Water,
            [new Vector3I(0, -3, 0)] = FluidType.Water,
            [new Vector3I(20, 0, 0)] = FluidType.Lava,
            [new Vector3I(20, -1, 0)] = FluidType.Lava,
            [new Vector3I(30, 0, 0)] = FluidType.Lava,
        };
        bool IsSolid(Vector3I cell) => cell == new Vector3I(30, -1, 0);
        var viewport = new Vector2(1920f, 1200f);
        Vector2? Project(Vector3 world)
        {
            if (Mathf.IsEqualApprox(world.X, 0f))
                return new Vector2(960f + -world.Y * 360f, 600f);
            if (Mathf.IsEqualApprox(world.X, 20f))
                return new Vector2(960f + 720f + -world.Y * 360f, 600f);
            if (Mathf.IsEqualApprox(world.X, 30f))
                return new Vector2(960f, 600f);
            return null;
        }

        var sample = VanillaLiquidAmbience.EvaluateCellStreams(
            cells, IsSolid, Project, viewport, cell => new Vector3(cell.X, cell.Y, cell.Z));

        // Water cells project at dx = 0, 360, 720, 1080 -> factors 1, .75, .5, .25.
        AssertFloat(sample.WaterfallStrength).IsEqualApprox(2.5f, 0.0001f);
        AssertInt(sample.WaterfallCells).IsEqual(4);
        AssertInt(sample.WaterfallStreams).IsEqual(1);
        AssertBool(sample.WaterfallPosition.IsEqualApprox(new Vector3(0f, 0f, 0f))).IsTrue();
        AssertBool(sample.WaterfallScreenPosition.IsEqualApprox(new Vector2(960f, 600f))).IsTrue();

        // Lava stream cells project at dx = 720, 1080 -> factors .5, .25. The
        // supported lava pool contributes only to ambientLavaStrength at center.
        AssertFloat(sample.LavafallStrength).IsEqualApprox(0.75f, 0.0001f);
        AssertInt(sample.LavafallCells).IsEqual(2);
        AssertInt(sample.LavafallStreams).IsEqual(1);
        AssertBool(sample.LavafallPosition.IsEqualApprox(new Vector3(20f, 0f, 0f))).IsTrue();
        AssertBool(sample.LavafallScreenPosition.IsEqualApprox(new Vector2(1680f, 600f))).IsTrue();

        AssertFloat(sample.AmbientLavaStrength).IsEqualApprox(1.75f, 0.0001f);
        AssertInt(sample.AmbientLavaCells).IsEqual(3);
        AssertBool(sample.AmbientLavaPosition.IsEqualApprox(new Vector3(30f, 0f, 0f))).IsTrue();
        AssertBool(sample.AmbientLavaScreenPosition.IsEqualApprox(new Vector2(960f, 600f))).IsTrue();
        AssertBool(sample.ViewportSize.IsEqualApprox(viewport)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NullProjectionExcludesCellsButKeepsDetectedStreamCounts()
    {
        var cells = new Dictionary<Vector3I, FluidType>
        {
            [new Vector3I(0, 0, 0)] = FluidType.Water,
            [new Vector3I(0, -1, 0)] = FluidType.Water,
            [new Vector3I(20, 0, 0)] = FluidType.Lava,
            [new Vector3I(20, -1, 0)] = FluidType.Lava,
        };
        var sample = VanillaLiquidAmbience.EvaluateCellStreams(
            cells,
            _ => false,
            _ => null,
            new Vector2(1920f, 1200f),
            cell => new Vector3(cell.X, cell.Y, cell.Z));

        AssertFloat(sample.WaterfallStrength).IsZero();
        AssertFloat(sample.LavafallStrength).IsZero();
        AssertFloat(sample.AmbientLavaStrength).IsZero();
        AssertInt(sample.WaterfallCells).IsZero();
        AssertInt(sample.LavafallCells).IsZero();
        AssertInt(sample.AmbientLavaCells).IsZero();
        AssertInt(sample.WaterfallStreams).IsEqual(1);
        AssertInt(sample.LavafallStreams).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ListenerFallbackOverloadUsesPixelPlaneProjection()
    {
        var cells = new Dictionary<Vector3I, FluidType>
        {
            [new Vector3I(0, 0, 0)] = FluidType.Water,
            [new Vector3I(0, -1, 0)] = FluidType.Water,
            [new Vector3I(0, -2, 0)] = FluidType.Water,
        };
        var sample = VanillaLiquidAmbience.EvaluateCellStreams(
            cells,
            _ => false,
            Vector3.Zero,
            cell => new Vector3(cell.X * 0.5f, cell.Y * 0.5f, 0f));

        // Cell world Y = 0, -.5, -1 -> screen dy = 0, 16, 32 px at 32 px/world unit.
        float expected = 3f - (0f + 16f + 32f) / (1920f * 0.75f);
        AssertFloat(sample.WaterfallStrength).IsEqualApprox(expected, 0.0001f);
        AssertInt(sample.WaterfallCells).IsEqual(3);
    }
}
