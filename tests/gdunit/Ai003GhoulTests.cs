using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-DESERT-GHOULS: pure Desert Ghoul (524-527) AI_003 subset tests:
/// 2 px/tick ground accel 0.07, over-speed *0.8, 100x50 px lunge (x2 cap 3,
/// +4 vertical hop), stuck 60/600 reset rules, obstacle hops.
/// </summary>
[TestSuite]
public partial class Ai003GhoulTests
{
    private static Enemy.Ai003GhoulState Step(Enemy.Ai003GhoulState state, Vector3 toPlayerPx,
        bool targetValid = true, bool onFloor = true, bool moved = true, bool justHit = false,
        bool playerOverlap = false, float obstacleJump = 0f,
        bool doorAhead = false, bool doorLocked = false) =>
        Enemy.StepAi003GhoulState(state, toPlayerPx, targetValid, onFloor, moved, justHit,
            playerOverlap, obstacleJump, doorAhead, doorLocked);

    private static Enemy.Ai003GhoulState BaseState(Vector3 velocityPx) => new()
    {
        Heading = new Vector3(1f, 0f, 0f),
        Direction = 1f,
        SpriteDirection = 1f,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void DoorPushSixtyTicksAddsFiveProgressAndOpensAtTen()
    {
        AssertFloat(Enemy.Ai003GhoulDoorPushTicks).IsEqual(60f);
        AssertFloat(Enemy.Ai003GhoulDoorProgressPerPush).IsEqual(5f);
        AssertFloat(Enemy.Ai003GhoulDoorOpenProgress).IsEqual(10f);
        var state = BaseState(Vector3.Zero);
        for (int i = 0; i < 59; i++)
            state = Step(state, new Vector3(300f, 0f, 0f), doorAhead: true);
        AssertFloat(state.Ai2).IsEqualApprox(59f, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(0f, 0.0001f);
        AssertBool(state.DoorInteractRequested).IsFalse();

        state = Step(state, new Vector3(300f, 0f, 0f), doorAhead: true);
        AssertFloat(state.Ai2).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(5f, 0.0001f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.5f, 0.0001f);
        AssertBool(state.DoorInteractRequested).IsFalse();

        for (int i = 0; i < 60; i++)
            state = Step(state, new Vector3(300f, 0f, 0f), doorAhead: true);
        AssertFloat(state.Ai1).IsEqualApprox(10f, 0.0001f);
        AssertFloat(state.Ai2).IsEqualApprox(0f, 0.0001f);
        AssertBool(state.DoorInteractRequested).IsTrue();
        AssertFloat(state.Ai3).IsEqualApprox(0f, 0.0001f);

        // Locked door opens nothing and sets ai[3] = stuck threshold 60.
        var locked = BaseState(Vector3.Zero) with { Ai1 = 5f };
        for (int i = 0; i < 60; i++)
            locked = Step(locked, new Vector3(300f, 0f, 0f), doorAhead: true,
                doorLocked: true);
        AssertBool(locked.DoorInteractRequested).IsTrue();
        AssertFloat(locked.Ai3).IsEqualApprox(60f, 0.0001f);

        // No door ahead or airborne resets both door counters.
        var reset = BaseState(Vector3.Zero) with { Ai1 = 5f, Ai2 = 30f };
        reset = Step(reset, new Vector3(300f, 0f, 0f), doorAhead: false);
        AssertFloat(reset.Ai1).IsEqualApprox(0f, 0.0001f);
        AssertFloat(reset.Ai2).IsEqualApprox(0f, 0.0001f);
        var air = BaseState(Vector3.Zero) with { Ai1 = 5f, Ai2 = 30f };
        air = Step(air, new Vector3(300f, 0f, 0f), onFloor: false, doorAhead: true);
        AssertFloat(air.Ai1).IsEqualApprox(0f, 0.0001f);
        AssertFloat(air.Ai2).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AmbientLightAndSoundConstantsMatchVanilla()
    {
        AssertFloat(Enemy.Ai003GhoulCorruptionLightR).IsEqual(0.35f);
        AssertFloat(Enemy.Ai003GhoulCorruptionLightG).IsEqual(0.5f);
        AssertFloat(Enemy.Ai003GhoulCorruptionLightB).IsEqual(0.1f);
        AssertFloat(Enemy.Ai003GhoulCrimsonLightR).IsEqual(0.4f);
        AssertFloat(Enemy.Ai003GhoulCrimsonLightG).IsEqual(0.4f);
        AssertFloat(Enemy.Ai003GhoulCrimsonLightB).IsEqual(0.2f);
        AssertFloat(Enemy.Ai003GhoulHallowLightR).IsEqual(0.24f);
        AssertFloat(Enemy.Ai003GhoulHallowLightG).IsEqual(0.12f);
        AssertFloat(Enemy.Ai003GhoulHallowLightB).IsEqual(0.4f);
        AssertInt(Enemy.Ai003GhoulAmbientSoundInterval).IsEqual(700);
        AssertFloat(Enemy.Ai003GhoulLightTopOffsetPx).IsEqual(15f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AcceleratesAt007CapsAt2SlowBy08AndMovesAlong3DHeading()
    {
        var state = BaseState(Vector3.Zero);
        state = Step(state, new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(0f, 0.0001f);

        for (int i = 0; i < 60; i++)
            state = Step(state, new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(2f, 0.0001f);

        var over = Step(BaseState(new Vector3(2.5f, 0f, 0f)), new Vector3(100f, 0f, 0f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(2f, 0.0001f);

        var zState = BaseState(Vector3.Zero);
        zState.Heading = new Vector3(0f, 0f, 1f);
        zState = Step(zState, new Vector3(0f, 0f, 100f));
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(zState.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LungesWithin100x50PxCapsAt3AndAdds4Vertical()
    {
        // 64 px horizontal, same height, speed 1.2 -> accel 1.27 -> x2 = 2.54, +4 up.
        var lunge = Step(BaseState(new Vector3(1.2f, 0f, 0f)), new Vector3(64f, 0f, 0f));
        AssertFloat(lunge.VelocityPx.X).IsEqualApprox(2.54f, 0.001f);
        AssertFloat(lunge.VelocityPx.Y).IsEqualApprox(4f, 0.001f);

        // Vertical difference 60 px exceeds 50 px window: no lunge.
        var tooHigh = Step(BaseState(new Vector3(1.2f, 0f, 0f)), new Vector3(64f, 60f, 0f));
        AssertFloat(tooHigh.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);

        // Horizontal 100 px is strict < 100: no lunge at exactly 100.
        var edge = Step(BaseState(new Vector3(1.2f, 0f, 0f)), new Vector3(100f, 0f, 0f));
        AssertFloat(edge.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);

        // Lunge x2 velocity clamped to 3 px/tick.
        var capped = Step(BaseState(new Vector3(1.8f, 0f, 0f)), new Vector3(64f, 0f, 0f));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        AssertFloat(capped.VelocityPx.Y).IsEqualApprox(4f, 0.001f);

        // Moving away from player (speed <1 toward target) does not lunge.
        var away = Step(BaseState(new Vector3(-1.5f, 0f, 0f)), new Vector3(64f, 0f, 0f));
        AssertFloat(away.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(away.VelocityPx.X).IsLess(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckCounter60Cap600ResetsOnHitOrOverlapAndObstacleHop()
    {
        var stuck = BaseState(Vector3.Zero) with { Ai3 = 599f };
        stuck = Step(stuck, new Vector3(300f, 0f, 0f), moved: false);
        AssertFloat(stuck.Ai3).IsEqualApprox(600f, 0.0001f);
        stuck = Step(stuck, new Vector3(300f, 0f, 0f), moved: false);
        AssertFloat(stuck.Ai3).IsEqualApprox(0f, 0.0001f);

        var hitReset = Step(BaseState(Vector3.Zero) with { Ai3 = 10f },
            new Vector3(300f, 0f, 0f), justHit: true);
        AssertFloat(hitReset.Ai3).IsEqualApprox(0f, 0.0001f);

        var overlapReset = Step(BaseState(Vector3.Zero) with { Ai3 = 10f },
            new Vector3(300f, 0f, 0f), playerOverlap: true);
        AssertFloat(overlapReset.Ai3).IsEqualApprox(0f, 0.0001f);

        // Moving faster than 0.9 px/tick decrements ai[3].
        var decay = Step(BaseState(new Vector3(1.5f, 0f, 0f)) with { Ai3 = 10f },
            new Vector3(300f, 0f, 0f), moved: true);
        AssertFloat(decay.Ai3).IsEqualApprox(9f, 0.0001f);

        // Obstacle jump overrides vertical and suppresses lunge on the same tick.
        var hop = Step(BaseState(new Vector3(1.5f, 0f, 0f)), new Vector3(64f, 0f, 0f),
            obstacleJump: 7f);
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(7f, 0.0001f);
    }
}
