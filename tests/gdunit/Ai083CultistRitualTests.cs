using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI083-CULTIST-RITUAL: pure AI_083 tests for Mysterious Tablet 437 and
/// Lunatic Devotee 438 against NPC.cs 11847-11880, 31043-31191, 60352-60377.
/// </summary>
[TestSuite]
public partial class Ai083CultistRitualTests
{
    private static Enemy.Ai083State State() => new()
    {
        Direction = 1f,
        SpriteDirection = 1f,
    };

    private static Enemy.Ai083Context TabletCtx(bool floorValid = true,
        bool allDead = false) => new()
        {
            FloorValid = floorValid,
            AllLinkedCultistsDead = allDead,
        };

    private static Enemy.Ai083Context DevoteeCtx(bool masterAlive = true,
        float selfX = 0f, float masterX = 100f, bool justHit = false,
        float masterLocalAi0 = 0f) => new()
        {
            MasterAlive = masterAlive,
            JustHit = justHit,
            SelfCenterXPx = selfX,
            MasterCenterXPx = masterX,
            MasterLocalAi0 = masterLocalAi0,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void TabletFirstTickFloorCheckAndCultistSpawnMatchVanilla()
    {
        var state = State();

        // Floor invalid: localAI3=1, life=0/HitEffect without spawn.
        var bad = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Tablet, TabletCtx(floorValid: false));
        AssertFloat(bad.LocalAi3).IsEqual(1f);
        AssertBool(bad.DieRequested).IsTrue();
        AssertBool(bad.HitEffectRequested).IsTrue();
        AssertBool(bad.SpawnCultistsRequested).IsFalse();

        // Floor valid: sets localAI3=1 and requests four cultists; even if
        // the context reports no linked cultists yet, all-dead cannot fire on
        // the spawn tick.
        var ok = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Tablet, TabletCtx(floorValid: true,
                allDead: true));
        AssertFloat(ok.LocalAi3).IsEqual(1f);
        AssertBool(ok.SpawnCultistsRequested).IsTrue();
        AssertBool(ok.BossSpawnRequested).IsFalse();
        AssertBool(ok.DieRequested).IsFalse();
        AssertInt(ok.Frame).IsEqual(0);

        // Second tick does not respawn cultists; localAI3 stays 1.
        var second = Enemy.StepAi083State(ok,
            Enemy.Ai083ActorKind.Tablet, TabletCtx(allDead: false));
        AssertFloat(second.LocalAi3).IsEqual(1f);
        AssertBool(second.SpawnCultistsRequested).IsFalse();
        AssertBool(second.BossSpawnRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TabletHitActivationAndShatterTimelineMatchVanilla()
    {
        var state = State();
        state.LocalAi3 = 1f;

        // Linked hit sets LocalAi0=1; next tablet tick changes 1 -> 2 and
        // requests devotee ai1=1 / archer release.
        state.LocalAi0 = 1f;
        var activate = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(activate.LocalAi0).IsEqual(2f);
        AssertBool(activate.ActivateLinkedCultistsRequested).IsTrue();

        var noActivate = Enemy.StepAi083State(activate,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertBool(noActivate.ActivateLinkedCultistsRequested).IsFalse();

        // All four linked cultists dead: ai0=-1, ai1=0, ai3 reset 0 then +1;
        // boss spawn requested on this tick.
        var allDead = Enemy.StepAi083State(noActivate,
            Enemy.Ai083ActorKind.Tablet, TabletCtx(allDead: true));
        AssertFloat(allDead.Ai0).IsEqual(-1f);
        AssertFloat(allDead.Ai1).IsEqual(0f);
        AssertFloat(allDead.Ai3).IsEqual(1f);
        AssertBool(allDead.BossSpawnRequested).IsTrue();
        AssertBool(allDead.DieRequested).IsFalse();

        // Already in shatter state: ai0=-1 must not request a second boss.
        var again = Enemy.StepAi083State(allDead,
            Enemy.Ai083ActorKind.Tablet, TabletCtx(allDead: true));
        AssertBool(again.BossSpawnRequested).IsFalse();
        AssertFloat(again.Ai3).IsEqual(2f);

        // Projectile 526 dust trail fires when ai3 > 120 and ai3 % 10 == 1.
        var trailState = State();
        trailState.LocalAi3 = 1f;
        trailState.Ai0 = -1f;
        trailState.Ai3 = 120f;
        var trail = Enemy.StepAi083State(trailState,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(trail.Ai3).IsEqual(121f);
        AssertBool(trail.ShatterTrailRequested).IsTrue();
        var trail2 = Enemy.StepAi083State(trail,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertBool(trail2.ShatterTrailRequested).IsFalse();

        // At ai3 300 -> increments to 301 and shatters.
        var shatterState = State();
        shatterState.LocalAi3 = 1f;
        shatterState.Ai0 = -1f;
        shatterState.Ai3 = 300f;
        var shatter = Enemy.StepAi083State(shatterState,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(shatter.Ai3).IsEqual(301f);
        AssertBool(shatter.DieRequested).IsTrue();
        AssertBool(shatter.HitEffectRequested).IsTrue();
        AssertBool(shatter.ShatterBurstRequested).IsTrue();
        AssertBool(shatter.TabletDestroyedRequested).IsTrue();
        AssertBool(shatter.ShatterTrailRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TabletFrameCycleMatchesVanillaTwentyTickLoop()
    {
        var state = State();
        state.LocalAi3 = 1f;
        // Spawn tick increments frame counter once.
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(state.FrameCounter).IsEqual(1f);
        AssertInt(state.Frame).IsEqual(0);
        // 5-tick frame bands: counter 5..9 => frame 1.
        for (int i = 0; i < 4; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(state.FrameCounter).IsEqual(5f);
        AssertInt(state.Frame).IsEqual(1);
        // Counter 10 => frame 2, 15 => frame 3, 20 wraps to 0/frame 0.
        for (int i = 0; i < 5; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertInt(state.Frame).IsEqual(2);
        for (int i = 0; i < 5; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertInt(state.Frame).IsEqual(3);
        for (int i = 0; i < 5; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Tablet, TabletCtx());
        AssertFloat(state.FrameCounter).IsEqual(0f);
        AssertInt(state.Frame).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DevoteeSteeringFacingHitNotifyAndDespawnMatchVanilla()
    {
        // Velocity damping x0.93 and clamp below 0.1 to 0.
        var state = State();
        state.VelocityXPx = 1f;
        var damp = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(damp.VelocityXPx).IsEqualApprox(0.93f, 0.0001f);
        state.VelocityXPx = 0.1f;
        var stop = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(stop.VelocityXPx).IsEqual(0f);

        // Master on the right and direction already 1: velocity preserved.
        state = State();
        state.VelocityXPx = 0.5f;
        var sameSide = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx(masterX: 100f));
        AssertFloat(sameSide.Direction).IsEqual(1f);
        AssertFloat(sameSide.VelocityXPx).IsEqualApprox(0.465f, 0.0001f);

        // Master crosses to the left: velocity zeroed, direction/sprite -1.
        state = State();
        state.VelocityXPx = 1f;
        var turn = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx(masterX: -100f));
        AssertFloat(turn.VelocityXPx).IsEqual(0f);
        AssertFloat(turn.Direction).IsEqual(-1f);
        AssertFloat(turn.SpriteDirection).IsEqual(-1f);

        // justHit notifies Tablet only while master localAI0 == 0.
        state = State();
        var hit = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee,
            DevoteeCtx(justHit: true, masterLocalAi0: 0f));
        AssertBool(hit.NotifyMasterHitRequested).IsTrue();
        var hitAwake = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee,
            DevoteeCtx(justHit: true, masterLocalAi0: 1f));
        AssertBool(hitAwake.NotifyMasterHitRequested).IsFalse();

        // Master gone: dies immediately (life=0/HitEffect/active=false).
        state = State();
        var masterGone = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx(masterAlive: false));
        AssertBool(masterGone.DieRequested).IsTrue();
        AssertBool(masterGone.HitEffectRequested).IsTrue();

        // ai0 cycles 0..299 and resets at 300.
        state = State();
        state.Ai0 = 299f;
        var reset = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(reset.Ai0).IsEqual(0f);
        AssertBool(reset.Ai0ResetRequested).IsTrue();

        // None kind is a no-op.
        var none = Enemy.StepAi083State(State(),
            Enemy.Ai083ActorKind.None, DevoteeCtx());
        AssertInt(none.Frame).IsEqual(0);
        AssertBool(none.DieRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DevoteeFrameCycleAndWakeDoubleStepMatchVanilla()
    {
        // Normal cycle: +1 per tick, 49 reset, 7-tick bands, ping-pong 0,1,2,3,2,1,0.
        var state = State();
        for (int i = 0; i < 6; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(state.FrameCounter).IsEqual(6f);
        AssertInt(state.Frame).IsEqual(0);
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(state.FrameCounter).IsEqual(7f);
        AssertInt(state.Frame).IsEqual(1);

        // Counter 28..34 -> band 4 -> ping-pong 6-4 = 2; 35 -> 5 -> 1; 42 -> 6 -> 0.
        state = State();
        state.FrameCounter = 27f;
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertInt(state.Frame).IsEqual(2);
        state.FrameCounter = 34f;
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertInt(state.Frame).IsEqual(1);
        state.FrameCounter = 41f;
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertInt(state.Frame).IsEqual(0);
        state.FrameCounter = 48f;
        state = Enemy.StepAi083State(state,
            Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(state.FrameCounter).IsEqual(0f);
        AssertInt(state.Frame).IsEqual(0);

        // Awakened ai1==1 adds a second frame counter step per tick.
        state = State();
        state.Ai1 = 1f;
        for (int i = 0; i < 7; i++)
            state = Enemy.StepAi083State(state,
                Enemy.Ai083ActorKind.Devotee, DevoteeCtx());
        AssertFloat(state.FrameCounter).IsEqual(14f);
        AssertInt(state.Frame).IsEqual(2);
    }
}
