using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AIDESPAWN-CLOCK-EXACT: pure vanilla CheckActive/EncourageDespawn clock
/// (NPC.cs 5327-5333, 64907-65000) and AI_022 encourage flags.
/// </summary>
[TestSuite]
public partial class AiDespawnClockTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EncourageDiscourageAndActiveTimeMatchVanilla()
    {
        var clock = new AiDespawnClock();
        AssertInt(clock.TimeLeft).IsEqual(750);
        AssertBool(clock.DespawnEncouraged).IsFalse();

        clock.Encourage(10);
        AssertInt(clock.TimeLeft).IsEqual(10);
        AssertBool(clock.DespawnEncouraged).IsTrue();
        // Encourage never increases an already lower timeLeft.
        clock.Encourage(60);
        AssertInt(clock.TimeLeft).IsEqual(10);
        // Discourage raises timeLeft and clears the flag.
        clock.Discourage(500);
        AssertInt(clock.TimeLeft).IsEqual(500);
        AssertBool(clock.DespawnEncouraged).IsFalse();
        clock.Discourage(300);
        AssertInt(clock.TimeLeft).IsEqual(500);
        clock.Encourage(100);
        AssertInt(clock.TimeLeft).IsEqual(100);
        AssertBool(clock.DespawnEncouraged).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StepStateAwakeResetDecrementAndActiveRangeRemoval()
    {
        // Awake reset happens inside CheckActive before the decrement, so the
        // resulting timeLeft is 750-1=749 and despawnEncouraged is cleared.
        var state = new AiDespawnClock.State { TimeLeft = 10, DespawnEncouraged = true };
        bool removed = AiDespawnClock.StepState(ref state,
            playerInAwakeRect: true, playerInActiveRange: true);
        AssertInt(state.TimeLeft).IsEqual(749);
        AssertBool(state.DespawnEncouraged).IsFalse();
        AssertBool(removed).IsFalse();

        // Outside awake but inside active range: flag persists, decrements to 0,
        // and removal waits until the player leaves the active range.
        state = new AiDespawnClock.State { TimeLeft = 3, DespawnEncouraged = true };
        for (int i = 0; i < 3; i++)
        {
            removed = AiDespawnClock.StepState(ref state,
                playerInAwakeRect: false, playerInActiveRange: true);
            AssertBool(removed).IsFalse();
        }
        AssertInt(state.TimeLeft).IsEqual(0);
        AssertBool(state.DespawnEncouraged).IsTrue();
        removed = AiDespawnClock.StepState(ref state,
            playerInAwakeRect: false, playerInActiveRange: true);
        AssertBool(removed).IsFalse();
        removed = AiDespawnClock.StepState(ref state,
            playerInAwakeRect: false, playerInActiveRange: false);
        AssertBool(removed).IsTrue();

        // Exempt NPCs return early with full activeTime.
        state = new AiDespawnClock.State { TimeLeft = 1, DespawnEncouraged = true };
        removed = AiDespawnClock.StepState(ref state,
            playerInAwakeRect: false, playerInActiveRange: false, exempt: true);
        AssertBool(removed).IsFalse();
        AssertInt(state.TimeLeft).IsEqual(AiDespawnClock.ActiveTimeTicks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WorldRectanglesUseVanilla1920x1200Sizes()
    {
        var clock = new AiDespawnClock();
        // Near player center: awake rectangle resets to 750 then decrements.
        bool removed = clock.Step(Vector3.Zero, new Vector3(1f, 0f, 0f), 0.4f, 0.6f);
        AssertInt(clock.TimeLeft).IsEqual(749);
        AssertBool(removed).IsFalse();

        // 40wu is beyond the ~31.5wu awake half-width but inside 126wu active range.
        clock.SetState(10, true);
        removed = clock.Step(Vector3.Zero, new Vector3(40f, 0f, 0f), 0.4f, 0.6f);
        AssertInt(clock.TimeLeft).IsEqual(9);
        AssertBool(clock.DespawnEncouraged).IsTrue();
        AssertBool(removed).IsFalse();

        // Active range X = 4032px = 126wu; vertical = 2520px = 78.75wu.
        clock.SetState(0, true);
        removed = clock.Step(Vector3.Zero, new Vector3(125f, 0f, 0f), 0.4f, 0.6f);
        AssertBool(removed).IsFalse();
        clock.SetState(0, true);
        removed = clock.Step(Vector3.Zero, new Vector3(127f, 0f, 0f), 0.4f, 0.6f);
        AssertBool(removed).IsTrue();
        clock.SetState(0, true);
        removed = clock.Step(Vector3.Zero, new Vector3(0f, 78f, 0f), 0.4f, 0.6f);
        AssertBool(removed).IsFalse();
        clock.SetState(0, true);
        removed = clock.Step(Vector3.Zero, new Vector3(0f, 80f, 0f), 0.4f, 0.6f);
        AssertBool(removed).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai022GhostAndPoltergeistRequestEncourageDespawn()
    {
        // Ghost far/dead with ai[3] != 1 calls EncourageDespawn(10).
        var ghost = new Enemy.Ai022State { Ai3 = 0f };
        ghost = Enemy.StepAi022State(ghost, new Vector3(4000f, 0f, 0f),
            anchorDeltaPx: Vector3.Zero, kind: Enemy.Ai022Kind.Ghost,
            eclipseActive: false, wet: false, collideX: false, collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero, solidAheadInRange: false,
            immediateSolidAhead: false, idleRandomSign: 1, ghostFarOrDead: true);
        AssertBool(ghost.EncourageDespawn).IsTrue();
        AssertBool(ghost.Flag30).IsTrue();
        AssertBool(ghost.IdleFlag31).IsTrue();

        // Ghost ai[3] == 1 fades without EncourageDespawn.
        var fading = new Enemy.Ai022State { Ai3 = 1f, Opacity = 1f };
        fading = Enemy.StepAi022State(fading, new Vector3(4000f, 0f, 0f),
            anchorDeltaPx: Vector3.Zero, kind: Enemy.Ai022Kind.Ghost,
            eclipseActive: false, wet: false, collideX: false, collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero, solidAheadInRange: false,
            immediateSolidAhead: false, idleRandomSign: 1, ghostFarOrDead: true);
        AssertBool(fading.EncourageDespawn).IsFalse();
        AssertFloat(fading.Opacity).IsEqualApprox(0.975f, 0.0001f);

        // Poltergeist outside Pumpkin Moon has flag31 and calls EncourageDespawn(10);
        // Reaper outside Eclipse has flag31 but never calls EncourageDespawn.
        var poltergeist = new Enemy.Ai022State();
        poltergeist = Enemy.StepAi022State(poltergeist, new Vector3(100f, 0f, 0f),
            anchorDeltaPx: Vector3.Zero, kind: Enemy.Ai022Kind.Poltergeist,
            eclipseActive: false, wet: false, collideX: false, collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero, solidAheadInRange: false,
            immediateSolidAhead: false, idleRandomSign: 1, ghostFarOrDead: false);
        AssertBool(poltergeist.IdleFlag31).IsTrue();
        AssertBool(poltergeist.EncourageDespawn).IsTrue();

        var reaper = new Enemy.Ai022State();
        reaper = Enemy.StepAi022State(reaper, new Vector3(100f, 0f, 0f),
            anchorDeltaPx: Vector3.Zero, kind: Enemy.Ai022Kind.Reaper,
            eclipseActive: false, wet: false, collideX: false, collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero, solidAheadInRange: false,
            immediateSolidAhead: false, idleRandomSign: 1, ghostFarOrDead: false);
        AssertBool(reaper.IdleFlag31).IsTrue();
        AssertBool(reaper.EncourageDespawn).IsFalse();
    }
}
