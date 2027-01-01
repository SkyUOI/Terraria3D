using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Martian Madness saucer AI_075 (NPC 392 body / 393 turrets / 394 cannons)
/// and AI_076 (NPC 395 core), NPC.cs 29962-30838. 2D screen coordinates use
/// +X right / +Y down in vanilla pixels. Pure state machines emit exact timers,
/// core phase/attack windows, part follow offsets and projectile spawn events.
/// </summary>
public partial class Boss
{
    public const int Ai075BodyNpcId = 392;
    public const int Ai075TurretNpcId = 393;
    public const int Ai075CannonNpcId = 394;
    public const int Ai075CoreNpcId = 395;
    public const float Ai075Pixel = 0.03125f;
    public const float Ai075NormalLoopTicks = 600f;
    public const float Ai075SpinTicks = 150f;
    public const float Ai075EnragedLoopTicks = 3600f;
    public const float Ai075EnragedAttackPeriod = 120f;
    public const float Ai075EnragedAttackStart = 60f;
    public const float Ai075TargetRangePx = 5600f;
    public const int Ai075BodyOffsetYPx = 2;

    public enum Ai075PartKind
    {
        Body = 392,
        Turret = 393,
        Cannon = 394,
    }

    public struct Ai075CoreState
    {
        public int Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float Rotation;
        public bool SpawnedParts;
    }

    public struct Ai075CoreContext
    {
        public bool ExpertMode;
        public bool TargetValid;
        public bool TargetAlive;
        public float TargetDistancePx;
        public bool TargetRightOfBoss;
        public bool AllPartsDestroyed;
        public bool InWorldBounds;
        public float BossCenterXPx;
        public float TargetCenterXPx;
        public bool Phase0NearTarget;
        public bool Phase2NearTarget;
        public bool Phase4NearTarget;
    }

    public struct Ai075ProjectileSpawn
    {
        public int ProjectileId;
        public float OriginXPx;
        public float OriginYScreenPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public int DamageClassic;
        public int DamageExpert;
        public int ExtraAi0;
        public int ExtraAi1;
        public bool PlayItem12;
        public bool PlayItem39;
    }

    public sealed class Ai075Events
    {
        public List<Ai075ProjectileSpawn> Projectiles { get; } = new();
        public bool SpawnParts;
        public bool CrashDeath;
        public bool EnterSpin;
        public bool EnterEnraged;
        public bool EnragedDeathray;
        public bool TargetClosest;
        public bool DespawnOutOfBounds;
        public bool CoreAscend;
        public bool EncourageDespawn;
        public bool NormalPhaseChanged;
        public int NormalPhase;
        public bool EnragedAttackPhaseChanged;
        public int EnragedAttackPhase;
        public bool EnragedLoopReset;

        public void Reset()
        {
            Projectiles.Clear();
            SpawnParts = false;
            CrashDeath = false;
            EnterSpin = false;
            EnterEnraged = false;
            EnragedDeathray = false;
            TargetClosest = false;
            DespawnOutOfBounds = false;
            CoreAscend = false;
            EncourageDespawn = false;
            NormalPhaseChanged = false;
            NormalPhase = 0;
            EnragedAttackPhaseChanged = false;
            EnragedAttackPhase = 0;
            EnragedLoopReset = false;
        }
    }

    public struct Ai075PartState
    {
        public float Ai2;
        public float Ai3;
        public float Rotation;
        public float TimeLeft;
    }

    public struct Ai075TurretContext
    {
        public int CoreAi0;
        public float CoreAi3;
        public float CoreRotation;
        public float PartCenterXPx;
        public float PartCenterYScreenPx;
        public float TargetDeltaXPx;
        public float TargetDeltaYScreenPx;
    }

    public struct Ai075CannonContext
    {
        public int CoreAi0;
        public float CoreAi3;
        public float CoreRotation;
        public int Side;
        public float PartCenterXPx;
        public float PartCenterYScreenPx;
    }

    public struct Ai075BodyContext
    {
        public bool CoreAlive;
        public int CoreAi0;
        public float CoreAi3;
        public float CoreCenterXPx;
        public float CoreCenterYScreenPx;
        public bool LeftTurretAlive;
        public bool RightTurretAlive;
        public bool LeftCannonAlive;
        public bool RightCannonAlive;
    }

    public static int Ai075NormalPhaseForTick(float ai3)
    {
        if (ai3 >= 580f) return 0;
        if (ai3 >= 440f) return 5;
        if (ai3 >= 420f) return 4;
        if (ai3 >= 280f) return 3;
        if (ai3 >= 260f) return 2;
        if (ai3 >= 20f) return 1;
        return 0;
    }

    public static int Ai075EnragedAttackPhaseForTick(float ai3) =>
        ai3 % Ai075EnragedAttackPeriod >= Ai075EnragedAttackStart ? 1 : 0;

    private static (float X, float Y, float Rotation) Ai075RotateOffset(
        float x, float y, float rotation)
    {
        float c = MathF.Cos(rotation);
        float s = MathF.Sin(rotation);
        return (x * c - y * s, x * s + y * c, rotation);
    }

    /// <summary>Vanilla AI_075 part follow offset/rotation (body 392, turret 393, cannon 394).</summary>
    public static (float OffsetXPx, float OffsetYScreenPx, float Rotation) Ai075PartOffset(
        Ai075PartKind kind, int side, float coreRotation)
    {
        float x = 0f;
        float y = 0f;
        switch (kind)
        {
            case Ai075PartKind.Body:
                y = Ai075BodyOffsetYPx;
                break;
            case Ai075PartKind.Turret:
                x = (side == 1 ? 1f : -1f) * 60f;
                y = 29f;
                break;
            default:
                x = (side == 1 ? 1f : -1f) * 49f;
                y = -13f;
                break;
        }
        return Ai075RotateOffset(x, y, coreRotation);
    }

    /// <summary>One fixed 60 Hz tick of vanilla core AI_076 (NPC 395).</summary>
    public static Ai075CoreState StepAi075Core(Ai075CoreState state,
        in Ai075CoreContext ctx, Ai075Events events)
    {
        events.Reset();
        if (!state.SpawnedParts)
        {
            state.SpawnedParts = true;
            events.SpawnParts = true;
        }
        if (state.Ai0 == 3)
        {
            events.CrashDeath = true;
            return state;
        }
        // Body NPC 392 sets core ai[0] when all four turrets/cannons are dead.
        if (ctx.AllPartsDestroyed && state.Ai0 == 0)
        {
            if (ctx.ExpertMode)
            {
                state.Ai0 = 1;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
                events.EnterSpin = true;
            }
            else
            {
                state.Ai0 = 3;
                events.CrashDeath = true;
            }
            return state;
        }

        bool targetGone = !ctx.TargetValid || !ctx.TargetAlive ||
            ctx.TargetDistancePx > Ai075TargetRangePx;
        if (targetGone)
        {
            events.TargetClosest = true;
            if (state.Ai0 == 0)
                state.Ai0 = -1;
            else if (state.Ai0 == 2)
                state.Ai0 = -2;
        }

        if (state.Ai0 == -1 || state.Ai0 == -2)
        {
            // NPC.cs 30519-30535: velocity.Y -= 0.4, EncourageDespawn(10);
            // if player is alive reset timers and restore -2 -> 2.
            events.CoreAscend = true;
            events.EncourageDespawn = true;
            if (ctx.TargetAlive)
            {
                if (state.Ai0 == -2)
                    state.Ai0 = 2;
                if (state.Ai0 == 0)
                    state.Ai0 = 0;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
            return state;
        }

        if (state.Ai0 == 0)
        {
            int previousPhase = Ai075NormalPhaseForTick(state.Ai3);
            state.Ai3 += 1f;
            if (state.Ai3 >= Ai075NormalLoopTicks)
                state.Ai3 = 0f;
            int phase = Ai075NormalPhaseForTick(state.Ai3);
            if (phase != previousPhase)
            {
                if (phase == 0)
                    state.Ai2 = 0f;
                else if (phase == 1)
                    state.Ai2 = ctx.TargetRightOfBoss ? 1f : -1f;
                else if (phase == 2)
                    state.Ai2 = 0f;
                events.NormalPhaseChanged = true;
            }
            events.NormalPhase = phase;
            if (phase == 0 && state.Ai2 == 0f)
            {
                int sign = ctx.BossCenterXPx < ctx.TargetCenterXPx ? -1 : 1;
                state.Ai2 = -600f * sign;
            }
            if (phase == 2 && state.Ai2 == 0f)
            {
                int sign = ctx.BossCenterXPx < ctx.TargetCenterXPx ? -1 : 1;
                state.Ai2 = 300f * sign;
            }
            if (phase == 0 && ctx.Phase0NearTarget)
                state.Ai3 = 19f;
            else if (phase == 2 && ctx.Phase2NearTarget)
                state.Ai3 = 279f;
            else if (phase == 4 && ctx.Phase4NearTarget)
                state.Ai3 = 439f;
        }
        else if (state.Ai0 == 1)
        {
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai075SpinTicks)
            {
                state.Ai0 = 2;
                state.Ai1 = 0f;
                state.Rotation = 0f;
                events.EnterEnraged = true;
            }
            else if (state.Ai1 < 40f)
            {
                state.Rotation = MathF.Cos(state.Ai1 / 40f * MathF.PI * 2f) * 0.2f;
            }
            else if (state.Ai1 < 80f)
            {
                state.Rotation = MathF.Cos(state.Ai1 / 20f * MathF.PI * 2f) * 0.3f;
            }
            else if (state.Ai1 < 120f)
            {
                state.Rotation = MathF.Cos(state.Ai1 / 10f * MathF.PI * 2f) * 0.4f;
            }
            else
            {
                state.Rotation = (state.Ai1 - 120f) / 30f * MathF.PI * 2f;
            }
        }
        else if (state.Ai0 == 2)
        {
            int previousAttack = Ai075EnragedAttackPhaseForTick(state.Ai3);
            state.Ai3 += 1f;
            int attack = Ai075EnragedAttackPhaseForTick(state.Ai3);
            if (attack != previousAttack)
            {
                if (attack == 1)
                {
                    state.Ai2 = ctx.TargetRightOfBoss ? 1f : -1f;
                    events.EnragedDeathray = true;
                    events.Projectiles.Add(new Ai075ProjectileSpawn
                    {
                        ProjectileId = 447,
                        DamageClassic = 80,
                        DamageExpert = 80,
                        PlayItem12 = true,
                    });
                }
                events.EnragedAttackPhaseChanged = true;
            }
            events.EnragedAttackPhase = attack;
            if (state.Ai3 >= Ai075EnragedLoopTicks)
            {
                state.Ai0 = 2;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
                events.EnragedLoopReset = true;
            }
        }

        if (state.Ai0 == 2)
            state.Rotation = 0f;

        if (!ctx.InWorldBounds)
            events.DespawnOutOfBounds = true;
        return state;
    }

    /// <summary>One fixed 60 Hz tick of body NPC 392: 447 deathray + 450 scrap rolls.</summary>
    public static void StepAi075Body(in Ai075BodyContext ctx,
        Ai075Events events, Func<int, int, int> nextInt, Func<float> nextFloat)
    {
        if (!ctx.CoreAlive)
            return;
        bool active = ctx.CoreAi0 != 1 && ctx.CoreAi0 != -1 && ctx.CoreAi0 != -2;
        // Body 392 447 deathray at core ai[3] == 20 during normal state 0.
        // NPC 392 follows core 395 center + (0, 2) px rotated by core rotation.
        float bodyX = ctx.CoreCenterXPx;
        float bodyYScreen = ctx.CoreCenterYScreenPx + Ai075BodyOffsetYPx;
        if (ctx.CoreAi0 == 0 && ctx.CoreAi3 == 20f)
        {
            events.Projectiles.Add(new Ai075ProjectileSpawn
            {
                ProjectileId = 447,
                OriginXPx = bodyX,
                OriginYScreenPx = bodyYScreen,
                DamageClassic = 50,
                DamageExpert = 50,
                PlayItem12 = true,
            });
        }

        bool scrapWindow = false;
        int maxValue5 = 1000;
        int maxValue4 = 1000;
        if (ctx.CoreAi0 == 2)
        {
            scrapWindow = true;
            maxValue5 = 120;
            maxValue4 = 120;
        }
        if (!scrapWindow && ctx.CoreAi3 >= 280f && ctx.CoreAi3 < 400f)
        {
            scrapWindow = true;
            maxValue5 = 90;
            maxValue4 = 60;
        }
        if (!scrapWindow && ctx.CoreAi3 >= 440f && ctx.CoreAi3 < 580f)
        {
            scrapWindow = true;
            maxValue5 = 60;
            maxValue4 = 90;
        }
        if (!active || !scrapWindow)
            return;

        // flag88..91: missing parts in localAI[0..3] order (turret L/R, cannon L/R).
        if (!ctx.LeftTurretAlive && nextInt(0, maxValue4) == 0)
        {
            float rx = -1f * nextFloat() * 3f;
            float ry = 1f;
            float ang = (nextFloat() - 0.5f) * 0.7853981852531433f;
            (rx, ry) = Rotate(rx, ry, ang);
            rx *= 3f;
            ry *= 3f;
            float ox = -1f * nextInt(50, 70) + bodyX;
            float oy = nextInt(30, 45) + bodyYScreen;
            AddScrap(events, ox, oy, rx, ry);
        }
        if (!ctx.RightTurretAlive && nextInt(0, maxValue4) == 0)
        {
            float rx = 1f * nextFloat() * 3f;
            float ry = 1f;
            float ang = (nextFloat() - 0.5f) * 0.7853981852531433f;
            (rx, ry) = Rotate(rx, ry, ang);
            rx *= 3f;
            ry *= 3f;
            float ox = nextInt(50, 70) + bodyX;
            float oy = nextInt(30, 45) + bodyYScreen;
            AddScrap(events, ox, oy, rx, ry);
        }
        if (!ctx.LeftCannonAlive && nextInt(0, maxValue5) == 0)
        {
            float rx = -1f * nextFloat() * 2f;
            float ry = -1f;
            float ang = (nextFloat() - 0.5f) * 0.7853981852531433f;
            (rx, ry) = Rotate(rx, ry, ang);
            rx *= 3f;
            ry *= 3f;
            float ox = -1f * nextInt(30, 60) + bodyX;
            float oy = nextInt(-30, -10) + bodyYScreen;
            AddScrap(events, ox, oy, rx, ry);
        }
        if (!ctx.RightCannonAlive && nextInt(0, maxValue5) == 0)
        {
            float rx = 1f * nextFloat() * 2f;
            float ry = -1f;
            float ang = (nextFloat() - 0.5f) * 0.7853981852531433f;
            (rx, ry) = Rotate(rx, ry, ang);
            rx *= 3f;
            ry *= 3f;
            float ox = nextInt(30, 60) + bodyX;
            float oy = nextInt(-30, -10) + bodyYScreen;
            AddScrap(events, ox, oy, rx, ry);
        }
    }

    private static void AddScrap(Ai075Events events, float ox, float oy,
        float vx, float vy)
    {
        events.Projectiles.Add(new Ai075ProjectileSpawn
        {
            ProjectileId = 450,
            OriginXPx = ox,
            OriginYScreenPx = oy,
            VelocityXPx = vx,
            VelocityYScreenPx = vy,
            DamageClassic = 30,
            DamageExpert = 25,
            PlayItem39 = true,
        });
    }

    private static (float X, float Y) Rotate(float x, float y, float angle)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        return (x * c - y * s, x * s + y * c);
    }

    /// <summary>One fixed 60 Hz tick of turret NPC 393 AI_075.</summary>
    public static Ai075PartState StepAi075Turret(Ai075PartState state,
        in Ai075TurretContext ctx, Ai075Events events, Func<float> nextFloat)
    {
        state.Ai3 = ctx.CoreAi3;
        state.Rotation = ctx.CoreRotation;
        bool firingAllowed = ctx.CoreAi0 != 1 && ctx.CoreAi0 != -1 && ctx.CoreAi0 != -2;
        bool firingWindow = ctx.CoreAi3 >= 280f && ctx.CoreAi3 < 420f;
        if (!firingWindow)
        {
            float vx = ctx.TargetDeltaXPx;
            float vy = ctx.TargetDeltaYScreenPx;
            if (vy < 0f)
                vy = 0f;
            float len = MathF.Sqrt(vx * vx + vy * vy);
            if (len <= 0.000001f)
                state.Ai2 = MathF.PI * 0.5f;
            else
                state.Ai2 = MathF.Atan2(vy / len, vx / len);
        }
        if (firingAllowed && firingWindow && (ctx.CoreAi3 - 280f) % 6f == 0f)
        {
            float angle = state.Ai2 +
                (nextFloat() - 0.5f) * 0.7853981852531433f / 3f;
            float dx = MathF.Cos(angle);
            float dy = MathF.Sin(angle);
            float vx = dx * 16f;
            float vy = dy * 16f;
            events.Projectiles.Add(new Ai075ProjectileSpawn
            {
                ProjectileId = 449,
                OriginXPx = ctx.PartCenterXPx + vx,
                OriginYScreenPx = ctx.PartCenterYScreenPx + vy,
                VelocityXPx = vx,
                VelocityYScreenPx = vy,
                DamageClassic = 35,
                DamageExpert = 30,
                PlayItem12 = true,
            });
        }
        return state;
    }

    /// <summary>One fixed 60 Hz tick of cannon NPC 394 AI_075.</summary>
    public static Ai075PartState StepAi075Cannon(Ai075PartState state,
        in Ai075CannonContext ctx, Ai075Events events, Func<float> nextFloat)
    {
        state.Ai3 = ctx.CoreAi3;
        state.Rotation = ctx.CoreRotation;
        bool firingAllowed = ctx.CoreAi0 != 1 && ctx.CoreAi0 != -1 && ctx.CoreAi0 != -2;
        bool firingWindow = ctx.CoreAi3 >= 440f && ctx.CoreAi3 < 580f;
        if (firingAllowed && firingWindow && (ctx.CoreAi3 - 440f) % 20f == 0f)
        {
            int sideSign = ctx.Side == 1 ? 1 : -1;
            float ang = (nextFloat() - 0.5f) * 0.7853981852531433f;
            float dx = sideSign * MathF.Cos(ang);
            float dy = sideSign * MathF.Sin(ang);
            events.Projectiles.Add(new Ai075ProjectileSpawn
            {
                ProjectileId = 448,
                OriginXPx = ctx.PartCenterXPx + sideSign * 36f,
                OriginYScreenPx = ctx.PartCenterYScreenPx + 8f,
                VelocityXPx = dx * 8f,
                VelocityYScreenPx = dy * 8f,
                DamageClassic = 50,
                DamageExpert = 37,
                ExtraAi1 = 20,
                PlayItem39 = true,
            });
        }
        return state;
    }
}
