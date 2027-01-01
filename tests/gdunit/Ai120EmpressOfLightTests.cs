using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.entities.bosses;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI120-EMPRESS-OF-LIGHT: pure coverage for vanilla NPC 636 HallowBoss
/// AI_120 (NPC.cs 38792-39814): intro/enrage ai[3], attack cycles, exact state
/// timers and immunity/contact windows, projectile event cadence/geometry,
/// phase transition teleport, and state 13 alpha fade despawn.
/// </summary>
[TestSuite]
public partial class Ai120EmpressOfLightTests
{
    private static Boss.Ai120Context Ctx(
        bool expert = false, bool goodWorld = false, bool shouldEnrage = false,
        bool rageDespawn = false, bool fullHealth = false, bool targetValid = true,
        bool targetRight = false, float life = 1f, float dist = 300f,
        float tx = 100f, float ty = 0f, float tvx = 0f, float tvy = 0f) => new()
        {
            ExpertMode = expert,
            GoodWorld = goodWorld,
            ShouldEnrage = shouldEnrage,
            RageDespawnTime = rageDespawn,
            FullHealth = fullHealth,
            TargetValid = targetValid,
            TargetRightOfBoss = targetRight,
            LifeFraction = life,
            DistancePx = dist,
            TargetCenterXPx = tx,
            TargetCenterYScreenPx = ty,
            TargetVelocityXPx = tvx,
            TargetVelocityYScreenPx = tvy,
        };

    private static Boss.Ai120State Step(Boss.Ai120State s, Boss.Ai120Context ctx,
        out Boss.Ai120Events ev, double rnd = 0.5, bool forceAurora = false)
    {
        ev = new Boss.Ai120Events();
        return Boss.StepAi120(s, ctx, ev, () => rnd, forceAurora);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IntroAndAi3PhaseEnrageTransitionsMatchVanilla()
    {
        AssertInt(Boss.Ai120NpcId).IsEqual(636);
        AssertInt(Boss.Ai120IntroTicks).IsEqual(180);
        AssertInt(Boss.Ai120DeathAuroraDamage).IsEqual(40);
        AssertInt(Boss.Ai120Num17(0, expertMode: false, shouldEnrage: false)).IsEqual(0);
        AssertInt(Boss.Ai120Num17(0, expertMode: true, shouldEnrage: false)).IsEqual(5);
        AssertInt(Boss.Ai120Num17(0, expertMode: false, shouldEnrage: true)).IsEqual(5);
        AssertInt(Boss.Ai120Num17(1, expertMode: false, shouldEnrage: false)).IsEqual(15);
        AssertInt(Boss.Ai120Num17(1, expertMode: true, shouldEnrage: true)).IsEqual(20);

        // Intro tick 0 spawns 874 at center + (0,-80), moves and fades opacity.
        var s = new Boss.Ai120State { Ai0 = 0, Opacity = 1f };
        s = Step(s, Ctx(), out var ev);
        AssertInt(s.Ai1).IsEqual(1);
        AssertInt(ev.Projectiles.Count).IsEqual(1);
        AssertInt(ev.Projectiles[0].ProjectileId).IsEqual(874);
        AssertBool(ev.Projectiles[0].IntroAurora).IsTrue();
        AssertFloat(ev.Projectiles[0].OriginXPx).IsEqual(0f);
        AssertFloat(ev.Projectiles[0].OriginYScreenPx).IsEqual(-80f);
        AssertFloat(s.Opacity).IsEqual(1f / 180f);
        AssertBool(ev.Immune).IsTrue(); // dontTakeDamage in intro (flag6=false)

        // Complete intro on tick 180 -> state 1, ai1=0, TargetClosest.
        for (int i = 2; i <= 179; i++) s = Step(s, Ctx(), out _);
        AssertInt(s.Ai0).IsEqual(0);
        AssertInt(s.Ai1).IsEqual(179);
        s = Step(s, Ctx(), out ev);
        AssertInt(s.Ai0).IsEqual(1);
        AssertInt(s.Ai1).IsEqual(0);
        AssertBool(ev.TargetClosest).IsTrue();

        // Full-health daytime adds 2 to ai[3] at the top of the tick.
        var day = new Boss.Ai120State { Ai0 = 0, Ai3 = 0 };
        day = Step(day, Ctx(shouldEnrage: true, fullHealth: true), out var dayEv);
        AssertInt(day.Ai3).IsEqual(2);
        AssertBool(dayEv.GenuinelyEnraged).IsTrue();
        AssertBool(dayEv.Phase2).IsFalse();
        // ai3 1 -> 3 at top of full-health day tick (phase 2 + enraged).
        var day2 = new Boss.Ai120State { Ai0 = 0, Ai3 = 1 };
        day2 = Step(day2, Ctx(shouldEnrage: true, fullHealth: true), out var day2Ev);
        AssertInt(day2.Ai3).IsEqual(3);
        AssertBool(day2Ev.Phase2).IsTrue();
        AssertBool(day2Ev.GenuinelyEnraged).IsTrue();

        // Non-full-health daytime intro still converts 0 -> 2 at state 0 completion.
        var late = new Boss.Ai120State { Ai0 = 0, Ai1 = 179, Ai3 = 0 };
        late = Step(late, Ctx(shouldEnrage: true, fullHealth: false), out var lateEv);
        AssertInt(late.Ai0).IsEqual(1);
        AssertInt(late.Ai3).IsEqual(2);
        AssertBool(lateEv.GenuinelyEnraged).IsTrue();
        AssertBool(Boss.Ai120IsPhase2(0)).IsFalse();
        AssertBool(Boss.Ai120IsGenuinelyEnraged(0)).IsFalse();
        AssertBool(Boss.Ai120IsPhase2(1)).IsTrue();
        AssertBool(Boss.Ai120IsGenuinelyEnraged(2)).IsTrue();
        AssertBool(Boss.Ai120IsPhase2(3)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackCycleSelectionMatchesVanillaClassicExpertAndOverrides()
    {
        int[] classic = new int[10];
        int[] classicFlip = new int[10];
        for (int i = 0; i < 10; i++)
        {
            classic[i] = Boss.Ai120SelectNextAttack(i, false, false, 0.8f, true, 300f, false, false);
            classicFlip[i] = Boss.Ai120SelectNextAttack(i, false, false, 0.8f, true, 300f, true, false);
        }
        AssertInt(classic.Length).IsEqual(10);
        AssertInt(classic[0]).IsEqual(2);
        AssertInt(classic[1]).IsEqual(8);
        AssertInt(classic[2]).IsEqual(6);
        AssertInt(classic[3]).IsEqual(8);
        AssertInt(classic[4]).IsEqual(5);
        AssertInt(classic[5]).IsEqual(2);
        AssertInt(classic[6]).IsEqual(8);
        AssertInt(classic[7]).IsEqual(4);
        AssertInt(classic[8]).IsEqual(8);
        AssertInt(classic[9]).IsEqual(5);
        AssertInt(classicFlip[0]).IsEqual(2);
        AssertInt(classicFlip[1]).IsEqual(9);
        AssertInt(classicFlip[2]).IsEqual(6);

        // <= 50% HP forces state 10 in phase 1.
        AssertInt(Boss.Ai120SelectNextAttack(1, false, false, 0.5f, true, 300f, false, false)).IsEqual(10);
        AssertInt(Boss.Ai120SelectNextAttack(1, false, false, 0.51f, true, 300f, false, false)).IsEqual(8);

        // Phase 2 Expert/effective-expert 10-step cycle.
        int[] expert = new int[10];
        for (int i = 0; i < 10; i++)
            expert[i] = Boss.Ai120SelectNextAttack(i, true, true, 0.8f, true, 300f, false, false);
        AssertInt(expert[0]).IsEqual(7);
        AssertInt(expert[1]).IsEqual(2);
        AssertInt(expert[2]).IsEqual(8);
        AssertInt(expert[3]).IsEqual(11);
        AssertInt(expert[4]).IsEqual(5);
        AssertInt(expert[5]).IsEqual(2);
        AssertInt(expert[6]).IsEqual(6);
        AssertInt(expert[7]).IsEqual(4);
        AssertInt(expert[8]).IsEqual(8);
        AssertInt(expert[9]).IsEqual(12);

        // Phase 2 non-expert 9-step cycle.
        int[] normalP2 = new int[9];
        for (int i = 0; i < 9; i++)
            normalP2[i] = Boss.Ai120SelectNextAttack(i, true, false, 0.8f, true, 300f, false, false);
        AssertInt(normalP2[0]).IsEqual(7);
        AssertInt(normalP2[1]).IsEqual(2);
        AssertInt(normalP2[2]).IsEqual(8);
        AssertInt(normalP2[3]).IsEqual(5);
        AssertInt(normalP2[4]).IsEqual(2);
        AssertInt(normalP2[5]).IsEqual(6);
        AssertInt(normalP2[6]).IsEqual(4);
        AssertInt(normalP2[7]).IsEqual(8);
        AssertInt(normalP2[8]).IsEqual(12);

        // Invalid target, distance > 6400, and enraged despawn window force 13.
        AssertInt(Boss.Ai120SelectNextAttack(0, false, false, 0.8f, false, 300f, false, false)).IsEqual(13);
        AssertInt(Boss.Ai120SelectNextAttack(0, false, false, 0.8f, true, 6400f, false, false)).IsEqual(2);
        AssertInt(Boss.Ai120SelectNextAttack(0, false, false, 0.8f, true, 6400.1f, false, false)).IsEqual(13);
        AssertInt(Boss.Ai120SelectNextAttack(0, false, false, 0.8f, true, 300f, false, true)).IsEqual(13);

        // End of dash increments ai[2] and starts selected state at tick 0.
        var dash = new Boss.Ai120State { Ai0 = 1, Ai1 = 44, Ai2 = 0, Ai3 = 0 };
        dash = Step(dash, Ctx(), out var ev);
        AssertInt(dash.Ai0).IsEqual(2);
        AssertInt(dash.Ai1).IsEqual(0);
        AssertInt(dash.Ai2).IsEqual(1);
        AssertInt(dash.SelectedAttack).IsEqual(2);
        _ = ev;
        // Expert phase 2 dash is 20 ticks and selects 7 on ai2 0.
        var dash2 = new Boss.Ai120State { Ai0 = 1, Ai1 = 19, Ai2 = 0, Ai3 = 1 };
        dash2 = Step(dash2, Ctx(expert: true), out _);
        AssertInt(dash2.Ai0).IsEqual(7);
        AssertInt(dash2.Ai2).IsEqual(1);
        AssertBool(dash2.SelectedAttack == 7).IsTrue();

        // Invalid target during first 11 dash ticks jumps to state 13, ai1=0, ai2++.
        var invalid = new Boss.Ai120State { Ai0 = 1, Ai1 = 3, Ai2 = 4, Ai3 = 0 };
        invalid = Step(invalid, Ctx(targetValid: false), out var invEv);
        AssertInt(invalid.Ai0).IsEqual(13);
        AssertInt(invalid.Ai1).IsEqual(0);
        AssertInt(invalid.Ai2).IsEqual(5);
        AssertBool(invEv.InvalidTargetDashesToDespawn).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StateTimersImmunityAndContactMultiplierMatchVanilla()
    {
        static int CountUntilLeave(int stateId, Boss.Ai120State start,
            Boss.Ai120Context ctx, out Boss.Ai120State end, out List<Boss.Ai120Events> events)
        {
            var s = start;
            events = new List<Boss.Ai120Events>();
            int ticks = 0;
            while (s.Ai0 == stateId && ticks < 1000)
            {
                var e = new Boss.Ai120Events();
                s = Boss.StepAi120(s, ctx, e, () => 0.5);
                events.Add(e);
                ticks++;
            }
            end = s;
            return ticks;
        }

        // Classic phase 1 durations.
        AssertInt(CountUntilLeave(2, new Boss.Ai120State { Ai0 = 2 }, Ctx(), out _, out _)).IsEqual(150);
        AssertInt(CountUntilLeave(3, new Boss.Ai120State { Ai0 = 3 }, Ctx(), out _, out _)).IsEqual(120);
        AssertInt(CountUntilLeave(4, new Boss.Ai120State { Ai0 = 4 }, Ctx(), out _, out _)).IsEqual(120);
        AssertInt(CountUntilLeave(5, new Boss.Ai120State { Ai0 = 5 }, Ctx(), out _, out _)).IsEqual(72);
        AssertInt(CountUntilLeave(6, new Boss.Ai120State { Ai0 = 6 }, Ctx(), out _, out _)).IsEqual(300);
        AssertInt(CountUntilLeave(7, new Boss.Ai120State { Ai0 = 7 }, Ctx(), out _, out _)).IsEqual(260);
        AssertInt(CountUntilLeave(8, new Boss.Ai120State { Ai0 = 8 }, Ctx(), out _, out _)).IsEqual(110);
        AssertInt(CountUntilLeave(9, new Boss.Ai120State { Ai0 = 9 }, Ctx(), out _, out _)).IsEqual(110);
        AssertInt(CountUntilLeave(10, new Boss.Ai120State { Ai0 = 10 }, Ctx(), out _, out _)).IsEqual(185);
        AssertInt(CountUntilLeave(11, new Boss.Ai120State { Ai0 = 11 }, Ctx(), out _, out _)).IsEqual(120);
        AssertInt(CountUntilLeave(12, new Boss.Ai120State { Ai0 = 12 }, Ctx(), out _, out _)).IsEqual(150);

        // Phase 2 subtracts 15 ticks from everything except dash/intro/despawn.
        AssertInt(CountUntilLeave(2, new Boss.Ai120State { Ai0 = 2, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(135);
        AssertInt(CountUntilLeave(4, new Boss.Ai120State { Ai0 = 4, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(105);
        AssertInt(CountUntilLeave(5, new Boss.Ai120State { Ai0 = 5, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(57);
        AssertInt(CountUntilLeave(6, new Boss.Ai120State { Ai0 = 6, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(285);
        AssertInt(CountUntilLeave(7, new Boss.Ai120State { Ai0 = 7, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(245);
        AssertInt(CountUntilLeave(10, new Boss.Ai120State { Ai0 = 10, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(185);
        AssertInt(CountUntilLeave(11, new Boss.Ai120State { Ai0 = 11, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(105);
        AssertInt(CountUntilLeave(12, new Boss.Ai120State { Ai0 = 12, Ai3 = 1 }, Ctx(), out _, out _)).IsEqual(135);

        // Expert phase 1 adds 5-tick reduction; Expert phase 2 adds 20 total.
        AssertInt(CountUntilLeave(2, new Boss.Ai120State { Ai0 = 2 }, Ctx(expert: true), out _, out _)).IsEqual(145);
        AssertInt(CountUntilLeave(2, new Boss.Ai120State { Ai0 = 2, Ai3 = 1 }, Ctx(expert: true), out _, out _)).IsEqual(130);
        AssertInt(CountUntilLeave(7, new Boss.Ai120State { Ai0 = 7, Ai3 = 1 }, Ctx(expert: true), out _, out _)).IsEqual(260);
        AssertInt(CountUntilLeave(10, new Boss.Ai120State { Ai0 = 10, Ai3 = 1 }, Ctx(expert: true), out _, out _)).IsEqual(180);
        // Expert wall duration changes to 40*6 + 40 - num17 = 240+40-20 = 260.
        AssertInt(CountUntilLeave(7, new Boss.Ai120State { Ai0 = 7, Ai3 = 1 }, Ctx(expert: true), out _, out _)).IsEqual(260);
        // Good World halves dash duration (45/2=22.5 => 23 ticks).
        AssertInt(CountUntilLeave(1, new Boss.Ai120State { Ai0 = 1, Ai1 = 0 }, Ctx(goodWorld: true), out _, out _)).IsEqual(23);

        // Sword dash: immune at ticks 6..40, contact x1.5 at ticks 41..90.
        var sword = new Boss.Ai120State { Ai0 = 8 };
        var swordCtx = Ctx();
        int immuneTicks = 0;
        int bonusTicks = 0;
        for (int tick = 0; tick < 110; tick++)
        {
            var ev = new Boss.Ai120Events();
            sword = Boss.StepAi120(sword, swordCtx, ev, () => 0.5);
            if (ev.Immune) immuneTicks++;
            if (System.Math.Abs(ev.ContactMultiplier - 1.5f) < 0.001f) bonusTicks++;
        }
        AssertInt(immuneTicks).IsEqual(35); // 6..40 inclusive
        AssertInt(bonusTicks).IsEqual(50);  // 41..90 inclusive

        // Phase transition immunity ticks 30..170 (141 ticks), teleport at tick 90,
        // ai[3] 0->1 / 2->3.
        var ph = new Boss.Ai120State { Ai0 = 10, Ai3 = 0 };
        var phCtx = Ctx();
        int phImmune = 0;
        int teleports = 0;
        int teleportTick = -1;
        for (int tick = 0; tick < 200; tick++)
        {
            var ev = new Boss.Ai120Events();
            ph = Boss.StepAi120(ph, phCtx, ev, () => 0.5);
            if (ev.Immune) phImmune++;
            if (ev.TeleportToTarget)
            {
                teleports++;
                teleportTick = tick;
                AssertInt(ph.Ai1).IsEqual(91);
                AssertInt(ph.Ai3).IsEqual(1);
            }
        }
        AssertInt(phImmune).IsEqual(141);
        AssertInt(teleports).IsEqual(1);
        AssertInt(teleportTick).IsEqual(90);
        AssertInt(ph.Ai0).IsEqual(1);
        AssertInt(ph.Ai2).IsEqual(0);

        var ph3 = new Boss.Ai120State { Ai0 = 10, Ai1 = 90, Ai3 = 2 };
        ph3 = Step(ph3, phCtx, out var ph3Ev);
        AssertBool(ph3Ev.TeleportToTarget).IsTrue();
        AssertInt(ph3.Ai3).IsEqual(3);
        AssertBool(ph3Ev.Phase2).IsTrue();
        AssertBool(ph3Ev.GenuinelyEnraged).IsTrue();

        // localAI[0] cycles 0..43.
        var clock = new Boss.Ai120State { Ai0 = 0 };
        for (int i = 0; i < 44; i++)
        {
            int expected = (i + 1) % 44;
            clock = Step(clock, Ctx(), out var e);
            AssertInt(e.LocalAi0).IsEqual(expected);
            AssertInt(clock.LocalAi0).IsEqual(expected);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProjectileCadenceAndVanillaGeometryEventsMatch()
    {
        // State 2 classic: 20 bolts (every 3 ticks), origin (-55,-30), rnd 0.5 -> angle 0.
        var s = new Boss.Ai120State { Ai0 = 2 };
        var evList = new List<Boss.Ai120Events>();
        int bolts = 0;
        while (s.Ai0 == 2)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
            evList.Add(ev);
            bolts += ev.Projectiles.Count;
            foreach (var p in ev.Projectiles)
            {
                AssertInt(p.ProjectileId).IsEqual(873);
                AssertInt(p.SourceState).IsEqual(2);
                AssertFloat(p.OriginXPx).IsEqual(-55f);
                AssertFloat(p.OriginYScreenPx).IsEqual(-30f);
                AssertFloat(p.VelocityXPx).IsEqualApprox(0f, 0.0001f);
                AssertFloat(p.VelocityYScreenPx).IsEqualApprox(-6f, 0.0001f);
            }
        }
        AssertInt(bolts).IsEqual(20);
        AssertInt(s.Ai0).IsEqual(1);

        // State 2 Expert phase1: interval 2 -> 30 bolts, still magnitude 6 because flag3=false.
        s = new Boss.Ai120State { Ai0 = 2 };
        int expertBolts = 0;
        while (s.Ai0 == 2)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(expert: true), ev, () => 0.5);
            expertBolts += ev.Projectiles.Count;
        }
        AssertInt(expertBolts).IsEqual(30);

        // Phase2 Expert flag3=true: magnitude 10; rnd 0.25 => angle pi/2 -> (10,0).
        var p2 = new Boss.Ai120State { Ai0 = 2, Ai3 = 1 };
        p2 = Step(p2, Ctx(expert: true), out var p2Ev, rnd: 0.25);
        AssertInt(p2Ev.Projectiles.Count).IsEqual(1);
        AssertFloat(p2Ev.Projectiles[0].VelocityXPx).IsEqualApprox(10f, 0.0001f);
        AssertFloat(p2Ev.Projectiles[0].VelocityYScreenPx).IsEqualApprox(0f, 0.0001f);

        // State 3 naturally never reaches ai1 180 before its 120-tick end.
        s = new Boss.Ai120State { Ai0 = 3 };
        int naturalAuroras = 0;
        while (s.Ai0 == 3)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
            naturalAuroras += ev.Projectiles.Count;
        }
        AssertInt(naturalAuroras).IsEqual(0);
        // Test hook emits one fixed 40-damage aurora at target + (0,-100).
        var f = new Boss.Ai120State { Ai0 = 3, Ai1 = 0 };
        f = Step(f, Ctx(tx: 120f, ty: 40f), out var fEv, forceAurora: true);
        AssertInt(fEv.Projectiles.Count).IsEqual(1);
        AssertInt(fEv.Projectiles[0].ProjectileId).IsEqual(874);
        AssertBool(fEv.Projectiles[0].FixedAurora).IsTrue();
        AssertFloat(fEv.Projectiles[0].OriginXPx).IsEqual(120f);
        AssertFloat(fEv.Projectiles[0].OriginYScreenPx).IsEqual(-60f);

        // State 4 classic: 25 lance events (ticks 0,4..96), aimed around target.
        s = new Boss.Ai120State { Ai0 = 4 };
        int lances4 = 0;
        while (s.Ai0 == 4)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(tx: 0f, ty: 0f, dist: 100f), ev, () => 0.5);
            lances4 += ev.Projectiles.Count;
            foreach (var p in ev.Projectiles)
            {
                AssertInt(p.ProjectileId).IsEqual(919);
                AssertInt(p.SourceState).IsEqual(4);
                float len = System.MathF.Sqrt(p.OriginXPx * p.OriginXPx +
                    p.OriginYScreenPx * p.OriginYScreenPx);
                AssertFloat(len).IsEqualApprox(300f, 0.001f);
            }
        }
        AssertInt(lances4).IsEqual(25);

        // State 5: one 13-projectile wave at tick 0, rnd 0 -> first dir (-8,0), origin (55,0).
        s = new Boss.Ai120State { Ai0 = 5 };
        int rainbow = 0;
        int waveDirs = 0;
        while (s.Ai0 == 5)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.0);
            rainbow += ev.Projectiles.Count;
            foreach (var p in ev.Projectiles)
            {
                waveDirs++;
                AssertInt(p.ProjectileId).IsEqual(872);
                if (waveDirs == 1)
                {
                    AssertFloat(p.OriginXPx).IsEqual(55f);
                    AssertFloat(p.OriginYScreenPx).IsEqual(0f);
                    AssertFloat(p.VelocityXPx).IsEqualApprox(-8f, 0.0001f);
                    AssertFloat(p.VelocityYScreenPx).IsEqualApprox(0f, 0.0001f);
                }
            }
        }
        AssertInt(rainbow).IsEqual(13);

        // State 6 classic: 3 waves x 6 rays; Expert profile 3 x 8 rays.
        s = new Boss.Ai120State { Ai0 = 6 };
        int raysClassic = 0;
        float firstRayAngle = 0f;
        while (s.Ai0 == 6)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
            foreach (var p in ev.Projectiles)
            {
                AssertInt(p.ProjectileId).IsEqual(923);
                if (raysClassic == 0) firstRayAngle = p.ParamA;
                raysClassic++;
            }
        }
        AssertInt(raysClassic).IsEqual(18);
        AssertFloat(firstRayAngle).IsEqualApprox(System.MathF.PI * 2f * (1f / 12f), 0.0001f);
        s = new Boss.Ai120State { Ai0 = 6 };
        int raysExpert = 0;
        while (s.Ai0 == 6)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(expert: true), ev, () => 0.5);
            raysExpert += ev.Projectiles.Count;
        }
        AssertInt(raysExpert).IsEqual(24);

        // State 7 wall: Classic 4 volleys x 14 lances; Expert 6 x 19.
        s = new Boss.Ai120State { Ai0 = 7 };
        int classicWall = 0;
        var patterns = new HashSet<int>();
        while (s.Ai0 == 7)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(tx: 0f, ty: 0f, dist: 100f), ev, () => 0.5);
            classicWall += ev.Projectiles.Count;
            foreach (var p in ev.Projectiles) patterns.Add(p.Pattern);
        }
        AssertInt(classicWall).IsEqual(56);
        AssertInt(patterns.Count).IsEqual(4);
        AssertBool(patterns.Contains(0) && patterns.Contains(1) && patterns.Contains(2) && patterns.Contains(3)).IsTrue();

        s = new Boss.Ai120State { Ai0 = 7, Ai3 = 1 };
        int expertWall = 0;
        while (s.Ai0 == 7)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(expert: true, tx: 0f, ty: 0f, dist: 100f), ev, () => 0.5);
            expertWall += ev.Projectiles.Count;
        }
        AssertInt(expertWall).IsEqual(114); // 6 * 19

        // Pattern 0 geometry Classic and Expert.
        s = new Boss.Ai120State { Ai0 = 7 };
        s = Step(s, Ctx(tx: 0f, ty: 0f, dist: 100f), out var wv);
        AssertInt(wv.Projectiles.Count).IsEqual(14);
        AssertFloat(wv.Projectiles[0].OriginXPx).IsEqual(-975f);
        AssertFloat(wv.Projectiles[0].OriginYScreenPx).IsEqual(-975f);
        AssertFloat(wv.Projectiles[13].OriginYScreenPx).IsEqual(975f);
        AssertFloat(wv.Projectiles[0].AimXPx).IsEqualApprox(1f, 0.0001f);
        AssertFloat(wv.Projectiles[0].AimYScreenPx).IsEqualApprox(0f, 0.0001f);
        s = new Boss.Ai120State { Ai0 = 7, Ai3 = 1 };
        s = Step(s, Ctx(expert: true, tx: 0f, ty: 0f, dist: 100f), out var wev);
        AssertInt(wev.Projectiles.Count).IsEqual(19);
        AssertFloat(wev.Projectiles[0].OriginXPx).IsEqualApprox(-487.5f, 0.001f);
        AssertFloat(wev.Projectiles[0].OriginYScreenPx).IsEqualApprox(-487.5f, 0.001f);
        AssertFloat(wev.Projectiles[18].OriginYScreenPx).IsEqualApprox(487.5f, 0.001f);

        // State 11 Lance Spiral: 34 lances (ticks 0,3..99); target vel 0 -> v=(0,-1).
        s = new Boss.Ai120State { Ai0 = 11 };
        int spiral = 0;
        while (s.Ai0 == 11)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(tx: 100f, ty: 0f, dist: 100f), ev, () => 0.5);
            foreach (var p in ev.Projectiles)
            {
                AssertInt(p.ProjectileId).IsEqual(919);
                AssertInt(p.SourceState).IsEqual(11);
                AssertFloat(p.OriginXPx).IsEqual(100f);
                AssertFloat(p.OriginYScreenPx).IsEqual(-100f);
                AssertFloat(p.AimXPx).IsEqual(0f);
                AssertFloat(p.AimYScreenPx).IsEqual(100f);
                spiral++;
            }
        }
        AssertInt(spiral).IsEqual(34);

        // State 12 arc: SetArcVelocity at tick0; classic 8 bolts, Expert 12.
        s = new Boss.Ai120State { Ai0 = 12 };
        int arcClassic = 0;
        bool sawArcVelocity = false;
        while (s.Ai0 == 12)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
            if (ev.SetArcVelocity) sawArcVelocity = true;
            foreach (var p in ev.Projectiles)
            {
                AssertInt(p.ProjectileId).IsEqual(873);
                AssertInt(p.SourceState).IsEqual(12);
                float vx = p.VelocityXPx, vy = p.VelocityYScreenPx;
                AssertFloat(System.MathF.Sqrt(vx * vx + vy * vy)).IsEqualApprox(20f, 0.001f);
                arcClassic++;
            }
        }
        AssertBool(sawArcVelocity).IsTrue();
        AssertInt(arcClassic).IsEqual(8);
        s = new Boss.Ai120State { Ai0 = 12, Ai3 = 1 };
        int arcExpert = 0;
        while (s.Ai0 == 12)
        {
            var ev = new Boss.Ai120Events();
            s = Boss.StepAi120(s, Ctx(expert: true), ev, () => 0.5);
            arcExpert += ev.Projectiles.Count;
        }
        AssertInt(arcExpert).IsEqual(12);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State13AlphaFadeAndDashToFormulaMatchVanilla()
    {
        // Target lost: alpha 0 -> 255 at +5/tick; deactivates on tick 51.
        var s = new Boss.Ai120State { Ai0 = 13, Alpha = 0 };
        var ev = new Boss.Ai120Events();
        var ctx = Ctx(targetValid: false, rageDespawn: false);
        int deactivateTick = -1;
        for (int tick = 0; tick < 60; tick++)
        {
            s = Boss.StepAi120(s, ctx, ev, () => 0.5);
            if (ev.Deactivate && deactivateTick < 0)
                deactivateTick = tick + 1;
        }
        AssertInt(deactivateTick).IsEqual(51);
        AssertInt(s.Alpha).IsEqual(255);

        // Valid target, calm: alpha stays 0 and returns to state 1 at tick 20.
        s = new Boss.Ai120State { Ai0 = 13, Alpha = 0 };
        for (int i = 0; i < 19; i++)
        {
            s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
            AssertInt(s.Ai0).IsEqual(13);
            AssertBool(ev.Deactivate).IsFalse();
        }
        s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
        AssertInt(s.Ai0).IsEqual(1);
        AssertBool(ev.Deactivate).IsFalse();

        // Enraged uses RageDespawnTime: false -> returns to state 1; true -> deactivates.
        s = new Boss.Ai120State { Ai0 = 13, Alpha = 0, Ai3 = 2 };
        for (int i = 0; i < 20; i++) s = Boss.StepAi120(s, Ctx(rageDespawn: false), ev, () => 0.5);
        AssertInt(s.Ai0).IsEqual(1);
        s = new Boss.Ai120State { Ai0 = 13, Alpha = 0, Ai3 = 2 };
        int rageDeactivate = -1;
        for (int i = 0; i < 60; i++)
        {
            s = Boss.StepAi120(s, Ctx(rageDespawn: true), ev, () => 0.5);
            if (ev.Deactivate && rageDeactivate < 0) rageDeactivate = i + 1;
        }
        AssertInt(rageDeactivate).IsEqual(51);

        // Alpha 255 with valid calm target decays -5/tick to 0 then returns to state1.
        s = new Boss.Ai120State { Ai0 = 13, Alpha = 255 };
        s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
        AssertInt(s.Alpha).IsEqual(250);
        for (int i = 0; i < 50; i++) s = Boss.StepAi120(s, Ctx(), ev, () => 0.5);
        AssertInt(s.Ai0).IsEqual(1);
        AssertInt(s.Alpha).IsEqual(0);

        // DashTo velocity helper: NPC.cs 39782-39796.
        var v = Boss.Ai120DashToVelocity(0f, 0f);
        AssertFloat(v.X).IsEqual(0f);
        AssertFloat(v.Y).IsEqualApprox(-21.066667f, 0.0001f);
        var v2 = Boss.Ai120DashToVelocity(0f, -300f);
        AssertFloat(v2.X).IsEqual(0f);
        AssertFloat(v2.Y).IsEqualApprox(-70.26667f, 0.0001f);
    }
}
