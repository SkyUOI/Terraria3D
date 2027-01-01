using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Old One's Army Ogre NPC 576/577 AI_107_ImprovedWalkers
/// (NPC.cs SetDefaults 13802-13833, AI_107 53003-54237, Ogre case 53101-53175).
/// 2D screen pixels (+X right, +Y down) map to world +X / -Y at a fixed spawn Z
/// plane, matching Ai109DarkMage/Ai108 conventions.
/// </summary>
public partial class Boss
{
    public const float Ai107Pixel = 0.03125f;
    public const float Ai107OgreWidthPx = 96f;
    public const float Ai107OgreHeightPx = 124f;
    public const float Ai107OgreHalfWidthPx = 48f;
    public const float Ai107OgreHalfHeightPx = 62f;
    public const float Ai107OgreCollisionHalfWidthPx = 16f;
    public const int Ai107OgreSpawnFadeTicks = 60;
    public const int Ai107OgrePortalSoundTick = 30;
    public const float Ai107OgreAlphaStep = 5f;
    public const int Ai107OgreRoarDenominator = 700;
    public const int Ai107OgreCooldownTicks = 60;
    public const int Ai107OgreGroundPoundCooldownTicks = 300;
    public const int Ai107OgreSpitCooldownTicks = 240;
    public const float Ai107OgreAttackRangePx = 130f;
    public const float Ai107OgreGroundPoundRangePx = 250f;
    public const float Ai107OgreSpitRangePx = 1000f;
    public const int Ai107OgreMeleeTicks = 44;
    public const int Ai107OgreGroundPoundTicks = 90;
    public const int Ai107OgreSpitTicks = 90;
    public const int Ai107OgreMeleeSoundTick = 40;
    public const int Ai107OgreGroundPoundSoundTick = 40;
    public const int Ai107OgreSpitSoundTick = 80;
    public const int Ai107OgreGroundPoundLaunchTick = 56;
    public const int Ai107OgreGroundPoundMinTick = 41;
    public const int Ai107OgreGroundPoundFireTick = 36;
    public const int Ai107OgreSpitFireTick = 36;
    public const float Ai107OgreGroundPoundLaunchSpeedPx = 13f;
    public const float Ai107OgreGroundPoundGravityPx = 0.45f;
    public const float Ai107OgreGroundPoundMaxFallPx = 32f;
    public const float Ai107OgreGravityPx = 0.3f;
    public const float Ai107OgreMaxFallPx = 10f;
    public const float Ai107OgreGroundPoundProjectileSpeedPx = 11f;
    public const float Ai107OgreGroundPoundProjectileSpreadPx = 0.5f;
    public const float Ai107OgreGroundPoundLeadCompensation = 0.1f;
    public const int Ai107OgreGroundPoundProjectileId = 683;
    public const int Ai107OgreGroundPoundDamageClassic = 60;
    public const int Ai107OgreGroundPoundDamageExpert = 40;
    public const float Ai107OgreSpitProjectileSpeedPx = 11f;
    public const float Ai107OgreSpitProjectileSpreadPx = 2.5f;
    public const float Ai107OgreSpitLeadCompensation = 0.1f;
    public const int Ai107OgreSpitProjectileId = 676;
    public const int Ai107OgreSpitDamageClassic = 40;
    public const int Ai107OgreSpitDamageExpert = 30;
    public const float Ai107OgreMaxSpeedPx = 1f;
    public const float Ai107OgreAccelPx = 0.07f;
    public const float Ai107OgreDamp = 0.8f;
    public const float Ai107OgreAttackDamp = 0.7f;
    public const int Ai107OgreTurnTicks = 30;
    public const int Ai107OgreIdleTurnTicks = 2;

    public struct Ai107OgreState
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
        public bool NoGravity;
        public bool NoTileCollide;
    }

    public struct Ai107OgreContext
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetPositionYPx;
        public float TargetHeightPx;
        public bool CanHitCenter;
        public bool CanHitBox;
        public bool CanHitBoxLine;
        public bool OnGround;
        public bool SolidBlocked;
        public bool BlockedX;
        public bool TargetHitboxIntersects;
        public bool JustHit;
    }

    public struct Ai107OgreEvents
    {
        public bool PortalSoundAt30;
        public int FadeDustCount;
        public bool RoarSound;
        public bool MeleeSound;
        public bool GroundPoundSound;
        public bool SpitSound;
        public bool AttackStarted;
        public int AttackState;
        public bool GroundPoundLaunch;
        public bool TeleportPortal;
        public bool ThrowProjectile;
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
            FadeDustCount = 0;
            RoarSound = false;
            MeleeSound = false;
            GroundPoundSound = false;
            SpitSound = false;
            AttackStarted = false;
            AttackState = 0;
            GroundPoundLaunch = false;
            TeleportPortal = false;
            ThrowProjectile = false;
            ProjectileId = 0;
            ProjectileOriginXPx = 0f;
            ProjectileOriginYPx = 0f;
            ProjectileVelocityXPx = 0f;
            ProjectileVelocityYPx = 0f;
            ProjectileDamageClassic = 0;
            ProjectileDamageExpert = 0;
        }
    }

    public delegate int Ai107OgreNextInt(int minInclusive, int maxExclusive);
    public delegate float Ai107OgreNextFloat();

    public static float Ai107OgreCenterX(in Ai107OgreState state) =>
        state.PositionXPx + Ai107OgreHalfWidthPx;
    public static float Ai107OgreCenterY(in Ai107OgreState state) =>
        state.PositionYPx + Ai107OgreHalfHeightPx;

    public static int ResolveAi107OgreProjectileDamage(int classic, int expert,
        string? difficulty) => difficulty switch
        {
            "Expert" or "Master" or "Legendary" => expert,
            _ => classic,
        };

    /// <summary>One fixed 60 Hz tick of vanilla AI_107 for Ogre 576/577.</summary>
    public static Ai107OgreState StepAi107Ogre(Ai107OgreState state,
        in Ai107OgreContext ctx, Ai107OgreNextInt nextInt,
        Ai107OgreNextFloat nextFloat, ref Ai107OgreEvents events)
    {
        events.Reset();
        if (state.Direction == 0) state.Direction = 1;
        if (state.DirectionY == 0) state.DirectionY = 1;
        if (ctx.OnGround && state.VelocityYPx >= 0f)
            state.VelocityYPx = 0f;

        float centerX = Ai107OgreCenterX(state);
        float centerY = Ai107OgreCenterY(state);
        bool flag = state.VelocityXPx == 0f && state.VelocityYPx == 0f &&
            !ctx.JustHit;
        bool flag2 = false;
        bool flag3 = false;
        bool flag4 = false;
        int num = 32;
        int num2 = 15;
        float num3 = 9f;
        bool flag5 = false;
        float num4 = Ai107OgreAttackRangePx;
        int num5 = Ai107OgreMeleeTicks;
        int num6 = 0;
        bool flag7 = true;
        float num7 = Ai107OgreAttackDamp;
        bool flag12 = false;
        int num8 = 70;
        int num9 = num8 / 2;
        float num10 = 11f;
        float vectorX = 0f;
        float vectorY = 0f;
        int num12 = 81;
        float num15 = 0.1f;
        float num16 = 0.5f;
        int num17 = 1;
        float num18 = 1f;
        bool flag17 = false;
        bool flag18 = true;
        bool flag19 = false;
        int num21 = Ai107OgreTurnTicks;
        bool flag20 = false;
        bool flag21 = false;
        bool flag22 = false;
        bool flag23 = false;
        int num22 = 0;
        bool flag24 = false;
        float num23 = Ai107OgreMaxSpeedPx;
        float num24 = Ai107OgreAccelPx;
        float num25 = Ai107OgreDamp;
        float num26 = Ai107OgreWidthPx / 2f + 6f;
        int num27 = 1;
        bool flag30 = true;
        float dxTarget = ctx.TargetAlive ? ctx.TargetCenterXPx - centerX : 99999f;
        float dyTarget = ctx.TargetAlive ? ctx.TargetCenterYPx - centerY : 99999f;
        float targetDistance = MathF.Sqrt(dxTarget * dxTarget + dyTarget * dyTarget);

        // FighterUsesDD2PortalAppearEffect (true for 576/577).
        if (ctx.TargetAlive)
        {
            flag2 = !ctx.CanHitCenter &&
                (state.Direction == MathF.Sign(ctx.TargetCenterXPx - centerX) ||
                 (state.NoGravity && targetDistance > 50f && centerY > ctx.TargetCenterYPx));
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

        bool flag29 = true; // FighterUsesDD2PortalAppearEffect for 576/577.

        // switch (type) case 576/577.
        num22 = Ai107OgreRoarDenominator;
        num26 -= 32f;
        flag5 = true;
        num6 = Ai107OgreCooldownTicks;
        num4 = Ai107OgreAttackRangePx;
        num5 = Ai107OgreMeleeTicks;
        flag21 = true; // DD2Event.EnemiesShouldChasePlayers
        num7 = Ai107OgreAttackDamp;
        if (state.LocalAi0 > 0f)
            state.LocalAi0 -= 1f;
        if (state.Ai0 <= 0f)
        {
            float num34 = state.Ai1;
            float num35 = ctx.TargetAlive ? targetDistance : 99999f;
            if (state.LocalAi3 >= 60f)
            {
                if (num35 <= num4 + 300f && state.LocalAi0 <= 0f)
                {
                    state.Ai1 = 2f;
                }
                else if (num35 > num4 + 30f)
                {
                    state.Ai1 = 1f;
                }
                else if (!(num35 > num4))
                {
                    state.Ai1 = 0f;
                    if (num34 == 1f)
                        state.Ai0 = 0f;
                }
            }
        }
        else if (state.Ai1 == 2f)
        {
            state.LocalAi0 = Ai107OgreGroundPoundCooldownTicks;
        }
        switch ((int)state.Ai1)
        {
            case 0:
                num5 = Ai107OgreMeleeTicks;
                if (state.Ai0 == Ai107OgreMeleeSoundTick)
                    events.MeleeSound = true;
                break;
            case 2:
                num5 = Ai107OgreGroundPoundTicks;
                num4 = Ai107OgreGroundPoundRangePx;
                flag4 = true;
                num9 = Ai107OgreGroundPoundFireTick;
                num = Ai107OgreGroundPoundLaunchTick;
                num2 = Ai107OgreGroundPoundMinTick;
                num3 = Ai107OgreGroundPoundLaunchSpeedPx;
                flag3 = true;
                num12 = Ai107OgreGroundPoundProjectileId;
                vectorX = -state.Direction * 20f;
                vectorY = Ai107OgreHeightPx / 2f - 1f;
                if (state.Ai0 == Ai107OgreGroundPoundSoundTick)
                    events.GroundPoundSound = true;
                break;
            case 1:
                flag3 = true;
                num5 = Ai107OgreSpitTicks;
                num4 = Ai107OgreSpitRangePx;
                num6 = Ai107OgreSpitCooldownTicks;
                vectorX = state.Direction * 30f;
                vectorY = -70f;
                num12 = Ai107OgreSpitProjectileId;
                if (state.Ai0 == Ai107OgreSpitSoundTick)
                    events.SpitSound = true;
                break;
        }
        if (state.Ai0 < -num6)
            state.Ai0 = -num6;

        // flag29: DD2 portal appearance fade (60 ticks, 1/1 dust for Ogre).
        if (state.LocalAi3 == 0f)
            state.Alpha = 255f;
        if (state.LocalAi3 == Ai107OgrePortalSoundTick)
            events.PortalSoundAt30 = true;
        if (state.LocalAi3 < Ai107OgreSpawnFadeTicks)
        {
            state.LocalAi3 += 1f;
            state.Alpha -= Ai107OgreAlphaStep;
            if (state.Alpha < 0f) state.Alpha = 0f;
            events.FadeDustCount = (int)state.LocalAi3 / 10;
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
            if (state.Ai0 == 0f && (state.VelocityYPx == 0f) &&
                ctx.TargetAlive &&
                (ctx.CanHitBox || ctx.CanHitBoxLine) &&
                targetDistance < num4)
            {
                state.Ai0 = num5;
                events.AttackStarted = true;
                events.AttackState = (int)state.Ai1;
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

        if (flag3 && state.Ai0 > 0f)
        {
            if (state.Ai0 == num9)
            {
                float originX = centerX + vectorX;
                float originY = centerY + vectorY;
                float vx = ctx.TargetCenterXPx - originX;
                float vy = ctx.TargetCenterYPx - originY;
                vy -= MathF.Abs(vx) * num15;
                float vlen = MathF.Sqrt(vx * vx + vy * vy);
                if (vlen > 0.0001f)
                {
                    vx = vx / vlen * num10;
                    vy = vy / vlen * num10;
                }
                else
                {
                    vx = 0f;
                    vy = -num10;
                }
                float randX = nextFloat() * num16 * 2f - num16;
                float randY = nextFloat() * num16 * 2f - num16;
                for (int i = 0; i < num17; i++)
                {
                    float shotVx = vx + randX;
                    float shotVy = vy + randY;
                    float spawnX = originX + vx * num18;
                    float spawnY = originY + vy * num18;
                    events.ThrowProjectile = true;
                    events.ProjectileId = num12;
                    events.ProjectileOriginXPx = spawnX;
                    events.ProjectileOriginYPx = spawnY;
                    events.ProjectileVelocityXPx = shotVx;
                    events.ProjectileVelocityYPx = shotVy;
                    events.ProjectileDamageClassic =
                        state.Ai1 == 2f ? Ai107OgreGroundPoundDamageClassic
                        : Ai107OgreSpitDamageClassic;
                    events.ProjectileDamageExpert =
                        state.Ai1 == 2f ? Ai107OgreGroundPoundDamageExpert
                        : Ai107OgreSpitDamageExpert;
                }
            }
        }

        if (flag4 && state.Ai0 > 0f)
        {
            if (state.VelocityYPx != 0f && state.Ai0 < num2)
                state.Ai0 = num2;
            if (state.Ai0 == num)
            {
                state.VelocityYPx = -num3;
                events.GroundPoundLaunch = true;
            }
        }

        bool earlyReturn = false;
        if (!flag17 && flag18)
        {
            if (state.VelocityYPx == 0f && state.VelocityXPx * state.Direction < 0f)
                flag19 = true;
            if (ctx.BlockedX || state.Ai3 >= num21 || flag19)
                state.Ai3 += 1f;
            else if (MathF.Abs(state.VelocityXPx) > 0.9f && state.Ai3 > 0f)
                state.Ai3 -= 1f;
            if (state.Ai3 > num21 * 10)
                state.Ai3 = 0f;
            if (ctx.TargetHitboxIntersects)
                state.Ai3 = 0f;
            if (state.Ai3 == num21)
            {
                if (flag30)
                {
                    state.NoGravity = true;
                    state.NoTileCollide = true;
                    state.PositionXPx += state.Direction * Ai107OgreWidthPx * 2f;
                    events.TeleportPortal = true;
                    earlyReturn = true;
                }
            }
        }

        if (!earlyReturn && !flag20)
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
                if (flag23)
                {
                    // EncourageDespawn(10) only when daytime flag23; Ogre never sets it.
                }
                if (state.VelocityXPx == 0f)
                {
                    if (state.VelocityYPx == 0f)
                    {
                        state.Ai2 += 1f;
                        if (state.Ai2 >= Ai107OgreIdleTurnTicks)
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

        if (!earlyReturn && !flag24)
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
                    state.VelocityXPx + num24 * state.Direction, -num23, num23);
            }
        }

        // flag12 is false for Ogre; flag27/flag32 tile walking paths do not apply to
        // the fixed-Z plane and are represented by runtime collision probes.

        if (!earlyReturn && flag2 && state.NoTileCollide)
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
                state.VelocityXPx = Mathf.Lerp(state.VelocityXPx,
                    state.Direction, 0.05f);
            }
            int num71 = 80;
            int num72 = (int)Ai107OgreHeightPx;
            float vector14X = centerX - num71 / 2f;
            float vector14Y = state.PositionYPx + Ai107OgreHeightPx - num72;
            bool flag40 = false;
            if (ctx.TargetAlive &&
                state.PositionYPx + Ai107OgreHeightPx <
                ctx.TargetPositionYPx + ctx.TargetHeightPx - 16f)
                flag40 = true;
            if (flag40)
            {
                state.VelocityYPx += 0.5f;
            }
            else if (ctx.SolidBlocked ||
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
            if (state.VelocityYPx > 10f)
                state.VelocityYPx = 10f;
            if (num70)
                state.VelocityYPx = 0f;
        }

        // Gravity (UpdateNPC_UpdateGravity) + position integration (post-AI engine step).
        if (!state.NoGravity)
        {
            float gravity = Ai107OgreGravityPx;
            float maxFall = Ai107OgreMaxFallPx;
            if (state.Ai0 > 0f && state.Ai1 == 2f)
            {
                gravity = Ai107OgreGroundPoundGravityPx;
                maxFall = Ai107OgreGroundPoundMaxFallPx;
            }
            if (!(ctx.OnGround && state.VelocityYPx >= 0f))
            {
                state.VelocityYPx += gravity;
                if (state.VelocityYPx > maxFall)
                    state.VelocityYPx = maxFall;
            }
        }
        state.PositionXPx += state.VelocityXPx;
        state.PositionYPx += state.VelocityYPx;
        state.Rotation = 0f;
        return state;
    }

    private bool _ai107OgreActive;
    private Ai107OgreState _ai107OgreState;
    private Ai107OgreEvents _ai107OgreEvents;
    private float _ai107OgreAccumulator;
    private float _ai107OgreAnchorZ;
    private bool _ai107OgreJustHit;
    private bool _ai107OgreOnGround;
    private bool _ai107OgreBlockedX;

    public bool IsAi107Ogre => _ai107OgreActive;
    public Ai107OgreState Ai107OgreSnapshot => _ai107OgreState;
    public float Ai107OgreCenterXPx => Ai107OgreCenterX(_ai107OgreState);
    public float Ai107OgreCenterYPx => Ai107OgreCenterY(_ai107OgreState);
    public float Ai107OgreVelocityXPx => _ai107OgreState.VelocityXPx;
    public float Ai107OgreVelocityYPx => _ai107OgreState.VelocityYPx;
    public float Ai107OgreAi0 => _ai107OgreState.Ai0;
    public float Ai107OgreAi1 => _ai107OgreState.Ai1;
    public float Ai107OgreLocalAi0 => _ai107OgreState.LocalAi0;
    public float Ai107OgreLocalAi3 => _ai107OgreState.LocalAi3;
    public float Ai107OgreAlpha => _ai107OgreState.Alpha;
    public int Ai107OgreTicksProcessed { get; private set; }
    public int Ai107OgrePortalSoundCount { get; private set; }
    public int Ai107OgreRoarCount { get; private set; }
    public int Ai107OgreProjectilesFired { get; private set; }
    public int Ai107OgreLastProjectileId { get; private set; }
    public int Ai107OgreLastProjectileDamage { get; private set; }
    public float Ai107OgreLastProjectileOriginXPx { get; private set; }
    public float Ai107OgreLastProjectileOriginYPx { get; private set; }
    public float Ai107OgreLastProjectileVelocityXPx { get; private set; }
    public float Ai107OgreLastProjectileVelocityYPx { get; private set; }
    public bool Ai107OgreGrounded => _ai107OgreOnGround;

    private void InitializeAi107Ogre()
    {
        _ai107OgreActive = TypeId is "Ogre" or "OgreT3";
        if (!_ai107OgreActive) return;
        var p = GlobalPosition;
        float centerXPx = p.X / Ai107Pixel;
        float centerYPx = -p.Y / Ai107Pixel;
        _ai107OgreAnchorZ = p.Z;
        _ai107OgreState = new Ai107OgreState
        {
            PositionXPx = centerXPx - Ai107OgreHalfWidthPx,
            PositionYPx = centerYPx - Ai107OgreHalfHeightPx,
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
            NoGravity = false,
            NoTileCollide = false,
        };
        _ai107OgreAccumulator = 0f;
        Ai107OgreTicksProcessed = 0;
        Ai107OgrePortalSoundCount = 0;
        Ai107OgreRoarCount = 0;
        Ai107OgreProjectilesFired = 0;
        Ai107OgreLastProjectileId = 0;
        Ai107OgreLastProjectileDamage = 0;
        _ai107OgreJustHit = false;
        _ai107OgreOnGround = true;
        _ai107OgreBlockedX = false;
        ScanAi107OgreTarget(out float tx, out float ty, out bool alive);
        _ai107OgreState.Direction = alive && tx < centerXPx ? -1 : 1;
        _ai107OgreState.DirectionY = alive && ty < centerYPx ? -1 : 1;
        SettleAi107OgreTerrain();
    }

    private Vector3 Ai107OgrePixelToWorld(float centerXPx, float centerYPx) =>
        new(centerXPx * Ai107Pixel, -centerYPx * Ai107Pixel,
            _ai107OgreAnchorZ);

    private bool Ai107OgreBoxSolidAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx)
    {
        Vector3 center = Ai107OgrePixelToWorld(centerXPx, centerYPx);
        Vector3 local = terrain.ToLocal(center);
        float halfW = Ai107OgreCollisionHalfWidthPx * Ai107Pixel;
        float halfH = Ai107OgreHalfHeightPx * Ai107Pixel;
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

    private bool Ai107OgreSupportAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx)
    {
        return Ai107OgreBoxSolidAt(tool, terrain, centerXPx, centerYPx + 2f);
    }

    private void SettleAi107OgreTerrain()
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        float cx = Ai107OgreCenterX(_ai107OgreState);
        float cy = Ai107OgreCenterY(_ai107OgreState);
        int guard = 0;
        while (Ai107OgreBoxSolidAt(tool, terrain, cx, cy) && guard++ < 200)
        {
            cy -= 4f;
            _ai107OgreState.PositionYPx -= 4f;
        }
        _ai107OgreOnGround = Ai107OgreSupportAt(tool, terrain, cx, cy);
        GlobalPosition = Ai107OgrePixelToWorld(cx, cy);
    }

    private void ScanAi107OgreTarget(out float bestXPx, out float bestYPx,
        out bool found)
    {
        float cx = Ai107OgreCenterX(_ai107OgreState);
        float cy = Ai107OgreCenterY(_ai107OgreState);
        float bestDistSq = float.MaxValue;
        bestXPx = cx;
        bestYPx = cy;
        found = false;
        int allowedRadiusPx = 200;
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
                Vector3 w = crystal.GlobalPosition + Vector3.Up * 0.85f;
                float tx = w.X / Ai107Pixel;
                float ty = -w.Y / Ai107Pixel;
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
            Vector3 w = player.GlobalPosition + Vector3.Up * 0.85f;
            float tx = w.X / Ai107Pixel;
            float ty = -w.Y / Ai107Pixel;
            float dx = tx - cx;
            float dy = ty - cy;
            float distSq = dx * dx + dy * dy;
            if (MathF.Sqrt(distSq) <= allowedRadiusPx &&
                distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestXPx = tx;
                bestYPx = ty;
                found = true;
            }
        }
    }

    private int Ai107OgreNextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai107OgreNextFloatRuntime() => (float)GD.Randf();

    private void TickAi107Ogre(float dt)
    {
        if (!_ai107OgreActive)
            InitializeAi107Ogre();
        if (!_ai107OgreActive || IsDead || dt <= 0f) return;
        _ai107OgreAccumulator += dt * 60f;
        int steps = (int)_ai107OgreAccumulator;
        if (steps <= 0) return;
        _ai107OgreAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107OgreRuntimeTick();
        }
    }

    private bool Ai107OgreCanHitLine(float centerXPx, float centerYPx,
        float targetXPx, float targetYPx)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 from = Ai107OgrePixelToWorld(centerXPx, centerYPx);
        Vector3 to = Ai107OgrePixelToWorld(targetXPx, targetYPx);
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    private void StepAi107OgreRuntimeTick()
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        ScanAi107OgreTarget(out float tx, out float ty, out bool targetAlive);
        float centerXPx = Ai107OgreCenterX(_ai107OgreState);
        float centerYPx = Ai107OgreCenterY(_ai107OgreState);
        Vector3 centerWorld = Ai107OgrePixelToWorld(centerXPx, centerYPx);
        Vector3 targetWorld = Ai107OgrePixelToWorld(tx, ty);
        bool canHitCenter = targetAlive &&
            Ai107OgreCanHitLine(centerXPx, centerYPx, tx, ty);
        bool canHitBox = canHitCenter;
        bool canHitBoxLine = canHitCenter;
        bool intersects = targetAlive &&
            MathF.Abs(tx - centerXPx) < Ai107OgreHalfWidthPx + 12f &&
            MathF.Abs(ty - centerYPx) < Ai107OgreHalfHeightPx + 24f;
        if (terrain != null && tool != null)
        {
            _ai107OgreOnGround = Ai107OgreSupportAt(tool, terrain,
                centerXPx, centerYPx);
        }
        float targetPositionYPx = targetAlive ? ty - 21f : centerYPx;
        const float targetHeightPx = 42f;
        bool solidBlocked = false;
        if (terrain != null && tool != null)
        {
            float probeX = centerXPx - 40f;
            float probeY = _ai107OgreState.PositionYPx;
            Vector3 local = terrain.ToLocal(
                Ai107OgrePixelToWorld(probeX, probeY));
            float halfW = 40f * Ai107Pixel;
            float halfH = Ai107OgreHeightPx * 0.5f * Ai107Pixel;
            int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
            int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
            int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
            int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
            int z = Mathf.FloorToInt(local.Z);
            for (int x = minX; x <= maxX && !solidBlocked; x++)
                for (int y = minY; y <= maxY; y++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(
                        new Vector3I(x, y, z))))
                    {
                        solidBlocked = true;
                        break;
                    }
        }
        var ctx = new Ai107OgreContext
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetPositionYPx = targetPositionYPx,
            TargetHeightPx = targetHeightPx,
            CanHitCenter = canHitCenter,
            CanHitBox = canHitBox,
            CanHitBoxLine = canHitBoxLine,
            OnGround = _ai107OgreOnGround,
            SolidBlocked = solidBlocked,
            BlockedX = _ai107OgreBlockedX,
            TargetHitboxIntersects = intersects,
            JustHit = _ai107OgreJustHit,
        };
        _ai107OgreState = StepAi107Ogre(_ai107OgreState, ctx,
            Ai107OgreNextIntRuntime, Ai107OgreNextFloatRuntime,
            ref _ai107OgreEvents);
        _ai107OgreJustHit = false;
        Ai107OgreTicksProcessed++;
        ApplyAi107OgreEvents();

        // Voxel collision correction in fixed-Z plane.
        _ai107OgreBlockedX = false;
        _ai107OgreOnGround = false;
        if (terrain != null && tool != null)
        {
            float newCx = Ai107OgreCenterX(_ai107OgreState);
            float newCy = Ai107OgreCenterY(_ai107OgreState);
            float oldCy = centerYPx;
            if (Ai107OgreBoxSolidAt(tool, terrain, newCx, oldCy))
            {
                _ai107OgreState.PositionXPx -= _ai107OgreState.VelocityXPx;
                _ai107OgreState.VelocityXPx = 0f;
                _ai107OgreBlockedX = true;
                newCx = Ai107OgreCenterX(_ai107OgreState);
            }
            if (Ai107OgreBoxSolidAt(tool, terrain, newCx, newCy))
            {
                bool wasFalling = _ai107OgreState.VelocityYPx > 0f;
                _ai107OgreState.PositionYPx -= _ai107OgreState.VelocityYPx;
                _ai107OgreState.VelocityYPx = 0f;
                if (wasFalling)
                    _ai107OgreOnGround = true;
                newCy = Ai107OgreCenterY(_ai107OgreState);
            }
            if (!_ai107OgreOnGround)
                _ai107OgreOnGround = Ai107OgreSupportAt(tool, terrain,
                    newCx, newCy);
        }
        GlobalPosition = Ai107OgrePixelToWorld(
            Ai107OgreCenterX(_ai107OgreState),
            Ai107OgreCenterY(_ai107OgreState));
        Velocity = Vector3.Zero;
        if (MainSprite != null)
        {
            int frame = _ai107OgreState.Ai0 > 0f
                ? 20 + (int)(Ai107OgreTicksProcessed / 4) % 20
                : (int)(Ai107OgreTicksProcessed / 6) % 10;
            MainSprite.ShowFrame(frame);
        }
    }

    private void ApplyAi107OgreEvents()
    {
        if (_ai107OgreEvents.PortalSoundAt30)
        {
            PlayDd2BossSound("dd2_etherian_portal_spawn_enemy");
            Ai107OgrePortalSoundCount++;
        }
        if (_ai107OgreEvents.FadeDustCount > 0 && GD.RandRange(0, 2) == 0)
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.2f, 1,
                new Color(1f, 0.56f, 0.28f), 0.8f);
        if (_ai107OgreEvents.RoarSound)
        {
            PlayDd2BossSound("dd2_ogre_roar");
            Ai107OgreRoarCount++;
            Dd2BossAttackSoundCount++;
        }
        if (_ai107OgreEvents.MeleeSound)
        {
            PlayDd2BossSound("dd2_ogre_attack");
            Dd2BossAttackSoundCount++;
        }
        if (_ai107OgreEvents.GroundPoundSound)
        {
            PlayDd2BossSound("dd2_ogre_ground_pound");
            Dd2BossAttackSoundCount++;
        }
        if (_ai107OgreEvents.SpitSound)
        {
            PlayDd2BossSound("dd2_ogre_spit");
            Dd2BossAttackSoundCount++;
        }
        if (_ai107OgreEvents.AttackStarted)
        {
            Dd2BossAttacks++;
            LastDd2BossAttack = _ai107OgreEvents.AttackState switch
            {
                2 => "OgreGroundPound",
                1 => "OgreRockSpit",
                _ => "OgreMelee",
            };
        }
        if (_ai107OgreEvents.GroundPoundLaunch)
            SpawnDd2Dust(GlobalPosition + Vector3.Down * 0.8f, 6,
                new Color(1f, 0.56f, 0.28f), 2.0f);
        if (_ai107OgreEvents.TeleportPortal)
        {
            SpawnDd2Dust(GlobalPosition, 20,
                new Color(1f, 0.56f, 0.28f), 2.4f);
        }
        if (!_ai107OgreEvents.ThrowProjectile) return;
        int id = _ai107OgreEvents.ProjectileId;
        string sprite = id == Ai107OgreGroundPoundProjectileId
            ? "Projectile_683" : "Projectile_676";
        string name = id == Ai107OgreGroundPoundProjectileId
            ? "OgreQuake" : "OgreRock";
        var main = MainScene;
        int damage = ResolveAi107OgreProjectileDamage(
            _ai107OgreEvents.ProjectileDamageClassic,
            _ai107OgreEvents.ProjectileDamageExpert,
            main?.WorldDifficulty);
        Vector3 origin = Ai107OgrePixelToWorld(
            _ai107OgreEvents.ProjectileOriginXPx,
            _ai107OgreEvents.ProjectileOriginYPx);
        Vector3 velocity = new(
            _ai107OgreEvents.ProjectileVelocityXPx * Ai107Pixel * 60f,
            -_ai107OgreEvents.ProjectileVelocityYPx * Ai107Pixel * 60f, 0f);
        var proj = SpawnDd2Projectile(name, sprite, origin, velocity,
            damage, 4.0f, 0.55f);
        if (proj != null && id == Ai107OgreGroundPoundProjectileId)
            proj.Scale = new Vector3(2.0f, 1.2f, 2.0f);
        Ai107OgreProjectilesFired++;
        Ai107OgreLastProjectileId = id;
        Ai107OgreLastProjectileDamage = damage;
        Ai107OgreLastProjectileOriginXPx =
            _ai107OgreEvents.ProjectileOriginXPx;
        Ai107OgreLastProjectileOriginYPx =
            _ai107OgreEvents.ProjectileOriginYPx;
        Ai107OgreLastProjectileVelocityXPx =
            _ai107OgreEvents.ProjectileVelocityXPx;
        Ai107OgreLastProjectileVelocityYPx =
            _ai107OgreEvents.ProjectileVelocityYPx;
        SpawnDd2Dust(origin, 4, new Color(1f, 0.56f, 0.28f), 1.5f);
    }

    public void SetAi107OgreStateForTest(float centerXPx, float centerYPx,
        float vx, float vy, float ai0, float ai1, float localAi3 = 60f)
    {
        if (!_ai107OgreActive) return;
        _ai107OgreState.PositionXPx = centerXPx - Ai107OgreHalfWidthPx;
        _ai107OgreState.PositionYPx = centerYPx - Ai107OgreHalfHeightPx;
        _ai107OgreState.VelocityXPx = vx;
        _ai107OgreState.VelocityYPx = vy;
        _ai107OgreState.Ai0 = ai0;
        _ai107OgreState.Ai1 = ai1;
        _ai107OgreState.LocalAi3 = localAi3;
        _ai107OgreAccumulator = 0f;
        _ai107OgreOnGround = true;
        _ai107OgreBlockedX = false;
    }

    public void AdvanceAi107OgreForTest(int ticks)
    {
        if (!_ai107OgreActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107OgreRuntimeTick();
        }
    }
}
