using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Empress of Light (NPC 636, HallowBoss) AI_120 pure fixed-60Hz state
/// machine, ported from NPC.cs 38792-39814. All 2D coordinates use Terraria
/// screen pixels (+X right, +Y down). Boss-relative coordinates use the core
/// center as (0, 0); runtime converts pixels to world units at 0.03/px.
/// </summary>
public partial class Boss
{
    public const int Ai120NpcId = 636;
    public const float Ai120Pixel = 0.03f;
    public const int Ai120IntroTicks = 180;
    public const int Ai120DespawnFadeTicks = 51;
    public const float Ai120DashRangePx = 6400f;
    public const int Ai120DeathAuroraDamage = 40;

    public enum Ai120AttackState
    {
        Intro = 0,
        Dash = 1,
        PrismaticBolts = 2,
        DeathAurora = 3,
        EtherealLances = 4,
        EverlastingRainbow = 5,
        SunDance = 6,
        EtherealLanceWall = 7,
        SwordDashLeft = 8,
        SwordDashRight = 9,
        PhaseTransition = 10,
        LanceSpiral = 11,
        PrismaticBoltsArc = 12,
        Despawn = 13,
    }

    public struct Ai120ProjectileEvent
    {
        public int ProjectileId;
        public int SourceState;
        public float OriginXPx;
        public float OriginYScreenPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float AimXPx;
        public float AimYScreenPx;
        public float ParamA;
        public float ParamB;
        public int Pattern;
        public bool IntroAurora;
        public bool FixedAurora;
    }

    public struct Ai120State
    {
        public int Ai0;
        public int Ai1;
        public int Ai2;
        public int Ai3;
        public int Alpha;
        public int LocalAi0;
        public float Opacity;
        public int SelectedAttack;
    }

    public struct Ai120Context
    {
        public bool ExpertMode;
        public bool GoodWorld;
        public bool ShouldEnrage;
        public bool RageDespawnTime;
        public bool FullHealth;
        public bool TargetValid;
        public bool TargetRightOfBoss;
        public float LifeFraction;
        public float DistancePx;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
        public float TargetVelocityXPx;
        public float TargetVelocityYScreenPx;
    }

    public sealed class Ai120Events
    {
        public List<Ai120ProjectileEvent> Projectiles { get; } = new();
        public bool TargetClosest;
        public bool DashToTarget;
        public bool InvalidTargetDashesToDespawn;
        public bool TeleportToTarget;
        public bool SetArcVelocity;
        public bool SetDespawnVelocity;
        public bool Deactivate;
        public bool Immune;
        public float ContactMultiplier = 1f;
        public bool Phase2;
        public bool GenuinelyEnraged;
        public float Opacity = 1f;
        public int Alpha;
        public int LocalAi0;

        public void Reset()
        {
            Projectiles.Clear();
            TargetClosest = false;
            DashToTarget = false;
            InvalidTargetDashesToDespawn = false;
            TeleportToTarget = false;
            SetArcVelocity = false;
            SetDespawnVelocity = false;
            Deactivate = false;
            Immune = false;
            ContactMultiplier = 1f;
            Phase2 = false;
            GenuinelyEnraged = false;
            Opacity = 1f;
            Alpha = 0;
            LocalAi0 = 0;
        }
    }

    public static bool Ai120IsPhase2(int ai3) => ai3 == 1 || ai3 == 3;
    public static bool Ai120IsGenuinelyEnraged(int ai3) => ai3 == 2 || ai3 == 3;

    public static void Ai120Stats(int ai3, out bool phase2, out bool genuinelyEnraged)
    {
        phase2 = Ai120IsPhase2(ai3);
        genuinelyEnraged = Ai120IsGenuinelyEnraged(ai3);
    }

    public static int Ai120Num17(int ai3, bool expertMode, bool shouldEnrage)
    {
        bool phase2 = Ai120IsPhase2(ai3);
        bool effectiveExpert = expertMode || shouldEnrage;
        return (phase2 ? 15 : 0) + (effectiveExpert ? 5 : 0);
    }

    /// <summary>
    /// Vanilla AI_120 phase attack cycle (NPC.cs 39062-39153 followed by the
    /// state 13 / 8->9 overrides at 39166-39170).
    /// </summary>
    public static int Ai120SelectNextAttack(int attackCounter, bool phase2,
        bool effectiveExpert, float lifeFraction, bool targetValid,
        float distancePx, bool targetRightOfBoss, bool forceDespawn)
    {
        int next = 2;
        if (!phase2)
        {
            int index = attackCounter % 10;
            next = index switch
            {
                0 => 2,
                1 => 8,
                2 => 6,
                3 => 8,
                4 => 5,
                5 => 2,
                6 => 8,
                7 => 4,
                8 => 8,
                9 => 5,
                _ => 2,
            };
            if (lifeFraction <= 0.5f)
                next = 10;
        }
        else if (effectiveExpert)
        {
            int index = attackCounter % 10;
            next = index switch
            {
                0 => 7,
                1 => 2,
                2 => 8,
                3 => 11,
                4 => 5,
                5 => 2,
                6 => 6,
                7 => 4,
                8 => 8,
                9 => 12,
                _ => 7,
            };
        }
        else
        {
            int index = attackCounter % 9;
            next = index switch
            {
                0 => 7,
                1 => 2,
                2 => 8,
                3 => 5,
                4 => 2,
                5 => 6,
                6 => 4,
                7 => 8,
                8 => 12,
                _ => 7,
            };
        }

        if (!targetValid || distancePx > Ai120DashRangePx || forceDespawn)
            next = 13;
        if (next == 8 && targetRightOfBoss)
            next = 9;
        return next;
    }

    public static Vector2Like Ai120DashToVelocity(float targetXPx, float targetYScreenPx)
    {
        float tx = targetXPx;
        float ty = targetYScreenPx - 300f;
        float dx = tx;
        float dy = ty;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len > 200f)
        {
            tx -= dx / len * 100f;
            ty -= dy / len * 100f;
        }
        dx = tx;
        dy = ty;
        float vectorLen = MathF.Sqrt(dx * dx + dy * dy);
        float lerp = Math.Clamp((vectorLen - 100f) / (600f - 100f), 0f, 1f);
        float speed = MathF.Min(vectorLen, 18f);
        float nx = vectorLen > 0.0001f ? dx / vectorLen : 0f;
        float ny = vectorLen > 0.0001f ? dy / vectorLen : 0f;
        float ax = nx * speed;
        float ay = ny * speed;
        float bx = dx / 6f;
        float by = dy / 6f;
        return new Vector2Like(
            ax + (bx - ax) * lerp,
            ay + (by - ay) * lerp);
    }

    public readonly struct Vector2Like
    {
        public readonly float X;
        public readonly float Y;
        public Vector2Like(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    private static (float X, float Y) Ai120Rotate(float x, float y, float angle)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        return (x * c - y * s, x * s + y * c);
    }

    private static (float X, float Y) Ai120SafeNormalize(float x, float y,
        float fallbackX, float fallbackY)
    {
        float len = MathF.Sqrt(x * x + y * y);
        if (len <= 0.000001f || float.IsNaN(len))
            return (fallbackX, fallbackY);
        return (x / len, y / len);
    }

    private static void Ai120AddLanceWall(Ai120Events events, int pattern,
        bool effectiveExpert, in Ai120Context ctx)
    {
        float num74 = 13f;
        float num75 = 150f;
        float num76 = num74 * num75;
        float num77 = 0.4f;
        float num78 = 1.4f;
        float num79 = 1f;
        if (effectiveExpert)
        {
            num74 += 5f;
            num75 += 50f;
            num79 *= 1f;
            num76 *= 0.5f;
        }
        float cx = ctx.TargetCenterXPx;
        float cy = ctx.TargetCenterYScreenPx;
        float ox = 0f;
        float oy = 0f;
        float vx = 0f;
        float vy = 0f;
        float dx = 0f;
        float dy = 0f;
        switch (pattern)
        {
            case 0:
                ox = -num76 / 2f * num79;
                vx = 0f;
                vy = num76;
                dx = 1f;
                dy = 0f;
                break;
            case 1:
                ox = num76 / 2f * num79;
                oy = num75 / 2f * num79;
                vx = 0f;
                vy = num76;
                dx = -1f;
                dy = 0f;
                break;
            case 2:
                ox = -num76 * num77 * num79;
                oy = -num76 * num77 * num79;
                vx = num76 * num78;
                vy = 0f;
                dx = 1f;
                dy = 1f;
                break;
            case 3:
                ox = (num76 * num77 + num75 / 2f) * num79;
                oy = -num76 * num77 * num79;
                vx = -num76 * num78;
                vy = 0f;
                dx = -1f;
                dy = 1f;
                break;
            case 4:
                ox = -num76 * num77 * num79;
                oy = num76 * num77 * num79;
                vx = num76 * num78;
                vy = 0f;
                break;
            default:
                ox = (num76 * num77 + num75 / 2f) * num79;
                oy = num76 * num77 * num79;
                vx = -num76 * num78;
                vy = 0f;
                break;
        }
        float centerX = cx + ox;
        float centerY = cy + oy;
        if (pattern >= 4)
        {
            var dir = Ai120SafeNormalize(cx - centerX, cy - centerY, 0f, 1f);
            dx = dir.X;
            dy = dir.Y;
        }
        int count = (int)num74 + 1;
        for (int i = 0; i <= (int)num74; i++)
        {
            float num80 = i / num74;
            float originX = centerX + vx * (num80 - 0.5f);
            float originY = centerY + vy * (num80 - 0.5f);
            float ax = dx;
            float ay = dy;
            if (effectiveExpert)
            {
                float targetX = ctx.TargetCenterXPx + ctx.TargetVelocityXPx * 20f * num80;
                float targetY = ctx.TargetCenterYScreenPx + ctx.TargetVelocityYScreenPx * 20f * num80;
                var aim = Ai120SafeNormalize(targetX - originX, targetY - originY, 0f, 1f);
                ax = dx + (aim.X - dx) * 0.75f;
                ay = dy + (aim.Y - dy) * 0.75f;
                var norm = Ai120SafeNormalize(ax, ay, 0f, 1f);
                ax = norm.X;
                ay = norm.Y;
            }
            events.Projectiles.Add(new Ai120ProjectileEvent
            {
                ProjectileId = 919,
                SourceState = 7,
                OriginXPx = originX,
                OriginYScreenPx = originY,
                AimXPx = ax,
                AimYScreenPx = ay,
                ParamA = num80,
                Pattern = pattern,
            });
        }
        _ = count;
    }

    /// <summary>Vanilla AI_120 one fixed 60 Hz tick.</summary>
    public static Ai120State StepAi120(Ai120State state, in Ai120Context ctx,
        Ai120Events events, Func<double> nextDouble, bool forceAuroraTestHook = false)
    {
        events.Reset();
        state.SelectedAttack = -1;

        bool phase2 = Ai120IsPhase2(state.Ai3);
        bool expertDifficulty = ctx.ExpertMode;
        bool flag3 = phase2 && expertDifficulty;
        bool enrageWeather = ctx.ShouldEnrage;
        if (ctx.FullHealth && enrageWeather && !Ai120IsGenuinelyEnraged(state.Ai3))
            state.Ai3 += 2;

        bool effectiveExpert = expertDifficulty || enrageWeather;
        int num17 = (phase2 ? 15 : 0) + (effectiveExpert ? 5 : 0);
        bool flag5 = true;
        bool flag6 = true;
        float num16 = 1f;
        bool earlyReturn = false;
        int stateBefore = state.Ai0;

        switch (state.Ai0)
        {
            case 0:
                if (state.Ai1 == 0)
                {
                    events.Projectiles.Add(new Ai120ProjectileEvent
                    {
                        ProjectileId = 874,
                        SourceState = 0,
                        OriginXPx = 0f,
                        OriginYScreenPx = -80f,
                        IntroAurora = true,
                    });
                }
                state.Ai1++;
                flag5 = false;
                flag6 = false;
                state.Opacity = Math.Clamp(state.Ai1 / 180f, 0f, 1f);
                if (state.Ai1 >= Ai120IntroTicks)
                {
                    if (enrageWeather && !Ai120IsGenuinelyEnraged(state.Ai3))
                        state.Ai3 += 2;
                    state.Ai0 = 1;
                    state.Ai1 = 0;
                    events.TargetClosest = true;
                }
                break;

            case 1:
                {
                    float duration = phase2 ? 20f : 45f;
                    if (ctx.GoodWorld)
                        duration /= 2f;
                    if (state.Ai1 <= 10)
                    {
                        if (state.Ai1 == 0)
                            events.TargetClosest = true;
                        if (!ctx.TargetValid)
                        {
                            state.Ai0 = 13;
                            state.Ai1 = 0;
                            state.Ai2 += 1;
                            events.InvalidTargetDashesToDespawn = true;
                            break;
                        }
                        events.DashToTarget = true;
                    }
                    state.Ai1++;
                    if (state.Ai1 >= duration)
                    {
                        bool genuinelyEnraged = Ai120IsGenuinelyEnraged(state.Ai3);
                        bool forceDespawn = genuinelyEnraged && ctx.RageDespawnTime;
                        int next = Ai120SelectNextAttack(
                            state.Ai2, phase2, effectiveExpert, ctx.LifeFraction,
                            ctx.TargetValid, ctx.DistancePx, ctx.TargetRightOfBoss,
                            forceDespawn);
                        state.Ai0 = next;
                        state.Ai1 = 0;
                        state.Ai2 += 1;
                        state.SelectedAttack = next;
                    }
                    break;
                }

            case 2:
                {
                    int interval = effectiveExpert ? 2 : 3;
                    if (state.Ai1 % interval == 0 && state.Ai1 < 60)
                    {
                        double rnd = nextDouble();
                        float ai3 = state.Ai1 / 60f;
                        float vx;
                        float vy;
                        if (flag3)
                        {
                            float angle = MathF.PI * 2f * (float)rnd;
                            (vx, vy) = Ai120Rotate(0f, -10f, angle);
                        }
                        else
                        {
                            float angle = MathF.PI * 0.5f * ((float)rnd * 2f - 1f);
                            (vx, vy) = Ai120Rotate(0f, -6f, angle);
                        }
                        events.Projectiles.Add(new Ai120ProjectileEvent
                        {
                            ProjectileId = 873,
                            SourceState = 2,
                            OriginXPx = -55f,
                            OriginYScreenPx = -30f,
                            VelocityXPx = vx,
                            VelocityYScreenPx = vy,
                            ParamA = ai3,
                        });
                    }
                    float num90 = 90f - num17;
                    state.Ai1++;
                    if (state.Ai1 >= 60f + num90)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 3:
                state.Ai1++;
                if (state.Ai1 % 180 == 0)
                {
                    events.Projectiles.Add(new Ai120ProjectileEvent
                    {
                        ProjectileId = 874,
                        SourceState = 3,
                        OriginXPx = ctx.TargetCenterXPx,
                        OriginYScreenPx = ctx.TargetCenterYScreenPx - 100f,
                        FixedAurora = true,
                    });
                }
                if (forceAuroraTestHook && state.Ai1 == 1)
                {
                    bool already = false;
                    foreach (var p in events.Projectiles)
                        if (p.ProjectileId == 874) already = true;
                    if (!already)
                    {
                        events.Projectiles.Add(new Ai120ProjectileEvent
                        {
                            ProjectileId = 874,
                            SourceState = 3,
                            OriginXPx = ctx.TargetCenterXPx,
                            OriginYScreenPx = ctx.TargetCenterYScreenPx - 100f,
                            FixedAurora = true,
                        });
                    }
                }
                if (state.Ai1 >= 120)
                {
                    state.Ai0 = 1;
                    state.Ai1 = 0;
                }
                break;

            case 4:
                {
                    float num81 = 20f - num17;
                    if (state.Ai1 % 4 == 0 && state.Ai1 < 100)
                    {
                        int num82 = effectiveExpert ? 5 : 4;
                        int num85 = state.Ai1 / 4;
                        var dir = Ai120Rotate(1f, 0f,
                            MathF.PI / (num82 * 2f) + num85 * (MathF.PI / num82));
                        float dx = dir.X;
                        float dy = dir.Y;
                        if (!effectiveExpert)
                            dx += dx > 0f ? 0.5f : -0.5f;
                        (dx, dy) = Ai120SafeNormalize(dx, dy, 0f, 1f);
                        float radius = effectiveExpert ? 450f : 300f;
                        if (ctx.DistancePx <= 2400f)
                        {
                            var targetVelNorm = Ai120SafeNormalize(
                                ctx.TargetVelocityXPx, ctx.TargetVelocityYScreenPx, 0f, 1f);
                            if (targetVelNorm.X * dx + targetVelNorm.Y * dy > 0f)
                            {
                                dx = -dx;
                                dy = -dy;
                            }
                            float tx = ctx.TargetCenterXPx;
                            float ty = ctx.TargetCenterYScreenPx;
                            float v30x = tx + ctx.TargetVelocityXPx * 90f;
                            float v30y = ty + ctx.TargetVelocityYScreenPx * 90f;
                            float v31x = tx + dx * radius - ctx.TargetVelocityXPx * 30f;
                            float v31y = ty + dy * radius - ctx.TargetVelocityYScreenPx * 30f;
                            float ddx = v31x - tx;
                            float ddy = v31y - ty;
                            if (MathF.Sqrt(ddx * ddx + ddy * ddy) < radius)
                            {
                                float v32x = tx - v31x;
                                float v32y = ty - v31y;
                                float nx = dx;
                                float ny = dy;
                                if (v32x != 0f || v32y != 0f)
                                {
                                    var norm = Ai120SafeNormalize(v32x, v32y, dx, dy);
                                    nx = norm.X;
                                    ny = norm.Y;
                                }
                                v31x = tx - nx * radius;
                                v31y = ty - ny * radius;
                            }
                            events.Projectiles.Add(new Ai120ProjectileEvent
                            {
                                ProjectileId = 919,
                                SourceState = 4,
                                OriginXPx = v31x,
                                OriginYScreenPx = v31y,
                                AimXPx = v30x - v31x,
                                AimYScreenPx = v30y - v31y,
                                ParamA = state.Ai1 / 100f,
                            });
                        }
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 100f + num81)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 5:
                {
                    float num63 = 30f - num17;
                    if (state.Ai1 % 42 == 0 && state.Ai1 < 42)
                    {
                        double rnd = nextDouble();
                        float num64 = MathF.PI * 2f * (float)rnd;
                        for (int i = 0; i < 13; i++)
                        {
                            float num66 = i / 13f;
                            var vector21 = Ai120Rotate(0f, 1f,
                                MathF.PI / 2f + MathF.PI * 2f * num66 + num64);
                            var offset = Ai120Rotate(vector21.X, vector21.Y, -MathF.PI / 2f);
                            events.Projectiles.Add(new Ai120ProjectileEvent
                            {
                                ProjectileId = 872,
                                SourceState = 5,
                                OriginXPx = 55f + offset.X * 30f,
                                OriginYScreenPx = -30f + offset.Y * 30f,
                                VelocityXPx = vector21.X * 8f,
                                VelocityYScreenPx = vector21.Y * 8f,
                                ParamA = num66,
                            });
                        }
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 42f + num63)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 6:
                {
                    float num25 = 120f - num17;
                    if (state.Ai1 % 60 == 0 && state.Ai1 < 180)
                    {
                        int num26 = state.Ai1 / 60;
                        int num27 = ctx.TargetRightOfBoss ? 1 : 0;
                        int num28 = effectiveExpert ? 8 : 6;
                        float step = 1f / num28;
                        for (int i = 0; i < num28; i++)
                        {
                            float num31 = (i * step + step * 0.5f + num26 * step * 0.5f) % 1f;
                            float angle = MathF.PI * 2f * (num31 + num27);
                            events.Projectiles.Add(new Ai120ProjectileEvent
                            {
                                ProjectileId = 923,
                                SourceState = 6,
                                OriginXPx = 0f,
                                OriginYScreenPx = -100f,
                                ParamA = angle,
                                ParamB = num26,
                            });
                        }
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 180f + num25)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 7:
                {
                    float num70 = effectiveExpert ? 40f : 20f;
                    float num71 = effectiveExpert ? 40f : 60f;
                    float num72 = num71 * (effectiveExpert ? 6f : 4f);
                    num70 -= num17;
                    if (state.Ai1 % (int)num71 == 0 && state.Ai1 < num72)
                    {
                        int pattern = state.Ai1 / (int)num71;
                        if (ctx.DistancePx <= 3200f)
                            Ai120AddLanceWall(events, pattern, effectiveExpert, ctx);
                    }
                    state.Ai1++;
                    if (state.Ai1 >= num72 + num70)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 8:
            case 9:
                {
                    float num32 = 20f - num17;
                    int num33 = state.Ai0 != 8 ? 1 : -1;
                    _ = num33;
                    flag6 = !(state.Ai1 >= 6 && state.Ai1 <= 40);
                    if (state.Ai1 > 40 && state.Ai1 <= 90)
                        num16 *= 1.5f;
                    state.Ai1++;
                    if (state.Ai1 >= 90f + num32)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 10:
                {
                    float num94 = 20f - num17;
                    flag6 = !(state.Ai1 >= 30 && state.Ai1 <= 170);
                    if (state.Ai1 == 90)
                    {
                        if (state.Ai3 == 0)
                            state.Ai3 = 1;
                        if (state.Ai3 == 2)
                            state.Ai3 = 3;
                        events.TeleportToTarget = true;
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 180f + num94)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                        state.Ai2 = 0;
                    }
                    break;
                }

            case 11:
                {
                    float num58 = 20f - num17;
                    if (state.Ai1 % 3 == 0 && state.Ai1 < 100)
                    {
                        if (ctx.DistancePx <= 2400f)
                        {
                            var v = Ai120SafeNormalize(
                                -ctx.TargetVelocityXPx, -ctx.TargetVelocityYScreenPx, 0f, -1f);
                            float tx = ctx.TargetCenterXPx;
                            float ty = ctx.TargetCenterYScreenPx;
                            float v13x = tx + ctx.TargetVelocityXPx * 90f;
                            float v13y = ty + ctx.TargetVelocityYScreenPx * 90f;
                            float v14x = tx + v.X * 100f;
                            float v14y = ty + v.Y * 100f;
                            float ddx = v14x - tx;
                            float ddy = v14y - ty;
                            if (MathF.Sqrt(ddx * ddx + ddy * ddy) < 100f)
                            {
                                float v15x = tx - v14x;
                                float v15y = ty - v14y;
                                float nx = v.X;
                                float ny = v.Y;
                                if (v15x != 0f || v15y != 0f)
                                {
                                    var norm = Ai120SafeNormalize(v15x, v15y, v.X, v.Y);
                                    nx = norm.X;
                                    ny = norm.Y;
                                }
                                v14x = tx - nx * 100f;
                                v14y = ty - ny * 100f;
                            }
                            events.Projectiles.Add(new Ai120ProjectileEvent
                            {
                                ProjectileId = 919,
                                SourceState = 11,
                                OriginXPx = v14x,
                                OriginYScreenPx = v14y,
                                AimXPx = v13x - v14x,
                                AimYScreenPx = v13y - v14y,
                                ParamA = state.Ai1 / 100f,
                            });
                        }
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 100f + num58)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 12:
                {
                    float num21 = 90f - num17;
                    if (state.Ai1 == 0)
                        events.SetArcVelocity = true;
                    bool flag11 = state.Ai1 < 60 && state.Ai1 >= 10;
                    int num22 = effectiveExpert ? 4 : 6;
                    float num23 = (state.Ai1 - 10f) / 50f;
                    if (state.Ai1 % num22 == 0 && flag11)
                    {
                        var vector7 = Ai120Rotate(0f, -20f, MathF.PI * 2f * num23);
                        events.Projectiles.Add(new Ai120ProjectileEvent
                        {
                            ProjectileId = 873,
                            SourceState = 12,
                            OriginXPx = -55f,
                            OriginYScreenPx = -30f,
                            VelocityXPx = vector7.X,
                            VelocityYScreenPx = vector7.Y,
                            ParamA = num23,
                        });
                    }
                    state.Ai1++;
                    if (state.Ai1 >= 60f + num21)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0;
                    }
                    break;
                }

            case 13:
                {
                    if (state.Ai1 == 0)
                        events.SetDespawnVelocity = true;
                    flag5 = false;
                    bool flag7 = false;
                    if (Ai120IsGenuinelyEnraged(state.Ai3))
                        flag7 = ctx.RageDespawnTime;
                    if (!flag7)
                        flag7 = !ctx.TargetValid || ctx.DistancePx > Ai120DashRangePx;
                    state.Alpha = Math.Clamp(state.Alpha + (flag7 ? 5 : -5), 0, 255);
                    bool flag10 = state.Alpha == 0 || state.Alpha == 255;
                    state.Ai1++;
                    if (state.Ai1 >= 20 && flag10)
                    {
                        if (state.Alpha == 255)
                        {
                            events.Deactivate = true;
                            earlyReturn = true;
                        }
                        else
                        {
                            state.Ai0 = 1;
                            state.Ai1 = 0;
                        }
                    }
                    break;
                }
        }

        bool phase2Now = Ai120IsPhase2(state.Ai3);
        bool genuinelyNow = Ai120IsGenuinelyEnraged(state.Ai3);
        events.Phase2 = phase2Now;
        events.GenuinelyEnraged = genuinelyNow;
        events.Immune = !flag6;
        events.ContactMultiplier = num16;
        events.Opacity = state.Opacity;
        events.Alpha = state.Alpha;
        events.LocalAi0 = state.LocalAi0;

        if (!earlyReturn)
        {
            state.LocalAi0++;
            if (state.LocalAi0 >= 44)
                state.LocalAi0 = 0;
            if (flag5)
                state.Alpha = Math.Clamp(state.Alpha - 5, 0, 255);
            events.Alpha = state.Alpha;
            events.LocalAi0 = state.LocalAi0;
        }
        _ = stateBefore;
        return state;
    }
}
