using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DRIPPLER-AI022-FLIGHT: pure vanilla AI_022 Drippler (NPC 490) kinematics.
/// </summary>
[TestSuite]
public partial class DripplerAiTests
{
    private static Enemy.DripplerState FreshState(Vector3 pos) => new()
    {
        Anchor = pos,
        Cycle = 0f,
        FacingSign = 1,
        TargetDirY = 1,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void AnchorCycleFlipRetreatAndDaytimeRules()
    {
        float px = Enemy.DripplerPixel;
        var selfPos = new Vector3(10f, 5f, 10f);
        var selfCenter = selfPos + Vector3.Up * (Enemy.DripplerCenterHeightPx * px);
        var playerRight = selfCenter + new Vector3(400f * px, 0f, 0f);

        var flipping = FreshState(selfPos);
        flipping.Cycle = 59f;
        flipping.HorizontalVelocityPx = new Vector3(1.5f, 0f, 0f);
        flipping = Enemy.StepDripplerState(flipping, selfPos, selfCenter, playerRight,
            dayTime: false, solidAheadInRange: true, immediateSolidAhead: false);
        AssertFloat(flipping.Cycle).IsEqual(-200f);
        AssertFloat(flipping.HorizontalVelocityPx.X).IsEqualApprox(-1.5f, 0.0001f);
        AssertInt(flipping.FacingSign).IsEqual(1); // TargetClosest faces player again
        AssertInt(flipping.TargetDirY).IsEqual(1);

        var outside = FreshState(selfPos);
        outside.Anchor = selfPos + new Vector3(2f, 0f, 0f); // 64 px > 16 px
        outside.Cycle = 5f;
        outside = Enemy.StepDripplerState(outside, selfPos, selfCenter, playerRight,
            dayTime: false, solidAheadInRange: true, immediateSolidAhead: false);
        AssertBool(outside.Anchor == selfPos).IsTrue();
        AssertFloat(outside.Cycle).IsEqual(0f);
        AssertInt(outside.FacingSign).IsEqual(1);

        var retreat = FreshState(selfPos);
        retreat.Cycle = -200f;
        retreat = Enemy.StepDripplerState(retreat, selfPos, selfCenter, playerRight,
            dayTime: false, solidAheadInRange: true, immediateSolidAhead: false);
        AssertFloat(retreat.Cycle).IsEqual(-199f);
        AssertInt(retreat.FacingSign).IsEqual(-1); // faces away while retreating
        AssertFloat(retreat.HorizontalVelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(retreat.HorizontalVelocityPx.X).IsLess(0f);

        var daytime = FreshState(selfPos);
        daytime.Cycle = 5f;
        daytime.TargetDirY = 1;
        daytime.HorizontalVelocityPx = Vector3.Zero;
        daytime = Enemy.StepDripplerState(daytime, selfPos, selfCenter, playerRight,
            dayTime: true, solidAheadInRange: true, immediateSolidAhead: false);
        AssertFloat(daytime.Cycle).IsEqual(5f);
        AssertInt(daytime.TargetDirY).IsEqual(1);
        float kick = daytime.HorizontalVelocityPx.X;
        AssertBool(Mathf.Abs(kick) > 0.0001f && Mathf.Abs(kick) <= 1.5001f).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AirGravityGroundLiftAndSpeedCaps()
    {
        float px = Enemy.DripplerPixel;
        var selfPos = new Vector3(10f, 5f, 10f);
        var selfCenter = selfPos + Vector3.Up * (Enemy.DripplerCenterHeightPx * px);
        var playerAbove = selfCenter + new Vector3(300f * px, 100f * px, 0f);

        var falling = FreshState(selfPos);
        falling = Enemy.StepDripplerState(falling, selfPos, selfCenter, playerAbove,
            dayTime: false, solidAheadInRange: false, immediateSolidAhead: false);
        AssertBool(falling.NoSolidAhead).IsTrue();
        // No solid ahead: +0.03 gravity, then -0.04 vertical steering toward player above.
        AssertFloat(falling.VerticalVelocityPx).IsEqualApprox(-0.01f, 0.0001f);

        var flapping = FreshState(selfPos);
        flapping.Cycle = 0f;
        flapping.VerticalVelocityPx = 0.7f;
        flapping = Enemy.StepDripplerState(flapping, selfPos, selfCenter, playerAbove,
            dayTime: false, solidAheadInRange: true, immediateSolidAhead: true);
        AssertBool(flapping.NoSolidAhead).IsFalse();
        AssertBool(flapping.ImmediateSolidAhead).IsTrue();
        AssertFloat(flapping.VerticalVelocityPx).IsEqualApprox(0.585f, 0.0001f);
        for (int i = 0; i < 30; i++)
        {
            flapping = Enemy.StepDripplerState(flapping, selfPos, selfCenter, playerAbove,
                dayTime: false, solidAheadInRange: true, immediateSolidAhead: true);
        }
        AssertFloat(flapping.VerticalVelocityPx).IsEqualApprox(-0.79f, 0.01f);
        AssertFloat(flapping.HorizontalVelocityPx.Length()).IsLessEqual(
            Enemy.DripplerMaxHorizontalSpeedPx + 0.0001f);
    }
}
