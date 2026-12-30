using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-PIRATEGHOST-AI122-FADE-CHASE: vanilla AI_122_PirateGhost pure state tests
/// (chase MoveTowards, 4 px/tick target velocity cap, 2/15 accel, alpha fade,
/// same-type separation under 50 px, despawn at alpha 255).
/// </summary>
[TestSuite]
public partial class PirateGhostAiTests
{
    private static PirateEnemy.PirateGhostState StepState(PirateEnemy.PirateGhostState state,
        Vector3 toTargetPx, bool targetValid = true, Vector3[]? otherOffsets = null) =>
        PirateEnemy.StepPirateGhostState(state, toTargetPx, targetValid, otherOffsets);

    [TestCase]
    [RequireGodotRuntime]
    public void ChaseTargetVelocityCappedAt4PxAndAcceleratesBy2Over15()
    {
        const float accel = 2f / 15f;

        var far = StepState(new PirateEnemy.PirateGhostState(), new Vector3(0f, 0f, -200f));
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(far.VelocityPx.Z).IsEqualApprox(-accel, 0.0001f);
        AssertBool(far.DespawnThisTick).IsFalse();

        var diagonal = new PirateEnemy.PirateGhostState { Alpha = 0f };
        for (int i = 0; i < 40; i++)
            diagonal = StepState(diagonal, new Vector3(300f, 0f, -400f));
        // length 500 => unit (0.6, 0, -0.8) * 4 = (2.4, 0, -3.2)
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Z).IsEqualApprox(-3.2f, 0.0001f);

        // 3D vertical target plane uses the same cap/accel.
        var vertical = new PirateEnemy.PirateGhostState();
        for (int i = 0; i < 40; i++)
            vertical = StepState(vertical, new Vector3(0f, 150f, 0f));
        AssertFloat(vertical.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);

        // Inside 4 px the desired velocity is the raw offset, not clamped to 4.
        var close = new PirateEnemy.PirateGhostState();
        for (int i = 0; i < 40; i++)
            close = StepState(close, new Vector3(3f, 0f, 0f));
        AssertFloat(close.VelocityPx.X).IsEqualApprox(3f, 0.0001f);

        // Alpha decreases by 5 per valid tick and clamps at 0.
        var fade = StepState(new PirateEnemy.PirateGhostState { Alpha = 12f }, Vector3.Zero);
        AssertFloat(fade.Alpha).IsEqualApprox(7f, 0.0001f);
        fade = StepState(fade, Vector3.Zero);
        AssertFloat(fade.Alpha).IsEqualApprox(2f, 0.0001f);
        fade = StepState(fade, Vector3.Zero);
        AssertFloat(fade.Alpha).IsEqualApprox(0f, 0.0001f);
        fade = StepState(fade, Vector3.Zero);
        AssertFloat(fade.Alpha).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void InvalidTargetDecaysVelocityFadesBy5AndDespawnsAt255()
    {
        var state = new PirateEnemy.PirateGhostState
        {
            VelocityPx = new Vector3(1f, 2f, 3f),
            Alpha = 0f,
        };
        state = StepState(state, Vector3.Zero, targetValid: false);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(2.7f, 0.0001f);
        AssertFloat(state.Alpha).IsEqualApprox(5f, 0.0001f);
        AssertBool(state.DespawnThisTick).IsFalse();

        for (int i = 0; i < 49; i++)
            state = StepState(state, Vector3.Zero, targetValid: false);
        AssertFloat(state.Alpha).IsEqualApprox(250f, 0.0001f);
        AssertBool(state.DespawnThisTick).IsFalse();

        state = StepState(state, Vector3.Zero, targetValid: false);
        AssertFloat(state.Alpha).IsEqualApprox(255f, 0.0001f);
        AssertBool(state.DespawnThisTick).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SameTypeSeparationWithin50PxSubtractsPushAndExtraX()
    {
        // 30 px on +X: unit (1,0,0)*0.1 push, subtracted from velocity and X again.
        var xPush = StepState(new PirateEnemy.PirateGhostState(), Vector3.Zero,
            targetValid: true, otherOffsets: new[] { new Vector3(30f, 0f, 0f) });
        AssertFloat(xPush.VelocityPx.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(xPush.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(xPush.VelocityPx.Z).IsEqualApprox(0f, 0.0001f);

        // 40 px on +Y (vertical) pushes down only on Y.
        var yPush = StepState(new PirateEnemy.PirateGhostState(), Vector3.Zero,
            targetValid: true, otherOffsets: new[] { new Vector3(0f, 40f, 0f) });
        AssertFloat(yPush.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(yPush.VelocityPx.Y).IsEqualApprox(-0.1f, 0.0001f);

        // 3D Z neighbor also pushes away.
        var zPush = StepState(new PirateEnemy.PirateGhostState(), Vector3.Zero,
            targetValid: true, otherOffsets: new[] { new Vector3(0f, 0f, 30f) });
        AssertFloat(zPush.VelocityPx.Z).IsEqualApprox(-0.1f, 0.0001f);

        // Separation uses strict < 50 px: exactly 50 (axis or diagonal 30-40-50) does nothing.
        var exact = StepState(new PirateEnemy.PirateGhostState(), Vector3.Zero,
            targetValid: true, otherOffsets: new[] { new Vector3(50f, 0f, 0f), new Vector3(30f, 40f, 0f) });
        AssertFloat(exact.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(exact.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);

        // Beyond 50 px also ignored.
        var far = StepState(new PirateEnemy.PirateGhostState(), Vector3.Zero,
            targetValid: true, otherOffsets: new[] { new Vector3(0f, 50.1f, 0f) });
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
    }
}
