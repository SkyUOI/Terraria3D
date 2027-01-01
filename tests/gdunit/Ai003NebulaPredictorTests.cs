using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-NEBULA-PREDICTOR: pure tests for NebulaPredictor 424
/// (NPC.cs 12750-12761, 48338-48380, 49828-50418, 50823-50858, 59277,
/// 66122-66127, 69563) and Projectile 573 AI_102
/// (Projectile.cs 5527-5534, 28541-28745).
/// </summary>
[TestSuite]
public partial class Ai003NebulaPredictorTests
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
        float fan0 = 0f, float fan1 = 0f, float fan2 = 0f, float fan3 = 0f,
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
            NebulaPredictorAimJitterPx = jitter ?? Vector2.Zero,
            NebulaPredictorFanRoll0 = fan0,
            NebulaPredictorFanRoll1 = fan1,
            NebulaPredictorFanRoll2 = fan2,
            NebulaPredictorFanRoll3 = fan3,
            NebulaPredictorTargetHidden = hidden,
        };
    }

    private static Enemy.Ai003FighterState StepP(
        Enemy.Ai003FighterState state, Enemy.Ai003FighterContext ctx,
        bool justHit = false) =>
        LunarEnemy.StepLunarAi003PredictorTick(state, in ctx, justHit);

    private static BossHazardProjectile.Projectile573Context Ctx573(
        bool ownerValid = true, bool ownerTargetValid = true,
        Vector3? ownerDelta = null, bool closestValid = false,
        Vector3? closestDelta = null,
        float jitterX = 0f, float jitterY = 0f,
        float scaleX = 1f, float scaleY = 1f,
        Vector3? fallback = null) =>
        new()
        {
            OwnerValid = ownerValid,
            OwnerTargetValid = ownerTargetValid,
            OwnerTargetDeltaPx = ownerDelta ?? new Vector3(200f, 0f, 0f),
            ClosestTargetValid = closestValid,
            ClosestTargetDeltaPx = closestDelta ?? Vector3.Zero,
            JitterXPx = jitterX,
            JitterYScreenPx = jitterY,
            ScaleX = scaleX,
            ScaleY = scaleY,
            FallbackHeading = fallback ?? Vector3.Right,
        };

    private static BossHazardProjectile.Projectile573State State573(
        float ai0 = 0f, Vector3? velocity = null, bool fired = false) =>
        new()
        {
            Ai0 = ai0,
            Fired = fired,
            FireTriggered = false,
            VelocityPx = velocity ?? new Vector3(-0.45f, 0.1f, 0f),
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileMovementFlagTimersAndGravityIntegration()
    {
        foreach (string id in new[]
                 {
                     "NebulaPredictor", "NebulaSoldier", "LunarEnemy_424",
                 })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(1f);
            AssertFloat(alias.AccelPx).IsEqual(0.07f);
            AssertFloat(alias.Drag).IsEqual(0.8f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
            AssertBool(alias.HasNebulaPredictor).IsTrue();
            AssertBool(alias.SkipStuckWhileAttacking).IsTrue();
            AssertBool(alias.SkipStuckCounter).IsFalse();
            AssertBool(alias.HasMartianBusyAction).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        var profile = Enemy.ResolveAi003FighterProfile("NebulaPredictor");

        // Movement 1/.07/.8 runs only while ai2<=0: 0 -> +.07, cap 1,
        // overspeed on floor drags x.8; airborne overspeed is not dragged.
        var speed = Enemy.StepAi003FighterState(
            State(), profile, Ctx());
        AssertFloat(speed.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var maxSpeed = State();
        for (int i = 0; i < 20; i++)
            maxSpeed = Enemy.StepAi003FighterState(maxSpeed, profile, Ctx());
        AssertFloat(maxSpeed.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        var overGround = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.5f, 0f, 0f)), profile, Ctx());
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(1.2f, 0.0001f);
        var overAir = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.5f, 1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAir.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);
        AssertFloat(overAir.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
        var reverse = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left,
                velocity: new Vector3(-0.5f, 0f, 0f)), profile,
            Ctx(targetHeading: Vector3.Left));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.57f, 0.0001f);

        // Default gravity .3 / maxFall 10 for type 424.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var maxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(maxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Stuck counter runs while ai2==0, is skipped while ai2>0
        // (flag10 disabled), and justHit resets ai3.
        var stuckIdle = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuckIdle.Ai3).IsEqual(6f);
        AssertFloat(stuckIdle.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var busy = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 100f,
                ai2: 3f, ai3: 5f), profile,
            Ctx(moved: false));
        AssertFloat(busy.Ai3).IsEqual(5f);
        AssertFloat(busy.Ai1).IsEqual(99f);
        AssertFloat(busy.Ai2).IsEqual(3f);
        AssertFloat(busy.VelocityPx.X).IsEqualApprox(0.45f, 0.0001f);
        var justHit = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai3: 5f), profile,
            Ctx(moved: false, justHit: true));
        AssertFloat(justHit.Ai3).IsEqual(0f);
        AssertFloat(justHit.Ai1).IsEqual(30f);
        AssertFloat(justHit.Ai2).IsEqual(0f);
        AssertFloat(justHit.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Day NotDiscouraged (excluded from day-despawn list) and
        // busy-action idle skip while ai2>0.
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
            State(velocity: Vector3.Zero, ai1: 100f, ai2: 3f, ai3: 60f),
            profile, Ctx(dayAboveSurface: true, moved: false));
        AssertBool(busyIdle.DespawnEncouraged).IsFalse();
        AssertFloat(busyIdle.Ai0).IsEqual(0f);
        AssertFloat(busyIdle.Ai1).IsEqual(99f);

        // Airborne active attack cleanup resets ai2/ai1 (no x.9 decay) and
        // falls through into the ai2<=0 movement branch.
        var airCancel = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 1f, 0f), ai1: 50f, ai2: 3f),
            profile, Ctx(onFloor: false));
        AssertFloat(airCancel.Ai1).IsEqual(0f);
        AssertFloat(airCancel.Ai2).IsEqual(0f);
        AssertFloat(airCancel.VelocityPx.X).IsEqualApprox(0.57f, 0.0001f);
        AssertFloat(airCancel.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackTriggerAimGateDirectionCodesAndFireVolley()
    {
        // Grounded, visible, <=700px trigger: horizontal *.5, ai1=180,
        // ai2 direction code 3 (horizontal); no fire on trigger tick.
        var trigger = StepP(
            State(velocity: new Vector3(1f, 0f, 0f)),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(trigger.Ai1).IsEqual(180f);
        AssertFloat(trigger.Ai2).IsEqual(3f);
        AssertFloat(trigger.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertBool(trigger.NebulaPredictorShotTriggered).IsFalse();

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
            var blocked = StepP(
                State(velocity: new Vector3(1f, 0f, 0f)), blockedCtx);
            AssertFloat(blocked.Ai1).IsEqual(0f);
            AssertFloat(blocked.Ai2).IsEqual(0f);
            AssertFloat(blocked.VelocityPx.X).IsEqual(1f);
        }
        var justInside = StepP(
            State(), Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(690f, 0f, 0f),
                horizontalDistance: 690f));
        AssertFloat(justInside.Ai1).IsEqual(180f);
        AssertFloat(justInside.Ai2).IsEqual(3f);

        var airborne = StepP(
            State(velocity: new Vector3(0.5f, 1f, 0f)),
            Ctx(targetValid: true, attackLos: true, onFloor: false,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(airborne.Ai1).IsEqual(0f);
        AssertFloat(airborne.Ai2).IsEqual(0f);
        AssertFloat(airborne.VelocityPx.X).IsEqualApprox(0.57f, 0.0001f);

        // Direction codes from the jittered/lead aim vector (screen Y-down).
        var up = StepP(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(0f, 300f, 0f)));
        AssertFloat(up.Ai2).IsEqual(5f);
        var down = StepP(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(0f, -300f, 0f)));
        AssertFloat(down.Ai2).IsEqual(1f);
        var downDiag = StepP(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(200f, -300f, 0f)));
        AssertFloat(downDiag.Ai2).IsEqual(2f);
        var upDiag = StepP(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(200f, 300f, 0f)));
        AssertFloat(upDiag.Ai2).IsEqual(4f);
        var jittered = StepP(State(), Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f),
            horizontalDistance: 300f, jitter: new Vector2(0f, 300f)));
        AssertFloat(jittered.Ai1).IsEqual(180f);
        AssertFloat(jittered.Ai2).IsEqual(2f);

        // Fire tick ai1 180 -> 179: four Projectile 573 fan velocities,
        // origin heading*4 + screen-down 6, ai2 direction updated from fire
        // aim, horizontal velocity decayed x.9.
        var fireCtx = Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
            fan0: 0f, fan1: 1f, fan2: 2f, fan3: 0f);
        var fire = StepP(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 180f, ai2: 3f),
            fireCtx);
        AssertBool(fire.NebulaPredictorShotTriggered).IsTrue();
        AssertFloat(fire.Ai1).IsEqual(179f);
        AssertFloat(fire.Ai2).IsEqual(3f);
        AssertFloat(fire.VelocityPx.X).IsEqualApprox(0.45f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotOriginOffsetPx.X)
            .IsEqualApprox(4f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotOriginOffsetPx.Y)
            .IsEqualApprox(-6f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotOriginOffsetPx.Z).IsEqual(0f);
        AssertFloat(fire.NebulaPredictorShotVelocity0Px.X)
            .IsEqualApprox(-0.45f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity0Px.Y)
            .IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity1Px.X)
            .IsEqualApprox(-0.15f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity1Px.Y)
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity2Px.X)
            .IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity2Px.Y)
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity3Px.X)
            .IsEqualApprox(0.45f, 0.0001f);
        AssertFloat(fire.NebulaPredictorShotVelocity3Px.Y)
            .IsEqualApprox(0.1f, 0.0001f);

        // Next tick (179 -> 178) does not fire but still decays x.9.
        var noFire = StepP(fire, fireCtx);
        AssertBool(noFire.NebulaPredictorShotTriggered).IsFalse();
        AssertFloat(noFire.Ai1).IsEqual(178f);
        AssertFloat(noFire.Ai2).IsEqual(3f);
        AssertFloat(noFire.VelocityPx.X).IsEqualApprox(0.405f, 0.0001f);

        // Fire tick recomputes ai2 from the fresh jittered aim.
        var fireJitter = StepP(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 180f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f,
                jitter: new Vector2(0f, 300f)));
        AssertBool(fireJitter.NebulaPredictorShotTriggered).IsTrue();
        AssertFloat(fireJitter.Ai2).IsEqual(2f);

        // Airborne fire tick fires first, then cleanup resets ai2/ai1 and
        // movement accelerates the surviving horizontal velocity.
        var airFire = StepP(
            State(velocity: new Vector3(0.5f, 1f, 0f), ai1: 180f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true, onFloor: false,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f));
        AssertBool(airFire.NebulaPredictorShotTriggered).IsTrue();
        AssertFloat(airFire.Ai1).IsEqual(0f);
        AssertFloat(airFire.Ai2).IsEqual(0f);
        AssertFloat(airFire.VelocityPx.X).IsEqualApprox(0.57f, 0.0001f);

        // Expiry at ai1=1->0 resets ai2/ai1 without decay, then restarts the
        // attack immediately on the same tick (0.5 -> 0.25, ai1=180).
        var retrigger = StepP(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f));
        AssertFloat(retrigger.Ai1).IsEqual(180f);
        AssertFloat(retrigger.Ai2).IsEqual(3f);
        AssertFloat(retrigger.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        AssertBool(retrigger.NebulaPredictorShotTriggered).IsFalse();

        var hiddenExpire = StepP(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true, hidden: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f));
        AssertFloat(hiddenExpire.Ai1).IsEqual(0f);
        AssertFloat(hiddenExpire.Ai2).IsEqual(0f);
        AssertFloat(hiddenExpire.VelocityPx.X).IsEqualApprox(0.57f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JustHitCooldownAndActiveDecay()
    {
        // justHit resets ai1=30, ai2=0, suppresses the pending fire and
        // blocks retriggering for 30 ticks.
        var hit = StepP(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 180f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f),
            justHit: true);
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(0.57f, 0.0001f);
        AssertBool(hit.NebulaPredictorShotTriggered).IsFalse();

        var cooldownCtx = Ctx(targetValid: true, attackLos: true,
            toTarget: new Vector3(300f, 0f, 0f), horizontalDistance: 300f);
        var tick = hit;
        for (int i = 0; i < 29; i++)
            tick = StepP(tick, cooldownCtx);
        AssertFloat(tick.Ai1).IsEqual(1f);
        AssertFloat(tick.Ai2).IsEqual(0f);
        AssertFloat(tick.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertBool(tick.NebulaPredictorShotTriggered).IsFalse();
        var afterCooldown = StepP(tick, cooldownCtx);
        AssertFloat(afterCooldown.Ai1).IsEqual(180f);
        AssertFloat(afterCooldown.Ai2).IsEqual(3f);
        AssertFloat(afterCooldown.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertBool(afterCooldown.NebulaPredictorShotTriggered).IsFalse();

        // Active grounded non-fire ticks decay horizontal velocity by .9
        // and do not run the ai2<=0 movement acceleration.
        var decay = StepP(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 100f, ai2: 3f),
            Ctx());
        AssertFloat(decay.Ai1).IsEqual(99f);
        AssertFloat(decay.Ai2).IsEqual(3f);
        AssertFloat(decay.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
        var decay2 = StepP(decay, Ctx());
        AssertFloat(decay2.Ai1).IsEqual(98f);
        AssertFloat(decay2.VelocityPx.X).IsEqualApprox(0.81f, 0.0001f);
        AssertFloat(decay2.Ai2).IsEqual(3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile573ChargeFireTargetSelectionAndMath()
    {
        AssertFloat(BossHazardProjectile.Projectile573ChargeTicks)
            .IsEqual(90f);
        AssertFloat(BossHazardProjectile.Projectile573FireSpeedPx)
            .IsEqual(20f);

        var ctx = Ctx573(ownerValid: true, ownerTargetValid: true,
            ownerDelta: new Vector3(200f, 0f, 0f));
        var st = State573(0f, new Vector3(-0.45f, 0.1f, 0f));
        st = BossHazardProjectile.StepProjectile573State(st, in ctx);
        AssertFloat(st.Ai0).IsEqual(1f);
        AssertBool(st.Fired).IsFalse();
        AssertBool(st.FireTriggered).IsFalse();
        AssertFloat(st.VelocityPx.X).IsEqual(-0.45f);
        AssertFloat(st.VelocityPx.Y).IsEqual(0.1f);
        for (int i = 0; i < 88; i++)
            st = BossHazardProjectile.StepProjectile573State(st, in ctx);
        AssertFloat(st.Ai0).IsEqual(89f);
        AssertBool(st.Fired).IsFalse();
        AssertFloat(st.VelocityPx.X).IsEqual(-0.45f);
        st = BossHazardProjectile.StepProjectile573State(st, in ctx);
        AssertFloat(st.Ai0).IsEqual(90f);
        AssertBool(st.Fired).IsTrue();
        AssertBool(st.FireTriggered).IsTrue();
        AssertFloat(st.VelocityPx.X).IsEqualApprox(20f, 0.0001f);
        AssertFloat(st.VelocityPx.Y).IsEqual(0f);
        AssertFloat(st.VelocityPx.Z).IsEqual(0f);
        var afterFire = BossHazardProjectile.StepProjectile573State(st, in ctx);
        AssertFloat(afterFire.Ai0).IsEqual(91f);
        AssertBool(afterFire.FireTriggered).IsFalse();
        AssertBool(afterFire.Fired).IsTrue();
        AssertFloat(afterFire.VelocityPx.X).IsEqualApprox(20f, 0.0001f);

        // Vertical targets: above -> Godot +Y, below -> Godot -Y.
        var above = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: new Vector3(0f, 300f, 0f)));
        AssertBool(above.FireTriggered).IsTrue();
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(20f, 0.0001f);
        AssertFloat(above.VelocityPx.X).IsEqual(0f);
        var below = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: new Vector3(0f, -300f, 0f)));
        AssertBool(below.FireTriggered).IsTrue();
        AssertFloat(below.VelocityPx.Y).IsEqualApprox(-20f, 0.0001f);

        // Jitter + independent axis scales mapped in the local horizontal
        // target plane and screen-down -> -Godot-Y.
        var scaled = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: new Vector3(100f, 0f, 0f),
                jitterX: 20f, jitterY: -30f,
                scaleX: 1.2f, scaleY: 0.8f));
        AssertBool(scaled.FireTriggered).IsTrue();
        float rawX = (100f + 20f) * 1.2f;
        float rawUp = -(-30f * 0.8f); // rawScreenDown=-24 -> Godot +24
        float scaledLen = MathF.Sqrt(rawX * rawX + rawUp * rawUp);
        AssertFloat(scaled.VelocityPx.X)
            .IsEqualApprox(20f * rawX / scaledLen, 0.001f);
        AssertFloat(scaled.VelocityPx.Y)
            .IsEqualApprox(20f * rawUp / scaledLen, 0.001f);

        var anisotropic = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: new Vector3(100f, 100f, 0f),
                scaleX: 1.2f, scaleY: 0.8f));
        AssertBool(anisotropic.FireTriggered).IsTrue();
        float ax = 100f * 1.2f;
        float ay = 100f * 0.8f;
        float aLen = MathF.Sqrt(ax * ax + ay * ay);
        AssertFloat(anisotropic.VelocityPx.X)
            .IsEqualApprox(20f * ax / aLen, 0.001f);
        AssertFloat(anisotropic.VelocityPx.Y)
            .IsEqualApprox(20f * ay / aLen, 0.001f);

        // Zero aim vector falls back to UnitY screen-down (Godot -Y).
        var zeroAim = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: Vector3.Zero, scaleX: 1f, scaleY: 1f));
        AssertBool(zeroAim.FireTriggered).IsTrue();
        AssertFloat(zeroAim.VelocityPx.X).IsEqual(0f);
        AssertFloat(zeroAim.VelocityPx.Y).IsEqualApprox(-20f, 0.0001f);
        AssertFloat(zeroAim.VelocityPx.Z).IsEqual(0f);

        // Zero horizontal target with jitterX uses the fallback 3D heading.
        var fallback = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerDelta: Vector3.Zero, jitterX: 50f,
                fallback: new Vector3(0f, 0f, 1f)));
        AssertFloat(fallback.VelocityPx.X).IsEqual(0f);
        AssertFloat(fallback.VelocityPx.Z).IsEqualApprox(20f, 0.0001f);

        // Owner gone before tick 90 jumps ai0 to 90 and fires same tick at
        // the closest player; owner target takes priority when valid.
        var ownerGone = BossHazardProjectile.StepProjectile573State(
            State573(10f, new Vector3(0.3f, 0.1f, 0f)),
            Ctx573(ownerValid: false, ownerTargetValid: false,
                closestValid: true,
                closestDelta: new Vector3(100f, 0f, 0f)));
        AssertFloat(ownerGone.Ai0).IsEqual(90f);
        AssertBool(ownerGone.FireTriggered).IsTrue();
        AssertFloat(ownerGone.VelocityPx.X).IsEqualApprox(20f, 0.0001f);

        var ownerWins = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerValid: true, ownerTargetValid: true,
                ownerDelta: new Vector3(0f, 100f, 0f),
                closestValid: true,
                closestDelta: new Vector3(100f, 0f, 0f)));
        AssertBool(ownerWins.FireTriggered).IsTrue();
        AssertFloat(ownerWins.VelocityPx.Y).IsEqualApprox(20f, 0.0001f);
        AssertFloat(ownerWins.VelocityPx.X).IsEqual(0f);

        var fallbackClosest = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerValid: true, ownerTargetValid: false,
                closestValid: true,
                closestDelta: new Vector3(100f, 0f, 0f)));
        AssertBool(fallbackClosest.FireTriggered).IsTrue();
        AssertFloat(fallbackClosest.VelocityPx.X)
            .IsEqualApprox(20f, 0.0001f);

        var noTarget = BossHazardProjectile.StepProjectile573State(
            State573(89f), Ctx573(
                ownerValid: true, ownerTargetValid: false,
                closestValid: false));
        AssertFloat(noTarget.Ai0).IsEqual(90f);
        AssertBool(noTarget.FireTriggered).IsFalse();
        AssertBool(noTarget.Fired).IsFalse();
        AssertFloat(noTarget.VelocityPx.X).IsEqual(-0.45f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ConstantsDamageKnockbackAndAudioMapping()
    {
        AssertInt(LunarEnemy.LunarAi003PredictorNpcId).IsEqual(424);
        AssertFloat(LunarEnemy.LunarAi003PredictorBaseKnockbackResist)
            .IsEqual(0.6f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileLifeSeconds)
            .IsEqual(10f);
        AssertInt(LunarEnemy.LunarAi003PredictorProjectileTimeLeftUpdates)
            .IsEqual(600);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectilePixelSize)
            .IsEqual(0.03125f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileRadius)
            .IsEqual(0.28125f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileWidthPx)
            .IsEqual(18f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileHeightPx)
            .IsEqual(30f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileSpeedPx)
            .IsEqual(20f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileChargeTicks)
            .IsEqual(90f);
        AssertString(LunarEnemy.LunarAi003PredictorProjectileSprite)
            .IsEqual("Projectile_573");

        AssertInt(LunarEnemy.ResolveLunarAi003PredictorShotDamage("Journey"))
            .IsEqual(30);
        AssertInt(LunarEnemy.ResolveLunarAi003PredictorShotDamage("Classic"))
            .IsEqual(60);
        AssertInt(LunarEnemy.ResolveLunarAi003PredictorShotDamage("Expert"))
            .IsEqual(90);
        AssertInt(LunarEnemy.ResolveLunarAi003PredictorShotDamage("Master"))
            .IsEqual(135);
        AssertInt(LunarEnemy.ResolveLunarAi003PredictorShotDamage("Legendary"))
            .IsEqual(135);

        AssertFloat(
            LunarEnemy.ResolveLunarAi003PredictorKnockbackResist(null))
            .IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003PredictorKnockbackResist("Classic"))
            .IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003PredictorKnockbackResist("Expert"))
            .IsEqualApprox(0.54f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003PredictorKnockbackResist("Master"))
            .IsEqualApprox(0.48f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003PredictorKnockbackResist("Legendary"))
            .IsEqualApprox(0.48f, 0.0001f);

        // Projectile 573 extraUpdates=0: 20 px/tick = 37.5 world/s.
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileWorldVelocity(
            new Vector3(20f, 0f, 0f)).X).IsEqualApprox(37.5f, 0.0001f);
        AssertFloat(LunarEnemy.LunarAi003PredictorProjectileWorldVelocity(
            new Vector3(0f, -0.45f, 0f)).Y).IsEqualApprox(-0.84375f, 0.0001f);
        var fanWorld = LunarEnemy.LunarAi003PredictorProjectileWorldVelocity(
            new Vector3(0.15f, 0.5f, 0f));
        AssertFloat(fanWorld.X).IsEqualApprox(0.28125f, 0.0001f);
        AssertFloat(fanWorld.Y).IsEqualApprox(0.9375f, 0.0001f);

        // Projectile 573 has no dedicated first-tick/kill sound in vanilla.
        AssertString(BossHazardProjectile.ResolveFirstTickSpawnSound(
            "Projectile_573")).IsEqual("");
        AssertString(BossHazardProjectile.ResolveKillCue("Projectile_573"))
            .IsEqual("");
    }
}
