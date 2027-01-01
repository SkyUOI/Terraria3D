using System;

namespace Terraria3D.items;

/// <summary>
/// Pure fixed-60Hz vanilla Projectile 539 Stardust Flow Invader seed AI_102
/// (Projectile.cs 28541-28745, SetDefaults 5447-5454). The projectile follows
/// parent NPC 407 for ticks 1..209, steers by 0.15/0.075 px/tick capped at 6,
/// then launches at tick 210 toward the closest player with vanilla jitter and
/// 16 px/tick speed. Screen coordinates are pixels/tick (+X right, +Y down).
/// </summary>
public static class StardustSeedAi102
{
    public const int ProjectileId = 539;
    public const int ParentNpcId = 407;
    public const float FollowTicks = 210f;
    public const float AccelXPx = 0.15f;
    public const float AccelYPx = 0.075f;
    public const float FollowMaxSpeedPx = 6f;
    public const float LaunchSpeedPx = 16f;
    public const int FrameCount = 4;
    public const float FollowFrameInterval = 4f;
    public const float LaunchFrameInterval = 2f;
    public const float RotationFactor = 0.1f;
    public const float LaunchRotationLerp = 0.4f;
    public const int DefaultLifeTicks = 600;
    public const int Dust180 = 180;
    public const int Dust176 = 176;

    public struct State
    {
        public float Ai0;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public float FrameCounter;
        public int Frame;
    }

    public struct Context
    {
        public bool ParentActive;
        public float ParentCenterXPx;
        public float ParentCenterYScreenPx;
        public float ParentMoveXPx;
        public float ParentMoveYScreenPx;
        public float SelfCenterXPx;
        public float SelfCenterYScreenPx;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
    }

    public sealed class Events
    {
        public bool ParentLost;
        public float FollowShiftXPx;
        public float FollowShiftYScreenPx;
        public bool Launched;
        public bool PreDust180;
        public bool PostDust180;
        public bool PostDust176;

        public void Reset()
        {
            ParentLost = false;
            FollowShiftXPx = 0f;
            FollowShiftYScreenPx = 0f;
            Launched = false;
            PreDust180 = false;
            PostDust180 = false;
            PostDust176 = false;
        }
    }

    private static float AngleLerp(float from, float to, float amount)
    {
        float diff = to - from;
        while (diff > MathF.PI) diff -= MathF.PI * 2f;
        while (diff < -MathF.PI) diff += MathF.PI * 2f;
        return from + diff * amount;
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > MathF.PI) angle -= MathF.PI * 2f;
        while (angle < -MathF.PI) angle += MathF.PI * 2f;
        return angle;
    }

    /// <summary>One fixed 60 Hz AI_102 tick for Projectile 539.</summary>
    public static State Step(State state, in Context ctx, Events events,
        Func<int, int, int> nextInt)
    {
        events.Reset();
        state.Ai0 += 1f;
        float selfX = ctx.SelfCenterXPx;
        float selfY = ctx.SelfCenterYScreenPx;
        if (state.Ai0 < FollowTicks)
        {
            bool flag51 = true;
            if (ctx.ParentActive)
            {
                if (ctx.ParentMoveXPx != 0f || ctx.ParentMoveYScreenPx != 0f)
                {
                    events.FollowShiftXPx = ctx.ParentMoveXPx;
                    events.FollowShiftYScreenPx = ctx.ParentMoveYScreenPx;
                    selfX += ctx.ParentMoveXPx;
                    selfY += ctx.ParentMoveYScreenPx;
                }
            }
            else
            {
                state.Ai0 = FollowTicks;
                flag51 = false;
                events.ParentLost = true;
            }

            if (flag51)
            {
                float signX = MathF.Sign(ctx.ParentCenterXPx - selfX);
                float signY = MathF.Sign(ctx.ParentCenterYScreenPx - selfY);
                float vx = state.VelocityXPx + signX * AccelXPx;
                float vy = state.VelocityYScreenPx + signY * AccelYPx;
                float speed = MathF.Sqrt(vx * vx + vy * vy);
                if (speed > FollowMaxSpeedPx)
                {
                    float scale = FollowMaxSpeedPx / speed;
                    vx *= scale;
                    vy *= scale;
                }
                state.VelocityXPx = vx;
                state.VelocityYScreenPx = vy;
            }

            if (nextInt(0, 12) == 0)
                events.PreDust180 = true;
            state.FrameCounter += 1f;
            if (state.FrameCounter >= FollowFrameInterval)
            {
                state.FrameCounter = 0f;
                state.Frame++;
                if (state.Frame >= FrameCount)
                    state.Frame = 0;
            }
            state.Rotation = state.VelocityXPx * RotationFactor;
        }

        if (state.Ai0 == FollowTicks)
        {
            float dx = ctx.TargetCenterXPx - selfX;
            float dy = ctx.TargetCenterYScreenPx - selfY;
            dx += nextInt(-50, 51);
            dy += nextInt(-50, 51);
            dx *= nextInt(80, 121) * 0.01f;
            dy *= nextInt(80, 121) * 0.01f;
            float length = MathF.Sqrt(dx * dx + dy * dy);
            float dirX;
            float dirY;
            if (length <= 0.000001f || float.IsNaN(length))
            {
                dirX = 0f;
                dirY = 1f;
            }
            else
            {
                dirX = dx / length;
                dirY = dy / length;
            }
            state.VelocityXPx = dirX * LaunchSpeedPx;
            state.VelocityYScreenPx = dirY * LaunchSpeedPx;
            events.Launched = true;
        }

        if (state.Ai0 >= FollowTicks)
        {
            float velocityAngle = MathF.Atan2(state.VelocityYScreenPx,
                state.VelocityXPx) + MathF.PI / 2f;
            state.Rotation = AngleLerp(state.Rotation, velocityAngle,
                LaunchRotationLerp);
            state.FrameCounter += 1f;
            if (state.FrameCounter >= LaunchFrameInterval)
            {
                state.FrameCounter = 0f;
                state.Frame++;
                if (state.Frame >= FrameCount)
                    state.Frame = 0;
            }
            if (nextInt(0, 2) == 0)
            {
                nextInt(0, 50);
                events.PostDust180 = true;
            }
            if (nextInt(0, 3) == 0)
            {
                nextInt(0, 50);
                events.PostDust176 = true;
            }
        }
        return state;
    }

    public static float NormalizeAngleForTest(float angle) => NormalizeAngle(angle);
}
