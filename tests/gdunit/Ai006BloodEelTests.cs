using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-BLOOD-EEL: pure vanilla 1.4.6.2 AI_006 type 621 Blood Eel head
/// and 622/623 segment link follow tests.
/// </summary>
[TestSuite]
public partial class Ai006BloodEelTests
{
    private static BloodMoonFishingEnemy.Ai006EelState State(
        float cx = 100f, float cy = 0f, float vx = 0f, float vyScreen = 0f,
        float alpha = 0f, int direction = 1) => new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            VelocityXPx = vx,
            VelocityYScreenPx = vyScreen,
            Rotation = 0f,
            Direction = direction,
            SpriteDirection = 1,
            Alpha = alpha,
        };

    private static BloodMoonFishingEnemy.Ai006EelContext Ctx(
        float tx = 300f, float ty = 100f, bool alive = true,
        bool day = false) => new()
        {
            TargetAlive = alive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            DayTime = day,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void BloodEelAi006AlphaFadeAndDayDespawnMatchVanilla()
    {
        var ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var spawn = BloodMoonFishingEnemy.StepAi006EelHead(
            State(cx: 100f, cy: 100f, alpha: 255f),
            Ctx(tx: 300f, ty: 100f), ref ev);
        AssertBool(spawn.DontTakeDamage).IsTrue();
        AssertBool(ev.SpawnDust2).IsTrue();
        AssertFloat(spawn.Alpha).IsEqual(213f);
        // Below/at same target height branch: position.Y(screen) > target top-left.
        // vx==0, direction=1 => vx -=1 then *=1.1 => -1.1.
        AssertFloat(spawn.VelocityXPx).IsEqualApprox(-1.1f, 0.0001f);
        AssertFloat(spawn.CenterXPx).IsEqualApprox(98.9f, 0.0001f);
        AssertFloat(spawn.CenterYPx).IsEqualApprox(100f, 0.0001f);
        AssertFloat(spawn.Rotation).IsEqualApprox(MathF.PI + MathF.PI / 2f, 0.0001f);

        // Second fade tick: 213-42=171.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var fade = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 213f, cx: 100f, cy: 0f),
            Ctx(alive: false), ref ev);
        AssertFloat(fade.Alpha).IsEqual(171f);

        // Daytime adds screen velocity.Y += 1 and EncourageDespawn request.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var day = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, cx: 100f, cy: 0f, direction: 1),
            Ctx(alive: false, day: true), ref ev);
        AssertBool(ev.DayDespawn).IsTrue();
        AssertFloat(day.VelocityYScreenPx).IsEqual(1f);
        AssertFloat(day.VelocityXPx).IsEqualApprox(-1.1f, 0.0001f);

        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var night = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, cx: 100f, cy: 0f, direction: 1),
            Ctx(alive: false, day: false), ref ev);
        AssertBool(ev.DayDespawn).IsFalse();
        AssertFloat(night.VelocityYScreenPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BloodEelAi006Flag3SteeringAndOppositeBoostMatchVanilla()
    {
        // AbsX > AbsY branch from rest: desired=(15*192/L,15*96/L),
        // L=sqrt(192^2+96^2); vx += .45*1.1=.495; speed<7.5 nudges
        // vy -= .45 (vy==0 takes else). Position integrates velocity.
        var ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var steer = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, cx: 100f, cy: 0f), Ctx(tx: 300f, ty: 100f),
            ref ev);
        AssertFloat(steer.VelocityXPx).IsEqualApprox(0.495f, 0.0001f);
        AssertFloat(steer.VelocityYScreenPx).IsEqualApprox(-0.45f, 0.0001f);
        AssertFloat(steer.CenterXPx).IsEqualApprox(100.495f, 0.0001f);
        AssertFloat(steer.CenterYPx).IsEqualApprox(-0.45f, 0.0001f);
        AssertFloat(steer.Rotation).IsEqualApprox(
            MathF.Atan2(-0.45f, 0.495f) + MathF.PI / 2f, 0.0001f);

        // Opposite-velocity boost when |vx|+|vy|>.225 and distance<120:
        // velocity (-2,-2) * 1.1 = (-2.2,-2.2); steering skipped.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var boost = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, cx: 100f, cy: 0f, vx: -2f, vyScreen: -2f),
            Ctx(tx: 128f, ty: 100f), ref ev);
        AssertFloat(boost.VelocityXPx).IsEqualApprox(-2.2f, 0.0001f);
        AssertFloat(boost.VelocityYScreenPx).IsEqualApprox(-2.2f, 0.0001f);

        // Below/player-dead branch with |vx|>=7.5: else-if vy> -15 => vy -= .45.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var fast = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, cx: 100f, cy: 100f, vx: 8f),
            Ctx(tx: 300f, ty: 100f), ref ev);
        AssertFloat(fast.VelocityXPx).IsEqual(8f);
        AssertFloat(fast.VelocityYScreenPx).IsEqualApprox(-0.45f, 0.0001f);

        // SpriteDirection from old velocity.X: negative -> 1; positive -> -1.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var sprite = BloodMoonFishingEnemy.StepAi006EelHead(
            State(alpha: 0f, vx: -3f), Ctx(alive: false), ref ev);
        AssertInt(sprite.SpriteDirection).IsEqual(1);
        AssertFloat(BloodMoonFishingEnemy.Ai006EelSnap16(100f)).IsEqual(96f);
        AssertFloat(BloodMoonFishingEnemy.Ai006EelSnap16(-20f)).IsEqual(-16f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BloodEelAi006SegmentFollowAndAlphaCascadeMatchVanilla()
    {
        // Predecessor 48px away, spacing 24 -> moves exactly 24px to distance 24.
        var ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var seg = new BloodMoonFishingEnemy.Ai006EelState
        {
            CenterXPx = 148f,
            CenterYPx = 100f,
            Alpha = 255f,
            SpriteDirection = 1,
        };
        seg = BloodMoonFishingEnemy.StepAi006EelSegment(seg, 100f, 100f,
            predecessorAlpha: 0f, predecessorAlive: true, ref ev);
        AssertFloat(seg.CenterXPx).IsEqualApprox(124f, 0.0001f);
        AssertFloat(seg.CenterYPx).IsEqualApprox(100f, 0.0001f);
        AssertFloat(seg.Alpha).IsEqual(213f);
        AssertBool(ev.SpawnDust2).IsTrue();
        AssertInt(seg.SpriteDirection).IsEqual(1);
        AssertFloat(seg.Rotation).IsEqualApprox(MathF.PI + 1.57f, 0.0001f);

        // Predecessor alpha >=85 does not fade this segment; still dusty.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var wait = new BloodMoonFishingEnemy.Ai006EelState
        {
            CenterXPx = 100f,
            CenterYPx = 100f,
            Alpha = 255f,
        };
        wait = BloodMoonFishingEnemy.StepAi006EelSegment(wait, 100f, 100f,
            predecessorAlpha: 85f, predecessorAlive: true, ref ev);
        AssertFloat(wait.Alpha).IsEqual(255f);
        AssertFloat(wait.CenterXPx).IsEqual(100f);
        AssertFloat(wait.CenterYPx).IsEqual(100f);

        // Zero-distance guard keeps finite values; predecessor below 85 fades.
        ev = new BloodMoonFishingEnemy.Ai006EelEvents();
        var stacked = new BloodMoonFishingEnemy.Ai006EelState
        {
            CenterXPx = 50f,
            CenterYPx = 60f,
            Alpha = 255f,
        };
        stacked = BloodMoonFishingEnemy.StepAi006EelSegment(stacked, 50f, 60f,
            predecessorAlpha: 84f, predecessorAlive: false, ref ev);
        AssertFloat(stacked.CenterXPx).IsEqual(50f);
        AssertFloat(stacked.CenterYPx).IsEqual(60f);
        AssertFloat(stacked.Alpha).IsEqual(213f);
    }
}
