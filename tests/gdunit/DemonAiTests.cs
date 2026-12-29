using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DEMON-AI014-SICKLE: pure AI_014 standard branch regressions for Demon (62)
/// and Voodoo Demon (66) plus Demon Sickle (Projectile 44) speed growth timing.
/// </summary>
[TestSuite]
public partial class DemonAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FlightSteeringVerticalAndWaterMatchVanilla()
    {
        var right = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(300f, 0f, 0f), wet: false);
        AssertFloat(right.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(right.VelocityPxPerTick.Y).IsEqual(0f);
        AssertFloat(right.VelocityPxPerTick.Z).IsEqual(0f);

        var leftCounter = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(-300f, 0f, 0f), wet: false);
        // Vanilla direction -1 branch: -0.1 then +0.05 while still moving right -> 0.95.
        AssertFloat(leftCounter.VelocityPxPerTick.X).IsEqualApprox(0.95f, 0.0001f);

        var up = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(0f, 300f, 0f), wet: false);
        AssertFloat(up.VelocityPxPerTick.Y).IsEqualApprox(0.04f, 0.0001f);

        var down = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(0f, -300f, 0f), wet: false);
        AssertFloat(down.VelocityPxPerTick.Y).IsEqualApprox(-0.04f, 0.0001f);

        var verticalClamp = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(0f, 1.48f, 0f) },
            new Vector3(0f, 300f, 0f), wet: false);
        AssertFloat(verticalClamp.VelocityPxPerTick.Y)
            .IsEqualApprox(Enemy.DemonVerticalMaxSpeed, 0.0001f);

        var horizontalClamp = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(3.95f, 0f, 0f) },
            new Vector3(300f, 0f, 0f), wet: false);
        AssertFloat(horizontalClamp.VelocityPxPerTick.X)
            .IsEqualApprox(Enemy.DemonHorizontalMaxSpeed, 0.0001f);

        var depth = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(0f, 0f, 300f), wet: false);
        AssertFloat(depth.VelocityPxPerTick.Z).IsEqualApprox(0.1f, 0.0001f);

        // Water: downward Godot velocity *0.95 then +0.5 lift.
        var wet = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(0f, -1f, 0f) },
            Vector3.Zero, wet: true);
        AssertFloat(wet.VelocityPxPerTick.Y).IsEqualApprox(-1f * 0.95f + 0.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TerrainBounceAndSickleSpeedGrowthMatchVanilla()
    {
        var bouncedX = Enemy.BounceDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(3f, 0f, 0f) },
            new Vector3(-1f, 0f, 0f));
        AssertFloat(bouncedX.VelocityPxPerTick.X).IsEqualApprox(-2f, 0.0001f);

        var bouncedY = Enemy.BounceDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(0f, -0.5f, 0f) },
            new Vector3(0f, 1f, 0f));
        AssertFloat(bouncedY.VelocityPxPerTick.Y).IsEqualApprox(1f, 0.0001f);

        var bouncedZ = Enemy.BounceDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(0f, 0f, 0.5f) },
            new Vector3(0f, 0f, -1f));
        AssertFloat(bouncedZ.VelocityPxPerTick.Z).IsEqualApprox(-2f, 0.0001f);

        // Projectile 44 per-tick *1.06 growth (frame dt 1/60 = one tick).
        var grown = BossHazardProjectile.ApplySpeedGrowthForFrame(
            new Vector3(1f, 0f, 0f), Enemy.DemonSickleSpeedGrowthPerTick, 1f / 60f);
        AssertFloat(grown.X).IsEqualApprox(1.06f, 0.0001f);
        var noGrowth = BossHazardProjectile.ApplySpeedGrowthForFrame(
            new Vector3(2f, 0f, 0f), 1f, 1f / 60f);
        AssertFloat(noGrowth.X).IsEqual(2f);
    }
}
