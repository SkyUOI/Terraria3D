using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;
using Terraria3D.buffs;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_107_ImprovedWalkers (NPC.cs 53003-54237) for Old One's Army
/// ground enemies 552-557, 561-563 and 566-573.
/// Fixed-Z side-view mapping: screen X -> world X, screen Y down -> -Godot Y.
/// </summary>
public partial class OldOnesArmyEnemy
{
    public const float Ai107Pixel = 0.03125f;
    public const float Ai107GravityPx = 0.3f;
    public const float Ai107MaxFallPx = 10f;
    public const int Ai107FadeTicks = 60;
    public const int Ai107PortalSoundTick = 30;
    public const float Ai107AlphaStep = 5f;
    public const int Ai107TurnTicks = 30;
    public const int Ai107SkeletonSpawnTicks = 120;

    public static bool IsAi107GroundNpc(int npcId) => npcId is
        552 or 553 or 554 or 555 or 556 or 557 or
        561 or 562 or 563 or 566 or 567 or 568 or 569 or
        570 or 571 or 572 or 573;

    public static bool IsAi107PortalType(int npcId) =>
        IsAi107GroundNpc(npcId) && npcId is not (566 or 567);

    public static float Ai107WidthPx(int npcId) => npcId switch
    {
        561 or 562 or 563 => 26f,
        570 or 571 => 42f,
        _ => 18f,
    };

    public static float Ai107HeightPx(int npcId) => npcId switch
    {
        561 or 562 or 563 => 52f,
        570 or 571 => 58f,
        _ => 40f,
    };

    public static int ResolveAi107ScaledDamage(int classicDamage, string? difficulty)
    {
        float scale = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" => 3f,
            "Legendary" => 5.3333335f,
            _ => 1f,
        };
        return (int)(classicDamage * scale);
    }

    public static int ResolveAi107ProjectileDamage(int classic, int expert,
        string? difficulty) => difficulty switch
        {
            "Expert" or "Master" or "Legendary" => expert,
            _ => classic,
        };

    public struct Ai107GroundState
    {
        public float PositionXPx;
        public float PositionYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int Direction;
        public int DirectionY;
        public int SpriteDirection;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
        public float LocalAi2;
        public float LocalAi3;
        public float Alpha;
        public float WidthPx;
        public float HeightPx;
        public bool NoGravity;
        public bool NoTileCollide;
        public bool DontTakeDamage;
    }

    public struct Ai107GroundContext
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetWidthPx;
        public float TargetHeightPx;
        public bool CanHitCenter;
        public bool CanHitBox;
        public bool CanHitBoxLine;
        public bool OnGround;
        public bool BlockedX;
        public bool PortalBoxSolid;
        public bool JustHit;
        public bool Confused;
    }

    public struct Ai107GroundEvents
    {
        public bool PortalSoundAt30;
        public int FadeDustIterations;
        public bool RoarSound;
        public bool JavelinAttackSound;
        public bool BomberThrowSound;
        public bool DrakinShotSound;
        public bool DrakinBreathInSound;
        public bool KoboldIgniteSound;
        public bool KoboldLoopSoundsStart;
        public bool KoboldChargeDustFlame;
        public bool KoboldChargeDustFire;
        public bool KoboldExplosionTick;
        public bool KoboldExplosionDust;
        public bool KoboldExplosionSound;
        public bool KoboldExplosionFinished;
        public bool WitherAuraPulseSound;
        public bool WitherPulseDust;
        public bool WitherAuraParticle;
        public bool WitherAuraDebuffTick;
        public bool WitherHeal;
        public bool SkeletonDust;
        public bool SkeletonGore;
        public bool AttackStarted;
        public string AttackName;
        public bool PortalTeleport;
        public bool ProjectileFired;
        public int ProjectileId;
        public float ProjectileOriginXPx;
        public float ProjectileOriginYPx;
        public float ProjectileVelocityXPx;
        public float ProjectileVelocityYPx;
        public int ProjectileDamageClassic;
        public int ProjectileDamageExpert;

        public void Reset()
        {
            PortalSoundAt30 = false;
            FadeDustIterations = 0;
            RoarSound = false;
            JavelinAttackSound = false;
            BomberThrowSound = false;
            DrakinShotSound = false;
            DrakinBreathInSound = false;
            KoboldIgniteSound = false;
            KoboldLoopSoundsStart = false;
            KoboldChargeDustFlame = false;
            KoboldChargeDustFire = false;
            KoboldExplosionTick = false;
            KoboldExplosionDust = false;
            KoboldExplosionSound = false;
            KoboldExplosionFinished = false;
            WitherAuraPulseSound = false;
            WitherPulseDust = false;
            WitherAuraParticle = false;
            WitherAuraDebuffTick = false;
            WitherHeal = false;
            SkeletonDust = false;
            SkeletonGore = false;
            AttackStarted = false;
            AttackName = string.Empty;
            PortalTeleport = false;
            ProjectileFired = false;
            ProjectileId = 0;
            ProjectileOriginXPx = 0f;
            ProjectileOriginYPx = 0f;
            ProjectileVelocityXPx = 0f;
            ProjectileVelocityYPx = 0f;
            ProjectileDamageClassic = 0;
            ProjectileDamageExpert = 0;
        }
    }

    public delegate int Ai107NextInt(int minInclusive, int maxExclusive);
    public delegate float Ai107NextFloat();

    public static float Ai107StateCenterXPx(in Ai107GroundState state) =>
        state.PositionXPx + state.WidthPx * 0.5f;
    public static float Ai107StateCenterYPx(in Ai107GroundState state) =>
        state.PositionYPx + state.HeightPx * 0.5f;

    private static float Ai107SafeNormalizeX(float x, float y,
        float fallbackX, float fallbackY, out float nx, out float ny)
    {
        float len = MathF.Sqrt(x * x + y * y);
        if (len <= 0.000001f || float.IsNaN(len))
        {
            nx = fallbackX;
            ny = fallbackY;
            return 0f;
        }
        nx = x / len;
        ny = y / len;
        return len;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_107 for ground DD2 enemies.</summary>
    public static Ai107GroundState StepAi107Ground(int npcId,
        Ai107GroundState state, in Ai107GroundContext ctx,
        Ai107NextInt nextInt, Ai107NextFloat nextFloat,
        ref Ai107GroundEvents events)
    {
        events.Reset();
        if (!IsAi107GroundNpc(npcId)) return state;
        if (state.Direction == 0) state.Direction = 1;
        if (state.DirectionY == 0) state.DirectionY = 1;
        if (state.WidthPx <= 0f) state.WidthPx = Ai107WidthPx(npcId);
        if (state.HeightPx <= 0f) state.HeightPx = Ai107HeightPx(npcId);
        if (ctx.OnGround && state.VelocityYPx >= 0f)
            state.VelocityYPx = 0f;

        float width = state.WidthPx;
        float height = state.HeightPx;
        float centerX = Ai107StateCenterXPx(state);
        float centerY = Ai107StateCenterYPx(state);
        float dxTarget = ctx.TargetAlive ? ctx.TargetCenterXPx - centerX : 0f;
        float dyTarget = ctx.TargetAlive ? ctx.TargetCenterYPx - centerY : 0f;
        float targetDistance = ctx.TargetAlive
            ? MathF.Sqrt(dxTarget * dxTarget + dyTarget * dyTarget) : 0f;
        float targetW = ctx.TargetWidthPx > 0f ? ctx.TargetWidthPx : 20f;
        float targetH = ctx.TargetHeightPx > 0f ? ctx.TargetHeightPx : 42f;
        float targetPosX = ctx.TargetCenterXPx - targetW * 0.5f;
        float targetPosY = ctx.TargetCenterYPx - targetH * 0.5f;
        bool targetIntersects = ctx.TargetAlive &&
            state.PositionXPx < targetPosX + targetW &&
            state.PositionXPx + width > targetPosX &&
            state.PositionYPx < targetPosY + targetH &&
            state.PositionYPx + height > targetPosY;

        bool flag = state.VelocityXPx == 0f && state.VelocityYPx == 0f &&
            !ctx.JustHit;
        bool flag2 = false;
        bool flag5 = false;
        float num4 = 40f;
        int num5 = 30;
        int num6 = 0;
        bool flag6 = false;
        bool flag7 = true;
        float num7 = 0.9f;
        bool flag12 = false;
        bool flag15 = true;
        int num8 = 70;
        int num9 = num8 / 2;
        float num10 = 11f;
        float vectorX = 0f;
        float vectorY = 0f;
        int num12 = 81;
        float num13 = 700f;
        float num14 = 0f;
        float num15 = 0.1f;
        float num16 = 0.5f;
        int num17 = 1;
        float num18 = 1f;
        bool flag16 = false;
        float num19 = 30f;
        float num20 = 0f;
        bool flag18 = true;
        int num21 = Ai107TurnTicks;
        bool flag20 = false;
        bool flag21 = false;
        bool flag22 = false;
        int num22 = 0;
        bool flag24 = false;
        float num23 = 1f;
        float num24 = 0.07f;
        float num25 = 0.8f;
        int num27 = 1;
        int projClassicDamage = 0;
        int projExpertDamage = 0;

        bool flag29 = IsAi107PortalType(npcId);
        bool flag30 = true;
        bool aiReturn = false;

        if (flag29 && ctx.TargetAlive)
        {
            bool facing = state.Direction == (int)MathF.Sign(dxTarget) ||
                (state.NoGravity && targetDistance > 50f &&
                 centerY > ctx.TargetCenterYPx);
            flag2 = !ctx.CanHitCenter && facing;
        }
        flag2 &= state.Ai0 <= 0f;
        if (flag2)
        {
            if (state.VelocityYPx == 0f || MathF.Abs(dyTarget) > 800f)
            {
                state.NoGravity = true;
                state.NoTileCollide = true;
            }
        }
        else
        {
            state.NoGravity = false;
            state.NoTileCollide = false;
        }

        switch (npcId)
        {
            case 552:
            case 553:
            case 554:
                num22 = 1000;
                flag5 = true;
                flag21 = true;
                if (npcId == 553)
                {
                    num24 += 0.01f;
                    num23 += 0.2f;
                }
                if (npcId == 554)
                {
                    num24 += 0.02f;
                    num23 += 0.4f;
                }
                if (!(state.LocalAi3 >= 60f))
                    num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                break;
            case 570:
            case 571:
                flag21 = true;
                flag24 = true;
                flag12 = true;
                flag15 = state.Ai1 > 40f;
                num8 = 60;
                num9 = 40;
                if (npcId == 571 && state.Ai1 > 10f && state.Ai1 <= 40f &&
                    (int)state.Ai1 % 6 == 0)
                    num9 = (int)state.Ai1 - 1;
                if (npcId == 570 && state.Ai1 > 10f && state.Ai1 <= 40f &&
                    (int)state.Ai1 % 9 == 0)
                    num9 = (int)state.Ai1 - 1;
                num12 = 671;
                vectorX += 22f * state.Direction;
                num15 = 0.15f;
                num16 = 1.5f;
                num13 = 600f;
                num10 = 13f;
                num17 = 1;
                num18 = 0f;
                if (npcId == 570) num16 = 2.5f;
                projClassicDamage = npcId == 571 ? 60 : 35;
                projExpertDamage = npcId == 571 ? 45 : 25;
                num23 = 0.77f;
                if (state.Ai0 > 0f)
                {
                    if (state.Ai1 == 40f)
                        events.DrakinShotSound = true;
                    else if (state.Ai1 == 60f)
                        events.DrakinBreathInSound = true;
                }
                if (!(state.LocalAi3 >= 60f))
                {
                    num13 = 1f;
                    num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                }
                break;
            case 572:
            case 573:
                if (state.LocalAi3 == 0f)
                {
                    state.LocalAi0 = 0f;
                    state.LocalAi1 = 0f;
                }
                flag21 = true;
                if (state.Ai1 == 2f)
                {
                    events.KoboldExplosionTick = true;
                    events.KoboldExplosionDust = true;
                    state.WidthPx = 192f;
                    state.HeightPx = 192f;
                    state.PositionXPx = centerX - 96f;
                    state.PositionYPx = centerY - 96f;
                    state.VelocityXPx = 0f;
                    state.VelocityYPx = 0f;
                    state.Alpha = 255f;
                    state.Ai0 += 1f;
                    if (state.Ai0 >= 3f)
                    {
                        events.KoboldExplosionSound = true;
                        events.KoboldExplosionFinished = true;
                    }
                    aiReturn = true;
                    break;
                }
                if (state.Ai0 > 0f && state.Ai1 == 0f)
                {
                    if (state.LocalAi0 <= 0f)
                    {
                        state.LocalAi0 = 1f;
                        events.KoboldIgniteSound = true;
                    }
                    state.LocalAi2 += 1f;
                    if (state.LocalAi2 == 30f)
                    {
                        state.LocalAi0 = 2f;
                        events.KoboldLoopSoundsStart = true;
                    }
                }
                if (state.Ai0 > 0f && state.Ai1 == 1f)
                {
                    state.Ai0 = 0f;
                    state.Ai1 = 2f;
                    aiReturn = true;
                    break;
                }
                num23 = 0.88f;
                if (state.Ai0 == 1f)
                    state.Ai1 = 1f;
                if (state.Ai0 == 0f && state.Ai1 == 1f)
                {
                    if (state.LocalAi0 < 2f)
                    {
                        state.LocalAi0 = 2f;
                        events.KoboldLoopSoundsStart = true;
                    }
                }
                if (state.Ai1 > 0f && state.Ai0 == 0f)
                {
                    flag5 = true;
                    num5 = 40;
                    num4 = 64f;
                    num24 = 0.3f;
                    num23 = 4f;
                    if (nextInt(0, 6) == 0)
                        events.KoboldChargeDustFlame = true;
                    if (nextInt(0, 12) == 0)
                        events.KoboldChargeDustFire = true;
                }
                else
                {
                    flag5 = true;
                    num5 = 40;
                    num4 = 700f;
                }
                if (!(state.LocalAi3 >= 60f))
                    num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                break;
            case 568:
            case 569:
                num5 = 110;
                num24 = 0.16f;
                num25 = 0.7f;
                num23 = 1.4f;
                flag5 = true;
                num4 = 600f;
                flag21 = true;
                if (!(state.LocalAi3 >= 60f))
                    num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                if (state.Ai0 == 0f)
                    state.LocalAi1 = 0f;
                if (state.Ai0 == 1f)
                {
                    if (state.LocalAi1 == 0f)
                    {
                        state.LocalAi1 = 1f;
                        events.WitherAuraPulseSound = true;
                    }
                    state.Ai0 += 1f;
                    if (nextInt(0, 10) == 0)
                        events.WitherPulseDust = true;
                    state.LocalAi0 += 1f;
                    if (state.LocalAi0 > 60f && nextInt(0, 10) == 0)
                        events.WitherAuraParticle = true;
                    events.WitherAuraDebuffTick = true;
                    if (state.Ai1 > 0f)
                        state.Ai1 -= 1f;
                    if (state.Ai1 <= 0f)
                    {
                        state.Ai1 = 60f;
                        events.WitherHeal = true;
                    }
                }
                break;
            case 561:
            case 562:
            case 563:
                {
                    bool num36 = state.LocalAi3 >= 60f;
                    if (state.Ai1 == 82f)
                    {
                        events.JavelinAttackSound = true;
                        num22 = 7;
                    }
                    flag21 = true;
                    flag24 = true;
                    flag12 = true;
                    flag15 = state.Ai1 > 82f;
                    num8 = 90;
                    num9 = 82;
                    num12 = npcId == 563 ? 685 : 662;
                    vectorY -= 14f;
                    num15 = 0f;
                    num16 = 0.5f;
                    num13 = 600f;
                    num10 = 13f;
                    if (!num36)
                    {
                        num13 = 1f;
                        num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                    }
                    if (npcId == 561)
                    {
                        num23 = 0.88f;
                        num16 = 0.6f;
                        projClassicDamage = 15;
                        projExpertDamage = 10;
                        num10 = 11.5f;
                        num13 -= 100f;
                    }
                    if (npcId == 562)
                    {
                        num23 = 0.94f;
                        num16 = 0.5f;
                        projClassicDamage = 30;
                        projExpertDamage = 20;
                        num10 = 12.2f;
                        num13 -= 50f;
                    }
                    if (npcId == 563)
                    {
                        num23 = 1f;
                        num16 = 0.4f;
                        projClassicDamage = 45;
                        projExpertDamage = 30;
                    }
                    break;
                }
            case 555:
            case 556:
            case 557:
                {
                    num22 = 800;
                    bool num33 = state.LocalAi3 >= 60f;
                    flag21 = true;
                    flag24 = true;
                    flag12 = true;
                    flag15 = state.Ai1 > 18f;
                    num8 = 42;
                    num9 = 18;
                    num12 = 681;
                    vectorY -= 14f;
                    num15 = 0.4f;
                    num16 = 0.5f;
                    num13 = 280f;
                    num10 = 6f;
                    if (!num33)
                    {
                        num13 = 1f;
                        num24 = 0.01f + state.LocalAi3 / 60f * 0.05f;
                    }
                    if (npcId == 555)
                    {
                        num23 = 0.88f;
                        num16 = 0.6f;
                        projClassicDamage = 20;
                        projExpertDamage = 15;
                    }
                    if (npcId == 556)
                    {
                        num23 = 0.88f;
                        num16 = 0.6f;
                        projClassicDamage = 30;
                        projExpertDamage = 25;
                    }
                    if (npcId == 557)
                    {
                        num23 = 1.12f;
                        num16 = 0.4f;
                        projClassicDamage = 40;
                        projExpertDamage = 35;
                    }
                    if (state.Ai1 == (float)num9)
                        events.BomberThrowSound = true;
                    break;
                }
            case 566:
            case 567:
                {
                    flag21 = true;
                    bool num43 = state.LocalAi3 >= 120f;
                    if (!num43)
                        num24 = 0f;
                    if (num43)
                    {
                        state.DontTakeDamage = false;
                        break;
                    }
                    state.DontTakeDamage = true;
                    state.VelocityXPx = 0f;
                    flag24 = true;
                    flag20 = true;
                    state.Ai3 = 0f;
                    if (state.LocalAi3 == 0f)
                        state.Alpha = 255f;
                    state.LocalAi3 += 1f;
                    float num44 = state.LocalAi3;
                    if (num44 >= 110f)
                    {
                        state.Alpha -= 26f;
                        if (state.Alpha < 0f) state.Alpha = 0f;
                    }
                    if (num44 >= 100f && ((int)num44 % 4) == 0)
                        events.SkeletonDust = true;
                    else if (num44 >= 10f && ((int)num44 % 5) == 0)
                        events.SkeletonDust = true;
                    if (num44 > 100f && ((int)num44 % 4) == 0)
                        events.SkeletonGore = true;
                    break;
                }
        }

        if (!aiReturn)
        {
            if (flag29)
            {
                if (state.LocalAi3 == 0f)
                    state.Alpha = 255f;
                if (state.LocalAi3 == 30f)
                    events.PortalSoundAt30 = true;
                if (state.LocalAi3 < 60f)
                {
                    state.LocalAi3 += 1f;
                    state.Alpha -= 5f;
                    if (state.Alpha < 0f) state.Alpha = 0f;
                    events.FadeDustIterations = (int)state.LocalAi3 / 10;
                }
            }

            if ((flag12 || flag5) && state.Ai0 > 0f)
                flag18 = false;
            if (flag12 && state.Ai1 > 0f)
                flag22 = true;
            if (flag5 && state.Ai0 > 0f)
                flag22 = true;

            if (flag5)
            {
                if (state.Ai0 < 0f)
                {
                    state.Ai0 += 1f;
                    flag = false;
                }
                if (state.Ai0 == 0f && (state.VelocityYPx == 0f || flag6) &&
                    ctx.TargetAlive &&
                    (ctx.CanHitBox || ctx.CanHitBoxLine) &&
                    targetDistance < num4)
                {
                    state.Ai0 = num5;
                    events.AttackStarted = true;
                    events.AttackName = npcId is 552 or 553 or 554
                        ? "GoblinMelee"
                        : npcId is 568 or 569 ? "WitherAura"
                        : npcId is 572 or 573 ? "Ignite"
                        : string.Empty;
                }
                if (state.Ai0 > 0f)
                {
                    state.SpriteDirection = state.Direction * num27;
                    if (flag7)
                    {
                        state.VelocityXPx *= num7;
                        flag24 = true;
                        flag20 = true;
                        state.Ai3 = 0f;
                    }
                    state.Ai0 -= 1f;
                    if (state.Ai0 == 0f)
                        state.Ai0 = -num6;
                }
            }

            if (!aiReturn && flag18)
            {
                bool flag19 = state.VelocityYPx == 0f &&
                    state.VelocityXPx * state.Direction < 0f;
                if (ctx.BlockedX || state.Ai3 >= num21 || flag19)
                    state.Ai3 += 1f;
                else if (MathF.Abs(state.VelocityXPx) > 0.9f && state.Ai3 > 0f)
                    state.Ai3 -= 1f;
                if (state.Ai3 > num21 * 10)
                    state.Ai3 = 0f;
                if (ctx.JustHit && !flag30)
                    state.Ai3 = 0f;
                if (targetIntersects)
                    state.Ai3 = 0f;
                if (state.Ai3 == num21)
                {
                    state.NoGravity = true;
                    state.NoTileCollide = true;
                    state.PositionXPx += state.Direction * width * 2f;
                    events.PortalTeleport = true;
                    aiReturn = true;
                }
            }


            if (!aiReturn)
            {
                if (!flag20)
                {
                    if (state.Ai3 < num21 && flag21)
                    {
                        if (num22 > 0 && nextInt(0, num22) == 0)
                            events.RoarSound = true;
                        if (ctx.TargetAlive)
                        {
                            state.Direction = ctx.TargetCenterXPx >= centerX ? 1 : -1;
                            state.DirectionY = ctx.TargetCenterYPx >= centerY ? 1 : -1;
                        }
                    }
                    else if (!flag22)
                    {
                        if (state.VelocityXPx == 0f)
                        {
                            if (state.VelocityYPx == 0f)
                            {
                                state.Ai2 += 1f;
                                if (state.Ai2 >= 2f)
                                {
                                    state.Direction *= -1;
                                    state.SpriteDirection = state.Direction * num27;
                                    state.Ai2 = 0f;
                                }
                            }
                        }
                        else if (state.Ai2 != 0f)
                        {
                            state.Ai2 = 0f;
                        }
                        if (state.Direction == 0)
                            state.Direction = 1;
                    }
                }

                if (!flag24)
                {
                    if (state.VelocityXPx < -num23 || state.VelocityXPx > num23)
                    {
                        if (state.VelocityYPx == 0f)
                        {
                            state.VelocityXPx *= num25;
                            state.VelocityYPx *= num25;
                        }
                    }
                    else if ((state.VelocityXPx < num23 && state.Direction == 1) ||
                             (state.VelocityXPx > -num23 && state.Direction == -1))
                    {
                        state.VelocityXPx = Math.Clamp(
                            state.VelocityXPx + num24 * state.Direction,
                            -num23, num23);
                    }
                }

                if (flag12)
                {
                    if (ctx.Confused)
                    {
                        state.Ai0 = 0f;
                    }
                    else
                    {
                        if (state.Ai1 > 0f)
                            state.Ai1 -= 1f;
                        if (ctx.JustHit)
                        {
                            state.Ai1 = num19;
                            state.Ai0 = 0f;
                        }
                        if (state.Ai0 > 0f)
                        {
                            if (state.Ai1 == (float)num9)
                            {
                                float vector8X = centerX + vectorX;
                                float vector8Y = centerY + vectorY;
                                float v2x = ctx.TargetCenterXPx - vector8X;
                                float v2y = ctx.TargetCenterYPx - vector8Y;
                                v2y -= MathF.Abs(v2x) * num15;
                                Ai107SafeNormalizeX(v2x, v2y, 0f, -1f,
                                    out float n2x, out float n2y);
                                float vector9X = n2x * num10;
                                float vector9Y = n2y * num10;
                                for (int i = 0; i < num17; i++)
                                {
                                    float randX = nextFloat() * num16 * 2f - num16;
                                    float randY = nextFloat() * num16 * 2f - num16;
                                    float shotVx = vector9X + randX;
                                    float shotVy = vector9Y + randY;
                                    events.ProjectileFired = true;
                                    events.ProjectileId = num12;
                                    events.ProjectileOriginXPx =
                                        vector8X + shotVx * num18;
                                    events.ProjectileOriginYPx =
                                        vector8Y + shotVy * num18;
                                    events.ProjectileVelocityXPx = shotVx;
                                    events.ProjectileVelocityYPx = shotVy;
                                    events.ProjectileDamageClassic = projClassicDamage;
                                    events.ProjectileDamageExpert = projExpertDamage;
                                }
                                if (MathF.Abs(vector9Y) >
                                    MathF.Abs(vector9X) * 2f)
                                    state.Ai0 = vector9Y > 0f ? 1 : 5;
                                else if (MathF.Abs(vector9X) >
                                    MathF.Abs(vector9Y) * 2f)
                                    state.Ai0 = 3f;
                                else
                                    state.Ai0 = vector9Y > 0f ? 2 : 4;
                                if (flag16)
                                    state.Direction = vector9X > 0f ? 1 : -1;
                            }
                            bool flag33 = true;
                            if ((state.VelocityYPx != 0f) || state.Ai1 <= 0f)
                            {
                                bool flag34 = num20 != 0f && state.Ai1 <= 0f;
                                state.Ai0 = 0f;
                                state.Ai1 = flag34 ? num20 : 0f;
                            }
                            else if (!flag33)
                            {
                                state.VelocityXPx *= 0.9f;
                                state.SpriteDirection = state.Direction * num27;
                            }
                            else
                            {
                                state.VelocityXPx *= 0.9f;
                                state.SpriteDirection = state.Direction * num27;
                            }
                        }
                        if (state.Ai0 <= 0f && state.VelocityYPx == 0f &&
                            state.Ai1 <= 0f && ctx.TargetAlive &&
                            ctx.CanHitBox)
                        {
                            float v12x = ctx.TargetCenterXPx - centerX;
                            float v12y = ctx.TargetCenterYPx - centerY;
                            if (MathF.Sqrt(v12x * v12x + v12y * v12y) < num13)
                            {
                                state.VelocityXPx *= 0.5f;
                                state.Ai0 = 3f;
                                state.Ai1 = num8;
                                if (MathF.Abs(v12y) > MathF.Abs(v12x) * 2f)
                                    state.Ai0 = v12y > 0f ? 1 : 5;
                                else if (MathF.Abs(v12x) > MathF.Abs(v12y) * 2f)
                                    state.Ai0 = 3;
                                else
                                    state.Ai0 = v12y > 0f ? 2 : 4;
                                if (flag16)
                                    state.Direction = v12x > 0f ? 1 : -1;
                                events.AttackStarted = true;
                                events.AttackName = npcId is 555 or 556 or 557
                                    ? "BombeThrow"
                                    : npcId is 561 or 562 or 563 ? "JavelinThrow"
                                    : "DrakinBreathShot";
                            }
                        }
                        if (state.Ai0 <= 0f)
                        {
                            bool flag35 = targetDistance < num14;
                            if (flag35 && ctx.CanHitBoxLine)
                                state.Ai3 = 0f;
                            if (state.VelocityXPx < -num23 ||
                                state.VelocityXPx > num23 || flag35)
                            {
                                if (state.VelocityYPx == 0f)
                                    state.VelocityXPx *= num25;
                            }
                            else if ((state.VelocityXPx < num23 &&
                                      state.Direction == 1) ||
                                     (state.VelocityXPx > -num23 &&
                                      state.Direction == -1))
                            {
                                state.VelocityXPx = Math.Clamp(
                                    state.VelocityXPx + num24 * state.Direction,
                                    -num23, num23);
                            }
                        }
                    }
                }

            }

            if (!aiReturn && flag2 && state.NoTileCollide)
            {
                if (flag29)
                {
                    if (state.Alpha < 60f)
                        state.Alpha += 20f;
                    state.LocalAi3 = 40f;
                }
                bool num70 = state.VelocityYPx == 0f;
                if (MathF.Abs(centerX - ctx.TargetCenterXPx) > 200f)
                {
                    state.Direction = state.SpriteDirection =
                        ctx.TargetCenterXPx > centerX ? 1 : -1;
                    state.VelocityXPx += (state.Direction - state.VelocityXPx) * 0.05f;
                }
                bool flag40 = false;
                if (ctx.TargetAlive &&
                    state.PositionYPx + height < targetPosY + targetH - 16f)
                    flag40 = true;
                if (flag40)
                {
                    state.VelocityYPx += 0.5f;
                }
                else if (ctx.PortalBoxSolid ||
                         (ctx.TargetAlive &&
                          (ctx.TargetCenterYPx - centerY < -100f ||
                           (ctx.TargetCenterYPx - centerY < 10f &&
                            MathF.Abs(ctx.TargetCenterXPx - centerX) < 60f))))
                {
                    if (state.VelocityYPx > 0f) state.VelocityYPx = 0f;
                    if (state.VelocityYPx > -0.2f) state.VelocityYPx -= 0.025f;
                    else state.VelocityYPx -= 0.2f;
                    if (state.VelocityYPx < -4f) state.VelocityYPx = -4f;
                }
                else
                {
                    if (state.VelocityYPx < 0f) state.VelocityYPx = 0f;
                    if (state.VelocityYPx < 0.1f) state.VelocityYPx += 0.025f;
                    else state.VelocityYPx += 0.5f;
                }
                if (state.VelocityYPx > 10f) state.VelocityYPx = 10f;
                if (num70) state.VelocityYPx = 0f;
            }
        }

        if (!state.NoGravity)
        {
            if (!(ctx.OnGround && state.VelocityYPx >= 0f))
            {
                state.VelocityYPx += Ai107GravityPx;
                if (state.VelocityYPx > Ai107MaxFallPx)
                    state.VelocityYPx = Ai107MaxFallPx;
            }
        }
        state.PositionXPx += state.VelocityXPx;
        state.PositionYPx += state.VelocityYPx;
        state.Rotation = 0f;
        return state;
    }

    private Main? Ai107Main() =>
        Player?.MainScene ?? GetTree()?.CurrentScene as Main;

    private bool _ai107Active;
    private Ai107GroundState _ai107GroundState;
    private Ai107GroundEvents _ai107GroundEvents;
    private float _ai107Accumulator;
    private float _ai107AnchorZ;
    private bool _ai107JustHit;
    private bool _ai107OnGround;
    private bool _ai107BlockedX;
    private bool _ai107BomberThrowSoundPlayedAtFire;
    private bool _ai107JavelinAttackSoundPlayedAtFire;
    private bool _ai107KoboldDamageApplied;

    public bool IsAi107Ground => _ai107Active;
    public Ai107GroundState Ai107Snapshot => _ai107GroundState;
    public float Ai107CenterXPx => Ai107StateCenterXPx(_ai107GroundState);
    public float Ai107CenterYPx => Ai107StateCenterYPx(_ai107GroundState);
    public float Ai107VelocityXPx => _ai107GroundState.VelocityXPx;
    public float Ai107VelocityYPx => _ai107GroundState.VelocityYPx;
    public float Ai107Ai0 => _ai107GroundState.Ai0;
    public float Ai107Ai1 => _ai107GroundState.Ai1;
    public float Ai107LocalAi0 => _ai107GroundState.LocalAi0;
    public float Ai107LocalAi2 => _ai107GroundState.LocalAi2;
    public float Ai107LocalAi3 => _ai107GroundState.LocalAi3;
    public float Ai107Alpha => _ai107GroundState.Alpha;
    public int Ai107TicksProcessed { get; private set; }
    public int Ai107PortalSoundCount { get; private set; }
    public int Ai107ProjectilesSpawned { get; private set; }
    public int Ai107HealCount { get; private set; }
    public int Ai107LastProjectileId { get; private set; }
    public int Ai107LastProjectileDamage { get; private set; }
    public float Ai107LastProjectileOriginXPx { get; private set; }
    public float Ai107LastProjectileOriginYPx { get; private set; }
    public float Ai107LastProjectileVelocityXPx { get; private set; }
    public float Ai107LastProjectileVelocityYPx { get; private set; }
    private bool IsAi107IgnitingState =>
        _ai107Active && _ai107GroundState.Ai1 == 0f && _ai107GroundState.Ai0 > 0f;

    private void InitializeAi107Ground(Vector3 worldPos)
    {
        _ai107Active = IsAi107GroundNpc(NpcId);
        if (!_ai107Active) return;
        float w = Ai107WidthPx(NpcId);
        float h = Ai107HeightPx(NpcId);
        bool skeleton = NpcId is 566 or 567;
        _ai107GroundState = new Ai107GroundState
        {
            PositionXPx = worldPos.X / Ai107Pixel - w * 0.5f,
            PositionYPx = -worldPos.Y / Ai107Pixel - h * 0.5f,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
            Rotation = 0f,
            Direction = 1,
            DirectionY = 1,
            SpriteDirection = 1,
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            LocalAi2 = 0f,
            LocalAi3 = 0f,
            Alpha = 255f,
            WidthPx = w,
            HeightPx = h,
            NoGravity = false,
            NoTileCollide = false,
            DontTakeDamage = skeleton,
        };
        _ai107AnchorZ = worldPos.Z;
        _ai107Accumulator = 0f;
        Ai107TicksProcessed = 0;
        Ai107PortalSoundCount = 0;
        Ai107ProjectilesSpawned = 0;
        Ai107HealCount = 0;
        Ai107LastProjectileId = 0;
        Ai107LastProjectileDamage = 0;
        _ai107JustHit = false;
        _ai107OnGround = false;
        _ai107BlockedX = false;
        _ai107BomberThrowSoundPlayedAtFire = false;
        _ai107JavelinAttackSoundPlayedAtFire = false;
        _ai107KoboldDamageApplied = false;
        DamageImmune = skeleton;
        ScanAi107Target(out float tx, out float ty, out bool alive);
        if (alive)
        {
            float cx = Ai107StateCenterXPx(_ai107GroundState);
            _ai107GroundState.Direction = tx >= cx ? 1 : -1;
            _ai107GroundState.DirectionY = ty >= Ai107StateCenterYPx(_ai107GroundState)
                ? 1 : -1;
            _ai107GroundState.SpriteDirection = _ai107GroundState.Direction;
        }
        SettleAi107OnTerrain();
    }

    private Vector3 Ai107PixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai107Pixel, -yScreenPx * Ai107Pixel, _ai107AnchorZ);

    private bool Ai107BoxSolidAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx, float widthPx, float heightPx)
    {
        Vector3 center = Ai107PixelToWorld(centerXPx, centerYPx);
        Vector3 local = terrain.ToLocal(center);
        float halfW = widthPx * Ai107Pixel * 0.5f / Constants.BlockSize;
        float halfH = heightPx * Ai107Pixel * 0.5f / Constants.BlockSize;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int z = Mathf.FloorToInt(local.Z);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                if (Blocks.IsSolidModel((int)tool.GetVoxel(
                    new Vector3I(x, y, z))))
                    return true;
        return false;
    }

    private bool Ai107SupportAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx, float widthPx, float heightPx) =>
        Ai107BoxSolidAt(tool, terrain, centerXPx, centerYPx + 2f,
            widthPx, heightPx);

    private void SettleAi107OnTerrain()
    {
        var terrain = Ai107Main()?.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        float cx = Ai107StateCenterXPx(_ai107GroundState);
        float cy = Ai107StateCenterYPx(_ai107GroundState);
        float w = _ai107GroundState.WidthPx;
        float h = _ai107GroundState.HeightPx;
        int guard = 0;
        while (Ai107BoxSolidAt(tool, terrain, cx, cy, w, h) && guard++ < 200)
        {
            cy -= 4f;
            _ai107GroundState.PositionYPx -= 4f;
        }
        _ai107OnGround = Ai107SupportAt(tool, terrain, cx, cy, w, h);
        GlobalPosition = Ai107PixelToWorld(cx, cy);
    }

    private void ScanAi107Target(out float bestXPx, out float bestYPx,
        out bool found)
    {
        float cx = Ai107StateCenterXPx(_ai107GroundState);
        float cy = Ai107StateCenterYPx(_ai107GroundState);
        float bestDistSq = float.MaxValue;
        bestXPx = cx;
        bestYPx = cy;
        found = false;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            {
                if (node is not Node3D crystal ||
                    !GodotObject.IsInstanceValid(crystal) ||
                    crystal.IsQueuedForDeletion())
                    continue;
                if (crystal is EterniaCrystal ec && ec.IsDead)
                    continue;
                Vector3 world = crystal.GlobalPosition + Vector3.Up * 0.85f;
                float tx = world.X / Ai107Pixel;
                float ty = -world.Y / Ai107Pixel;
                float dx = tx - cx;
                float dy = ty - cy;
                float distSq = dx * dx + dy * dy;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestXPx = tx;
                    bestYPx = ty;
                    found = true;
                }
            }
        }
        var player = Player;
        if (player != null && GodotObject.IsInstanceValid(player) &&
            !player.IsDead)
        {
            // Player node origin is the capsule body center (vanilla Player.Center).
            Vector3 world = player.GlobalPosition;
            float tx = world.X / Ai107Pixel;
            float ty = -world.Y / Ai107Pixel;
            float dx = tx - cx;
            float dy = ty - cy;
            float distSq = dx * dx + dy * dy;
            float playerDist = MathF.Sqrt(distSq);
            if ((playerDist <= 200f && distSq < bestDistSq) ||
                (!found && playerDist > 200f))
            {
                bestDistSq = distSq;
                bestXPx = tx;
                bestYPx = ty;
                found = true;
            }
        }
    }

    private static bool Ai107TileSolid(VoxelTool tool, int tileX,
        int tileScreenY, int cellZ)
    {
        return Blocks.IsFullSolidModel((int)tool.GetVoxel(
            new Vector3I(tileX, -tileScreenY - 1, cellZ)));
    }

    private static bool Ai107CanHitTiles(VoxelTool tool, int cellZ,
        float selfCenterXPx, float selfCenterYPx,
        float targetCenterXPx, float targetCenterYPx)
    {
        int x1 = (int)MathF.Floor(selfCenterXPx / 16f);
        int y1 = (int)MathF.Floor(selfCenterYPx / 16f);
        int x2 = (int)MathF.Floor(targetCenterXPx / 16f);
        int y2 = (int)MathF.Floor(targetCenterYPx / 16f);
        int guard = 0;
        while (guard++ < 2048)
        {
            int dx = Math.Abs(x1 - x2);
            int dy = Math.Abs(y1 - y2);
            if (x1 == x2 && y1 == y2) return true;
            if (dx > dy)
            {
                x1 += x1 >= x2 ? -1 : 1;
                if (Ai107TileSolid(tool, x1, y1 - 1, cellZ) &&
                    Ai107TileSolid(tool, x1, y1 + 1, cellZ))
                    return false;
            }
            else
            {
                y1 += y1 >= y2 ? -1 : 1;
                if (Ai107TileSolid(tool, x1 - 1, y1, cellZ) &&
                    Ai107TileSolid(tool, x1 + 1, y1, cellZ))
                    return false;
            }
            if (Ai107TileSolid(tool, x1, y1, cellZ))
                return false;
        }
        return true;
    }

    private bool Ai107CanHitLine(float selfXPx, float selfYPx,
        float targetXPx, float targetYPx)
    {
        var terrain = Ai107Main()?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 from = Ai107PixelToWorld(selfXPx, selfYPx);
        Vector3 to = Ai107PixelToWorld(targetXPx, targetYPx);
        return Ai111TerrainCanHit(tool, from, to);
    }

    private int Ai107NextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai107NextFloatRuntime() => (float)GD.Randf();

    private void TickAi107Ground(float dt)
    {
        if (!_ai107Active)
            InitializeAi107Ground(GlobalPosition);
        if (!_ai107Active || IsDead || dt <= 0f) return;
        _ai107Accumulator += dt * 60f;
        int steps = (int)_ai107Accumulator;
        if (steps <= 0) return;
        _ai107Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107RuntimeTick();
            if (IsDead || IsQueuedForDeletion()) return;
        }
    }

    private void StepAi107RuntimeTick()
    {
        var main = Ai107Main();
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        ScanAi107Target(out float tx, out float ty, out bool targetAlive);
        float cx = Ai107StateCenterXPx(_ai107GroundState);
        float cy = Ai107StateCenterYPx(_ai107GroundState);
        float w = _ai107GroundState.WidthPx;
        float h = _ai107GroundState.HeightPx;
        if (terrain != null && tool != null && _ai107GroundState.Ai1 != 2f)
        {
            _ai107OnGround = Ai107SupportAt(tool, terrain, cx, cy, w, h);
        }
        int anchorCellZ = 0;
        if (terrain != null && tool != null)
        {
            anchorCellZ = Mathf.FloorToInt(
                terrain.ToLocal(Ai107PixelToWorld(0f, 0f)).Z);
        }
        bool canHitTiles = targetAlive && tool != null &&
            Ai107CanHitTiles(tool, anchorCellZ, cx, cy, tx, ty);
        if (targetAlive && terrain == null) canHitTiles = true;
        bool canHitRay = targetAlive && Ai107CanHitLine(cx, cy, tx, ty);
        bool canHit = canHitTiles;
        bool portalBoxSolid = false;
        if (terrain != null && tool != null && _ai107GroundState.NoTileCollide)
        {
            // Collision.SolidCollision(centerX-40, position.Y, 80, height).
            float probeCX = cx;
            float probeCY = _ai107GroundState.PositionYPx + h * 0.5f;
            portalBoxSolid = Ai107BoxSolidAt(tool, terrain, probeCX, probeCY,
                80f, h);
        }
        float targetW = 20f;
        float targetH = 42f;
        if (targetAlive)
        {
            // Crystal target is 40x40; player target is 20x42.
            bool crystalTarget = false;
            var tree = GetTree();
            if (tree != null)
            {
                foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
                {
                    if (node is not Node3D crystal ||
                        !GodotObject.IsInstanceValid(crystal) ||
                        crystal.IsQueuedForDeletion())
                        continue;
                    if (crystal is EterniaCrystal ec && ec.IsDead) continue;
                    Vector3 world = crystal.GlobalPosition + Vector3.Up * 0.85f;
                    float cxp = world.X / Ai107Pixel;
                    float cyp = -world.Y / Ai107Pixel;
                    if (MathF.Abs(cxp - tx) < 0.01f &&
                        MathF.Abs(cyp - ty) < 0.01f)
                    {
                        crystalTarget = true;
                        break;
                    }
                }
            }
            if (crystalTarget)
            {
                targetW = 40f;
                targetH = 40f;
            }
        }
        var ctx = new Ai107GroundContext
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetWidthPx = targetW,
            TargetHeightPx = targetH,
            CanHitCenter = canHitTiles,
            CanHitBox = canHitTiles,
            CanHitBoxLine = canHitTiles || canHitRay,
            OnGround = _ai107OnGround,
            BlockedX = _ai107BlockedX,
            PortalBoxSolid = portalBoxSolid,
            JustHit = _ai107JustHit,
            Confused = false,
        };
        float oldCy = cy;
        float oldCx = cx;
        _ai107GroundState = StepAi107Ground(NpcId, _ai107GroundState, ctx,
            Ai107NextIntRuntime, Ai107NextFloatRuntime, ref _ai107GroundEvents);
        _ai107JustHit = false;
        Ai107TicksProcessed++;
        ApplyAi107GroundEvents();
        if (IsDead || IsQueuedForDeletion()) return;

        _ai107BlockedX = false;
        _ai107OnGround = false;
        if (terrain != null && tool != null && _ai107GroundState.Ai1 != 2f)
        {
            float newW = _ai107GroundState.WidthPx;
            float newH = _ai107GroundState.HeightPx;
            float newCx = Ai107StateCenterXPx(_ai107GroundState);
            float newCy = Ai107StateCenterYPx(_ai107GroundState);
            if (MathF.Abs(_ai107GroundState.VelocityXPx) > 0.0001f &&
                !Ai107BoxSolidAt(tool, terrain, oldCx, oldCy, newW, newH) &&
                Ai107BoxSolidAt(tool, terrain, newCx, oldCy, newW, newH))
            {
                _ai107GroundState.PositionXPx -= _ai107GroundState.VelocityXPx;
                _ai107GroundState.VelocityXPx = 0f;
                _ai107BlockedX = true;
                newCx = Ai107StateCenterXPx(_ai107GroundState);
            }
            if (Ai107BoxSolidAt(tool, terrain, newCx, newCy, newW, newH))
            {
                bool wasFalling = _ai107GroundState.VelocityYPx > 0f;
                _ai107GroundState.PositionYPx -= _ai107GroundState.VelocityYPx;
                _ai107GroundState.VelocityYPx = 0f;
                if (wasFalling) _ai107OnGround = true;
                newCy = Ai107StateCenterYPx(_ai107GroundState);
            }
            if (!_ai107OnGround)
                _ai107OnGround = Ai107SupportAt(tool, terrain,
                    newCx, newCy, newW, newH);
            _ = oldCx;
        }
        GlobalPosition = Ai107PixelToWorld(
            Ai107StateCenterXPx(_ai107GroundState),
            Ai107StateCenterYPx(_ai107GroundState));
        Velocity = Vector3.Zero;
        _model3d?.SetOpacity(Mathf.Clamp(
            1f - _ai107GroundState.Alpha / 255f, 0f, 1f));
        DamageImmune = _ai107GroundState.DontTakeDamage && !IsDead;
    }

    private void PlayAi107Sound(string soundName, bool countAsAttack)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        SoundManager.PlayTrackedSoundBySoundName(soundName, GlobalPosition);
        if (countAsAttack) AttackSoundCount++;
    }

    private void ApplyAi107GroundEvents()
    {
        var ev = _ai107GroundEvents;
        if (ev.PortalSoundAt30)
        {
            PlayAi107Sound("dd2_etherian_portal_spawn_enemy", false);
            Ai107PortalSoundCount++;
        }
        if (ev.FadeDustIterations > 0)
        {
            int spawned = 0;
            for (int i = 0; i < ev.FadeDustIterations; i++)
                if (GD.RandRange(0, 4) == 0) spawned++;
            if (spawned > 0) SpawnEnemyDust(1, 0.7f);
        }
        if (ev.RoarSound)
        {
            string roar = NpcId switch
            {
                552 or 553 or 554 => "dd2_goblin_scream",
                555 or 556 or 557 => "dd2_goblin_bomber_scream",
                561 or 562 or 563 => "dd2_javelin_throwers_taunt",
                _ => string.Empty,
            };
            PlayAi107Sound(roar, true);
        }
        if (ev.JavelinAttackSound)
        {
            if (_ai107JavelinAttackSoundPlayedAtFire)
                _ai107JavelinAttackSoundPlayedAtFire = false;
            else
                PlayAi107Sound("dd2_javelin_throwers_attack", true);
        }
        if (ev.BomberThrowSound)
        {
            if (_ai107BomberThrowSoundPlayedAtFire)
                _ai107BomberThrowSoundPlayedAtFire = false;
            else
                PlayAi107Sound("dd2_goblin_bomber_throw", true);
        }
        if (ev.DrakinShotSound)
            PlayAi107Sound("dd2_drakin_shot", true);
        if (ev.DrakinBreathInSound)
            PlayAi107Sound("dd2_drakin_breath_in", true);
        if (ev.KoboldIgniteSound)
        {
            PlayAi107Sound("dd2_kobold_ignite", true);
            IgniteCount++;
        }
        if (ev.KoboldLoopSoundsStart)
        {
            PlayAi107Sound("dd2_kobold_ignite_loop", true);
            PlayAi107Sound("dd2_kobold_scream_charge_loop", true);
        }
        if (ev.KoboldChargeDustFlame || ev.KoboldChargeDustFire)
            SpawnEnemyDust(1, 0.8f);
        if (ev.KoboldExplosionTick)
        {
            if (!_ai107KoboldDamageApplied)
            {
                _ai107KoboldDamageApplied = true;
                ApplyAi107KoboldExplosionDamage();
            }
        }
        if (ev.KoboldExplosionDust)
            SpawnEnemyDust(8, 2.0f);
        if (ev.KoboldExplosionSound)
        {
            PlayAi107Sound("dd2_kobold_explosion", true);
            ExplosionCount++;
            LastAttackName = "KoboldExplosion";
        }
        if (ev.KoboldExplosionFinished)
        {
            _exploded = true;
            SpawnEnemyDust(10, 2.2f);
            if (Health != null && !Health.IsDead)
                Health.Kill();
            else
                QueueFree();
            return;
        }
        if (ev.WitherAuraPulseSound)
        {
            PlayAi107Sound("dd2_wither_beast_aura_pulse", true);
            LastAttackName = "WitherAura";
        }
        if (ev.WitherPulseDust || ev.WitherAuraParticle)
            SpawnEnemyDust(1, 0.8f);
        if (ev.WitherAuraDebuffTick && Player != null &&
            GodotObject.IsInstanceValid(Player) && !Player.IsDead)
        {
            Vector3 pc = Player.GlobalPosition;
            if (pc.DistanceTo(GlobalPosition) < 400f * Ai107Pixel)
                Player.ApplyBuff("WitheredArmor", 3f / 60f);
        }
        if (ev.WitherHeal && Health != null && !Health.IsDead &&
            Health.CurrentHealth < Health.MaxHealth)
        {
            int heal = Health.MaxHealth / 20;
            int missing = Health.MaxHealth - Health.CurrentHealth;
            if (heal > missing) heal = missing;
            if (heal > 0)
            {
                Health.CurrentHealth += heal;
                Ai107HealCount++;
                SpawnEnemyDust(1, 0.7f);
            }
        }
        if (ev.SkeletonDust)
            SpawnEnemyDust(1, 0.6f);
        if (ev.SkeletonGore)
            SpawnEnemyDust(2, 1.4f);
        if (ev.AttackStarted)
        {
            AttacksPerformed++;
            if (!string.IsNullOrEmpty(ev.AttackName))
                LastAttackName = ev.AttackName;
        }
        if (ev.PortalTeleport)
            SpawnEnemyDust(8, 2.0f);
        if (ev.ProjectileFired)
        {
            if (NpcId is 555 or 556 or 557 && !_ai107BomberThrowSoundPlayedAtFire)
            {
                _ai107BomberThrowSoundPlayedAtFire = true;
                PlayAi107Sound("dd2_goblin_bomber_throw", true);
            }
            if (NpcId is 561 or 562 or 563 && !_ai107JavelinAttackSoundPlayedAtFire)
            {
                _ai107JavelinAttackSoundPlayedAtFire = true;
                PlayAi107Sound("dd2_javelin_throwers_attack", true);
            }
            SpawnAi107Projectile(ev);
        }
    }

    private void ApplyAi107KoboldExplosionDamage()
    {
        var main = Ai107Main();
        if (main == null || main.Network?.IsClient == true) return;
        int damage = ResolveAi107ScaledDamage(80, main.WorldDifficulty);
        int dc = 0;
        float centerX = Ai107StateCenterXPx(_ai107GroundState);
        float centerY = Ai107StateCenterYPx(_ai107GroundState);
        Vector3 selfCenter = Ai107PixelToWorld(centerX, centerY);
        if (Player != null && GodotObject.IsInstanceValid(Player) &&
            !Player.IsDead)
        {
            Vector3 p = Player.GlobalPosition + Vector3.Up * 0.85f;
            float px = p.X / Ai107Pixel;
            float py = -p.Y / Ai107Pixel;
            if (MathF.Abs(px - centerX) <= 96f &&
                MathF.Abs(py - centerY) <= 96f)
            {
                Vector3 dir = p - selfCenter;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Up;
                Player.TakeDamage(Player.BannerDamage(TypeId, damage, incoming: true),
                    dir.Normalized(), 4f, DamageType.Contact,
                    VanillaDeathMessages.ForEntity(this));
                dc++;
            }
        }
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            {
                if (node is not Node3D crystal ||
                    !GodotObject.IsInstanceValid(crystal) ||
                    crystal.IsQueuedForDeletion())
                    continue;
                if (crystal is EterniaCrystal ec && ec.IsDead) continue;
                Vector3 p = crystal.GlobalPosition + Vector3.Up * 0.85f;
                float px = p.X / Ai107Pixel;
                float py = -p.Y / Ai107Pixel;
                if (MathF.Abs(px - centerX) <= 96f &&
                    MathF.Abs(py - centerY) <= 96f &&
                    crystal is IDamageable damageable)
                    damageable.TakeDamage(damage, Vector3.Zero, 0f,
                        DamageType.Contact);
            }
        }
        _ = dc;
    }

    private void SpawnAi107Projectile(Ai107GroundEvents ev)
    {
        var main = Ai107Main();
        int resolved = ResolveAi107ProjectileDamage(
            ev.ProjectileDamageClassic, ev.ProjectileDamageExpert,
            main?.WorldDifficulty);
        Ai107LastProjectileId = ev.ProjectileId;
        Ai107LastProjectileDamage = resolved;
        Ai107LastProjectileOriginXPx = ev.ProjectileOriginXPx;
        Ai107LastProjectileOriginYPx = ev.ProjectileOriginYPx;
        Ai107LastProjectileVelocityXPx = ev.ProjectileVelocityXPx;
        Ai107LastProjectileVelocityYPx = ev.ProjectileVelocityYPx;
        LastProjectileDamage = resolved;
        if (main == null || main.Network?.IsClient == true) return;
        string sprite = $"Projectile_{ev.ProjectileId}";
        float pixel = ev.ProjectileId switch
        {
            662 or 685 => 0.042f,
            681 => 0.04f,
            _ => 0.035f,
        };
        Vector3 origin = Ai107PixelToWorld(
            ev.ProjectileOriginXPx, ev.ProjectileOriginYPx);
        Vector3 velocity = new(
            ev.ProjectileVelocityXPx * Ai107Pixel * 60f,
            -ev.ProjectileVelocityYPx * Ai107Pixel * 60f, 0f);
        bool isBomb = ev.ProjectileId == 681;
        var proj = new BossHazardProjectile
        {
            Name = $"Dd2Enemy_{sprite}",
            Velocity = velocity,
            Damage = resolved,
            Radius = isBomb ? 0.45f : 0.35f,
            LifeSeconds = isBomb ? 10f : 10f,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = FactionDustColor,
            SpriteName = sprite,
            SpriteFrames = 1,
            SpritePixelWorldSize = pixel,
            DisableTerrainCollision = false,
            ArcGravity = isBomb ? 0.2f * Ai107Pixel * 3600f : 0f,
            ArcGravityDelaySeconds = isBomb ? 10f / 60f : 0f,
        };
        proj.AddToGroup("dd2_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        ProjectilesFired++;
        Ai107ProjectilesSpawned++;
        SpawnEnemyDust(2, 0.7f);
    }

    public void PlaceAi107ForTest(Vector3 worldPos, int direction,
        float ai0, float ai1, float localAi3 = 0f, bool onGround = false)
    {
        if (!_ai107Active) return;
        float w = Ai107WidthPx(NpcId);
        float h = Ai107HeightPx(NpcId);
        _ai107GroundState.PositionXPx = worldPos.X / Ai107Pixel - w * 0.5f;
        _ai107GroundState.PositionYPx = -worldPos.Y / Ai107Pixel - h * 0.5f;
        _ai107GroundState.VelocityXPx = 0f;
        _ai107GroundState.VelocityYPx = 0f;
        _ai107GroundState.Direction = direction;
        _ai107GroundState.SpriteDirection = direction;
        _ai107GroundState.Ai0 = ai0;
        _ai107GroundState.Ai1 = ai1;
        _ai107GroundState.LocalAi0 = 0f;
        _ai107GroundState.LocalAi1 = 0f;
        _ai107GroundState.LocalAi2 = 0f;
        _ai107GroundState.LocalAi3 = localAi3;
        _ai107GroundState.WidthPx = w;
        _ai107GroundState.HeightPx = h;
        _ai107GroundState.Alpha = 255f;
        _ai107GroundState.DontTakeDamage = NpcId is 566 or 567;
        _ai107AnchorZ = worldPos.Z;
        _ai107Accumulator = 0f;
        _ai107OnGround = onGround;
        _ai107BlockedX = false;
        _ai107JustHit = false;
        GlobalPosition = worldPos;
    }

    public void AdvanceAi107ForTest(int ticks)
    {
        if (!_ai107Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107RuntimeTick();
        }
    }
}
