using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.items;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI102-STARDUST-SEED: pure coverage for vanilla Projectile 539
/// AI_102 (Projectile.cs 28541-28745): 210-tick parent 407 follow shift and
/// 0.15/0.075 acceleration capped at 6, frame 4-tick / rotation=vx*.1,
/// launch tick jitter and 16px/tick velocity, post-launch AngleLerp .4,
/// 2-tick frames, dust rolls and parent loss launch fallback.
/// </summary>
[TestSuite]
public partial class StardustSeedAi102Tests
{
    private static StardustSeedAi102.Context Ctx(
        bool parentActive = true, float parentX = 0f, float parentY = 0f,
        float parentMoveX = 0f, float parentMoveY = 0f,
        float selfX = 0f, float selfY = 0f,
        float targetX = 100f, float targetY = 0f) => new()
        {
            ParentActive = parentActive,
            ParentCenterXPx = parentX,
            ParentCenterYScreenPx = parentY,
            ParentMoveXPx = parentMoveX,
            ParentMoveYScreenPx = parentMoveY,
            SelfCenterXPx = selfX,
            SelfCenterYScreenPx = selfY,
            TargetCenterXPx = targetX,
            TargetCenterYScreenPx = targetY,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void FollowShiftAccelerationCapFramesAndInitialDustMatchVanilla()
    {
        var state = new StardustSeedAi102.State();
        var ev = new StardustSeedAi102.Events();
        // Tick 1: parent shifted (+10,0) px; self becomes (10,0), parent at (100,0)
        // => signX=+1, vx += .15; signY=0. Dust Next(12) min=0 triggers.
        state = StardustSeedAi102.Step(state, Ctx(
            parentX: 100f, parentMoveX: 10f, selfX: 0f), ev,
            (min, _) => min);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(ev.FollowShiftXPx).IsEqual(10f);
        AssertFloat(ev.FollowShiftYScreenPx).IsEqual(0f);
        AssertBool(ev.PreDust180).IsTrue();
        AssertBool(ev.Launched).IsFalse();
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(0f);
        AssertFloat(state.Rotation).IsEqualApprox(0.015f, 0.0001f);
        AssertFloat(state.FrameCounter).IsEqual(1f);
        AssertInt(state.Frame).IsEqual(0);

        // Sign Y acceleration 0.075.
        var yState = StardustSeedAi102.Step(new StardustSeedAi102.State(),
            Ctx(parentY: 100f), new StardustSeedAi102.Events(), (min, _) => 1);
        AssertFloat(yState.VelocityYScreenPx).IsEqualApprox(0.075f, 0.0001f);

        // Speed cap 6: (5.99,0) + .15 => 6.14 scaled to length 6.
        var capped = new StardustSeedAi102.State { VelocityXPx = 5.99f };
        capped = StardustSeedAi102.Step(capped, Ctx(parentX: 500f), ev,
            (min, _) => 1);
        AssertFloat(capped.VelocityXPx).IsEqualApprox(6f, 0.0001f);
        AssertFloat(capped.VelocityYScreenPx).IsEqual(0f);

        // Frame advances at 4-tick intervals: tick 4 => frame 1, counter 0.
        var frame = new StardustSeedAi102.State();
        for (int i = 0; i < 4; i++)
            frame = StardustSeedAi102.Step(frame, Ctx(), ev, (min, _) => 1);
        AssertFloat(frame.FrameCounter).IsEqual(0f);
        AssertInt(frame.Frame).IsEqual(1);
        for (int i = 0; i < 12; i++)
            frame = StardustSeedAi102.Step(frame, Ctx(), ev, (min, _) => 1);
        AssertInt(frame.Frame).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Tick210LaunchesWithJitterScaleNormalizeAndRandomOrder()
    {
        var state = new StardustSeedAi102.State
        {
            Ai0 = 209f,
            VelocityXPx = 2f,
            VelocityYScreenPx = 0f,
            Rotation = 0.2f,
        };
        var calls = new List<(int Min, int Max)>();
        int[] returns = [0, 0, 0, 0, 0, 0, 0, 0];
        int idx = 0;
        int Fake(int min, int max)
        {
            calls.Add((min, max));
            return idx < returns.Length ? min + returns[idx++] : min;
        }
        var ev = new StardustSeedAi102.Events();
        // Self (0,0), target (100,0): jitter (-50,-50) -> (50,-50);
        // multiplier 80% each -> (40,-40); normalized *16.
        state = StardustSeedAi102.Step(state,
            Ctx(parentX: 500f, selfX: 0f, targetX: 100f, targetY: 0f),
            ev, Fake);
        AssertFloat(state.Ai0).IsEqual(210f);
        AssertBool(ev.Launched).IsTrue();
        AssertBool(ev.ParentLost).IsFalse();
        AssertFloat(ev.FollowShiftXPx).IsEqual(0f); // follow block skipped at 210
        AssertBool(ev.PreDust180).IsFalse();
        AssertBool(ev.PostDust180).IsTrue();
        AssertBool(ev.PostDust176).IsTrue();
        var expected = new System.Numerics.Vector2(40f, -40f);
        expected = System.Numerics.Vector2.Normalize(expected) * 16f;
        AssertFloat(state.VelocityXPx).IsEqualApprox(expected.X, 0.001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(expected.Y, 0.001f);
        float launchAngle = System.MathF.Atan2(expected.Y, expected.X) +
            System.MathF.PI / 2f;
        float expectedRot = 0.2f + (launchAngle - 0.2f) * 0.4f;
        AssertFloat(state.Rotation).IsEqualApprox(expectedRot, 0.001f);
        // Random call order: jitter(-50,51) x2, multiplier(80,121) x2,
        // post dust (0,2), extra (0,50), post dust (0,3), extra (0,50).
        AssertInt(calls.Count).IsEqual(8);
        AssertInt(calls[0].Min).IsEqual(-50);
        AssertInt(calls[0].Max).IsEqual(51);
        AssertInt(calls[1].Min).IsEqual(-50);
        AssertInt(calls[1].Max).IsEqual(51);
        AssertInt(calls[2].Min).IsEqual(80);
        AssertInt(calls[2].Max).IsEqual(121);
        AssertInt(calls[3].Min).IsEqual(80);
        AssertInt(calls[3].Max).IsEqual(121);
        AssertInt(calls[4].Min).IsEqual(0);
        AssertInt(calls[4].Max).IsEqual(2);
        AssertInt(calls[5].Max).IsEqual(50);
        AssertInt(calls[6].Max).IsEqual(3);
        AssertInt(calls[7].Max).IsEqual(50);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ParentLossLaunchesSameTickAndPostLaunchSteeringMatchesVanilla()
    {
        // Parent disappears while ai0=9 (<210): vanilla sets ai0=210, still runs
        // the type-539 prelude (Next(12), frame, rotation=vx*.1) then launches and
        // post dust in the same tick.
        var state = new StardustSeedAi102.State
        {
            Ai0 = 9f,
            VelocityXPx = 3f,
            FrameCounter = 0f,
        };
        var calls = new List<(int Min, int Max)>();
        int Fake(int min, int max)
        {
            calls.Add((min, max));
            return max - 1; // no dust, max jitter/multiplier
        }
        var ev = new StardustSeedAi102.Events();
        state = StardustSeedAi102.Step(state,
            Ctx(parentActive: false, selfX: 0f, selfY: 0f,
                targetX: 100f, targetY: 0f), ev, Fake);
        AssertFloat(state.Ai0).IsEqual(210f);
        AssertBool(ev.ParentLost).IsTrue();
        AssertBool(ev.Launched).IsTrue();
        AssertBool(ev.PreDust180).IsFalse();
        AssertBool(ev.PostDust180).IsFalse();
        AssertBool(ev.PostDust176).IsFalse();
        // Prelude Next(12), launch 4 calls, post 2 calls.
        AssertInt(calls.Count).IsEqual(7);
        AssertInt(calls[0].Max).IsEqual(12);
        // Full-scale +50 jitter and 1.20 multiplier: (150,50)*1.2 = (180,60),
        // normalized *16.
        var expected = System.Numerics.Vector2.Normalize(new(180f, 60f)) * 16f;
        AssertFloat(state.VelocityXPx).IsEqualApprox(expected.X, 0.001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(expected.Y, 0.001f);
        // Prelude rotation=3*.1=.3; then AngleLerp .4 toward velAngle+pi/2.
        float targetAngle = System.MathF.Atan2(expected.Y, expected.X) +
            System.MathF.PI / 2f;
        float expectedRotation = 0.3f + (targetAngle - 0.3f) * 0.4f;
        AssertFloat(state.Rotation).IsEqualApprox(expectedRotation, 0.001f);

        // Post-launch ticks keep velocity, AngleLerp .4 each tick, frame every 2.
        var post = new StardustSeedAi102.State
        {
            Ai0 = 210f,
            VelocityXPx = 0f,
            VelocityYScreenPx = 16f,
            Rotation = 0f,
            FrameCounter = 0f,
            Frame = 0,
        };
        int afterIdx = 0;
        post = StardustSeedAi102.Step(post, Ctx(parentActive: false), ev,
            (min, _) => min + (afterIdx++ == 0 ? 0 : 1));
        AssertFloat(post.Ai0).IsEqual(211f);
        AssertBool(ev.Launched).IsFalse();
        AssertFloat(post.Rotation).IsEqualApprox(
            System.MathF.PI * 0.4f, 0.001f);
        AssertFloat(post.FrameCounter).IsEqual(1f);
        AssertInt(post.Frame).IsEqual(0);
        post = StardustSeedAi102.Step(post, Ctx(parentActive: false), ev,
            (min, max) => max - 1);
        AssertFloat(post.FrameCounter).IsEqual(0f);
        AssertInt(post.Frame).IsEqual(1);
        // Velocity stays exactly 16 px/tick after launch (no steering/loss drag).
        AssertFloat(post.VelocityXPx).IsEqual(0f);
        AssertFloat(post.VelocityYScreenPx).IsEqual(16f);
    }
}
