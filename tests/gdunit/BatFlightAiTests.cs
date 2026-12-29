using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI014-BATS-SLIMER-BATCH: vanilla AI_014 Hellbat extra speed branch and
/// standard bat flight coefficients shared by the remaining bat/slimer enemies.
/// </summary>
[TestSuite]
public partial class BatFlightAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HellbatExtraBranchRunsAfterStandardAi014()
    {
        // Standard +0.1 and Hellbat extra +0.1 = +0.2 horizontal on first tick.
        var right = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(300f, 0f, 0f), wet: false, hellbat: true);
        AssertFloat(right.VelocityPxPerTick.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(right.VelocityPxPerTick.Y).IsEqual(0f);

        // Standard +0.04 and Hellbat extra +0.04 vertical = +0.08.
        var up = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(0f, 300f, 0f), wet: false, hellbat: true);
        AssertFloat(up.VelocityPxPerTick.Y).IsEqualApprox(0.08f, 0.0001f);

        // Counter-steer: standard 1 -> 0.95, then Hellbat 0.95 -> 0.88.
        var counter = Enemy.StepDemonState(
            new Enemy.DemonState { VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(-300f, 0f, 0f), wet: false, hellbat: true);
        AssertFloat(counter.VelocityPxPerTick.X).IsEqualApprox(0.88f, 0.0001f);

        // Non-Hellbat standard branch remains single 0.1 acceleration.
        var standard = Enemy.StepDemonState(new Enemy.DemonState(),
            new Vector3(300f, 0f, 0f), wet: false);
        AssertFloat(standard.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
    }
}
