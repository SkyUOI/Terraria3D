using GdUnit4;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DANDELION-AI119-WIND-BLADE: pure vanilla AI_119 Dandelion downwind
/// detection, 40-tick shot, 80-tick reset and distance/wind boundary tests.
/// </summary>
[TestSuite]
public partial class DandelionAiTests
{
    private static Enemy.Ai119State Step(Enemy.Ai119State state, bool targetAvailable,
        float dxPx, float dyPx = 0f, float wind = 1f) =>
        Enemy.StepAi119State(state, targetAvailable, dxPx, dyPx, wind);

    [TestCase]
    [RequireGodotRuntime]
    public void DownwindTargetTriggersShotAt40ResetsAfter80AndRetriggers()
    {
        var state = default(Enemy.Ai119State);
        state = Step(state, true, 300f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.LocalAi1).IsEqual(0f);
        AssertBool(state.FireThisTick).IsFalse();

        for (int i = 0; i < 39; i++)
        {
            state = Step(state, true, 300f);
            AssertBool(state.FireThisTick).IsFalse();
        }
        AssertFloat(state.LocalAi1).IsEqual(39f);
        AssertFloat(state.Ai0).IsEqual(1f);

        state = Step(state, true, 300f);
        AssertFloat(state.LocalAi1).IsEqual(40f);
        AssertBool(state.FireThisTick).IsTrue();
        AssertFloat(state.Ai0).IsEqual(1f);

        for (int i = 0; i < 40; i++)
        {
            state = Step(state, true, 300f);
            AssertBool(state.FireThisTick).IsFalse();
        }
        AssertFloat(state.LocalAi1).IsEqual(80f);
        AssertFloat(state.Ai0).IsEqual(1f);

        state = Step(state, true, 300f);
        AssertFloat(state.LocalAi1).IsEqual(81f);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertBool(state.FireThisTick).IsFalse();

        state = Step(state, true, 300f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.LocalAi1).IsEqual(0f);
        AssertFloat(state.LocalAi0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DownwindRangeVerticalAndWindBoundaries()
    {
        // Left target with negative wind is downwind and triggers.
        var left = Step(default, true, -300f, 0f, -1f);
        AssertFloat(left.Ai0).IsEqual(1f);

        // Right target with negative wind is upwind.
        var upwind = Step(default, true, 300f, 0f, -1f);
        AssertFloat(upwind.Ai0).IsEqual(0f);

        // Strict < 600 px horizontal and < 100 px vertical boundaries.
        AssertFloat(Step(default, true, 600f, 0f, 1f).Ai0).IsEqual(0f);
        AssertFloat(Step(default, true, 599f, 0f, 1f).Ai0).IsEqual(1f);
        AssertFloat(Step(default, true, 300f, 100f, 1f).Ai0).IsEqual(0f);
        AssertFloat(Step(default, true, 300f, 99f, 1f).Ai0).IsEqual(1f);
        AssertFloat(Step(default, true, -300f, -99f, -1f).Ai0).IsEqual(1f);

        // Zero wind or zero horizontal offset never counts as downwind.
        AssertFloat(Step(default, true, 300f, 0f, 0f).Ai0).IsEqual(0f);
        AssertFloat(Step(default, true, 0f, 0f, 1f).Ai0).IsEqual(0f);
        AssertFloat(Step(default, false, 300f, 0f, 1f).Ai0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Beyond500PxFreezesCounterAndLostTargetClearsLatch()
    {
        var far = Step(default, true, 550f);
        AssertFloat(far.Ai0).IsEqual(1f);
        for (int i = 0; i < 60; i++)
            far = Step(far, true, 550f);
        AssertFloat(far.LocalAi0).IsEqual(0f);
        AssertFloat(far.LocalAi1).IsEqual(0f);
        AssertFloat(far.Ai0).IsEqual(1f);

        far = Step(far, true, 400f);
        AssertFloat(far.LocalAi0).IsEqual(1f);
        AssertFloat(far.LocalAi1).IsEqual(1f);

        var lost = Step(default, true, 300f);
        lost = Step(lost, true, 300f);
        AssertFloat(lost.LocalAi1).IsEqual(1f);
        lost = Step(lost, false, 0f, 0f, 1f);
        AssertFloat(lost.Ai0).IsEqual(0f);
        lost = Step(lost, true, 300f);
        AssertFloat(lost.Ai0).IsEqual(1f);
        AssertFloat(lost.LocalAi1).IsEqual(0f);
    }
}
