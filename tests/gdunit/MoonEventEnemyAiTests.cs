using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-MOON-EVENT-ENEMIES-AI022-025-062-063: pure vanilla Moon event enemy
/// AIs for Poltergeist (330, AI_022), Present Mimic (341, AI_025),
/// Elf Copter (347, AI_062) and Flocko (352, AI_063).
/// </summary>
[TestSuite]
public partial class MoonEventEnemyAiTests
{
    private static int ZeroOrMin(int min, int maxExclusive) =>
        Math.Clamp(0, min, Math.Max(min, maxExclusive - 1));

    [TestCase]
    [RequireGodotRuntime]
    public void PresentMimicAi025TimersJumpArcAndNoTargetAcquire()
    {
        var state = new Enemy.MimicState
        {
            Awake = 1f,
            DepthBand = 1,
            FacingSign = 1,
            Grounded = true,
            VelocityPx = Vector3.Zero,
        };
        var targetRight = new Vector3(300f, 0f, 0f);
        // First jump waits 12 ticks (ai[1] == 0), then launches dir*3.5 / 4px.
        for (int i = 0; i < Enemy.MimicLowJumpDelayTicks - 1; i++)
        {
            state = Enemy.StepMimicState(state, targetRight, grounded: true, damaged: false,
                playerInTriggerBox: false);
            AssertBool(state.JumpedThisTick).IsFalse();
        }
        AssertFloat(state.GroundTimer).IsEqual(Enemy.MimicLowJumpDelayTicks - 1);
        state = Enemy.StepMimicState(state, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertBool(state.JumpedThisTick).IsTrue();
        AssertInt(state.JumpCycle).IsEqual(1);
        AssertFloat(state.GroundTimer).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqual(3.5f);
        AssertFloat(state.VelocityPx.Y).IsEqual(4f);

        // Landing reset: second jump waits 20 ticks (ai[1] != 0), then dir*2.5 / 8px
        // and resets ai[1] to 0.
        state.VelocityPx = Vector3.Zero;
        state.Grounded = true;
        for (int i = 0; i < Enemy.MimicHighJumpDelayTicks - 1; i++)
        {
            state = Enemy.StepMimicState(state, targetRight, grounded: true, damaged: false,
                playerInTriggerBox: false);
            AssertBool(state.JumpedThisTick).IsFalse();
        }
        AssertFloat(state.GroundTimer).IsEqual(Enemy.MimicHighJumpDelayTicks - 1);
        state = Enemy.StepMimicState(state, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertBool(state.JumpedThisTick).IsTrue();
        AssertInt(state.JumpCycle).IsEqual(0);
        AssertFloat(state.VelocityPx.X).IsEqual(2.5f);
        AssertFloat(state.VelocityPx.Y).IsEqual(8f);

        // Outside Frost Moon flag40 (no TargetClosest) keeps previous facing instead
        // of re-facing the player before the jump.
        var leftFacing = new Enemy.MimicState
        {
            Awake = 1f,
            DepthBand = 1,
            FacingSign = -1,
            Grounded = true,
            GroundTimer = Enemy.MimicLowJumpDelayTicks - 1,
        };
        leftFacing = Enemy.StepMimicState(leftFacing, targetRight, grounded: true,
            damaged: false, playerInTriggerBox: false, noTargetAcquire: true);
        AssertBool(leftFacing.JumpedThisTick).IsTrue();
        AssertInt(leftFacing.FacingSign).IsEqual(-1);
        AssertFloat(leftFacing.VelocityPx.X).IsEqual(-3.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PoltergeistAi022AnchorCycleResetIdleAndEvents()
    {
        var state = new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        };
        var toTarget = new Vector3(100f, 0f, 0f);
        // Pumpkin Moon active: positive cycle increments +1, faces target.
        state = Enemy.StepAi022State(state, toTarget, Vector3.Zero,
            Enemy.Ai022Kind.Poltergeist, eclipseActive: true, wet: false,
            collideX: false, collideY: false, oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: false, immediateSolidAhead: false, idleRandomSign: 0,
            ghostFarOrDead: false);
        AssertBool(state.IdleFlag31).IsFalse();
        AssertFloat(state.Cycle).IsEqual(1f);
        AssertInt(state.FacingSign).IsEqual(1);
        // bottom > player top override => Not NoSolidAhead (solid below).
        AssertBool(state.NoSolidAhead).IsFalse();

        // Cycle reaches 60 -> wraps to -200 and reverses velocity.
        state.Cycle = 59f;
        state.VelocityPx = new Vector3(1f, 0f, 0f);
        state = Enemy.StepAi022State(state, toTarget, Vector3.Zero,
            Enemy.Ai022Kind.Poltergeist, eclipseActive: true, wet: false,
            collideX: false, collideY: false, oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: false, immediateSolidAhead: false, idleRandomSign: 0,
            ghostFarOrDead: false);
        AssertFloat(state.Cycle).IsEqual(Enemy.Ai022CycleReset);
        AssertFloat(state.VelocityPx.X).IsLess(0f);

        // Negative Poltergeist cycle advances +0.1/tick and faces away from target.
        state.Cycle = -200f;
        state.Heading = new Vector3(1f, 0f, 0f);
        state.FacingSign = 1;
        state.VelocityPx = Vector3.Zero;
        state = Enemy.StepAi022State(state, toTarget, Vector3.Zero,
            Enemy.Ai022Kind.Poltergeist, eclipseActive: true, wet: false,
            collideX: false, collideY: false, oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: false, immediateSolidAhead: false, idleRandomSign: 0,
            ghostFarOrDead: false);
        AssertFloat(state.Cycle).IsEqualApprox(-199.9f, 0.001f);
        AssertInt(state.FacingSign).IsEqual(-1);
        AssertFloat(state.Heading.X).IsEqual(-1f);

        // Outside Pumpkin Moon: flag31 idle, randomizes zero X to +-1.5 then
        // steers by 0.1 (4 px/tick Poltergeist cap).
        var idle = new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cycle = 5f,
        };
        idle = Enemy.StepAi022State(idle, toTarget, Vector3.Zero,
            Enemy.Ai022Kind.Poltergeist, eclipseActive: false, wet: false,
            collideX: false, collideY: false, oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: false, immediateSolidAhead: false, idleRandomSign: 1,
            ghostFarOrDead: false);
        AssertBool(idle.IdleFlag31).IsTrue();
        AssertFloat(idle.Cycle).IsEqual(5f);
        AssertFloat(idle.VelocityPx.X).IsEqualApprox(1.6f, 0.0001f);

        // Vertical flag34 override: target far below -> NoSolidAhead, fall -0.1;
        // target above -> solid ahead, counter-lift +0.1.
        var fall = new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
        };
        fall = Enemy.StepAi022State(fall, new Vector3(100f, -100f, 0f), Vector3.Zero,
            Enemy.Ai022Kind.Poltergeist, eclipseActive: true, wet: false,
            collideX: false, collideY: false, oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: true, immediateSolidAhead: false, idleRandomSign: 0,
            ghostFarOrDead: false);
        AssertBool(fall.NoSolidAhead).IsTrue();
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ElfCopterAi062HoverShotTimingAimAndDayFlee()
    {
        var ctx = new MoonEventEnemy.Ai062Context
        {
            PlayerActive = true,
            PlayerDead = false,
            PlayerLeftXPx = 90f,
            PlayerTopYPx = 79f,
            PlayerCenterXPx = 100f,
            PlayerCenterYPx = 100f,
            DayTime = false,
            CanHit = true,
        };
        var state = new MoonEventEnemy.Ai062State
        {
            CenterXPx = 0f,
            CenterYPx = 100f,
            Direction = 1,
        };
        for (int i = 0; i < MoonEventEnemy.Ai062ShotDelayTicks - 1; i++)
        {
            state = MoonEventEnemy.StepAi062State(state, ctx, ZeroOrMin);
            AssertBool(state.FireArrowThisTick).IsFalse();
        }
        AssertFloat(state.LocalAi0).IsEqual(14f);
        state = MoonEventEnemy.StepAi062State(state, ctx, ZeroOrMin);
        AssertBool(state.FireArrowThisTick).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(0f);
        // Muzzle is center + direction*20, y+6 screen (center 0,100 -> 20,106).
        AssertFloat(state.ArrowOriginXPx).IsEqual(20f);
        AssertFloat(state.ArrowOriginYPx).IsEqual(106f);
        // With zero jitter, aim at player center/top 100,79 => speed exactly 10.
        float speed = MathF.Sqrt(state.ArrowVelocityXPx * state.ArrowVelocityXPx +
            state.ArrowVelocityYPx * state.ArrowVelocityYPx);
        AssertFloat(speed).IsEqualApprox(MoonEventEnemy.Ai062ShotSpeedPx, 0.001f);
        AssertFloat(state.ArrowVelocityXPx).IsGreater(0f);
        AssertFloat(state.ArrowVelocityYPx).IsLess(0f);

        // Far target (>600px): approach acceleration (vx*59 + target*7)/60.
        var farCtx = ctx;
        var far = new MoonEventEnemy.Ai062State
        {
            CenterXPx = -700f,
            CenterYPx = 100f,
            Direction = 1,
        };
        far = MoonEventEnemy.StepAi062State(far, farCtx, ZeroOrMin);
        AssertBool(far.FireArrowThisTick).IsFalse();
        AssertFloat(far.VelocityXPx).IsGreater(0f);
        AssertFloat(far.VelocityXPx).IsLess(MoonEventEnemy.Ai062TargetSpeedPx);

        // Line of sight blocked within 600px: approach instead of hover-fire.
        var blockedCtx = ctx;
        blockedCtx.CanHit = false;
        var blocked = new MoonEventEnemy.Ai062State
        {
            CenterXPx = 0f,
            CenterYPx = 100f,
            Direction = 1,
            LocalAi0 = 14f,
        };
        blocked = MoonEventEnemy.StepAi062State(blocked, blockedCtx, ZeroOrMin);
        AssertBool(blocked.FireArrowThisTick).IsFalse();
        AssertFloat(blocked.LocalAi0).IsEqual(14f);

        // Daytime: acceleration reverses (v*59 - target)/60 and EncourageDespawn.
        var dayCtx = ctx;
        dayCtx.DayTime = true;
        var day = new MoonEventEnemy.Ai062State
        {
            CenterXPx = 0f,
            CenterYPx = 100f,
            Direction = 1,
            VelocityXPx = 2f,
        };
        day = MoonEventEnemy.StepAi062State(day, dayCtx, ZeroOrMin);
        AssertBool(day.EncourageDespawn).IsTrue();
        AssertFloat(day.VelocityXPx).IsLess(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FlockoAi063ApproachSpinDayFleeAndSpinTimer()
    {
        var ctx = new MoonEventEnemy.Ai063Context
        {
            PlayerActive = true,
            PlayerDead = false,
            PlayerCenterXPx = 100f,
            PlayerCenterYPx = 100f,
            DayTime = false,
        };
        // Close range (<200px): starts/keeps 20-tick spin, freezes velocity.
        var close = new MoonEventEnemy.Ai063State
        {
            CenterXPx = 0f,
            CenterYPx = 100f,
            Direction = 1,
        };
        close = MoonEventEnemy.StepAi063State(close, ctx);
        AssertBool(close.InSpin).IsTrue();
        AssertBool(close.SpinEnteredThisTick).IsTrue();
        AssertFloat(close.Ai0).IsEqual(20f);
        AssertInt(close.Direction).IsEqual(1); // velocity.X == 0 -> direction 1
        AssertFloat(close.Rotation).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(close.VelocityXPx).IsEqual(0f);
        close = MoonEventEnemy.StepAi063State(close, ctx);
        AssertBool(close.InSpin).IsTrue();
        AssertBool(close.SpinEnteredThisTick).IsFalse();
        AssertFloat(close.Ai0).IsEqual(20f);
        AssertFloat(close.Rotation).IsEqualApprox(0.6f, 0.0001f);

        // Far approach: a[0]-- and velocity feeds toward center speed 11 with
        // nested /51, /11 (<350) and /8 (<300) weighting.
        var far = new MoonEventEnemy.Ai063State
        {
            CenterXPx = -300f,
            CenterYPx = 100f,
            Direction = 1,
        };
        far = MoonEventEnemy.StepAi063State(far, ctx);
        AssertBool(far.InSpin).IsFalse();
        AssertFloat(far.Ai0).IsEqual(-1f);
        AssertFloat(far.VelocityXPx).IsGreater(0f);
        float expectedVx = 11f * 380f / MathF.Sqrt(380f * 380f + 6f * 6f);
        expectedVx = (0f * 50f + expectedVx) / 51f;
        AssertFloat(far.VelocityXPx).IsEqualApprox(expectedVx, 0.001f);

        // Mid-range <350 then <300 applies both extra weighting passes.
        var mid = new MoonEventEnemy.Ai063State
        {
            CenterXPx = -150f,
            CenterYPx = 100f,
            Direction = 1,
        };
        mid = MoonEventEnemy.StepAi063State(mid, ctx);
        AssertBool(mid.InSpin).IsFalse();
        AssertFloat(mid.VelocityXPx).IsGreater(far.VelocityXPx);

        // Daytime flips target vector so Flocko accelerates away (negative vx here).
        var dayCtx = ctx;
        dayCtx.DayTime = true;
        var day = new MoonEventEnemy.Ai063State
        {
            CenterXPx = -300f,
            CenterYPx = 100f,
            Direction = 1,
        };
        day = MoonEventEnemy.StepAi063State(day, dayCtx);
        AssertFloat(day.VelocityXPx).IsLess(0f);
    }
}
