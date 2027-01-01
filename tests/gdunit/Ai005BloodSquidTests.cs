using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-BLOOD-SQUID: pure vanilla 1.4.6.2 AI_005 special branch for
/// NPC 619 Blood Squid (NPC.cs 42553-43107).
/// </summary>
[TestSuite]
public partial class Ai005BloodSquidTests
{
    private static BloodMoonFishingEnemy.Ai005SquidState State(
        float cx = 96f, float cy = 96f, float vx = 0f, float vyScreen = 0f,
        float alpha = 0f, float ai0 = 0f, float localAi0 = 0f,
        int direction = 1) => new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            VelocityXPx = vx,
            VelocityYScreenPx = vyScreen,
            Ai0 = ai0,
            LocalAi0 = localAi0,
            Alpha = alpha,
            Direction = direction,
            SpriteDirection = 1,
        };

    private static BloodMoonFishingEnemy.Ai005SquidContext Ctx(
        float targetX = 296f, float targetY = 96f, float topLeftY = 75f,
        float centerDist = 200f, bool targetAlive = true, bool playerDead = false,
        bool canHit = false, bool firingCheck = false, bool justHit = false,
        bool collideX = false, bool collideY = false,
        float oldVx = 0f, float oldVy = 0f, bool wet = false, bool day = false,
        int jitterX = 0, int jitterY = 0) => new()
        {
            TargetAlive = targetAlive,
            PlayerDead = playerDead,
            TargetCenterXPx = targetX,
            TargetCenterYPx = targetY,
            TargetTopLeftYPx = topLeftY,
            CenterDistancePx = centerDist,
            FiringDistanceCheck = firingCheck,
            CanHit = canHit,
            JustHit = justHit,
            CollideX = collideX,
            CollideY = collideY,
            OldVelocityXPx = oldVx,
            OldVelocityYScreenPx = oldVy,
            Wet = wet,
            DayTime = day,
            ShotJitterX = jitterX,
            ShotJitterY = jitterY,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void BloodSquidSpawnAlphaDayLiftAndGridSnapMatchVanilla()
    {
        AssertFloat(BloodMoonFishingEnemy.Ai005SquidSnap8(100f)).IsEqual(96f);
        AssertFloat(BloodMoonFishingEnemy.Ai005SquidSnap8(-20f)).IsEqual(-16f);
        AssertFloat(BloodMoonFishingEnemy.Ai005SquidSnap8(-8f)).IsEqual(-8f);

        var ev = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var first = BloodMoonFishingEnemy.StepAi005SquidState(
            State(alpha: 255f, direction: -1),
            Ctx(targetX: 296f, targetY: 96f), ref ev);
        AssertBool(ev.SpawnDustBurst).IsTrue();
        AssertBool(ev.TrailDust).IsTrue();
        AssertFloat(first.Alpha).IsEqual(240f);
        AssertInt(first.SpriteDirection).IsEqual(-1);
        // Spawn velocity.Y=-6; wobble +0.023; height lift -0.3; steering +0.1.
        AssertFloat(first.VelocityXPx).IsEqualApprox(0.077f, 0.0001f);
        AssertFloat(first.VelocityYScreenPx).IsEqualApprox(-6.177f, 0.0001f);
        AssertFloat(first.Rotation).IsEqualApprox(-1.57f, 0.0001f);
        AssertFloat(first.CenterXPx).IsEqualApprox(96.077f, 0.0001f);
        AssertFloat(first.CenterYPx).IsEqualApprox(89.823f, 0.0001f);
        AssertFloat(first.LocalAi0).IsEqual(1f);

        // Alpha 15 fades to 0 and has no trail dust; spawn burst is alpha==255 only.
        var fadeEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var faded = BloodMoonFishingEnemy.StepAi005SquidState(
            State(alpha: 15f), Ctx(targetAlive: false, playerDead: true), ref fadeEv);
        AssertFloat(faded.Alpha).IsEqual(0f);
        AssertBool(fadeEv.SpawnDustBurst).IsFalse();
        AssertBool(fadeEv.TrailDust).IsFalse();

        // DayTime velocity.Y -= 0.3 and EncourageDespawn(60) request.
        var dayEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var day = BloodMoonFishingEnemy.StepAi005SquidState(
            State(), Ctx(targetX: 296f, targetY: 96f, day: true), ref dayEv);
        AssertBool(dayEv.DayEncourageDespawn).IsTrue();
        AssertFloat(day.VelocityYScreenPx).IsEqualApprox(-0.477f, 0.0001f);

        // Close boost when raw snapped distance < 150 px: 104 px -> desired 6,
        // velocity.X = -0.023 + 6*0.007 = 0.019; steering -> 0.119.
        var closeEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var close = BloodMoonFishingEnemy.StepAi005SquidState(
            State(), Ctx(targetX: 200f, targetY: 96f, centerDist: 104f),
            ref closeEv);
        AssertFloat(close.VelocityXPx).IsEqualApprox(0.119f, 0.0001f);
        AssertFloat(close.VelocityYScreenPx).IsEqualApprox(-0.177f, 0.0001f);

        // ai[0] > 200 wraps to -200.
        var wrapEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var wrapped = BloodMoonFishingEnemy.StepAi005SquidState(
            State(ai0: 200f), Ctx(targetAlive: false, playerDead: true), ref wrapEv);
        AssertFloat(wrapped.Ai0).IsEqual(-200f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BloodSquidCollisionBounceAndWetLiftMatchVanilla()
    {
        // Target at same snapped center: desired=(velocity before wobble)=(0,0);
        // steering gives X .077 / Yscreen -.177 before collision override.
        var ev = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var bounced = BloodMoonFishingEnemy.StepAi005SquidState(
            State(), Ctx(targetX: 96f, targetY: 96f, collideX: true,
                collideY: true, oldVx: 2f, oldVy: 2f), ref ev);
        // velocity.X = old 2 * -0.7 = -1.4 -> direction=1 and -2<vx<0 -> -2.
        AssertFloat(bounced.VelocityXPx).IsEqual(-2f);
        AssertFloat(bounced.VelocityYScreenPx).IsEqual(-2f);

        var wetEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var wet = BloodMoonFishingEnemy.StepAi005SquidState(
            State(), Ctx(targetX: 96f, targetY: 96f, wet: true), ref wetEv);
        // After steering Y=-.177; wet subtracts .3 -> -.477.
        AssertFloat(wet.VelocityYScreenPx).IsEqualApprox(-0.477f, 0.0001f);

        // Positive vertical velocity: wobble +.023, dead-target steering -.1,
        // then wet *0.95 - 0.3 = 3.42685.
        var dampEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var state = State(vyScreen: 4f, alpha: 0f);
        var damped = BloodMoonFishingEnemy.StepAi005SquidState(state,
            Ctx(targetAlive: false, playerDead: true, wet: true), ref dampEv);
        AssertFloat(damped.VelocityYScreenPx).IsEqualApprox(3.42685f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BloodSquidShotTimerRecoilAndProjectile811MatchVanilla()
    {
        var ev = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var state = BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 119f),
            Ctx(targetX: 196f, targetY: 96f, topLeftY: 75f, centerDist: 100f,
                targetAlive: true, firingCheck: true, canHit: true), ref ev);
        AssertBool(ev.ShotFired).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(0f);

        float dx = 196f - 96f;
        float dy = 75f - 96f;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float dirX = dx / len;
        float dirY = dy / len;
        AssertFloat(ev.ShotOriginXPx).IsEqual(96f);
        AssertFloat(ev.ShotOriginYPx).IsEqual(96f);
        AssertFloat(ev.ShotVelocityXPx).IsEqualApprox(dirX * 15f, 0.0001f);
        AssertFloat(ev.ShotVelocityYScreenPx).IsEqualApprox(dirY * 15f, 0.0001f);
        // Recoil = -DirectionTo(target centerX, target top-left Y) * 5.
        AssertFloat(state.VelocityXPx).IsEqualApprox(-dirX * 5f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-dirY * 5f, 0.0001f);
        AssertFloat(state.CenterXPx).IsEqualApprox(96f - dirX * 5f, 0.0001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(96f - dirY * 5f, 0.0001f);

        // Out of 400 px range at timer 120 resets localAI0 to 50, no shot.
        var farEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var far = BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 119f),
            Ctx(targetX: 196f, targetY: 96f, centerDist: 400f,
                firingCheck: true, canHit: true), ref farEv);
        AssertBool(farEv.ShotFired).IsFalse();
        AssertFloat(far.LocalAi0).IsEqual(50f);

        // CanHit false / firing check false resets to 50.
        var blockedEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var blocked = BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 119f),
            Ctx(targetX: 196f, targetY: 96f, centerDist: 100f,
                firingCheck: true, canHit: false), ref blockedEv);
        AssertBool(blockedEv.ShotFired).IsFalse();
        AssertFloat(blocked.LocalAi0).IsEqual(50f);

        var noFireEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var noFire = BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 119f),
            Ctx(targetX: 196f, targetY: 96f, centerDist: 100f,
                firingCheck: false, canHit: true), ref noFireEv);
        AssertBool(noFireEv.ShotFired).IsFalse();
        AssertFloat(noFire.LocalAi0).IsEqual(50f);

        // justHit adds 10 before the +1 timer increment: 109 -> 120 fires.
        var hitEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        var hit = BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 109f),
            Ctx(targetX: 196f, targetY: 96f, topLeftY: 75f, centerDist: 100f,
                firingCheck: true, canHit: true, justHit: true), ref hitEv);
        AssertBool(hitEv.ShotFired).IsTrue();
        AssertFloat(hit.LocalAi0).IsEqual(0f);

        // Jittered target uses target center X + jitter X and top-left Y + jitter Y.
        var jitterEv = new BloodMoonFishingEnemy.Ai005SquidEvents();
        BloodMoonFishingEnemy.StepAi005SquidState(
            State(localAi0: 119f),
            Ctx(targetX: 196f, targetY: 96f, topLeftY: 75f, centerDist: 100f,
                firingCheck: true, canHit: true, jitterX: 100, jitterY: -10),
            ref jitterEv);
        AssertBool(jitterEv.ShotFired).IsTrue();
        float sdx = 196f + 100f - 96f;
        float sdy = 75f - 10f - 96f;
        float slen = MathF.Sqrt(sdx * sdx + sdy * sdy);
        AssertFloat(jitterEv.ShotVelocityXPx).IsEqualApprox(sdx / slen * 15f, 0.0001f);
        AssertFloat(jitterEv.ShotVelocityYScreenPx).IsEqualApprox(sdy / slen * 15f, 0.0001f);
    }
}
