using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.entities.bosses;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI123-DEERCLOPS-STATE: pure coverage for vanilla NPC 668 Deerclops
/// AI_123 (NPC.cs 37210-37764) fade charge, Expert passive shadow hands,
/// exact state-0 closest-point hitbox selection, phase timings and events,
/// go-home/teleport/despawn conditions.
/// </summary>
[TestSuite]
public partial class Ai123DeerclopsTests
{
    private static Boss.Ai123State State(int state = 0, float timer = 0f,
        float close = 0f, float shadow = 0f, float fade = 0f,
        float timeLeft = 86400f) => new()
        {
            State = state,
            Timer = timer,
            CloseSpikeCount = close,
            ShadowClock = shadow,
            FadeCharge = fade,
            TimeLeftTicks = timeLeft,
        };

    private static Boss.Ai123Context Ctx(
        bool expert = false, bool homeSet = true, bool targetValid = true,
        bool targetAlive = true, bool inSnow = true, bool canSlow = true,
        float life = 1f, float targetX = 0f, float targetY = 128f,
        float targetWidth = 20f, float targetHeight = 42f,
        float bossX = 0f, float bossY = 100f, float bossTopY = 40f,
        float bossBottomY = 160f, float bossVx = 0f, float bossVy = 0f,
        float bossHomeDist = 500f, float playerHomeDist = 100f,
        float homePointY = 100f) => new()
        {
            ExpertMode = expert,
            HomeSet = homeSet,
            TargetValid = targetValid,
            TargetAlive = targetAlive,
            PlayerInSnow = inSnow,
            PlayerCanReceiveSlow = canSlow,
            LifeFraction = life,
            TargetCenterXPx = targetX,
            TargetCenterYPx = targetY,
            TargetWidthPx = targetWidth,
            TargetHeightPx = targetHeight,
            BossCenterXPx = bossX,
            BossCenterYPx = bossY,
            BossTopYPx = bossTopY,
            BossBottomYPx = bossBottomY,
            BossVelocityXPxPerTick = bossVx,
            BossVelocityYPxPerTick = bossVy,
            DistanceBossCenterToHomePx = bossHomeDist,
            DistancePlayerToHomePx = playerHomeDist,
            HomePointYPx = homePointY,
        };

    private static Boss.Ai123State Step(Boss.Ai123State state,
        Boss.Ai123Context ctx, out Boss.Ai123Events events)
    {
        events = new Boss.Ai123Events();
        return Boss.StepDeerclopsAi123(state, ctx, ref events);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FadeChargeAndExpertPassiveShadowHandsMatchVanilla()
    {
        // localAI[3]: distance >= 450 px builds +1/tick to 30 = dontTakeDamage,
        // closer than 450 px decays -1/tick back to 0.
        var farCtx = Ctx(targetX: 500f, targetY: 100f);
        var state = State(state: 99);
        for (int i = 0; i < 29; i++)
        {
            state = Step(state, farCtx, out var ev);
            AssertFloat(state.FadeCharge).IsEqual(i + 1f);
            AssertBool(ev.Immune).IsFalse();
        }
        state = Step(state, farCtx, out var immuneEv);
        AssertFloat(state.FadeCharge).IsEqual(30f);
        AssertBool(immuneEv.Immune).IsTrue();
        state = Step(state, farCtx, out _);
        AssertFloat(state.FadeCharge).IsEqual(30f);

        var nearCtx = Ctx(targetX: 449f, targetY: 100f);
        for (int i = 0; i < 29; i++)
            state = Step(state, nearCtx, out var decayEv);
        AssertFloat(state.FadeCharge).IsEqual(1f);
        state = Step(state, nearCtx, out var expiringEv);
        AssertFloat(state.FadeCharge).IsEqual(0f);
        AssertBool(expiringEv.Immune).IsFalse();

        // Expert passive shadow hands (SpawnPassiveShadowHands): interval is
        // Remap(lifePercent,1,0,80,40), spawning every interval and resetting
        // localAI[2]=0 after the third spawn.
        var expertFull = State(state: 99);
        var fullCtx = Ctx(expert: true, life: 1f);
        var spawnTicks = new System.Collections.Generic.List<int>();
        for (int tick = 1; tick <= 320; tick++)
        {
            expertFull = Step(expertFull, fullCtx, out var ev);
            if (ev.SpawnPassiveShadowHand)
                spawnTicks.Add(tick);
            if (tick == 240)
                AssertFloat(expertFull.ShadowClock).IsEqual(0f);
        }
        AssertInt(spawnTicks.Count).IsEqual(4);
        AssertInt(spawnTicks[0]).IsEqual(80);
        AssertInt(spawnTicks[1]).IsEqual(160);
        AssertInt(spawnTicks[2]).IsEqual(240);
        AssertInt(spawnTicks[3]).IsEqual(320);

        var expertHalf = State(state: 99);
        var halfCtx = Ctx(expert: true, life: 0.5f);
        int halfSpawns = 0;
        for (int tick = 1; tick <= 180; tick++)
        {
            expertHalf = Step(expertHalf, halfCtx, out var ev);
            if (ev.SpawnPassiveShadowHand) halfSpawns++;
            if (tick == 180)
                AssertFloat(expertHalf.ShadowClock).IsEqual(0f);
        }
        AssertInt(halfSpawns).IsEqual(3);

        // Non-Expert resets localAI[2] and never spawns passive hands.
        var classic = State(state: 99, shadow: 55f);
        classic = Step(classic, Ctx(expert: false), out var classicEv);
        AssertFloat(classic.ShadowClock).IsEqual(0f);
        AssertBool(classicEv.SpawnPassiveShadowHand).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StateZeroAttackSelectionUsesClosestPointGeometryAndCounters()
    {
        // ShouldRunAway (isChasing:true): invalid/dead target or >= 2400 px.
        var invalid = Step(State(), Ctx(targetValid: false), out _);
        AssertInt(invalid.State).IsEqual(6);
        AssertFloat(invalid.CloseSpikeCount).IsEqual(0f);
        var dead = Step(State(), Ctx(targetAlive: false), out _);
        AssertInt(dead.State).IsEqual(6);
        var far = Step(State(), Ctx(targetX: 2400f, targetY: 100f), out _);
        AssertInt(far.State).IsEqual(6);
        var nearEdge = Step(State(), Ctx(targetX: 2399f, targetY: 100f), out _);
        AssertInt(nearEdge.State).IsEqual(0);
        AssertFloat(nearEdge.Timer).IsEqual(1f);

        // Close target inside 32px-forward closest-point geometry:
        // ForwardSpikes increments localAI[1]; at >=2 selects BothSidesSpikes
        // and clears localAI[1].
        var forward = Step(State(close: 0f), Ctx(), out var fwdEv);
        AssertInt(forward.State).IsEqual(1);
        AssertFloat(forward.Timer).IsEqual(0f);
        AssertFloat(forward.CloseSpikeCount).IsEqual(1f);
        AssertBool(fwdEv.ResetVelocityX).IsTrue();
        var secondForward = Step(State(close: 1f), Ctx(), out _);
        AssertInt(secondForward.State).IsEqual(1);
        AssertFloat(secondForward.CloseSpikeCount).IsEqual(2f);
        var bothSides = Step(State(close: 2f), Ctx(), out _);
        AssertInt(bothSides.State).IsEqual(4);
        AssertFloat(bothSides.CloseSpikeCount).IsEqual(0f);

        // Horizontal boundary |vx| < 120: closest point x=119 enters, x=120 not.
        var x119 = Step(State(), Ctx(targetX: 129f), out _);
        AssertInt(x119.State).IsEqual(1);
        var x120 = Step(State(), Ctx(targetX: 130f), out _);
        AssertInt(x120.State).IsEqual(0);

        // flag4: |vx| >= |vy|*0.6 OR length < 48.
        // dx=0, dy=40 => len<48 enters; dy=50 => no.
        var shortLen = Step(State(), Ctx(targetX: 0f, targetY: 189f), out _);
        AssertInt(shortLen.State).IsEqual(1);
        var longLen = Step(State(), Ctx(targetX: 0f, targetY: 199f), out _);
        AssertInt(longLen.State).IsEqual(0);

        // flag5 upper/lower bounds (100+height <=, -200 >=) gate flag6 too.
        var upperOk = Step(State(close: 2f), Ctx(targetX: 0f, targetY: 291f), out _);
        AssertInt(upperOk.State).IsEqual(4); // dy = closest top(270)-128 = 142
        var upperFail = Step(State(close: 2f), Ctx(targetX: 0f, targetY: 292f), out _);
        AssertInt(upperFail.State).IsEqual(0); // dy = 143 > 100+42
        var lowerOk = Step(State(close: 2f), Ctx(targetX: 0f, targetY: -93f), out _);
        AssertInt(lowerOk.State).IsEqual(4); // bottom -72 - 128 = -200
        var lowerFail = Step(State(close: 2f), Ctx(targetX: 0f, targetY: -94f), out _);
        AssertInt(lowerFail.State).IsEqual(0); // -201 < -200

        // Grounded velocity gates: nonzero velocity.Y blocks close attacks.
        var airborne = Step(State(close: 2f), Ctx(bossVy: 0.1f), out _);
        AssertInt(airborne.State).IsEqual(0);
        AssertFloat(airborne.CloseSpikeCount).IsEqual(2f);

        // Moving + timer >=240 -> GroundSlam (state2), resetting localAI[1].
        var moving = Step(State(timer: 239f, close: 2f, fade: 0f),
            Ctx(bossVx: 0.1f, canSlow: false, targetX: 500f, targetY: 100f), out _);
        // Far target keeps state0 but prevents close spike; timer reaches 240.
        AssertInt(moving.State).IsEqual(2);
        AssertFloat(moving.CloseSpikeCount).IsEqual(0f);
        var movingEarly = Step(State(timer: 238f, close: 2f),
            Ctx(bossVx: 0.1f, canSlow: false, targetX: 500f, targetY: 100f), out _);
        AssertInt(movingEarly.State).IsEqual(0);
        AssertFloat(movingEarly.Timer).IsEqual(239f);

        // Stopped + timer >=90 -> ShadowHands (state5), resetting localAI[1].
        var stopped = Step(State(timer: 89f, close: 2f),
            Ctx(bossVx: 0f, targetX: 500f, targetY: 100f), out _);
        AssertInt(stopped.State).IsEqual(5);
        AssertFloat(stopped.CloseSpikeCount).IsEqual(0f);
        var stoppedEarly = Step(State(timer: 88f, close: 2f),
            Ctx(bossVx: 0f, targetX: 500f, targetY: 100f), out _);
        AssertInt(stoppedEarly.State).IsEqual(0);

        // Moving (not stopped) at >=120 with |vx|>100 and canSlow -> SlowRoar.
        // Target hitbox left edge 190 -> vector x=190, grounded player dy=0.
        var slow = Step(State(timer: 119f, close: 2f),
            Ctx(bossVx: 0.1f, targetX: 200f, targetY: 128f), out _);
        AssertInt(slow.State).IsEqual(3);
        AssertFloat(slow.CloseSpikeCount).IsEqual(0f);
        var slowBlocked = Step(State(timer: 119f, close: 2f),
            Ctx(bossVx: 0.1f, canSlow: false, targetX: 200f, targetY: 128f), out _);
        AssertInt(slowBlocked.State).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PerStateTimingsSoundsProjectilesAndTransitionsMatchVanilla()
    {
        // State 1 ForwardSpikes: scream at tick 0, camera & 4-spike batches at
        // 36/40/44/48/52 (offsets 0..19), state returns to 0 at tick 80.
        var s1 = State(state: 1, timer: 0f, close: 1f);
        var batches = new System.Collections.Generic.List<(int Start, int End)>();
        int cameraUpTicks = 0;
        for (int tick = 1; tick <= 80; tick++)
        {
            s1 = Step(s1, Ctx(), out var ev);
            if (tick == 1) AssertBool(ev.Scream).IsTrue();
            if (ev.CameraPunchUp) cameraUpTicks++;
            if (ev.ForwardSpikeEnd > ev.ForwardSpikeStart)
                batches.Add((ev.ForwardSpikeStart, ev.ForwardSpikeEnd));
            AssertBool(ev.HaltMovement).IsTrue();
        }
        AssertInt(cameraUpTicks).IsEqual(1);
        AssertInt(batches.Count).IsEqual(5);
        for (int i = 0; i < 5; i++)
        {
            AssertInt(batches[i].Start).IsEqual(i * 4);
            AssertInt(batches[i].End).IsEqual(i * 4 + 4);
        }
        AssertInt(s1.State).IsEqual(0);
        AssertFloat(s1.Timer).IsEqual(0f);
        AssertFloat(s1.CloseSpikeCount).IsEqual(1f);

        // State 2 GroundSlam: scream tick 0, second scream at 12, rubble sound +
        // camera + chunk 0 at 32, chunks 1..19 at 33..51, state 0 at 60.
        var s2 = State(state: 2);
        int scream2 = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            s2 = Step(s2, Ctx(), out var ev);
            if (tick == 1) AssertBool(ev.Scream).IsTrue();
            if (ev.SecondScream) scream2++;
            if (tick == 12) AssertBool(ev.SecondScream).IsTrue();
            if (tick == 32)
            {
                AssertBool(ev.RubbleSound).IsTrue();
                AssertBool(ev.CameraPunchDown).IsTrue();
                AssertInt(ev.RubbleIndex).IsEqual(0);
            }
            if (tick >= 33 && tick <= 51)
                AssertInt(ev.RubbleIndex).IsEqual(tick - 32);
            if (tick >= 52)
                AssertInt(ev.RubbleIndex).IsEqual(-1);
            if (tick == 60)
            {
                // RubbleIndex was computed before transition on tick 59; tick 60
                // has no index, and transitions to state 0.
            }
        }
        AssertInt(scream2).IsEqual(1);
        AssertInt(s2.State).IsEqual(0);
        AssertFloat(s2.Timer).IsEqual(0f);

        // State 4 BothSidesSpikes: camera tick 56, pairs at even offsets 0..14
        // (15 per side = 30 total), state 0 at 90.
        var s4 = State(state: 4);
        int sideOffsets = 0;
        int bothCamera = 0;
        for (int tick = 1; tick <= 90; tick++)
        {
            s4 = Step(s4, Ctx(), out var ev);
            if (tick == 1) AssertBool(ev.Scream).IsTrue();
            if (ev.CameraPunchUp) bothCamera++;
            if (ev.BothSidesSpikeEnd > ev.BothSidesSpikeStart)
                sideOffsets += ev.BothSidesSpikeEnd - ev.BothSidesSpikeStart;
        }
        AssertInt(bothCamera).IsEqual(1);
        AssertInt(sideOffsets).IsEqual(15);
        AssertInt(s4.State).IsEqual(0);

        // State 3 SlowRoar: camera/slow pulses at 28,32,...60; scream+target at 30.
        var s3 = State(state: 3);
        int slowPulses = 0, slowCameras = 0, slowScreams = 0, slowTargets = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            s3 = Step(s3, Ctx(), out var ev);
            if (ev.SlowPulse) slowPulses++;
            if (ev.CameraPunchRandom) slowCameras++;
            if (ev.Scream)
            {
                slowScreams++;
                AssertInt(tick).IsEqual(31);
            }
            if (ev.TargetClosest)
            {
                slowTargets++;
                AssertInt(tick).IsEqual(30);
            }
        }
        AssertInt(slowPulses).IsEqual(9);
        AssertInt(slowCameras).IsEqual(9);
        AssertInt(slowScreams).IsEqual(1);
        AssertInt(slowTargets).IsEqual(1);
        AssertInt(s3.State).IsEqual(0);

        // State 5 ShadowHands: camera pulses 28..60, scream+target+6 hands at 30.
        var s5 = State(state: 5);
        int shadowHandsEvents = 0, shadowScreams = 0, shadowTargets = 0, shadowCameras = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            s5 = Step(s5, Ctx(), out var ev);
            if (ev.CameraPunchRandom) shadowCameras++;
            if (ev.Scream) shadowScreams++;
            if (ev.TargetClosest) shadowTargets++;
            if (ev.SpawnShadowHandsAt30)
            {
                shadowHandsEvents++;
                AssertInt(tick).IsEqual(30);
            }
        }
        AssertInt(shadowHandsEvents).IsEqual(1);
        AssertInt(shadowScreams).IsEqual(1);
        AssertInt(shadowTargets).IsEqual(1);
        AssertInt(shadowCameras).IsEqual(9);
        AssertInt(s5.State).IsEqual(0);

        // State 7 TeleportHome: scream at 30, camera pulses, teleport only at 40.
        var s7 = State(state: 7);
        int teleports = 0, s7Screams = 0, s7Cameras = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            s7 = Step(s7, Ctx(), out var ev);
            if (ev.TeleportHome)
            {
                teleports++;
                AssertInt(tick).IsEqual(40);
            }
            if (ev.Scream) s7Screams++;
            if (ev.CameraPunchRandom) s7Cameras++;
        }
        AssertInt(teleports).IsEqual(1);
        AssertInt(s7Screams).IsEqual(1);
        AssertInt(s7Cameras).IsEqual(9);
        AssertInt(s7.State).IsEqual(0);

        // State 8 Despawn: scream at 30, camera pulses, despawn at tick 40.
        var s8 = State(state: 8);
        int despawns = 0, s8Screams = 0;
        for (int tick = 1; tick <= 40; tick++)
        {
            s8 = Step(s8, Ctx(), out var ev);
            if (ev.Despawn)
            {
                despawns++;
                AssertInt(tick).IsEqual(40);
            }
            if (ev.Scream)
            {
                s8Screams++;
                // Vanilla checks ai[1] == 30 before incrementing it.
                AssertInt(tick).IsEqual(31);
            }
        }
        AssertInt(despawns).IsEqual(1);
        AssertInt(s8Screams).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StateSixGoHomeHaltTeleportAndDespawnMatchVanilla()
    {
        // ShouldRunAway(isChasing:false) returns to state 0 when the player is
        // alive, in Snow or within 480 px of home, and within 2400 px.
        var returnIdle = Step(State(state: 6, close: 2f),
            Ctx(targetX: 100f, targetY: 100f), out _);
        AssertInt(returnIdle.State).IsEqual(0);
        AssertFloat(returnIdle.Timer).IsEqual(0f);
        AssertFloat(returnIdle.CloseSpikeCount).IsEqual(0f);

        // Not in Snow and >480 px from home stays in state6; dead player too.
        var away = Step(State(state: 6, timer: 0f, close: 2f),
            Ctx(targetX: 100f, targetY: 100f, inSnow: false, playerHomeDist: 481f), out var awayEv);
        AssertInt(away.State).IsEqual(6);
        AssertFloat(away.Timer).IsEqual(1f);
        AssertBool(awayEv.GoHome).IsTrue();
        AssertBool(awayEv.HaltMovement).IsTrue(); // dist home 500 < 1020, 1%600<420
        var dead = Step(State(state: 6), Ctx(targetAlive: false, inSnow: false,
            playerHomeDist: 0f, bossHomeDist: 2000f), out _);
        AssertInt(dead.State).IsEqual(6);

        // timeLeft <= 0 -> state8 despawn (takes priority after ShouldRunAway).
        var despawn = Step(State(state: 6, timeLeft: 0f),
            Ctx(inSnow: false, playerHomeDist: 481f), out _);
        AssertInt(despawn.State).IsEqual(8);
        AssertFloat(despawn.Timer).IsEqual(0f);
        AssertFloat(despawn.CloseSpikeCount).IsEqual(0f);
        // If run-away check fails, returns idle before timeLeft check.
        var idleFirst = Step(State(state: 6, timeLeft: 0f), Ctx(), out _);
        AssertInt(idleFirst.State).IsEqual(0);

        // Halt movement: near home (<1020) and Timer%600 < 420.
        var halt419 = Step(State(state: 6, timer: 418f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 500f), out var halt419Ev);
        AssertFloat(halt419.Timer).IsEqual(419f);
        AssertBool(halt419Ev.HaltMovement).IsTrue();
        var halt420 = Step(State(state: 6, timer: 419f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 500f), out var halt420Ev);
        AssertFloat(halt420.Timer).IsEqual(420f);
        AssertBool(halt420Ev.HaltMovement).IsFalse();
        var haltWrap = Step(State(state: 6, timer: 599f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 500f), out var haltWrapEv);
        AssertFloat(haltWrap.Timer).IsEqual(600f);
        AssertBool(haltWrapEv.HaltMovement).IsTrue();

        // Teleport when >1020 px from home after 1500 ticks.
        var teleIn = Step(State(state: 6, timer: 1499f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 1020f), out _);
        AssertInt(teleIn.State).IsEqual(7);
        AssertFloat(teleIn.CloseSpikeCount).IsEqual(0f);
        var teleEarly = Step(State(state: 6, timer: 1497f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 1020f), out _);
        AssertInt(teleEarly.State).IsEqual(6);
        AssertFloat(teleEarly.Timer).IsEqual(1498f);

        // Even near home, being >1600 px below home top forces teleport at 300.
        var below = Step(State(state: 6, timer: 299f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 500f,
                homePointY: 0f, bossTopY: 1601f), out _);
        AssertInt(below.State).IsEqual(7);
        var belowEarly = Step(State(state: 6, timer: 297f),
            Ctx(inSnow: false, playerHomeDist: 481f, bossHomeDist: 500f,
                homePointY: 0f, bossTopY: 1600f), out _);
        AssertInt(belowEarly.State).IsEqual(6);
        AssertFloat(belowEarly.Timer).IsEqual(298f);
    }
}
