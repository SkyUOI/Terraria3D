using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI095-STARDUST-CELL-SMALL: pure vanilla AI_095 Mini Star Cell tests
/// (0.95 over-speed damping, 0.99 global damping, scale growth 1..1.3,
/// rotation state and 300-tick transform-ready flag).
/// </summary>
[TestSuite]
public partial class Ai095StardustCellSmallTests
{
    private static LunarEnemy.Ai095State Step(LunarEnemy.Ai095State state) =>
        LunarEnemy.StepAi095State(state);

    [TestCase]
    [RequireGodotRuntime]
    public void OverSpeedDoubleDampAndScaleTickOne()
    {
        // Speed 5 > 4: *0.95 then *0.99 => 4.7025; scale 1 + 0.3/300.
        var state = new LunarEnemy.Ai095State
        {
            Ai0 = 0f,
            VelocityPx = new Vector3(5f, 0f, 0f),
            Scale = 1f,
        };
        state = Step(state);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(4.7025f, 0.0003f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Scale).IsEqualApprox(1.001f, 0.00005f);
        AssertFloat(state.Rotation).IsEqualApprox(0.47025f, 0.0002f);
        AssertBool(state.TransformReady).IsFalse();

        // Speed exactly 4 does not trigger the *0.95 step, only *0.99 => 3.96.
        var atLimit = new LunarEnemy.Ai095State
        {
            Ai0 = 0f,
            VelocityPx = new Vector3(4f, 0f, 0f),
            Scale = 1f,
        };
        atLimit = Step(atLimit);
        AssertFloat(atLimit.VelocityPx.X).IsEqualApprox(3.96f, 0.0003f);
        AssertFloat(atLimit.Rotation).IsEqualApprox(0.396f, 0.0003f);

        // 3D vector length controls over-speed damping (3-4-0 -> length 5).
        var vector5 = new LunarEnemy.Ai095State
        {
            Ai0 = 0f,
            VelocityPx = new Vector3(3f, 4f, 0f),
            Scale = 1f,
        };
        vector5 = Step(vector5);
        AssertFloat(vector5.VelocityPx.Length()).IsEqualApprox(4.7025f, 0.0004f);
        AssertFloat(vector5.VelocityPx.X).IsEqualApprox(3f * 0.95f * 0.99f, 0.0003f);
        AssertFloat(vector5.VelocityPx.Y).IsEqualApprox(4f * 0.95f * 0.99f, 0.0003f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ScaleGrowthRotationAndTransformAt300Ticks()
    {
        // 299 -> 300 reaches full scale 1.3 and transform flag, skips rotation update.
        var ready = new LunarEnemy.Ai095State
        {
            Ai0 = 299f,
            VelocityPx = new Vector3(2f, 0f, 0f),
            Scale = 1.299f,
            Rotation = 0.5f,
        };
        ready = Step(ready);
        AssertFloat(ready.Ai0).IsEqual(300f);
        AssertFloat(ready.Scale).IsEqualApprox(1.3f, 0.0001f);
        AssertBool(ready.TransformReady).IsTrue();
        AssertFloat(ready.Rotation).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(ready.VelocityPx.X).IsEqualApprox(2f * 0.99f, 0.0003f);

        // 298 -> 299 remains active with scale 1 + 0.3 * 299/300 and rotation.
        var active = new LunarEnemy.Ai095State
        {
            Ai0 = 298f,
            VelocityPx = new Vector3(2f, 0f, 0f),
            Scale = 1f,
        };
        active = Step(active);
        AssertFloat(active.Ai0).IsEqual(299f);
        AssertFloat(active.Scale).IsEqualApprox(1f + 0.3f * 299f / 300f, 0.0001f);
        AssertBool(active.TransformReady).IsFalse();
        AssertFloat(active.VelocityPx.X).IsEqualApprox(1.98f, 0.0003f);
        AssertFloat(active.Rotation).IsEqualApprox(0.198f, 0.0003f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ManyTicksDecayMonotonicallyAndHalfwayScale()
    {
        var state = new LunarEnemy.Ai095State
        {
            Ai0 = 0f,
            VelocityPx = new Vector3(10f, 0f, 0f),
            Scale = 1f,
        };
        float previousSpeed = state.VelocityPx.Length();
        for (int i = 0; i < 150; i++)
        {
            state = Step(state);
            float speed = state.VelocityPx.Length();
            AssertFloat(speed).IsLess(previousSpeed);
            previousSpeed = speed;
        }
        AssertFloat(state.Ai0).IsEqual(150f);
        AssertFloat(state.Scale).IsEqualApprox(1.15f, 0.0001f);
        AssertBool(state.TransformReady).IsFalse();
        // After speed fell below 4 only the 0.99 per-tick damping remains.
        float before = state.VelocityPx.Length();
        state = Step(state);
        AssertFloat(state.VelocityPx.Length()).IsEqualApprox(before * 0.99f, 0.0002f);
        AssertFloat(state.Ai0).IsEqual(151f);
    }
}
