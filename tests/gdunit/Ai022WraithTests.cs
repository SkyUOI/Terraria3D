using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI022-WRAITH: pure AI_022 tests for vanilla NPC 82 Wraith
/// (NPC.cs SetDefaults 7826-7849, AI_022 block 20880-21338). Wraith has no
/// special type branch in AI_022, so it follows the default 2 px/tick
/// horizontal and 1.5 px/tick vertical steering with 3-tile ground probe,
/// fall 0.1 cap 3, ground lift 0.1, up cap 4 and anchor cycle 60 -> -200.
/// </summary>
[TestSuite]
public partial class Ai022WraithTests
{
    private static Enemy.Ai022State Step(Enemy.Ai022State state, Vector3 toTargetPx,
        Vector3 anchorDeltaPx = default, bool wet = false,
        bool collideX = false, bool collideY = false, Vector3 oldVelocity = default,
        bool solidAhead = false, bool immediateSolid = false,
        bool justHit = false, int idleRandomSign = 0) =>
        Enemy.StepAi022State(state, toTargetPx, anchorDeltaPx, Enemy.Ai022Kind.Wraith,
            eclipseActive: false, wet, collideX, collideY, oldVelocity,
            solidAhead, immediateSolid, idleRandomSign, ghostFarOrDead: false,
            justHit: justHit);

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaDefaultsAndAnchorCycle()
    {
        AssertInt(WraithEnemy.WraithNpcId).IsEqual(82);
        AssertFloat(WraithEnemy.WraithBaseKnockbackResist).IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(WraithEnemy.WraithAlpha).IsEqual(100f);
        AssertFloat(WraithEnemy.WraithHalfHeightPx).IsEqual(22f);
        AssertInt(WraithEnemy.WraithGroundScanTiles).IsEqual(3);

        // Wraith classic 0.7 knockBackResist; Expert/Master/Legendary scale by 0.9/0.8/0.8.
        AssertFloat(WraithEnemy.ResolveWraithKnockbackResist("Classic"))
            .IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(WraithEnemy.ResolveWraithKnockbackResist("Journey"))
            .IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(WraithEnemy.ResolveWraithKnockbackResist("Expert"))
            .IsEqualApprox(0.63f, 0.0001f);
        AssertFloat(WraithEnemy.ResolveWraithKnockbackResist("Master"))
            .IsEqualApprox(0.56f, 0.0001f);
        AssertFloat(WraithEnemy.ResolveWraithKnockbackResist("Legendary"))
            .IsEqualApprox(0.56f, 0.0001f);

        // Target at same height (DirectionY=1): no solid ahead -> fall 0.1,
        // default horizontal accel 0.1, vertical steer +0.04 then -0.03 = -0.14.
        var anchored = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(anchored.Cycle).IsEqual(1f);
        AssertBool(anchored.IdleFlag31).IsFalse();
        AssertBool(anchored.Flag30).IsFalse();
        AssertBool(anchored.NoSolidAhead).IsTrue();
        AssertFloat(anchored.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(anchored.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);

        // Target above (DirectionY=-1) uses same fall+steer but reverse branch
        // order: fall -0.1, steer +0.04 then -0.03 = -0.09.
        var above = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = -1,
        }, new Vector3(100f, 50f, 0f));
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(-0.09f, 0.0001f);
        AssertInt(above.DirectionY).IsEqual(-1);

        // Horizontal anchor box is ±16 px and vertical is ±40 px around ai[0]/ai[1].
        var movedX = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 12f,
        }, new Vector3(100f, 0f, 0f), anchorDeltaPx: new Vector3(16.5f, 0f, 0f));
        AssertBool(movedX.ResetAnchorThisTick).IsTrue();
        AssertFloat(movedX.Cycle).IsEqual(0f);

        var movedY = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 12f,
        }, new Vector3(100f, 0f, 0f), anchorDeltaPx: new Vector3(0f, 40.5f, 0f));
        AssertBool(movedY.ResetAnchorThisTick).IsTrue();
        AssertFloat(movedY.Cycle).IsEqual(0f);

        // Horizontal facing mismatch also counts as flag32 when moving toward anchor.
        var facingToward = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(-1f, 0f, 0f),
            FacingSign = -1,
            Cycle = 5f,
            VelocityPx = new Vector3(0.5f, 0f, 0f),
        }, new Vector3(-100f, 0f, 0f), anchorDeltaPx: new Vector3(20f, 0f, 0f));
        AssertBool(facingToward.ResetAnchorThisTick).IsFalse();
        AssertFloat(facingToward.Cycle).IsEqual(6f);

        // Cycle 60 flips direction/velocity and sets -200, then re-faces target.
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

        // justHit resets ai[2]=0 before the anchor cycle increments it back to 1.
        var hit = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 40f,
        }, new Vector3(100f, 0f, 0f), justHit: true);
        AssertFloat(hit.Cycle).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NegativeRetreatFacesAwayAndUsesTargetClosest()
    {
        // Negative ai[2] increments +1, faces away from target and steers along -X.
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

        // Wraith is not Reaper: negative ai[2] never stays on target or +=2.
        var retreat2 = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(-1f, 0f, 0f),
            FacingSign = -1,
            Cycle = -2f,
        }, new Vector3(100f, 0f, 0f), solidAhead: true);
        AssertFloat(retreat2.Cycle).IsEqual(-1f);
        AssertInt(retreat2.FacingSign).IsEqual(-1);
        AssertFloat(retreat2.Heading.X).IsEqual(-1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VerticalCapsGroundLiftAndWetIsIgnored()
    {
        // No-ground fall cap 3, then steering keeps -3 because q=3 >= max 1.5.
        var fallCap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, -2.95f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(fallCap.VelocityPx.Y).IsEqual(-3f);

        // Ground ahead + target above + moving down (Godot Y<0) lifts +0.1 then steers.
        var groundLift = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = -1,
            VelocityPx = new Vector3(0f, -1f, 0f),
        }, new Vector3(100f, 50f, 0f), solidAhead: true);
        AssertBool(groundLift.NoSolidAhead).IsFalse();
        AssertFloat(groundLift.VelocityPx.Y).IsEqualApprox(-0.89f, 0.0001f);

        // Ground ahead with target below does not lift; vertical steer moves down 0.04.
        var groundDown = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), solidAhead: true);
        AssertFloat(groundDown.VelocityPx.Y).IsEqualApprox(-0.04f, 0.0001f);

        // Up cap 4 applies before vertical steering on the solid-ahead branch.
        var upCap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = -1,
            VelocityPx = new Vector3(0f, 5f, 0f),
        }, new Vector3(100f, 50f, 0f), solidAhead: true);
        AssertFloat(upCap.VelocityPx.Y).IsEqual(4f);

        // Wraith does not get Pixie water lift (type 82 has no wet branch).
        var wet = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), wet: true, solidAhead: true);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-0.04f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CollisionBounceAndHorizontalLimits()
    {
        // Default collision X bounce -0.4 then min bounce 1 opposite heading, then steer.
        var bounceX = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(100f, 0f, 0f), collideX: true,
            oldVelocity: new Vector3(1f, 0f, 0f), solidAhead: true);
        AssertFloat(bounceX.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);

        // Default collision Y bounce -0.25 then min 1, then vertical steer.
        var bounceY = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        }, new Vector3(100f, 0f, 0f), collideY: true,
            oldVelocity: new Vector3(0f, -3f, 0f), solidAhead: true);
        AssertFloat(bounceY.VelocityPx.Y).IsEqualApprox(0.99f, 0.0001f);

        // Default max horizontal speed is 2 px/tick.
        var cap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(1.95f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), solidAhead: true);
        AssertFloat(cap.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
    }
}
