using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-ANTLION-AI019-SANDBALL: pure vanilla Antlion AI_019 aim cone,
/// 200-tick cooldown/fire and velocity handling tests.
/// </summary>
[TestSuite]
public partial class AntlionAiTests
{
    private static Enemy.Ai019State Step(Enemy.Ai019State state, Vector3 toTargetPx,
        bool targetValid = true, bool targetAbove = true, bool canHit = true, bool inRange = true) =>
        Enemy.StepAi019State(state, toTargetPx, targetValid, targetAbove, canHit, inRange);

    [TestCase]
    [RequireGodotRuntime]
    public void AimsUpwardWithRotationClampAndCone()
    {
        // Straight above: rotation 0, aim velocity 12 px/tick up, fires immediately.
        var up = Step(default, new Vector3(0f, 100f, 0f));
        AssertFloat(up.AimVelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(up.AimVelocityPx.Y).IsEqualApprox(12f, 0.0001f);
        AssertFloat(up.RotationRadians).IsEqualApprox(0f, 0.0001f);
        AssertBool(up.AimInCone).IsTrue();
        AssertBool(up.FireThisTick).IsTrue();
        AssertFloat(up.Ai0).IsEqualApprox(200f, 0.0001f);

        // 45 degrees to the upper right: rotation +pi/4 inside cone.
        var diag = Step(new Enemy.Ai019State { Ai0 = 200f }, new Vector3(100f, 100f, 0f));
        AssertFloat(diag.RotationRadians).IsEqualApprox(Mathf.Pi / 4f, 0.0001f);
        AssertBool(diag.AimInCone).IsTrue();
        AssertFloat(diag.AimVelocityPx.X).IsEqualApprox(8.485281f, 0.001f);
        AssertFloat(diag.AimVelocityPx.Y).IsEqualApprox(8.485281f, 0.001f);

        // Nearly horizontal above target: raw rotation > 1.2 -> outside cone, clamp 0.8.
        var wide = Step(new Enemy.Ai019State { Ai0 = 200f }, new Vector3(100f, 10f, 0f));
        AssertBool(wide.AimInCone).IsFalse();
        AssertFloat(wide.RotationRadians).IsEqualApprox(0.8f, 0.0001f);
        AssertBool(wide.FireThisTick).IsFalse();

        // Target below/no target: never aims/fires.
        var below = Step(default, new Vector3(0f, 100f, 0f), targetAbove: false);
        AssertBool(below.AimInCone).IsFalse();
        AssertBool(below.FireThisTick).IsFalse();
        var invalid = Step(default, new Vector3(0f, 100f, 0f), targetValid: false);
        AssertBool(invalid.AimInCone).IsFalse();
        AssertBool(invalid.FireThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FiringDistanceUsesVanilla910By550Rectangle()
    {
        // Inside: 909 px horizontal, 549 px vertical (any Z horizontal magnitude).
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(909f, 0f, 0f))).IsTrue();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(0f, 0f, 909f))).IsTrue();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(0f, 549f, 0f))).IsTrue();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(-500f, -500f, 0f))).IsTrue();
        // Outside exact 910/550 limits: not a 900 px radius circle.
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(910f, 0f, 0f))).IsFalse();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(0f, 0f, 910f))).IsFalse();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(0f, 550f, 0f))).IsFalse();
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(920f, 0f, 0f))).IsFalse();
        // 700 px horizontal is now inside even though > old 900? (700<900); check
        // diagonal 800+300 => ~854 horizontal inside rectangle unlike radial 900? still inside.
        AssertBool(Enemy.AntlionInFiringDistancePx(new Vector3(600f, 0f, 600f))).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Cooldown200PlaysItem5At200AndFiresAgainAtZero()
    {
        var state = Step(default, new Vector3(0f, 100f, 0f));
        AssertBool(state.FireThisTick).IsTrue();
        AssertFloat(state.Ai0).IsEqualApprox(200f, 0.0001f);

        state = Step(state, new Vector3(0f, 100f, 0f));
        AssertBool(state.PlaySoundThisTick).IsTrue();
        AssertFloat(state.Ai0).IsEqualApprox(199f, 0.0001f);
        AssertBool(state.FireThisTick).IsFalse();

        for (int i = 0; i < 198; i++)
        {
            state = Step(state, new Vector3(0f, 100f, 0f));
            AssertBool(state.FireThisTick).IsFalse();
            AssertBool(state.PlaySoundThisTick).IsFalse();
        }
        AssertFloat(state.Ai0).IsEqualApprox(1f, 0.0001f);

        state = Step(state, new Vector3(0f, 100f, 0f));
        AssertBool(state.FireThisTick).IsTrue();
        AssertFloat(state.Ai0).IsEqualApprox(200f, 0.0001f);

        // No fire when LOS or firing range fails, cooldown stays ready.
        var noLos = Step(default, new Vector3(0f, 100f, 0f), canHit: false);
        AssertBool(noLos.FireThisTick).IsFalse();
        AssertFloat(noLos.Ai0).IsEqual(0f);
        var outOfRange = Step(default, new Vector3(0f, 100f, 0f), inRange: false);
        AssertBool(outOfRange.FireThisTick).IsFalse();
        AssertFloat(outOfRange.Ai0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AimingUpZeroesHorizontalVelocityAndZeroOffsetAimsZero()
    {
        var aiming = Step(new Enemy.Ai019State { Ai0 = 200f, VelocityXPx = 5f },
            new Vector3(40f, 80f, 0f));
        AssertFloat(aiming.VelocityXPx).IsEqual(0f);

        var notAiming = Step(new Enemy.Ai019State { Ai0 = 200f, VelocityXPx = 5f },
            new Vector3(40f, 80f, 0f), targetAbove: false);
        AssertFloat(notAiming.VelocityXPx).IsEqual(5f);

        var zero = Step(new Enemy.Ai019State { Ai0 = 200f }, Vector3.Zero);
        AssertFloat(zero.AimVelocityPx.Length()).IsEqual(0f);
        AssertBool(zero.AimInCone).IsFalse();
    }
}
