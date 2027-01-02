using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-EXTRA-FLYERS-EXACT: pure vanilla AI_005_EaterOfSouls (NPC.cs
/// 42553-43107) for Moth (205), Meteor Head (23), Servant of Cthulhu (5),
/// Eater of Souls (6) and Crimera (173).
/// </summary>
[TestSuite]
public partial class Ai005ExtraFlyersTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpecsMatchVanillaTypeTable()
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
        AssertBool(moth.NoTileCollide).IsFalse();
        AssertFloat(moth.CollisionBounceFactor).IsEqual(Enemy.Ai005MothBounceFactor);
        AssertInt((int)moth.RotationMode).IsEqual((int)Enemy.Ai005RotationMode.VelocityX);

        var meteor = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.MeteorHead);
        AssertFloat(meteor.MaxSpeedPx).IsEqual(1f);
        AssertFloat(meteor.AccelPx).IsEqual(0.03f);
        AssertBool(meteor.Wobble).IsFalse();
        AssertBool(meteor.CloseBoost).IsFalse();
        AssertBool(meteor.Flag5ExtraAccel).IsTrue();
        AssertFloat(meteor.WetLiftPx).IsEqual(0f);
        AssertBool(meteor.NoTileCollide).IsTrue();
        AssertInt((int)meteor.RotationMode).IsEqual((int)Enemy.Ai005RotationMode.MeteorHead);

        // Vanilla NPC.cs 42666-42669: type 5 uses speed 5 and accel 0.03.
        var servant = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.ServantOfCthulhu);
        AssertFloat(servant.MaxSpeedPx).IsEqual(5f);
        AssertFloat(servant.AccelPx).IsEqual(0.03f);
        AssertBool(servant.Wobble).IsFalse();
        AssertBool(servant.Flag5ExtraAccel).IsTrue();
        AssertBool(servant.DayAscent).IsTrue();
        AssertBool(servant.NoTileCollide).IsTrue();
        AssertInt((int)servant.RotationMode).IsEqual((int)Enemy.Ai005RotationMode.Generic);

        var eater = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.EaterOfSouls);
        AssertFloat(eater.MaxSpeedPx).IsEqual(4f);
        AssertFloat(eater.AccelPx).IsEqual(0.02f);
        AssertFloat(eater.ExpertAccelPx).IsEqual(0.035f);
        AssertFloat(eater.CollisionBounceFactor).IsEqual(Enemy.EaterOfSoulsBounceFactor);
        AssertBool(eater.NoTileCollide).IsFalse();
        AssertInt((int)eater.RotationMode).IsEqual((int)Enemy.Ai005RotationMode.Target);

        var crimera = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Crimera);
        AssertFloat(crimera.MaxSpeedPx).IsEqual(4f);
        AssertFloat(crimera.AccelPx).IsEqual(0.02f);
        AssertFloat(crimera.ExpertAccelPx).IsEqual(0f);
        AssertFloat(crimera.CollisionBounceFactor).IsEqual(Enemy.EaterOfSoulsBounceFactor);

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
        AssertBool(meteorState.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ServantFlag5AccelDayAscentAndDespawnFlag()
    {
        var servant = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.ServantOfCthulhu);
        var state = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(-1f, 0f, 0f) };
        state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
            servant, servant.AccelPx, wet: false, targetDead: false, dayTime: true);
        // flag5 applies two +0.03 steps while crossing zero (-1 -> -0.97 -> -0.94).
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.94f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.06f, 0.0001f); // day ascent 2*0.03
        AssertBool(state.DespawnEncouraged).IsTrue();

        state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
            servant, servant.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.88f, 0.0001f); // two flag5 steps
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.03f, 0.0001f); // steering back at 0.03
        AssertBool(state.DespawnEncouraged).IsFalse();

        // Converges toward 5 px/tick with vanilla +/-accel steering (may overshoot by accel).
        for (int i = 0; i < 300; i++)
        {
            state = Enemy.StepEaterOfSoulsSpecState(state, Vector3.Zero, new Vector3(100f, 0f, 0f),
                servant, servant.AccelPx, wet: false, targetDead: false, dayTime: false);
        }
        AssertFloat(state.VelocityPx.X).IsBetween(4.95f, 5.05f);

        // Vanilla dead-player branch (|| flag) also applies to types excluded from day:
        var moth = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Moth);
        var dead = new Enemy.EaterOfSoulsState();
        dead = Enemy.StepEaterOfSoulsSpecState(dead, Vector3.Zero, new Vector3(80f, 0f, 0f),
            moth, moth.AccelPx, wet: false, targetDead: true, dayTime: false);
        AssertBool(dead.DespawnEncouraged).IsTrue();
        AssertFloat(dead.VelocityPx.Y).IsGreater(0f); // dead fallback up + 2*accel
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SteeringUsesExactIncrementAndBounceFactors()
    {
        // Vanilla steering adds/subtracts accel without clamping to the target:
        // 1.007 - 0.02 = 0.987 on the 4px-snapped zero-distance case.
        var snapped = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(1f, 0f, 0f) };
        snapped = Enemy.StepEaterOfSoulsState(snapped, Vector3.Zero, new Vector3(4f, 0f, 0f),
            Enemy.EaterOfSoulsMaxSpeedPx, Enemy.EaterOfSoulsAccelPx, wet: false);
        AssertFloat(snapped.Phase).IsEqual(0f);
        AssertFloat(snapped.VelocityPx.X).IsEqualApprox(0.987f, 0.0001f);

        // Overshoot around desired speed is preserved: 3.26 - 0.018 = 3.242.
        var moth = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Moth);
        var over = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(3.26f, 0f, 0f) };
        over = Enemy.StepEaterOfSoulsSpecState(over, Vector3.Zero, new Vector3(400f, 0f, 0f),
            moth, moth.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.242f, 0.0001f);
        AssertFloat(over.VelocityPx.Y).IsEqualApprox(-0.005f, 0.0001f); // wobble Y still steers

        AssertFloat(moth.CollisionBounceFactor).IsEqual(-0.7f);
        AssertFloat(Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.EaterOfSouls)
            .CollisionBounceFactor).IsEqual(-0.4f);
        AssertFloat(Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Crimera)
            .CollisionBounceFactor).IsEqual(-0.4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RotationAndSpriteDirectionMatchVanillaBranches()
    {
        var eater = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.EaterOfSouls);
        var right = new Enemy.EaterOfSoulsState();
        right = Enemy.StepEaterOfSoulsSpecState(right, Vector3.Zero, new Vector3(80f, 0f, 0f),
            eater, eater.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertInt(right.FacingSign).IsEqual(1);
        AssertFloat(right.RotationRadians).IsEqualApprox(-Mathf.Pi / 2f, 0.0001f);

        var up = new Enemy.EaterOfSoulsState();
        up = Enemy.StepEaterOfSoulsSpecState(up, Vector3.Zero, new Vector3(0f, 80f, 0f),
            eater, eater.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertFloat(up.RotationRadians).IsEqualApprox(-Mathf.Pi, 0.0001f);

        var meteor = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.MeteorHead);
        var mRight = new Enemy.EaterOfSoulsState();
        mRight = Enemy.StepEaterOfSoulsSpecState(mRight, Vector3.Zero, new Vector3(100f, 0f, 0f),
            meteor, meteor.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertInt(mRight.SpriteDirection).IsEqual(1);
        AssertFloat(mRight.RotationRadians).IsEqualApprox(0f, 0.0001f);

        var mLeft = new Enemy.EaterOfSoulsState();
        mLeft = Enemy.StepEaterOfSoulsSpecState(mLeft, Vector3.Zero, new Vector3(-100f, 0f, 0f),
            meteor, meteor.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertInt(mLeft.SpriteDirection).IsEqual(-1);
        AssertFloat(mLeft.VelocityPx.X).IsEqualApprox(-0.03f, 0.0001f);
        AssertFloat(Mathf.Cos(mLeft.RotationRadians)).IsEqualApprox(1f, 0.0001f);

        var moth = Enemy.GetAi005FlightSpec(Enemy.Ai005FlightKind.Moth);
        var mState = new Enemy.EaterOfSoulsState { VelocityPx = new Vector3(2f, 0f, 0f) };
        mState = Enemy.StepEaterOfSoulsSpecState(mState, Vector3.Zero, new Vector3(80f, 0f, 0f),
            moth, moth.AccelPx, wet: false, targetDead: false, dayTime: false);
        AssertInt(mState.SpriteDirection).IsEqual(1);
        AssertFloat(mState.RotationRadians).IsEqualApprox(mState.VelocityPx.X * 0.1f, 0.0001f);
    }
}
