using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.items;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI102-NEBULA-ORB: pure coverage for vanilla Projectile 574 AI_102
/// (Projectile.cs 28541-28745): parent 420 kill, 180-tick follow shift and
/// 0.15/0.075 acceleration cap 6, 1/10 dust 242, AngleLerp .2 rotation toward
/// target or velocity, frame=1, and 180-tick normalized 8px/tick jittered 576
/// firing with ai0 reset.
/// </summary>
[TestSuite]
public partial class NebulaOrbAi102Tests
{
    private static NebulaOrbAi102.Context Ctx(
        bool parentActive = true, float parentX = 100f, float parentY = 0f,
        float parentMoveX = 0f, float parentMoveY = 0f,
        float selfX = 0f, float selfY = 0f,
        bool targetAvailable = true, float targetX = 100f, float targetY = 100f,
        bool canHit = true) => new()
        {
            ParentActive = parentActive,
            ParentCenterXPx = parentX,
            ParentCenterYScreenPx = parentY,
            ParentMoveXPx = parentMoveX,
            ParentMoveYScreenPx = parentMoveY,
            SelfCenterXPx = selfX,
            SelfCenterYScreenPx = selfY,
            TargetAvailable = targetAvailable,
            TargetCenterXPx = targetX,
            TargetCenterYScreenPx = targetY,
            CanHitTarget = canHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ParentMissingAndFollowAccelerationDustRotationFrameMatchVanilla()
    {
        int calls = 0;
        var none = new NebulaOrbAi102.State { Ai0 = 170f, VelocityXPx = 4f };
        var ev = new NebulaOrbAi102.Events();
        var killed = NebulaOrbAi102.Step(none, Ctx(parentActive: false), ev,
            (_, _) => { calls++; return 0; });
        AssertBool(ev.ParentKilled).IsTrue();
        AssertFloat(killed.Ai0).IsEqual(170f); // returns before ai0++
        AssertFloat(killed.VelocityXPx).IsEqual(4f);
        AssertInt(calls).IsEqual(0);

        // Tick 1 follow: parent shift (10,0); self becomes (10,0); sign +1 =>
        // vx += .15; dust roll 1 != 0 -> no dust; aim toward target.
        var state = new NebulaOrbAi102.State();
        state = NebulaOrbAi102.Step(state,
            Ctx(parentX: 100f, parentMoveX: 10f, selfX: 0f, selfY: 0f,
                targetX: 100f, targetY: 100f, canHit: true),
            ev, (_, max) => max - 1);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(ev.FollowShiftXPx).IsEqual(10f);
        AssertFloat(ev.FollowShiftYScreenPx).IsEqual(0f);
        AssertBool(ev.Dust242).IsFalse();
        AssertInt(state.Frame).IsEqual(1);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(0f);
        float aim = System.MathF.Atan2(100f - 0f, 100f - 10f);
        float expectedRot = (aim + System.MathF.PI / 2f) * 0.2f;
        AssertFloat(state.Rotation).IsEqualApprox(expectedRot, 0.001f);

        // Dust roll 0 triggers; !CanHitTarget rotates toward velocity angle.
        var noLos = new NebulaOrbAi102.State
        {
            VelocityXPx = 0f,
            VelocityYScreenPx = 5f,
            Rotation = 0f,
        };
        noLos = NebulaOrbAi102.Step(noLos,
            Ctx(parentX: 0f, selfX: 0f, selfY: 0f, canHit: false),
            ev, (_, _) => 0);
        AssertBool(ev.Dust242).IsTrue();
        // velocity angle pi/2 + pi/2 = pi; AngleLerp .2 => .2*pi.
        AssertFloat(noLos.Rotation).IsEqualApprox(
            System.MathF.PI * 0.2f, 0.001f);

        // Cap 6px/tick.
        var cap = new NebulaOrbAi102.State { VelocityXPx = 5.99f };
        cap = NebulaOrbAi102.Step(cap, Ctx(parentX: 500f, canHit: false), ev,
            (_, max) => max - 1);
        AssertFloat(cap.VelocityXPx).IsEqualApprox(6f, 0.0001f);
        AssertFloat(cap.VelocityYScreenPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FireEvery180TicksResetsAi0AndUsesJitterScaleNormalize()
    {
        // ai0 179 -> 180: follow block skipped, launch direction with
        // jitter (-50,-50), scale .8 each, normalized*8; ai0 resets 0.
        var state = new NebulaOrbAi102.State
        {
            Ai0 = 179f,
            VelocityXPx = 3f,
            VelocityYScreenPx = -2f,
            Rotation = 0.7f,
            Frame = 1,
        };
        var calls = new List<(int Min, int Max)>();
        int Fake(int min, int max)
        {
            calls.Add((min, max));
            return min;
        }
        var ev = new NebulaOrbAi102.Events();
        state = NebulaOrbAi102.Step(state,
            Ctx(selfX: 0f, selfY: 0f, targetX: 100f, targetY: 0f, canHit: true),
            ev, Fake);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertBool(ev.Fire576).IsTrue();
        AssertBool(ev.ParentKilled).IsFalse();
        AssertFloat(state.VelocityXPx).IsEqual(3f); // unchanged by fire
        AssertFloat(state.VelocityYScreenPx).IsEqual(-2f);
        AssertFloat(state.Rotation).IsEqual(0.7f); // post block not reached
        AssertInt(state.Frame).IsEqual(1);
        AssertInt(calls.Count).IsEqual(4);
        AssertInt(calls[0].Min).IsEqual(-50);
        AssertInt(calls[0].Max).IsEqual(51);
        AssertInt(calls[1].Min).IsEqual(-50);
        AssertInt(calls[1].Max).IsEqual(51);
        AssertInt(calls[2].Min).IsEqual(80);
        AssertInt(calls[2].Max).IsEqual(121);
        AssertInt(calls[3].Min).IsEqual(80);
        AssertInt(calls[3].Max).IsEqual(121);
        var expected = System.Numerics.Vector2.Normalize(new(40f, -40f)) * 8f;
        AssertFloat(ev.LaunchVelocityXPx).IsEqualApprox(expected.X, 0.001f);
        AssertFloat(ev.LaunchVelocityYScreenPx).IsEqualApprox(expected.Y, 0.001f);

        // No line of sight: direction still computed, but no 576 spawned; ai0 resets.
        var noLos = new NebulaOrbAi102.State { Ai0 = 179f };
        var ev2 = new NebulaOrbAi102.Events();
        noLos = NebulaOrbAi102.Step(noLos,
            Ctx(selfX: 0f, selfY: 0f, targetX: 0f, targetY: 0f, canHit: false),
            ev2, (min, _) => min);
        AssertFloat(noLos.Ai0).IsEqual(0f);
        AssertBool(ev2.Fire576).IsFalse();
        // Jitter maps zero delta to (-50,-50) -> normalized (-.707,-.707)*8.
        AssertFloat(ev2.LaunchVelocityXPx).IsEqualApprox(-5.656854f, 0.001f);
        AssertFloat(ev2.LaunchVelocityYScreenPx).IsEqualApprox(-5.656854f, 0.001f);

        // Target unavailable still resets ai0=0 without firing or random calls.
        var unavailable = new NebulaOrbAi102.State { Ai0 = 179f };
        int noCalls = 0;
        var ev3 = new NebulaOrbAi102.Events();
        unavailable = NebulaOrbAi102.Step(unavailable,
            Ctx(targetAvailable: false, canHit: false), ev3,
            (_, _) => { noCalls++; return 0; });
        AssertFloat(unavailable.Ai0).IsEqual(0f);
        AssertBool(ev3.Fire576).IsFalse();
        AssertInt(noCalls).IsEqual(0);

        // Next tick restarts follow cycle at ai0=1.
        var next = NebulaOrbAi102.Step(new NebulaOrbAi102.State(),
            Ctx(), ev, (_, max) => max - 1);
        AssertFloat(next.Ai0).IsEqual(1f);
    }
}
