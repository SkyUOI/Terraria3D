using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI107-SHARK: pure vanilla 1.4.6.2 AI_107 type 620 Hemogoblin Shark tests.
/// </summary>
[TestSuite]
public partial class Ai107SharkTests
{
    private static BloodMoonFishingEnemy.Ai107SharkState MakeState(
        float cx = 200f, float cy = 200f, float vx = 0f, float vy = 0f,
        float ai0 = 0f, float ai1 = 0f, float alpha = 0f, int direction = 1)
    {
        return new BloodMoonFishingEnemy.Ai107SharkState
        {
            PositionXPx = cx - BloodMoonFishingEnemy.Ai107SharkWidthPx * 0.5f,
            PositionYPx = cy - BloodMoonFishingEnemy.Ai107SharkHeightPx * 0.5f,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Rotation = 0f,
            Direction = direction,
            DirectionY = 1,
            SpriteDirection = direction,
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            LocalAi2 = 0f,
            LocalAi3 = 0f,
            Alpha = alpha,
            WidthPx = BloodMoonFishingEnemy.Ai107SharkWidthPx,
            HeightPx = BloodMoonFishingEnemy.Ai107SharkHeightPx,
        };
    }

    private static BloodMoonFishingEnemy.Ai107SharkContext MakeCtx(
        bool alive = true, float tx = 400f, float ty = 200f,
        bool canHit = true, bool onGround = true, bool wet = false,
        bool day = false, bool justHit = false, bool blockedX = false,
        float oldVx = 0f)
    {
        return new BloodMoonFishingEnemy.Ai107SharkContext
        {
            TargetAlive = alive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetWidthPx = 20f,
            TargetHeightPx = 42f,
            CanHitBox = canHit,
            CanHitBoxLine = canHit,
            OnGround = onGround,
            Wet = wet,
            DayTime = day,
            JustHit = justHit,
            Confused = false,
            BlockedX = blockedX,
            OldVelocityXPx = oldVx,
        };
    }

    private static int FixedInt1(int _min, int _max) => 1;
    private static float HalfFloat() => 0.5f;

    [TestCase]
    [RequireGodotRuntime]
    public void SharkAi107SpawnAlphaFadeAndDustMatchVanilla()
    {
        var state = MakeState(cy: 200f, alpha: 255f, direction: -1);
        var ctx = MakeCtx(alive: false, onGround: false);
        var ev = new BloodMoonFishingEnemy.Ai107SharkEvents();
        state = BloodMoonFishingEnemy.StepAi107Shark(state, ctx,
            FixedInt1, HalfFloat, ref ev);
        AssertBool(ev.SpawnDustBurst).IsTrue();
        AssertBool(ev.TrailDust).IsTrue();
        AssertBool(ev.IdleDust).IsFalse();
        AssertFloat(state.Alpha).IsEqual(240f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(-5.7f, 0.0001f);
        AssertInt(state.SpriteDirection).IsEqual(-1);
        int trailTicks = 1;
        for (int tick = 2; tick <= 17; tick++)
        {
            state = BloodMoonFishingEnemy.StepAi107Shark(state, ctx,
                FixedInt1, HalfFloat, ref ev);
            if (ev.TrailDust) trailTicks++;
            AssertBool(ev.SpawnDustBurst).IsFalse();
        }
        AssertInt(trailTicks).IsEqual(16);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(ev.TrailDust).IsFalse();

        // nextInt(0,3)==0 spawns idle single dust on any fade tick.
        var idle = MakeState(alpha: 0f);
        var idleEv = new BloodMoonFishingEnemy.Ai107SharkEvents();
        idle = BloodMoonFishingEnemy.StepAi107Shark(idle, ctx,
            (min, max) => 0, HalfFloat, ref idleEv);
        AssertBool(idleEv.IdleDust).IsTrue();
        AssertBool(idleEv.TrailDust).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SharkAi107NightBurstShotsProjectile811AndDamageMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, alpha: 0f);
        var ctx = MakeCtx(tx: 400f, ty: 200f);
        var ev = new BloodMoonFishingEnemy.Ai107SharkEvents();
        int breathTick = -1, shotSoundTick = -1;
        var fireTicks = new List<int>();
        int projId = 0, dmgC = 0, dmgE = 0;
        float ox = 0, oy = 0, vx = 0, vy = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            state = BloodMoonFishingEnemy.StepAi107Shark(state, ctx,
                FixedInt1, HalfFloat, ref ev);
            if (tick == 1)
            {
                AssertBool(ev.AttackTriggered).IsTrue();
                AssertFloat(state.Ai0).IsEqual(3f);
                AssertFloat(state.Ai1).IsEqual(60f);
                AssertInt(state.Direction).IsEqual(1);
            }
            if (ev.BreathInSound) breathTick = tick;
            if (ev.ShotSound) shotSoundTick = tick;
            if (ev.ProjectileFired)
            {
                fireTicks.Add(tick);
                projId = ev.ProjectileId;
                dmgC = ev.ProjectileDamageClassic;
                dmgE = ev.ProjectileDamageExpert;
                ox = ev.ProjectileOriginXPx;
                oy = ev.ProjectileOriginYPx;
                vx = ev.ProjectileVelocityXPx;
                vy = ev.ProjectileVelocityYPx;
            }
        }
        AssertInt(breathTick).IsEqual(2);
        AssertInt(shotSoundTick).IsEqual(22);
        int[] expectedTicks = [21, 22, 27, 32, 37, 42, 47];
        AssertInt(fireTicks.Count).IsEqual(expectedTicks.Length);
        for (int i = 0; i < expectedTicks.Length; i++)
            AssertInt(fireTicks[i]).IsEqual(expectedTicks[i]);
        AssertInt(projId).IsEqual(811);
        AssertInt(dmgC).IsEqual(40);
        AssertInt(dmgE).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi107SharkProjectileDamage(
            dmgC, dmgE, "Classic")).IsEqual(40);
        AssertInt(BloodMoonFishingEnemy.ResolveAi107SharkProjectileDamage(
            dmgC, dmgE, "Expert")).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi107SharkProjectileDamage(
            dmgC, dmgE, "Master")).IsEqual(30);
        // Origin center + (-4*direction, -20) = (196,180); aim v=(204,20),
        // lead .15 => (204,-10.6) normalized *13; spread 0 with nextFloat 0.5.
        float len = MathF.Sqrt(204f * 204f + 10.6f * 10.6f);
        AssertFloat(ox).IsEqualApprox(196f, 0.001f);
        AssertFloat(oy).IsEqualApprox(180f, 0.001f);
        AssertFloat(vx).IsEqualApprox(204f / len * 13f, 0.001f);
        AssertFloat(vy).IsEqualApprox(-10.6f / len * 13f, 0.001f);
        AssertFloat(MathF.Sqrt(vx * vx + vy * vy)).IsEqualApprox(13f, 0.001f);

        // After burst ai1 reaches 0: ai1 becomes num20=150 cooldown and
        // ai0<=0 movement accelerates by num24=.21 toward direction.
        var tail = MakeState(cx: 200f, cy: 200f, alpha: 0f, ai0: 3f,
            ai1: 1f);
        tail = BloodMoonFishingEnemy.StepAi107Shark(tail, ctx,
            FixedInt1, HalfFloat, ref ev);
        AssertFloat(tail.Ai0).IsEqual(0f);
        AssertFloat(tail.Ai1).IsEqual(150f);
        AssertFloat(tail.VelocityXPx).IsEqualApprox(0.21f, 0.0001f);
        AssertBool(ev.ProjectileFired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SharkAi107JustHitDayLightAndLeapThresholdsMatchVanilla()
    {
        // justHit resets ai1=num19=20, ai0=0 and prevents firing.
        var hit = MakeState(cx: 200f, cy: 200f, alpha: 0f, ai0: 3f,
            ai1: 45f);
        var ev = new BloodMoonFishingEnemy.Ai107SharkEvents();
        hit = BloodMoonFishingEnemy.StepAi107Shark(hit,
            MakeCtx(tx: 400f, ty: 200f, justHit: true),
            FixedInt1, HalfFloat, ref ev);
        AssertFloat(hit.Ai1).IsEqual(20f);
        AssertFloat(hit.Ai0).IsEqual(0f);
        AssertBool(ev.ProjectileFired).IsFalse();
        AssertFloat(hit.VelocityXPx).IsEqualApprox(0.21f, 0.0001f);

        // Daytime: flag12/flag24 disabled, flag23 EncourageDespawn(10) event,
        // no attack, generic acceleration .21 runs.
        var day = MakeState(cx: 200f, cy: 200f, alpha: 0f);
        day = BloodMoonFishingEnemy.StepAi107Shark(day,
            MakeCtx(tx: 270f, ty: 200f, day: true),
            FixedInt1, HalfFloat, ref ev);
        AssertBool(ev.DayDespawn).IsTrue();
        AssertBool(ev.AttackTriggered).IsFalse();
        AssertBool(ev.ProjectileFired).IsFalse();
        AssertFloat(day.Ai0).IsEqual(0f);
        AssertFloat(day.Ai1).IsEqual(0f);
        AssertFloat(day.VelocityXPx).IsEqualApprox(0.21f, 0.0001f);
        AssertFloat(day.Ai2).IsEqual(1f);

        // Non-day leap-out-of-water thresholds by num32 tile difference.
        int[] num32Values = [5, 12, 16, 20, 27];
        float[] expectedVelocityAfterGravity = [-10.7f, -12.7f, -13.7f, -15.6f, 0f];
        bool[] expectLeap = [true, true, true, true, false];
        for (int i = 0; i < num32Values.Length; i++)
        {
            float targetBottom = 263f - num32Values[i] * 16f;
            float targetCenterY = targetBottom - 21f;
            var leap = MakeState(cy: 250f, alpha: 0f);
            leap = BloodMoonFishingEnemy.StepAi107Shark(leap,
                MakeCtx(tx: 200f, ty: targetCenterY, onGround: true),
                FixedInt1, HalfFloat, ref ev);
            AssertBool(ev.LeapOutOfWater).IsEqual(expectLeap[i]);
            AssertFloat(leap.VelocityYPx).IsEqualApprox(
                expectedVelocityAfterGravity[i], 0.0001f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SharkAi107WetSwimSteeringAndCollisionReverseMatchVanilla()
    {
        // Wet + CanHit: noGravity, steer to target*5 with lerp .05.
        var swim = MakeState(cx: 200f, cy: 200f, alpha: 0f);
        var ev = new BloodMoonFishingEnemy.Ai107SharkEvents();
        swim = BloodMoonFishingEnemy.StepAi107Shark(swim,
            MakeCtx(tx: 400f, ty: 200f, wet: true, onGround: false),
            FixedInt1, HalfFloat, ref ev);
        AssertFloat(swim.VelocityXPx).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(swim.VelocityYPx).IsEqual(0f);
        AssertFloat(BloodMoonFishingEnemy.Ai107SharkStateCenterXPx(swim))
            .IsEqualApprox(200.25f, 0.0001f);
        AssertBool(ev.ProjectileFired).IsFalse();

        // Wet + no CanHit: steer toward (direction,-1)*5 with lerp .1.
        var swimBlocked = MakeState(cx: 200f, cy: 200f, alpha: 0f,
            direction: -1);
        swimBlocked = BloodMoonFishingEnemy.StepAi107Shark(swimBlocked,
            MakeCtx(canHit: false, wet: true, onGround: false),
            FixedInt1, HalfFloat, ref ev);
        float v = 5f / MathF.Sqrt(2f);
        AssertFloat(swimBlocked.VelocityXPx).IsEqualApprox(-v * 0.1f, 0.001f);
        AssertFloat(swimBlocked.VelocityYPx).IsEqualApprox(-v * 0.1f, 0.001f);

        // Wet collision reverses velocity.X from oldVelocity.X before steering.
        var bounce = MakeState(cx: 200f, cy: 200f, vx: 1f, alpha: 0f,
            direction: 1);
        bounce = BloodMoonFishingEnemy.StepAi107Shark(bounce,
            MakeCtx(canHit: false, wet: true, onGround: false,
                blockedX: true, oldVx: 2f),
            FixedInt1, HalfFloat, ref ev);
        AssertFloat(bounce.VelocityXPx)
            .IsEqualApprox(-2f + (v + 2f) * 0.1f, 0.001f);
        AssertFloat(bounce.VelocityYPx)
            .IsEqualApprox(-v * 0.1f, 0.001f);
    }
}
