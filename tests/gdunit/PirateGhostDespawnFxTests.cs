using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI122-PIRATEGHOST-DESPAWN: pure timing coverage for invalid-target
/// Pirate's Curse despawn transition (velocity *0.9, alpha +5 capped 255,
/// DespawnThisTick only once alpha reaches 255 on the 51st tick).
/// </summary>
[TestSuite]
public partial class PirateGhostDespawnFxTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void InvalidTargetFadeTicksAndDespawnTransitionMatchVanilla()
    {
        var state = new PirateEnemy.PirateGhostState
        {
            VelocityPx = new Vector3(1f, 0f, 0f),
            Alpha = 0f,
        };
        for (int tick = 1; tick <= 50; tick++)
        {
            state = PirateEnemy.StepPirateGhostState(state, Vector3.Zero, false);
            AssertBool(state.DespawnThisTick).IsFalse();
            AssertFloat(state.Alpha).IsEqual(tick * 5f);
            AssertFloat(state.VelocityPx.X).IsEqualApprox(
                System.MathF.Pow(0.9f, tick), 0.0001f);
            AssertFloat(state.VelocityPx.Y).IsEqual(0f);
            AssertFloat(state.VelocityPx.Z).IsEqual(0f);
        }
        state = PirateEnemy.StepPirateGhostState(state, Vector3.Zero, false);
        AssertFloat(state.Alpha).IsEqual(255f);
        AssertBool(state.DespawnThisTick).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(
            System.MathF.Pow(0.9f, 51), 0.0001f);

        // Alpha remains clamped at 255 and the flag fires again if stepped.
        state = PirateEnemy.StepPirateGhostState(state, Vector3.Zero, false);
        AssertFloat(state.Alpha).IsEqual(255f);
        AssertBool(state.DespawnThisTick).IsTrue();
    }
}
