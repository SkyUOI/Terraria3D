using System;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Pure fixed-60Hz vanilla AI_006_Worms state machines for Phantasm Dragon
/// (NPC 454 head and 455-459 trailing body/tail segments), NPC.cs 43151-44226.
/// Coordinates are Terraria screen pixels (+X right, +Y down).
/// </summary>
public partial class CultistDragon
{
    public const int Ai006HeadNpcId = 454;
    public const int Ai006Body1NpcId = 455;
    public const int Ai006Body2NpcId = 456;
    public const int Ai006Body3NpcId = 457;
    public const int Ai006Body4NpcId = 458;
    public const int Ai006TailNpcId = 459;
    public const int Ai006TrailingSegments = 30;
    public const float Ai006Pixel = 0.03125f;
    public const float Ai006GridPx = 16f;
    public const float Ai006LinkPx = 36f;
    public const float Ai006HeadMaxSpeedPx = 20f;
    public const float Ai006HeadAccelPx = 0.55f;
    public const float Ai006HeadDownPushMaxSpeedPx = 20f;
    public const float Ai006HeadCloseRangePx = 300f;
    public const float Ai006FadePerTick = 42f;
    public const float Ai006FollowerFadeParentThreshold = 85f;
    public const float Ai006HeadAnimRangePx = 350f;
    public const float Ai006HeadAnimMaxFrames = 4f;

    public struct Ai006HeadState
    {
        public float Alpha;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public int DirectionSign;
        public int SpriteDirection;
        public float FrameCounter;
        public bool ImmuneThisTick;
        public bool DustThisTick;
    }

    public struct Ai006HeadContext
    {
        public bool TargetAvailable;
        public bool TargetAlive;
        public float SelfCenterXPx;
        public float SelfCenterYScreenPx;
        public float PlayerCenterXPx;
        public float PlayerCenterYScreenPx;
        public float SelfTopYScreenPx;
        public float PlayerTopYScreenPx;
    }

    public struct Ai006FollowerState
    {
        public float Alpha;
        public float PositionXPx;
        public float PositionYScreenPx;
        public float Rotation;
        public int SpriteDirection;
        public bool ImmuneThisTick;
        public bool DustThisTick;
        public bool ParentMissing;
    }

    /// <summary>Vanilla AI_006 spawn pattern for type 454 (NPC.cs 43352-43379).</summary>
    public static int Ai006TrailingNpcId(int index)
    {
        int npcId = Ai006Body2NpcId;
        if ((index - 2) % 4 == 0 && index < 26)
            npcId = Ai006Body1NpcId;
        else
        {
            npcId = index switch
            {
                27 => Ai006Body3NpcId,
                28 => Ai006Body4NpcId,
                29 => Ai006TailNpcId,
                _ => Ai006Body2NpcId,
            };
        }
        return npcId;
    }

    private static float Ai006TruncSnap(float value)
    {
        return (int)(value / Ai006GridPx) * Ai006GridPx;
    }

    private static float Ai006NormalizeAngle(float angle)
    {
        while (angle > MathF.PI) angle -= MathF.PI * 2f;
        while (angle < -MathF.PI) angle += MathF.PI * 2f;
        return angle;
    }

    /// <summary>
    /// One fixed 60 Hz tick of AI_006 for the type 454 Phantasm Dragon head.
    /// Order matches NPC.cs: alpha fade/dust, target/self 16px grid snap,
    /// close reverse boost, downward push, steering, rotation, frame anim.
    /// </summary>
    public static Ai006HeadState StepAi006Head(Ai006HeadState state,
        in Ai006HeadContext ctx)
    {
        state.ImmuneThisTick = state.Alpha > 0f;
        state.DustThisTick = state.Alpha > 0f;
        state.Alpha = MathF.Max(0f, state.Alpha - Ai006FadePerTick);
        if (!ctx.TargetAvailable)
        {
            state.FrameCounter = MathF.Max(0f,
                state.FrameCounter - 1f);
            return state;
        }

        float dx = Ai006TruncSnap(ctx.PlayerCenterXPx) -
            Ai006TruncSnap(ctx.SelfCenterXPx);
        float dy = Ai006TruncSnap(ctx.PlayerCenterYScreenPx) -
            Ai006TruncSnap(ctx.SelfCenterYScreenPx);
        float rawDistance = MathF.Sqrt(dx * dx + dy * dy);
        if (rawDistance > 0.0001f)
        {
            float scale = Ai006HeadMaxSpeedPx / rawDistance;
            dx *= scale;
            dy *= scale;
        }
        else
        {
            dx = 0f;
            dy = 0f;
        }

        float vx = state.VelocityXPx;
        float vy = state.VelocityYScreenPx;
        float maxSpeed = Ai006HeadMaxSpeedPx;
        float accel = Ai006HeadAccelPx;
        bool flag8 = false;
        float speedSum = MathF.Abs(vx) + MathF.Abs(vy);
        if (((vx > 0f && dx < 0f) || (vx < 0f && dx > 0f) ||
             (vy > 0f && dy < 0f) || (vy < 0f && dy > 0f)) &&
            speedSum > accel / 2f && rawDistance < Ai006HeadCloseRangePx)
        {
            flag8 = true;
            if (speedSum < maxSpeed)
            {
                vx *= 1.1f;
                vy *= 1.1f;
            }
        }

        if (ctx.SelfTopYScreenPx > ctx.PlayerTopYScreenPx || !ctx.TargetAlive)
        {
            flag8 = true;
            if (MathF.Abs(vx) < maxSpeed / 2f)
            {
                if (vx == 0f)
                    vx -= state.DirectionSign;
                vx *= 1.1f;
            }
            else if (vy > -Ai006HeadDownPushMaxSpeedPx)
            {
                vy -= accel;
            }
        }

        if (!flag8)
        {
            bool sameSign = (vx > 0f && dx > 0f) || (vx < 0f && dx < 0f) ||
                (vy > 0f && dy > 0f) || (vy < 0f && dy < 0f);
            if (sameSign)
            {
                if (vx < dx) vx += accel;
                else if (vx > dx) vx -= accel;
                if (vy < dy) vy += accel;
                else if (vy > dy) vy -= accel;
                if (MathF.Abs(dy) < maxSpeed * 0.2f &&
                    ((vx > 0f && dx < 0f) || (vx < 0f && dx > 0f)))
                {
                    if (vy > 0f) vy += accel * 2f;
                    else vy -= accel * 2f;
                }
                if (MathF.Abs(dx) < maxSpeed * 0.2f &&
                    ((vy > 0f && dy < 0f) || (vy < 0f && dy > 0f)))
                {
                    if (vx > 0f) vx += accel * 2f;
                    else vx -= accel * 2f;
                }
            }
            else if (MathF.Abs(dx) > MathF.Abs(dy))
            {
                if (vx < dx) vx += accel * 1.1f;
                else if (vx > dx) vx -= accel * 1.1f;
                if (MathF.Abs(vx) + MathF.Abs(vy) < maxSpeed * 0.5f)
                {
                    if (vy > 0f) vy += accel;
                    else vy -= accel;
                }
            }
            else
            {
                if (vy < dy) vy += accel * 1.1f;
                else if (vy > dy) vy -= accel * 1.1f;
                if (MathF.Abs(vx) + MathF.Abs(vy) < maxSpeed * 0.5f)
                {
                    if (vx > 0f) vx += accel;
                    else vx -= accel;
                }
            }
        }

        state.VelocityXPx = vx;
        state.VelocityYScreenPx = vy;
        state.Rotation = MathF.Atan2(vy, vx) + MathF.PI / 2f;
        if (vx < 0f)
            state.SpriteDirection = 1;
        else if (vx > 0f)
            state.SpriteDirection = -1;

        float pdx = ctx.PlayerCenterXPx - ctx.SelfCenterXPx;
        float pdy = ctx.PlayerCenterYScreenPx - ctx.SelfCenterYScreenPx;
        float pdist = MathF.Sqrt(pdx * pdx + pdy * pdy);
        int targetFrame = 0;
        if (pdist < Ai006HeadAnimRangePx)
        {
            float targetAngle = MathF.Atan2(pdy, pdx);
            float velocityAngle = MathF.Atan2(vy, vx);
            float diff = MathF.Abs(Ai006NormalizeAngle(targetAngle - velocityAngle));
            if (diff <= MathF.PI / 2f)
                targetFrame = 4;
        }
        if (targetFrame > state.FrameCounter)
            state.FrameCounter += 1f;
        if (targetFrame < state.FrameCounter)
            state.FrameCounter -= 1f;
        state.FrameCounter = Math.Clamp(state.FrameCounter, 0f, Ai006HeadAnimMaxFrames);
        return state;
    }

    /// <summary>
    /// One fixed 60 Hz tick of a 455-459 follower: parent-link death check,
    /// parent-alpha gated fade (42/tick while parent alpha &lt; 85), then 36px snap.
    /// </summary>
    public static Ai006FollowerState StepAi006Follower(
        Ai006FollowerState state, float parentAlpha, float parentXPx,
        float parentYScreenPx, bool parentActive)
    {
        state.ParentMissing = false;
        state.ImmuneThisTick = state.Alpha > 0f;
        state.DustThisTick = state.ImmuneThisTick &&
            parentAlpha < Ai006FollowerFadeParentThreshold;
        if (!parentActive)
        {
            state.ParentMissing = true;
            return state;
        }
        if (parentAlpha < Ai006FollowerFadeParentThreshold)
            state.Alpha = MathF.Max(0f, state.Alpha - Ai006FadePerTick);

        float dx = parentXPx - state.PositionXPx;
        float dy = parentYScreenPx - state.PositionYScreenPx;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        state.Rotation = MathF.Atan2(dy, dx) + MathF.PI / 2f;
        if (dist > 0.00001f)
        {
            float factor = (dist - Ai006LinkPx) / dist;
            state.PositionXPx += dx * factor;
            state.PositionYScreenPx += dy * factor;
        }
        if (dx < 0f)
            state.SpriteDirection = 1;
        else if (dx > 0f)
            state.SpriteDirection = -1;
        return state;
    }
}
