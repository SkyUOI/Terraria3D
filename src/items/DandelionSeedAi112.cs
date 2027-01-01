using System;

namespace Terraria3D.items;

/// <summary>
/// Pure fixed-60Hz vanilla Projectile 836 Dandelion Seed AI_112
/// (Projectile.cs 29312-29374, SetDefaults 7203-7208). Screen pixels use
/// Terraria +X right / +Y down; velocities are pixels per tick.
/// </summary>
public static class DandelionSeedAi112
{
    public const int ProjectileId = 836;
    public const int FrameCount = 4;
    public const int FrameIntervalTicks = 6;
    public const float TargetRangePx = 800f;
    public const float CloseMaxSpeed = 2.5f;
    public const float CloseFallingMaxSpeed = 2f;
    public const float MismatchMaxSpeed = 1.5f;
    public const float MismatchFallingMaxSpeed = 1f;
    public const float WindAccelPerTick = 0.05f;
    public const float WindBaseBonus = 0.6f;
    public const float OverSpeedDecayX = 0.1f;
    public const float DownAccel = 0.05f;
    public const float UpAccel = 0.1f;
    public const float UpOverspeedCorrection = 0.2f;
    public const float LostAccel = 0.2f;
    public const float RotationFactor = 0.125f;
    public const float DefaultLifeTicks = 3600f;

    public struct State
    {
        public float LocalAi0;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public float FrameCounter;
        public int Frame;
        public int SpriteDirection;
        public int Direction;
        public bool FirstTickDust;
    }

    public struct Context
    {
        public bool TargetActive;
        public bool TargetAlive;
        public float WindForVisuals;
        public float SeedCenterXPx;
        public float SeedCenterYScreenPx;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
        public float TargetTopYScreenPx;
    }

    public static State Step(State state, in Context ctx)
    {
        state.FirstTickDust = false;
        if (state.LocalAi0 == 0f)
        {
            state.LocalAi0 = 1f;
            state.FirstTickDust = true;
        }

        state.FrameCounter += 1f;
        if (state.FrameCounter >= FrameIntervalTicks)
        {
            state.FrameCounter = 0f;
            state.Frame++;
            if (state.Frame >= FrameCount)
                state.Frame = 0;
        }

        float dx = ctx.TargetCenterXPx - ctx.SeedCenterXPx;
        float dy = ctx.TargetCenterYScreenPx - ctx.SeedCenterYScreenPx;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        bool flag54 = ctx.TargetActive && ctx.TargetAlive &&
            distance < TargetRangePx;
        int num860 = ctx.WindForVisuals > 0f ? 1 : -1;
        state.SpriteDirection = num860;
        int direction = ctx.TargetCenterXPx > ctx.SeedCenterXPx ? 1 : -1;
        state.Direction = direction;
        bool flag55 = num860 != direction;
        float maxSpeedX = CloseMaxSpeed;
        float maxFallingSpeed = CloseFallingMaxSpeed;
        if (flag55)
        {
            maxSpeedX = MismatchMaxSpeed;
            maxFallingSpeed = MismatchFallingMaxSpeed;
        }

        float vx = state.VelocityXPx;
        float vy = state.VelocityYScreenPx;
        if (flag54)
        {
            if (!flag55)
            {
                vx += WindAccelPerTick * direction *
                    (WindBaseBonus + MathF.Abs(ctx.WindForVisuals));
                if (vx > maxSpeedX)
                    vx -= OverSpeedDecayX;
                if (vx < -maxSpeedX)
                    vx += OverSpeedDecayX;
            }
            if (ctx.TargetTopYScreenPx >= ctx.SeedCenterYScreenPx || flag55)
            {
                vy += DownAccel;
                if (vy > maxSpeedX)
                    vy -= OverSpeedDecayX;
            }
            else if (ctx.TargetTopYScreenPx < ctx.SeedCenterYScreenPx)
            {
                vy -= UpAccel;
                if (vy < -maxFallingSpeed)
                    vy += UpOverspeedCorrection;
            }
        }
        else
        {
            vy += LostAccel;
            if (vy < -maxFallingSpeed)
                vy += LostAccel;
            if (vy > maxFallingSpeed)
                vy -= LostAccel;
        }

        state.VelocityXPx = vx;
        state.VelocityYScreenPx = vy;
        state.Rotation = vx * RotationFactor;
        return state;
    }
}
