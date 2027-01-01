using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VORTEX-HORNET-QUEEN: pure tests for VortexHornetQueen 426
/// (NPC.cs 12836-12846, 49529-49612, 49828-50418, 76295-76299) and
/// Projectile 581 spawn math (Utils.GetChaseResults / FactorAcceleration).
/// </summary>
[TestSuite]
public partial class Ai003VortexHornetQueenTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        bool targetValid = true, bool onFloor = false, bool moved = true,
        bool justHit = false, bool discouraged = false,
        bool dayAboveSurface = false, bool centerLos = true,
        float horizontalDistance = 300f, float verticalDelta = 0f,
        Vector3? toTarget = null, Vector3? targetVelocity = null,
        Vector2? attackJitter = null, Vector2? fireJitter = null,
        Vector2? hitboxSample = null, bool hidden = false,
        Vector3[]? neighbors = null, Vector3? targetHeading = null,
        bool aheadHeadBlocked = false)
    {
        Vector3 target = toTarget ??
            new Vector3(horizontalDistance, verticalDelta, 0f);
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            AheadHeadBlocked = aheadHeadBlocked,
            HorizontalDistanceToTargetPx = horizontalDistance,
            VerticalCenterDeltaPx = verticalDelta,
            TargetCenterDistancePx = target.Length(),
            ExpertMode = false,
            LifeFraction = 1f,
            VortexHornetCenterLineOfSight = centerLos,
            VortexHornetNeighborDeltasPx = neighbors,
            ToTargetCenterPx = target,
            TargetVelocityPx = targetVelocity ?? Vector3.Zero,
            VortexHornetQueenAttackJitterPx = attackJitter ?? Vector2.Zero,
            VortexHornetQueenFireJitterPx = fireJitter ?? Vector2.Zero,
            VortexHornetQueenHitboxSamplePx = hitboxSample ?? Vector2.Zero,
            VortexHornetQueenTargetHidden = hidden,
        };
    }

    private static Enemy.Ai003FighterState StepQ(
        Enemy.Ai003FighterState state, Enemy.Ai003FighterContext ctx,
        bool justHit = false) =>
        LunarEnemy.StepLunarAi003HornetQueenTick(state, in ctx, justHit);

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileBusyDayBehaviorAndQueenGravityIntegration()
    {
        foreach (string id in new[] { "VortexHornetQueen", "LunarEnemy_426" })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(4f);
            AssertFloat(alias.AccelPx).IsEqual(0.6f);
            AssertFloat(alias.Drag).IsEqual(0.95f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsFalse();
            AssertBool(alias.HasVortexHornetQueen).IsTrue();
            AssertBool(alias.HasMartianBusyAction).IsTrue();
            AssertBool(alias.SkipStuckWhileAttacking).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        var profile = Enemy.ResolveAi003FighterProfile("VortexHornetQueen");

        // Day-discouraged idle (ai2==0): DespawnEncouraged set, stuck counts.
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile,
            Ctx(onFloor: true, moved: false, discouraged: true,
                dayAboveSurface: true, targetValid: true, centerLos: true,
                hidden: true));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();
        AssertFloat(dayIdle.Ai3).IsEqual(6f);

        // Busy action (ai2>0): skips day despawn/idle and stuck counter.
        var dayBusy = Enemy.StepAi003FighterState(
            State(ai1: 10f, ai2: 1f, ai3: 5f), profile,
            Ctx(onFloor: true, moved: false, discouraged: true,
                dayAboveSurface: true, targetValid: true, centerLos: true,
                hidden: true));
        AssertBool(dayBusy.DespawnEncouraged).IsFalse();
        AssertFloat(dayBusy.Ai2).IsEqual(1f);
        AssertFloat(dayBusy.Ai1).IsEqual(9f);
        AssertFloat(dayBusy.Ai3).IsEqual(5f);

        // Speed branch (only ai2<=0): 0 -> +.6, overspeed 5 on ground *0.95.
        var speedUp = StepQ(
            State(), Ctx(targetValid: false, centerLos: false, hidden: true));
        AssertFloat(speedUp.VelocityPx.X).IsEqualApprox(0.6f, 0.001f);
        var overGround = StepQ(
            State(velocity: new Vector3(5f, 0f, 0f)),
            Ctx(onFloor: true, targetValid: false, centerLos: false,
                hidden: true));
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(4.75f, 0.001f);
        var overAir = StepQ(
            State(velocity: new Vector3(5f, 1f, 0f)),
            Ctx(onFloor: false, targetValid: false, centerLos: false,
                hidden: true));
        AssertFloat(overAir.VelocityPx.X).IsEqualApprox(5f, 0.001f);

        // Gravity integration: type 426 always uses .1 / maxFall 3.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -2.95f, 0f)), profile,
            Ctx(onFloor: false, targetValid: false, centerLos: false,
                hidden: true));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-3f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.6f, 0.0001f);

        // Jump target gate is >131px above center; grounded jump -> gravity .1.
        var jump = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(onFloor: true, centerLos: true, toTarget: new Vector3(0f, 131.1f, 0f),
                horizontalDistance: 0f, verticalDelta: 131.1f, hidden: true));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(5.9f, 0.001f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(0.6f, 0.001f);

        var atBoundary = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(onFloor: true, centerLos: true, toTarget: new Vector3(0f, 131f, 0f),
                horizontalDistance: 0f, verticalDelta: 131f, hidden: true));
        AssertBool(atBoundary.JumpedThisTick).IsFalse();
        AssertFloat(atBoundary.VelocityPx.Y).IsEqual(0f);

        // Midair velocity.Y==0 trigger: flag scan zeroes upward velocity, then
        // hover gravity .1 gives -0.1.
        var airTrigger = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(onFloor: false, centerLos: true,
                toTarget: new Vector3(0f, 132f, 0f),
                horizontalDistance: 0f, verticalDelta: 132f, hidden: true));
        AssertBool(airTrigger.JumpedThisTick).IsTrue();
        AssertFloat(airTrigger.VelocityPx.Y).IsEqualApprox(-0.1f, 0.001f);

        // Normal grounded obstacle jumps still apply outside busy attack.
        var obstacle = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(onFloor: true, aheadHeadBlocked: true, hidden: true));
        AssertBool(obstacle.JumpedThisTick).IsTrue();
        AssertFloat(obstacle.VelocityPx.Y).IsGreater(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HoverFallDampSteeringJumpNeighborSeparation()
    {
        // ai1>0 && falling: screen velocity.Y *= .85 (Godot Y negative).
        var damp = StepQ(
            State(ai1: 10f, ai2: 1f, velocity: new Vector3(0f, -2f, 0f)),
            Ctx(targetValid: false, centerLos: false));
        AssertFloat(damp.VelocityPx.Y).IsEqualApprox(-1.7f, 0.0001f);
        AssertFloat(damp.Ai1).IsEqual(9f);
        AssertFloat(damp.Ai2).IsEqual(1f);

        var noDamp = StepQ(
            State(ai1: 0f, velocity: new Vector3(0f, -2f, 0f)),
            Ctx(targetValid: false, centerLos: false, hidden: true));
        AssertFloat(noDamp.VelocityPx.Y).IsEqualApprox(-2f, 0.0001f);

        // Hover horizontal steering while attack active (ai2=1, ai1=10):
        // special steering first, then attack decay velocity.X *= .9.
        var tooFar = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(4f, 1f, 0f)),
            Ctx(toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f, centerLos: true));
        AssertFloat(tooFar.VelocityPx.X).IsEqualApprox(3.78f, 0.0001f);
        AssertFloat(tooFar.VelocityPx.Y).IsEqualApprox(1f, 0.0001f);

        var tooClose = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(4f, 1f, 0f)),
            Ctx(toTarget: new Vector3(100f, 0f, 0f),
                horizontalDistance: 100f, centerLos: true));
        AssertFloat(tooClose.VelocityPx.X).IsEqualApprox(3.348f, 0.0001f);

        var movingAway = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(-2f, 1f, 0f)),
            Ctx(toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f, centerLos: true));
        AssertFloat(movingAway.VelocityPx.X).IsEqualApprox(-1.584f, 0.0001f);

        var clamp = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(10f, 1f, 0f)),
            Ctx(toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f, centerLos: true));
        AssertFloat(clamp.VelocityPx.X).IsEqualApprox(5.4f, 0.0001f);

        // Grounded jump trigger >131px + LOS; hidden blocks attack restart.
        var jump = StepQ(
            State(), Ctx(onFloor: true, centerLos: true,
                toTarget: new Vector3(0f, 131.1f, 0f),
                horizontalDistance: 0f, verticalDelta: 131.1f, hidden: true));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqual(6f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(0.6f, 0.001f);

        var boundary = StepQ(
            State(), Ctx(onFloor: true, centerLos: true,
                toTarget: new Vector3(0f, 131f, 0f),
                horizontalDistance: 0f, verticalDelta: 131f, hidden: true));
        AssertBool(boundary.JumpedThisTick).IsFalse();
        AssertFloat(boundary.VelocityPx.Y).IsEqual(0f);

        var noLos = StepQ(
            State(), Ctx(onFloor: true, centerLos: false,
                toTarget: new Vector3(0f, 200f, 0f),
                horizontalDistance: 0f, verticalDelta: 200f, hidden: true));
        AssertBool(noLos.JumpedThisTick).IsFalse();

        var airTrigger = StepQ(
            State(), Ctx(onFloor: false, centerLos: true,
                toTarget: new Vector3(0f, 200f, 0f),
                horizontalDistance: 0f, verticalDelta: 200f, hidden: true));
        AssertBool(airTrigger.JumpedThisTick).IsTrue();
        AssertFloat(airTrigger.VelocityPx.Y).IsEqual(0f);

        // Neighbor separation: width 50, +-0.1; then attack decay x.9 on X.
        var sepNear = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(0f, 1f, 0f)),
            Ctx(targetValid: false, centerLos: false,
                neighbors: new[] { new Vector3(20f, -10f, 0f) }));
        AssertFloat(sepNear.VelocityPx.X).IsEqualApprox(-0.09f, 0.0001f);
        AssertFloat(sepNear.VelocityPx.Y).IsEqualApprox(1.1f, 0.0001f);

        var sepFar = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(0f, 1f, 0f)),
            Ctx(targetValid: false, centerLos: false,
                neighbors: new[] { new Vector3(20f, -30f, 0f) }));
        AssertFloat(sepFar.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(sepFar.VelocityPx.Y).IsEqualApprox(1f, 0.0001f);

        var sepAbove = StepQ(
            State(ai2: 1f, ai1: 10f, velocity: new Vector3(0f, 1f, 0f)),
            Ctx(targetValid: false, centerLos: false,
                neighbors: new[] { new Vector3(0f, 10f, 0f) }));
        AssertFloat(sepAbove.VelocityPx.X).IsEqualApprox(0.09f, 0.0001f);
        AssertFloat(sepAbove.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackStartDirectionCodesTimerAndFireProjectileMath()
    {
        // Start: LOS, visible, aim raw length <700 -> velocity*.5, ai1=60.
        var start = StepQ(
            State(velocity: new Vector3(4f, 0f, 0f)),
            Ctx(toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
                centerLos: true, hidden: false));
        AssertFloat(start.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertFloat(start.Ai1).IsEqual(60f);
        AssertFloat(start.Ai2).IsEqual(3f);
        AssertBool(start.VortexHornetQueenShotTriggered).IsFalse();

        var hidden = StepQ(
            State(velocity: new Vector3(4f, 0f, 0f)),
            Ctx(toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
                centerLos: true, hidden: true));
        AssertFloat(hidden.Ai1).IsEqual(0f);
        AssertFloat(hidden.Ai2).IsEqual(0f);
        AssertFloat(hidden.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        var noLos = StepQ(
            State(velocity: new Vector3(4f, 0f, 0f)),
            Ctx(toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
                centerLos: false, hidden: false));
        AssertFloat(noLos.Ai1).IsEqual(0f);
        AssertFloat(noLos.Ai2).IsEqual(0f);

        var far = StepQ(
            State(velocity: new Vector3(4f, 0f, 0f)),
            Ctx(toTarget: new Vector3(700f, 0f, 0f), horizontalDistance: 700f,
                centerLos: true, hidden: false));
        AssertFloat(far.Ai1).IsEqual(0f);
        AssertFloat(far.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // Direction codes: 5 up, 1 down, 2 down-diag, 4 up-diag.
        var codeUp = StepQ(State(), Ctx(targetHeading: Vector3.Up,
            toTarget: new Vector3(0f, 300f, 0f), horizontalDistance: 0f,
            verticalDelta: 300f, centerLos: true));
        AssertFloat(codeUp.Ai2).IsEqual(5f);
        var codeDown = StepQ(State(), Ctx(targetHeading: Vector3.Down,
            toTarget: new Vector3(0f, -300f, 0f), horizontalDistance: 0f,
            verticalDelta: -300f, centerLos: true));
        AssertFloat(codeDown.Ai2).IsEqual(1f);
        var codeDownDiag = StepQ(State(),
            Ctx(toTarget: new Vector3(300f, -300f, 0f),
                horizontalDistance: 300f, verticalDelta: -300f,
                centerLos: true));
        AssertFloat(codeDownDiag.Ai2).IsEqual(2f);
        var codeUpDiag = StepQ(State(),
            Ctx(toTarget: new Vector3(300f, 300f, 0f),
                horizontalDistance: 300f, verticalDelta: 300f,
                centerLos: true));
        AssertFloat(codeUpDiag.Ai2).IsEqual(4f);

        // Fire tick ai1 60 -> 59 with stationary target: chase interception
        // math overwrites base aim; verify against vanilla formulas.
        var fireState = State(ai1: 60f, ai2: 3f,
            velocity: new Vector3(2f, 0f, 0f));
        var fireCtx = Ctx(toTarget: new Vector3(300f, 0f, 0f),
            horizontalDistance: 300f, centerLos: true, hidden: false);
        var fire = StepQ(fireState, fireCtx);
        AssertBool(fire.VortexHornetQueenShotTriggered).IsTrue();
        AssertFloat(fire.Ai1).IsEqual(59f);
        AssertFloat(fire.Ai2).IsEqual(3f);
        AssertFloat(fire.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);

        const float muzzleFwd = 2f;
        const float muzzleUp = 12f;
        float chaserDx = 300f - muzzleFwd;
        float chaserDy = -muzzleUp;
        float chaseDist = MathF.Sqrt(chaserDx * chaserDx + chaserDy * chaserDy);
        float chaseTime = chaseDist / 7f;
        float chaseVx = chaserDx / chaseTime;
        float chaseVy = chaserDy / chaseTime;
        float accelerationTicks = MathF.Max(0f, chaseTime - 15f);
        float descent = -0.1f * (accelerationTicks * accelerationTicks) /
            (2f * chaseTime);
        float expectedVy = chaseVy - descent;
        AssertFloat(fire.VortexHornetQueenShotVelocityPx.X)
            .IsEqualApprox(chaseVx, 0.001f);
        AssertFloat(fire.VortexHornetQueenShotVelocityPx.Y)
            .IsEqualApprox(expectedVy, 0.01f);
        AssertFloat(fire.VortexHornetQueenShotOffsetPx.X)
            .IsEqualApprox(muzzleFwd + chaseVx, 0.001f);
        AssertFloat(fire.VortexHornetQueenShotOffsetPx.Y)
            .IsEqualApprox(muzzleUp + expectedVy, 0.01f);

        // No interception when runner moves away faster than projectile:
        // base aim with lead and jitter math is used instead.
        var baseCtx = Ctx(toTarget: new Vector3(300f, 0f, 0f),
            horizontalDistance: 300f, centerLos: true, hidden: false,
            targetVelocity: new Vector3(8f, 0f, 0f));
        var fireBase = StepQ(State(ai1: 60f, ai2: 3f), baseCtx);
        AssertBool(fireBase.VortexHornetQueenShotTriggered).IsTrue();
        float rawH = 298f;
        float rawV = 0f - muzzleUp + rawH * 0.1f; // lead=29.8
        float rawLen = MathF.Sqrt(rawH * rawH + rawV * rawV);
        float baseVx = rawH * 7f / rawLen;
        float baseVy = rawV * 7f / rawLen;
        AssertFloat(fireBase.VortexHornetQueenShotVelocityPx.X)
            .IsEqualApprox(baseVx, 0.001f);
        AssertFloat(fireBase.VortexHornetQueenShotVelocityPx.Y)
            .IsEqualApprox(baseVy, 0.001f);

        // Fire jitter/hitbox sample inputs flow through deterministic math.
        var jitterCtx = Ctx(toTarget: new Vector3(300f, 0f, 0f),
            horizontalDistance: 300f, centerLos: true, hidden: false,
            targetVelocity: new Vector3(8f, 0f, 0f),
            fireJitter: new Vector2(3f, -1.5f));
        var fireJitter = StepQ(State(ai1: 60f, ai2: 3f), jitterCtx);
        float jRawH = 298f + 3f;
        float jRawV = -muzzleUp + 298f * 0.1f - 1.5f;
        float jLen = MathF.Sqrt(jRawH * jRawH + jRawV * jRawV);
        AssertFloat(fireJitter.VortexHornetQueenShotVelocityPx.X)
            .IsEqualApprox(jRawH * 7f / jLen, 0.001f);
        AssertFloat(fireJitter.VortexHornetQueenShotVelocityPx.Y)
            .IsEqualApprox(jRawV * 7f / jLen, 0.001f);

        // Next attack tick decays horizontal x.9 and does not fire.
        var decay = StepQ(fire, fireCtx);
        AssertFloat(decay.Ai1).IsEqual(58f);
        AssertBool(decay.VortexHornetQueenShotTriggered).IsFalse();
        AssertFloat(decay.VelocityPx.X).IsEqualApprox(1.62f, 0.0001f);

        // justHit resets ai1=30, ai2=0, and skips speed acceleration? no:
        // attack block clears, movement branch then accelerates 3 -> 3.6.
        var hit = StepQ(
            State(ai1: 10f, ai2: 3f, velocity: new Vector3(3f, 0f, 0f)),
            Ctx(hidden: true), justHit: true);
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertBool(hit.VortexHornetQueenShotTriggered).IsFalse();
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(3.6f, 0.0001f);

        // Expire at ai1=0 clears state; can restart same tick if visible.
        var expired = StepQ(
            State(ai1: 1f, ai2: 3f), Ctx(hidden: true));
        AssertFloat(expired.Ai1).IsEqual(0f);
        AssertFloat(expired.Ai2).IsEqual(0f);
        AssertBool(expired.VortexHornetQueenShotTriggered).IsFalse();

        var restart = StepQ(
            State(ai1: 1f, ai2: 3f), Ctx(hidden: false,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f, centerLos: true));
        AssertFloat(restart.Ai1).IsEqual(60f);
        AssertFloat(restart.Ai2).IsEqual(3f);
        AssertFloat(restart.VelocityPx.X).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChaseMathDamageKnockbackAndConstants()
    {
        AssertInt(LunarEnemy.LunarAi003HornetQueenNpcId).IsEqual(426);
        AssertFloat(LunarEnemy.LunarAi003HornetQueenBaseKnockbackResist)
            .IsEqual(0.3f);
        AssertFloat(LunarEnemy.LunarAi003HornetQueenProjectileLifeSeconds)
            .IsEqual(60f);
        AssertFloat(LunarEnemy.LunarAi003HornetQueenProjectilePixelSize)
            .IsEqual(0.03125f);
        AssertFloat(LunarEnemy.LunarAi003HornetQueenProjectileRadius)
            .IsEqual(0.2f);
        AssertString(LunarEnemy.LunarAi003HornetQueenProjectileSprite)
            .IsEqual("Projectile_581");

        // GetChaseResults cases.
        AssertBool(LunarEnemy.TryLunarAi003HornetQueenChase(
            Vector3.Zero, 7f, new Vector3(70f, 0f, 0f), Vector3.Zero,
            out Vector3 v0, out float t0)).IsTrue();
        AssertFloat(t0).IsEqualApprox(10f, 0.0001f);
        AssertFloat(v0.X).IsEqualApprox(7f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003HornetQueenChase(
            Vector3.Zero, 7f, new Vector3(100f, 0f, 0f),
            new Vector3(3f, 0f, 0f), out Vector3 v1, out float t1)).IsTrue();
        AssertFloat(t1).IsEqualApprox(25f, 0.0001f);
        AssertFloat(v1.X).IsEqualApprox(7f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003HornetQueenChase(
            Vector3.Zero, 7f, new Vector3(70f, 0f, 0f),
            new Vector3(-7f, 0f, 0f), out Vector3 v2, out float t2)).IsTrue();
        AssertFloat(t2).IsEqualApprox(5f, 0.0001f);
        AssertFloat(v2.X).IsEqualApprox(7f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003HornetQueenChase(
            Vector3.Zero, 7f, new Vector3(100f, 0f, 0f),
            new Vector3(8f, 0f, 0f), out _, out _)).IsFalse();

        AssertBool(LunarEnemy.TryLunarAi003HornetQueenChase(
            new Vector3(5f, 5f, 5f), 7f, new Vector3(5f, 5f, 5f),
            Vector3.Zero, out Vector3 v3, out float t3)).IsTrue();
        AssertFloat(t3).IsEqual(0f);
        AssertFloat(v3.Length()).IsEqual(0f);

        // FactorAcceleration: time 20, lenience 15 -> up .0625.
        AssertFloat(LunarEnemy.FactorLunarAi003HornetQueenAcceleration(
            new Vector3(7f, 0f, 0f), 20f).Y)
            .IsEqualApprox(0.0625f, 0.0001f);
        AssertFloat(LunarEnemy.FactorLunarAi003HornetQueenAcceleration(
            new Vector3(7f, 0f, 0f), 10f).Y).IsEqual(0f);
        AssertFloat(LunarEnemy.FactorLunarAi003HornetQueenAcceleration(
            new Vector3(7f, 0f, 0f), 0f).X).IsEqual(7f);

        // Shot damage: GetAttackDamage_ForProjectiles(60,45) *
        // HostileProjectileDamageMultiplier.
        AssertInt(LunarEnemy.ResolveLunarAi003HornetQueenShotDamage("Journey"))
            .IsEqual(30);
        AssertInt(LunarEnemy.ResolveLunarAi003HornetQueenShotDamage("Classic"))
            .IsEqual(60);
        AssertInt(LunarEnemy.ResolveLunarAi003HornetQueenShotDamage("Expert"))
            .IsEqual(90);
        AssertInt(LunarEnemy.ResolveLunarAi003HornetQueenShotDamage("Master"))
            .IsEqual(135);
        AssertInt(LunarEnemy.ResolveLunarAi003HornetQueenShotDamage("Legendary"))
            .IsEqual(135);

        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetQueenKnockbackResist(null))
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetQueenKnockbackResist("Expert"))
            .IsEqualApprox(0.27f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetQueenKnockbackResist("Master"))
            .IsEqualApprox(0.24f, 0.0001f);
    }
}
