using Godot;
using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// PLAYER-MOBILITY-VANILLA-PARITY: vanilla 1.4.6.2 Player.Update / HorizontalMovement /
/// JumpMovement constants and kinematic helpers (pixels/tick scaled at 16 px = 0.5 units,
/// 60 fixed physics ticks).
/// </summary>
[TestSuite]
public partial class PlayerMovementRulesTests
{
    private const float Dt = 1f / 60f;

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaPlayerConstantsMatchSource()
    {
        // Player.cs 1510-1518: originalRunSpeed=3, defaultGravity=0.4, maxFallSpeed=10(+0.01),
        // jumpHeight=15, jumpSpeed=5.01, runAcceleration=0.08, runSlowdown=0.2.
        AssertFloat(PlayerMovementRules.PxPerTickToWorldPerSec).IsEqualApprox(1.875f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultGravityWorldPerSec2).IsEqualApprox(45f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultJumpSpeedWorld).IsEqualApprox(9.39375f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultMaxFallSpeedWorld).IsEqualApprox(18.76875f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultMaxRunSpeedWorld).IsEqualApprox(5.625f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultRunAccelerationWorld).IsEqualApprox(9f, 0.0001f);
        AssertFloat(PlayerMovementRules.DefaultRunSlowdownWorld).IsEqualApprox(22.5f, 0.0001f);
        AssertInt(PlayerMovementRules.DefaultJumpHeightTicks).IsEqual(15);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FluidParametersMatchVanillaUpdate()
    {
        // Water/lava: gravity 0.2, maxFall 5, jumpHeight 30, jumpSpeed 6.01, move 0.5.
        var water = PlayerMovementRules.ForFluid(FluidType.Water, ignoreWater: false);
        AssertFloat(water.GravityPxPerTick2).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(water.MaxFallSpeedPxPerTick).IsEqualApprox(5.01f, 0.0001f);
        AssertFloat(water.JumpSpeedPxPerTick).IsEqualApprox(6.01f, 0.0001f);
        AssertInt(water.JumpHeightTicks).IsEqual(30);
        AssertFloat(water.MovementSpeedScale).IsEqualApprox(0.5f, 0.0001f);

        // Honey: gravity 0.1, maxFall 3, jump 5.01/15, move 0.25.
        var honey = PlayerMovementRules.ForFluid(FluidType.Honey, ignoreWater: false);
        AssertFloat(honey.GravityPxPerTick2).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(honey.MaxFallSpeedPxPerTick).IsEqualApprox(3.01f, 0.0001f);
        AssertFloat(honey.JumpSpeedPxPerTick).IsEqualApprox(5.01f, 0.0001f);
        AssertInt(honey.JumpHeightTicks).IsEqual(15);
        AssertFloat(honey.MovementSpeedScale).IsEqualApprox(0.25f, 0.0001f);

        // Shimmer: gravity 0.15, jump 5.51/23, move 0.375.
        var shimmer = PlayerMovementRules.ForFluid(FluidType.Shimmer, ignoreWater: false);
        AssertFloat(shimmer.GravityPxPerTick2).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(shimmer.JumpSpeedPxPerTick).IsEqualApprox(5.51f, 0.0001f);
        AssertInt(shimmer.JumpHeightTicks).IsEqual(23);
        AssertFloat(shimmer.MovementSpeedScale).IsEqualApprox(0.375f, 0.0001f);

        // ignoreWater (Flipper buff) removes only the speed penalty.
        var waterFlipper = PlayerMovementRules.ForFluid(FluidType.Water, ignoreWater: true);
        AssertFloat(waterFlipper.MovementSpeedScale).IsEqualApprox(1f, 0.0001f);
        AssertFloat(waterFlipper.GravityPxPerTick2).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(waterFlipper.JumpSpeedPxPerTick).IsEqualApprox(6.01f, 0.0001f);

        var dry = PlayerMovementRules.ForFluid(FluidType.None, ignoreWater: false);
        AssertFloat(dry.GravityPxPerTick2).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(dry.MaxFallSpeedPxPerTick).IsEqualApprox(10.01f, 0.0001f);
        AssertFloat(dry.JumpSpeedPxPerTick).IsEqualApprox(5.01f, 0.0001f);
        AssertInt(dry.JumpHeightTicks).IsEqual(15);
        AssertFloat(dry.MovementSpeedScale).IsEqualApprox(1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DryJumpHoldAndTapMatchVanillaDiscreteTicks()
    {
        // Each tick: while holding jump and jump > 0, velocity = jumpSpeed, jump--,
        // then gravity is added and the position advances by velocity.
        float dryHold = SimulateJump(
            PlayerMovementRules.DefaultJumpSpeedWorld,
            PlayerMovementRules.DefaultGravityWorldPerSec2,
            PlayerMovementRules.DefaultJumpHeightTicks,
            holdTicks: -1);
        // 98.07 px = 6.129 tiles = 3.065 m.
        AssertFloat(dryHold).OverrideFailureMessage(
            $"Held dry jump peak expected 3.0647 m, got {dryHold}").IsEqualApprox(3.0647f, 0.01f);

        // Releasing immediately gives the short tap jump (1.81 tiles = 0.90375 m).
        float tap = SimulateJump(
            PlayerMovementRules.DefaultJumpSpeedWorld,
            PlayerMovementRules.DefaultGravityWorldPerSec2,
            PlayerMovementRules.DefaultJumpHeightTicks,
            holdTicks: 0);
        AssertFloat(tap).OverrideFailureMessage(
            $"Tap dry jump peak expected ~0.90375 m, got {tap}").IsEqualApprox(0.90375f, 0.02f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SubmergedJumpUsesVanillaFoldAndHeights()
    {
        // Folded world parameters keep the exact vanilla displacement while matching
        // CharacterBody3D full-velocity movement.
        var water = PlayerMovementRules.ToWorld(PlayerMovementRules.ForFluid(FluidType.Water, false));
        AssertFloat(water.Gravity).IsEqualApprox(11.25f, 0.001f);
        AssertFloat(water.JumpSpeed).IsEqualApprox(5.634375f, 0.001f);
        AssertFloat(water.MaxFall).IsEqualApprox(4.697f, 0.001f);
        AssertInt(water.JumpHeightTicks).IsEqual(30);
        float waterPeak = SimulateJump(water.JumpSpeed, water.Gravity, water.JumpHeightTicks, -1);
        // Vanilla water jump peak = 0.5 * 264.5 px = 4.087 m (8.17 tiles).
        AssertFloat(waterPeak).OverrideFailureMessage(
            $"Water jump peak expected ~4.087 m, got {waterPeak}").IsEqualApprox(4.0875f, 0.03f);

        var honey = PlayerMovementRules.ToWorld(PlayerMovementRules.ForFluid(FluidType.Honey, false));
        float honeyPeak = SimulateJump(honey.JumpSpeed, honey.Gravity, honey.JumpHeightTicks, -1);
        AssertFloat(honeyPeak).OverrideFailureMessage(
            $"Honey jump peak expected ~1.536 m, got {honeyPeak}").IsEqualApprox(1.536f, 0.03f);

        var shimmer = PlayerMovementRules.ToWorld(PlayerMovementRules.ForFluid(FluidType.Shimmer, false));
        float shimmerPeak = SimulateJump(shimmer.JumpSpeed, shimmer.Gravity, shimmer.JumpHeightTicks, -1);
        AssertFloat(shimmerPeak).OverrideFailureMessage(
            $"Shimmer jump peak expected ~2.599 m, got {shimmerPeak}").IsEqualApprox(2.599f, 0.03f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HorizontalStepMatchesVanillaAccelerationSlowdownAndReversal()
    {
        Vector3 dir = Vector3.Right;
        float max = PlayerMovementRules.DefaultMaxRunSpeedWorld;
        float accel = PlayerMovementRules.DefaultRunAccelerationWorld;
        float slow = PlayerMovementRules.DefaultRunSlowdownWorld;

        // One tick of acceleration = 0.08 px/tick * 1.875 = 0.15 m/s.
        Vector3 v = PlayerMovementRules.StepHorizontal(Vector3.Zero, dir, max, accel, slow, true, Dt);
        AssertFloat(v.X).IsEqualApprox(0.15f, 0.0001f);

        // 37.5 ticks to reach 3 px/tick = 5.625 m/s, then clamped.
        v = Vector3.Zero;
        for (int i = 0; i < 120; i++)
            v = PlayerMovementRules.StepHorizontal(v, dir, max, accel, slow, true, Dt);
        AssertFloat(v.X).IsEqualApprox(5.625f, 0.0001f);

        // Reversing subtracts runSlowdown (0.2 px/tick) and adds runAcceleration (0.08).
        Vector3 reverse = PlayerMovementRules.StepHorizontal(
            Vector3.Left * 5.625f, dir, max, accel, slow, true, Dt);
        AssertFloat(reverse.X).IsEqualApprox(-5.625f + 0.375f + 0.15f, 0.001f);

        // Ground release decays by runSlowdown (22.5 m/s^2 -> 0.375 m/s per tick).
        Vector3 released = PlayerMovementRules.StepHorizontal(
            Vector3.Right * 5.625f, Vector3.Zero, max, accel, slow, true, Dt);
        AssertFloat(released.X).IsEqualApprox(5.625f - 0.375f, 0.0001f);

        // Air release decays by half runSlowdown (0.1 px/tick -> 0.1875 m/s per tick).
        Vector3 air = PlayerMovementRules.StepHorizontal(
            Vector3.Right * 5.625f, Vector3.Zero, max, accel, slow, false, Dt);
        AssertFloat(air.X).IsEqualApprox(5.625f - 0.1875f, 0.0001f);
    }

    /// <summary>Discrete vanilla jump integration (y up, seconds of 60 Hz ticks).</summary>
    private static float SimulateJump(float jumpSpeed, float gravityPerSec2, int jumpHeightTicks, int holdTicks)
    {
        float y = 0f;
        float v = 0f;
        float peak = 0f;
        int remaining = 0;
        float gravityPerTick = gravityPerSec2 * Dt;
        for (int tick = 0; tick < 240; tick++)
        {
            if (tick == 0)
            {
                v = jumpSpeed;
                remaining = jumpHeightTicks;
            }
            else if (holdTicks < 0 && remaining > 0)
            {
                v = jumpSpeed;
                remaining--;
            }
            else if (holdTicks > 0 && tick <= holdTicks)
            {
                v = jumpSpeed;
            }
            v -= gravityPerTick;
            y += v * Dt;
            if (y > peak) peak = y;
            if (tick > 0 && y <= 0f) break;
        }
        return peak;
    }
}
