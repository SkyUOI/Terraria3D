using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-FUNGAL-AI050-AND-FUNGIBULB: pure AI_050 regressions for Fungi Spore (261)
/// and Spore (265) gravity, vertical damping/cap, horizontal steering and speed cap.
/// Godot Y-up coordinates are used; Terraria Y-down values are inverted here.
/// </summary>
[TestSuite]
public partial class FungalSporeAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GravityCapDampingAndExpertSteeringMatchVanilla()
    {
        // Normal steering right: gravity -0.02 and +0.1 horizontal accel.
        var right = Enemy.StepFungalSporeState(new Enemy.FungalSporeState(),
            new Vector3(200f, 0f, 0f), expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(right.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(right.VelocityPxPerTick.Y).IsEqualApprox(-0.02f, 0.0001f);

        // Terralia Y-down velocity.Y > 1 cap is Godot Y < -1 cap.
        var cappedDown = Enemy.StepFungalSporeState(
            new Enemy.FungalSporeState { VelocityPxPerTick = new Vector3(0f, -2f, 0f) },
            Vector3.Zero, expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(cappedDown.VelocityPxPerTick.Y).IsEqualApprox(-1f, 0.0001f);

        // Moving up (Godot +Y) while the player is >100 px below damps upward speed *0.95.
        var dampedUp = Enemy.StepFungalSporeState(
            new Enemy.FungalSporeState { VelocityPxPerTick = new Vector3(0f, 1f, 0f) },
            new Vector3(0f, -150f, 0f), expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(dampedUp.VelocityPxPerTick.Y).IsEqualApprox(0.98f * 0.95f, 0.0001f);

        // Counter-steer damping 0.98 then -0.1 accel.
        var steerBack = Enemy.StepFungalSporeState(
            new Enemy.FungalSporeState { VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(-200f, 0f, 0f), expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(steerBack.VelocityPxPerTick.X).IsEqualApprox(0.98f - 0.1f, 0.0001f);

        // Expert/Master applies a second 0.98 damping and second 0.1 acceleration.
        var expertBack = Enemy.StepFungalSporeState(
            new Enemy.FungalSporeState { VelocityPxPerTick = new Vector3(1f, 0f, 0f) },
            new Vector3(-200f, 0f, 0f), expert: true, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(expertBack.VelocityPxPerTick.X)
            .IsEqualApprox(((1f * 0.98f) * 0.98f) - 0.1f - 0.1f, 0.0001f);

        // >5 px/tick speed is damped by 0.97 each tick.
        var overSpeed = Enemy.StepFungalSporeState(
            new Enemy.FungalSporeState { VelocityPxPerTick = new Vector3(6f, 0f, 0f) },
            Vector3.Zero, expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(overSpeed.VelocityPxPerTick.X).IsEqualApprox(6f * 0.97f, 0.0001f);

        // Steering threshold differs for NPC 261 (16 px) and NPC 265 (19 px).
        var atThreshold = Enemy.StepFungalSporeState(new Enemy.FungalSporeState(),
            new Vector3(17f, 0f, 0f), expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(atThreshold.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        var belowSporeThreshold = Enemy.StepFungalSporeState(new Enemy.FungalSporeState(),
            new Vector3(17f, 0f, 0f), expert: false, Enemy.SporeTileHalfWidthPx);
        AssertFloat(belowSporeThreshold.VelocityPxPerTick.X).IsEqual(0f);

        // 3D Z axis uses the same AI_050 steering.
        var depth = Enemy.StepFungalSporeState(new Enemy.FungalSporeState(),
            new Vector3(0f, 0f, 200f), expert: false, Enemy.FungiSporeTileHalfWidthPx);
        AssertFloat(depth.VelocityPxPerTick.Z).IsEqualApprox(0.1f, 0.0001f);
    }
}
