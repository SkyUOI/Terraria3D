using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla Minecart._tileHeight rail surface profile used by 36-frame track models
/// and cart physics; matches BlockPalette.BuildTrackFrameMesh geometry.
/// </summary>
[TestSuite]
public partial class MinecartTrackTileHeightTests
{
    [TestCase]
    public void TileHeightProfileMatchesVanillaTableAndMeshMapping()
    {
        AssertFloat(MinecartTrackRules.RailHeightForPixels(6)).IsEqualApprox(0.14f, 1e-4f);
        AssertFloat(MinecartTrackRules.RailHeightForPixels(0)).IsEqualApprox(0.515f, 1e-4f);
        AssertFloat(MinecartTrackRules.RailHeightForPixels(16)).IsEqualApprox(-0.485f, 1e-4f);
        AssertFloat(MinecartTrackRules.BoundaryRailHeight(0)).IsEqualApprox(0.515f, 1e-4f);
        AssertFloat(MinecartTrackRules.BoundaryRailHeight(1)).IsEqualApprox(0.14f, 1e-4f);
        AssertFloat(MinecartTrackRules.BoundaryRailHeight(2)).IsEqualApprox(-0.485f, 1e-4f);

        // Flat straight frames 1/20/21/30/31 sit at the flat rail height everywhere.
        foreach (int flat in new[] { 1, 20, 21, 30, 31 })
        {
            foreach (float s in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                AssertBool(MinecartTrackRules.TryFrameRailHeightAt(flat, s, out float h)).IsTrue();
                AssertFloat(h).OverrideFailureMessage($"frame {flat} s={s}").IsEqualApprox(0.14f, 1e-4f);
            }
        }

        // Frame 4 descends from left connection 2 (-0.485) to right connection 1 (0.14).
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(4, 0f, out float f4Start)).IsTrue();
        AssertFloat(f4Start).IsEqualApprox(-0.485f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(4, 0.5f, out float f4Mid)).IsTrue();
        AssertFloat(f4Mid).IsEqualApprox(-0.0475f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(4, 1f, out float f4End)).IsTrue();
        AssertFloat(f4End).IsEqualApprox(0.14f, 1e-4f);

        // Frame 6 ramps up to right connection 0 (0.515) with exact pixel samples.
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, 0f, out float f6Start)).IsTrue();
        AssertFloat(f6Start).IsEqualApprox(0.14f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, 0.5f, out float f6Mid)).IsTrue();
        AssertFloat(f6Mid).IsEqualApprox(0.2025f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, 1f, out float f6End)).IsTrue();
        AssertFloat(f6End).IsEqualApprox(0.515f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, 0.75f, out float f6Late)).IsTrue();
        AssertFloat(f6Late).IsGreater(f6Mid);

        // Missing leading samples clamp to the first valid point; endpoints clamp out of range.
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(13, 0f, out float f13Start)).IsTrue();
        AssertFloat(f13Start).IsEqualApprox(0.265f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(13, 1f, out float f13End)).IsTrue();
        AssertFloat(f13End).IsEqualApprox(0.515f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, -5f, out float f6Low)).IsTrue();
        AssertFloat(f6Low).IsEqualApprox(0.14f, 1e-4f);
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(6, 5f, out float f6High)).IsTrue();
        AssertFloat(f6High).IsEqualApprox(0.515f, 1e-4f);

        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(-1, 0.5f, out _)).IsFalse();
        AssertBool(MinecartTrackRules.TryFrameRailHeightAt(MinecartTrackRules.FrameCount, 0.5f, out _)).IsFalse();
    }
}
