using System;

namespace Terraria3D.items;

/// <summary>
/// Pure fixed-60Hz vanilla Projectile 574 Nebula Brain orb AI_102
/// (Projectile.cs 28541-28745, SetDefaults 5535-5542). The orb follows parent
/// NPC 420 for 180 ticks, orients toward its target, then every 180 ticks fires
/// a straight Projectile 576 toward the player with vanilla jitter/scale and
/// resets ai0 to 0. Screen positions/velocities use Terraria pixels/tick.
/// </summary>
public static class NebulaOrbAi102
{
    public const int ProjectileId = 574;
    public const int ParentNpcId = 420;
    public const int SpawnedProjectileId = 576;
    public const float FollowTicks = 180f;
    public const float AccelXPx = 0.15f;
    public const float AccelYPx = 0.075f;
    public const float FollowMaxSpeedPx = 6f;
    public const float LaunchSpeedPx = 8f;
    public const int FrameWhileFollowing = 1;
    public const float RotationLerp = 0.2f;
    public const float DustScale = 1.5f;
    public const int Dust242 = 242;
    public const int ClassicDamage = 65;
    public const int ExpertDamage = 50;
    public const int DefaultLifeTicks = 600;
    public const int SpawnedLifeTicks = 600;
    public const int SpawnedExtraUpdates = 2;

    public struct State
    {
        public float Ai0;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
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
        public bool TargetAvailable;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
        public bool CanHitTarget;
    }

    public sealed class Events
    {
        public bool ParentKilled;
        public float FollowShiftXPx;
        public float FollowShiftYScreenPx;
        public bool Dust242;
        public bool Fire576;
        public float LaunchVelocityXPx;
        public float LaunchVelocityYScreenPx;

        public void Reset()
        {
            ParentKilled = false;
            FollowShiftXPx = 0f;
            FollowShiftYScreenPx = 0f;
            Dust242 = false;
            Fire576 = false;
            LaunchVelocityXPx = 0f;
            LaunchVelocityYScreenPx = 0f;
        }
    }

    private static float AngleLerp(float from, float to, float amount)
    {
        float diff = to - from;
        while (diff > MathF.PI) diff -= MathF.PI * 2f;
        while (diff < -MathF.PI) diff += MathF.PI * 2f;
        return from + diff * amount;
    }

    public static State Step(State state, in Context ctx, Events events,
        Func<int, int, int> nextInt)
    {
        events.Reset();
        if (!ctx.ParentActive)
        {
            events.ParentKilled = true;
            return state;
        }
        state.Ai0 += 1f;
        float selfX = ctx.SelfCenterXPx;
        float selfY = ctx.SelfCenterYScreenPx;
        if (state.Ai0 < FollowTicks)
        {
            if (ctx.ParentMoveXPx != 0f || ctx.ParentMoveYScreenPx != 0f)
            {
                events.FollowShiftXPx = ctx.ParentMoveXPx;
                events.FollowShiftYScreenPx = ctx.ParentMoveYScreenPx;
                selfX += ctx.ParentMoveXPx;
                selfY += ctx.ParentMoveYScreenPx;
            }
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

            if (nextInt(0, 10) == 0)
                events.Dust242 = true;

            float aimAngle = MathF.Atan2(vy, vx);
            if (ctx.CanHitTarget)
            {
                aimAngle = MathF.Atan2(
                    ctx.TargetCenterYScreenPx - selfY,
                    ctx.TargetCenterXPx - selfX);
            }
            state.Rotation = AngleLerp(state.Rotation,
                aimAngle + MathF.PI / 2f, RotationLerp);
            state.Frame = FrameWhileFollowing;
        }

        if (state.Ai0 == FollowTicks)
        {
            if (!ctx.TargetAvailable)
            {
                state.Ai0 = 0f;
                return state;
            }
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
            events.LaunchVelocityXPx = dirX * LaunchSpeedPx;
            events.LaunchVelocityYScreenPx = dirY * LaunchSpeedPx;
            if (ctx.CanHitTarget)
                events.Fire576 = true;
            state.Ai0 = 0f;
            return state;
        }
        return state;
    }
}
