using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI108-DD2-DIVING-FLYERS: pure vanilla 1.4.6.2 AI_108_DivingFlyer
/// tests for Etherian Wyverns 558/559/560 and Kobold Flyers 574/575.
/// </summary>
[TestSuite]
public partial class Ai108Dd2FlyersTests
{
    private static OldOnesArmyEnemy.Ai108State State(
        float cx = 0f, float cy = 0f, float vx = 0f, float vy = 0f,
        int ai0 = 0, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f,
        float localAi0 = 60f, float alpha = 0f) => new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = localAi0,
            Alpha = alpha,
            Direction = 1,
            SpriteDirection = 1,
        };

    private static OldOnesArmyEnemy.Ai108Context Ctx(
        float tx = 0f, float ty = 0f, bool canHit = true, bool solid = false,
        float pushX = 0f, float pushY = 0f, int jitterX = 0, int jitterY = 0) => new()
        {
            TargetAlive = true,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            CanHit = canHit,
            SolidCollision = solid,
            SiblingPushXPx = pushX,
            SiblingPushYPx = pushY,
            JitterX = jitterX,
            JitterYScreen = jitterY,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai108ProfilesMatchWyvernAndKoboldFlyerConstants()
    {
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(558)).IsTrue();
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(559)).IsTrue();
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(560)).IsTrue();
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(574)).IsTrue();
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(575)).IsTrue();
        AssertBool(OldOnesArmyEnemy.IsAi108Npc(578)).IsFalse();

        var wyvern = OldOnesArmyEnemy.ResolveAi108Profile(560);
        AssertFloat(wyvern.NormalKnockbackMultiplier).IsEqual(0.2f);
        AssertFloat(wyvern.MaxSpeedPx).IsEqual(3f);
        AssertFloat(wyvern.WindupTicks).IsEqual(20f);
        AssertInt(wyvern.JitterRange).IsEqual(0);
        AssertFloat(wyvern.DiveSmoothDivisor).IsEqual(60f);
        AssertFloat(wyvern.MinDiveSpeedPx).IsEqual(6f);
        AssertFloat(wyvern.WindupGravityScreenPx).IsEqual(0f);
        AssertBool(wyvern.ExplodesOnSolidOrNear).IsFalse();
        AssertBool(wyvern.IgnoreDiveRangeExit).IsFalse();

        var kobold = OldOnesArmyEnemy.ResolveAi108Profile(575);
        AssertFloat(kobold.NormalKnockbackMultiplier).IsEqual(0.4f);
        AssertFloat(kobold.MaxSpeedPx).IsEqual(4f);
        AssertFloat(kobold.WindupTicks).IsEqual(30f);
        AssertInt(kobold.JitterRange).IsEqual(3);
        AssertFloat(kobold.DiveSmoothDivisor).IsEqual(10f);
        AssertFloat(kobold.MinDiveSpeedPx).IsEqual(0f);
        AssertFloat(kobold.WindupGravityScreenPx).IsEqual(-0.1f);
        AssertBool(kobold.ExplodesOnSolidOrNear).IsTrue();
        AssertBool(kobold.IgnoreDiveRangeExit).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai108SpawnFadeSiblingRotationAndState0MatchVanilla()
    {
        var wyvern = OldOnesArmyEnemy.ResolveAi108Profile(560);
        var ev = new OldOnesArmyEnemy.Ai108Events();

        // localAI0==0 sets alpha=255 then -=5 -> 250; localAI0=1; no sound at 1.
        var spawn = OldOnesArmyEnemy.StepAi108State(
            State(localAi0: 0f, alpha: 0f), Ctx(canHit: false), wyvern, ref ev);
        AssertFloat(spawn.Alpha).IsEqual(250f);
        AssertFloat(spawn.LocalAi0).IsEqual(1f);
        AssertBool(ev.PortalSoundAt30).IsFalse();
        AssertInt(ev.FadeDustCount).IsEqual(0);

        ev = new OldOnesArmyEnemy.Ai108Events();
        var sound = OldOnesArmyEnemy.StepAi108State(
            State(localAi0: 30f, alpha: 100f), Ctx(canHit: false), wyvern, ref ev);
        AssertBool(ev.PortalSoundAt30).IsTrue();
        AssertFloat(sound.Alpha).IsEqual(95f);
        AssertFloat(sound.LocalAi0).IsEqual(31f);
        AssertInt(ev.FadeDustCount).IsEqual(3);

        ev = new OldOnesArmyEnemy.Ai108Events();
        var fadeEnd = OldOnesArmyEnemy.StepAi108State(
            State(localAi0: 59f, alpha: 5f), Ctx(canHit: false), wyvern, ref ev);
        AssertFloat(fadeEnd.LocalAi0).IsEqual(60f);
        AssertFloat(fadeEnd.Alpha).IsEqual(0f);
        AssertInt(ev.FadeDustCount).IsEqual(6);

        // Rotation wrap + spriteDirection=-sign(velocity.X).
        ev = new OldOnesArmyEnemy.Ai108Events();
        var rotated = OldOnesArmyEnemy.StepAi108State(
            State(vx: -2f, vy: 1f), Ctx(canHit: false), wyvern, ref ev);
        AssertInt(rotated.SpriteDirection).IsEqual(1);
        AssertFloat(rotated.Rotation).IsEqualApprox(
            MathF.Atan2(1f, -2f) - MathF.PI, 0.0001f);

        // Hover point 400px above target + target directly below => angle pi/2,
        // CanHit true, distance 400 <= 500 -> state1 storing vector * maxSpeed.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var enter = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: -400f), Ctx(tx: 0f, ty: 0f, canHit: true),
            wyvern, ref ev);
        AssertInt(enter.Ai0).IsEqual(1);
        AssertFloat(enter.Ai2).IsEqualApprox(0f, 0.0001f);
        AssertFloat(enter.Ai3).IsEqualApprox(3f, 0.0001f);

        // Blocked/angle fail drift: target at same center angle 0 fails; desired
        // vector2=(0,-400) normalized*3=(0,-3); smoothing 90 -> -3/90.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var drift = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: 0f), Ctx(tx: 0f, ty: 0f, canHit: true),
            wyvern, ref ev);
        AssertInt(drift.Ai0).IsEqual(0);
        AssertFloat(drift.VelocityYPx).IsEqualApprox(-3f / 90f, 0.0001f);
        AssertFloat(drift.Ai3).IsEqual(1f);

        // Target above self (targetCenterY < centerY) adds -.2 Y drift.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var lift = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: 0f), Ctx(tx: 0f, ty: -600f, canHit: false),
            wyvern, ref ev);
        AssertFloat(lift.VelocityYPx).IsEqualApprox(-3f / 90f - 0.2f, 0.0001f);

        // Stuck counter >=120 forces flag6 true (still requires angle check):
        // target directly below passes angle despite CanHit=false.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var stuck = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: -400f, ai3: 120f),
            Ctx(tx: 0f, ty: 0f, canHit: false), wyvern, ref ev);
        AssertInt(stuck.Ai0).IsEqual(1);

        // Sibling push applied before drift smoothing.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var pushed = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: 0f), Ctx(tx: 0f, ty: 0f, canHit: true,
                pushX: 0.05f, pushY: 0.05f), wyvern, ref ev);
        AssertFloat(pushed.VelocityXPx).IsEqualApprox(
            0.05f * 89f / 90f, 0.0001f);
        AssertFloat(pushed.VelocityYPx).IsEqualApprox(
            (0.05f * 89f - 3f) / 90f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai108WindupTransitionAndDiveSteeringMatchVanilla()
    {
        var wyvern = OldOnesArmyEnemy.ResolveAi108Profile(558);
        var ev = new OldOnesArmyEnemy.Ai108Events();
        var windup = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 1, ai1: 0f, vy: 1f, ai2: 0f, ai3: 3f),
            Ctx(), wyvern, ref ev);
        AssertFloat(windup.VelocityYPx).IsEqualApprox(0.95f, 0.0001f);
        AssertFloat(windup.Ai1).IsEqual(1f);
        AssertInt(windup.Ai0).IsEqual(1);

        // ai1 19 -> 20: WindupSound + DiveStarted same tick; velocity = normalized *8.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var dive = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 1, ai1: 19f, vy: 1f, ai2: 3f, ai3: 4f),
            Ctx(), wyvern, ref ev);
        AssertBool(ev.WindupSound).IsTrue();
        AssertBool(ev.DiveStarted).IsTrue();
        AssertInt(dive.Ai0).IsEqual(2);
        AssertFloat(dive.Ai1).IsEqual(0f);
        AssertFloat(dive.VelocityXPx).IsEqualApprox(3f / 5f * 8f, 0.0001f);
        AssertFloat(dive.VelocityYPx).IsEqualApprox(4f / 5f * 8f, 0.0001f);

        // Kobold windup: 30 ticks, *.95 then -.1 gravity; jitter applied on dive.
        var kobold = OldOnesArmyEnemy.ResolveAi108Profile(574);
        ev = new OldOnesArmyEnemy.Ai108Events();
        var kStep = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 1, ai1: 0f, vy: 1f), Ctx(tx: 0f, ty: 500f),
            kobold, ref ev);
        AssertFloat(kStep.VelocityYPx).IsEqualApprox(0.85f, 0.0001f);
        AssertInt(kStep.Ai0).IsEqual(1);
        ev = new OldOnesArmyEnemy.Ai108Events();
        var kDive = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 1, ai1: 29f, vy: 1f, ai2: 0f, ai3: 4f),
            Ctx(tx: 0f, ty: 500f, jitterX: 3, jitterY: -2), kobold, ref ev);
        AssertBool(ev.WindupSound).IsTrue();
        AssertBool(ev.DiveStarted).IsTrue();
        AssertInt(kDive.Ai0).IsEqual(2);
        float vx = 3f * OldOnesArmyEnemy.Ai108JitterScale;
        float vy = 4f + (-2f) * OldOnesArmyEnemy.Ai108JitterScale;
        float len = MathF.Sqrt(vx * vx + vy * vy);
        AssertFloat(kDive.VelocityXPx).IsEqualApprox(vx / len * 8f, 0.0001f);
        AssertFloat(kDive.VelocityYPx).IsEqualApprox(vy / len * 8f, 0.0001f);

        // Wyvern state2 steering: effective accel .05*60=3; speed 8 ->
        // (8*(60-1)+1*(8+3))/60 = 483/60 = 8.05.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var steer = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: 0f, vy: 8f, ai0: 2, ai1: 0f),
            Ctx(tx: 0f, ty: 100f), wyvern, ref ev);
        AssertInt(steer.Ai0).IsEqual(2);
        AssertFloat(steer.VelocityYPx).IsEqualApprox(8.05f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai108DiveAbortRegroupAndKoboldExplosionMatchVanilla()
    {
        var wyvern = OldOnesArmyEnemy.ResolveAi108Profile(560);
        var ev = new OldOnesArmyEnemy.Ai108Events();
        // ai1=30, dist 200>150 and boss screenY 0 > target -200 => abort ->
        // velocity/2, state4 ai1=45.
        var abort = OldOnesArmyEnemy.StepAi108State(
            State(cx: 0f, cy: 0f, vy: 8f, ai0: 2, ai1: 30f),
            Ctx(tx: 0f, ty: -200f), wyvern, ref ev);
        AssertInt(abort.Ai0).IsEqual(4);
        AssertFloat(abort.Ai1).IsEqual(45f);
        AssertFloat(abort.VelocityYPx).IsEqualApprox(4f, 0.0001f);

        // velocity.Length() < minDiveSpeed 6 aborts immediately.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var slow = OldOnesArmyEnemy.StepAi108State(
            State(vy: 5.9f, ai0: 2, ai1: 2f), Ctx(tx: 0f, ty: 100f),
            wyvern, ref ev);
        AssertInt(slow.Ai0).IsEqual(4);
        AssertFloat(slow.VelocityYPx).IsEqualApprox(2.95f, 0.0001f);

        // State4 ai1 -=3 and *.95 damping; reaches state0 at <=0.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var regroup = OldOnesArmyEnemy.StepAi108State(
            State(vy: 8f, ai0: 4, ai1: 45f), Ctx(), wyvern, ref ev);
        AssertFloat(regroup.Ai1).IsEqual(42f);
        AssertFloat(regroup.VelocityYPx).IsEqualApprox(7.6f, 0.0001f);
        var regroupDone = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 4, ai1: 3f), Ctx(), wyvern, ref ev);
        AssertInt(regroupDone.Ai0).IsEqual(0);
        AssertFloat(regroupDone.Ai1).IsEqual(0f);

        // Kobold profile ignores distance abort: ai1=31, far above target,
        // stays state2.
        var kobold = OldOnesArmyEnemy.ResolveAi108Profile(574);
        ev = new OldOnesArmyEnemy.Ai108Events();
        var kDive = OldOnesArmyEnemy.StepAi108State(
            State(vy: 8f, ai0: 2, ai1: 31f), Ctx(tx: 0f, ty: -300f),
            kobold, ref ev);
        AssertInt(kDive.Ai0).IsEqual(2);

        // Solid collision enters state3 and explosion block immediately runs:
        // ExplosionDust on Ai1==0, then 3 ticks later ExplosionFinished.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var blast = OldOnesArmyEnemy.StepAi108State(
            State(vy: 8f, ai0: 2, ai1: 0f), Ctx(tx: 0f, ty: 300f, solid: true),
            kobold, ref ev);
        AssertInt(blast.Ai0).IsEqual(3);
        AssertBool(ev.ExplosionDust).IsTrue();
        AssertFloat(blast.Ai1).IsEqual(1f);
        AssertFloat(blast.VelocityXPx).IsEqual(0f);
        AssertFloat(blast.VelocityYPx).IsEqual(0f);
        AssertFloat(blast.Alpha).IsEqual(255f);
        AssertBool(ev.ExplosionFinished).IsFalse();
        blast = OldOnesArmyEnemy.StepAi108State(blast, Ctx(), kobold, ref ev);
        AssertBool(ev.ExplosionFinished).IsFalse();
        blast = OldOnesArmyEnemy.StepAi108State(blast, Ctx(), kobold, ref ev);
        AssertBool(ev.ExplosionFinished).IsTrue();

        // Kobold within 64px of target enters state3 even without solid.
        ev = new OldOnesArmyEnemy.Ai108Events();
        var near = OldOnesArmyEnemy.StepAi108State(
            State(ai0: 2, vy: 8f), Ctx(tx: 0f, ty: 50f, solid: false),
            kobold, ref ev);
        AssertInt(near.Ai0).IsEqual(3);
        AssertBool(ev.ExplosionDust).IsTrue();
    }
}
