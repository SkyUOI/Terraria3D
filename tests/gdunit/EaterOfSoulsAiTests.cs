using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-EATER-SOULS-CRIMERA-AI005: pure vanilla AI_005 formulas for Eater of Souls
/// (NPC 6) and Crimera (NPC 173).
/// </summary>
[TestSuite]
public partial class EaterOfSoulsAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void WobbleRangeCloseBoostAndPhaseWrap()
    {
        var state = new Enemy.EaterOfSoulsState();
        state = Enemy.StepEaterOfSoulsState(state, Vector3.Zero, new Vector3(400f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        AssertFloat(state.Phase).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.02f, 0.0001f);
        // Phase > 0: Y -= 0.023, then steering toward 0 by 0.02 -> -0.003.
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.003f, 0.0001f);
        // Sideways wobble (phase in [-100,100]) is -0.023 then steering -> -0.003.
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(-0.003f, 0.0001f);

        var close = new Enemy.EaterOfSoulsState();
        close = Enemy.StepEaterOfSoulsState(close, Vector3.Zero, new Vector3(80f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        AssertFloat(close.Phase).IsEqual(0f); // <= 100 px: no wobble phase advance
        AssertFloat(close.VelocityPx.X).IsEqualApprox(0.048f, 0.0001f); // 0.028 boost + 0.02 accel
        AssertFloat(close.VelocityPx.Y).IsEqual(0f);
        AssertFloat(close.VelocityPx.Z).IsEqual(0f);

        var flip = new Enemy.EaterOfSoulsState { Phase = 200f };
        flip = Enemy.StepEaterOfSoulsState(flip, Vector3.Zero, new Vector3(400f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        AssertFloat(flip.Phase).IsEqual(-200f);
        // Phase 201 (>0): Y -0.023 -> steering -0.003; phase >100: sideways +0.023 -> +0.003.
        AssertFloat(flip.VelocityPx.Y).IsEqualApprox(-0.003f, 0.0001f);
        AssertFloat(flip.VelocityPx.Z).IsEqualApprox(0.003f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpeedCapGridRoundingAndWetLift()
    {
        var fast = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(10f, 0f, 0f) };
        for (int i = 0; i < 340; i++)
        {
            fast = Enemy.StepEaterOfSoulsState(fast, Vector3.Zero, new Vector3(4000f, 0f, 0f),
                Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        }
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(4f, 0.02f);
        AssertFloat(fast.VelocityPx.Length()).IsLessEqual(4.2f);

        var wet = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(0f, -2f, 0f) };
        wet = Enemy.StepEaterOfSoulsState(wet, Vector3.Zero, new Vector3(400f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: true);
        // -2.023 after wobble, steering to -2.003, then wet damp *0.95 + 0.3 = -1.603.
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-1.603f, 0.01f);

        // 8px grid snapping: target at 4px snaps to 0 -> distance 0 -> desired keeps velocity.
        var snapped = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(1f, 0f, 0f) };
        snapped = Enemy.StepEaterOfSoulsState(snapped, Vector3.Zero, new Vector3(4f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        AssertFloat(snapped.Phase).IsEqual(0f);
        AssertFloat(snapped.VelocityPx.X).IsEqualApprox(0.987f, 0.001f); // 0.007 boost then exact steering subtracts 0.02
    }
}
