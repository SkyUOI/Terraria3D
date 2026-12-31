using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI074-SOLAR-CORITE: pure vanilla AI_074 type 418 tests
/// (NPC.cs 29698-29961, SetDefaults 12958-12970).
/// </summary>
[TestSuite]
public partial class Ai074SolarCoriteTests
{
    private static LunarEnemy.LunarAi074State State(
        int ai0 = 0, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f,
        Vector3? velocity = null, Vector3? aimDir = null) => new()
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            VelocityPx = velocity ?? Vector3.Zero,
            AimHorizontalDir = aimDir ?? Vector3.Right,
        };

    private static LunarEnemy.LunarAi074Context Ctx(
        Vector3? delta = null, bool targetValid = true, bool canHit = true) => new()
        {
            ToTargetCenterPx = delta ?? new Vector3(500f, 0f, 0f),
            TargetValid = targetValid,
            CanHit = canHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ConstantsAndDifficultyKnockback()
    {
        AssertFloat(LunarEnemy.LunarAi074Pixel).IsEqual(0.03125f);
        AssertFloat(LunarEnemy.LunarAi074InitialKnockbackResist).IsEqual(0.2f);
        AssertFloat(LunarEnemy.LunarAi074NormalKnockbackMult).IsEqual(0.3f);
        AssertFloat(LunarEnemy.LunarAi074ApproachSpeedPx).IsEqual(8f);
        AssertFloat(LunarEnemy.LunarAi074WaypointUpPx).IsEqual(175f);
        AssertFloat(LunarEnemy.LunarAi074WaypointLateralPx).IsEqual(175f);
        AssertFloat(LunarEnemy.LunarAi074MinApproachDistancePx).IsEqual(80f);
        AssertFloat(LunarEnemy.LunarAi074MaxApproachDistancePx).IsEqual(600f);
        AssertInt(LunarEnemy.LunarAi074ApproachSteerDivisor).IsEqual(30);
        AssertFloat(LunarEnemy.LunarAi074LoSOverrideTicks).IsEqual(120f);
        AssertFloat(LunarEnemy.LunarAi074ConeSectorDivisor).IsEqual(8f);
        AssertFloat(LunarEnemy.LunarAi074BrakeFactor).IsEqual(0.75f);
        AssertInt(LunarEnemy.LunarAi074BrakeTicks).IsEqual(20);
        AssertFloat(LunarEnemy.LunarAi074DashSpeedPx).IsEqual(9f);
        AssertInt(LunarEnemy.LunarAi074DashMaxTicks).IsEqual(30);
        AssertFloat(LunarEnemy.LunarAi074DashAbortDistancePx).IsEqual(150f);
        AssertFloat(LunarEnemy.LunarAi074DashMinSpeedPx).IsEqual(7f);
        AssertInt(LunarEnemy.LunarAi074DashSteerDivisor).IsEqual(60);
        AssertFloat(LunarEnemy.LunarAi074DashSpeedGainPerTickPx).IsEqual(16f);
        AssertFloat(LunarEnemy.LunarAi074SlowAimSpeedPx).IsEqual(0.1f);
        AssertFloat(LunarEnemy.LunarAi074SlowAimLerp).IsEqual(0.25f);
        AssertFloat(LunarEnemy.LunarAi074RecoveryTicks).IsEqual(45f);
        AssertFloat(LunarEnemy.LunarAi074RecoveryTickStep).IsEqual(3f);
        AssertFloat(LunarEnemy.LunarAi074RecoveryVelocityDecay).IsEqual(0.95f);
        AssertFloat(LunarEnemy.LunarAi074AimJitterHalfRangePx).IsEqual(0f);

        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist("Journey"))
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist("Classic"))
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist("Expert"))
            .IsEqualApprox(0.27f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist("Master"))
            .IsEqualApprox(0.24f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist("Legendary"))
            .IsEqualApprox(0.24f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi074KnockbackResist(null))
            .IsEqualApprox(0.3f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State0ConeWaypointSteeringAndTransition()
    {
        // Target below within the PI/8 cone and 80..600 px transitions to
        // state 1: stores ai[2]/ai[3] from normalized*8 aim and heading.
        var s = LunarEnemy.StepLunarAi074State(State(),
            Ctx(new Vector3(300f, -300f, 0f)));
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.AimHorizontalDir.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(s.AimHorizontalDir.Z).IsEqualApprox(0f, 0.0001f);
        float expectedComp = (float)(300.0 / Math.Sqrt(180000.0) * 8.0);
        AssertFloat(s.Ai2).IsEqualApprox(expectedComp, 0.001f);
        AssertFloat(s.Ai3).IsEqualApprox(expectedComp, 0.001f);
        AssertFloat(s.VelocityPx.Length()).IsEqual(0f);

        // Nearly horizontal target fails the cone gate (angle < PI/8):
        // steers toward the 175px up/lateral waypoint and increments ai[3].
        s = LunarEnemy.StepLunarAi074State(State(),
            Ctx(new Vector3(300f, -10f, 0f)));
        AssertInt(s.Ai0).IsEqual(0);
        AssertFloat(s.Ai3).IsEqual(1f);
        double wlen = Math.Sqrt(125.0 * 125.0 + 165.0 * 165.0);
        AssertFloat(s.VelocityPx.X)
            .IsEqualApprox((float)(125.0 / wlen * 8.0 / 30.0), 0.001f);
        AssertFloat(s.VelocityPx.Y)
            .IsEqualApprox((float)(165.0 / wlen * 8.0 / 30.0), 0.001f);

        // CanHit false in cone/range increments the 120-tick LoS counter.
        s = LunarEnemy.StepLunarAi074State(
            State(ai3: 119f), Ctx(new Vector3(300f, -300f, 0f), canHit: false));
        AssertInt(s.Ai0).IsEqual(0);
        AssertFloat(s.Ai3).IsEqual(120f);
        double diag = Math.Sqrt(125.0 * 125.0 + 125.0 * 125.0);
        AssertFloat(s.VelocityPx.X)
            .IsEqualApprox((float)(125.0 / diag * 8.0 / 30.0), 0.001f);
        AssertFloat(s.VelocityPx.Y)
            .IsEqualApprox((float)(-125.0 / diag * 8.0 / 30.0), 0.001f);
        // ai[3] >= 120 overrides LoS and still requires the cone gate.
        s = LunarEnemy.StepLunarAi074State(
            State(ai3: 120f), Ctx(new Vector3(300f, -300f, 0f), canHit: false));
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.Ai3).IsEqualApprox(expectedComp, 0.001f);

        // Too close (<80) and too far (>600) steer; canHit true resets ai[3]
        // to 0, canHit false does not increment it there.
        var close = LunarEnemy.StepLunarAi074State(
            State(ai3: 5f), Ctx(new Vector3(40f, -40f, 0f)));
        AssertInt(close.Ai0).IsEqual(0);
        AssertFloat(close.Ai3).IsEqual(0f);
        double closeLen = Math.Sqrt(135.0 * 135.0 + 135.0 * 135.0);
        AssertFloat(close.VelocityPx.X)
            .IsEqualApprox((float)(-135.0 / closeLen * 8.0 / 30.0), 0.001f);
        AssertFloat(close.VelocityPx.Y)
            .IsEqualApprox((float)(135.0 / closeLen * 8.0 / 30.0), 0.001f);
        var closeNoLos = LunarEnemy.StepLunarAi074State(
            State(ai3: 7f), Ctx(new Vector3(40f, -40f, 0f), canHit: false));
        AssertInt(closeNoLos.Ai0).IsEqual(0);
        AssertFloat(closeNoLos.Ai3).IsEqual(7f);

        var far = LunarEnemy.StepLunarAi074State(
            State(ai3: 5f), Ctx(new Vector3(700f, -700f, 0f)));
        AssertInt(far.Ai0).IsEqual(0);
        AssertFloat(far.Ai3).IsEqual(0f);
        double flen = Math.Sqrt(525.0 * 525.0 + 525.0 * 525.0);
        AssertFloat(far.VelocityPx.X)
            .IsEqualApprox((float)(525.0 / flen * 8.0 / 30.0), 0.001f);
        AssertFloat(far.VelocityPx.Y)
            .IsEqualApprox((float)(-525.0 / flen * 8.0 / 30.0), 0.001f);

        var noLosMid = LunarEnemy.StepLunarAi074State(
            State(ai3: 10f), Ctx(new Vector3(300f, -300f, 0f), canHit: false));
        AssertFloat(noLosMid.Ai3).IsEqual(11f);
        AssertFloat(noLosMid.VelocityPx.X)
            .IsEqualApprox((float)(125.0 / diag * 8.0 / 30.0), 0.001f);

        // 3D +Z horizontal basis: transition stores components along +Z and
        // Godot Y; waypoint shifts 175px toward self along the target axis.
        var zDir = new Vector3(0f, 0f, 1f);
        s = LunarEnemy.StepLunarAi074State(State(aimDir: zDir),
            Ctx(new Vector3(0f, -300f, 400f)));
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.AimHorizontalDir.Z).IsEqualApprox(1f, 0.0001f);
        AssertFloat(s.AimHorizontalDir.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(s.Ai2).IsEqualApprox(6.4f, 0.001f);
        AssertFloat(s.Ai3).IsEqualApprox(4.8f, 0.001f);

        s = LunarEnemy.StepLunarAi074State(State(aimDir: zDir),
            Ctx(new Vector3(0f, -300f, 400f), canHit: false));
        AssertInt(s.Ai0).IsEqual(0);
        double zlen = Math.Sqrt(125.0 * 125.0 + 225.0 * 225.0);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(s.VelocityPx.Y)
            .IsEqualApprox((float)(-125.0 / zlen * 8.0 / 30.0), 0.001f);
        AssertFloat(s.VelocityPx.Z)
            .IsEqualApprox((float)(225.0 / zlen * 8.0 / 30.0), 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State1BrakeSlowAimAndDashTransition()
    {
        // Speed > 2 multiplies by 0.75 and increments ai[1].
        var s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, velocity: new Vector3(4f, 0f, 0f)),
            Ctx(new Vector3(500f, 0f, 0f)));
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.Ai1).IsEqual(1f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        // Speed <= 2 with valid target lerps velocity toward unit target *0.1
        // by 0.25 and is not multiplied by 0.75.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, velocity: new Vector3(1f, 0f, 0f)),
            Ctx(new Vector3(300f, -400f, 0f)));
        AssertFloat(s.Ai1).IsEqual(1f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.765f, 0.0005f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-0.02f, 0.0005f);

        // Target invalid: no slow-aim lerp and no brake multiply.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, velocity: new Vector3(1f, 0f, 0f)),
            Ctx(new Vector3(300f, -400f, 0f), targetValid: false));
        AssertFloat(s.Ai1).IsEqual(1f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Exactly 2 px/tick is not >2.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, velocity: new Vector3(2f, 0f, 0f)),
            Ctx(new Vector3(500f, 0f, 0f), targetValid: false));
        AssertFloat(s.VelocityPx.X).IsEqualApprox(2f, 0.0001f);

        // 19 -> ai[1] 20 transitions to state 2; aim is reconstructed from
        // AiHorizontalDir*ai2 + GodotY(-ai3), normalized*9; jitter range 0.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, ai1: 19f, ai2: 3f, ai3: 4f,
                velocity: new Vector3(10f, 0f, 0f)),
            Ctx(new Vector3(100f, -100f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(5.4f, 0.001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-7.2f, 0.001f);
        AssertFloat(s.VelocityPx.Z).IsEqualApprox(0f, 0.001f);
        AssertFloat(s.VelocityPx.Length()).IsEqualApprox(9f, 0.001f);

        // Zero aim vector falls back to horizontal direction * dash speed.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, ai1: 19f, ai2: 0f, ai3: 0f,
                velocity: new Vector3(0f, 0f, 0f),
                aimDir: new Vector3(0f, 0f, 1f)),
            Ctx(new Vector3(500f, 0f, 0f), targetValid: false));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.VelocityPx.Z).IsEqualApprox(9f, 0.001f);

        // 3D axis reconstruction.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, ai1: 19f, ai2: 3f, ai3: 4f,
                aimDir: new Vector3(0f, 0f, 1f)),
            Ctx(new Vector3(100f, -100f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-7.2f, 0.001f);
        AssertFloat(s.VelocityPx.Z).IsEqualApprox(5.4f, 0.001f);

        // Proximity never triggers an explosion/state3 because flag76=false.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 1, ai1: 18f, velocity: new Vector3(4f, 0f, 0f)),
            Ctx(new Vector3(10f, -10f, 0f)));
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.Ai1).IsEqual(19f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State2DashSteeringAbortAndState4Recovery()
    {
        // Dash steering: (velocity*59 + targetDir*(speed+16)) / 60.
        var s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 0f, velocity: new Vector3(9f, 0f, 0f)),
            Ctx(new Vector3(400f, -300f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(1f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(551f / 60f, 0.001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-15f / 60f, 0.001f);

        // 30 ticks + distance >150 + self below target (toTarget.Y>0)
        // aborts: velocity halved, type 418 enters state 4 with ai[1]=45.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 29f, velocity: new Vector3(8f, 0f, 0f)),
            Ctx(new Vector3(0f, 300f, 0f)));
        AssertInt(s.Ai0).IsEqual(4);
        AssertFloat(s.Ai1).IsEqual(45f);
        AssertFloat(s.Ai2).IsEqual(0f);
        AssertFloat(s.Ai3).IsEqual(0f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(4f, 0.001f);

        // Same timer at 30 ticks but target below (toTarget.Y<0): no abort.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 29f, velocity: new Vector3(8f, 0f, 0f)),
            Ctx(new Vector3(0f, -300f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(30f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(8f * 59f / 60f, 0.001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-24f / 60f, 0.001f);

        // Distance <=150 blocks timer abort even when below target.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 29f, velocity: new Vector3(8f, 0f, 0f)),
            Ctx(new Vector3(0f, 100f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(24f / 60f, 0.001f);

        // speed < 7 aborts immediately before 30 ticks.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 5f, velocity: new Vector3(6.9f, 0f, 0f)),
            Ctx(new Vector3(300f, 0f, 0f)));
        AssertInt(s.Ai0).IsEqual(4);
        AssertFloat(s.Ai1).IsEqual(45f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(3.45f, 0.001f);

        // Exactly 7 is not <7: steering continues.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 2, ai1: 5f, velocity: new Vector3(7f, 0f, 0f)),
            Ctx(new Vector3(300f, 0f, 0f)));
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(6f);

        // State 4: ai[1] -= 3, velocity *= 0.95; <=0 returns to state 0
        // (same tick still applies the 0.95 decay).
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 4, ai1: 45f, velocity: new Vector3(8f, -4f, 2f)),
            Ctx());
        AssertInt(s.Ai0).IsEqual(4);
        AssertFloat(s.Ai1).IsEqual(42f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(7.6f, 0.001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-3.8f, 0.001f);
        AssertFloat(s.VelocityPx.Z).IsEqualApprox(1.9f, 0.001f);

        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 4, ai1: 3f, velocity: new Vector3(4f, 0f, 0f)),
            Ctx());
        AssertInt(s.Ai0).IsEqual(0);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(3.8f, 0.001f);

        s = State(ai0: 4, ai1: 45f, velocity: new Vector3(4f, 0f, 0f));
        for (int i = 0; i < 15; i++)
            s = LunarEnemy.StepLunarAi074State(s, Ctx());
        AssertInt(s.Ai0).IsEqual(0);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(
            (float)(4.0 * Math.Pow(0.95, 15.0)), 0.001f);

        // Rotation is updated from pre-step velocity: screen-down positive
        // for downward velocity, negative for upward, clamped by mapping.
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 4, ai1: 45f, velocity: new Vector3(3f, -4f, 0f)), Ctx());
        AssertFloat(s.Rotation).IsEqualApprox(Mathf.Atan2(4f, 3f), 0.0001f);
        s = LunarEnemy.StepLunarAi074State(
            State(ai0: 4, ai1: 45f, velocity: new Vector3(3f, 4f, 0f)), Ctx());
        AssertFloat(s.Rotation).IsEqualApprox(Mathf.Atan2(-4f, 3f), 0.0001f);
    }
}
