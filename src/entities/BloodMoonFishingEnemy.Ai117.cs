using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC 618 Dreadnautilus / Blood Nautilus AI_117
/// (NPC.cs 39938-40290, BloodNautilus_GetMouthPositionAndRotation 55932-55944,
/// BloodNautilus_CallForHelp 40257-40290). All AI math stays in vanilla screen
/// pixels (+X right, +Y down); runtime maps +X to world +X, +Y to world -Y and
/// keeps the entity's spawn Z as a fixed 2D plane.
/// </summary>
public partial class BloodMoonFishingEnemy
{
    public const float Ai117Pixel = 0.03125f;
    public const float Ai117MoveAccelPx = 0.15f;
    public const float Ai117DesiredSpeedPx = 7.5f;
    public const float Ai117HoverTicks = 60f;
    public const float Ai117ChargeWindupTicks = 90f;
    public const float Ai117ChargeDashTicks = 180f;
    public const float Ai117BarrageWindupTicks = 90f;
    public const float Ai117BarrageWindowTicks = 90f;
    public const int Ai117BarrageBurstCount = 3;
    public const int Ai117BarrageBurstPeriod = 30;
    public const int Ai117BarrageBurstMin = 5;
    public const int Ai117BarrageBurstMaxExclusive = 11;
    public const float Ai117BarrageJitterPx = 6f;
    public const float Ai117SummonTicks = 180f;
    public const float Ai117EmergeTicks = 50f;
    public const float Ai117EmergeDamp = 0.98f;
    public const float Ai117RetargetDistancePx = 2000f;
    public const float Ai117MouthOffsetPx = 50f;
    public const float Ai117MouthAngleOffset = 0.47123894f;
    public const float Ai117ChargeSpeedPx = 16f;
    public const float Ai117ChargeAimFactor = 1.5f;
    public const float Ai117ChargeAimMinDistancePx = 150f;
    public const float Ai117BarrageWindupDamp = 0.95f;
    public const float Ai117BarrageDamp = 0.9f;
    public const float Ai117BarrageRecoilPx = 8f;
    public const int Ai117BarrageShotNormalDamage = 30;
    public const float Ai117BarrageShotExpertDamage = 25f;
    public const float Ai117ShotSpeedPx = 10f;
    public const float Ai117ShotJitterPx = 6f;
    public const float Ai117MouthShotForwardPx = 5f;
    public const float Ai117LightR = 1f;
    public const float Ai117LightG = 0.5f;
    public const float Ai117LightB = 0.5f;
    public const int Ai117SummonMarkerProjectileId = 813;
    public const int Ai117SummonMaxSquids = 3;
    public const int Ai117MarkerSpawnTick = 90;
    public const int Ai117MarkerFadeStartTick = 120;
    public const int Ai117MarkerFadeEndTick = 180;
    public const int Ai117MarkerToneDustId = 5;
    public const int Ai117MarkerAltDustId = 240;
    public const float Ai117ShotLifeSeconds = 60f;

    public struct Ai117State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
        public int Alpha;
        public bool TargetSelected;
        public bool ReflectsProjectiles;
    }

    public struct Ai117Context
    {
        public bool PlayerAlive;
        public bool DayTime;
        public bool BloodMoon;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public bool SolidCollisionAtCenter;
    }

    public struct Ai117Shot
    {
        public float PositionXPx;
        public float PositionYPx;
        public float VelocityXPx;
        public float VelocityYPx;
    }

    public sealed class Ai117TickEvents
    {
        public bool Item170Cue;
        public bool Item172Cue;
        public bool BarrageBurst;
        public bool CallForHelp;
        public bool EmergenceDustRing;
        public bool EnteredAttack;
        public int NewAttackState = -1;
        public float LightFactor;

        public void Reset()
        {
            Item170Cue = false;
            Item172Cue = false;
            BarrageBurst = false;
            CallForHelp = false;
            EmergenceDustRing = false;
            EnteredAttack = false;
            NewAttackState = -1;
            LightFactor = 0f;
        }
    }

    public delegate int Ai117NextInt(int minInclusive, int maxExclusive);
    public delegate float Ai117NextFloat();

    public struct Ai117MarkerState
    {
        public float Ai0;
        public float Scale;
        public float Alpha;
        public float Rotation;
        public bool SpawnSquidThisTick;
        public bool SoundAt90;
        public bool Finished;
    }

    private bool _ai117Active;
    private Ai117State _ai117State;
    private float _ai117TickAccumulator;
    private float _ai117AnchorZ;
    private readonly List<Ai117Shot> _ai117Shots = [];
    private readonly Ai117TickEvents _ai117Events = new();

    public bool IsAi117Dreadnautilus => _ai117Active;
    public Ai117State Ai117Snapshot => _ai117State;
    public float Ai117Ai0 => _ai117State.Ai0;
    public float Ai117Ai1 => _ai117State.Ai1;
    public float Ai117Ai2 => _ai117State.Ai2;
    public float Ai117Ai3 => _ai117State.Ai3;
    public float Ai117CenterXPx => _ai117State.CenterXPx;
    public float Ai117CenterYPx => _ai117State.CenterYPx;
    public float Ai117VelocityXPx => _ai117State.VelocityXPx;
    public float Ai117VelocityYPx => _ai117State.VelocityYPx;
    public float Ai117Rotation => _ai117State.Rotation;
    public int Ai117Direction => _ai117State.Direction;
    public int Ai117SpriteDirection => _ai117State.SpriteDirection;
    public int Ai117Alpha => _ai117State.Alpha;
    public bool Ai117ReflectsProjectiles => _ai117State.ReflectsProjectiles;
    public int Ai117TicksProcessed { get; private set; }
    public int Ai117BarrageBursts { get; private set; }
    public int Ai117BarrageShotsSpawned { get; private set; }
    public int Ai117CallForHelpRequests { get; private set; }
    public int Ai117MarkersSpawned { get; private set; }
    public int Ai117SquidsSpawned => DreadnautilusSquidsSummoned;
    public float Ai117LightFactor { get; private set; }
    public int Ai117LastShotDamage { get; private set; }
    public float Ai117LastShotDirectionXPx { get; private set; }
    public float Ai117LastShotDirectionYPx { get; private set; }
    public int Ai117SummonMarkerSpawnTick => Ai117MarkerSpawnTick;

    public static Ai117State InitialAi117State(float centerXPx, float centerYPx) =>
        new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = 1,
            SpriteDirection = 1,
            Alpha = 0,
        };

    private static Ai117State RuntimeInitialAi117State(float centerXPx, float centerYPx)
    {
        var state = InitialAi117State(centerXPx, centerYPx);
        // Vanilla fresh NPCs have target=255 (ClearTarget in SetDefaults); the first
        // Update enters localAI[0] init (alpha 255, ai[0] -1) and runs AI_117.
        state.LocalAi0 = 1f;
        state.Alpha = 255;
        state.Ai0 = -1f;
        return state;
    }

    private void InitializeAi117(Vector3 worldPos)
    {
        _ai117Active = true;
        _ai117State = RuntimeInitialAi117State(
            worldPos.X / Ai117Pixel, -worldPos.Y / Ai117Pixel);
        _ai117AnchorZ = worldPos.Z;
        _ai117TickAccumulator = 0f;
        _ai117Shots.Clear();
        _ai117Events.Reset();
        Ai117TicksProcessed = 0;
        Ai117BarrageBursts = 0;
        Ai117BarrageShotsSpawned = 0;
        Ai117CallForHelpRequests = 0;
        Ai117MarkersSpawned = 0;
        DreadnautilusSquidsSummoned = 0;
        Ai117LightFactor = 0f;
        Ai117LastShotDamage = 0;
        Ai117LastShotDirectionXPx = 0f;
        Ai117LastShotDirectionYPx = 0f;
    }

    private static float Ai117WrapAngle(float angle)
    {
        angle -= MathF.Tau * MathF.Floor((angle + MathF.PI) / MathF.Tau);
        if (angle > MathF.PI)
            angle -= MathF.Tau;
        return angle;
    }

    private static float Ai117Lerp(float from, float to, float amount) =>
        from + (to - from) * amount;

    private static float Ai117AngleLerp(float curAngle, float targetAngle, float amount)
    {
        float angle;
        if (targetAngle < curAngle)
        {
            float num = targetAngle + MathF.PI * 2f;
            angle = num - curAngle > curAngle - targetAngle
                ? Ai117Lerp(curAngle, targetAngle, amount)
                : Ai117Lerp(curAngle, num, amount);
        }
        else
        {
            if (targetAngle <= curAngle)
                return curAngle;
            float num = targetAngle - MathF.PI * 2f;
            angle = targetAngle - curAngle > curAngle - num
                ? Ai117Lerp(curAngle, num, amount)
                : Ai117Lerp(curAngle, targetAngle, amount);
        }
        return Ai117WrapAngle(angle);
    }

    private static float Ai117AngleTowards(float curAngle, float targetAngle, float maxChange)
    {
        curAngle = Ai117WrapAngle(curAngle);
        targetAngle = Ai117WrapAngle(targetAngle);
        if (curAngle < targetAngle)
        {
            if (targetAngle - curAngle > MathF.PI)
                curAngle += MathF.PI * 2f;
        }
        else if (curAngle - targetAngle > MathF.PI)
        {
            curAngle -= MathF.PI * 2f;
        }
        curAngle += Math.Clamp(targetAngle - curAngle, -maxChange, maxChange);
        return Ai117WrapAngle(curAngle);
    }

    private static void Ai117SimpleFlyMovement(ref Ai117State state,
        float desiredX, float desiredY)
    {
        if (state.VelocityXPx < desiredX)
        {
            state.VelocityXPx += Ai117MoveAccelPx;
            if (state.VelocityXPx < 0f && desiredX > 0f)
                state.VelocityXPx += Ai117MoveAccelPx;
        }
        else if (state.VelocityXPx > desiredX)
        {
            state.VelocityXPx -= Ai117MoveAccelPx;
            if (state.VelocityXPx > 0f && desiredX < 0f)
                state.VelocityXPx -= Ai117MoveAccelPx;
        }
        if (state.VelocityYPx < desiredY)
        {
            state.VelocityYPx += Ai117MoveAccelPx;
            if (state.VelocityYPx < 0f && desiredY > 0f)
                state.VelocityYPx += Ai117MoveAccelPx;
        }
        else if (state.VelocityYPx > desiredY)
        {
            state.VelocityYPx -= Ai117MoveAccelPx;
            if (state.VelocityYPx > 0f && desiredY < 0f)
                state.VelocityYPx -= Ai117MoveAccelPx;
        }
    }

    private static float Ai117AngleTo(float dx, float dy) =>
        dx == 0f && dy == 0f ? 0f : MathF.Atan2(dy, dx);

    private static float Ai117NormalizeX(float dx, float dy, float fallbackX)
    {
        float len = MathF.Sqrt(dx * dx + dy * dy);
        return len == 0f ? fallbackX : dx / len;
    }

    private static float Ai117NormalizeY(float dx, float dy, float fallbackY)
    {
        float len = MathF.Sqrt(dx * dx + dy * dy);
        return len == 0f ? fallbackY : dy / len;
    }

    public static void Ai117GetMouthPositionAndRotation(float centerXPx,
        float centerYPx, float rotation, int spriteDirection,
        out float mouthXPx, out float mouthYPx, out float dirXPx, out float dirYPx)
    {
        float angle = rotation + Ai117MouthAngleOffset * spriteDirection;
        if (spriteDirection == -1)
            angle += MathF.PI;
        dirXPx = MathF.Cos(angle);
        dirYPx = MathF.Sin(angle);
        mouthXPx = centerXPx + dirXPx * Ai117MouthOffsetPx;
        mouthYPx = centerYPx + dirYPx * Ai117MouthOffsetPx;
    }

    public static int ResolveAi117ShotNormalDamage(string? difficulty)
    {
        // GetAttackDamage_ForProjectiles(30, 25): Utils.Remap(difficulty,
        // Classic=1, Expert=2, 30, 25) with default clamped=true.
        return difficulty is "Expert" or "Master" or "Legendary"
            ? (int)Ai117BarrageShotExpertDamage
            : Ai117BarrageShotNormalDamage;
    }

    public static float ResolveAi117HostileProjectileMultiplier(string? difficulty) =>
        difficulty switch
        {
            "Journey" => 0.5f,
            "Classic" => 1f,
            "Expert" => 2f,
            "Master" => 3f,
            "Legendary" => 3f,
            _ => 1f,
        };

    public static int ResolveAi117ShotDamage(string? difficulty) =>
        (int)(ResolveAi117ShotNormalDamage(difficulty) *
            ResolveAi117HostileProjectileMultiplier(difficulty));

    /// <summary>One fixed 60 Hz AI_117 tick (pure).</summary>
    public static Ai117State StepAi117State(Ai117State state,
        in Ai117Context ctx, List<Ai117Shot> shots, Ai117NextInt nextInt,
        Ai117NextFloat nextFloat, Ai117TickEvents events)
    {
        shots.Clear();
        events.Reset();

        if (state.LocalAi0 == 0f)
        {
            state.LocalAi0 = 1f;
            state.Alpha = 255;
            state.Ai0 = -1f;
        }

        if (!state.TargetSelected)
        {
            if (ctx.PlayerAlive)
                state.Direction = ctx.TargetCenterXPx < state.CenterXPx ? -1 : 1;
            state.Ai2 = state.Direction;
            state.TargetSelected = true;
        }

        float actualDx = ctx.TargetCenterXPx - state.CenterXPx;
        float actualDy = ctx.TargetCenterYPx - state.CenterYPx;
        float actualDist = MathF.Sqrt(actualDx * actualDx + actualDy * actualDy);
        if (!ctx.PlayerAlive || actualDist > Ai117RetargetDistancePx)
        {
            if (ctx.PlayerAlive)
                state.Direction = ctx.TargetCenterXPx < state.CenterXPx ? -1 : 1;
        }

        bool dataValid = ctx.PlayerAlive && !ctx.DayTime && ctx.BloodMoon;
        float targetX = dataValid ? ctx.TargetCenterXPx : 0f;
        float targetY = dataValid ? ctx.TargetCenterYPx : 0f;
        bool flag = false;
        int num9 = -1;
        int stateCode = (int)state.Ai0;

        if (stateCode == -1)
        {
            state.VelocityXPx *= Ai117EmergeDamp;
            state.VelocityYPx *= Ai117EmergeDamp;
            int num17 = targetX > state.CenterXPx ? 1 : targetX < state.CenterXPx ? -1 : 0;
            if (num17 != 0)
            {
                state.Direction = num17;
                state.SpriteDirection = -state.Direction;
            }
            if (state.LocalAi1 == 0f && state.Alpha < 100)
            {
                state.LocalAi1 = 1f;
                events.EmergenceDustRing = true;
            }
            if (state.Ai2 > 5f)
            {
                state.VelocityYPx = -2.5f;
                state.Alpha -= 10;
                if (ctx.SolidCollisionAtCenter)
                {
                    state.Alpha += 15;
                    if (state.Alpha > 150)
                        state.Alpha = 150;
                }
                if (state.Alpha < 0)
                    state.Alpha = 0;
            }
            state.Ai2 += 1f;
            if (state.Ai2 >= Ai117EmergeTicks)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }
        else if (stateCode == 0)
        {
            float destX = targetX + -state.Ai2 * 300f;
            float destY = targetY - 200f;
            float dx = destX - state.CenterXPx;
            float dy = destY - state.CenterYPx;
            if (MathF.Sqrt(dx * dx + dy * dy) > 50f)
            {
                float speed = Ai117DesiredSpeedPx;
                Ai117SimpleFlyMovement(ref state,
                    Ai117NormalizeX(dx, dy, 0f) * speed,
                    Ai117NormalizeY(dx, dy, 0f) * speed);
            }

            state.Direction = state.CenterXPx < targetX ? 1 : -1;
            float num15 = Ai117AngleTo(targetX - state.CenterXPx,
                targetY - state.CenterYPx) -
                Ai117MouthAngleOffset * state.SpriteDirection;
            if (state.SpriteDirection == -1)
                num15 += MathF.PI;
            if (state.SpriteDirection != state.Direction)
            {
                state.SpriteDirection = state.Direction;
                state.Rotation = -state.Rotation;
                num15 = -num15;
            }
            state.Rotation = Ai117AngleTowards(state.Rotation, num15, 0.02f);
            state.Ai1 += 1f;
            if (state.Ai1 > Ai117HoverTicks)
            {
                int num16 = (int)state.Ai3;
                if (num16 % 7 == 3)
                {
                    num9 = 3;
                }
                else if (num16 % 2 == 0)
                {
                    events.Item170Cue = true;
                    num9 = 2;
                }
                else
                {
                    events.Item170Cue = true;
                    num9 = 1;
                }
            }
        }
        else if (stateCode == 1)
        {
            state.Direction = state.CenterXPx < targetX ? 1 : -1;
            float num20 = Ai117AngleTo(state.CenterXPx - targetX,
                state.CenterYPx - targetY) -
                Ai117MouthAngleOffset * state.SpriteDirection;
            if (state.SpriteDirection == -1)
                num20 += MathF.PI;
            bool flag2 = state.Ai1 < Ai117ChargeWindupTicks;
            if (state.SpriteDirection != state.Direction && flag2)
            {
                state.SpriteDirection = state.Direction;
                state.Rotation = -state.Rotation;
                num20 = -num20;
            }
            if (state.Ai1 < Ai117ChargeWindupTicks)
            {
                if (state.Ai1 == Ai117ChargeWindupTicks - 1f)
                    events.Item172Cue = true;
                flag = true;
                state.VelocityXPx *= Ai117BarrageWindupDamp;
                state.VelocityYPx *= Ai117BarrageWindupDamp;
                state.Rotation = Ai117AngleLerp(state.Rotation, num20, 0.02f);
                Ai117GetMouthPositionAndRotation(state.CenterXPx, state.CenterYPx,
                    state.Rotation, state.SpriteDirection,
                    out _, out _, out _, out _);
            }
            else if (state.Ai1 < Ai117ChargeWindupTicks + Ai117ChargeDashTicks)
            {
                state.Rotation = Ai117AngleLerp(state.Rotation, num20, 0.05f);
                Ai117GetMouthPositionAndRotation(state.CenterXPx, state.CenterYPx,
                    state.Rotation, state.SpriteDirection,
                    out _, out _, out float mouthDirX, out float mouthDirY);
                float dist = MathF.Sqrt(
                    (targetX - state.CenterXPx) * (targetX - state.CenterXPx) +
                    (targetY - state.CenterYPx) * (targetY - state.CenterYPx));
                if (dist > Ai117ChargeAimMinDistancePx)
                {
                    float aimX = (targetX - state.CenterXPx) / dist;
                    float aimY = (targetY - state.CenterYPx) / dist;
                    state.VelocityXPx = mouthDirX * -Ai117ChargeSpeedPx +
                        aimX * Ai117ChargeAimFactor;
                    state.VelocityYPx = mouthDirY * -Ai117ChargeSpeedPx +
                        aimY * Ai117ChargeAimFactor;
                }
            }
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai117ChargeWindupTicks + Ai117ChargeDashTicks)
                num9 = 0;
        }
        else if (stateCode == 2)
        {
            state.Direction = state.CenterXPx < targetX ? 1 : -1;
            float num12 = Ai117AngleTo(targetX - state.CenterXPx,
                targetY - state.CenterYPx) -
                Ai117MouthAngleOffset * state.SpriteDirection;
            if (state.SpriteDirection == -1)
                num12 += MathF.PI;
            if (state.SpriteDirection != state.Direction)
            {
                state.SpriteDirection = state.Direction;
                state.Rotation = -state.Rotation;
                num12 = -num12;
            }
            state.Rotation = Ai117AngleLerp(state.Rotation, num12, 0.2f);
            if (state.Ai1 < Ai117BarrageWindupTicks)
            {
                state.VelocityXPx *= Ai117BarrageWindupDamp;
                state.VelocityYPx *= Ai117BarrageWindupDamp;
                Ai117GetMouthPositionAndRotation(state.CenterXPx, state.CenterYPx,
                    state.Rotation, state.SpriteDirection,
                    out _, out _, out _, out _);
            }
            else if (state.Ai1 < Ai117BarrageWindupTicks + Ai117BarrageWindowTicks)
            {
                state.VelocityXPx *= Ai117BarrageDamp;
                state.VelocityYPx *= Ai117BarrageDamp;
                float num13 = (state.Ai1 - Ai117BarrageWindupTicks) %
                    (Ai117BarrageWindowTicks / Ai117BarrageBurstCount);
                Ai117GetMouthPositionAndRotation(state.CenterXPx, state.CenterYPx,
                    state.Rotation, state.SpriteDirection,
                    out float mouthX, out float mouthY,
                    out float mouthDirX, out float mouthDirY);
                if (num13 < Ai117BarrageWindowTicks / Ai117BarrageBurstCount * 0.8f)
                {
                    // Dust burst proxy (handled by runtime event via non-burst ticks
                    // omitted; burst ticks always spawn dust).
                }
                if ((int)num13 == 0)
                {
                    state.VelocityXPx += mouthDirX * -Ai117BarrageRecoilPx;
                    state.VelocityYPx += mouthDirY * -Ai117BarrageRecoilPx;
                    int num14 = nextInt(Ai117BarrageBurstMin,
                        Ai117BarrageBurstMaxExclusive);
                    float baseVx = mouthDirX * Ai117ShotSpeedPx;
                    float baseVy = mouthDirY * Ai117ShotSpeedPx;
                    float spawnX = mouthX - mouthDirX * Ai117MouthShotForwardPx;
                    float spawnY = mouthY - mouthDirY * Ai117MouthShotForwardPx;
                    for (int k = 0; k < num14; k++)
                    {
                        float jitterX = nextFloat() * (Ai117ShotJitterPx * 2f) -
                            Ai117ShotJitterPx;
                        float jitterY = nextFloat() * (Ai117ShotJitterPx * 2f) -
                            Ai117ShotJitterPx;
                        shots.Add(new Ai117Shot
                        {
                            PositionXPx = spawnX,
                            PositionYPx = spawnY,
                            VelocityXPx = baseVx + jitterX,
                            VelocityYPx = baseVy + jitterY,
                        });
                    }
                    events.BarrageBurst = true;
                }
            }
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai117BarrageWindupTicks + Ai117BarrageWindowTicks)
                num9 = 0;
        }
        else if (stateCode == 3)
        {
            state.Direction = state.CenterXPx < targetX ? 1 : -1;
            state.SpriteDirection = state.Direction;
            if (state.Ai1 < Ai117SummonTicks)
            {
                float t = state.Ai1 / Ai117SummonTicks;
                float num11 = ((t - 0f) / (0.5f - 0f)) * ((t - 1f) / (0.5f - 1f));
                events.LightFactor = num11;
                state.VelocityXPx = 0f;
                state.VelocityYPx = 0f;
                state.Rotation = Ai117AngleLerp(state.Rotation, 0f, 0.02f);
                Ai117GetMouthPositionAndRotation(state.CenterXPx, state.CenterYPx,
                    state.Rotation, state.SpriteDirection,
                    out _, out _, out _, out _);
            }
            if (state.Ai1 == 10f || state.Ai1 == 20f || state.Ai1 == 30f)
                events.CallForHelp = true;
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai117SummonTicks)
                num9 = 0;
        }

        if (num9 != -1)
        {
            state.Ai0 = num9;
            state.Ai1 = 0f;
            state.Ai2 = 0f;
            if (ctx.PlayerAlive)
                state.Direction = ctx.TargetCenterXPx < state.CenterXPx ? -1 : 1;
            if (num9 == 0)
                state.Ai2 = state.Direction;
            else
                state.Ai3 += 1f;
            events.EnteredAttack = true;
            events.NewAttackState = num9;
        }

        state.ReflectsProjectiles = flag;
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    public static Ai117MarkerState InitialAi117MarkerState() =>
        new()
        {
            Ai0 = 0f,
            Scale = 1f,
            Alpha = 255f,
            Rotation = 0f,
        };

    /// <summary>Vanilla Projectile 813 type-813 branch of AI_108 (pure).</summary>
    public static Ai117MarkerState StepAi117MarkerState(Ai117MarkerState state)
    {
        state.SpawnSquidThisTick = false;
        state.SoundAt90 = false;
        state.Finished = false;
        state.Ai0 += 1f;
        if (state.Ai0 <= 50f)
        {
            // Scale/alpha/rotation unchanged in the first 50 ticks.
        }
        else if (state.Ai0 <= 90f)
        {
            if (state.Ai0 == 90f)
                state.SoundAt90 = true;
            state.Scale = (state.Ai0 - 50f) / 40f;
            state.Alpha = 255f - (int)(255f * state.Scale);
            state.Rotation -= MathF.PI / 20f;
            if (state.Ai0 == 90f)
                state.SpawnSquidThisTick = true;
        }
        else if (state.Ai0 <= 120f)
        {
            state.Scale = 1f;
            state.Alpha = 0f;
            state.Rotation -= MathF.PI / 60f;
        }
        else
        {
            state.Scale = 1f - (state.Ai0 - 120f) / 60f;
            state.Alpha = 255f - (int)(255f * state.Scale);
            state.Rotation -= MathF.PI / 30f;
            if (state.Alpha >= 255f)
                state.Finished = true;
        }
        return state;
    }

    private int Ai117NextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai117NextFloatRuntime() => (float)GD.Randf();

    private Vector3 Ai117PixelToWorld(float xPx, float yPx) =>
        new(xPx * Ai117Pixel, -yPx * Ai117Pixel, _ai117AnchorZ);

    private void TickDreadnautilus(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        _ = targetCenter;
        _ = to;
        _ = dist;
        if (!_ai117Active || IsDead || dt <= 0f) return;
        _ai117TickAccumulator += dt * 60f;
        int steps = (int)_ai117TickAccumulator;
        if (steps <= 0) return;
        _ai117TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi117RuntimeTick();
        }
    }

    private void StepAi117RuntimeTick()
    {
        var main = Player?.MainScene;
        var target = _target;
        bool targetAlive = target != null && GodotObject.IsInstanceValid(target) &&
            !(target is Player player && player.IsDead) &&
            !(target is Entity entity && entity.IsDead);
        Vector3 targetWorldCenter = targetAlive
            ? target!.GlobalPosition + Vector3.Up * 0.85f
            : Vector3.Zero;
        float targetXPx = targetWorldCenter.X / Ai117Pixel;
        float targetYPx = -targetWorldCenter.Y / Ai117Pixel;
        bool dayTime = main?.DayCycleNode?.IsNight != true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool solid = _ai117State.Ai0 == -1f && _ai117State.Ai2 > 5f &&
            Ai117SolidCollisionAt(_ai117State.CenterXPx, _ai117State.CenterYPx);
        var ctx = new Ai117Context
        {
            PlayerAlive = targetAlive,
            DayTime = dayTime,
            BloodMoon = bloodMoon,
            TargetCenterXPx = targetXPx,
            TargetCenterYPx = targetYPx,
            SolidCollisionAtCenter = solid,
        };
        _ai117State = StepAi117State(_ai117State, ctx, _ai117Shots,
            Ai117NextIntRuntime, Ai117NextFloatRuntime, _ai117Events);

        if (_ai117Events.EnteredAttack)
            ApplyAi117AttackTelemetry(_ai117Events.NewAttackState);
        if (_ai117Events.Item170Cue)
        {
            PlaySoundVariant("Item_170", 1, -5f, 0.04f);
            AttackSoundCount++;
        }
        if (_ai117Events.Item172Cue)
        {
            PlaySoundVariant("Item_172", 1, -5f, 0.04f);
            AttackSoundCount++;
        }
        if (_ai117Events.EmergenceDustRing)
            SpawnDust(36, DustColor(NpcId), 2.2f, 0.08f);
        if (_ai117Events.BarrageBurst)
            SpawnAi117BarrageShots();
        if (_ai117Events.CallForHelp)
        {
            Ai117CallForHelpRequests++;
            CallAi117ForHelp();
        }
        Ai117LightFactor = _ai117Events.LightFactor;
        Ai117TicksProcessed++;
        GlobalPosition = Ai117PixelToWorld(_ai117State.CenterXPx, _ai117State.CenterYPx);
        Velocity = new Vector3(
            _ai117State.VelocityXPx * Ai117Pixel * 60f,
            -_ai117State.VelocityYPx * Ai117Pixel * 60f, 0f);
    }

    private void ApplyAi117AttackTelemetry(int stateCode)
    {
        AttackCount++;
        LastAttackName = stateCode switch
        {
            1 => "Charge",
            2 => "BloodBarrage",
            3 => "CallForHelp",
            _ => "Hover",
        };
    }

    private void SpawnAi117BarrageShots()
    {
        var main = Player?.MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        string difficulty = main.WorldDifficulty ?? "Classic";
        int damage = ResolveAi117ShotDamage(difficulty);
        Ai117LastShotDamage = damage;
        Ai117BarrageBursts++;
        for (int i = 0; i < _ai117Shots.Count; i++)
        {
            var shot = _ai117Shots[i];
            Vector3 origin = Ai117PixelToWorld(shot.PositionXPx, shot.PositionYPx);
            Vector3 velocity = new(
                shot.VelocityXPx * Ai117Pixel * 60f,
                -shot.VelocityYPx * Ai117Pixel * 60f, 0f);
            var proj = SpawnBloodProjectile($"DreadBarrage_{Ai117BarrageShotsSpawned}",
                "Projectile_814", origin, velocity, damage,
                5f * Ai117Pixel, Ai117ShotLifeSeconds,
                new Color(0.97f, 0.16f, 0.24f), Ai117Pixel);
            if (proj == null) continue;
            Ai117BarrageShotsSpawned++;
            BloodShotsFiredCount++;
            float dirLen = MathF.Sqrt(shot.VelocityXPx * shot.VelocityXPx +
                shot.VelocityYPx * shot.VelocityYPx);
            if (dirLen > 0f)
            {
                Ai117LastShotDirectionXPx = shot.VelocityXPx / dirLen;
                Ai117LastShotDirectionYPx = shot.VelocityYPx / dirLen;
            }
        }
        SpawnDust(4, DustColor(NpcId), 1.6f, 0.09f);
    }

    private bool Ai117SolidCollisionAt(float centerXPx, float centerYPx)
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 worldCenter = Ai117PixelToWorld(centerXPx, centerYPx);
        float halfWorld = 50f * Ai117Pixel;
        Vector3 localCenter = terrain.ToLocal(worldCenter);
        float halfLocal = halfWorld / Mathf.Max(0.0001f, terrain.Scale.X);
        int minX = Mathf.FloorToInt(localCenter.X - halfLocal);
        int maxX = Mathf.FloorToInt(localCenter.X + halfLocal);
        int minY = Mathf.FloorToInt(localCenter.Y - halfLocal);
        int maxY = Mathf.FloorToInt(localCenter.Y + halfLocal);
        int cellZ = Mathf.FloorToInt(localCenter.Z);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            {
                if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, cellZ))))
                    return true;
            }
        return false;
    }

    private int Ai117CountBloodSquids()
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (var node in tree.GetNodesInGroup("blood_moon_enemy"))
        {
            if (node is BloodMoonFishingEnemy enemy && GodotObject.IsInstanceValid(enemy) &&
                !enemy.IsQueuedForDeletion() && !enemy.IsDead && enemy.NpcId == 619)
                count++;
        }
        return count;
    }

    private void CallAi117ForHelp()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var target = _target;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        if (target is Player targetPlayer && targetPlayer.IsDead) return;
        if (Ai117CountBloodSquids() >= Ai117SummonMaxSquids) return;
        var terrain = main.Terrain;
        if (terrain == null) return;
        Vector3 bossCenter = Ai117PixelToWorld(_ai117State.CenterXPx, _ai117State.CenterYPx);
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
        float dxPx = (targetCenter.X - bossCenter.X) / Ai117Pixel;
        float dyPx = -(targetCenter.Y - bossCenter.Y) / Ai117Pixel;
        if (MathF.Sqrt(dxPx * dxPx + dyPx * dyPx) > Ai117RetargetDistancePx)
            return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        Vector3 localBoss = terrain.ToLocal(bossCenter);
        int bossCellX = Mathf.FloorToInt(localBoss.X);
        int bossCellY = Mathf.FloorToInt(localBoss.Y);
        int bossCellZ = Mathf.FloorToInt(localBoss.Z);
        for (int attempt = 0; attempt < 100; attempt++)
        {
            int dx = Ai117NextIntRuntime(-20, 21);
            int dyScreen = Ai117NextIntRuntime(-20, 21);
            bool outsideBossBox = Math.Abs(dx) > 3 || Math.Abs(dyScreen) > 3;
            bool outsidePointBox = Math.Abs(dx) > 2 || Math.Abs(dyScreen) > 2;
            if (!outsideBossBox || !outsidePointBox) continue;
            int cellX = bossCellX + dx;
            int cellY = bossCellY - dyScreen;
            var cell = new Vector3I(cellX, cellY, bossCellZ);
            if (tool.GetVoxel(cell) != 0) continue;
            Vector3 worldPos = terrain.ToGlobal(
                new Vector3(cellX + 0.5f, cellY + 0.5f, bossCellZ + 0.5f));
            if (MainFluidIsLava(main, worldPos)) continue;
            if (Ai117SolidTilesAround(tool, cellX, cellY, bossCellZ, 4)) continue;
            if (!Ai117CanHitLine(tool, bossCenter, targetCenter))
                continue;
            SpawnAi117Marker(worldPos);
            return;
        }
    }

    private static bool MainFluidIsLava(Main main, Vector3 worldPos)
    {
        var fluid = main.FluidSystem;
        if (fluid == null) return false;
        return fluid.GetFluidAt(worldPos) == FluidType.Lava;
    }

    private static bool Ai117SolidTilesAround(VoxelTool tool, int cellX, int cellY,
        int cellZ, int radius)
    {
        for (int x = cellX - radius; x <= cellX + radius; x++)
            for (int y = cellY - radius; y <= cellY + radius; y++)
            {
                if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, cellZ))))
                    return true;
            }
        return false;
    }

    private static bool Ai117CanHitLine(VoxelTool tool, Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist);
        return hit == null;
    }

    private BloodNautilusSpawnMarker? SpawnAi117Marker(Vector3 worldPos)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return null;
        var marker = new BloodNautilusSpawnMarker
        {
            Name = $"BloodNautilusSpawnMarker_{Ai117MarkersSpawned}",
            OwnerDreadnautilus = this,
        };
        marker.AddToGroup("blood_moon_projectile");
        marker.AddToGroup("blood_moon_spawn_marker");
        main.AddChild(marker);
        marker.GlobalPosition = worldPos;
        Ai117MarkersSpawned++;
        return marker;
    }

    public void NotifyAi117SquidSpawnedPublic()
    {
        DreadnautilusSquidsSummoned++;
    }

    /// <summary>Deterministic test hook: advance N fixed 60 Hz runtime ticks.</summary>
    public void AdvanceAi117ForTest(int ticks)
    {
        if (!_ai117Active || ticks <= 0) return;
        if (_target == null || !GodotObject.IsInstanceValid(_target))
            RefreshTarget();
        for (int i = 0; i < ticks; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi117RuntimeTick();
        }
    }

    /// <summary>Deterministic test hook: move the 2D plane origin in world space.</summary>
    public void TeleportAi117ForTest(Vector3 worldPos)
    {
        if (!_ai117Active)
            InitializeAi117(worldPos);
        _ai117State.CenterXPx = worldPos.X / Ai117Pixel;
        _ai117State.CenterYPx = -worldPos.Y / Ai117Pixel;
        _ai117State.VelocityXPx = 0f;
        _ai117State.VelocityYPx = 0f;
        _ai117AnchorZ = worldPos.Z;
        GlobalPosition = worldPos;
        Velocity = Vector3.Zero;
        _ai117TickAccumulator = 0f;
    }

    /// <summary>Test/showcase hook: force one vanilla AI_117 state.</summary>
    public void ForceDreadnautilusAttackForTest(string kind)
    {
        if (NpcId != 618) return;
        if (!_ai117Active)
            InitializeAi117(GlobalPosition);
        switch (kind)
        {
            case "Hover":
                EnterAi117StateForTest(0);
                _ai117State.Ai3 = 0f;
                _ai117State.Ai2 = _ai117State.Direction;
                return;
            case "Charge":
                EnterAi117StateForTest(1);
                AttackCount++;
                LastAttackName = "Charge";
                return;
            case "Barrage":
                EnterAi117StateForTest(2);
                AttackCount++;
                LastAttackName = "BloodBarrage";
                PlaySoundVariant("Item_170", 1, -5f, 0.04f);
                AttackSoundCount++;
                return;
            case "Summon":
                EnterAi117StateForTest(3);
                AttackCount++;
                LastAttackName = "CallForHelp";
                return;
        }
    }

    private void EnterAi117StateForTest(int stateCode)
    {
        _ai117State.Ai0 = stateCode;
        _ai117State.Ai1 = 0f;
        _ai117State.Ai2 = 0f;
        _ai117State.VelocityXPx = 0f;
        _ai117State.VelocityYPx = 0f;
        _ai117State.ReflectsProjectiles = false;
        Velocity = Vector3.Zero;
        _ai117TickAccumulator = 0f;
    }
}
