using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI026-HELLHOUND-HORSEMAN: pure vanilla AI_026 Moon event branches for
/// Hellhound (329) and Headless Horseman (315), plus Projectile 1001 AI_194.
/// </summary>
[TestSuite]
public partial class MoonEventEnemyAi026Tests
{
    private static Enemy.Ai026State BaseState(Vector3 velocityPx) => new()
    {
        Heading = new Vector3(1f, 0f, 0f),
        Direction = 1f,
        SpriteDirection = 1f,
        VelocityPx = velocityPx,
    };

    private static Enemy.Ai026State Step(Enemy.Ai026State state, Enemy.Ai026Kind kind,
        Vector3 toPlayerPx, bool targetValid = true, bool onFloor = true, bool wet = false,
        bool moved = true, bool justHit = false, float obstacleJump = 0f,
        bool pumpkinMoon = true, Func<float>? nextFloat = null) =>
        Enemy.StepAi026State(state, kind, toPlayerPx, targetValid, onFloor, wet, moved,
            justHit, obstacleJump, 0f, true, Vector3.Zero, pumpkinMoon, nextFloat);

    [TestCase]
    [RequireGodotRuntime]
    public void HellhoundAi026AccelerationDampingLeapAndPumpkinGate()
    {
        // Hellhound branch: 0.1 px/tick pre-accel below 3 then generic 0.07 -> 0.17.
        var state = Step(BaseState(Vector3.Zero), Enemy.Ai026Kind.Hellhound,
            new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.17f, 0.0001f);

        // Above 3 px/tick only the generic 0.07 applies.
        var fast = Step(BaseState(new Vector3(2.95f, 0f, 0f)), Enemy.Ai026Kind.Hellhound,
            new Vector3(100f, 0f, 0f));
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(3.12f, 0.0001f);

        // Wrong-way 0.9 damping, then +0.1 (below 3), then generic +0.07.
        var reverse = Step(BaseState(new Vector3(-4f, 0f, 0f)), Enemy.Ai026Kind.Hellhound,
            new Vector3(100f, 0f, 0f));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-3.43f, 0.0001f);
        AssertFloat(reverse.Ai3).IsEqualApprox(1f, 0.0001f);

        // Within 100 px at >3 px/tick toward player: screen velocity.Y -= 4 -> +4 Godot.
        var leap = Step(BaseState(new Vector3(4f, 0f, 0f)), Enemy.Ai026Kind.Hellhound,
            new Vector3(50f, 0f, 0f));
        AssertBool(leap.CloseJump).IsTrue();
        AssertFloat(leap.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);
        AssertFloat(leap.VelocityPx.X).IsEqualApprox(4.07f, 0.0001f);

        // Outside Pumpkin Moon and ai[3] < 30: EncourageDespawn(10) instead of
        // TargetClosest, preserving previous heading/direction even with target left.
        var dormant = BaseState(Vector3.Zero);
        dormant = Step(dormant, Enemy.Ai026Kind.Hellhound, new Vector3(-100f, 0f, 0f),
            pumpkinMoon: false);
        AssertBool(dormant.DespawnEncouraged).IsTrue();
        AssertFloat(dormant.Heading.X).IsEqual(1f);
        AssertFloat(dormant.Direction).IsEqual(1f);
        AssertFloat(dormant.VelocityPx.X).IsEqualApprox(0.17f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HorsemanAi026DoubleAccelOverspeedDampingAndPumpkinTimer()
    {
        // Horseman type-315 branch + generic branch both add 0.07 from rest.
        var state = Step(BaseState(Vector3.Zero), Enemy.Ai026Kind.HeadlessHorseman,
            new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.14f, 0.0002f);

        // 8 px/tick: special and generic overspeed each multiply floor velocity by .8.
        var overspeed = Step(BaseState(new Vector3(8f, 0f, 0f)),
            Enemy.Ai026Kind.HeadlessHorseman, new Vector3(100f, 0f, 0f));
        AssertFloat(overspeed.VelocityPx.X).IsEqualApprox(5.12f, 0.0002f);

        // 6.1 -> special .8 = 4.88, then generic +0.07 = 4.95.
        var slightlyFast = Step(BaseState(new Vector3(6.1f, 0f, 0f)),
            Enemy.Ai026Kind.HeadlessHorseman, new Vector3(100f, 0f, 0f));
        AssertFloat(slightlyFast.VelocityPx.X).IsEqualApprox(4.95f, 0.0005f);

        // Wrong-way 0.95 then special +0.07 then generic +0.07.
        var reverse = Step(BaseState(new Vector3(-4f, 0f, 0f)),
            Enemy.Ai026Kind.HeadlessHorseman, new Vector3(100f, 0f, 0f));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-3.66f, 0.0005f);

        // localAI0 post-increment: old 479 -> 480 (no shot); old 480 -> reset and fire.
        var timer = BaseState(new Vector3(1f, 0f, 0f)) with { LocalAi0 = 479f };
        timer = Step(timer, Enemy.Ai026Kind.HeadlessHorseman, new Vector3(100f, 0f, 0f));
        AssertBool(timer.FireHorsemanPumpkin).IsFalse();
        AssertFloat(timer.LocalAi0).IsEqual(480f);

        timer = Step(timer, Enemy.Ai026Kind.HeadlessHorseman, new Vector3(100f, 0f, 0f),
            nextFloat: () => 0.75f);
        AssertBool(timer.FireHorsemanPumpkin).IsTrue();
        AssertFloat(timer.LocalAi0).IsEqual(0f);
        // NextVector2Circular(40,40) with 0.75,0.75 -> (20,20) screen px.
        AssertFloat(timer.PumpkinOffsetXPx).IsEqualApprox(20f, 0.001f);
        AssertFloat(timer.PumpkinOffsetYPx).IsEqualApprox(20f, 0.001f);
        // Spawn captures velocity.X before this tick's acceleration (1.14 -> 1.28).
        AssertFloat(timer.PumpkinVelocityScreenXPx).IsEqualApprox(1.14f, 0.001f);
        // NextFloatDirection() with 0.75 -> +0.5 * 3 = +1.5 screen Y.
        AssertFloat(timer.PumpkinVelocityScreenYPx).IsEqualApprox(1.5f, 0.001f);

        // Invalid target still resets the timer but never spawns.
        var noTarget = BaseState(Vector3.Zero) with { LocalAi0 = 480f };
        noTarget = Step(noTarget, Enemy.Ai026Kind.HeadlessHorseman,
            new Vector3(100f, 0f, 0f), targetValid: false);
        AssertBool(noTarget.FireHorsemanPumpkin).IsFalse();
        AssertFloat(noTarget.LocalAi0).IsEqual(0f);

        // Outside Pumpkin Moon gate also applies to 315.
        var gate = Step(BaseState(Vector3.Zero), Enemy.Ai026Kind.HeadlessHorseman,
            new Vector3(-100f, 0f, 0f), pumpkinMoon: false);
        AssertBool(gate.DespawnEncouraged).IsTrue();
        AssertFloat(gate.Heading.X).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HorsemanPumpkinProjectile1001Ai194HomingClampAndFade()
    {
        var state = new BossHazardProjectile.HorsemanPumpkinState
        {
            TimeLeftTicks = 360,
            Opacity = 0f,
        };
        // Within +-30 px vertically: only X accelerates 0.4/tick cap 4.
        state = BossHazardProjectile.StepHorsemanPumpkinState(state, 100f, 29.9f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(state.VelocityYPx).IsEqual(0f);
        AssertFloat(state.Opacity).IsEqualApprox(1f / 30f, 0.0001f);
        AssertInt(state.TimeLeftTicks).IsEqual(359);

        // Y acceleration applies at |dy| >= 30 and caps at +-5; X caps at +-4.
        state = BossHazardProjectile.StepHorsemanPumpkinState(state, 100f, 30f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.4f, 0.0001f);
        state = BossHazardProjectile.StepHorsemanPumpkinState(state, 100f, -31f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(1.2f, 0.0001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0f, 0.0001f);

        var clamped = new BossHazardProjectile.HorsemanPumpkinState
        {
            VelocityXPx = 3.8f,
            VelocityYPx = 4.8f,
            TimeLeftTicks = 360,
        };
        clamped = BossHazardProjectile.StepHorsemanPumpkinState(clamped, 10f, 100f);
        AssertFloat(clamped.VelocityXPx).IsEqual(4f);
        AssertFloat(clamped.VelocityYPx).IsEqual(5f);
        clamped.VelocityXPx = -3.8f;
        clamped.VelocityYPx = -4.8f;
        clamped = BossHazardProjectile.StepHorsemanPumpkinState(clamped, -10f, -100f);
        AssertFloat(clamped.VelocityXPx).IsEqual(-4f);
        AssertFloat(clamped.VelocityYPx).IsEqual(-5f);

        // Last 6 ticks fade opacity by 0.1/tick.
        var fading = new BossHazardProjectile.HorsemanPumpkinState
        {
            TimeLeftTicks = 5,
            Opacity = 0.8f,
            VelocityXPx = 1f,
            VelocityYPx = 2f,
        };
        fading = BossHazardProjectile.StepHorsemanPumpkinState(fading, 0f, 0f);
        AssertFloat(fading.Opacity).IsEqualApprox(0.7f, 0.0001f);
        AssertInt(fading.TimeLeftTicks).IsEqual(4);
        AssertFloat(fading.Rotation).IsEqualApprox(MathF.Atan2(2f, 1f), 0.0001f);
    }
}
