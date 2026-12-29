using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-JELLYFISH-AI018-SWIM: pure vanilla AI_018 water drift/charge/out-of-water
/// and expert shock state machine.
/// </summary>
[TestSuite]
public partial class JellyfishAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpecsAndWaterChargeDriftOutOfWater()
    {
        var blue = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.BlueJellyfish);
        AssertBool(blue.ExpertShockEligible).IsTrue();
        AssertFloat(blue.ChargeSpeedPx).IsEqual(7f);
        AssertFloat(blue.ChargeDamp).IsEqual(0.98f);
        AssertFloat(blue.ChargeStopThresholdPx).IsEqual(0.2f);
        var green = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.GreenJellyfish);
        AssertFloat(green.ChargeSpeedPx).IsEqual(9f);
        AssertFloat(green.ChargeDamp).IsEqualApprox(0.98f * 0.98f, 0.0001f);
        AssertFloat(green.ChargeStopThresholdPx).IsEqual(0.6f);
        var squid = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.Squid);
        AssertBool(squid.ExpertShockEligible).IsFalse();
        AssertFloat(squid.ChargeDamp).IsEqualApprox(0.98f * 0.99f, 0.0001f);
        AssertFloat(squid.ChargeStopThresholdPx).IsEqual(1f);
        var blood = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.BloodJelly);
        AssertFloat(blood.ChargeDamp).IsEqualApprox(0.98f * 0.995f, 0.0001f);
        AssertFloat(blood.ChargeStopThresholdPx).IsEqual(3f);

        var charge = new Enemy.JellyfishState { FacingDirection = new Vector3(1f, 0f, 0f) };
        charge = Enemy.StepJellyfishState(charge, new Vector3(100f, 0f, 0f), blue,
            wet: true, playerWet: true, canHitPlayer: true, expertMode: false, grounded: false);
        AssertBool(charge.ChasingPlayer).IsTrue();
        AssertFloat(charge.VelocityPx.X).IsEqual(7f);
        AssertFloat(charge.VelocityPx.Y).IsEqual(0f);
        AssertFloat(charge.RotationRadians).IsEqualApprox(Mathf.Pi / 2f, 0.0001f);

        var drift = new Enemy.JellyfishState { FacingDirection = new Vector3(1f, 0f, 0f) };
        drift = Enemy.StepJellyfishState(drift, new Vector3(100f, 0f, 0f), blue,
            wet: true, playerWet: false, canHitPlayer: true, expertMode: false, grounded: false);
        AssertBool(drift.ChasingPlayer).IsFalse();
        AssertFloat(drift.VelocityPx.X).IsEqualApprox(0.02f, 0.0001f);
        AssertFloat(drift.VelocityPx.Y).IsEqualApprox(-0.01f, 0.0001f);
        AssertFloat(drift.RotationRadians).IsEqualApprox(0.008f, 0.0001f);
        for (int i = 0; i < 200; i++)
        {
            drift = Enemy.StepJellyfishState(drift, new Vector3(100f, 0f, 0f), blue,
                wet: true, playerWet: false, canHitPlayer: true, expertMode: false, grounded: false);
        }
        AssertFloat(Mathf.Abs(drift.VelocityPx.X)).IsLessEqual(1.0001f);
        AssertFloat(Mathf.Abs(drift.VelocityPx.Y)).IsLessEqual(1.2001f);
        AssertInt(drift.BobDirection).IsEqual(-1);

        var outWater = new Enemy.JellyfishState { VelocityPx = new Vector3(1f, 0f, 0f) };
        outWater = Enemy.StepJellyfishState(outWater, new Vector3(100f, 0f, 0f), blue,
            wet: false, playerWet: false, canHitPlayer: true, expertMode: false, grounded: true);
        AssertFloat(outWater.VelocityPx.X).IsEqualApprox(0.98f, 0.0001f);
        AssertFloat(outWater.VelocityPx.Y).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(outWater.RotationRadians).IsEqualApprox(0.1f, 0.0001f);
        AssertInt(outWater.BobDirection).IsEqual(1);
        AssertBool(outWater.ChasingPlayer).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExpertShockArmFreezeDisarmAndReset()
    {
        var blue = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.BlueJellyfish);
        var state = new Enemy.JellyfishState { FacingDirection = new Vector3(1f, 0f, 0f) };
        state = Enemy.StepJellyfishState(state, new Vector3(100f, 0f, 0f), blue,
            wet: true, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        AssertFloat(state.ShockTimer).IsEqual(3f); // +2 near wet player, +1 unarmed tick
        int guard = 0;
        while (!state.ShockArmed && guard++ < 200)
        {
            state = Enemy.StepJellyfishState(state, new Vector3(100f, 0f, 0f), blue,
                wet: true, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        }
        AssertBool(state.ShockArmed).IsTrue();
        AssertFloat(state.ShockTimer).IsEqual(0f);

        state = Enemy.StepJellyfishState(state, new Vector3(100f, 0f, 0f), blue,
            wet: true, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        AssertBool(state.ShockInvulnerable).IsTrue();
        AssertBool(state.ChasingPlayer).IsFalse();
        AssertFloat(state.ShockTimer).IsEqualApprox(0.75f, 0.001f); // -0.25 near, +1 armed

        state.ShockTimer = 120f;
        state = Enemy.StepJellyfishState(state, new Vector3(100f, 0f, 0f), blue,
            wet: true, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        AssertBool(state.ShockArmed).IsFalse();
        AssertBool(state.ShockInvulnerable).IsTrue();

        var squid = Enemy.GetJellyfishSpec(Enemy.JellyfishArchetype.Squid);
        var immune = new Enemy.JellyfishState { ShockTimer = 200f };
        immune = Enemy.StepJellyfishState(immune, new Vector3(100f, 0f, 0f), squid,
            wet: true, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        AssertBool(immune.ShockArmed).IsFalse();
        AssertBool(immune.ShockInvulnerable).IsFalse();

        var dry = new Enemy.JellyfishState { ShockArmed = true, ShockTimer = 50f };
        dry = Enemy.StepJellyfishState(dry, new Vector3(100f, 0f, 0f), blue,
            wet: false, playerWet: true, canHitPlayer: true, expertMode: true, grounded: false);
        AssertBool(dry.ShockArmed).IsFalse();
        AssertFloat(dry.ShockTimer).IsEqual(0f);
    }
}
