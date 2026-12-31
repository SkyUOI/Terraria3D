using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Terraria 1.4.6.2 player locomotion constants and kinematic helpers
/// (Player.Update / Player.HorizontalMovement / Player.JumpMovement).
/// The world uses 16 px = 0.5 world units (1 px = 0.03125) with 60 fixed ticks per second.
/// </summary>
public static class PlayerMovementRules
{
    public const float PixelWorldSize = Constants.BlockSize / 16f;
    public const float TicksPerSecond = 60f;
    public const float PxPerTickToWorldPerSec = PixelWorldSize * TicksPerSecond; // 1.875
    public const float PxPerTick2ToWorldPerSec2 = PxPerTickToWorldPerSec * TicksPerSecond; // 112.5

    // Vanilla Player.Update / ResetEffects defaults (pixels per tick / tick^2).
    public const float DefaultGravityPxPerTick2 = 0.4f;
    public const float DefaultMaxFallSpeedPxPerTick = 10f;
    public const float MaxFallSpeedEpsilonPx = 0.01f;
    public const float DefaultJumpSpeedPxPerTick = 5.01f;
    public const int DefaultJumpHeightTicks = 15;
    public const float DefaultMaxRunSpeedPxPerTick = 3f;
    public const float DefaultRunAccelerationPxPerTick2 = 0.08f;
    public const float AboveMaxRunAccelerationFactor = 0.2f;
    public const float DefaultRunSlowdownPxPerTick2 = 0.2f;
    public const float CloudDoubleJumpHeightFactor = 0.75f;
    // Vanilla UpdateJumpHeight jumpBoost: jumpHeight = max(jumpHeight, 20), jumpSpeed = max(jumpSpeed, 6.51).
    public const int JumpBoostMinHeightTicks = 20;
    public const float JumpBoostMinJumpSpeedPxPerTick = 6.51f;
    // Vanilla Player.UpdateJumpHeight wereWolf branch: jumpHeight += 2; jumpSpeed += 0.2f.
    public const float WerewolfJumpSpeedBonusPxPerTick = 0.2f;
    public const int WerewolfJumpHeightBonusTicks = 2;

    public const float DefaultGravityWorldPerSec2 =
        DefaultGravityPxPerTick2 * PxPerTick2ToWorldPerSec2; // 45 m/s^2
    public const float DefaultJumpSpeedWorld = DefaultJumpSpeedPxPerTick * PxPerTickToWorldPerSec; // 9.39375 m/s
    public const float DefaultMaxFallSpeedWorld =
        (DefaultMaxFallSpeedPxPerTick + MaxFallSpeedEpsilonPx) * PxPerTickToWorldPerSec; // 18.76875 m/s
    public const float DefaultMaxRunSpeedWorld =
        DefaultMaxRunSpeedPxPerTick * PxPerTickToWorldPerSec; // 5.625 m/s
    public const float DefaultRunAccelerationWorld =
        DefaultRunAccelerationPxPerTick2 * PxPerTick2ToWorldPerSec2; // 9 m/s^2
    public const float DefaultRunSlowdownWorld =
        DefaultRunSlowdownPxPerTick2 * PxPerTick2ToWorldPerSec2; // 22.5 m/s^2

    /// <summary>Vanilla liquid movement/gravity/jump parameters after Player.Update() setup.</summary>
    public readonly record struct FluidMoveParams(
        float GravityPxPerTick2,
        float MaxFallSpeedPxPerTick,
        float JumpSpeedPxPerTick,
        int JumpHeightTicks,
        float MovementSpeedScale);

    public static readonly FluidMoveParams Dry = new(
        DefaultGravityPxPerTick2,
        DefaultMaxFallSpeedPxPerTick + MaxFallSpeedEpsilonPx,
        DefaultJumpSpeedPxPerTick,
        DefaultJumpHeightTicks,
        1f);

    /// <summary>
    /// Vanilla Player.Update lines 19805-19849: water/lava, honey and shimmer gravity,
    /// max fall, jump speed/height and the WetCollision position multiplier
    /// (0.5 water/lava, 0.25 honey, 0.375 shimmer; ignored by ignoreWater for water/honey).
    /// </summary>
    public static FluidMoveParams ForFluid(FluidType fluid, bool ignoreWater, bool merman = false)
    {
        float maxFall = DefaultMaxFallSpeedPxPerTick + MaxFallSpeedEpsilonPx;
        return fluid switch
        {
            // Vanilla Player.Update wet branch: honeyWet checked before merman; merman
            // water uses gravity 0.3 / maxFall 7, default jump 5.01/15 and DryCollision
            // (WetCollision skipped when merman) so movement speed scale is 1.
            FluidType.Water when merman => new FluidMoveParams(
                0.3f, 7f + MaxFallSpeedEpsilonPx, DefaultJumpSpeedPxPerTick,
                DefaultJumpHeightTicks, 1f),
            FluidType.Water or FluidType.Lava => new FluidMoveParams(
                0.2f, 5f + MaxFallSpeedEpsilonPx, 6.01f, 30, ignoreWater ? 1f : 0.5f),
            FluidType.Honey => new FluidMoveParams(
                0.1f, 3f + MaxFallSpeedEpsilonPx, 5.01f, 15, ignoreWater ? 1f : 0.25f),
            FluidType.Shimmer => new FluidMoveParams(
                0.15f, maxFall, 5.51f, 23, 0.375f),
            _ => Dry,
        };
    }

    public static float PxPerTickToWorld(float pxPerTick) => pxPerTick * PxPerTickToWorldPerSec;

    public static float PxPerTick2ToWorld(float pxPerTick2) => pxPerTick2 * PxPerTick2ToWorldPerSec2;

    /// <summary>
    /// Vanilla HorizontalMovement() acceleration/deceleration for one physics tick.
    /// Works in world-space horizontal velocity (m/s). Vanilla applies runAcceleration
    /// toward the held direction (subtracting runSlowdown first when reversing) and
    /// clamps speed to maxRunSpeed; releasing the key decays by runSlowdown on the
    /// ground and half of it in the air.
    /// </summary>
    public static Vector3 StepHorizontal(
        Vector3 velocity,
        Vector3 inputDir,
        float maxSpeed,
        float acceleration,
        float slowdown,
        bool grounded,
        float dt,
        float accRunSpeed = -1f)
    {
        if (accRunSpeed < 0f) accRunSpeed = maxSpeed;
        float runCap = Mathf.Max(maxSpeed, accRunSpeed);
        Vector3 horizontal = new(velocity.X, 0f, velocity.Z);
        if (inputDir.LengthSquared() > 1e-8f)
        {
            Vector3 dir = new(inputDir.X, 0f, inputDir.Z);
            dir = dir.Normalized();
            float along = horizontal.Dot(dir);
            float ticks = dt * TicksPerSecond;
            float slowdownStep = slowdown / TicksPerSecond * ticks;
            float accelStep = acceleration / TicksPerSecond * ticks;
            if (along < maxSpeed)
            {
                if (along < -slowdownStep)
                {
                    horizontal += dir * slowdownStep;
                    along += slowdownStep;
                }
                horizontal += dir * accelStep;
                along += accelStep;
                if (accRunSpeed <= maxSpeed + 1e-5f && along > maxSpeed)
                {
                    horizontal += dir * (maxSpeed - along);
                    along = maxSpeed;
                }
            }
            else if (along < accRunSpeed)
            {
                // Vanilla HorizontalMovement boot branch: beyond maxRunSpeed, accelerate
                // at 0.2 * runAcceleration up to accRunSpeed (Hermes 6 / Lightning 6.75).
                horizontal += dir * (accelStep * AboveMaxRunAccelerationFactor);
                along += accelStep * AboveMaxRunAccelerationFactor;
                if (along > accRunSpeed)
                {
                    horizontal += dir * (accRunSpeed - along);
                    along = accRunSpeed;
                }
            }
            // Vanilla has one horizontal axis; in 3D damp any residual sideways velocity
            // at the same runSlowdown rate so turning/strafe feels like ground friction.
            Vector3 perpendicular = horizontal - dir * horizontal.Dot(dir);
            float perpLen = perpendicular.Length();
            if (perpLen > 1e-6f)
            {
                float drop = Mathf.Min(perpLen, slowdownStep);
                horizontal -= perpendicular / perpLen * drop;
            }
            float speed = horizontal.Length();
            if (speed > runCap && runCap > 0f)
                horizontal *= runCap / speed;
        }
        else
        {
            float step = slowdown * dt * (grounded ? 1f : 0.5f);
            horizontal = horizontal.MoveToward(Vector3.Zero, step);
        }
        velocity.X = horizontal.X;
        velocity.Z = horizontal.Z;
        return velocity;
    }

    /// <summary>Vanilla runSlowdown clamp after a collision bounce/knockback (Player.cs 23212).</summary>
    public static float ClampRunSlowdown(float current, float maxSlowdown) =>
        Mathf.Clamp(current, 0f, maxSlowdown);

    /// <summary>
    /// Submerged movement folds WetCollision's movementSpeed position multiplier into
    /// velocity so CharacterBody3D MoveAndSlide matches vanilla displacement, gravity,
    /// jump peak and terminal speed. Returns the folded world values.
    /// </summary>
    public static (float Gravity, float MaxFall, float JumpSpeed, int JumpHeightTicks, float MoveScale)
        ToWorld(in FluidMoveParams p)
    {
        float scale = p.MovementSpeedScale;
        return (
            p.GravityPxPerTick2 * PxPerTick2ToWorldPerSec2 * scale,
            p.MaxFallSpeedPxPerTick * PxPerTickToWorldPerSec * scale,
            p.JumpSpeedPxPerTick * PxPerTickToWorldPerSec * scale,
            p.JumpHeightTicks,
            scale);
    }

    /// <summary>Vanilla jump peak in pixels for a held jump (for tests/parity checks).</summary>
    public static float PeakPixels(float jumpSpeedPx, int jumpHeightTicks, float gravityPx)
    {
        float holdSpeed = jumpSpeedPx - gravityPx;
        return holdSpeed * (jumpHeightTicks + 1) + holdSpeed * holdSpeed / (2f * gravityPx);
    }
}
