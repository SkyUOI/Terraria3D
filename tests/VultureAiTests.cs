using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-VULTURE-AI017-FLIGHT: pure AI_017 regressions for grounded takeoff,
/// airborne horizontal/vertical acceleration, clamping, water lift and bounce.
/// Godot Y-up coordinates are used; Terraria Y-down values are inverted at this boundary.
/// </summary>
[TestSuite]
public partial class VultureAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GroundedTakeoffAndGravityMatchVanilla()
    {
        var takeoff = Enemy.StepVultureState(new Enemy.VultureState(),
            new Vector3(300f, 0f, 0f), playerInTriggerBox: true, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertBool(takeoff.Airborne).IsTrue();
        AssertFloat(takeoff.VelocityPxPerTick.Y).IsEqualApprox(Enemy.VultureTakeoffSpeed, 0.0001f);

        var damaged = Enemy.StepVultureState(new Enemy.VultureState(),
            new Vector3(600f, 0f, 0f), playerInTriggerBox: false, damaged: true, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertBool(damaged.Airborne).IsTrue();
        AssertFloat(damaged.VelocityPxPerTick.Y).IsEqualApprox(6f, 0.0001f);

        var idle = Enemy.StepVultureState(new Enemy.VultureState(),
            new Vector3(600f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertBool(idle.Airborne).IsFalse();
        AssertFloat(idle.VelocityPxPerTick.Y)
            .IsEqualApprox(-Enemy.VultureDefaultGravityPxPerTickSq, 0.0001f);

        // Vanilla launch condition: nonzero vertical velocity takes off without the -6 kick.
        var launched = Enemy.StepVultureState(
            new Enemy.VultureState { VelocityPxPerTick = new Vector3(0f, -0.4f, 0f) },
            new Vector3(600f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertBool(launched.Airborne).IsTrue();
        AssertFloat(launched.VelocityPxPerTick.Y).IsEqualApprox(-0.4f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FlightAccelerationHoverWaterAndBounceMatchVanilla()
    {
        var right = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true },
            new Vector3(300f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(right.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        // Far target (>50 px) hovers 100 px above player top (+21 px head half-height): climbs.
        AssertFloat(right.VelocityPxPerTick.Y).IsEqualApprox(0.05f, 0.0001f);

        var left = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(-300f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(left.VelocityPxPerTick.X).IsEqualApprox(1f - 0.1f - 0.05f, 0.0001f);

        var depth = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true },
            new Vector3(0f, 0f, 300f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(depth.VelocityPxPerTick.Z).IsEqualApprox(0.1f, 0.0001f);

        // Close target: hover point is player top (+21 px), not +100 far offset.
        var close = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true },
            new Vector3(0f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(close.VelocityPxPerTick.Y).IsEqualApprox(0.05f, 0.0001f);

        // Target below: vulture dives (negative Godot Y velocity).
        var dive = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true },
            new Vector3(0f, -200f, 0f), playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(dive.VelocityPxPerTick.Y).IsEqualApprox(-0.05f, 0.0001f);

        // Horizontal speed clamps at 3 px/tick and vertical at 3 px/tick.
        var fast = new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(2.95f, 2.96f, 0f) };
        fast = Enemy.StepVultureState(fast, new Vector3(300f, 0f, 0f),
            playerInTriggerBox: false, damaged: false, wet: false,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(fast.VelocityPxPerTick.X).IsEqualApprox(Enemy.VultureMaxHorizontalSpeed, 0.0001f);
        AssertFloat(fast.VelocityPxPerTick.Y).IsEqualApprox(Enemy.VultureMaxVerticalSpeed, 0.0001f);

        // Water: vertical damping *0.95 then +0.5 upward lift.
        var wet = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(0f, -1f, 0f) },
            new Vector3(0f, 0f, 0f), playerInTriggerBox: false, damaged: false, wet: true,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        // Flight first: -1 + 0.05 + 0.01 = -0.94; water: -0.94 * 0.95 + 0.5 = -0.393.
        AssertFloat(wet.VelocityPxPerTick.Y).IsEqualApprox(-0.393f, 0.001f);

        // Bounce: -0.5 multiplier with vanilla minimum 2 (horizontal) / 1 (vertical) speeds.
        var bouncedX = Enemy.BounceVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(3f, 0f, 0f) },
            new Vector3(-1f, 0f, 0f));
        AssertFloat(bouncedX.VelocityPxPerTick.X).IsEqualApprox(-2f, 0.0001f);

        var bouncedY = Enemy.BounceVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(0f, -0.5f, 0f) },
            new Vector3(0f, 1f, 0f));
        AssertFloat(bouncedY.VelocityPxPerTick.Y).IsEqualApprox(1f, 0.0001f);

        var bouncedYStrong = Enemy.BounceVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(0f, -3f, 0f) },
            new Vector3(0f, 1f, 0f));
        AssertFloat(bouncedYStrong.VelocityPxPerTick.Y).IsEqualApprox(1.5f, 0.0001f);
    }
}
