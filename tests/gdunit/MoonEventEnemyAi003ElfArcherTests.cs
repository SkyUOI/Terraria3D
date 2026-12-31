using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-MOON-ELFARCHER: pure vanilla AI_003 ranged Elf Archer 350
/// (110-tick cycle, fire at 55, Projectile 82 damage 45 speed 11, lead 10%,
/// +-40 jitter, 700px range/LOS, 1 px/tick walk).
/// </summary>
[TestSuite]
public partial class MoonEventEnemyAi003ElfArcherTests
{
    private static int Zero(int min, int maxExclusive) =>
        Math.Clamp(0, min, Math.Max(min, maxExclusive - 1));

    private static MoonEventEnemy.ElfArcherContext Ctx(Vector3 targetCenterPx,
        bool grounded = true, bool canHit = true, bool justHit = false) => new()
        {
            TargetValid = true,
            PlayerCenterPx = targetCenterPx,
            Grounded = grounded,
            CanHit = canHit,
            JustHit = justHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void AttackStartFireTimingLeadJitterDamageAndRangeGate()
    {
        var center = Vector3.Zero;
        var target = new Vector3(300f, 0f, 0f);
        var state = new MoonEventEnemy.ElfArcherState { FacingSign = 1 };
        state = MoonEventEnemy.StepElfArcherState(state, Ctx(target), center, Zero);
        AssertBool(state.AttackStartedThisTick).IsTrue();
        AssertInt(state.AttackDirection).IsEqual(3); // horizontal aim
        AssertFloat(state.AttackCooldown).IsEqual(110f);
        // Start of attack multiplies horizontal velocity by 0.5.
        AssertFloat(state.VelocityPx.X).IsEqual(0f);

        // Cooldown 56 decrements to 55 -> fire this tick.
        state.AttackCooldown = 56f;
        state = MoonEventEnemy.StepElfArcherState(state, Ctx(target), center, Zero);
        AssertBool(state.FireThisTick).IsTrue();
        AssertInt(state.ShotDamage).IsEqual(45);
        AssertFloat(state.AttackCooldown).IsEqual(55f);
        double len = Math.Sqrt(300.0 * 300.0 + 30.0 * 30.0);
        float vx = (float)(300.0 / len * 11.0);
        float vy = (float)(30.0 / len * 11.0);
        AssertFloat(state.ShotVelocityPx.X).IsEqualApprox(vx, 0.001f);
        AssertFloat(state.ShotVelocityPx.Y).IsEqualApprox(vy, 0.001f);
        AssertFloat(state.ShotVelocityPx.Length()).IsEqualApprox(11f, 0.001f);
        // Vanilla advances chaserPosition2 one tick before spawning.
        AssertFloat(state.ShotOriginPx.X).IsEqualApprox(vx, 0.001f);
        AssertFloat(state.ShotOriginPx.Y).IsEqualApprox(vy, 0.001f);
        AssertInt(state.AttackDirection).IsEqual(3);

        // Jitter is applied in X/Y before normalization: (300+10, 30-5).
        state = new MoonEventEnemy.ElfArcherState { FacingSign = 1 };
        state = MoonEventEnemy.StepElfArcherState(state, Ctx(target), center,
            (min, max) => max <= min ? min : min); // jitter 0
        state.AttackCooldown = 56f;
        int call = 0;
        state = MoonEventEnemy.StepElfArcherState(state, Ctx(target), center,
            (min, max) => call++ == 0 ? 10 : -5);
        double jlen = Math.Sqrt(310.0 * 310.0 + 25.0 * 25.0);
        AssertFloat(state.ShotVelocityPx.X).IsEqualApprox((float)(310.0 / jlen * 11.0), 0.001f);
        AssertFloat(state.ShotVelocityPx.Y).IsEqualApprox((float)(25.0 / jlen * 11.0), 0.001f);

        // Range >= 700 px blocks attack start and accelerates toward target.
        var far = MoonEventEnemy.StepElfArcherState(
            new MoonEventEnemy.ElfArcherState { FacingSign = 1 },
            Ctx(new Vector3(800f, 0f, 0f)), center, Zero);
        AssertBool(far.AttackStartedThisTick).IsFalse();
        AssertInt(far.AttackDirection).IsEqual(0);
        AssertFloat(far.AttackCooldown).IsEqual(0f);
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Line of sight failure blocks attack start.
        var blocked = MoonEventEnemy.StepElfArcherState(
            new MoonEventEnemy.ElfArcherState { FacingSign = 1 },
            Ctx(target, canHit: false), center, Zero);
        AssertInt(blocked.AttackDirection).IsEqual(0);
        AssertFloat(blocked.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Airborne cannot start attack.
        var air = MoonEventEnemy.StepElfArcherState(
            new MoonEventEnemy.ElfArcherState { FacingSign = 1 },
            Ctx(target, grounded: false), center, Zero);
        AssertInt(air.AttackDirection).IsEqual(0);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DrawDragCancelJustHitCooldownAndWalking()
    {
        var center = Vector3.Zero;
        var target = new Vector3(300f, 0f, 0f);
        var drawing = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            AttackDirection = 3,
            AttackCooldown = 100f,
            VelocityPx = new Vector3(0.8f, 0f, 0f),
        };
        drawing = MoonEventEnemy.StepElfArcherState(drawing, Ctx(target), center, Zero);
        AssertFloat(drawing.AttackCooldown).IsEqual(99f);
        AssertFloat(drawing.VelocityPx.X).IsEqualApprox(0.72f, 0.0001f);
        AssertInt(drawing.AttackDirection).IsEqual(3);

        // Airborne cancels attack state immediately.
        var airborne = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            AttackDirection = 3,
            AttackCooldown = 50f,
        };
        airborne = MoonEventEnemy.StepElfArcherState(airborne,
            Ctx(target, grounded: false, canHit: false), center, Zero);
        AssertInt(airborne.AttackDirection).IsEqual(0);
        AssertFloat(airborne.AttackCooldown).IsEqual(0f);

        // Expired timer resets, but out-of-range prevents immediate restart.
        var expired = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            AttackDirection = 3,
            AttackCooldown = 1f,
        };
        expired = MoonEventEnemy.StepElfArcherState(expired,
            Ctx(new Vector3(800f, 0f, 0f)), center, Zero);
        AssertInt(expired.AttackDirection).IsEqual(0);
        AssertFloat(expired.AttackCooldown).IsEqual(0f);

        // justHit sets 30-tick cooldown and clears attack; movement then runs.
        var hit = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            AttackDirection = 3,
            AttackCooldown = 50f,
        };
        hit = MoonEventEnemy.StepElfArcherState(hit,
            Ctx(target, justHit: true), center, Zero);
        AssertInt(hit.AttackDirection).IsEqual(0);
        AssertFloat(hit.AttackCooldown).IsEqual(30f);
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Walking: 0 -> +0.07; over-speed grounded skips acceleration and drags x0.8.
        var walk = new MoonEventEnemy.ElfArcherState { FacingSign = 1 };
        walk = MoonEventEnemy.StepElfArcherState(walk, Ctx(target, canHit: false),
            center, Zero);
        AssertFloat(walk.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var fast = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            VelocityPx = new Vector3(5f, 0f, 0f),
        };
        fast = MoonEventEnemy.StepElfArcherState(fast, Ctx(target, canHit: false),
            center, Zero);
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(4f, 0.001f);
        // Airborne over-speed does neither ground drag nor acceleration.
        var airFast = new MoonEventEnemy.ElfArcherState
        {
            FacingSign = 1,
            VelocityPx = new Vector3(5f, 0f, 0f),
        };
        airFast = MoonEventEnemy.StepElfArcherState(airFast,
            Ctx(target, grounded: false, canHit: false), center, Zero);
        AssertFloat(airFast.VelocityPx.X).IsEqualApprox(5f, 0.001f);
        // 3D diagonal heading projects vanilla horizontal speed onto XZ.
        var diagonal = MoonEventEnemy.StepElfArcherState(
            new MoonEventEnemy.ElfArcherState { FacingSign = 1 },
            Ctx(new Vector3(30f, 0f, 30f), canHit: false), center, Zero);
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0.049497f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Z).IsEqualApprox(0.049497f, 0.0001f);

        // Vertical target above picks direction code 5 (up).
        var upState = MoonEventEnemy.StepElfArcherState(
            new MoonEventEnemy.ElfArcherState { FacingSign = 1 },
            Ctx(new Vector3(0f, 100f, 0f)), center, Zero);
        AssertInt(upState.AttackDirection).IsEqual(5);

        // Projectile 82 hostile damage scaling per difficulty curve.
        AssertInt(MoonEventEnemy.ResolveElfArcherProjectileDamage("Journey")).IsEqual(22);
        AssertInt(MoonEventEnemy.ResolveElfArcherProjectileDamage("Classic")).IsEqual(45);
        AssertInt(MoonEventEnemy.ResolveElfArcherProjectileDamage("Expert")).IsEqual(90);
        AssertInt(MoonEventEnemy.ResolveElfArcherProjectileDamage("Master")).IsEqual(135);
        AssertInt(MoonEventEnemy.ResolveElfArcherProjectileDamage("Legendary")).IsEqual(135);
    }
}
