using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-MARTIAN-WALKER: pure vanilla AI_003 special ranged/flag17
/// branch tests for Martian Walker 520 (NPC.cs 49828-50427).
/// </summary>
[TestSuite]
public partial class MartianWalkerAi003Tests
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
        Vector3? targetHeading = null, bool targetValid = true,
        bool onFloor = true, bool moved = true, bool justHit = false,
        float horizDist = 500f, float vertDelta = 0f,
        float targetCenterDist = 500f,
        bool martianAttackLos = false, bool martianCloseLos = false,
        int startJitterX = 0, int startJitterY = 0,
        int fireJitterX = 0, int fireJitterY = 0,
        int fireScaleX = 100, int fireScaleY = 100,
        int fireJitter2X = 0, int fireJitter2Y = 0,
        int fireScale2X = 100, int fireScale2Y = 100)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            TargetCenterDistancePx = targetCenterDist,
            MartianAttackLineOfSight = martianAttackLos,
            MartianCloseLineOfSight = martianCloseLos,
            MartianAimStartJitterXPx = startJitterX,
            MartianAimStartJitterYPx = startJitterY,
            MartianAimFireJitterXPx = fireJitterX,
            MartianAimFireJitterYPx = fireJitterY,
            MartianAimFireScaleXPercent = fireScaleX,
            MartianAimFireScaleYPercent = fireScaleY,
            MartianAimFireJitter2XPx = fireJitter2X,
            MartianAimFireJitter2YPx = fireJitter2Y,
            MartianAimFireScale2XPercent = fireScale2X,
            MartianAimFireScale2YPercent = fireScale2Y,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileFlag17MovementAndStunTimers()
    {
        var walker = Enemy.ResolveAi003FighterProfile("MartianEnemy_520");
        AssertBool(walker.Valid).IsTrue();
        AssertBool(walker.HasMartianRanged).IsTrue();
        AssertBool(walker.MartianRangedDoubleJitter).IsTrue();
        AssertBool(walker.HasMartianWalkerAim).IsTrue();
        AssertBool(walker.SkipStuckWhileAttacking).IsTrue();
        AssertBool(walker.DoorPushAllowed).IsFalse();
        AssertFloat(walker.BaseMaxSpeedPx).IsEqual(4f);
        AssertFloat(walker.AccelPx).IsEqual(1f);
        AssertFloat(walker.Drag).IsEqual(0.7f);
        AssertFloat(walker.MartianRangedFireSpeedPx).IsEqual(8f);
        AssertFloat(walker.MartianRangedCycleTicks).IsEqual(15f);
        AssertFloat(walker.MartianRangedFireTick).IsEqual(7f);
        AssertFloat(walker.MartianRangedCloseRangePx).IsEqual(400f);
        AssertFloat(walker.MartianRangedMuzzleUpPx).IsEqual(35f);

        var alias = Enemy.ResolveAi003FighterProfile("MartianWalker");
        AssertBool(alias.Valid).IsTrue();
        AssertFloat(alias.BaseMaxSpeedPx).IsEqual(4f);
        AssertFloat(alias.MartianRangedFireSpeedPx).IsEqual(8f);

        // NPC 520 SetDefaults: width 34, height 110, life 2000, defense
        // 40, damage 60; raw projectile damage 35 (outside 381..392 remap).
        var info = MartianEnemy.Info[520];
        AssertInt(info.Life).IsEqual(2000);
        AssertInt(info.Defense).IsEqual(40);
        AssertInt(info.ContactDamage).IsEqual(60);
        AssertInt(info.ShotClassic).IsEqual(35);
        AssertInt(info.ShotExpert).IsEqual(35);
        AssertFloat(info.WidthPx).IsEqual(34f);
        AssertFloat(info.HeightPx).IsEqual(110f);
        AssertInt(info.Frames).IsEqual(8);
        AssertString(info.Projectile).IsEqual("Projectile_592");

        // Idle flag17 movement branch: accelerate 1 px/tick to max 4.
        var idle = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 600f, targetCenterDist: 600f));
        AssertFloat(idle.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(idle.Ai1).IsEqual(0f);
        AssertFloat(idle.Ai2).IsEqual(0f);

        var nearMax = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(3f, 0f, 0f)), walker,
            Ctx(horizDist: 600f, targetCenterDist: 600f));
        AssertFloat(nearMax.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // Overspeed grounded drags x0.7 and skips acceleration.
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), walker,
            Ctx(horizDist: 600f, targetCenterDist: 600f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.2f, 0.0001f);

        // flag17 skips the x0.9 draw-dampening branch: while ai[2] > 0,
        // movement still accelerates 2 -> 3 rather than 2*0.9+1=2.8.
        var attacking = Enemy.StepAi003FighterState(
            State(ai1: 10f, ai2: 3f,
                velocity: new Vector3(2f, 0f, 0f)), walker,
            Ctx(horizDist: 600f, targetCenterDist: 600f));
        AssertFloat(attacking.Ai1).IsEqual(9f);
        AssertFloat(attacking.VelocityPx.X).IsEqualApprox(3f, 0.0001f);

        // Close LOS <400 px center distance resets ai[3] and forces x0.7
        // drag (flag23), which also blocks acceleration that tick.
        var close = Enemy.StepAi003FighterState(
            State(ai1: 30f, ai2: 0f, ai3: 7f,
                velocity: new Vector3(2f, 0f, 0f)), walker,
            Ctx(horizDist: 350f, targetCenterDist: 350f,
                martianCloseLos: true));
        AssertFloat(close.Ai3).IsEqual(0f);
        AssertFloat(close.VelocityPx.X).IsEqualApprox(1.4f, 0.001f);

        // Strict <400: exactly 400 px does not trigger the close branch.
        // Normal movement drops the stuck counter 7 -> 6 (speed > 0.9).
        var at400 = Enemy.StepAi003FighterState(
            State(ai1: 30f, ai2: 0f, ai3: 7f,
                velocity: new Vector3(2f, 0f, 0f)), walker,
            Ctx(horizDist: 400f, targetCenterDist: 400f,
                martianCloseLos: true));
        AssertFloat(at400.Ai3).IsEqual(6f);
        AssertFloat(at400.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        // justHit resets ai[1] and ai[2] after the decrement.
        var hit = Enemy.StepAi003FighterState(
            State(ai1: 10f, ai2: 3f), walker,
            Ctx(horizDist: 600f, targetCenterDist: 600f, justHit: true));
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertBool(hit.ShotTriggered).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartAttackLeadJitterRangeAndDirectionCodes()
    {
        var walker = Enemy.ResolveAi003FighterProfile("MartianEnemy_520");

        // Start attack from center: dx=300, 10% upward lead -> ay=-30,
        // direction 3, ai[1]=15; velocity 4 halved to 2 then +1 accel = 3.
        var s = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 0f, 0f)), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(s.Ai2).IsEqual(3f);
        AssertFloat(s.Ai1).IsEqual(15f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(3f, 0.0001f);
        AssertBool(s.ShotTriggered).IsFalse();

        // No LOS blocks the start attack.
        var noLos = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(noLos.Ai1).IsEqual(0f);
        AssertFloat(noLos.Ai2).IsEqual(0f);
        AssertFloat(noLos.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Airborne (velocity.Y != 0) blocks start attack.
        var air = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 1f, 0f)), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true, onFloor: false));
        AssertFloat(air.Ai1).IsEqual(0f);
        AssertFloat(air.Ai2).IsEqual(0f);

        // Range check uses the jittered+lead vector and strict <700.
        // 697 horiz -> sqrt(697^2 + 69.7^2) = 700.47 > 700 blocked.
        var blocked697 = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 697f, targetCenterDist: 697f,
                martianAttackLos: true));
        AssertFloat(blocked697.Ai1).IsEqual(0f);
        AssertFloat(blocked697.Ai2).IsEqual(0f);
        // 696 horiz -> 699.47 < 700 allowed.
        var allowed696 = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 696f, targetCenterDist: 696f,
                martianAttackLos: true));
        AssertFloat(allowed696.Ai1).IsEqual(15f);
        AssertFloat(allowed696.Ai2).IsEqual(3f);
        // +40 X start jitter applied before range test blocks 690.
        var jitterBlocked = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 690f, targetCenterDist: 690f,
                martianAttackLos: true, startJitterX: 40));
        AssertFloat(jitterBlocked.Ai1).IsEqual(0f);
        AssertFloat(jitterBlocked.Ai2).IsEqual(0f);

        // Directions from center+lead: below=1, diagonal below=2,
        // above=5, diagonal above=4.
        var below = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 0f, vertDelta: -300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(below.Ai2).IsEqual(1f);
        var belowDiag = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 100f, vertDelta: -100f,
                targetCenterDist: 141.42f, martianAttackLos: true));
        AssertFloat(belowDiag.Ai2).IsEqual(2f);
        var above = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 0f, vertDelta: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(above.Ai2).IsEqual(5f);
        var aboveDiag = Enemy.StepAi003FighterState(State(), walker,
            Ctx(horizDist: 100f, vertDelta: 100f,
                targetCenterDist: 141.42f, martianAttackLos: true));
        AssertFloat(aboveDiag.Ai2).IsEqual(4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FireMuzzleDoubleJitterScaleAndCooldown()
    {
        var walker = Enemy.ResolveAi003FighterProfile("MartianEnemy_520");

        // ai[1] 8 -> decrement 7 == fire tick. Muzzle is 35 px above
        // center; horizontal target at the same center height is 35 px
        // screen-down from the muzzle. scale1=100% (1.0) and scale2=100
        // (100*0.015=1.5) cancel in direction, speed is 8 px/update.
        var s = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertBool(s.ShotTriggered).IsTrue();
        AssertFloat(s.Ai1).IsEqual(7f);
        double len = System.Math.Sqrt(300.0 * 300.0 + 35.0 * 35.0);
        float expectedX = (float)(300.0 / len * 8.0);
        float expectedY = (float)(-35.0 / len * 8.0);
        AssertFloat(s.Ai2).IsEqual(3f);
        AssertFloat(s.RangedShotVelocityPx.X).IsEqualApprox(expectedX, 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Y).IsEqualApprox(expectedY, 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Z).IsEqualApprox(0f, 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Length()).IsEqualApprox(8f, 0.001f);
        // Spawn offset is muzzle (+35 up) plus one tick velocity.
        AssertFloat(s.RangedShotOffsetPx.X).IsEqualApprox(expectedX, 0.001f);
        AssertFloat(s.RangedShotOffsetPx.Y).IsEqualApprox(
            35f + expectedY, 0.001f);
        // Movement still accelerates this tick (0 -> 1).
        AssertFloat(s.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Double jitter/scale order (NPC.cs 50048-50058):
        // dx=200, muzzle dyScreen=+35.
        // Stage1: fx=(200+50*0.4)*1.0=220; fy=(35-100*0.4)*1.0=-5.
        // Stage2: fx=(220-100*0.6)*(50*0.015)=120;
        //         fy=(-5+50*0.6)*(200*0.015)=75.
        var doubleJitter = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 200f, targetCenterDist: 200f,
                martianAttackLos: true,
                fireJitterX: 50, fireJitterY: -100,
                fireScaleX: 100, fireScaleY: 100,
                fireJitter2X: -100, fireJitter2Y: 50,
                fireScale2X: 50, fireScale2Y: 200));
        double len2 = System.Math.Sqrt(120.0 * 120.0 + 75.0 * 75.0);
        float jx = (float)(120.0 / len2 * 8.0);
        float jy = (float)(75.0 / len2 * 8.0);
        AssertFloat(doubleJitter.Ai2).IsEqual(2f);
        AssertFloat(doubleJitter.RangedShotVelocityPx.X)
            .IsEqualApprox(jx, 0.001f);
        AssertFloat(doubleJitter.RangedShotVelocityPx.Y)
            .IsEqualApprox(-jy, 0.001f);
        AssertFloat(doubleJitter.RangedShotOffsetPx.Y)
            .IsEqualApprox(35f - jy, 0.001f);

        // Only ai[1] == 7 after the decrement fires.
        var notYet = Enemy.StepAi003FighterState(
            State(ai1: 9f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertBool(notYet.ShotTriggered).IsFalse();
        AssertFloat(notYet.Ai1).IsEqual(8f);
        AssertFloat(notYet.Ai2).IsEqual(3f);
        var afterFire = Enemy.StepAi003FighterState(
            State(ai1: 7f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertBool(afterFire.ShotTriggered).IsFalse();
        AssertFloat(afterFire.Ai1).IsEqual(6f);
        AssertFloat(afterFire.Ai2).IsEqual(3f);

        // ai[1] reaches 0: attack clears; same tick restarts if LOS allows.
        var expired = Enemy.StepAi003FighterState(
            State(ai1: 1f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(expired.Ai1).IsEqual(0f);
        AssertFloat(expired.Ai2).IsEqual(0f);
        var restarted = Enemy.StepAi003FighterState(
            State(ai1: 1f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(restarted.Ai1).IsEqual(15f);
        AssertFloat(restarted.Ai2).IsEqual(3f);
        AssertBool(restarted.ShotTriggered).IsFalse();

        // justHit suppresses fire and overrides the timer to 30.
        var hit = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true, justHit: true));
        AssertBool(hit.ShotTriggered).IsFalse();
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);

        // Fire direction code 1 (straight down) / 5 (straight up) from the
        // muzzle vertical offset. target at same center -> below muzzle.
        var down = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 0f, targetCenterDist: 0f,
                martianAttackLos: true));
        AssertFloat(down.Ai2).IsEqual(1f);
        AssertFloat(down.RangedShotVelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(down.RangedShotVelocityPx.Y).IsEqualApprox(-8f, 0.001f);
        AssertFloat(down.RangedShotOffsetPx.Y).IsEqualApprox(27f, 0.001f);
        // Target 70 px above center = 35 px above muzzle -> screen-up.
        var up = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 0f, vertDelta: 70f, targetCenterDist: 70f,
                martianAttackLos: true));
        AssertFloat(up.Ai2).IsEqual(5f);
        AssertFloat(up.RangedShotVelocityPx.Y).IsEqualApprox(8f, 0.001f);
        AssertFloat(up.RangedShotOffsetPx.Y).IsEqualApprox(43f, 0.001f);

        // Diagonal fire codes 2 (screen-down) and 4 (screen-up).
        var diagDown = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 100f, vertDelta: -100f,
                targetCenterDist: 141.42f, martianAttackLos: true));
        AssertFloat(diagDown.Ai2).IsEqual(2f);
        AssertFloat(diagDown.RangedShotVelocityPx.Y).IsLess(0f);
        var diagUp = Enemy.StepAi003FighterState(
            State(ai1: 8f, ai2: 3f), walker,
            Ctx(horizDist: 100f, vertDelta: 100f,
                targetCenterDist: 141.42f, martianAttackLos: true));
        AssertFloat(diagUp.Ai2).IsEqual(4f);
        AssertFloat(diagUp.RangedShotVelocityPx.Y).IsGreater(0f);

        // 3D +Z facing axis: horizontal speed maps to +Z, vertical stays
        // on Godot Y (target below muzzle -> negative Y).
        var zAxis = new Vector3(0f, 0f, 1f);
        var alongZ = Enemy.StepAi003FighterState(
            State(heading: zAxis, ai1: 8f, ai2: 3f), walker,
            Ctx(targetHeading: zAxis, horizDist: 300f,
                targetCenterDist: 300f, martianAttackLos: true));
        AssertFloat(alongZ.Ai2).IsEqual(3f);
        AssertFloat(alongZ.RangedShotVelocityPx.X)
            .IsEqualApprox(0f, 0.001f);
        AssertFloat(alongZ.RangedShotVelocityPx.Z)
            .IsEqualApprox(expectedX, 0.001f);
        AssertFloat(alongZ.RangedShotVelocityPx.Y)
            .IsEqualApprox(expectedY, 0.001f);
        AssertFloat(alongZ.RangedShotVelocityPx.Length())
            .IsEqualApprox(8f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WalkerAimTimerUpdatesAngleFromMuzzleEverySixTicks()
    {
        var walker = Enemy.ResolveAi003FighterProfile("MartianEnemy_520");
        var state = State();
        // Five ticks: timer climbs 1..5, angle not refreshed yet.
        for (int i = 0; i < 5; i++)
        {
            state = Enemy.StepAi003FighterState(state, walker,
                Ctx(horizDist: 300f, targetCenterDist: 300f));
        }
        AssertFloat(state.WalkerAimTimer).IsEqual(5f);
        AssertFloat(state.WalkerAimAngle).IsEqualApprox(0f, 0.0001f);

        // Sixth tick refreshes from base.Top + (0,20) = center +35 px up:
        // target same center -> (300, screen-down +35).
        state = Enemy.StepAi003FighterState(state, walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(state.WalkerAimTimer).IsEqual(0f);
        AssertFloat(state.WalkerAimAngle).IsEqualApprox(
            Mathf.Atan2(35f, 300f), 0.0001f);

        // Seventh tick increments timer but keeps the previous angle.
        state = Enemy.StepAi003FighterState(state, walker,
            Ctx(horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(state.WalkerAimTimer).IsEqual(1f);
        AssertFloat(state.WalkerAimAngle).IsEqualApprox(
            Mathf.Atan2(35f, 300f), 0.0001f);

        // Next refresh (tick 12): target 200 px above center is 165 px above
        // muzzle -> screen-down -165, angle Atan2(-165, 300).
        for (int i = 0; i < 5; i++)
        {
            state = Enemy.StepAi003FighterState(state, walker,
                Ctx(horizDist: 300f, vertDelta: 200f,
                    targetCenterDist: 360.55f));
        }
        AssertFloat(state.WalkerAimTimer).IsEqual(0f);
        float expectedUp = Mathf.Atan2(-165f, 300f);
        AssertFloat(state.WalkerAimAngle)
            .IsEqualApprox(expectedUp, 0.0001f);

        // Target invalid: timer still resets every 6 ticks but angle stays.
        for (int i = 0; i < 6; i++)
        {
            state = Enemy.StepAi003FighterState(state, walker,
                Ctx(horizDist: 300f, vertDelta: -200f,
                    targetCenterDist: 360.55f, targetValid: false));
        }
        AssertFloat(state.WalkerAimTimer).IsEqual(0f);
        AssertFloat(state.WalkerAimAngle)
            .IsEqualApprox(expectedUp, 0.0001f);
    }
}
