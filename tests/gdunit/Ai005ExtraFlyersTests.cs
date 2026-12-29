using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-EXTRA-FLYERS: pure vanilla AI_005 variants for Moth (205), Meteor
/// Head (23) and Servant of Cthulhu (5).
/// </summary>
[TestSuite]
public partial class Ai005ExtraFlyersTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpecsMothWobbleNoCloseBoostAndWetLift()
    {
        var moth = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Moth);
        AssertFloat(moth.MaxSpeedPx).IsEqual(3.25f);
        AssertFloat(moth.AccelPx).IsEqual(0.018f);
        AssertBool(moth.Wobble).IsTrue();
        AssertBool(moth.CloseBoost).IsFalse();
        AssertBool(moth.Flag5ExtraAccel).IsTrue();
        AssertFloat(moth.WetLiftPx).IsEqual(0.5f);
        AssertFloat(moth.WetMaxRisePx).IsEqual(4f);
        AssertBool(moth.DayAscent).IsFalse();

        var meteor = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.MeteorHead);
        AssertFloat(meteor.MaxSpeedPx).IsEqual(1f);
        AssertFloat(meteor.AccelPx).IsEqual(0.03f);
        AssertBool(meteor.Wobble).IsFalse();
        AssertBool(meteor.CloseBoost).IsFalse();
        AssertBool(meteor.Flag5ExtraAccel).IsTrue();
        AssertFloat(meteor.WetLiftPx).IsEqual(0f);

        var servant = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.ServantOfCthulhu);
        AssertFloat(servant.MaxSpeedPx).IsEqual(6f);
        AssertFloat(servant.AccelPx).IsEqual(0.05f);
        AssertBool(servant.Wobble).IsFalse();
        AssertBool(servant.Flag5ExtraAccel).IsTrue();
        AssertBool(servant.DayAscent).IsTrue();

        // Moth at 80 px: no wobble, no close boost (unlike Eater/Crimera).
        var close = new Enemy.EaterOfSoulsState();
        close = Enemy.StepEaterOfSoulsSpecState(close, Vector3.Zero, new Vector3(80f, 0f, 0f),
            moth, moth.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(close.Phase).IsEqual(0f);
        AssertFloat(close.VelocityPx.X).IsEqualApprox(0.018f, 0.0001f);
        AssertFloat(close.VelocityPx.Y).IsEqual(0f);
        AssertFloat(close.VelocityPx.Z).IsEqual(0f);

        // Moth at 200 px: wobble active: Y -0.023 -> steer -0.005; Z -0.023 -> -0.005.
        var wobble = new Enemy.EaterOfSoulsState();
        wobble = Enemy.StepEaterOfSoulsSpecState(wobble, Vector3.Zero, new Vector3(200f, 0f, 0f),
            moth, moth.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(wobble.Phase).IsEqual(1f);
        AssertFloat(wobble.VelocityPx.X).IsEqualApprox(0.018f, 0.0001f);
        AssertFloat(wobble.VelocityPx.Y).IsEqualApprox(-0.005f, 0.0001f);
        AssertFloat(wobble.VelocityPx.Z).IsEqualApprox(-0.005f, 0.0001f);

        // Moth wet lift 0.5 cap 4: -1 -> steer -0.982 -> damp 0.95 + 0.5 = -0.4329.
        var wet = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(0f, -1f, 0f) };
        wet = Enemy.StepEaterOfSoulsSpecState(wet, Vector3.Zero, new Vector3(50f, 0f, 0f),
            moth, moth.AccelPx, wet: true, targetDead: false, dayTime: false);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-0.4329f, 0.001f);

        // Meteor Head: max 1, accel .03, no wobble, wet does nothing.
        var meteorState = new Enemy.EaterOfSoulsState();
        meteorState = Enemy.StepEaterOfSoulsSpecState(meteorState, Vector3.Zero,
            new Vector3(100f, 0f, 0f), meteor, meteor.AccelPx, wet: true, targetDead: false,
            dayTime: true);
        AssertFloat(meteorState.Phase).IsEqual(0f);
        AssertFloat(meteorState.VelocityPx.X).IsEqualApprox(0.03f, 0.0001f);
        AssertFloat(meteorState.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ServantFlag5DoubleAccelAndDaytimeAscent()
    {
        var servant = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.ServantOfCthulhu);
        var state = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(-1f, 0f, 0f) };
        state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
            servant, servant.AccelPx, wet: false, targetDead: false, dayTime: true);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.9f, 0.0001f); // two +0.05 steps
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.1f, 0.0001f);  // day ascent 2*accel up

        state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
            servant, servant.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.05f, 0.0001f); // steering back toward 0 at 0.05, no ascent at night

        // Converges to 6 px/tick toward target.
        for (int i = 0; i < 200; i++)
        {
            state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
                servant, servant.AccelPx, wet: false, targetDead: false, dayTime: false);
        }
        AssertFloat(state.VelocityPx.X).IsEqualApprox(6f, 0.001f);
    }
}
