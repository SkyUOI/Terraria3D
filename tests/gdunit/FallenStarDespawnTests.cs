using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BUGFIX-FALLEN-STAR-DAY-DESPAWN: pure vanilla Item 75 daybreak despawn rule
/// (WorldItem.DespawnIfMeetingConditions) and Dust 15 / Gore 16-17 constants.
/// </summary>
[TestSuite]
public partial class FallenStarDespawnTests
{
    [TestCase]
    public void VanillaItem75DaybreakDespawnConstantsMatchWorldItem()
    {
        AssertInt(FallenStarDayDespawnRules.VanillaItemType).IsEqual(75);
        AssertInt(FallenStarDayDespawnRules.DustId).IsEqual(15);
        AssertInt(FallenStarDayDespawnRules.DustCount).IsEqual(10);
        AssertInt(FallenStarDayDespawnRules.DustAlpha).IsEqual(150);
        AssertFloat(FallenStarDayDespawnRules.DustScale).IsEqualApprox(1.2f, 0.0001f);
        AssertInt(FallenStarDayDespawnRules.GoreMinType).IsEqual(16);
        AssertInt(FallenStarDayDespawnRules.GoreMaxTypeExclusive).IsEqual(18);
        AssertInt(FallenStarDayDespawnRules.GoreCount).IsEqual(3);
        AssertFloat(FallenStarDayDespawnRules.GoreScale).IsEqualApprox(0.7f, 0.0001f);
        AssertInt(FallenStarDayDespawnRules.GoreAlpha).IsEqual(100);
        AssertFloat(FallenStarDayDespawnRules.GoreLight).IsEqualApprox(1f, 0.0001f);
    }

    [TestCase]
    public void Item75DespawnsOnlyInDaytimeOutsideRemixWhenNotShimmeredOrGrabbed()
    {
        AssertBool(FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: true, remixWorld: false, shimmered: false, beingGrabbed: false)).IsTrue();
        AssertBool(FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: false, remixWorld: false, shimmered: false, beingGrabbed: false)).IsFalse();
        AssertBool(FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: true, remixWorld: true, shimmered: false, beingGrabbed: false)).IsFalse();
        AssertBool(FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: true, remixWorld: false, shimmered: true, beingGrabbed: false)).IsFalse();
        AssertBool(FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: true, remixWorld: false, shimmered: false, beingGrabbed: true)).IsFalse();
    }
}
