using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.entities.bosses;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI075-MARTIAN-SAUCER: pure coverage for vanilla NPC 392/393/394/395
/// AI_075/AI_076 (NPC.cs 29962-30838): 600-tick normal phase loop, Expert
/// 150-tick spin, 3600-tick enraged loop, 447/448/449/450 cadence and part offsets.
/// </summary>
[TestSuite]
public partial class Ai075MartianSaucerTests
{
    private static Boss.Ai075CoreContext CoreCtx(bool expert = false,
        bool valid = true, bool alive = true, float dist = 100f,
        bool targetRight = true, bool partsGone = false,
        float bossX = 0f, float targetX = 100f,
        bool p0Near = false, bool p2Near = false, bool p4Near = false,
        bool inBounds = true) => new()
        {
            ExpertMode = expert,
            TargetValid = valid,
            TargetAlive = alive,
            TargetDistancePx = dist,
            TargetRightOfBoss = targetRight,
            AllPartsDestroyed = partsGone,
            InWorldBounds = inBounds,
            BossCenterXPx = bossX,
            TargetCenterXPx = targetX,
            Phase0NearTarget = p0Near,
            Phase2NearTarget = p2Near,
            Phase4NearTarget = p4Near,
        };

    private static Boss.Ai075CoreState Core(Boss.Ai075CoreState s,
        Boss.Ai075CoreContext ctx, out Boss.Ai075Events ev)
    {
        ev = new Boss.Ai075Events();
        return Boss.StepAi075Core(s, ctx, ev);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CoreNormalLoopPhasesTransitionsAndNearTargetSkipsMatchVanilla()
    {
        // SpawnParts fires once from localAI[3] 0 -> 1.
        var s = Core(new Boss.Ai075CoreState { Ai0 = 0 }, CoreCtx(), out var spawnEv);
        AssertBool(spawnEv.SpawnParts).IsTrue();
        AssertFloat(s.Ai3).IsEqual(1f);

        // Phase thresholds: 20..259=1, 260..279=2, 280..419=3, 420..439=4,
        // 440..579=5, 580..599/0..19=0.
        AssertInt(Boss.Ai075NormalPhaseForTick(19f)).IsEqual(0);
        AssertInt(Boss.Ai075NormalPhaseForTick(20f)).IsEqual(1);
        AssertInt(Boss.Ai075NormalPhaseForTick(259f)).IsEqual(1);
        AssertInt(Boss.Ai075NormalPhaseForTick(260f)).IsEqual(2);
        AssertInt(Boss.Ai075NormalPhaseForTick(280f)).IsEqual(3);
        AssertInt(Boss.Ai075NormalPhaseForTick(420f)).IsEqual(4);
        AssertInt(Boss.Ai075NormalPhaseForTick(440f)).IsEqual(5);
        AssertInt(Boss.Ai075NormalPhaseForTick(580f)).IsEqual(0);

        s = new Boss.Ai075CoreState { Ai0 = 0, Ai3 = 19f, SpawnedParts = true };
        s = Core(s, CoreCtx(targetRight: true), out var ev);
        AssertFloat(s.Ai3).IsEqual(20f);
        AssertFloat(s.Ai2).IsEqual(1f);
        AssertBool(ev.NormalPhaseChanged).IsTrue();
        AssertInt(ev.NormalPhase).IsEqual(1);

        // Entering phase 0 at 580 clears ai[2], then auto-picks -600*sign(core-player).
        s = new Boss.Ai075CoreState { Ai0 = 0, Ai2 = 1f, Ai3 = 579f, SpawnedParts = true };
        s = Core(s, CoreCtx(bossX: 0f, targetX: 100f), out ev);
        AssertFloat(s.Ai3).IsEqual(580f);
        AssertBool(ev.NormalPhaseChanged).IsTrue();
        AssertInt(ev.NormalPhase).IsEqual(0);
        // same tick phase0 sees ai2=0 and sets +600 (core left of player).
        AssertFloat(s.Ai2).IsEqual(600f);
        // Wrapping 600 -> 0 stays in phase 0 (no phase-change event).
        s = Core(new Boss.Ai075CoreState { Ai0 = 0, Ai2 = 1f, Ai3 = 599f, SpawnedParts = true },
            CoreCtx(), out ev);
        AssertFloat(s.Ai3).IsEqual(0f);
        AssertBool(ev.NormalPhaseChanged).IsFalse();
        AssertInt(ev.NormalPhase).IsEqual(0);

        // Entering phase 2 clears ai2 then sets 300*sign(core-player) = -300.
        s = new Boss.Ai075CoreState { Ai0 = 0, Ai2 = 1f, Ai3 = 259f, SpawnedParts = true };
        s = Core(s, CoreCtx(bossX: 0f, targetX: 100f), out _);
        AssertFloat(s.Ai3).IsEqual(260f);
        AssertFloat(s.Ai2).IsEqual(-300f);

        // Near-target skip inside phase 0 jumps ai3 to 19 (then next tick 20).
        s = new Boss.Ai075CoreState { Ai0 = 0, Ai3 = 5f, SpawnedParts = true };
        s = Core(s, CoreCtx(p0Near: true), out _);
        AssertFloat(s.Ai3).IsEqual(19f);
        // Phase 2 jumps ai3 to 279, phase 4 jumps ai3 to 439.
        s = new Boss.Ai075CoreState { Ai0 = 0, Ai3 = 265f, SpawnedParts = true };
        s = Core(s, CoreCtx(p2Near: true), out _);
        AssertFloat(s.Ai3).IsEqual(279f);
        s = new Boss.Ai075CoreState { Ai0 = 0, Ai3 = 425f, SpawnedParts = true };
        s = Core(s, CoreCtx(p4Near: true), out _);
        AssertFloat(s.Ai3).IsEqual(439f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PartsDestroyedClassicCrashAndExpertSpin150TicksToEnraged()
    {
        var classic = Core(new Boss.Ai075CoreState { Ai0 = 0, SpawnedParts = true },
            CoreCtx(expert: false, partsGone: true), out var cEv);
        AssertInt(classic.Ai0).IsEqual(3);
        AssertBool(cEv.CrashDeath).IsTrue();
        var crash = Core(classic, CoreCtx(expert: false), out var crashEv);
        AssertBool(crashEv.CrashDeath).IsTrue();

        var exp = Core(new Boss.Ai075CoreState { Ai0 = 0, SpawnedParts = true },
            CoreCtx(expert: true, partsGone: true), out var eEv);
        AssertInt(exp.Ai0).IsEqual(1);
        AssertFloat(exp.Ai1).IsEqual(0f);
        AssertFloat(exp.Ai3).IsEqual(0f);
        AssertBool(eEv.EnterSpin).IsTrue();

        var ctx = CoreCtx(expert: true);
        // Spin rotation: cos-based wobble segments then linear 2pi rotation from 120..149.
        exp = Core(exp, ctx, out _);
        AssertFloat(exp.Ai1).IsEqual(1f);
        float expected10 = System.MathF.Cos(10f / 40f * System.MathF.PI * 2f) * 0.2f;
        for (int i = 2; i <= 10; i++) exp = Core(exp, ctx, out _);
        AssertFloat(exp.Ai1).IsEqual(10f);
        AssertFloat(exp.Rotation).IsEqual(expected10);

        for (int i = 11; i <= 149; i++) exp = Core(exp, ctx, out _);
        AssertInt(exp.Ai0).IsEqual(1);
        AssertFloat(exp.Ai1).IsEqual(149f);
        float expected149 = (149f - 120f) / 30f * System.MathF.PI * 2f;
        AssertFloat(exp.Rotation).IsEqual(expected149);

        exp = Core(exp, ctx, out var enrageEv);
        AssertInt(exp.Ai0).IsEqual(2);
        AssertFloat(exp.Ai1).IsEqual(0f);
        AssertFloat(exp.Ai3).IsEqual(0f);
        AssertFloat(exp.Rotation).IsEqual(0f);
        AssertBool(enrageEv.EnterEnraged).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EnragedLoopDeathrayEvery120TicksAnd3600Reset()
    {
        var s = new Boss.Ai075CoreState { Ai0 = 2, Ai3 = 59f, SpawnedParts = true };
        var ctx = CoreCtx(targetRight: true);
        s = Core(s, ctx, out var ev);
        AssertFloat(s.Ai3).IsEqual(60f);
        AssertFloat(s.Ai2).IsEqual(1f);
        AssertBool(ev.EnragedDeathray).IsTrue();
        AssertInt(ev.Projectiles.Count).IsEqual(1);
        AssertInt(ev.Projectiles[0].ProjectileId).IsEqual(447);
        AssertInt(ev.Projectiles[0].DamageClassic).IsEqual(80);
        AssertInt(ev.Projectiles[0].DamageExpert).IsEqual(80);

        // No deathray on ticks 61..179 except the next transition at 179->180.
        int extra = 0;
        for (int tick = 61; tick <= 179; tick++)
        {
            s = Core(s, ctx, out var e);
            if (e.EnragedDeathray) extra++;
        }
        AssertInt(extra).IsEqual(0);
        s = Core(s, ctx, out var second);
        AssertFloat(s.Ai3).IsEqual(180f);
        AssertBool(second.EnragedDeathray).IsTrue();

        // Loop wraps at >= 3600 with no deathray and resets ai[1..3].
        s = new Boss.Ai075CoreState { Ai0 = 2, Ai1 = 5f, Ai2 = -1f, Ai3 = 3599f, SpawnedParts = true };
        s = Core(s, ctx, out var resetEv);
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.Ai2).IsEqual(0f);
        AssertFloat(s.Ai3).IsEqual(0f);
        AssertBool(resetEv.EnragedLoopReset).IsTrue();
        AssertBool(resetEv.EnragedDeathray).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TargetLossDespawnAndBoundsEventsMatchVanilla()
    {
        // Dead target from normal: sets -1 and ascends/encourages despawn; stays -1.
        var s = Core(new Boss.Ai075CoreState { Ai0 = 0, Ai3 = 10f, SpawnedParts = true },
            CoreCtx(alive: false), out var ev);
        AssertInt(s.Ai0).IsEqual(-1);
        AssertBool(ev.TargetClosest).IsTrue();
        AssertBool(ev.CoreAscend).IsTrue();
        AssertBool(ev.EncourageDespawn).IsTrue();

        // Dead target from enraged: -2; with alive target out of range -2 is restored
        // to 2 and timers reset in the same tick (NPC.cs 30519-30534).
        s = Core(new Boss.Ai075CoreState { Ai0 = 2, Ai1 = 2f, Ai2 = 1f, Ai3 = 50f, SpawnedParts = true },
            CoreCtx(alive: false), out ev);
        AssertInt(s.Ai0).IsEqual(-2);
        s = Core(new Boss.Ai075CoreState { Ai0 = 2, Ai1 = 2f, Ai2 = 1f, Ai3 = 50f, SpawnedParts = true },
            CoreCtx(alive: true, dist: 5601f), out ev);
        AssertInt(s.Ai0).IsEqual(2);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.Ai2).IsEqual(0f);
        AssertFloat(s.Ai3).IsEqual(0f);

        // Spin state ignores target loss transition (vanilla condition ai[0] != 1f).
        s = Core(new Boss.Ai075CoreState { Ai0 = 1, Ai1 = 10f, SpawnedParts = true },
            CoreCtx(alive: true, dist: 9000f, targetRight: true), out _);
        AssertInt(s.Ai0).IsEqual(1);
        AssertFloat(s.Ai1).IsEqual(11f);

        // Out-of-world bound clamps/despawns (event).
        s = Core(new Boss.Ai075CoreState { Ai0 = 0, SpawnedParts = true },
            CoreCtx(inBounds: false), out ev);
        AssertBool(ev.DespawnOutOfBounds).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyAttackEventsOffsetsAndScrapRollsMatchVanilla()
    {
        var ev = new Boss.Ai075Events();
        var body = new Boss.Ai075BodyContext
        {
            CoreAlive = true,
            CoreAi0 = 0,
            CoreAi3 = 20f,
            CoreCenterXPx = 1000f,
            CoreCenterYScreenPx = 500f,
            LeftTurretAlive = true,
            RightTurretAlive = true,
            LeftCannonAlive = true,
            RightCannonAlive = true,
        };
        Boss.StepAi075Body(body, ev, (_, _) => 1, () => 0.5f);
        AssertInt(ev.Projectiles.Count).IsEqual(1);
        AssertInt(ev.Projectiles[0].ProjectileId).IsEqual(447);
        // Body center = core center + (0, 2) screen px.
        AssertFloat(ev.Projectiles[0].OriginXPx).IsEqual(1000f);
        AssertFloat(ev.Projectiles[0].OriginYScreenPx).IsEqual(502f);
        AssertInt(ev.Projectiles[0].DamageClassic).IsEqual(50);
        AssertBool(ev.Projectiles[0].PlayItem12).IsTrue();

        // Missing all four parts in turret scrap window (280..400): maxValue4=60.
        // Deterministic nextInt=0 -> all four scrap shots spawn, origin uses body center.
        var scrap = new Boss.Ai075BodyContext
        {
            CoreAlive = true,
            CoreAi0 = 0,
            CoreAi3 = 300f,
            CoreCenterXPx = 1000f,
            CoreCenterYScreenPx = 500f,
        };
        ev = new Boss.Ai075Events();
        Boss.StepAi075Body(scrap, ev, (min, _) => min, () => 0f);
        AssertInt(ev.Projectiles.Count).IsEqual(4);
        foreach (var p in ev.Projectiles)
        {
            AssertInt(p.ProjectileId).IsEqual(450);
            AssertInt(p.DamageClassic).IsEqual(30);
            AssertInt(p.DamageExpert).IsEqual(25);
            AssertBool(p.PlayItem39).IsTrue();
        }
        AssertFloat(ev.Projectiles[0].OriginYScreenPx).IsEqual(532f); // 502 + 30

        // Roll != 0 suppresses scrap, and outside windows no scrap at all.
        ev = new Boss.Ai075Events();
        Boss.StepAi075Body(scrap, ev, (min, max) => min + 1 < max ? 1 : 0, () => 0f);
        AssertInt(ev.Projectiles.Count).IsEqual(0);
        scrap.CoreAi3 = 10f;
        ev = new Boss.Ai075Events();
        Boss.StepAi075Body(scrap, ev, (min, _) => min, () => 0f);
        AssertInt(ev.Projectiles.Count).IsEqual(0);

        // Core dead -> no body events.
        scrap.CoreAlive = false;
        scrap.CoreAi0 = 2;
        ev = new Boss.Ai075Events();
        Boss.StepAi075Body(scrap, ev, (min, _) => min, () => 0f);
        AssertInt(ev.Projectiles.Count).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TurretCannonAndPartOffsetsMatchVanilla()
    {
        // Part offsets in screen px, rotated by core rotation.
        var (bx, by, _) = Boss.Ai075PartOffset(Boss.Ai075PartKind.Body, 0, 0f);
        AssertFloat(bx).IsEqual(0f);
        AssertFloat(by).IsEqual(2f);
        var (txr, tyr, _) = Boss.Ai075PartOffset(Boss.Ai075PartKind.Turret, 1, 0f);
        AssertFloat(txr).IsEqual(60f);
        AssertFloat(tyr).IsEqual(29f);
        var (txl, tyl, _) = Boss.Ai075PartOffset(Boss.Ai075PartKind.Turret, 0, 0f);
        AssertFloat(txl).IsEqual(-60f);
        AssertFloat(tyl).IsEqual(29f);
        var (cxl, cyl, _) = Boss.Ai075PartOffset(Boss.Ai075PartKind.Cannon, 0, 0f);
        AssertFloat(cxl).IsEqual(-49f);
        AssertFloat(cyl).IsEqual(-13f);
        var (rx, ry, _) = Boss.Ai075PartOffset(Boss.Ai075PartKind.Turret, 1, System.MathF.PI * 0.5f);
        AssertFloat(System.MathF.Abs(rx - -29f)).IsLessEqual(0.001f);
        AssertFloat(ry).IsEqual(60f);

        // Turret aim outside firing window: target above clamps dy<0 to 0, so angle 0.
        var tstate = new Boss.Ai075PartState();
        var tctx = new Boss.Ai075TurretContext
        {
            CoreAi0 = 0,
            CoreAi3 = 100f,
            PartCenterXPx = 10f,
            PartCenterYScreenPx = 20f,
            TargetDeltaXPx = 3f,
            TargetDeltaYScreenPx = -4f,
        };
        var tev = new Boss.Ai075Events();
        tstate = Boss.StepAi075Turret(tstate, tctx, tev, () => 0.5f);
        AssertFloat(tstate.Ai2).IsEqual(0f);
        AssertInt(tev.Projectiles.Count).IsEqual(0);

        // Firing window 280..420 every 6 ticks (280,286,292,...); noise 0.5 => exact aim.
        tctx.CoreAi3 = 280f;
        tctx.TargetDeltaXPx = 10f;
        tctx.TargetDeltaYScreenPx = 0f;
        // Aim was computed on prior non-window tick as atan2(4,-3) from earlier test;
        // update aim with a non-window tick inside window gap test first.
        var aimState = new Boss.Ai075PartState();
        var aimCtx = tctx;
        aimCtx.CoreAi3 = 100f;
        aimCtx.TargetDeltaXPx = 10f;
        aimCtx.TargetDeltaYScreenPx = 0f;
        aimState = Boss.StepAi075Turret(aimState, aimCtx, new Boss.Ai075Events(), () => 0.5f);
        AssertFloat(aimState.Ai2).IsEqual(0f);
        tev = new Boss.Ai075Events();
        var fired = Boss.StepAi075Turret(aimState, tctx, tev, () => 0.5f);
        AssertInt(tev.Projectiles.Count).IsEqual(1);
        AssertInt(tev.Projectiles[0].ProjectileId).IsEqual(449);
        AssertInt(tev.Projectiles[0].DamageClassic).IsEqual(35);
        AssertInt(tev.Projectiles[0].DamageExpert).IsEqual(30);
        AssertFloat(tev.Projectiles[0].VelocityXPx).IsEqual(16f);
        AssertFloat(tev.Projectiles[0].VelocityYScreenPx).IsEqual(0f);
        AssertFloat(tev.Projectiles[0].OriginXPx).IsEqual(26f); // part + 16
        AssertFloat(fired.Ai3).IsEqual(280f);

        tctx.CoreAi3 = 286f;
        tev = new Boss.Ai075Events();
        Boss.StepAi075Turret(aimState, tctx, tev, () => 0.5f);
        AssertInt(tev.Projectiles.Count).IsEqual(1);
        tctx.CoreAi3 = 287f;
        tev = new Boss.Ai075Events();
        Boss.StepAi075Turret(aimState, tctx, tev, () => 0.5f);
        AssertInt(tev.Projectiles.Count).IsEqual(0);
        // Disallowed core states 1/-1/-2 suppress firing.
        tctx.CoreAi3 = 280f;
        foreach (int blocked in new[] { 1, -1, -2 })
        {
            tctx.CoreAi0 = blocked;
            tev = new Boss.Ai075Events();
            Boss.StepAi075Turret(aimState, tctx, tev, () => 0.5f);
            AssertInt(tev.Projectiles.Count).IsEqual(0);
        }

        // Cannon window 440..580 every 20 ticks: 440,460,... side right/left.
        var cctx = new Boss.Ai075CannonContext
        {
            CoreAi0 = 0,
            CoreAi3 = 440f,
            Side = 1,
            PartCenterXPx = 100f,
            PartCenterYScreenPx = 50f,
        };
        var cev = new Boss.Ai075Events();
        var cstate = Boss.StepAi075Cannon(new Boss.Ai075PartState(), cctx, cev, () => 0.5f);
        AssertInt(cev.Projectiles.Count).IsEqual(1);
        AssertInt(cev.Projectiles[0].ProjectileId).IsEqual(448);
        AssertInt(cev.Projectiles[0].DamageClassic).IsEqual(50);
        AssertInt(cev.Projectiles[0].DamageExpert).IsEqual(37);
        AssertFloat(cev.Projectiles[0].OriginXPx).IsEqual(136f);
        AssertFloat(cev.Projectiles[0].OriginYScreenPx).IsEqual(58f);
        AssertFloat(cev.Projectiles[0].VelocityXPx).IsEqual(8f);
        AssertInt(cev.Projectiles[0].ExtraAi1).IsEqual(20);
        AssertBool(cev.Projectiles[0].PlayItem39).IsTrue();
        AssertFloat(cstate.Ai3).IsEqual(440f);
        cctx.Side = -1;
        cev = new Boss.Ai075Events();
        Boss.StepAi075Cannon(cstate, cctx, cev, () => 0.5f);
        AssertFloat(cev.Projectiles[0].OriginXPx).IsEqual(64f);
        AssertFloat(cev.Projectiles[0].VelocityXPx).IsEqual(-8f);
        cctx.CoreAi3 = 441f;
        cev = new Boss.Ai075Events();
        Boss.StepAi075Cannon(cstate, cctx, cev, () => 0.5f);
        AssertInt(cev.Projectiles.Count).IsEqual(0);
        cctx.CoreAi3 = 460f;
        cev = new Boss.Ai075Events();
        Boss.StepAi075Cannon(cstate, cctx, cev, () => 0.5f);
        AssertInt(cev.Projectiles.Count).IsEqual(1);
    }
}
