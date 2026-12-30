using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI002-FLOATING-EYES-PIGRON: pure vanilla AI_002_FloatingEye tests for
/// Demon Eye / Wandering Eye / The Hungry II / Pigron and variants.
/// </summary>
[TestSuite]
public partial class Ai002Tests
{
    private static Enemy.Ai002State Step(Enemy.Ai002State state, Vector3 toTargetPx,
        Enemy.Ai002Kind kind = Enemy.Ai002Kind.Generic, bool wet = false,
        bool collideX = false, bool collideY = false,
        Vector3 oldVelocity = default, bool canHitTarget = true,
        bool boxOverlapsSolid = false, bool discouraged = false, bool lowHealth = false) =>
        Enemy.StepAi002State(state, toTargetPx, kind, wet, collideX, collideY,
            oldVelocity, canHitTarget, boxOverlapsSolid, discouraged, lowHealth);

    [TestCase]
    [RequireGodotRuntime]
    public void GenericSteeringLimitsReverseAndWater()
    {
        // Generic eye accelerates +0.1 X, +0.04 Y toward target below/above.
        var baseState = new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        };
        var below = Step(baseState, new Vector3(100f, -50f, 0f));
        AssertInt(below.FacingSign).IsEqual(1);
        AssertInt(below.DirectionY).IsEqual(1);
        AssertFloat(below.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(below.VelocityPx.Y).IsEqualApprox(-0.04f, 0.0001f);

        var above = Step(baseState, new Vector3(100f, 50f, 0f));
        AssertInt(above.DirectionY).IsEqual(-1);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(0.04f, 0.0001f);

        // At max 4 px/tick X no acceleration; at -5 reverse gets +0.1 then +0.1 extra.
        var maxed = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(4f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(maxed.VelocityPx.X).IsEqual(4f);

        var reverse = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-1f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);

        var overshoot = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-5f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(overshoot.VelocityPx.X).IsEqualApprox(-4.8f, 0.0001f);

        // Wet: falling Y*0.95 then +0.5 up; vertical steering happens first.
        var wet = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, -1f, 0f),
        }, new Vector3(100f, 0f, 0f), wet: true);
        AssertFloat(wet.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-1.04f * 0.95f + 0.5f, 0.001f);

        // Water caps upward rise at 4 px/tick.
        var wetRise = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, 5f, 0f),
        }, new Vector3(100f, 0f, 0f), wet: true);
        AssertFloat(wetRise.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);

        // Discouraged (day surface): directionY=-1 and direction from velocity X.
        var discouraged = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(-1f, 0f, 0f),
            FacingSign = -1,
            VelocityPx = new Vector3(2f, 0f, 0f),
        }, new Vector3(-100f, 0f, 0f), discouraged: true);
        AssertBool(discouraged.Discouraged).IsTrue();
        AssertInt(discouraged.DirectionY).IsEqual(-1);
        AssertInt(discouraged.FacingSign).IsEqual(1);
        AssertFloat(discouraged.Heading.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(discouraged.VelocityPx.Y).IsEqualApprox(0.04f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HungryIIWanderingEyeSpeedsAndLowHealth()
    {
        // The Hungry II horizontal: max 6, reverse from -1 accelerates +0.3 total -> -0.7.
        var hungryReverse = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-1f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), Enemy.Ai002Kind.TheHungryII);
        AssertFloat(hungryReverse.VelocityPx.X).IsEqualApprox(-0.7f, 0.0001f);

        // Hungry vertical target below: conditionMax 1.5 but clamp 2.5; reverse from +1 (up)
        // becomes +0.81 (Godot Y), and q=2 does not accelerate because 2 >= 1.5.
        var hungryVertical = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, 1f, 0f),
        }, new Vector3(0f, -100f, 0f), Enemy.Ai002Kind.TheHungryII);
        AssertFloat(hungryVertical.VelocityPx.Y).IsEqualApprox(0.81f, 0.0001f);

        var hungryNoDown = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, -2f, 0f),
        }, new Vector3(0f, -100f, 0f), Enemy.Ai002Kind.TheHungryII);
        AssertFloat(hungryNoDown.VelocityPx.Y).IsEqual(-2f);

        var hungryUp = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, 2f, 0f),
        }, new Vector3(0f, 100f, 0f), Enemy.Ai002Kind.TheHungryII);
        AssertFloat(hungryUp.VelocityPx.Y).IsEqualApprox(2.04f, 0.0001f);

        // Wandering Eye above 50% life uses generic 4 / 1.5 limits; below uses 6 / 4.
        var wanderingHigh = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-5f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), Enemy.Ai002Kind.WanderingEye, lowHealth: false);
        AssertFloat(wanderingHigh.VelocityPx.X).IsEqualApprox(-4.8f, 0.0001f);

        var wanderingLow = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-5f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), Enemy.Ai002Kind.WanderingEye, lowHealth: true);
        AssertFloat(wanderingLow.VelocityPx.X).IsEqualApprox(-4.95f, 0.0001f);

        // Wandering low-health vertical max 4; falling toward below target: q=0 -> 0.1.
        var wanderingLowY = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(0f, -100f, 0f), Enemy.Ai002Kind.WanderingEye, lowHealth: true);
        AssertFloat(wanderingLowY.VelocityPx.Y).IsEqualApprox(-0.1f, 0.0001f);

        // High-health vertical reverse from +1 up: +0.04 then counter -0.03 => +0.99.
        var wanderingHighY = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, 1f, 0f),
        }, new Vector3(0f, -100f, 0f), Enemy.Ai002Kind.WanderingEye, lowHealth: false);
        AssertFloat(wanderingHighY.VelocityPx.Y).IsEqualApprox(0.99f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TileBounceMinimumAndGhostSkip()
    {
        // Bounce X: oldVelocity +3 => -1.5, min bounce clamps to -2 (Pigron gap 0 no steer).
        var bounceX = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai1 = 0f,
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron, collideX: true,
            oldVelocity: new Vector3(3f, 0f, 0f), canHitTarget: true);
        AssertFloat(bounceX.VelocityPx.X).IsEqualApprox(-2f, 0.0001f);

        // Large bounce X: +8 => -4 (no minimum clamp).
        var bounceXLarge = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron, collideX: true,
            oldVelocity: new Vector3(8f, 0f, 0f));
        AssertFloat(bounceXLarge.VelocityPx.X).IsEqualApprox(-4f, 0.0001f);

        // Bounce Y: old -3 (Godot falling) => +1.5 (bounce up); old +1 (rising) => -1 min.
        var bounceY = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron, collideY: true,
            oldVelocity: new Vector3(0f, -3f, 0f));
        AssertFloat(bounceY.VelocityPx.Y).IsEqualApprox(1.5f, 0.0001f);

        var bounceYMin = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron, collideY: true,
            oldVelocity: new Vector3(0f, 1f, 0f));
        AssertFloat(bounceYMin.VelocityPx.Y).IsEqualApprox(-1f, 0.0001f);

        // Ghost mode (noTileCollide) skips both bounces.
        var ghost = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai1 = 1f,
            NoTileCollide = true,
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron, collideX: true, collideY: true,
            oldVelocity: new Vector3(3f, -3f, 0f), canHitTarget: false);
        AssertFloat(ghost.VelocityPx.X).IsEqual(0f);
        AssertFloat(ghost.VelocityPx.Y).IsEqual(0f);
        AssertBool(ghost.NoTileCollide).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PigronGhostCycleGapsAndExpandedSteering()
    {
        // Blocked LoS counts to 300, then enters ghost/noTileCollide and resets ai[0].
        var trigger = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai0 = 299f,
        }, new Vector3(0f, 100f, 0f), Enemy.Ai002Kind.Pigron, canHitTarget: false);
        AssertFloat(trigger.Ai1).IsEqual(1f);
        AssertFloat(trigger.Ai0).IsEqual(0f);
        AssertBool(trigger.NoTileCollide).IsTrue();

        // Clear LoS while not embedded in solid clears ghost mode.
        var clear = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai1 = 1f,
            NoTileCollide = true,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai002Kind.Pigron,
            canHitTarget: true, boxOverlapsSolid: false);
        AssertFloat(clear.Ai1).IsEqual(0f);
        AssertBool(clear.NoTileCollide).IsFalse();

        // Clear LoS but stuffed in solid keeps ghost mode.
        var embedded = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai1 = 1f,
            NoTileCollide = true,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai002Kind.Pigron,
            canHitTarget: true, boxOverlapsSolid: true);
        AssertFloat(embedded.Ai1).IsEqual(1f);
        AssertBool(embedded.NoTileCollide).IsTrue();

        // Horizontal gap must exceed 32 px; vertical gap must exceed 39 px.
        var atGap = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(32f, 39f, 0f), Enemy.Ai002Kind.Pigron);
        AssertFloat(atGap.VelocityPx.X).IsEqual(0f);
        AssertFloat(atGap.VelocityPx.Y).IsEqual(0f);

        var pastGap = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(33f, 40f, 0f), Enemy.Ai002Kind.Pigron);
        AssertFloat(pastGap.VelocityPx.X).IsEqualApprox(0.08f, 0.0001f);
        AssertFloat(pastGap.VelocityPx.Y).IsEqualApprox(0.1f, 0.0001f);

        // Pigron reverse-assist: X -1 => +0.08 then +0.2 = -0.72; Y -1(target above) => +0.1+0.15=-0.75.
        var reverse = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(-1f, -1f, 0f),
        }, new Vector3(100f, 100f, 0f), Enemy.Ai002Kind.Pigron);
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.72f, 0.0001f);
        AssertFloat(reverse.VelocityPx.Y).IsEqualApprox(-0.75f, 0.0001f);

        // Rotation uses pre-steering velocity.Y * -0.1 * direction.
        var rotation = Step(new Enemy.Ai002State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(0f, 2f, 0f),
        }, Vector3.Zero, Enemy.Ai002Kind.Pigron);
        AssertFloat(rotation.Rotation).IsEqualApprox(-0.2f, 0.0001f);
    }
}
