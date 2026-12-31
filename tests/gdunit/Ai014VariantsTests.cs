using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI014-FLYINGSNAKE-QUEENSLIME: pure AI_014 steering coverage for
/// NPC 226 Flying Snake and NPC 660 Queen Slime Purple minion against
/// NPC.cs 19458-19928.
/// </summary>
[TestSuite]
public partial class Ai014VariantsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FlyingSnakeSteeringCapsCounterAndNoLosVelocitySignsMatchVanilla()
    {
        // Accelerate from rest toward +X / +Y (Godot Y-up): 0.2 / 0.1 per tick,
        // capped at 4 / 2.5 px/tick.
        var snake = new Enemy.DemonState();
        for (int i = 0; i < 40; i++)
            snake = Enemy.StepDemonState(snake, new Vector3(100f, 100f, 0f),
                wet: false, flyingSnake: true);
        AssertFloat(snake.VelocityPxPerTick.X).IsEqualApprox(4f, 0.0001f);
        AssertFloat(snake.VelocityPxPerTick.Y).IsEqualApprox(2.5f, 0.0001f);
        AssertFloat(snake.VelocityPxPerTick.Z).IsEqualApprox(0f, 0.0001f);

        // Counter-steer 0.05 horizontal / 0.03 vertical when still moving away.
        var counter = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-3f, -2f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false, flyingSnake: true);
        AssertFloat(counter.VelocityPxPerTick.X).IsEqualApprox(-2.85f, 0.0001f);
        AssertFloat(counter.VelocityPxPerTick.Y).IsEqualApprox(-1.93f, 0.0001f);

        // Overshoot beyond the opposite cap gets the extra 0.1 / 0.05 correction.
        var fast = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-5f, -3f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false, flyingSnake: true);
        AssertFloat(fast.VelocityPxPerTick.X).IsEqualApprox(-4.7f, 0.0001f);
        AssertFloat(fast.VelocityPxPerTick.Y).IsEqualApprox(-2.85f, 0.0001f);

        // No line of sight: direction is taken from pre-steer velocity signs
        // (num230/num231) and keeps flying along the current velocity.
        var noLos = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-2f, 1f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false,
            canHit: false, flyingSnake: true);
        AssertFloat(noLos.VelocityPxPerTick.X).IsEqualApprox(-2.2f, 0.0001f);
        AssertFloat(noLos.VelocityPxPerTick.Y).IsEqualApprox(1.1f, 0.0001f);
        AssertFloat(noLos.VelocityPxPerTick.Z).IsEqualApprox(0f, 0.0001f);

        // With line of sight, horizontal counter-steer reverses toward the
        // target while vertical velocity already heads toward the target (+0.1).
        var los = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-2f, 1f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false,
            canHit: true, flyingSnake: true);
        AssertFloat(los.VelocityPxPerTick.X).IsEqualApprox(-1.85f, 0.0001f);
        AssertFloat(los.VelocityPxPerTick.Y).IsEqualApprox(1.1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void QueenSlimeMinionFastSteeringCapsAndCounterMatchVanilla()
    {
        // NPC 660 coefficients: accel 0.35 / 0.3, max 6 / 5, counter
        // 0.35*0.5=0.175 / 0.3*0.75=0.225, fast correction equal to accel.
        var queen = new Enemy.DemonState();
        queen = Enemy.StepDemonState(queen, new Vector3(100f, 100f, 0f),
            wet: false, queenSlimeMinion: true);
        AssertFloat(queen.VelocityPxPerTick.X).IsEqualApprox(0.35f, 0.0001f);
        AssertFloat(queen.VelocityPxPerTick.Y).IsEqualApprox(0.3f, 0.0001f);
        for (int i = 0; i < 40; i++)
            queen = Enemy.StepDemonState(queen, new Vector3(100f, 100f, 0f),
                wet: false, queenSlimeMinion: true);
        AssertFloat(queen.VelocityPxPerTick.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(queen.VelocityPxPerTick.Y).IsEqualApprox(5f, 0.0001f);

        var counter = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-2f, -2f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false, queenSlimeMinion: true);
        AssertFloat(counter.VelocityPxPerTick.X).IsEqualApprox(-1.825f, 0.0001f);
        AssertFloat(counter.VelocityPxPerTick.Y).IsEqualApprox(-1.925f, 0.0001f);

        var fast = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(-7f, -6f, 0f) },
            new Vector3(100f, 100f, 0f), wet: false, queenSlimeMinion: true);
        AssertFloat(fast.VelocityPxPerTick.X).IsEqualApprox(-6.3f, 0.0001f);
        AssertFloat(fast.VelocityPxPerTick.Y).IsEqualApprox(-5.4f, 0.0001f);

        // Z axis maps the horizontal steering constants too.
        var depth = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(0f, 0f, 100f), wet: false, queenSlimeMinion: true);
        AssertFloat(depth.VelocityPxPerTick.Z).IsEqualApprox(0.35f, 0.0001f);
    }
}
