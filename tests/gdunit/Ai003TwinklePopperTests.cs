using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-TWINKLE-POPPER: pure tests for Twinkle Popper 409
/// (NPC.cs 12673-12684, 48338-48380, 49828-50418, 50256-50259,
/// 50831/50854, 59352, 66131, 69742) and spawned Twinkle 410 launch math.
/// </summary>
[TestSuite]
public partial class Ai003TwinklePopperTests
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
        bool targetValid = false, bool onFloor = true, bool moved = true,
        bool justHit = false, bool dayAboveSurface = false,
        bool attackLos = false, bool hidden = false,
        float horizontalDistance = 0f, float verticalDelta = 0f,
        Vector3? toTarget = null, Vector3? targetHeading = null,
        Vector2? jitter = null,
        bool aheadHeadBlocked = false, bool aheadTorsoBlocked = false,
        bool aheadFootSolid = false, bool stepUpPossible = false,
        bool ledgeAheadNoFloor = false,
        bool targetAtOrAboveBottom = true, bool expertMode = false,
        bool expertJump = false)
    {
        Vector3 target = toTarget ??
            new Vector3(horizontalDistance, verticalDelta, 0f);
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = false,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = false,
            AheadFootSolid = aheadFootSolid,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            StepUpPossible = stepUpPossible,
            LedgeAheadNoFloor = ledgeAheadNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistance,
            VerticalCenterDeltaPx = verticalDelta,
            TargetCenterDistancePx = target.Length(),
            ExpertMode = expertMode,
            LifeFraction = 1f,
            AttackLineOfSight = attackLos,
            ToTargetCenterPx = target,
            TargetVelocityPx = Vector3.Zero,
            TwinklePopperAimJitterPx = jitter ?? Vector2.Zero,
            TwinklePopperTargetHidden = hidden,
        };
    }

    private static Enemy.Ai003FighterState StepT(
        Enemy.Ai003FighterState state, Enemy.Ai003FighterContext ctx,
        bool justHit = false) =>
        LunarEnemy.StepLunarAi003TwinklePopperTick(state, in ctx, justHit);

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileMovementFlagTimersAndGravityIntegration()
    {
        foreach (string id in new[]
                 {
                     "StardustTwinklePopper", "TwinklePopper", "LunarEnemy_409",
                 })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(2f);
            AssertFloat(alias.AccelPx).IsEqual(0.5f);
            AssertFloat(alias.Drag).IsEqual(0.8f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
            AssertBool(alias.HasTwinklePopper).IsTrue();
            AssertBool(alias.SkipStuckWhileAttacking).IsTrue();
            AssertBool(alias.SkipStuckCounter).IsFalse();
            AssertBool(alias.HasMartianBusyAction).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        var profile = Enemy.ResolveAi003FighterProfile("StardustTwinklePopper");

        // Movement 2/.5/.8 runs only while ai2<=0.
        var speed = Enemy.StepAi003FighterState(
            State(), profile, Ctx());
        AssertFloat(speed.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var maxSpeed = State();
        for (int i = 0; i < 10; i++)
            maxSpeed = Enemy.StepAi003FighterState(maxSpeed, profile, Ctx());
        AssertFloat(maxSpeed.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var overGround = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2.5f, 0f, 0f)), profile, Ctx());
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var overAir = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2.5f, 1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAir.VelocityPx.X).IsEqualApprox(2.5f, 0.0001f);
        AssertFloat(overAir.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
        var reverse = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left,
                velocity: new Vector3(-0.8f, 0f, 0f)), profile,
            Ctx(targetHeading: Vector3.Left));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-1.3f, 0.0001f);

        // Default gravity .3 / maxFall 10.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var maxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(maxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Stuck counter runs while ai2==0, is skipped while ai2>0
        // (flag10 disabled), and justHit resets ai3.
        var stuckIdle = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuckIdle.Ai3).IsEqual(6f);
        AssertFloat(stuckIdle.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var busy = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 50f,
                ai2: 3f, ai3: 5f), profile,
            Ctx(moved: false));
        AssertFloat(busy.Ai3).IsEqual(5f);
        AssertFloat(busy.Ai1).IsEqual(49f);
        AssertFloat(busy.Ai2).IsEqual(3f);
        AssertFloat(busy.VelocityPx.X).IsEqualApprox(0.45f, 0.0001f);
        var justHit = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai3: 5f), profile,
            Ctx(moved: false, justHit: true));
        AssertFloat(justHit.Ai3).IsEqual(0f);
        AssertFloat(justHit.Ai1).IsEqual(30f);
        AssertFloat(justHit.Ai2).IsEqual(0f);
        AssertFloat(justHit.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);

        // Day NotDiscouraged (case 409) and busy-action idle skip.
        var dayChase = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.Ai3).IsEqual(1f);
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();
        AssertFloat(dayIdle.Ai0).IsEqual(1f);
        var busyIdle = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai1: 50f, ai2: 3f, ai3: 60f),
            profile, Ctx(dayAboveSurface: true, moved: false));
        AssertBool(busyIdle.DespawnEncouraged).IsFalse();
        AssertFloat(busyIdle.Ai0).IsEqual(0f);
        AssertFloat(busyIdle.Ai1).IsEqual(49f);

        // Airborne active attack cleanup resets ai2/ai1 without x.9 decay
        // and falls through into the ai2<=0 movement branch.
        var airCancel = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 1f, 0f), ai1: 50f, ai2: 3f),
            profile, Ctx(onFloor: false));
        AssertFloat(airCancel.Ai1).IsEqual(0f);
        AssertFloat(airCancel.Ai2).IsEqual(0f);
        AssertFloat(airCancel.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(airCancel.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackTriggerAimDirectionCodesAndChildLaunchMath()
    {
        // Grounded visible <=700px trigger: horizontal *.5, ai1=60,
        // ai2 direction code 3.
        var trigger = StepT(
            State(velocity: new Vector3(1f, 0f, 0f)),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(trigger.Ai1).IsEqual(60f);
        AssertFloat(trigger.Ai2).IsEqual(3f);
        AssertFloat(trigger.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertBool(trigger.TwinklePopperSpawnTriggered).IsFalse();

        foreach (var blockedCtx in new[]
                 {
                     Ctx(targetValid: true, attackLos: true, hidden: true,
                         toTarget: new Vector3(300f, 0f, 0f),
                         horizontalDistance: 300f),
                     Ctx(targetValid: true, attackLos: false,
                         toTarget: new Vector3(300f, 0f, 0f),
                         horizontalDistance: 300f),
                     Ctx(targetValid: false, attackLos: true,
                         toTarget: new Vector3(300f, 0f, 0f),
                         horizontalDistance: 300f),
                     Ctx(targetValid: true, attackLos: true,
                         toTarget: new Vector3(700f, 0f, 0f),
                         horizontalDistance: 700f),
                 })
        {
            var blocked = StepT(State(), blockedCtx);
            AssertFloat(blocked.Ai1).IsEqual(0f);
            AssertFloat(blocked.Ai2).IsEqual(0f);
            AssertBool(blocked.TwinklePopperSpawnTriggered).IsFalse();
            AssertFloat(blocked.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        }
        var justInside = StepT(
            State(), Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(690f, 0f, 0f),
                horizontalDistance: 690f));
        AssertFloat(justInside.Ai1).IsEqual(60f);
        AssertFloat(justInside.Ai2).IsEqual(3f);

        var airborne = StepT(
            State(velocity: new Vector3(0.5f, 1f, 0f)),
            Ctx(targetValid: true, attackLos: true, onFloor: false,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(airborne.Ai1).IsEqual(0f);
        AssertFloat(airborne.Ai2).IsEqual(0f);
        AssertFloat(airborne.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Direction codes from raw lead+jitter aim (screen Y-down).
        var up = StepT(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(0f, 300f, 0f)));
        AssertFloat(up.Ai2).IsEqual(5f);
        var down = StepT(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(0f, -300f, 0f)));
        AssertFloat(down.Ai2).IsEqual(1f);
        var downDiag = StepT(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(200f, -300f, 0f)));
        AssertFloat(downDiag.Ai2).IsEqual(2f);
        var upDiag = StepT(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(200f, 300f, 0f)));
        AssertFloat(upDiag.Ai2).IsEqual(4f);
        var jittered = StepT(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f),
            horizontalDistance: 300f, jitter: new Vector2(0f, 300f)));
        AssertFloat(jittered.Ai1).IsEqual(60f);
        AssertFloat(jittered.Ai2).IsEqual(2f);

        // Fire tick ai1 31->30: spawns one child at parent center + Up 11px
        // with velocity flatDir*num166 + Up*(6 - num168); decay x.9.
        var fireCtx = Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f);
        var fire = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 31f, ai2: 3f),
            fireCtx);
        AssertBool(fire.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(fire.Ai1).IsEqual(30f);
        AssertFloat(fire.Ai2).IsEqual(3f);
        AssertFloat(fire.VelocityPx.X).IsEqualApprox(0.45f, 0.0001f);
        AssertFloat(fire.TwinklePopperSpawnOffsetPx.X).IsEqual(0f);
        AssertFloat(fire.TwinklePopperSpawnOffsetPx.Y)
            .IsEqualApprox(11f, 0.0001f);
        AssertFloat(fire.TwinklePopperSpawnOffsetPx.Z).IsEqual(0f);
        float aimLen = MathF.Sqrt(300f * 300f + 30f * 30f);
        float expectedHx = 300f * 4f / aimLen;
        float expectedVyScreen = -30f * 4f / aimLen;
        AssertFloat(fire.TwinklePopperSpawnVelocityPx.X)
            .IsEqualApprox(expectedHx, 0.001f);
        AssertFloat(fire.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(6f - expectedVyScreen, 0.001f);
        AssertFloat(fire.TwinklePopperSpawnVelocityPx.Z).IsEqual(0f);

        // Next tick 30->29 does not spawn and still decays x.9.
        var noFire = StepT(fire, fireCtx);
        AssertBool(noFire.TwinklePopperSpawnTriggered).IsFalse();
        AssertFloat(noFire.Ai1).IsEqual(29f);
        AssertFloat(noFire.Ai2).IsEqual(3f);
        AssertFloat(noFire.VelocityPx.X).IsEqualApprox(0.405f, 0.0001f);

        // Jittered fire recomputes aim and ai2.
        var fireJitter = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
                jitter: new Vector2(0f, 300f)));
        AssertBool(fireJitter.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(fireJitter.Ai2).IsEqual(2f);
        float jitterLen = MathF.Sqrt(300f * 300f + 270f * 270f);
        AssertFloat(fireJitter.TwinklePopperSpawnVelocityPx.X)
            .IsEqualApprox(300f * 4f / jitterLen, 0.001f);
        AssertFloat(fireJitter.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(6f - 270f * 4f / jitterLen, 0.001f);

        // Vertical targets & diagonal down-right launch velocities.
        var aboveFire = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(0f, 300f, 0f)));
        AssertBool(aboveFire.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(aboveFire.TwinklePopperSpawnVelocityPx.X).IsEqual(0f);
        AssertFloat(aboveFire.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(10f, 0.001f);
        AssertFloat(aboveFire.Ai2).IsEqual(5f);

        var belowFire = StepT(
            State(velocity: Vector3.Zero, ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(0f, -300f, 0f)));
        AssertFloat(belowFire.TwinklePopperSpawnVelocityPx.X).IsEqual(0f);
        AssertFloat(belowFire.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(2f, 0.001f);
        AssertFloat(belowFire.Ai2).IsEqual(1f);

        var diagFire = StepT(
            State(velocity: Vector3.Zero, ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(200f, -300f, 0f)));
        float diagLen = MathF.Sqrt(200f * 200f + 280f * 280f);
        AssertFloat(diagFire.TwinklePopperSpawnVelocityPx.X)
            .IsEqualApprox(200f * 4f / diagLen, 0.001f);
        AssertFloat(diagFire.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(6f - 280f * 4f / diagLen, 0.001f);
        AssertFloat(diagFire.Ai2).IsEqual(2f);

        // Zero aim vector: 0/0 fallback yields zero aim velocity, heading
        // fallback axis, launch up 6; ai2 falls into direction code 4.
        var zeroAim = StepT(
            State(velocity: Vector3.Zero, ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: Vector3.Zero));
        AssertBool(zeroAim.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(zeroAim.TwinklePopperSpawnVelocityPx.X).IsEqual(0f);
        AssertFloat(zeroAim.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(6f, 0.0001f);
        AssertFloat(zeroAim.Ai2).IsEqual(4f);

        // Left-facing local horizontal mapping with jitter X along heading.
        var leftAim = StepT(
            State(heading: Vector3.Left, velocity: Vector3.Zero,
                ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                targetHeading: Vector3.Left, toTarget: Vector3.Zero,
                jitter: new Vector2(50f, 0f)));
        AssertBool(leftAim.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(leftAim.TwinklePopperSpawnVelocityPx.X)
            .IsEqualApprox(-4f, 0.001f);
        AssertFloat(leftAim.TwinklePopperSpawnVelocityPx.Y)
            .IsEqualApprox(6f, 0.001f);
        AssertFloat(leftAim.Ai2).IsEqual(3f);

        // Airborne fire tick spawns first, then cleanup resets ai2/ai1 and
        // movement accelerates the surviving horizontal velocity.
        var airFire = StepT(
            State(velocity: new Vector3(0.5f, 1f, 0f), ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true, onFloor: false,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertBool(airFire.TwinklePopperSpawnTriggered).IsTrue();
        AssertFloat(airFire.Ai1).IsEqual(0f);
        AssertFloat(airFire.Ai2).IsEqual(0f);
        AssertFloat(airFire.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Expiry at ai1=1->0 resets then retriggers same tick (0.5->0.25).
        var retrigger = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(retrigger.Ai1).IsEqual(60f);
        AssertFloat(retrigger.Ai2).IsEqual(3f);
        AssertFloat(retrigger.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        AssertBool(retrigger.TwinklePopperSpawnTriggered).IsFalse();

        var hiddenExpire = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true, hidden: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(hiddenExpire.Ai1).IsEqual(0f);
        AssertFloat(hiddenExpire.Ai2).IsEqual(0f);
        AssertFloat(hiddenExpire.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JustHitCooldownDecayAndConstants()
    {
        // justHit on the fire tick resets ai1=30 ai2=0 before firing and
        // suppresses the spawn for 30 ticks.
        var hit = StepT(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 31f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f),
            justHit: true);
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertBool(hit.TwinklePopperSpawnTriggered).IsFalse();
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        var cooldownCtx = Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f);
        var tick = hit;
        for (int i = 0; i < 29; i++)
            tick = StepT(tick, cooldownCtx);
        AssertFloat(tick.Ai1).IsEqual(1f);
        AssertFloat(tick.Ai2).IsEqual(0f);
        AssertBool(tick.TwinklePopperSpawnTriggered).IsFalse();
        AssertFloat(tick.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var afterCooldown = StepT(tick, cooldownCtx);
        AssertFloat(afterCooldown.Ai1).IsEqual(60f);
        AssertFloat(afterCooldown.Ai2).IsEqual(3f);
        AssertFloat(afterCooldown.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertBool(afterCooldown.TwinklePopperSpawnTriggered).IsFalse();

        // Active grounded non-fire ticks decay horizontal by .9 and skip
        // the movement branch.
        var decay = StepT(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 50f, ai2: 3f),
            Ctx());
        AssertFloat(decay.Ai1).IsEqual(49f);
        AssertFloat(decay.Ai2).IsEqual(3f);
        AssertFloat(decay.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
        var decay2 = StepT(decay, Ctx());
        AssertFloat(decay2.Ai1).IsEqual(48f);
        AssertFloat(decay2.VelocityPx.X).IsEqualApprox(0.81f, 0.0001f);
        AssertFloat(decay2.Ai2).IsEqual(3f);

        AssertInt(LunarEnemy.LunarAi003TwinklePopperNpcId).IsEqual(409);
        AssertInt(LunarEnemy.LunarAi003TwinklePopperChildNpcId).IsEqual(410);
        AssertFloat(LunarEnemy.LunarAi003TwinklePopperBaseKnockbackResist)
            .IsEqual(0.4f);
        AssertFloat(LunarEnemy.LunarAi003TwinklePopperChildHeightPx)
            .IsEqual(22f);
        AssertFloat(LunarEnemy.LunarAi003TwinklePopperChildSpawnUpPx)
            .IsEqual(11f);
        AssertFloat(LunarEnemy.LunarAi003TwinklePopperChildLaunchUpPx)
            .IsEqual(6f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003TwinklePopperKnockbackResist(null))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003TwinklePopperKnockbackResist("Classic"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003TwinklePopperKnockbackResist("Expert"))
            .IsEqualApprox(0.36f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003TwinklePopperKnockbackResist("Master"))
            .IsEqualApprox(0.32f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003TwinklePopperKnockbackResist("Legendary"))
            .IsEqualApprox(0.32f, 0.0001f);
    }
}
