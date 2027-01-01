using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.entities.bosses;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-CULTIST-DRAGON: pure coverage for vanilla Phantasm Dragon
/// AI_006_Worms (NPC.cs 43151-44226) for NPC 454 head and 455-459 followers:
/// alpha fade/immunity, 16px grid steering, close reverse boost, downward
/// push, rotation/frame counter, spawn pattern and 36px follower snap/fade.
/// </summary>
[TestSuite]
public partial class CultistDragonAi006Tests
{
    private static CultistDragon.Ai006HeadContext HeadCtx(
        float selfX = 0f, float selfY = 0f, float playerX = 0f, float playerY = 0f,
        bool available = true, bool alive = true) => new()
        {
            TargetAvailable = available,
            TargetAlive = alive,
            SelfCenterXPx = selfX,
            SelfCenterYScreenPx = selfY,
            PlayerCenterXPx = playerX,
            PlayerCenterYScreenPx = playerY,
            SelfTopYScreenPx = selfY - 16f,
            PlayerTopYScreenPx = playerY - 21f,
        };

    private static CultistDragon.Ai006HeadState StepHead(
        CultistDragon.Ai006HeadState state,
        CultistDragon.Ai006HeadContext ctx) =>
        CultistDragon.StepAi006Head(state, ctx);

    [TestCase]
    [RequireGodotRuntime]
    public void SpawnPatternAndAlphaFadeImmunityMatchVanilla()
    {
        int body1 = 0, body2 = 0, body3 = 0, body4 = 0, tail = 0;
        var body1Idx = new System.Collections.Generic.List<int>();
        for (int i = 0; i < 30; i++)
        {
            int id = CultistDragon.Ai006TrailingNpcId(i);
            if (id == 455) { body1++; body1Idx.Add(i); }
            else if (id == 456) body2++;
            else if (id == 457) body3++;
            else if (id == 458) body4++;
            else if (id == 459) tail++;
        }
        AssertInt(body1).IsEqual(6);
        AssertInt(body2).IsEqual(21);
        AssertInt(body3).IsEqual(1);
        AssertInt(body4).IsEqual(1);
        AssertInt(tail).IsEqual(1);
        AssertInt(body1Idx[0]).IsEqual(2);
        AssertInt(body1Idx[5]).IsEqual(22);
        AssertInt(CultistDragon.Ai006TrailingNpcId(27)).IsEqual(457);
        AssertInt(CultistDragon.Ai006TrailingNpcId(28)).IsEqual(458);
        AssertInt(CultistDragon.Ai006TrailingNpcId(29)).IsEqual(459);

        // Head starts alpha 255; dontTakeDamage/dust while pre-alpha > 0 and
        // fades 42/tick to 0 (NPC.cs 43170-43185).
        var state = new CultistDragon.Ai006HeadState { Alpha = 255f };
        var ctx = HeadCtx(available: false);
        AssertFloat(state.Alpha).IsEqual(255f);
        state = StepHead(state, ctx);
        AssertBool(state.ImmuneThisTick).IsTrue();
        AssertBool(state.DustThisTick).IsTrue();
        AssertFloat(state.Alpha).IsEqual(213f);
        for (int i = 0; i < 5; i++) state = StepHead(state, ctx);
        AssertFloat(state.Alpha).IsEqual(3f);
        AssertBool(state.ImmuneThisTick).IsTrue();
        state = StepHead(state, ctx);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(state.ImmuneThisTick).IsTrue(); // pre-alpha was 3 > 0
        state = StepHead(state, ctx);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(state.ImmuneThisTick).IsFalse();
        AssertBool(state.DustThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HeadSteeringGridSnapReverseBoostAndDownwardPushMatchVanilla()
    {
        // Vertical target far below: grid snap (0,100)->dy=96 normalized to20;
        // velocity starts 0, falls into vertical steering branch:
        // vy += .55*1.1 = .605; sum<10 => vx -= .55 = -.55.
        var state = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
        };
        state = StepHead(state, HeadCtx(0f, 0f, 0f, 100f));
        AssertFloat(state.VelocityXPx).IsEqualApprox(-0.55f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(0.605f, 0.0001f);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.FrameCounter).IsEqual(1f);
        AssertFloat(state.Rotation).IsEqualApprox(
            System.MathF.Atan2(0.605f, -0.55f) + System.MathF.PI / 2f, 0.0001f);

        // Downward push: self top-left Y > player top-left Y (self lower on screen).
        // vx==0 -> vx -= direction then *1.1 => -1.1 for direction 1, +1.1 for -1.
        var down1 = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
        };
        down1 = StepHead(down1, HeadCtx(0f, 200f, 0f, 100f));
        AssertFloat(down1.VelocityXPx).IsEqualApprox(-1.1f, 0.0001f);
        AssertFloat(down1.VelocityYScreenPx).IsEqual(0f);
        var down2 = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = -1,
        };
        down2 = StepHead(down2, HeadCtx(0f, 200f, 0f, 100f));
        AssertFloat(down2.VelocityXPx).IsEqualApprox(1.1f, 0.0001f);

        // Close (<300px) opposite-sign velocity: flag8 boosts speed *1.1 without
        // normal steering when |vx|+|vy| (10) > accel/2 and < maxSpeed 20.
        var reverse = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
            VelocityXPx = 5f,
            VelocityYScreenPx = 5f,
        };
        reverse = StepHead(reverse, HeadCtx(0f, 0f, -32f, 32f));
        AssertFloat(reverse.VelocityXPx).IsEqualApprox(5.5f, 0.0001f);
        AssertFloat(reverse.VelocityYScreenPx).IsEqualApprox(5.5f, 0.0001f);

        // Same-sign normal steering: grid dx=96 -> target dx=20, state vx=10 ->
        // vx += accel .55; vy unchanged. Self top (-16) <= player top (8-21=-13).
        var same = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
            VelocityXPx = 10f,
            VelocityYScreenPx = 0f,
        };
        same = StepHead(same, HeadCtx(0f, 0f, 100f, 8f));
        AssertFloat(same.VelocityXPx).IsEqualApprox(10.55f, 0.0001f);
        AssertFloat(same.VelocityYScreenPx).IsEqual(0f);
        AssertInt(same.SpriteDirection).IsEqual(-1);

        // Frame counter ramps +1/tick to 4 while target within 350px and within
        // a 90-degree forward cone, then decrements when target unavailable.
        var anim = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
            VelocityXPx = 0f,
            VelocityYScreenPx = 10f,
        };
        for (int i = 0; i < 6; i++)
            anim = StepHead(anim, HeadCtx(0f, 0f, 0f, 100f));
        AssertFloat(anim.FrameCounter).IsEqual(4f);
        anim = StepHead(anim, HeadCtx(available: false));
        AssertFloat(anim.FrameCounter).IsEqual(3f);

        // Target dead still applies the downward push branch.
        var dead = new CultistDragon.Ai006HeadState
        {
            Alpha = 0f,
            DirectionSign = 1,
            VelocityXPx = 15f,
            VelocityYScreenPx = -5f,
        };
        dead = StepHead(dead, HeadCtx(0f, 0f, 0f, 0f, alive: false));
        AssertFloat(dead.VelocityXPx).IsEqual(15f);
        AssertFloat(dead.VelocityYScreenPx).IsEqualApprox(-5.55f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FollowerSnapFadeParentGateAndChainMatchVanilla()
    {
        // Parent alpha >= 85: follower does not fade, remains immune if alpha>0,
        // no dust.
        var follower = new CultistDragon.Ai006FollowerState
        {
            Alpha = 255f,
            PositionXPx = 0f,
            PositionYScreenPx = 100f,
            SpriteDirection = 1,
        };
        var moved = CultistDragon.StepAi006Follower(follower, 255f, 0f, 0f, true);
        AssertFloat(moved.Alpha).IsEqual(255f);
        AssertBool(moved.ImmuneThisTick).IsTrue();
        AssertBool(moved.DustThisTick).IsFalse();
        // 100px -> snap to 36px from parent at (0,0): y 100 -> 36.
        AssertFloat(moved.PositionXPx).IsEqual(0f);
        AssertFloat(moved.PositionYScreenPx).IsEqual(36f);
        AssertFloat(moved.Rotation).IsEqualApprox(0f, 0.001f);
        AssertInt(moved.SpriteDirection).IsEqual(1);

        // Parent alpha < 85 fades follower 42/tick and emits dust while immune.
        var fading = CultistDragon.StepAi006Follower(follower, 84f, 0f, 0f, true);
        AssertFloat(fading.Alpha).IsEqual(213f);
        AssertBool(fading.DustThisTick).IsTrue();
        var toZero = fading;
        for (int i = 0; i < 5; i++)
            toZero = CultistDragon.StepAi006Follower(toZero, 0f, 0f, 0f, true);
        AssertFloat(toZero.Alpha).IsEqual(3f);
        toZero = CultistDragon.StepAi006Follower(toZero, 0f, 0f, 0f, true);
        AssertFloat(toZero.Alpha).IsEqual(0f);
        AssertBool(toZero.ImmuneThisTick).IsTrue();
        toZero = CultistDragon.StepAi006Follower(toZero, 0f, 0f, 0f, true);
        AssertBool(toZero.ImmuneThisTick).IsFalse();
        AssertBool(toZero.DustThisTick).IsFalse();

        // Missing parent sets ParentMissing and leaves position/alpha untouched.
        var missing = CultistDragon.StepAi006Follower(follower, 0f, 50f, 50f, false);
        AssertBool(missing.ParentMissing).IsTrue();
        AssertFloat(missing.PositionYScreenPx).IsEqual(100f);
        AssertFloat(missing.Alpha).IsEqual(255f);

        // Sequential chain: parent head (0,0), followers at x=100 and x=200;
        // first snaps to x=36 then second uses updated parent at x=36 -> x=72.
        var f0 = new CultistDragon.Ai006FollowerState
        {
            Alpha = 0f,
            PositionXPx = 100f,
            PositionYScreenPx = 0f,
            SpriteDirection = 1,
        };
        var f1 = new CultistDragon.Ai006FollowerState
        {
            Alpha = 0f,
            PositionXPx = 200f,
            PositionYScreenPx = 0f,
            SpriteDirection = 1,
        };
        f0 = CultistDragon.StepAi006Follower(f0, 0f, 0f, 0f, true);
        AssertFloat(f0.PositionXPx).IsEqualApprox(36f, 0.001f);
        AssertFloat(f0.PositionYScreenPx).IsEqual(0f);
        AssertInt(f0.SpriteDirection).IsEqual(1);
        AssertFloat(f0.Rotation).IsEqualApprox(
            System.MathF.PI + System.MathF.PI / 2f, 0.001f);
        f1 = CultistDragon.StepAi006Follower(f1, 0f, f0.PositionXPx,
            f0.PositionYScreenPx, true);
        AssertFloat(f1.PositionXPx).IsEqualApprox(72f, 0.001f);
        AssertFloat(System.MathF.Abs(f1.PositionXPx - f0.PositionXPx)).IsEqualApprox(36f, 0.001f);
    }
}
