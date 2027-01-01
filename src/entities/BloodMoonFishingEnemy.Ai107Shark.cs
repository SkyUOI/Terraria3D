using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC 620 Hemogoblin Shark AI_107_ImprovedWalkers type-620 branch
/// (NPC.cs SetDefaults 14434-14451, AI_107 53599-53690, generic 53713-54237).
/// Fixed-Z side-view mapping: screen X -> world X, screen Y down -> -Godot Y.
/// </summary>
public partial class BloodMoonFishingEnemy
{
    public const float Ai107SharkPixel = 0.03125f;
    public const float Ai107SharkWidthPx = 34f;
    public const float Ai107SharkHeightPx = 58f;
    public const float Ai107SharkHalfWidthPx = 17f;
    public const float Ai107SharkHalfHeightPx = 29f;
    public const float Ai107SharkGravityPx = 0.3f;
    public const float Ai107SharkMaxFallPx = 10f;
    public const float Ai107SharkAlphaStart = 255f;
    public const float Ai107SharkAlphaStep = 15f;
    public const float Ai107SharkSpawnJumpPx = -6f;
    public const int Ai107SharkSpawnDustCount = 35;
    public const float Ai107SharkBreathCooldown = 150f;
    public const float Ai107SharkHitCooldown = 20f;
    public const int Ai107SharkBurstTicks = 60;
    public const int Ai107SharkTriggerRangePx = 600;
    public const float Ai107SharkLead = 0.15f;
    public const float Ai107SharkShotSpeedPx = 13f;
    public const float Ai107SharkShotSpreadPx = 2.5f;
    public const float Ai107SharkMaxSpeedPx = 8f;
    public const float Ai107SharkAccelPx = 0.21f;
    public const float Ai107SharkDamp = 0.9f;
    public const int Ai107SharkProjectileId = 811;
    public const int Ai107SharkShotDamageClassic = 40;
    public const int Ai107SharkShotDamageExpert = 30;
    public const float Ai107SharkLeapRangeWidths = 3f;
    public const float Ai107SharkLeapSpeed1 = 11f;
    public const float Ai107SharkLeapSpeed2 = 13f;
    public const float Ai107SharkLeapSpeed3 = 14f;
    public const float Ai107SharkLeapSpeed4 = 15.9f;
    public const float Ai107SharkWetSpeed = 5f;
    public const float Ai107SharkWetDownSpeed = 3f;
    public const float Ai107SharkWetUpSpeed = 8f;

    public struct Ai107SharkState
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
    }

    public struct Ai107SharkContext
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetWidthPx;
        public float TargetHeightPx;
        public bool CanHitBox;
        public bool CanHitBoxLine;
        public bool OnGround;
        public bool Wet;
        public bool DayTime;
        public bool JustHit;
        public bool Confused;
        public bool BlockedX;
        public float OldVelocityXPx;
    }

    public struct Ai107SharkEvents
    {
        public bool SpawnDustBurst;
        public bool TrailDust;
        public bool IdleDust;
        public bool BreathInSound;
        public bool ShotSound;
        public bool AttackTriggered;
        public bool DayDespawn;
        public bool LeapOutOfWater;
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
            SpawnDustBurst = false;
            TrailDust = false;
            IdleDust = false;
            BreathInSound = false;
            ShotSound = false;
            AttackTriggered = false;
            DayDespawn = false;
            LeapOutOfWater = false;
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

    public delegate int Ai107SharkNextInt(int minInclusive, int maxExclusive);
    public delegate float Ai107SharkNextFloat();

    public static float Ai107SharkStateCenterXPx(in Ai107SharkState state) =>
        state.PositionXPx + state.WidthPx * 0.5f;
    public static float Ai107SharkStateCenterYPx(in Ai107SharkState state) =>
        state.PositionYPx + state.HeightPx * 0.5f;

    public static int ResolveAi107SharkProjectileDamage(int classic, int expert,
        string? difficulty) => difficulty switch
        {
            "Expert" or "Master" or "Legendary" => expert,
            _ => classic,
        };

    /// <summary>One fixed 60 Hz tick of vanilla AI_107 case 620.</summary>
    public static Ai107SharkState StepAi107Shark(Ai107SharkState state,
        in Ai107SharkContext ctx, Ai107SharkNextInt nextInt,
        Ai107SharkNextFloat nextFloat, ref Ai107SharkEvents events)
    {
        events.Reset();
        if (state.Direction == 0) state.Direction = 1;
        if (state.DirectionY == 0) state.DirectionY = 1;
        if (state.WidthPx <= 0f) state.WidthPx = Ai107SharkWidthPx;
        if (state.HeightPx <= 0f) state.HeightPx = Ai107SharkHeightPx;
        if (ctx.OnGround && state.VelocityYPx >= 0f)
            state.VelocityYPx = 0f;

        float width = state.WidthPx;
        float height = state.HeightPx;
        float centerX = Ai107SharkStateCenterXPx(state);
        float centerY = Ai107SharkStateCenterYPx(state);
        float targetW = ctx.TargetWidthPx > 0f ? ctx.TargetWidthPx : 20f;
        float targetH = ctx.TargetHeightPx > 0f ? ctx.TargetHeightPx : 42f;
        float dxTarget = ctx.TargetAlive ? ctx.TargetCenterXPx - centerX : 0f;
        float dyTarget = ctx.TargetAlive ? ctx.TargetCenterYPx - centerY : 0f;
        float targetDistance = ctx.TargetAlive
            ? MathF.Sqrt(dxTarget * dxTarget + dyTarget * dyTarget) : 0f;
        float targetPosX = ctx.TargetCenterXPx - targetW * 0.5f;
        float targetPosY = ctx.TargetCenterYPx - targetH * 0.5f;
        float targetBottom = ctx.TargetCenterYPx + targetH * 0.5f;
        bool targetIntersects = ctx.TargetAlive &&
            state.PositionXPx < targetPosX + targetW &&
            state.PositionXPx + width > targetPosX &&
            state.PositionYPx < targetPosY + targetH &&
            state.PositionYPx + height > targetPosY;

        bool flag = state.VelocityXPx == 0f && state.VelocityYPx == 0f &&
            !ctx.JustHit;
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
        int num21 = 30;
        bool flag20 = false;
        bool flag21 = false;
        bool flag22 = false;
        bool flag23 = false;
        bool flag24 = false;
        float num23 = 1f;
        float num24 = 0.07f;
        float num25 = 0.8f;
        int num27 = 1;
        bool flag27 = false;
        float num28 = 5f;
        float num29 = 3f;
        float num30 = 8f;
        float amount = 0.05f;
        float amount2 = 0.04f;
        float amount3 = 0.1f;
        bool flag30 = true;
        int projClassicDamage = 0;
        int projExpertDamage = 0;

        // case 620
        flag27 = ctx.Wet;
        flag30 = false;
        flag16 = true;
        num20 = Ai107SharkBreathCooldown;
        num19 = Ai107SharkHitCooldown;
        flag21 = !ctx.DayTime;
        flag24 = true;
        flag12 = true;
        flag15 = state.Ai1 > 40f;
        num8 = Ai107SharkBurstTicks;
        num9 = 40;
        if (state.Ai1 > 10f && state.Ai1 <= 40f &&
            (int)state.Ai1 % 5 == 0)
            num9 = (int)state.Ai1 - 1;
        num12 = Ai107SharkProjectileId;
        vectorX -= 4f * state.Direction;
        vectorY -= 20f;
        num15 = Ai107SharkLead;
        num16 = Ai107SharkShotSpreadPx;
        num13 = Ai107SharkTriggerRangePx;
        num10 = Ai107SharkShotSpeedPx;
        num17 = 1;
        num18 = 0f;
        projClassicDamage = Ai107SharkShotDamageClassic;
        projExpertDamage = Ai107SharkShotDamageExpert;
        num23 = Ai107SharkMaxSpeedPx;
        num24 = 0.07f * 3f;
        num25 = Ai107SharkDamp;
        if (state.Ai0 > 0f)
        {
            if (state.Ai1 == 40f)
                events.ShotSound = true;
            else if (state.Ai1 == 60f)
                events.BreathInSound = true;
        }

        if (state.Alpha == Ai107SharkAlphaStart)
        {
            state.SpriteDirection = state.Direction;
            state.VelocityYPx = Ai107SharkSpawnJumpPx;
            events.SpawnDustBurst = true;
        }
        state.Alpha -= Ai107SharkAlphaStep;
        if (state.Alpha < 0f) state.Alpha = 0f;
        if (state.Alpha != 0f)
            events.TrailDust = true;
        if (nextInt(0, 3) == 0)
            events.IdleDust = true;

        if (ctx.DayTime)
        {
            flag12 = false;
            flag24 = false;
            flag23 = true;
        }
        else
        {
            bool targetBottomAboveTop = ctx.TargetAlive &&
                targetBottom < state.PositionYPx;
            bool sameX = ctx.TargetAlive &&
                MathF.Abs(centerX - ctx.TargetCenterXPx) <
                width * Ai107SharkLeapRangeWidths;
            if (!(state.VelocityYPx != 0f || !targetBottomAboveTop ||
                  !sameX || !ctx.CanHitBox))
            {
                int num32 = (int)((state.PositionYPx + height - 16f -
                    targetBottom) / 16f);
                if (num32 < 27)
                {
                    if (num32 < 11)
                        state.VelocityYPx = -Ai107SharkLeapSpeed1;
                    else if (num32 < 15)
                        state.VelocityYPx = -Ai107SharkLeapSpeed2;
                    else if (num32 < 19)
                        state.VelocityYPx = -Ai107SharkLeapSpeed3;
                    else
                        state.VelocityYPx = -Ai107SharkLeapSpeed4;
                    events.LeapOutOfWater = true;
                }
            }
        }

        if (flag27)
        {
            if (ctx.BlockedX)
                state.VelocityXPx = -ctx.OldVelocityXPx;
            if (state.VelocityXPx != 0f)
                state.Direction = Math.Sign(state.Direction);
            if (ctx.TargetAlive && ctx.CanHitBox)
            {
                float targetVx = ctx.TargetCenterXPx - centerX;
                float targetVy = ctx.TargetCenterYPx - centerY;
                float len = MathF.Sqrt(targetVx * targetVx +
                    targetVy * targetVy);
                if (len > 0.0001f)
                {
                    targetVx = targetVx / len * num28;
                    targetVy = targetVy / len * num28;
                }
                else
                {
                    targetVx = 0f;
                    targetVy = 0f;
                }
                state.VelocityXPx += (targetVx - state.VelocityXPx) * amount;
                state.VelocityYPx += (targetVy - state.VelocityYPx) * amount;
            }
            else
            {
                float num56 = num28;
                if (state.VelocityYPx > 0f) num56 = num29;
                if (state.VelocityYPx < 0f) num56 = num30;
                float dirX = state.Direction;
                float dirY = -1f;
                float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
                if (len > 0.0001f)
                {
                    dirX = dirX / len * num56;
                    dirY = dirY / len * num56;
                }
                float lerpAmount = num56 < num28 ? amount2 : amount3;
                state.VelocityXPx += (dirX - state.VelocityXPx) * lerpAmount;
                state.VelocityYPx += (dirY - state.VelocityYPx) * lerpAmount;
            }
            state.PositionXPx += state.VelocityXPx;
            state.PositionYPx += state.VelocityYPx;
            state.Rotation = 0f;
            return state;
        }

        if (flag12 && state.Ai0 > 0f)
            flag18 = false;
        if (flag12 && state.Ai1 > 0f)
            flag22 = true;

        if (flag18)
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
                if (flag30)
                {
                    state.PositionXPx += state.Direction * width * 2f;
                }
            }
        }

        if (!flag20)
        {
            if (state.Ai3 < num21 && flag21)
            {
                if (ctx.TargetAlive)
                {
                    state.Direction = ctx.TargetCenterXPx >= centerX ? 1 : -1;
                    state.DirectionY = ctx.TargetCenterYPx >= centerY ? 1 : -1;
                }
            }
            else if (!flag22)
            {
                if (flag23)
                    events.DayDespawn = true;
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
                        float len = MathF.Sqrt(v2x * v2x + v2y * v2y);
                        float n2x = 0f, n2y = -1f;
                        if (len > 0.0001f)
                        {
                            n2x = v2x / len;
                            n2y = v2y / len;
                        }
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
                        if (MathF.Abs(vector9Y) > MathF.Abs(vector9X) * 2f)
                            state.Ai0 = vector9Y > 0f ? 1 : 5;
                        else if (MathF.Abs(vector9X) > MathF.Abs(vector9Y) * 2f)
                            state.Ai0 = 3f;
                        else
                            state.Ai0 = vector9Y > 0f ? 2 : 4;
                        if (flag16)
                            state.Direction = vector9X > 0f ? 1 : -1;
                    }
                    if (state.VelocityYPx != 0f || state.Ai1 <= 0f)
                    {
                        bool flag34 = num20 != 0f && state.Ai1 <= 0f;
                        state.Ai0 = 0f;
                        state.Ai1 = flag34 ? num20 : 0f;
                    }
                    else
                    {
                        state.VelocityXPx *= 0.9f;
                        state.SpriteDirection = state.Direction * num27;
                    }
                }
                if (state.Ai0 <= 0f && state.VelocityYPx == 0f &&
                    state.Ai1 <= 0f && ctx.TargetAlive && ctx.CanHitBox)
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
                        events.AttackTriggered = true;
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

        if (!(ctx.OnGround && state.VelocityYPx >= 0f))
        {
            state.VelocityYPx += Ai107SharkGravityPx;
            if (state.VelocityYPx > Ai107SharkMaxFallPx)
                state.VelocityYPx = Ai107SharkMaxFallPx;
        }
        state.PositionXPx += state.VelocityXPx;
        state.PositionYPx += state.VelocityYPx;
        state.Rotation = 0f;
        _ = flag;
        return state;
    }

    private Main? Ai107SharkMain() =>
        Player?.MainScene ?? GetTree()?.CurrentScene as Main;

    private bool _ai107SharkActive;
    private Ai107SharkState _ai107SharkState;
    private Ai107SharkEvents _ai107SharkEvents;
    private float _ai107SharkAccumulator;
    private float _ai107SharkAnchorZ;
    private bool _ai107SharkOnGround;
    private bool _ai107SharkBlockedX;
    private float _ai107SharkOldVx;
    private bool _ai107SharkJustHit;
    private bool _ai107SharkShotSoundAdapted;
    private bool _ai107SharkShotSoundToSkip;
    private bool _ai107SharkDayDespawnRequested;

    public bool IsAi107Shark => _ai107SharkActive;
    public Ai107SharkState Ai107SharkSnapshot => _ai107SharkState;
    public float Ai107SharkCenterXPx => Ai107SharkStateCenterXPx(_ai107SharkState);
    public float Ai107SharkCenterYPx => Ai107SharkStateCenterYPx(_ai107SharkState);
    public float Ai107SharkVelocityXPx => _ai107SharkState.VelocityXPx;
    public float Ai107SharkVelocityYPx => _ai107SharkState.VelocityYPx;
    public float Ai107SharkAi0 => _ai107SharkState.Ai0;
    public float Ai107SharkAi1 => _ai107SharkState.Ai1;
    public float Ai107SharkAi2 => _ai107SharkState.Ai2;
    public float Ai107SharkAi3 => _ai107SharkState.Ai3;
    public float Ai107SharkAlpha => _ai107SharkState.Alpha;
    public int Ai107SharkDirection => _ai107SharkState.Direction;
    public int Ai107SharkSpriteDirection => _ai107SharkState.SpriteDirection;
    public int Ai107SharkTicksProcessed { get; private set; }
    public int Ai107SharkBreathSoundCount { get; private set; }
    public int Ai107SharkShotSoundCount { get; private set; }
    public int Ai107SharkProjectilesSpawned { get; private set; }
    public bool Ai107SharkDayDespawnRequestedProperty => _ai107SharkDayDespawnRequested;
    public bool Ai107SharkGrounded => _ai107SharkOnGround;

    private void InitializeAi107Shark(Vector3 worldPos)
    {
        _ai107SharkActive = NpcId == 620;
        if (!_ai107SharkActive) return;
        _ai107SharkState = new Ai107SharkState
        {
            PositionXPx = worldPos.X / Ai107SharkPixel -
                Ai107SharkWidthPx * 0.5f,
            PositionYPx = -worldPos.Y / Ai107SharkPixel -
                Ai107SharkHeightPx * 0.5f,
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
            Alpha = Ai107SharkAlphaStart,
            WidthPx = Ai107SharkWidthPx,
            HeightPx = Ai107SharkHeightPx,
        };
        _ai107SharkAnchorZ = worldPos.Z;
        _ai107SharkAccumulator = 0f;
        Ai107SharkTicksProcessed = 0;
        Ai107SharkBreathSoundCount = 0;
        Ai107SharkShotSoundCount = 0;
        Ai107SharkProjectilesSpawned = 0;
        _ai107SharkDayDespawnRequested = false;
        _ai107SharkOnGround = false;
        _ai107SharkBlockedX = false;
        _ai107SharkOldVx = 0f;
        _ai107SharkJustHit = false;
        _ai107SharkShotSoundAdapted = false;
        _ai107SharkShotSoundToSkip = false;
        ScanAi107SharkTarget(out float tx, out _, out bool alive);
        if (alive)
        {
            _ai107SharkState.Direction =
                tx >= Ai107SharkStateCenterXPx(_ai107SharkState) ? 1 : -1;
            _ai107SharkState.SpriteDirection = _ai107SharkState.Direction;
        }
        SettleAi107SharkTerrain();
    }

    private Vector3 Ai107SharkPixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai107SharkPixel, -yScreenPx * Ai107SharkPixel,
            _ai107SharkAnchorZ);

    private bool Ai107SharkBoxSolidAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx, float widthPx, float heightPx)
    {
        Vector3 center = Ai107SharkPixelToWorld(centerXPx, centerYPx);
        Vector3 local = terrain.ToLocal(center);
        float halfW = widthPx * Ai107SharkPixel * 0.5f / Constants.BlockSize;
        float halfH = heightPx * Ai107SharkPixel * 0.5f / Constants.BlockSize;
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

    private bool Ai107SharkSupportAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx, float widthPx, float heightPx) =>
        Ai107SharkBoxSolidAt(tool, terrain, centerXPx, centerYPx + 2f,
            widthPx, heightPx);

    private void SettleAi107SharkTerrain()
    {
        var terrain = Ai107SharkMain()?.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        float cx = Ai107SharkStateCenterXPx(_ai107SharkState);
        float cy = Ai107SharkStateCenterYPx(_ai107SharkState);
        int guard = 0;
        while (Ai107SharkBoxSolidAt(tool, terrain, cx, cy,
                   Ai107SharkWidthPx, Ai107SharkHeightPx) && guard++ < 200)
        {
            cy -= 4f;
            _ai107SharkState.PositionYPx -= 4f;
        }
        _ai107SharkOnGround = Ai107SharkSupportAt(tool, terrain, cx, cy,
            Ai107SharkWidthPx, Ai107SharkHeightPx);
        GlobalPosition = Ai107SharkPixelToWorld(cx, cy);
    }

    private void ScanAi107SharkTarget(out float tx, out float ty, out bool alive)
    {
        float cx = Ai107SharkStateCenterXPx(_ai107SharkState);
        float cy = Ai107SharkStateCenterYPx(_ai107SharkState);
        tx = cx;
        ty = cy;
        alive = false;
        Node3D? target = null;
        if (Player != null && GodotObject.IsInstanceValid(Player) &&
            !Player.IsDead)
            target = Player;
        else
        {
            var tree = GetTree();
            if (tree != null)
            {
                foreach (Node node in tree.GetNodesInGroup("player"))
                {
                    if (node is Node3D p && GodotObject.IsInstanceValid(p) &&
                        !p.IsQueuedForDeletion())
                    {
                        if (p is Player player && player.IsDead) continue;
                        target = p;
                        break;
                    }
                }
            }
        }
        if (target == null) return;
        Vector3 world = target.GlobalPosition;
        tx = world.X / Ai107SharkPixel;
        ty = -world.Y / Ai107SharkPixel;
        alive = true;
    }

    private static bool Ai107SharkTileSolid(VoxelTool tool, int tileX,
        int tileScreenY, int cellZ) =>
        Blocks.IsFullSolidModel((int)tool.GetVoxel(
            new Vector3I(tileX, -tileScreenY - 1, cellZ)));

    private static bool Ai107SharkCanHitTiles(VoxelTool tool, int cellZ,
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
                if (Ai107SharkTileSolid(tool, x1, y1 - 1, cellZ) &&
                    Ai107SharkTileSolid(tool, x1, y1 + 1, cellZ))
                    return false;
            }
            else
            {
                y1 += y1 >= y2 ? -1 : 1;
                if (Ai107SharkTileSolid(tool, x1 - 1, y1, cellZ) &&
                    Ai107SharkTileSolid(tool, x1 + 1, y1, cellZ))
                    return false;
            }
            if (Ai107SharkTileSolid(tool, x1, y1, cellZ))
                return false;
        }
        return true;
    }

    private bool Ai107SharkCanHitLine(float selfXPx, float selfYPx,
        float targetXPx, float targetYPx)
    {
        var terrain = Ai107SharkMain()?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 from = Ai107SharkPixelToWorld(selfXPx, selfYPx);
        Vector3 to = Ai107SharkPixelToWorld(targetXPx, targetYPx);
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    private int Ai107SharkNextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai107SharkNextFloatRuntime() => (float)GD.Randf();

    private void TickAi107Shark(float dt)
    {
        if (!_ai107SharkActive)
            InitializeAi107Shark(GlobalPosition);
        if (!_ai107SharkActive || IsDead || dt <= 0f) return;
        _ai107SharkAccumulator += dt * 60f;
        int steps = (int)_ai107SharkAccumulator;
        if (steps <= 0) return;
        _ai107SharkAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107SharkRuntimeTick();
        }
    }

    private void StepAi107SharkRuntimeTick()
    {
        var main = Ai107SharkMain();
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        ScanAi107SharkTarget(out float tx, out float ty, out bool targetAlive);
        float cx = Ai107SharkStateCenterXPx(_ai107SharkState);
        float cy = Ai107SharkStateCenterYPx(_ai107SharkState);
        float w = _ai107SharkState.WidthPx;
        float h = _ai107SharkState.HeightPx;
        if (terrain != null && tool != null)
        {
            _ai107SharkOnGround = Ai107SharkSupportAt(tool, terrain,
                cx, cy, w, h);
        }
        int cellZ = 0;
        if (terrain != null && tool != null)
        {
            cellZ = Mathf.FloorToInt(
                terrain.ToLocal(Ai107SharkPixelToWorld(0f, 0f)).Z);
        }
        bool canHit = targetAlive && (terrain == null || tool == null ||
            Ai107SharkCanHitTiles(tool, cellZ, cx, cy, tx, ty));
        bool canHitLine = canHit || (targetAlive &&
            Ai107SharkCanHitLine(cx, cy, tx, ty));
        bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) !=
            FluidType.None;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool dayTime = bloodMoon &&
            main?.DayCycleNode?.IsNight == false;
        var ctx = new Ai107SharkContext
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetWidthPx = 20f,
            TargetHeightPx = 42f,
            CanHitBox = canHit,
            CanHitBoxLine = canHitLine,
            OnGround = _ai107SharkOnGround && !wet,
            Wet = wet,
            DayTime = dayTime,
            JustHit = _ai107SharkJustHit,
            Confused = false,
            BlockedX = _ai107SharkBlockedX,
            OldVelocityXPx = _ai107SharkOldVx,
        };
        float oldCx = cx;
        float oldCy = cy;
        _ai107SharkState = StepAi107Shark(_ai107SharkState, ctx,
            Ai107SharkNextIntRuntime, Ai107SharkNextFloatRuntime,
            ref _ai107SharkEvents);
        _ai107SharkJustHit = false;
        Ai107SharkTicksProcessed++;
        ApplyAi107SharkEvents();
        if (IsDead || IsQueuedForDeletion()) return;

        _ai107SharkBlockedX = false;
        _ai107SharkOnGround = false;
        if (terrain != null && tool != null)
        {
            float newW = _ai107SharkState.WidthPx;
            float newH = _ai107SharkState.HeightPx;
            float newCx = Ai107SharkStateCenterXPx(_ai107SharkState);
            float newCy = Ai107SharkStateCenterYPx(_ai107SharkState);
            if (MathF.Abs(_ai107SharkState.VelocityXPx) > 0.0001f &&
                !Ai107SharkBoxSolidAt(tool, terrain, oldCx, oldCy, newW, newH) &&
                Ai107SharkBoxSolidAt(tool, terrain, newCx, oldCy, newW, newH))
            {
                _ai107SharkOldVx = _ai107SharkState.VelocityXPx;
                _ai107SharkState.PositionXPx -= _ai107SharkState.VelocityXPx;
                _ai107SharkState.VelocityXPx = 0f;
                _ai107SharkBlockedX = true;
                newCx = Ai107SharkStateCenterXPx(_ai107SharkState);
            }
            if (Ai107SharkBoxSolidAt(tool, terrain, newCx, newCy, newW, newH))
            {
                bool wasFalling = _ai107SharkState.VelocityYPx > 0f;
                _ai107SharkState.PositionYPx -= _ai107SharkState.VelocityYPx;
                _ai107SharkState.VelocityYPx = 0f;
                if (wasFalling) _ai107SharkOnGround = true;
                newCy = Ai107SharkStateCenterYPx(_ai107SharkState);
            }
            if (!_ai107SharkOnGround)
                _ai107SharkOnGround = Ai107SharkSupportAt(tool, terrain,
                    newCx, newCy, newW, newH);
        }
        GlobalPosition = Ai107SharkPixelToWorld(
            Ai107SharkStateCenterXPx(_ai107SharkState),
            Ai107SharkStateCenterYPx(_ai107SharkState));
        Velocity = Vector3.Zero;
        _model3d?.SetOpacity(Mathf.Clamp(
            1f - _ai107SharkState.Alpha / 255f, 0f, 1f));
    }

    private void ApplyAi107SharkEvents()
    {
        var ev = _ai107SharkEvents;
        if (ev.SpawnDustBurst)
        {
            SpawnDust(Ai107SharkSpawnDustCount, DustColor(NpcId), 1.8f, 0.09f);
        }
        if (ev.TrailDust)
            SpawnDust(2, DustColor(NpcId), 1.3f, 0.08f);
        if (ev.IdleDust)
            SpawnDust(1, DustColor(NpcId), 0.9f, 0.06f);
        if (ev.LeapOutOfWater)
            SpawnDust(4, DustColor(NpcId), 1.5f, 0.08f);
        if (ev.BreathInSound)
        {
            PlaySoundVariant("dd2_drakin_breath_in");
            Ai107SharkBreathSoundCount++;
            AttackSoundCount++;
        }
        if (ev.ShotSound)
        {
            if (_ai107SharkShotSoundToSkip)
                _ai107SharkShotSoundToSkip = false;
            else
            {
                PlaySoundVariant("dd2_drakin_shot");
                Ai107SharkShotSoundCount++;
                AttackSoundCount++;
            }
        }
        if (ev.AttackTriggered)
        {
            _ai107SharkShotSoundAdapted = false;
            _ai107SharkShotSoundToSkip = false;
        }
        if (ev.DayDespawn)
            _ai107SharkDayDespawnRequested = true;
        if (!ev.ProjectileFired) return;
        if (!_ai107SharkShotSoundAdapted)
        {
            _ai107SharkShotSoundAdapted = true;
            _ai107SharkShotSoundToSkip = true;
            PlaySoundVariant("dd2_drakin_shot");
            Ai107SharkShotSoundCount++;
            AttackSoundCount++;
        }
        var main = Ai107SharkMain();
        int damage = ResolveAi107SharkProjectileDamage(
            ev.ProjectileDamageClassic, ev.ProjectileDamageExpert,
            main?.WorldDifficulty);
        Vector3 origin = Ai107SharkPixelToWorld(
            ev.ProjectileOriginXPx, ev.ProjectileOriginYPx);
        Vector3 velocity = new(
            ev.ProjectileVelocityXPx * Ai107SharkPixel * 60f,
            -ev.ProjectileVelocityYPx * Ai107SharkPixel * 60f, 0f);
        var proj = SpawnBloodProjectile("HemogoblinShot",
            "Projectile_811", origin, velocity, damage, 0.36f, 4.2f,
            new Color(0.96f, 0.18f, 0.26f), 0.024f);
        if (proj == null) return;
        Ai107SharkProjectilesSpawned++;
        BloodShotsFiredCount++;
        AttackCount++;
        LastAttackName = "HemogoblinShot";
        SpawnDust(3, DustColor(NpcId), 1.6f, 0.085f);
    }

    public void PlaceAi107SharkForTest(Vector3 worldPos, int direction,
        float ai0, float ai1, float alpha, bool onGround = false,
        bool wet = false)
    {
        _ = wet;
        if (!_ai107SharkActive)
            InitializeAi107Shark(worldPos);
        if (!_ai107SharkActive) return;
        _ai107SharkState.PositionXPx = worldPos.X / Ai107SharkPixel -
            Ai107SharkWidthPx * 0.5f;
        _ai107SharkState.PositionYPx = -worldPos.Y / Ai107SharkPixel -
            Ai107SharkHeightPx * 0.5f;
        _ai107SharkState.VelocityXPx = 0f;
        _ai107SharkState.VelocityYPx = 0f;
        _ai107SharkState.Direction = direction;
        _ai107SharkState.SpriteDirection = direction;
        _ai107SharkState.Ai0 = ai0;
        _ai107SharkState.Ai1 = ai1;
        _ai107SharkState.Ai2 = 0f;
        _ai107SharkState.Ai3 = 0f;
        _ai107SharkState.Alpha = alpha;
        _ai107SharkState.WidthPx = Ai107SharkWidthPx;
        _ai107SharkState.HeightPx = Ai107SharkHeightPx;
        _ai107SharkAnchorZ = worldPos.Z;
        _ai107SharkAccumulator = 0f;
        _ai107SharkOnGround = onGround;
        _ai107SharkBlockedX = false;
        _ai107SharkOldVx = 0f;
        _ai107SharkJustHit = false;
        _ai107SharkShotSoundAdapted = false;
        _ai107SharkShotSoundToSkip = false;
        _ai107SharkDayDespawnRequested = false;
        GlobalPosition = worldPos;
    }

    public void AdvanceAi107SharkForTest(int ticks)
    {
        if (!_ai107SharkActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi107SharkRuntimeTick();
        }
    }
}
