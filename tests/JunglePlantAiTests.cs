using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-MANEATER-SNATCHER-AI013-PLANT: pure AI_013 state tests for vanilla anchored
/// plant reach clamping, 0.035 px/tick spring acceleration, 1.5x counter-steer,
/// per-axis speed clamp, and ai[2] 300/450 range extension cycle.
/// </summary>
[TestSuite]
public partial class JunglePlantAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void PlantRangeClampAndSpringAccelerationMatchVanilla()
    {
        // Man Eater 250 px reach: far target is clamped to 250, first tick accel 0.035.
        var first = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            Vector3.Zero, new Vector3(400f, 0f, 0f), Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(first.Phase).IsEqual(1f);
        AssertFloat(first.VelocityPxPerTick.X).IsEqualApprox(0.035f, 0.0001f);
        AssertFloat(first.VelocityPxPerTick.Y).IsEqual(0f);
        AssertFloat(first.VelocityPxPerTick.Z).IsEqual(0f);

        // At 300 px from anchor with 250 reach, the spring pulls back (-0.035).
        var pull = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            new Vector3(300f, 0f, 0f), new Vector3(400f, 0f, 0f),
            Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(pull.VelocityPxPerTick.X).IsEqualApprox(-0.035f, 0.0001f);

        // ai[2] > 300 extends reach by 30% (250 -> 325), so 300 px is now inside reach.
        var extended = Enemy.StepJunglePlantState(new Enemy.JunglePlantState { Phase = 300f },
            new Vector3(300f, 0f, 0f), new Vector3(400f, 0f, 0f),
            Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(extended.Phase).IsEqual(301f);
        AssertFloat(extended.VelocityPxPerTick.X).IsEqualApprox(0.035f, 0.0001f);

        // ai[2] > 450 resets to 0 on that same tick while still using the extended range.
        var reset = Enemy.StepJunglePlantState(new Enemy.JunglePlantState { Phase = 450f },
            new Vector3(300f, 0f, 0f), new Vector3(400f, 0f, 0f),
            Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(reset.Phase).IsEqual(0f);
        AssertFloat(reset.VelocityPxPerTick.X).IsEqualApprox(0.035f, 0.0001f);

        // Counter-steering correction: moving +1 while target is to the left subtracts
        // 0.035 then an extra 0.0525 because velocity remains positive and offset < 0.
        var counter = Enemy.StepJunglePlantState(
            new Enemy.JunglePlantState { VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(300f, 0f, 0f), new Vector3(-100f, 0f, 0f),
            Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(counter.VelocityPxPerTick.X).IsEqualApprox(1f - 0.035f - 0.0525f, 0.0001f);

        // Snatcher reach 150 / speed clamp 2 and 3D depth axis acceleration.
        var snatcher = new Enemy.JunglePlantState();
        for (int i = 0; i < 100; i++)
            snatcher = Enemy.StepJunglePlantState(snatcher, Vector3.Zero, new Vector3(0f, 0f, 400f),
                Enemy.SnatcherRangePx, Enemy.SnatcherMaxSpeed);
        AssertFloat(snatcher.VelocityPxPerTick.Z).IsEqualApprox(Enemy.SnatcherMaxSpeed, 0.0001f);
        AssertFloat(snatcher.Phase).IsEqual(100f);
        // 150 px reach in +Z: at current Z=200 the spring pulls back (-0.035).
        var snatcherPull = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            new Vector3(0f, 0f, 200f), new Vector3(0f, 0f, 400f),
            Enemy.SnatcherRangePx, Enemy.SnatcherMaxSpeed);
        AssertFloat(snatcherPull.VelocityPxPerTick.Z).IsEqualApprox(-0.035f, 0.0001f);

        // Frame 451 crosses the reset boundary exactly once.
        var cycle = new Enemy.JunglePlantState();
        for (int i = 0; i < 450; i++)
            cycle = Enemy.StepJunglePlantState(cycle, Vector3.Zero, Vector3.Zero,
                Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(cycle.Phase).IsEqual(450f);
        cycle = Enemy.StepJunglePlantState(cycle, Vector3.Zero, Vector3.Zero,
            Enemy.ManEaterBaseRangePx, Enemy.ManEaterMaxSpeed);
        AssertFloat(cycle.Phase).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClingerAndAngryTrapperParametersMatchVanilla()
    {
        // Clinger: 175 px reach, 2 px/tick max speed, 0.035 accel.
        var clinger = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            Vector3.Zero, new Vector3(400f, 0f, 0f), Enemy.ClingerRangePx, Enemy.ClingerMaxSpeed);
        AssertFloat(clinger.VelocityPxPerTick.X).IsEqualApprox(0.035f, 0.0001f);
        var clingerPull = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            new Vector3(180f, 0f, 0f), new Vector3(400f, 0f, 0f),
            Enemy.ClingerRangePx, Enemy.ClingerMaxSpeed);
        AssertFloat(clingerPull.VelocityPxPerTick.X).IsEqualApprox(-0.035f, 0.0001f);
        var clingerClamp = new Enemy.JunglePlantState();
        for (int i = 0; i < 100; i++)
            clingerClamp = Enemy.StepJunglePlantState(clingerClamp, Vector3.Zero,
                new Vector3(400f, 0f, 0f), Enemy.ClingerRangePx, Enemy.ClingerMaxSpeed);
        AssertFloat(clingerClamp.VelocityPxPerTick.X).IsEqualApprox(2f, 0.0001f);

        // Angry Trapper: 500 px reach, 0.05 accel, 4 px/tick max speed.
        var trapper = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            Vector3.Zero, new Vector3(700f, 0f, 0f), Enemy.AngryTrapperRangePx,
            Enemy.AngryTrapperMaxSpeed, Enemy.AngryTrapperAccelPxPerTick);
        AssertFloat(trapper.VelocityPxPerTick.X).IsEqualApprox(0.05f, 0.0001f);
        var trapperPull = Enemy.StepJunglePlantState(new Enemy.JunglePlantState(),
            new Vector3(501f, 0f, 0f), new Vector3(700f, 0f, 0f),
            Enemy.AngryTrapperRangePx, Enemy.AngryTrapperMaxSpeed, Enemy.AngryTrapperAccelPxPerTick);
        AssertFloat(trapperPull.VelocityPxPerTick.X).IsEqualApprox(-0.05f, 0.0001f);
        var trapperClamp = new Enemy.JunglePlantState();
        for (int i = 0; i < 100; i++)
            trapperClamp = Enemy.StepJunglePlantState(trapperClamp, Vector3.Zero,
                new Vector3(700f, 0f, 0f), Enemy.AngryTrapperRangePx,
                Enemy.AngryTrapperMaxSpeed, Enemy.AngryTrapperAccelPxPerTick);
        AssertFloat(trapperClamp.VelocityPxPerTick.X).IsEqualApprox(4f, 0.0001f);
    }
}
