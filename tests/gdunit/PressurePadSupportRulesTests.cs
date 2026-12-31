using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla WorldGen.CheckProjectilePressurePad / CanPlaceProjectilePressurePad rules
/// for tile 442 ProjectilePressurePad placement and neighbor revalidation.
/// </summary>
[TestSuite]
public partial class PressurePadSupportRulesTests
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
    public void SupportDirectionsMatchVanillaTile442NeighborRules()
    {
        var empty = HammerRotationRules.PressurePadNeighborhood.Empty;
        var none = HammerRotationRules.GetPressurePadSupport(empty);
        AssertBool(none.Any).IsFalse();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(empty, 0)).IsFalse();
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0, empty)).IsEqual(-1);

        var down = HammerRotationRules.GetPressurePadSupport(Only(down: Solid));
        AssertBool(down.CanDown).IsTrue();
        AssertBool(down.CanUp || down.CanLeft || down.CanRight).IsFalse();

        var up = HammerRotationRules.GetPressurePadSupport(Only(up: Solid));
        AssertBool(up.CanUp).IsTrue();
        AssertBool(up.CanDown || up.CanLeft || up.CanRight).IsFalse();

        var left = HammerRotationRules.GetPressurePadSupport(Only(left: Solid));
        AssertBool(left.CanLeft).IsTrue();
        AssertBool(left.CanDown || left.CanUp || left.CanRight).IsFalse();

        var right = HammerRotationRules.GetPressurePadSupport(Only(right: Solid));
        AssertBool(right.CanRight).IsTrue();
        AssertBool(right.CanDown || right.CanUp || right.CanLeft).IsFalse();

        // Vanilla shape gates: down rejects half/top-slope; up accepts top-slope and
        // half-brick, whereas left/right reject half-brick supports.
        var half = Solid with { HalfBrick = true };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(down: half)).CanDown).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(up: half)).CanUp).IsTrue();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(left: half)).CanLeft).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(right: half)).CanRight).IsFalse();

        var topSlope = Solid with { Slope = 1 };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(down: topSlope)).CanDown).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(left: topSlope)).CanLeft).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(right: topSlope)).CanRight).IsTrue();

        // Platforms: valid below only with bottom slope/flat and not half; valid above
        // only as a half-brick platform (vanilla Anchors).
        var platform = Solid with { NoAttach = true, Platform = true };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(down: platform)).CanDown).IsTrue();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(up: platform)).CanUp).IsFalse();
        var platformHalf = platform with { HalfBrick = true };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(down: platformHalf)).CanDown).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(up: platformHalf)).CanUp).IsTrue();

        // Beams and tree bridges for left/right sides.
        var beam = Solid with { Solid = false, Beam = true };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(left: beam)).CanLeft).IsTrue();
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(right: beam)).CanRight).IsTrue();
        var tree = Solid with { Solid = false, Tree = true };
        AssertBool(HammerRotationRules.GetPressurePadSupport(Only(left: tree)).CanLeft).IsFalse();
        AssertBool(HammerRotationRules.GetPressurePadSupport(
            Only(left: tree, leftUp: tree, leftDown: tree)).CanLeft).IsTrue();
        AssertBool(HammerRotationRules.GetPressurePadSupport(
            Only(right: tree, rightUp: tree, rightDown: tree)).CanRight).IsTrue();
    }

    [TestCase]
    public void PlacementAlternateRequiresMatchingSupportedDirection()
    {
        var all = Only(up: Solid, down: Solid, left: Solid, right: Solid);
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(all, 0)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(all, 1)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(all, 2)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(all, 3)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(all, 4)).IsTrue();

        var downOnly = Only(down: Solid);
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(downOnly, 0)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(downOnly, 1)).IsFalse();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(downOnly, 2)).IsFalse();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(downOnly, 3)).IsFalse();

        var rightOnly = Only(right: Solid);
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(rightOnly, 3)).IsTrue();
        AssertBool(HammerRotationRules.CanPlaceProjectilePressurePad(rightOnly, 0)).IsFalse();
    }

    [TestCase]
    public void NeighborRevalidationKeepsValidAndNormalizesOrKillsUnsupported()
    {
        var down = Only(down: Solid);
        var right = Only(right: Solid);
        var upLeft = Only(up: Solid, left: Solid);
        var leftRight = Only(left: Solid, right: Solid);

        // Supported current facing always stays.
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0, down)).IsEqual(0);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(22, upLeft)).IsEqual(22);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(44, upLeft)).IsEqual(44);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(66, right)).IsEqual(66);

        // Unsupported facing picks the first available direction in vanilla priority order
        // down (0) -> up (22) -> left (44) -> right (66).
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0, right)).IsEqual(66);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(66, down)).IsEqual(0);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0, upLeft)).IsEqual(22);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0, leftRight)).IsEqual(44);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(22, down)).IsEqual(0);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(44, right)).IsEqual(66);

        // Invalid frame ids normalize to 0 when down is supported, and lose all support -> kill.
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(88, down)).IsEqual(0);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(99, right)).IsEqual(66);
        AssertInt(HammerRotationRules.RevalidateProjectilePressurePadFrameX(0,
            HammerRotationRules.PressurePadNeighborhood.Empty)).IsEqual(-1);
    }
}
