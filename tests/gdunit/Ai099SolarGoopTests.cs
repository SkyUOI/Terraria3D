using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI099-SOLARGOOP: pure vanilla AI_099 Solar Goop tests (0.2 gravity,
/// 12 px/tick fall clamp, zero-velocity early settle transition and 5-tick
/// settle expiry).
/// </summary>
[TestSuite]
public partial class Ai099SolarGoopTests
{
    private static Enemy.Ai099State Step(Enemy.Ai099State state) =>
        Enemy.StepAi099State(state);

    [TestCase]
    [RequireGodotRuntime]
    public void AirborneGravityClampRotationAndRestTransition()
    {
        // Airborne: velocity.Y -= 0.2 (Y-up), 3D state rotation maps Terraria angle.
        var state = new Enemy.Ai099State { VelocityPx = new Vector3(3f, 5f, 0f) };
        state = Step(state);
        AssertFloat(state.VelocityPx.X).IsEqual(3f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(4.8f, 0.0002f);
        AssertFloat(state.VelocityPx.Z).IsEqual(0f);
        AssertFloat(state.Rotation).IsEqualApprox(
            Mathf.Atan2(-4.8f, 3f) - Mathf.Pi / 2f, 0.0002f);
        AssertBool(state.SkipMovementThisTick).IsFalse();
        AssertBool(state.Expired).IsFalse();
        AssertFloat(state.Ai0).IsEqual(0f);

        // Terminal downward speed clamps at -12 px/tick.
        var clamped = new Enemy.Ai099State { VelocityPx = new Vector3(0f, -12f, 0f) };
        clamped = Step(clamped);
        AssertFloat(clamped.VelocityPx.Y).IsEqual(-12f);
        AssertFloat(clamped.Rotation).IsEqualApprox(0f, 0.0002f);

        // Horizontal-only velocity still has Y==0: enters settle state and skips move.
        var rest = new Enemy.Ai099State { VelocityPx = new Vector3(3f, 0f, 0f) };
        rest = Step(rest);
        AssertFloat(rest.Ai0).IsEqual(1f);
        AssertFloat(rest.Ai1).IsEqual(0f);
        AssertBool(rest.SkipMovementThisTick).IsTrue();
        AssertBool(rest.Expired).IsFalse();
        AssertFloat(rest.VelocityPx.X).IsEqual(3f);

        // First settle tick zeroes velocity and increments ai[1] to 1.
        rest = Step(rest);
        AssertFloat(rest.VelocityPx.Length()).IsEqual(0f);
        AssertFloat(rest.Ai1).IsEqual(1f);
        AssertBool(rest.SkipMovementThisTick).IsTrue();
        AssertBool(rest.Expired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GravityArcAndFiveTickSettleExpiry()
    {
        // Gravity ticks accumulate linearly: 7 -> 6.8 -> 6.6 -> ... -> 5.0.
        var arc = new Enemy.Ai099State { VelocityPx = new Vector3(0f, 7f, 0f) };
        for (int i = 0; i < 10; i++)
            arc = Step(arc);
        AssertFloat(arc.VelocityPx.Y).IsEqualApprox(5f, 0.002f);
        AssertFloat(arc.Ai0).IsEqual(0f);
        AssertBool(arc.Expired).IsFalse();

        // Negative (downward) velocity keeps falling; zero Y next tick enters settle.
        var falling = new Enemy.Ai099State { VelocityPx = new Vector3(0f, -0.1f, 0f) };
        falling = Step(falling);
        AssertFloat(falling.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0002f);
        falling.VelocityPx = new Vector3(0f, 0f, 0f);
        falling = Step(falling);
        AssertFloat(falling.Ai0).IsEqual(1f);
        AssertBool(falling.SkipMovementThisTick).IsTrue();

        // Settle waits exactly 5 ticks: ai[1]=1..4 live, 5th expires.
        for (int i = 1; i <= 4; i++)
        {
            falling = Step(falling);
            AssertFloat(falling.Ai1).IsEqual(i);
            AssertBool(falling.Expired).IsFalse();
            AssertFloat(falling.VelocityPx.Length()).IsEqual(0f);
        }
        falling = Step(falling);
        AssertFloat(falling.Ai1).IsEqual(5f);
        AssertBool(falling.Expired).IsTrue();
        AssertBool(falling.SkipMovementThisTick).IsTrue();

        // Settled Solar Goop ignores any incoming velocity and resets to zero.
        var settled = new Enemy.Ai099State
        {
            Ai0 = 1f,
            Ai1 = 2f,
            VelocityPx = new Vector3(4f, 4f, 4f),
        };
        settled = Step(settled);
        AssertFloat(settled.VelocityPx.Length()).IsEqual(0f);
        AssertFloat(settled.Ai1).IsEqual(3f);
        AssertBool(settled.Expired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NonZeroHorizontalWithGravityDoesNotExpire()
    {
        // A clean falling arc remains in ai[0]=0 for many ticks until Y hits zero.
        var state = new Enemy.Ai099State { VelocityPx = new Vector3(4f, 2f, 0f) };
        for (int i = 0; i < 5; i++)
            state = Step(state);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(1f, 0.002f);
        AssertFloat(state.VelocityPx.X).IsEqual(4f);
        AssertBool(state.SkipMovementThisTick).IsFalse();
        AssertBool(state.Expired).IsFalse();
    }
}
