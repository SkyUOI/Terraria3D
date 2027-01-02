using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DUNGEON-SPIRIT-AI056-HOMING: pure vanilla AI_056 Dungeon Spirit homing.
/// </summary>
[TestSuite]
public partial class DungeonSpiritAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SmoothVelocityAndRotationMatchAi056()
    {
        var state = new Enemy.DungeonSpiritState();
        state = Enemy.StepDungeonSpiritState(state, new Vector3(300f, 400f, 0f));
        // desired = (7.2, 9.6); velocity = desired / 101 on first tick.
        AssertFloat(state.VelocityPx.X).IsEqualApprox(7.2f / 101f, 0.00001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(9.6f / 101f, 0.00001f);
        AssertFloat(state.RotationRadians).IsEqualApprox(
            Mathf.Atan2(-400f, 300f) - Mathf.Pi / 2f, 0.0001f);

        // Direction reversal smoothing: (-12,0,0) toward (0,300,0) -> (-1200/101, 12/101, 0).
        var turn = new Enemy.DungeonSpiritState { VelocityPx = new Vector3(-12f, 0f, 0f) };
        turn = Enemy.StepDungeonSpiritState(turn, new Vector3(0f, 300f, 0f));
        AssertFloat(turn.VelocityPx.X).IsEqualApprox(-1200f / 101f, 0.0001f);
        AssertFloat(turn.VelocityPx.Y).IsEqualApprox(12f / 101f, 0.0001f);

        var zAim = new Enemy.DungeonSpiritState();
        zAim = Enemy.StepDungeonSpiritState(zAim, new Vector3(0f, 0f, 500f));
        AssertFloat(zAim.VelocityPx.Z).IsEqualApprox(12f / 101f, 0.00001f);

        var zero = new Enemy.DungeonSpiritState { VelocityPx = new Vector3(3f, 0f, 0f) };
        zero = Enemy.StepDungeonSpiritState(zero, Vector3.Zero);
        AssertFloat(zero.VelocityPx.X).IsEqualApprox(300f / 101f, 0.0001f);
        AssertFloat(zero.VelocityPx.Y).IsEqual(0f);

        // Vanilla AI_056 dust constants (NPC.cs 27593-27597): id 180,
        // scale 1.3, noGravity with velocity damped to 0.1.
        AssertInt(Enemy.DungeonSpiritDustId).IsEqual(180);
        AssertFloat(Enemy.DungeonSpiritDustScale).IsEqual(1.3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VelocityConvergesToTwelvePixelsPerTick()
    {
        var state = new Enemy.DungeonSpiritState();
        var target = new Vector3(100f, 0f, 0f);
        for (int i = 0; i < 100; i++)
            state = Enemy.StepDungeonSpiritState(state, target);
        AssertFloat(state.VelocityPx.X).IsBetween(4f, 12f);
        AssertFloat(state.VelocityPx.X).IsLess(12f);
        for (int i = 0; i < 900; i++)
            state = Enemy.StepDungeonSpiritState(state, target);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(12f, 0.001f);
        AssertFloat(state.VelocityPx.Length()).IsLessEqual(12.001f);
    }
}
