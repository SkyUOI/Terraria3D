using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-HAMMER-ROTATE-MECHANISMS: vanilla Player.TryPoundingTile frame rotations
/// for tile 137 traps, tile 424 wire pipes/junction boxes and tile 442 projectile
/// pressure pads, plus tile 137 firing direction mapping.
/// </summary>
[TestSuite]
public partial class HammerRotationRulesTests
{
    private static HammerRotationRules.PressurePadNeighbor Solid =>
        new(Active: true, Solid: true, NoAttach: false, Slope: 0, HalfBrick: false,
            Platform: false, Beam: false, Tree: false);

    private static HammerRotationRules.PressurePadNeighborhood Only(
        HammerRotationRules.PressurePadNeighbor up = default,
        HammerRotationRules.PressurePadNeighbor down = default,
        HammerRotationRules.PressurePadNeighbor left = default,
        HammerRotationRules.PressurePadNeighbor right = default,
        HammerRotationRules.PressurePadNeighbor leftDown = default,
        HammerRotationRules.PressurePadNeighbor rightDown = default,
        HammerRotationRules.PressurePadNeighbor leftUp = default,
        HammerRotationRules.PressurePadNeighbor rightUp = default) =>
        new(up, down, left, right, leftDown, rightDown, leftUp, rightUp);

    [TestCase]
    public void TrapAndJunctionFrameTransitionsMatchVanilla()
    {
        foreach (string id in new[] { "DartTrap", "SuperDartTrap", "FlameTrap", "VenomDartTrap" })
        {
            int style = MiningSystem.TrapStyleForDeviceType(id);
            AssertInt(HammerRotationRules.DefaultFrameY(id)).IsEqual(style * 18);
            int frame = 0;
            int[] expected = [36, 72, 18, 54, 90, 0];
            foreach (int next in expected)
            {
                frame = HammerRotationRules.NextTrapFrameX(style, frame);
                AssertInt(frame).OverrideFailureMessage($"{id} tile137 frame").IsEqual(next);
            }
            AssertBool(HammerRotationRules.IsRotatableDevice(id)).IsTrue();
        }
        foreach (string id in new[] { "SpikyBallTrap", "SpearTrap" })
        {
            int style = MiningSystem.TrapStyleForDeviceType(id);
            int frame = 0;
            foreach (int next in new[] { 54, 36, 72, 0 })
            {
                frame = HammerRotationRules.NextTrapFrameX(style, frame);
                AssertInt(frame).OverrideFailureMessage($"{id} tile137 frame").IsEqual(next);
            }
            AssertInt(HammerRotationRules.NextTrapFrameX(style, 18)).IsEqual(54);
        }
        AssertInt(HammerRotationRules.NextTrapFrameX(0, 999)).IsEqual(0);

        foreach (string id in new[] { "JunctionBox", "WirePipe" })
        {
            AssertBool(HammerRotationRules.IsRotatableDevice(id)).IsTrue();
            AssertInt(HammerRotationRules.NextJunctionFrameX(0)).IsEqual(18);
            AssertInt(HammerRotationRules.NextJunctionFrameX(18)).IsEqual(36);
            AssertInt(HammerRotationRules.NextJunctionFrameX(36)).IsEqual(0);
            AssertInt(HammerRotationRules.DefaultFrameY(id)).IsEqual(0);
        }
        AssertBool(HammerRotationRules.IsRotatableDevice("ProjectilePressurePad")).IsTrue();
        AssertBool(HammerRotationRules.IsRotatableDevice("Teleporter")).IsFalse();
        AssertBool(HammerRotationRules.IsRotatableDevice("Switch")).IsFalse();
    }

    [TestCase]
    public void ProjectilePressurePadTransitionMatchesVanillaNeighborRules()
    {
        // Only right solid: 0/1/2 -> 3, current 3 stays (num10 == -1).
        var rightOnly = Only(right: Solid);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, rightOnly)).IsEqual(66);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(22, rightOnly)).IsEqual(66);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(44, rightOnly)).IsEqual(66);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(66, rightOnly)).IsEqual(66);

        // Only left solid: non-2 -> 2; 2 stays.
        var leftOnly = Only(left: Solid);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, leftOnly)).IsEqual(44);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(22, leftOnly)).IsEqual(44);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(44, leftOnly)).IsEqual(44);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(66, leftOnly)).IsEqual(44);

        // Only up solid: non-1 -> 1; 1 stays.
        var upOnly = Only(up: Solid);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, upOnly)).IsEqual(22);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(22, upOnly)).IsEqual(22);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(44, upOnly)).IsEqual(22);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(66, upOnly)).IsEqual(22);

        // Only down solid: non-0 -> 0; 0 stays.
        var downOnly = Only(down: Solid);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, downOnly)).IsEqual(0);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(22, downOnly)).IsEqual(0);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(44, downOnly)).IsEqual(0);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(66, downOnly)).IsEqual(0);

        // No neighbor support: every current orientation is kept; invalid frames normalize to 0.
        var empty = HammerRotationRules.PressurePadNeighborhood.Empty;
        foreach (int frame in new[] { 0, 22, 44, 66 })
            AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(frame, empty)).IsEqual(frame);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(99, empty)).IsEqual(0);

        // Shapes: a full-left support is valid, a half brick is not; platform up requires halfBrick.
        var leftHalf = new HammerRotationRules.PressurePadNeighbor(
            Active: true, Solid: true, NoAttach: false, Slope: 0, HalfBrick: true,
            Platform: false, Beam: false, Tree: false);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, Only(left: leftHalf))).IsEqual(0);
        var upPlatformHalf = new HammerRotationRules.PressurePadNeighbor(
            Active: true, Solid: true, NoAttach: true, Slope: 0, HalfBrick: true,
            Platform: true, Beam: false, Tree: false);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, Only(up: upPlatformHalf))).IsEqual(22);
        var upPlatformFull = upPlatformHalf with { HalfBrick = false };
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, Only(up: upPlatformFull))).IsEqual(0);

        // Tree bridge needs left + leftUp + leftDown all tree tips (vanilla tile 6/8/4).
        var tree = new HammerRotationRules.PressurePadNeighbor(
            Active: true, Solid: false, NoAttach: false, Slope: 0, HalfBrick: false,
            Platform: false, Beam: false, Tree: true);
        var treeBridge = Only(left: tree, leftUp: tree, leftDown: tree);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, treeBridge)).IsEqual(44);
        AssertInt(HammerRotationRules.NextProjectilePressurePadFrameX(0, Only(left: tree, leftUp: tree)))
            .IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TrapFiringDirectionAndMarkerMappingMatchVanillaWiring()
    {
        // Tile 137 styles 0/1/2/5: frameX 0=left, 18=right, 36..54=up, 72+=down (Y flipped for 3D).
        AssertVector(HammerRotationRules.TrapDirectionForFrame(0, 0)).IsEqual(Vector3.Left);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(0, 18)).IsEqual(Vector3.Right);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(0, 36)).IsEqual(Vector3.Up);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(0, 54)).IsEqual(Vector3.Up);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(0, 72)).IsEqual(Vector3.Down);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(5, 108)).IsEqual(Vector3.Down);
        // Tile 137 styles 3/4: frameX/18 0..1=down, 2=up, 3=left, 4=right.
        AssertVector(HammerRotationRules.TrapDirectionForFrame(3, 0)).IsEqual(Vector3.Down);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(3, 18)).IsEqual(Vector3.Down);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(4, 36)).IsEqual(Vector3.Up);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(4, 54)).IsEqual(Vector3.Left);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(4, 72)).IsEqual(Vector3.Right);
        AssertVector(HammerRotationRules.TrapDirectionForFrame(9, 0)).IsEqual(Vector3.Zero);

        AssertVector(HammerRotationRules.MarkerDirectionForDevice("ProjectilePressurePad", 0))
            .IsEqual(Vector3.Down);
        AssertVector(HammerRotationRules.MarkerDirectionForDevice("ProjectilePressurePad", 22))
            .IsEqual(Vector3.Up);
        AssertVector(HammerRotationRules.MarkerDirectionForDevice("ProjectilePressurePad", 44))
            .IsEqual(Vector3.Left);
        AssertVector(HammerRotationRules.MarkerDirectionForDevice("ProjectilePressurePad", 66))
            .IsEqual(Vector3.Right);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PressurePadNeighborFromModelUsesTileSolidAndShapeRules()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        var stone = HammerRotationRules.PressurePadNeighbor.FromModel(Blocks.Model("Stone"));
        AssertBool(stone.Active).IsTrue();
        AssertBool(stone.Solid).IsTrue();
        AssertBool(stone.NoAttach).IsFalse();
        AssertInt(stone.Slope).IsEqual(0);
        var platform = HammerRotationRules.PressurePadNeighbor.FromModel(Blocks.Model("WoodPlatform"));
        AssertBool(platform.Platform).IsTrue();
        AssertBool(platform.Solid).IsTrue();
        AssertBool(platform.NoAttach).IsTrue();
        var half = HammerRotationRules.PressurePadNeighbor.FromModel(Blocks.Model("Stone", 1));
        AssertBool(half.HalfBrick).IsTrue();
        AssertInt(half.Slope).IsEqual(0);
        var slope2 = HammerRotationRules.PressurePadNeighbor.FromModel(Blocks.Model("Stone", 3));
        AssertBool(slope2.HalfBrick).IsFalse();
        AssertInt(slope2.Slope).IsEqual(2);
        var tree = HammerRotationRules.PressurePadNeighbor.FromModel(Blocks.Model("Trunk"));
        AssertBool(tree.Tree).IsTrue();
        AssertBool(tree.Solid).IsFalse();
        var inactive = HammerRotationRules.PressurePadNeighbor.FromModel(0);
        AssertBool(inactive.Active).IsFalse();
    }
}
