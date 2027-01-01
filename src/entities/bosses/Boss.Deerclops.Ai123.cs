using System;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla NPC 668 Deerclops AI_123 (NPC.cs 37210-37764) fixed-60Hz state
/// machine: fade charge/localAI3, Expert passive shadow hands/localAI2,
/// state-0 attack selection using the 32px-forward closest-point-on-target
/// rectangle geometry, per-state phase counters/sounds/projectile triggers,
/// go-home / teleport / despawn rules. 2D screen coordinates use +X right and
/// +Y down in vanilla pixels.
/// </summary>
public partial class Boss
{
    public const float Ai123Pixel = 0.03125f;
    public const float Ai123FadeRangePx = 450f;
    public const float Ai123FadeMax = 30f;
    public const float Ai123HomeTeleportRangePx = 1020f;
    public const float Ai123PlayerEscapeRangePx = 2400f;
    public const float Ai123GoHomePlayerZonePx = 480f;
    public const float Ai123ForwardSpikeRangePx = 120f;
    public const float Ai123BothSidesCloseCount = 2f;

    public struct Ai123State
    {
        public int State;             // ai[0]
        public float Timer;           // ai[1] in ticks
        public float CloseSpikeCount; // localAI[1]
        public float ShadowClock;     // localAI[2]
        public float FadeCharge;      // localAI[3]
        public float TimeLeftTicks;
    }

    public struct Ai123Context
    {
        public bool ExpertMode;
        public bool HomeSet;
        public bool TargetValid;
        public bool TargetAlive;
        public bool PlayerInSnow;
        public bool PlayerCanReceiveSlow;
        public float LifeFraction;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetWidthPx;
        public float TargetHeightPx;
        public float BossCenterXPx;
        public float BossCenterYPx;
        public float BossTopYPx;
        public float BossBottomYPx;
        public float BossVelocityXPxPerTick;
        public float BossVelocityYPxPerTick;
        public float DistanceBossCenterToHomePx;
        public float DistancePlayerToHomePx;
        public float HomePointYPx;
    }

    public struct Ai123Events
    {
        public bool Immune;
        public bool HaltMovement;
        public bool GoHome;
        public bool Scream;
        public bool SecondScream;
        public bool RubbleSound;
        public bool CameraPunchUp;
        public bool CameraPunchDown;
        public bool CameraPunchRandom;
        public bool SlowPulse;
        public bool TargetClosest;
        public bool SpawnShadowHandsAt30;
        public bool SpawnPassiveShadowHand;
        public int ForwardSpikeStart;
        public int ForwardSpikeEnd;
        public int BothSidesSpikeStart;
        public int BothSidesSpikeEnd;
        public int RubbleIndex;
        public bool TeleportHome;
        public bool Despawn;
        public bool ResetVelocityX;

        public void Reset()
        {
            Immune = false;
            HaltMovement = false;
            GoHome = false;
            Scream = false;
            SecondScream = false;
            RubbleSound = false;
            CameraPunchUp = false;
            CameraPunchDown = false;
            CameraPunchRandom = false;
            SlowPulse = false;
            TargetClosest = false;
            SpawnShadowHandsAt30 = false;
            SpawnPassiveShadowHand = false;
            ForwardSpikeStart = 0;
            ForwardSpikeEnd = 0;
            BothSidesSpikeStart = 0;
            BothSidesSpikeEnd = 0;
            RubbleIndex = -1;
            TeleportHome = false;
            Despawn = false;
            ResetVelocityX = false;
        }
    }

    private static float Ai123Distance(float x1, float y1, float x2, float y2)
    {
        float dx = x2 - x1;
        float dy = y2 - y1;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static bool Ai123ShouldRunAway(in Ai123Context ctx, bool isChasing)
    {
        if (!ctx.TargetValid)
            return true;
        if (!ctx.TargetAlive)
            return true;
        bool inSnowOrHome = ctx.PlayerInSnow ||
            ctx.DistancePlayerToHomePx <= Ai123GoHomePlayerZonePx;
        bool zoneSnow = ctx.PlayerInSnow || inSnowOrHome;
        // Vanilla: (player.dead || (!isChasing && !zoneSnow)) | (Distance(player.Center) >= 2400f)
        bool away = !ctx.TargetAlive ||
            (!isChasing && !zoneSnow) ||
            Ai123Distance(ctx.BossCenterXPx, ctx.BossCenterYPx,
                ctx.TargetCenterXPx, ctx.TargetCenterYPx) >=
                Ai123PlayerEscapeRangePx;
        return away;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_123_Deerclops.</summary>
    public static Ai123State StepDeerclopsAi123(Ai123State state,
        in Ai123Context ctx, ref Ai123Events events)
    {
        events.Reset();

        // localAI[3] fade charge (NPC.cs 37217-37224).
        float targetDistance = ctx.TargetValid
            ? Ai123Distance(ctx.BossCenterXPx, ctx.BossCenterYPx,
                ctx.TargetCenterXPx, ctx.TargetCenterYPx)
            : float.PositiveInfinity;
        bool far = targetDistance >= Ai123FadeRangePx;
        state.FadeCharge = Math.Clamp(state.FadeCharge + (far ? 1f : -1f),
            0f, Ai123FadeMax);
        events.Immune = state.FadeCharge >= Ai123FadeMax;

        // homeTile setup/timeLeft decrement (NPC.cs 37232-37244).
        if (ctx.HomeSet)
            state.TimeLeftTicks = MathF.Max(0f, state.TimeLeftTicks - 1f);

        // Expert passive shadow hands (NPC.cs 37248-37252, 37571-37589).
        if (ctx.ExpertMode)
        {
            float life = Math.Clamp(ctx.LifeFraction, 0f, 1f);
            int num = (int)(40f + 40f * life);
            state.ShadowClock += 1f;
            int num2 = (int)state.ShadowClock;
            if (num > 0 && num2 % num == 0)
            {
                int num3 = num2 / num;
                if (num2 / num >= 3)
                    state.ShadowClock = 0f;
                events.SpawnPassiveShadowHand = true;
            }
        }
        else
        {
            state.ShadowClock = 0f;
        }

        switch (state.State)
        {
            case -1:
                state.FadeCharge = -10f;
                break;
            case 0:
                {
                    if (Ai123ShouldRunAway(ctx, isChasing: true))
                    {
                        state.State = 6;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }
                    state.Timer += 1f;

                    // NPC.cs 37322-37381: 32px above boss Bottom -> closest point in target Hitbox.
                    float vectorX = ctx.BossCenterXPx;
                    float vectorY = ctx.BossBottomYPx - 32f;
                    float left = ctx.TargetCenterXPx - ctx.TargetWidthPx * 0.5f;
                    float right = ctx.TargetCenterXPx + ctx.TargetWidthPx * 0.5f;
                    float top = ctx.TargetCenterYPx - ctx.TargetHeightPx * 0.5f;
                    float bottom = ctx.TargetCenterYPx + ctx.TargetHeightPx * 0.5f;
                    float closestX = Math.Clamp(vectorX, left, right);
                    float closestY = Math.Clamp(vectorY, top, bottom);
                    float vx = closestX - vectorX;
                    float vy = closestY - vectorY;
                    float vLen = MathF.Sqrt(vx * vx + vy * vy);
                    bool flag4 = MathF.Abs(vx) >= MathF.Abs(vy) * 0.6f || vLen < 48f;
                    bool flag5 = vy <= 100f + ctx.TargetHeightPx && vy >= -200f;
                    bool grounded = MathF.Abs(ctx.BossVelocityYPxPerTick) < 0.0001f;
                    bool moving = MathF.Abs(ctx.BossVelocityXPxPerTick) >= 0.0001f;

                    bool flag6 = MathF.Abs(vx) < Ai123ForwardSpikeRangePx &&
                        flag5 && grounded && state.CloseSpikeCount >= Ai123BothSidesCloseCount;
                    if (flag6)
                    {
                        events.ResetVelocityX = true;
                        state.State = 4;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }

                    bool flag7 = MathF.Abs(vx) < Ai123ForwardSpikeRangePx &&
                        flag5 && grounded && flag4;
                    if (flag7)
                    {
                        events.ResetVelocityX = true;
                        state.State = 1;
                        state.Timer = 0f;
                        state.CloseSpikeCount += 1f;
                        break;
                    }

                    bool flag9 = grounded && moving && state.Timer >= 240f;
                    if (flag9)
                    {
                        events.ResetVelocityX = true;
                        state.State = 2;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }

                    bool flag11 = grounded && !moving && state.Timer >= 90f;
                    if (flag11)
                    {
                        events.ResetVelocityX = true;
                        state.State = 5;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }

                    // flag13: target player and player can receive Slow (buff 32).
                    bool flag14 = grounded && state.Timer >= 120f &&
                        ctx.PlayerCanReceiveSlow && MathF.Abs(vx) > 100f;
                    if (flag14)
                    {
                        events.ResetVelocityX = true;
                        state.State = 3;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                    }
                    break;
                }
            case 1:
                {
                    if (state.Timer == 0f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    const float num2 = 9f * 4f;
                    if (state.Timer >= num2)
                    {
                        if (state.Timer == num2)
                            events.CameraPunchUp = true;
                        int num5 = (int)state.Timer - (int)num2;
                        const int num6 = 4;
                        int num7 = num5 / num6 * num6;
                        int num8 = num7 + num6;
                        if (num5 % num6 != 0)
                            num8 = num7;
                        int start = num7;
                        int end = Math.Min(num8, 20);
                        if (end > start)
                        {
                            events.ForwardSpikeStart = start;
                            events.ForwardSpikeEnd = end;
                        }
                    }
                    if (state.Timer >= 80f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 2:
                {
                    if (state.Timer == 0f) events.Scream = true;
                    const int num11 = 4;
                    const int num12 = 8 * num11;
                    state.Timer += 1f;
                    if (state.Timer == num12 - 20f)
                        events.SecondScream = true;
                    if (state.Timer == num12)
                    {
                        events.RubbleSound = true;
                        events.CameraPunchDown = true;
                    }
                    events.HaltMovement = true;
                    if (state.Timer >= num12)
                    {
                        int num14 = (int)state.Timer - num12;
                        const int num13 = 20;
                        int num16 = num14; // num15 = 1: one whichOne index per tick
                        int num17 = num16 + 1;
                        if (num16 < num17 && num16 < num13)
                            events.RubbleIndex = num16;
                    }
                    if (state.Timer >= 60f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 3:
                {
                    if (state.Timer == 30f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    if ((int)state.Timer % 4 == 0 && state.Timer >= 28f)
                    {
                        events.CameraPunchRandom = true;
                        events.SlowPulse = true;
                    }
                    if (state.Timer == 30f) events.TargetClosest = true;
                    if (state.Timer >= 60f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 4:
                {
                    if (state.Timer == 0f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    const float num = 56f;
                    if (state.Timer >= num)
                    {
                        if (state.Timer == num) events.CameraPunchUp = true;
                        int num4 = (int)state.Timer - (int)num;
                        const int num5 = 2;
                        int num6 = num4 / num5 * num5;
                        int num7 = num6 + num5;
                        if (num4 % num5 != 0)
                            num7 = num6;
                        int start = num6;
                        int end = Math.Min(num7, 15);
                        if (end > start)
                        {
                            events.BothSidesSpikeStart = start;
                            events.BothSidesSpikeEnd = end;
                        }
                    }
                    if (state.Timer >= 90f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 5:
                {
                    if (state.Timer == 30f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    if ((int)state.Timer % 4 == 0 && state.Timer >= 28f)
                        events.CameraPunchRandom = true;
                    if (state.Timer == 30f)
                    {
                        events.TargetClosest = true;
                        events.SpawnShadowHandsAt30 = true;
                    }
                    if (state.Timer >= 60f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 6:
                {
                    if (!Ai123ShouldRunAway(ctx, isChasing: false))
                    {
                        state.State = 0;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }
                    if (state.TimeLeftTicks <= 0f)
                    {
                        state.State = 8;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                        break;
                    }
                    events.GoHome = true;
                    state.Timer += 1f;
                    bool flag2 = ctx.BossTopYPx > ctx.HomePointYPx + 1600f;
                    bool num4 = ctx.DistanceBossCenterToHomePx < 1020f;
                    float num5 = state.Timer % 600f;
                    if (num4 && num5 < 420f)
                        events.HaltMovement = true;
                    bool flag3 = false;
                    const int num6 = 300;
                    if (flag2 && state.Timer >= num6)
                        flag3 = true;
                    const int num7 = 1500;
                    if (!num4 && state.Timer >= num7)
                        flag3 = true;
                    if (flag3)
                    {
                        state.State = 7;
                        state.Timer = 0f;
                        state.CloseSpikeCount = 0f;
                    }
                    break;
                }
            case 7:
                {
                    if (state.Timer == 30f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    if ((int)state.Timer % 4 == 0 && state.Timer >= 28f)
                        events.CameraPunchRandom = true;
                    if (state.Timer == 40f)
                        events.TeleportHome = true;
                    if (state.Timer >= 60f)
                    {
                        state.State = 0;
                        state.Timer = 0f;
                    }
                    break;
                }
            case 8:
                {
                    if (state.Timer == 30f) events.Scream = true;
                    state.Timer += 1f;
                    events.HaltMovement = true;
                    if ((int)state.Timer % 4 == 0 && state.Timer >= 28f)
                        events.CameraPunchRandom = true;
                    if (state.Timer >= 40f)
                        events.Despawn = true;
                    break;
                }
        }
        return state;
    }
}
