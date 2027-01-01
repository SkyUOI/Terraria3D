using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-BETSY-AI110: pure vanilla 1.4.6.2 AI_110_Betsy tests for NPC 551.
/// </summary>
[TestSuite]
public partial class Ai110BetsyTests
{
    private static Boss.Ai110State MakeState(
        float cx = 200f, float cy = 200f, float vx = 0f, float vy = 0f,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f,
        int direction = 1, float rotation = 0f) => new()
        {
            CenterXPx = cx,
            CenterYScreenPx = cy,
            VelocityXPx = vx,
            VelocityYScreenPx = vy,
            Rotation = rotation,
            Direction = direction,
            SpriteDirection = direction,
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
        };

    private static Boss.Ai110Context MakeCtx(float tx, float ty,
        int nearbyWyverns = 0) => new()
        {
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            NearbyWyvernCount = nearbyWyverns,
        };

    private static int FixedInt1(int _min, int _max) => 1;

    [TestCase]
    [RequireGodotRuntime]
    public void BetsyAi110IdleRepositionSelectsDashAndReturnsToReposition()
    {
        var state = MakeState(cx: 200f, cy: 200f);
        var ctx = MakeCtx(400f, 200f);
        var ev = new Boss.Ai110Events();
        for (int tick = 1; tick <= 9; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            AssertFloat(state.Ai0).IsEqual(0f);
            AssertFloat(state.Ai1).IsEqual(tick);
        }
        state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);

        int selectedTick = -1;
        for (int tick = 11; tick <= 40; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            if (ev.AttackSelected)
            {
                selectedTick = tick;
                AssertInt(ev.AttackState).IsEqual(2);
            }
        }
        AssertInt(selectedTick).IsEqual(40);
        AssertFloat(state.Ai0).IsEqual(2f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(1f);
        AssertFloat(state.SpriteDirection).IsEqual(1f);
        AssertFloat(MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
            state.VelocityYScreenPx * state.VelocityYScreenPx))
            .IsEqualApprox(23f, 0.001f);

        // Dash state 2: 30 ticks, wind sound at ai1==0, then reset to state1.
        state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
        AssertBool(ev.WindAttackSound).IsTrue();
        AssertFloat(state.Ai1).IsEqual(1f);
        for (int tick = 2; tick <= 30; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            AssertBool(ev.WindAttackSound).IsFalse();
        }
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);

        // Selection mapping by ai3 slot: 0/1/3->2,2/6->3,4->4,5->5,7->6.
        int[] slots = [0, 1, 2, 3, 4, 5, 6, 7];
        int[] expected = [2, 2, 3, 2, 4, 5, 3, 6];
        for (int i = 0; i < slots.Length; i++)
        {
            var slotState = MakeState(cx: 200f, cy: 200f, ai0: 1f,
                ai1: 29f, ai3: slots[i]);
            slotState = Boss.StepAi110Betsy(slotState, ctx, FixedInt1, ref ev);
            AssertInt(ev.AttackState).IsEqual(expected[i]);
            AssertFloat(slotState.Ai0).IsEqual(expected[i]);
        }
        // ai3==5 has 1/3 random skip to slot 6 -> FlameBreath.
        var skip = MakeState(ai0: 1f, ai1: 29f, ai3: 5f);
        skip = Boss.StepAi110Betsy(skip, ctx, (min, max) => 0, ref ev);
        AssertInt(ev.AttackState).IsEqual(3);
        AssertFloat(skip.Ai3).IsEqual(7f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BetsyAi110FlameBreathWindupProjectile687AndRotationMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, ai0: 3f);
        var ctx = MakeCtx(1000f, 1000f);
        var ev = new Boss.Ai110Events();
        int spawnTick = -1;
        float originX = 0, originY = 0, vx = 0, vy = 0;
        float stateVxAtSpawn = 0f;
        for (int tick = 1; tick <= 120; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            if (ev.FlameBreathSpawned)
            {
                spawnTick = tick;
                originX = ev.FlameOriginXPx;
                originY = ev.FlameOriginYPx;
                vx = ev.FlameVelocityXPx;
                vy = ev.FlameVelocityYPx;
                stateVxAtSpawn = state.VelocityXPx;
                AssertBool(ev.FlameBreathSound).IsTrue();
                AssertFloat(state.Ai0).IsEqual(3f);
                AssertFloat(state.Ai1).IsEqual(40f);
                AssertFloat(state.SpriteDirection).IsEqual(1f);
                AssertFloat(state.Direction).IsEqual(1f);
            }
        }
        AssertInt(spawnTick).IsEqual(40);
        AssertFloat(vx).IsEqual(10f);
        AssertFloat(vy).IsEqual(0f);
        // Target still >550px away after windup: source accelerates vx by +0.5.
        AssertFloat(stateVxAtSpawn).IsEqualApprox(10.5f, 0.0001f);
        AssertFloat(originX).IsGreater(200f);
        AssertFloat(originY).IsGreater(200f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);

        // Rotation approaches spriteDirection*pi/12 during active breath.
        var rot = MakeState(cx: 200f, cy: 200f, ai0: 3f, ai1: 70f);
        for (int i = 0; i < 20; i++)
            rot = Boss.StepAi110Betsy(rot, ctx, FixedInt1, ref ev);
        AssertFloat(rot.Rotation).IsEqualApprox(MathF.PI / 12f, 0.001f);

        // FlameBreath total 120 ticks returns to reposition state 1.
        var end = MakeState(cx: 200f, cy: 200f, ai0: 3f, ai1: 118f);
        end = Boss.StepAi110Betsy(end, ctx, FixedInt1, ref ev);
        AssertFloat(end.Ai0).IsEqual(3f);
        AssertFloat(end.Ai1).IsEqual(119f);
        end = Boss.StepAi110Betsy(end, ctx, FixedInt1, ref ev);
        AssertFloat(end.Ai0).IsEqual(1f);
        AssertFloat(end.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BetsyAi110FireballVolleySpawnsSixProjectilesAtExactTicks()
    {
        var state = MakeState(cx: 200f, cy: 200f, ai0: 4f);
        var ctx = MakeCtx(800f, 200f);
        var ev = new Boss.Ai110Events();
        var fireTicks = new List<int>();
        int count = 0;
        float lastSpeed = 0f;
        for (int tick = 1; tick <= 180; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            if (ev.FireballSpawned)
            {
                count++;
                fireTicks.Add(tick);
                lastSpeed = MathF.Sqrt(ev.FireballVelocityXPx *
                    ev.FireballVelocityXPx +
                    ev.FireballVelocityYPx * ev.FireballVelocityYPx);
            }
            if (tick == 61)
            {
                // ai1==60 aim transition sets velocity to normalized(dir,.25)*12.
                AssertFloat(state.Ai0).IsEqual(4f);
                AssertFloat(state.Ai1).IsEqual(61f);
                AssertFloat(MathF.Abs(state.VelocityXPx)).IsGreater(10f);
            }
        }
        AssertInt(count).IsEqual(6);
        int[] expected = [70, 80, 90, 100, 110, 120];
        for (int i = 0; i < expected.Length; i++)
            AssertInt(fireTicks[i]).IsEqual(expected[i]);
        AssertFloat(lastSpeed).IsEqualApprox(12f, 0.001f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BetsyAi110FlyingCircleMovementAndSoundMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, vx: 32f, vy: 0f,
            ai0: 5f, direction: 1);
        var ctx = MakeCtx(300f, 200f);
        var ev = new Boss.Ai110Events();
        int soundTick = -1;
        for (int tick = 1; tick <= 60; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            if (ev.FlyingCircleSound) soundTick = tick;
            if (tick == 1)
            {
                AssertFloat(state.Ai0).IsEqual(5f);
                AssertFloat(state.Ai1).IsEqual(1f);
            }
            if (tick == 59)
            {
                AssertFloat(state.Ai0).IsEqual(5f);
                AssertFloat(state.Ai1).IsEqual(59f);
            }
        }
        AssertInt(soundTick).IsEqual(2);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        // At tick 60 state resets to 1 and same-tick end rotation steers -0.04.
        AssertFloat(state.Rotation).IsEqualApprox(-0.04f, 0.001f);
        AssertFloat(MathF.Abs(state.CenterXPx - 200f)).IsGreater(10f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BetsyAi110SummonScreamGroundHitsAndWyvernTriggersMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, ai0: 6f);
        var ctx = MakeCtx(300f, 200f);
        var ev = new Boss.Ai110Events();
        int screamTick = -1;
        var groundTicks = new List<int>();
        var summonTicks = new List<int>();
        for (int tick = 1; tick <= 90; tick++)
        {
            state = Boss.StepAi110Betsy(state, ctx, FixedInt1, ref ev);
            if (ev.SummonScreamSound) screamTick = tick;
            if (ev.GroundDestruction) groundTicks.Add(tick);
            if (ev.WyvernSummon) summonTicks.Add(tick);
        }
        AssertInt(screamTick).IsEqual(2);
        AssertInt(groundTicks.Count).IsEqual(3);
        AssertInt(groundTicks[0]).IsEqual(21);
        AssertInt(groundTicks[1]).IsEqual(26);
        AssertInt(groundTicks[2]).IsEqual(31);
        AssertInt(summonTicks.Count).IsEqual(3);
        AssertInt(summonTicks[0]).IsEqual(21);
        AssertInt(summonTicks[1]).IsEqual(46);
        AssertInt(summonTicks[2]).IsEqual(71);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);

        // More than 4 existing wyverns suppress summon triggers (still screams).
        var capped = MakeState(cx: 200f, cy: 200f, ai0: 6f);
        var cappedCtx = MakeCtx(300f, 200f, nearbyWyverns: 5);
        int cappedSummons = 0;
        for (int tick = 1; tick <= 90; tick++)
        {
            capped = Boss.StepAi110Betsy(capped, cappedCtx, FixedInt1, ref ev);
            if (ev.WyvernSummon) cappedSummons++;
        }
        AssertInt(cappedSummons).IsEqual(0);
    }
}
