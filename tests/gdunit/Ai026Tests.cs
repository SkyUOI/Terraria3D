using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI026-UNICORN-WOLF-TUMBLEWEED: pure vanilla AI_026 ground acceleration,
/// close/obstacle hops, wrong-way damping, Tumbleweed wind speed and stuck counter.
/// </summary>
[TestSuite]
public partial class Ai026Tests
{
    private static Enemy.Ai026State Step(Enemy.Ai026State state, Enemy.Ai026Kind kind,
        Vector3 toPlayerPx, bool targetValid = true, bool onFloor = true, bool wet = false,
        bool moved = true, bool justHit = false, float obstacleJump = 0f,
        float windTarget = 0f, bool desert = true) =>
        Enemy.StepAi026State(state, kind, toPlayerPx, targetValid, onFloor, wet, moved,
            justHit, obstacleJump, windTarget, desert);

    private static Enemy.Ai026State BaseState(Vector3 velocityPx) => new()
    {
        Heading = new Vector3(1f, 0f, 0f),
        Direction = 1f,
        SpriteDirection = 1f,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void UnicornAcceleratesAt007CapsAt6AndDeceleratesBy08()
    {
        var state = BaseState(Vector3.Zero);
        state = Step(state, Enemy.Ai026Kind.Unicorn, new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(0f, 0.0001f);

        for (int i = 0; i < 120; i++)
            state = Step(state, Enemy.Ai026Kind.Unicorn, new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(6f, 0.0001f);

        var tooFast = Step(BaseState(new Vector3(8f, 0f, 0f)), Enemy.Ai026Kind.Unicorn,
            new Vector3(100f, 0f, 0f));
        AssertFloat(tooFast.VelocityPx.X).IsEqualApprox(6.4f, 0.0001f);

        // 3D heading toward +Z accelerates along Z rather than X.
        var zState = BaseState(Vector3.Zero);
        zState.Heading = new Vector3(0f, 0f, 1f);
        zState = Step(zState, Enemy.Ai026Kind.Unicorn, new Vector3(0f, 0f, 100f));
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(zState.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WolfAndTumbleweedDampenWrongWayJumpWithin100PxUnicornDoesNot()
    {
        // Wolf wrong-way damping 0.95 then generic acceleration +0.07.
        var wolfReverse = Step(BaseState(new Vector3(-4f, 0f, 0f)), Enemy.Ai026Kind.Wolf,
            new Vector3(100f, 0f, 0f));
        AssertFloat(wolfReverse.VelocityPx.X).IsEqualApprox(-3.73f, 0.0001f);
        AssertFloat(wolfReverse.Ai3).IsEqualApprox(1f, 0.0001f);

        // Tumbleweed wrong-way damping 0.92 then acceleration +0.05.
        var weedReverse = Step(BaseState(new Vector3(-4f, 0f, 0f)), Enemy.Ai026Kind.Tumbleweed,
            new Vector3(100f, 0f, 0f));
        AssertFloat(weedReverse.VelocityPx.X).IsEqualApprox(-3.63f, 0.0001f);

        // Within 100 px moving >3 px/tick toward player: Wolf hops 4 px/tick upward.
        var wolfJump = Step(BaseState(new Vector3(4f, 0f, 0f)), Enemy.Ai026Kind.Wolf,
            new Vector3(50f, 0f, 0f));
        AssertFloat(wolfJump.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);
        AssertFloat(wolfJump.VelocityPx.X).IsEqualApprox(4.07f, 0.0001f);

        // Tumbleweed also hops and plays its jump sound; rotation += velocity.X * 0.05.
        var weedJump = Step(BaseState(new Vector3(4f, 0f, 0f)), Enemy.Ai026Kind.Tumbleweed,
            new Vector3(50f, 0f, 0f));
        AssertFloat(weedJump.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);
        AssertBool(weedJump.JumpSound).IsTrue();
        AssertFloat(weedJump.Rotation).IsEqualApprox(0.2f, 0.0001f);

        // Unicorn has no 100 px close hop (only acceleration).
        var unicornNear = Step(BaseState(new Vector3(4f, 0f, 0f)), Enemy.Ai026Kind.Unicorn,
            new Vector3(50f, 0f, 0f));
        AssertFloat(unicornNear.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(unicornNear.VelocityPx.X).IsEqualApprox(4.07f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TumbleweedWindMaxSpeedDesertFlagStuckCounterAndObstacleHop()
    {
        // Sandstorm wind along facing direction (+X): max speed 4 + 1*1*3 = 7.
        var wind = BaseState(Vector3.Zero);
        for (int i = 0; i < 200; i++)
            wind = Step(wind, Enemy.Ai026Kind.Tumbleweed, new Vector3(100f, 0f, 0f),
                windTarget: 1f, desert: true);
        AssertFloat(wind.VelocityPx.X).IsEqualApprox(7f, 0.0001f);

        var calm = BaseState(Vector3.Zero);
        for (int i = 0; i < 200; i++)
            calm = Step(calm, Enemy.Ai026Kind.Tumbleweed, new Vector3(100f, 0f, 0f),
                windTarget: 0f, desert: true);
        AssertFloat(calm.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        var headwind = BaseState(Vector3.Zero);
        for (int i = 0; i < 200; i++)
            headwind = Step(headwind, Enemy.Ai026Kind.Tumbleweed, new Vector3(100f, 0f, 0f),
                windTarget: -1f, desert: true);
        AssertFloat(headwind.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // Outside Desert: ai[3] forced to 30 and despawn encouraged.
        var nonDesert = Step(BaseState(Vector3.Zero), Enemy.Ai026Kind.Tumbleweed,
            new Vector3(100f, 0f, 0f), desert: false);
        AssertFloat(nonDesert.Ai3).IsEqualApprox(30f, 0.0001f);
        AssertBool(nonDesert.DespawnEncouraged).IsTrue();

        // Stuck counter increments while stationary and resets above 30*10 (300).
        var stuck = BaseState(Vector3.Zero) with { Ai3 = 299f };
        stuck = Step(stuck, Enemy.Ai026Kind.Wolf, new Vector3(300f, 0f, 0f), moved: false);
        AssertFloat(stuck.Ai3).IsEqualApprox(300f, 0.0001f);
        stuck = Step(stuck, Enemy.Ai026Kind.Wolf, new Vector3(300f, 0f, 0f), moved: false);
        AssertFloat(stuck.Ai3).IsEqualApprox(0f, 0.0001f);

        // justHit clears ai[3].
        var hit = Step(BaseState(Vector3.Zero) with { Ai3 = 10f }, Enemy.Ai026Kind.Wolf,
            new Vector3(300f, 0f, 0f), justHit: true);
        AssertFloat(hit.Ai3).IsEqualApprox(0f, 0.0001f);

        // Obstacle height jump overwrites upward velocity when moving forward.
        var hop = Step(BaseState(new Vector3(4f, 0f, 0f)), Enemy.Ai026Kind.Wolf,
            new Vector3(300f, 0f, 0f), obstacleJump: 7.5f);
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(7.5f, 0.0001f);
    }
}
