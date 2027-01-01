using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI105-AI106: vanilla 1.4.6.2 AI_105 (Eternia Crystal 548) and AI_106
/// (DD2 lane portal 549) pure fixed-60Hz state machine tests.
/// </summary>
[TestSuite]
public partial class Ai105Ai106CrystalPortalTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CrystalAi105CombatSpawnsPortalsOnceAtFirstTickAndResets180Counter()
    {
        var state = new EterniaCrystal.Ai105State();
        var ev = new EterniaCrystal.Ai105Events();
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(180);
        AssertInt((int)state.LocalAI0).IsEqual(1);
        AssertBool(ev.LightActive).IsTrue();
        AssertBool(ev.SpawnPortals).IsTrue();
        AssertBool(ev.RefreshArenaHitbox).IsTrue();

        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(179);
        AssertBool(ev.SpawnPortals).IsFalse();

        for (int i = 0; i < 178; i++)
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(1);
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(180);
        AssertInt((int)state.LocalAI0).IsEqual(1);
        AssertBool(ev.SpawnPortals).IsFalse();
        AssertBool(ev.RefreshArenaHitbox).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrystalAi105LossSceneTimelineMatchesVanilla()
    {
        var state = EterniaCrystal.BeginAi105Loss(new EterniaCrystal.Ai105State());
        AssertInt((int)state.Ai1).IsEqual(1);
        AssertBool(state.DontTakeDamageFromHostiles).IsTrue();
        var ev = new EterniaCrystal.Ai105Events();

        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(1);
        AssertBool(ev.ClosePortals).IsTrue();
        AssertBool(ev.ReportLoss).IsTrue();
        AssertBool(ev.SpawnDefeatProjectile).IsTrue();
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-1f / 96f, 0.0001f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertFloat(ev.RequestLight).IsEqual(0f);
        AssertBool(ev.AmbientDust).IsTrue();
        AssertInt(ev.AmbientDustAttempts).IsEqual(12);

        for (int tick = 2; tick <= 95; tick++)
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(95);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-95f / 96f, 0.0001f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(ev.ReportLoss).IsFalse();
        AssertBool(ev.SpawnDefeatProjectile).IsFalse();

        // ai0 == 96: velocity update is skipped and alpha starts +50/clamp255.
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(96);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-95f / 96f, 0.0001f);
        AssertFloat(state.Alpha).IsEqual(50f);
        for (int tick = 97; tick <= 100; tick++)
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertFloat(state.Alpha).IsEqual(250f);
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertFloat(state.Alpha).IsEqual(255f);
        for (int tick = 102; tick <= 105; tick++)
        {
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
            AssertFloat(state.Alpha).IsEqual(255f);
        }

        // Light ramp 480..600 and finish at ai0 >= 600.
        for (int tick = 106; tick <= 599; tick++)
        {
            float prevRequiredLight = EterniaCrystal.Ai105GetLerpValue(480f, 600f, tick, true);
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
            AssertInt((int)state.Ai0).IsEqual(tick);
            AssertBool(ev.FinishLoss).IsFalse();
            AssertFloat(ev.RequestLight).IsEqualApprox(prevRequiredLight, 0.0001f);
        }
        AssertFloat(ev.AmbientDustSkipThreshold).IsEqual(1f);
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(600);
        AssertBool(ev.FinishLoss).IsTrue();
        AssertBool(ev.FinishVictory).IsFalse();
        AssertBool(ev.LifeZero).IsTrue();
        AssertFloat(ev.RequestLight).IsEqualApprox(1f, 0.0001f);
        AssertBool(state.DontTakeDamageFromHostiles).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrystalAi105VictorySceneTimelineMatchesVanilla()
    {
        var state = EterniaCrystal.BeginAi105Victory(new EterniaCrystal.Ai105State());
        AssertInt((int)state.Ai1).IsEqual(2);
        AssertInt((int)state.Ai0).IsEqual(2);
        AssertBool(state.DontTakeDamageFromHostiles).IsTrue();
        var ev = new EterniaCrystal.Ai105Events();

        // ai0 2 -> 3: no scene trigger yet.
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(3);
        AssertBool(ev.WinSceneSound).IsFalse();
        AssertBool(ev.SpawnVictoryProjectile).IsFalse();

        // ai0 == 3: DD2_WinScene, close portals, Projectile 713.
        state = EterniaCrystal.StepAi105Crystal(state, ref ev);
        AssertInt((int)state.Ai0).IsEqual(4);
        AssertBool(ev.WinSceneSound).IsTrue();
        AssertBool(ev.ClosePortals).IsTrue();
        AssertBool(ev.SpawnVictoryProjectile).IsTrue();
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(
            MathF.Cos(4f / 120f * MathF.PI * 2f) * 0.25f - 0.25f, 0.0001f);

        // Velocity curve sample points.
        for (int tick = 5; tick <= 120; tick++)
        {
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
            float expected = MathF.Cos(tick / 120f * MathF.PI * 2f) * 0.25f - 0.25f;
            AssertFloat(state.VelocityYScreenPx).IsEqualApprox(expected, 0.0001f);
            if (tick == 30) AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-0.25f, 0.00001f);
            if (tick == 60) AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-0.5f, 0.00001f);
            if (tick == 100)
            {
                AssertInt((int)state.Ai0).IsEqual(100);
                AssertBool(ev.DustRing).IsTrue();
            }
        }
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(0f, 0.00001f);
        AssertInt(Array.IndexOf(EterniaCrystal.Ai105VictoryRingTicks, 100f)).IsEqual(0);

        var ringTicks = new List<int>();
        for (int tick = 121; tick <= 600; tick++)
        {
            state = EterniaCrystal.StepAi105Crystal(state, ref ev);
            AssertInt((int)state.Ai0).IsEqual(tick);
            AssertFloat(state.VelocityYScreenPx).IsEqual(0f);
            if (ev.DustRing) ringTicks.Add(tick);
            if (tick < 600)
            {
                AssertBool(ev.FinishVictory).IsFalse();
                if (tick <= 480) AssertFloat(ev.RequestLight).IsEqual(0f);
                else if (tick >= 570) AssertFloat(ev.RequestLight).IsEqualApprox(1f, 0.0001f);
            }
        }
        int[] expectedRings = [160, 220, 280, 340, 370, 400, 430, 460, 500, 520, 540];
        AssertInt(ringTicks.Count).IsEqual(expectedRings.Length);
        for (int i = 0; i < expectedRings.Length; i++)
            AssertInt(ringTicks[i]).IsEqual(expectedRings[i]);
        AssertBool(ev.FinishVictory).IsTrue();
        AssertBool(ev.FinishLoss).IsFalse();
        AssertBool(ev.LifeZero).IsTrue();
        AssertFloat(ev.RequestLight).IsEqualApprox(1f, 0.0001f);
        AssertBool(state.DontTakeDamageFromHostiles).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PortalAi106OpenIdleLoopAndLaneSpawnRateTimelineMatchesVanilla()
    {
        var state = Dd2LanePortal.CreateAi106State(leftGate: true);
        AssertInt((int)state.Ai2).IsEqual(0);
        var ctx = new Dd2LanePortal.Ai106Context
        {
            EnemySpawningIsOnHold = false,
            LaneSpawnRate = 60,
            CrystalExists = true,
            IsServerSide = true,
            IdleSoundActive = false,
        };
        var ev = new Dd2LanePortal.Ai106Events();
        var spawnTicks = new List<int>();
        int idleStartTick = -1;

        for (int tick = 1; tick <= 200; tick++)
        {
            state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
            AssertBool(ev.LightActive).IsTrue();
            if (tick == 1)
            {
                AssertBool(ev.OpenSound).IsTrue();
                AssertInt((int)state.LocalAI3).IsEqual(-1);
            }
            else
            {
                AssertBool(ev.OpenSound).IsFalse();
            }
            if (ev.IdleLoopStart)
            {
                if (idleStartTick < 0) idleStartTick = tick;
                ctx.IdleSoundActive = true;
            }
            if (ev.SpawnMonster)
            {
                spawnTicks.Add(tick);
                AssertBool(ev.LeftGate).IsTrue();
            }
            if (tick <= 180)
                AssertInt((int)state.LocalAI0).IsEqual(tick);
            else
                AssertInt((int)state.LocalAI0).IsEqual(180);
        }
        AssertInt(idleStartTick).IsEqual(152);
        AssertInt(spawnTicks.Count).IsEqual(3);
        AssertInt(spawnTicks[0]).IsEqual(60);
        AssertInt(spawnTicks[1]).IsEqual(120);
        AssertInt(spawnTicks[2]).IsEqual(180);
        AssertBool(state.DontTakeDamage).IsTrue();
        AssertInt((int)state.Ai1).IsEqual(0);

        // EnemySpawningIsOnHold freezes ai0 but not localAI0; right gate reports LeftGate=false.
        var right = Dd2LanePortal.CreateAi106State(leftGate: false);
        AssertInt((int)right.Ai2).IsEqual(1);
        var holdCtx = new Dd2LanePortal.Ai106Context
        {
            EnemySpawningIsOnHold = true,
            LaneSpawnRate = 90,
            CrystalExists = true,
            IsServerSide = true,
            IdleSoundActive = true,
        };
        for (int i = 0; i < 50; i++)
            right = Dd2LanePortal.StepAi106Portal(right, holdCtx, ref ev);
        AssertInt((int)right.Ai0).IsEqual(0);
        AssertInt((int)right.LocalAI0).IsEqual(50);
        holdCtx.EnemySpawningIsOnHold = false;
        for (int i = 0; i < 40; i++)
            right = Dd2LanePortal.StepAi106Portal(right, holdCtx, ref ev);
        AssertInt((int)right.Ai0).IsEqual(40);
        AssertBool(ev.SpawnMonster).IsFalse();
        for (int i = 0; i < 50; i++)
            right = Dd2LanePortal.StepAi106Portal(right, holdCtx, ref ev);
        AssertInt((int)right.Ai0).IsEqual(90);
        AssertBool(ev.SpawnMonster).IsTrue();
        AssertBool(ev.LeftGate).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PortalAi106ClosesWithoutCrystalAndClosesScaleSoundAndDiesAt550()
    {
        // No crystal at localAI0 >= 180 on server: enters close state.
        var state = Dd2LanePortal.CreateAi106State(leftGate: false);
        var ctx = new Dd2LanePortal.Ai106Context
        {
            EnemySpawningIsOnHold = true,
            LaneSpawnRate = 60,
            CrystalExists = false,
            IsServerSide = true,
            IdleSoundActive = false,
        };
        var ev = new Dd2LanePortal.Ai106Events();
        for (int tick = 1; tick <= 180; tick++)
            state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
        AssertInt((int)state.Ai1).IsEqual(1);
        AssertInt((int)state.Ai0).IsEqual(0);
        AssertBool(state.DontTakeDamage).IsTrue();

        // Closing scale/fade curve and final death at ai0 >= 550.
        state = Dd2LanePortal.BeginAi106Close(Dd2LanePortal.CreateAi106State(leftGate: true));
        ctx.EnemySpawningIsOnHold = false;
        ctx.IdleSoundActive = false;
        int idleStarts = 0;
        float lastVolume = 0f;
        for (int tick = 1; tick <= 499; tick++)
        {
            state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
            if (ev.IdleLoopStart)
            {
                idleStarts++;
                ctx.IdleSoundActive = true;
            }
            AssertBool(ev.UpdateIdleLoopVolume).IsTrue();
            AssertInt((int)state.Ai0).IsEqual(tick);
            AssertFloat(state.Scale).IsEqualApprox(1f, 0.00001f);
            AssertFloat(ev.IdleLoopVolume).IsEqualApprox(eventTickScale(tick), 0.00001f);
            lastVolume = ev.IdleLoopVolume;
            AssertBool(ev.FinishDeath).IsFalse();
        }
        AssertInt(idleStarts).IsEqual(1);
        AssertFloat(lastVolume).IsEqualApprox(1f, 0.00001f);

        state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
        AssertInt((int)state.Ai0).IsEqual(500);
        AssertFloat(state.Scale).IsEqualApprox(1f, 0.00001f);
        state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
        AssertInt((int)state.Ai0).IsEqual(501);
        AssertFloat(state.Scale).IsEqualApprox(1f - 0.95f * 0.01f, 0.00001f);
        AssertBool(ev.ScaleChanged).IsTrue();
        for (int tick = 502; tick <= 549; tick++)
            state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
        AssertInt((int)state.Ai0).IsEqual(549);
        AssertFloat(state.Scale).IsEqualApprox(1f - 0.95f * 0.49f, 0.0001f);
        AssertBool(ev.FinishDeath).IsFalse();

        state = Dd2LanePortal.StepAi106Portal(state, ctx, ref ev);
        AssertInt((int)state.Ai0).IsEqual(550);
        AssertFloat(state.Scale).IsEqualApprox(1f - 0.95f * 0.5f, 0.0001f);
        AssertBool(ev.FinishDeath).IsTrue();
        AssertBool(ev.StopIdleLoop).IsTrue();
        AssertFloat(ev.IdleLoopVolume).IsEqualApprox(0.525f, 0.0001f);
        AssertBool(state.DontTakeDamage).IsFalse();

        static float eventTickScale(int tick) =>
            1f + (0.05f - 1f) * Math.Clamp((tick - 500f) / 100f, 0f, 1f);
    }
}
