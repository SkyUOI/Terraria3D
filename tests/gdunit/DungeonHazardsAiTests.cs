using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI020-021-SPIKEBALL-BLAZINGWHEEL: pure vanilla Spike Ball AI_020 and
/// Blazing Wheel AI_021 state tests.
/// </summary>
[TestSuite]
public partial class DungeonHazardsAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpikeBallInitVerticalPhaseLaunchAndBoundedLoop()
    {
        // AI_020 first tick position.Y += height/2+8 = 34/2+8 = 25 px
        // screen-down; screen-down maps to Godot -Y.
        AssertFloat(Enemy.SpikeBallInitSpawnDownPx).IsEqual(25f);
        AssertFloat(Enemy.SpikeBallInitSpawnDownWorld).IsEqualApprox(25f / 32f, 0.0001f);
        var spawnOrigin = new Vector3(4f, 6f, 2f);
        var spawnOffset = Enemy.ApplySpikeBallInitialSpawnOffset(spawnOrigin);
        AssertFloat(spawnOffset.X).IsEqual(4f);
        AssertFloat(spawnOffset.Y).IsEqualApprox(6f - 25f / 32f, 0.0001f);
        AssertFloat(spawnOffset.Z).IsEqual(2f);

        var init = Enemy.InitializeSpikeBallState(1f, 1f);
        // Target on +X -> initial direction is opposite (-1), directionY=1 (down in Terraria).
        AssertFloat(init.Direction).IsEqual(-1f);
        AssertFloat(init.DirectionY).IsEqual(1f);
        AssertFloat(init.Ai0).IsEqual(1f);
        AssertFloat(init.Ai3).IsEqual(1f);
        AssertFloat(init.VelocityPx.Y).IsEqualApprox(-6f, 0.0001f);

        var leftTarget = Enemy.InitializeSpikeBallState(-1f, 2f);
        AssertFloat(leftTarget.Direction).IsEqual(1f);
        AssertFloat(leftTarget.Ai3).IsEqual(2f);
        AssertFloat(leftTarget.VelocityPx.Y).IsEqualApprox(-12f, 0.0001f);

        // Step vertical phase until the horizontal launch tick.
        var state = Enemy.InitializeSpikeBallState(1f, 1f);
        int launchSteps = 0;
        for (int i = 0; i < 40 && state.Ai0 != -1f; i++)
        {
            state = Enemy.StepSpikeBallState(state);
            launchSteps++;
            if (state.Ai0 != -1f)
            {
                AssertFloat(state.VelocityPx.X).IsEqual(0f);
                AssertFloat(state.VelocityPx.Y).IsEqualApprox(-6f, 0.0001f);
            }
        }
        int expectedLaunchTick = (int)((6f * 1f) / (0.2f * 1f) / 2f);
        AssertInt(launchSteps).IsEqual(expectedLaunchTick);
        AssertFloat(state.Ai0).IsEqual(-1f);
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqual(-6f);
        AssertFloat(state.DirectionY).IsEqual(-1f);

        // Post-launch loop: direction flip and acceleration is bounded by +/-6*scale.
        state = new Enemy.SpikeBallState
        {
            Ai0 = -1f,
            Ai3 = 2f,
            Direction = 1f,
            DirectionY = -1f,
            VelocityPx = new Vector3(12f, 0f, 0f),
        };
        state = Enemy.StepSpikeBallState(state);
        AssertFloat(state.Direction).IsEqual(-1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(11.6f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.4f, 0.0001f);
        for (int i = 0; i < 500; i++)
        {
            state = Enemy.StepSpikeBallState(state);
            AssertFloat(Mathf.Abs(state.VelocityPx.X)).IsLessEqual(12.41f);
            AssertFloat(Mathf.Abs(state.VelocityPx.Y)).IsLessEqual(12.41f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BlazingWheelInitRotationCollisionLatchAndVelocity()
    {
        // AI_021 lighting color (0.9, 0.3+num308, 0.2) approximated static.
        AssertFloat(Enemy.BlazingWheelLightR).IsEqual(0.9f);
        AssertFloat(Enemy.BlazingWheelLightG).IsEqual(0.55f);
        AssertFloat(Enemy.BlazingWheelLightB).IsEqual(0.2f);
        var state = Enemy.StepBlazingWheelState(default, 1f, collideX: false, collideY: false);
        AssertFloat(state.Direction).IsEqual(1f);
        AssertFloat(state.DirectionY).IsEqual(1f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.13f, 0.0001f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-6f, 0.0001f);

        // ai1=0 collideX flips DirectionY and switches rotation phase to ai1=1.
        state = Enemy.StepBlazingWheelState(state, 1f, collideX: true, collideY: false);
        AssertFloat(state.DirectionY).IsEqual(-1f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.26f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(6f, 0.0001f);

        // ai1=1 collideX sets latch ai0=2; rotation sign flips with directionY.
        state = Enemy.StepBlazingWheelState(state, 1f, collideX: true, collideY: false);
        AssertFloat(state.Ai0).IsEqual(2f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.39f, 0.0001f);

        // Latch releases once collideX clears: DirectionY flips back and ai1=0.
        state = Enemy.StepBlazingWheelState(state, 1f, collideX: false, collideY: false);
        AssertFloat(state.DirectionY).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.52f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-6f, 0.0001f);

        // collideY in ai1=0 latches; next non-colliding tick flips Direction.
        var yBounce = Enemy.StepBlazingWheelState(default, 1f, collideX: false, collideY: true);
        AssertFloat(yBounce.Ai0).IsEqual(2f);
        AssertFloat(yBounce.Direction).IsEqual(1f);
        yBounce = Enemy.StepBlazingWheelState(yBounce, 1f, collideX: false, collideY: false);
        AssertFloat(yBounce.Direction).IsEqual(-1f);
        AssertFloat(yBounce.Ai1).IsEqual(1f);
        AssertFloat(yBounce.Ai0).IsEqual(1f);
        AssertFloat(yBounce.VelocityPx.X).IsEqualApprox(-6f, 0.0001f);
    }
}
