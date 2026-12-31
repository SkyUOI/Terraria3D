using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI074-MARTIAN-DRONE: pure vanilla AI_074 state machine for NPC 388.
/// 2D screen pixels map to a 3D vector (horizontal XZ + Godot Y-up).
/// </summary>
[TestSuite]
public partial class MartianDroneAi074Tests
{
    private static int Zero(int min, int maxExclusive) =>
        Math.Clamp(0, min, Math.Max(min, maxExclusive - 1));

    private static MartianEnemy.Ai074Context Ctx(Vector3 toTargetPx,
        bool canHit = true, bool solid = false) => new()
        {
            ToTargetCenterPx = toTargetPx,
            CanHit = canHit,
            SolidOverlap = solid,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ApproachWaypointConeGatesAndLoSOverride()
    {
        // Target directly below inside the downward cone: transition to brake,
        // storing the normalized 10 px/tick dash vector components.
        var state = new MartianEnemy.Ai074State { AimHorizontalDir = Vector3.Right };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, -500f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(1);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.Ai3).IsEqualApprox(10f, 0.0001f);
        AssertFloat(state.VelocityPx.Length()).IsEqualApprox(0f, 0.0001f);

        // Target above is outside the cone. Approach waypoint is 200 px above
        // the player: delta (0,+500) + up 200 => (0,+700) -> y=0.3333/tick.
        state = new MartianEnemy.Ai074State { AimHorizontalDir = Vector3.Right };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, 500f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(0);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(10f / 30f, 0.0001f);
        AssertFloat(state.Ai3).IsEqual(1f);

        // 3D diagonal target: horizontal 500 px, screen-down 500 px -> 45 deg
        // cone, distance 707.1 px. Dash direction (300,-500,400)/707.1 * 10.
        state = new MartianEnemy.Ai074State { AimHorizontalDir = Vector3.Right };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(300f, -500f, 400f)), Zero);
        AssertInt(state.Ai0).IsEqual(1);
        double len = Math.Sqrt(300.0 * 300.0 + 500.0 * 500.0 + 400.0 * 400.0);
        AssertFloat(state.AimHorizontalDir.X).IsEqualApprox((float)(300.0 / 500.0), 0.0001f);
        AssertFloat(state.AimHorizontalDir.Z).IsEqualApprox((float)(400.0 / 500.0), 0.0001f);
        AssertFloat(state.Ai2).IsEqualApprox((float)(500.0 / len * 10.0), 0.001f);
        AssertFloat(state.Ai3).IsEqualApprox((float)(500.0 / len * 10.0), 0.001f);

        // Blocked line of sight keeps approaching the waypoint and increments
        // the ai[3] counter; at 120 the override allows the cone transition.
        state = new MartianEnemy.Ai074State
        {
            AimHorizontalDir = Vector3.Right,
            Ai3 = 119f,
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, -500f, 0f), canHit: false), Zero);
        AssertInt(state.Ai0).IsEqual(0);
        AssertFloat(state.Ai3).IsEqual(120f);
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, -500f, 0f), canHit: false), Zero);
        AssertInt(state.Ai0).IsEqual(1);

        // Beyond 750 px: steer toward waypoint but do not increment ai[3].
        state = new MartianEnemy.Ai074State { AimHorizontalDir = Vector3.Right };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, -800f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(0);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-10f / 30f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BrakeTicksAndJitteredDashVelocity()
    {
        // Brake multiplies all components by 0.95 and fires on ai[1] >= 30.
        var state = new MartianEnemy.Ai074State
        {
            Ai0 = 1,
            Ai1 = 29f,
            Ai2 = 10f,
            Ai3 = 0f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(10f, 4f, 0f),
        };
        state = MartianEnemy.StepAi074State(state, Ctx(new Vector3(500f, 0f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(2);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(14f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.001f);
        AssertFloat(state.Rotation).IsEqualApprox((float)Math.Atan2(-4.0, 10.0), 0.001f);

        // Before fire tick: only 0.95 brake and timer increment.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 1,
            Ai1 = 10f,
            Ai2 = 10f,
            Ai3 = 0f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(10f, 4f, 0f),
        };
        state = MartianEnemy.StepAi074State(state, Ctx(new Vector3(500f, 0f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(1);
        AssertFloat(state.Ai1).IsEqual(11f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(9.5f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(3.8f, 0.001f);

        // Jitter: rand(-50,51)*0.04 on both axes before normalize * 14.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 1,
            Ai1 = 29f,
            Ai2 = 10f,
            Ai3 = 0f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = Vector3.Zero,
        };
        int call = 0;
        state = MartianEnemy.StepAi074State(state, Ctx(new Vector3(500f, 0f, 0f)),
            (min, maxExclusive) => call++ == 0 ? 50 : -50);
        double jitterLen = Math.Sqrt(12.0 * 12.0 + 2.0 * 2.0);
        AssertInt(state.Ai0).IsEqual(2);
        AssertFloat(state.VelocityPx.X).IsEqualApprox((float)(12.0 / jitterLen * 14.0), 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox((float)(2.0 / jitterLen * 14.0), 0.001f);
        AssertFloat(state.VelocityPx.Length()).IsEqualApprox(14f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DashSteeringAbortMinSpeedAndSolidCollision()
    {
        // State 2 steers 1/20 toward the target at the current speed.
        var state = new MartianEnemy.Ai074State
        {
            Ai0 = 2,
            Ai1 = 1f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(14f, 0f, 0f),
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, -300f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(2);
        AssertFloat(state.Ai1).IsEqual(2f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(13.3f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.7f, 0.001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(0f, 0.001f);

        // ai[1] >= 30, distance > 100, and player above drone aborts: state 0,
        // velocity halved.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 2,
            Ai1 = 29f,
            Ai2 = 10f,
            Ai3 = 7f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(14f, 0f, 0f),
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, 200f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(0);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(7f, 0.001f);

        // Same timer but distance <= 100 prevents abort and keeps steering.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 2,
            Ai1 = 29f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(14f, 0f, 0f),
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(0f, 80f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(2);
        AssertFloat(state.Ai1).IsEqual(30f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(13.3f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.7f, 0.001f);

        // Speed < 7 resets to approach and halves speed.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 2,
            Ai1 = 3f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(6f, 0f, 0f),
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(300f, 0f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(0);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        // Solid tile overlap during state 2 enters detonation and runs the
        // first detonation tick immediately.
        state = new MartianEnemy.Ai074State
        {
            Ai0 = 2,
            Ai1 = 5f,
            AimHorizontalDir = Vector3.Right,
            VelocityPx = new Vector3(14f, 0f, 0f),
        };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(-300f, 0f, 0f), solid: true), Zero);
        AssertInt(state.Ai0).IsEqual(3);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertBool(state.EnteredDetonationThisTick).IsTrue();
        AssertBool(state.DetonatedThisTick).IsFalse();
        AssertFloat(state.VelocityPx.Length()).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProximityDetonationThreeTickBlastAndDifficultyDamage()
    {
        // Within 64 px after approach branch -> detonation at end of same tick.
        var state = new MartianEnemy.Ai074State { AimHorizontalDir = Vector3.Right };
        state = MartianEnemy.StepAi074State(state,
            Ctx(new Vector3(30f, 0f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(3);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertBool(state.EnteredDetonationThisTick).IsTrue();
        AssertBool(state.DetonatedThisTick).IsFalse();

        state = MartianEnemy.StepAi074State(state, Ctx(new Vector3(30f, 0f, 0f)), Zero);
        AssertInt(state.Ai0).IsEqual(3);
        AssertFloat(state.Ai1).IsEqual(2f);
        AssertBool(state.EnteredDetonationThisTick).IsFalse();
        AssertBool(state.DetonatedThisTick).IsFalse();

        state = MartianEnemy.StepAi074State(state, Ctx(new Vector3(30f, 0f, 0f)), Zero);
        AssertFloat(state.Ai1).IsEqual(3f);
        AssertBool(state.DetonatedThisTick).IsTrue();

        // GetAttackDamage_ScaledByDifficulty(80) with EnemyDamageMultiplier.
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage("Journey")).IsEqual(40);
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage("Classic")).IsEqual(80);
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage("Expert")).IsEqual(160);
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage("Master")).IsEqual(240);
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage("Legendary")).IsEqual(426);
        AssertInt(MartianEnemy.ResolveAi074DetonateDamage(null)).IsEqual(80);
    }
}
