using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI022-PIXIE-FLOATY-GHOST-REAPER: pure AI_022 tests for Pixie (75),
/// Floaty Gross (182), Ghost (316) and Reaper (253).
/// </summary>
[TestSuite]
public partial class Ai022ExtraTests
{
    private static Enemy.Ai022State Step(Enemy.Ai022State state, Vector3 toTargetPx,
        Vector3 anchorDeltaPx = default, Enemy.Ai022Kind kind = Enemy.Ai022Kind.Pixie,
        bool eclipseActive = false, bool wet = false,
        bool collideX = false, bool collideY = false, Vector3 oldVelocity = default,
        bool solidAhead = false, bool immediateSolid = false, int idleRandomSign = 0,
        bool ghostFar = false) =>
        Enemy.StepAi022State(state, toTargetPx, anchorDeltaPx, kind, eclipseActive,
            wet, collideX, collideY, oldVelocity, solidAhead, immediateSolid,
            idleRandomSign, ghostFar);

    [TestCase]
    [RequireGodotRuntime]
    public void AnchorCycleFlipRetreatReaperAndGhostBranches()
    {
        // Anchored Pixie: ai[2] 0 -> 1; no ground below -> lift -0.2 then steering -0.04.
        var anchored = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(anchored.Cycle).IsEqual(1f);
        AssertBool(anchored.NoSolidAhead).IsTrue();
        AssertFloat(anchored.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(anchored.VelocityPx.Y).IsEqualApprox(-0.24f, 0.0001f);

        // Anchor outside 16 px resets to current position and Cycle 0.
        var moved = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 12f,
        }, new Vector3(100f, 0f, 0f), new Vector3(20f, 0f, 0f));
        AssertBool(moved.ResetAnchorThisTick).IsTrue();
        AssertFloat(moved.Cycle).IsEqual(0f);

        // Cycle 60 flips horizontal velocity, sets -200 and re-faces target.
        var flip = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 59f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(flip.Cycle).IsEqual(-200f);
        AssertInt(flip.FacingSign).IsEqual(1);
        AssertFloat(flip.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);

        // Negative ai[2] retreat faces away and accelerates away; DirectionY preserved.
        var retreat = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            Cycle = -1f,
        }, new Vector3(100f, 0f, 0f), solidAhead: true);
        AssertFloat(retreat.Cycle).IsEqual(0f);
        AssertInt(retreat.FacingSign).IsEqual(-1);
        AssertFloat(retreat.Heading.X).IsEqual(-1f);
        AssertInt(retreat.DirectionY).IsEqual(1);
        AssertFloat(retreat.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(retreat.VelocityPx.Y).IsEqualApprox(-0.04f, 0.0001f);

        // Reaper negative ai[2] uses TargetClosest and +=2 (stays on target).
        var reaperRetreat = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(-1f, 0f, 0f),
            FacingSign = -1,
            Cycle = -1f,
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Reaper,
            eclipseActive: true, solidAhead: true);
        AssertFloat(reaperRetreat.Cycle).IsEqual(1f);
        AssertInt(reaperRetreat.FacingSign).IsEqual(1);
        AssertFloat(reaperRetreat.Heading.X).IsEqualApprox(1f, 0.0001f);

        // Reaper outside eclipse sets idle flag31 and randomizes zero X to 1.5.
        var reaperIdle = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 5f,
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Reaper,
            eclipseActive: false, solidAhead: true, idleRandomSign: 1);
        AssertBool(reaperIdle.IdleFlag31).IsTrue();
        AssertFloat(reaperIdle.Cycle).IsEqual(5f);
        AssertFloat(reaperIdle.VelocityPx.X).IsEqualApprox(1.6f, 0.0001f);

        // Ghost far target sets Flag30/Idle, and fade with ai[3]==1 reaches Finished.
        var ghostFar = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Opacity = 1f,
        }, new Vector3(4000f, 0f, 0f), kind: Enemy.Ai022Kind.Ghost,
            solidAhead: true, idleRandomSign: 1, ghostFar: true);
        AssertBool(ghostFar.Flag30).IsTrue();
        AssertBool(ghostFar.IdleFlag31).IsTrue();
        AssertBool(ghostFar.NoSolidAhead).IsTrue();

        var fade = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 1f,
            Opacity = 0.02f,
        }, new Vector3(4000f, 0f, 0f), kind: Enemy.Ai022Kind.Ghost,
            ghostFar: true);
        AssertBool(fade.Finished).IsTrue();
        AssertFloat(fade.Opacity).IsLess(-0.004f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VerticalFlagsCapsWaterAndFacing()
    {
        // Pixie no-ground fall cap 2.
        var pixieFall = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, -3f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(pixieFall.VelocityPx.Y).IsEqual(-2f);

        // Pixie immediate ground obstacle lifts: +0.2 then vertical steer -0.04-0.03 => +0.19.
        var pixieGround = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), solidAhead: true, immediateSolid: true);
        AssertFloat(pixieGround.VelocityPx.Y).IsEqualApprox(0.19f, 0.0001f);

        // Ghost default fall: -0.1 then vertical steer -0.04 => -0.14.
        var ghostFall = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Ghost);
        AssertFloat(ghostFall.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);

        // Ghost idle flag31 fall cap is -6 (net -0.05/tick) and forces NoSolidAhead.
        var ghostIdleFall = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, -10f, 0f),
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Ghost,
            solidAhead: true, ghostFar: true);
        AssertFloat(ghostIdleFall.VelocityPx.Y).IsEqual(-6f);

        // Pixie wet lifts +0.2, then vertical steer -0.04 -0.03 => +0.19.
        var pixieWet = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Pixie,
            wet: true, solidAhead: true);
        AssertFloat(pixieWet.VelocityPx.Y).IsEqualApprox(0.19f, 0.0001f);

        // Facing/heading and directionY from target quadrant (left + above).
        var facing = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(-100f, 50f, 0f), solidAhead: true);
        AssertInt(facing.FacingSign).IsEqual(-1);
        AssertFloat(facing.Heading.X).IsEqual(-1f);
        AssertInt(facing.DirectionY).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CollisionBouncePixieReaperAndFloatyLimits()
    {
        // Pixie X bounce: old +1 => -0.4, min bounce -1, steer -> -0.95.
        var bounceX = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(100f, 0f, 0f), collideX: true,
            oldVelocity: new Vector3(1f, 0f, 0f), solidAhead: true);
        AssertFloat(bounceX.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);

        // Pixie Y bounce: old Godot -3 => +0.75 min +1, then steer +0.99.
        var bounceY = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), collideY: true,
            oldVelocity: new Vector3(0f, -3f, 0f), solidAhead: true);
        AssertFloat(bounceY.VelocityPx.Y).IsEqualApprox(0.99f, 0.0001f);

        // Horizontal max caps: Pixie 3, Reaper 4, Floaty Gross/Ghost 2.
        var pixieCap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(2.95f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Pixie, solidAhead: true);
        AssertFloat(pixieCap.VelocityPx.X).IsEqualApprox(3f, 0.0001f);

        var floatyCap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(2.95f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.FloatyGross, solidAhead: true);
        AssertFloat(floatyCap.VelocityPx.X).IsEqualApprox(2.95f, 0.0001f);

        var reaperCap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(3.95f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), kind: Enemy.Ai022Kind.Reaper,
            eclipseActive: true, solidAhead: true);
        AssertFloat(reaperCap.VelocityPx.X).IsEqualApprox(4f, 0.0001f);
    }
}
