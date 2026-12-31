using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Pure 60 Hz ports of vanilla NPC aiStyle 57-61 (NPC.cs 27600-28608) for
/// Pumpkin Moon / Frost Moon bosses: 325 MourningWood and 344 Everscream (57),
/// 327 Pumpking (58), 328 Pumpking arms (59), 345 IceQueen (60), 346 SantaNK1 (61).
/// Coordinates are Terraria screen pixels (X right, Y down), centered on each
/// NPC; width/height convert to the vanilla top-left position/Center formulas.
/// </summary>
public static class MoonBossAi
{
    public struct SpawnEvent
    {
        public int ProjectileId;
        public float OriginXPx;
        public float OriginYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public int Damage;
        public float ExtraAi0;
        public float ExtraAi1;
    }

    public struct Context
    {
        public bool PlayerActive;
        public bool PlayerDead;
        public float PlayerLeftXPx;
        public float PlayerTopYPx;
        public float PlayerWidthPx;
        public float PlayerHeightPx;
        public bool DayTime;
        public float HpFraction;
        public bool BottomSolid;
        public bool BottomPointSolid;

        public readonly float PlayerCenterXPx =>
            PlayerLeftXPx + PlayerWidthPx * 0.5f;
        public readonly float PlayerCenterYPx =>
            PlayerTopYPx + PlayerHeightPx * 0.5f;
        public readonly float PlayerRightXPx =>
            PlayerLeftXPx + PlayerWidthPx;
        public readonly float PlayerBottomYPx =>
            PlayerTopYPx + PlayerHeightPx;
    }

    public struct State57
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0;
        public float Ai1;
        public int Direction;
        public int DespawnTicks;
        public bool Despawned;
    }

    public struct Arm59
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public int Side;
        public float Ai2;
        public float Ai3;
        public float LocalAi1;
        public float Rotation;
        public int SpriteDirection;
        public bool Active;
    }

    public struct State58
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
        public float LocalAi2;
        public int Direction;
        public float Rotation;
        public int DespawnTicks;
        public bool Despawned;
        public bool ArmsInitialized;
        public Arm59 LeftArm;
        public Arm59 RightArm;
    }

    public struct State60
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi1;
        public float LocalAi2;
        public int Direction;
        public float Rotation;
        public int DespawnTicks;
        public bool Despawned;
    }

    public struct State61
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0;
        public float Ai1;
        public float LocalAi1;
        public float LocalAi2;
        public int Direction;
        public int DespawnTicks;
        public bool Despawned;
    }

    public static int WidthFor(int npcId) => npcId switch
    {
        325 => 164,
        344 => 172,
        327 => 100,
        328 => 80,
        345 => 130,
        346 => 112,
        _ => 100,
    };

    public static int HeightFor(int npcId) => npcId switch
    {
        325 => 154,
        344 => 130,
        327 => 100,
        328 => 80,
        345 => 140,
        346 => 140,
        _ => 100,
    };

    public static State57 Create57(float centerXPx, float centerYPx)
        => new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            DespawnTicks = -1,
        };

    public static State58 Create58(float centerXPx, float centerYPx)
        => new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = 1,
            DespawnTicks = -1,
        };

    public static State60 Create60(float centerXPx, float centerYPx)
        => new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = 1,
            DespawnTicks = -1,
        };

    public static State61 Create61(float centerXPx, float centerYPx)
        => new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = 1,
            DespawnTicks = -1,
        };

    private static int Pick(Func<int, int, int> nextInt, int min, int maxExclusive)
        => maxExclusive <= min ? min : nextInt(min, maxExclusive);

    private static void EncourageDespawn(ref int ticks, int limit)
    {
        if (ticks < 0 || ticks > limit) ticks = limit;
    }

    private static void FinishDespawn(ref int ticks, ref bool despawned)
    {
        if (despawned || ticks < 0) return;
        ticks--;
        if (ticks <= 0) despawned = true;
    }

    private static void FaceTarget(ref int direction, float cx,
        in Context ctx)
    {
        if (!ctx.PlayerActive || ctx.PlayerDead) return;
        float px = ctx.PlayerCenterXPx;
        if (px < cx) direction = -1;
        else if (px > cx) direction = 1;
    }

    private static void AddSpawn(List<SpawnEvent> spawns, int id,
        float ox, float oy, float vx, float vy, int damage,
        float extraAi0 = 0f, float extraAi1 = 0f)
    {
        spawns.Add(new SpawnEvent
        {
            ProjectileId = id,
            OriginXPx = ox,
            OriginYPx = oy,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Damage = damage,
            ExtraAi0 = extraAi0,
            ExtraAi1 = extraAi1,
        });
    }

    // ===== aiStyle 57: MourningWood 325 / Everscream 344 =====
    public static void Step57(int npcId, ref State57 s, in Context ctx,
        List<SpawnEvent> spawns, Func<int, int, int> nextInt)
    {
        if (s.Despawned) return;
        float w = WidthFor(npcId), h = HeightFor(npcId);
        float left = s.CenterXPx - w * 0.5f;
        float top = s.CenterYPx - h * 0.5f;
        float playerLeft = ctx.PlayerLeftXPx, playerRight = ctx.PlayerRightXPx;
        float playerTop = ctx.PlayerTopYPx, playerBottom = ctx.PlayerBottomYPx;
        float playerCx = ctx.PlayerCenterXPx;
        float playerCy = ctx.PlayerCenterYPx;

        float num891 = 2f;
        if (!ctx.DayTime)
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
        if (ctx.HpFraction < 0.75f) num891 = 3f;
        if (ctx.HpFraction < 0.5f) num891 = 4f;
        bool flag62 = false;

        if (ctx.DayTime)
        {
            EncourageDespawn(ref s.DespawnTicks, 10);
            num891 = 8f;
        }
        else if (s.Ai0 == 0f)
        {
            s.Ai1 += 1f;
            if (ctx.HpFraction < 0.5f) s.Ai1 += 1f;
            if (ctx.HpFraction < 0.25f) s.Ai1 += 1f;
            if (s.Ai1 >= 300f)
            {
                s.Ai1 = 0f;
                if (ctx.HpFraction < 0.25f && npcId != 344)
                    s.Ai0 = Pick(nextInt, 3, 5);
                else
                    s.Ai0 = Pick(nextInt, 1, 3);
            }
        }
        else if (s.Ai0 == 1f)
        {
            if (npcId == 344)
            {
                if (Pick(nextInt, 0, 5) == 0) { /* dust visual */ }
                flag62 = true;
                s.Ai1 += 1f;
                if (s.Ai1 % 5f == 0f)
                {
                    float ox = left + 20f + Pick(nextInt, 0, (int)w - 40);
                    float oy = top + 20f + Pick(nextInt, 0, (int)h - 40);
                    float dx = playerCx - ox;
                    float dy = playerTop - oy;
                    dx += Pick(nextInt, -50, 51);
                    dy += Pick(nextInt, -50, 51);
                    dy -= MathF.Abs(dx) * (Pick(nextInt, 0, 21) * 0.01f);
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    float sp = 12.5f;
                    if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                    dx *= 1f + Pick(nextInt, -20, 21) * 0.02f;
                    dy *= 1f + Pick(nextInt, -20, 21) * 0.02f;
                    int extra = Pick(nextInt, 0, 31);
                    AddSpawn(spawns, 345, ox, oy, dx, dy, 43, extra);
                }
                if (s.Ai1 >= 180f) { s.Ai1 = 0f; s.Ai0 = 0f; }
            }
            else
            {
                flag62 = true;
                s.Ai1 += 1f;
                if (s.Ai1 % 15f == 0f)
                {
                    float ox = s.CenterXPx;
                    float oy = s.CenterYPx + 30f;
                    float dx = playerCx - ox;
                    float dy = playerTop - oy;
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    float sp = 10f;
                    if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                    dx *= 1f + Pick(nextInt, -20, 21) * 0.01f;
                    dy *= 1f + Pick(nextInt, -20, 21) * 0.01f;
                    AddSpawn(spawns, 325, ox, oy, dx, dy, 50);
                }
                if (s.Ai1 >= 120f) { s.Ai1 = 0f; s.Ai0 = 0f; }
            }
        }
        else if (s.Ai0 == 2f)
        {
            if (npcId == 344)
            {
                flag62 = true;
                s.Ai1 += 1f;
                if (s.Ai1 > 60f && s.Ai1 < 240f && s.Ai1 % 15f == 0f)
                {
                    float speed = 4.5f;
                    float ox = left + 20f + Pick(nextInt, 0, (int)w - 40);
                    float oy = top + 60f + Pick(nextInt, 0, (int)h - 80);
                    float dx = playerCx - ox;
                    float dy = playerTop - oy;
                    dy -= MathF.Abs(dx) * 0.3f;
                    speed += MathF.Abs(dx) * 0.004f;
                    dx += Pick(nextInt, -50, 51);
                    dy -= Pick(nextInt, 50, 201);
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    if (len > 0f) { float n = speed / len; dx *= n; dy *= n; }
                    dx *= 1f + Pick(nextInt, -30, 31) * 0.01f;
                    dy *= 1f + Pick(nextInt, -30, 31) * 0.01f;
                    int extra = Pick(nextInt, 0, 2);
                    AddSpawn(spawns, 346, ox, oy, dx, dy, 57, 0f, extra);
                }
                if (s.Ai1 >= 300f) { s.Ai1 = 0f; s.Ai0 = 0f; }
            }
            else
            {
                flag62 = true;
                s.Ai1 += 1f;
                if (s.Ai1 > 60f && s.Ai1 < 240f && s.Ai1 % 8f == 0f)
                {
                    float speed = 10f;
                    float ox = s.CenterXPx;
                    float oy = s.CenterYPx + 30f;
                    float dx = playerCx - ox;
                    float dy = playerTop - oy;
                    dy -= MathF.Abs(dx) * 0.3f;
                    speed += MathF.Abs(dx) * 0.004f;
                    if (speed > 14f) speed = 14f;
                    dx += Pick(nextInt, -50, 51);
                    dy -= Pick(nextInt, 50, 201);
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    if (len > 0f) { float n = speed / len; dx *= n; dy *= n; }
                    dx *= 1f + Pick(nextInt, -30, 31) * 0.01f;
                    dy *= 1f + Pick(nextInt, -30, 31) * 0.01f;
                    int id = 326 + Pick(nextInt, 0, 3);
                    AddSpawn(spawns, id, ox, oy, dx, dy, 40);
                }
                if (s.Ai1 >= 300f) { s.Ai1 = 0f; s.Ai0 = 0f; }
            }
        }
        else if (s.Ai0 == 3f)
        {
            num891 = 4f;
            s.Ai1 += 1f;
            if (s.Ai1 % 30f == 0f)
            {
                float ox = s.CenterXPx;
                float oy = s.CenterYPx + 30f;
                float dx = playerCx - ox;
                float dy = playerTop - oy;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                float sp = 16f;
                if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                dx *= 1f + Pick(nextInt, -20, 21) * 0.001f;
                dy *= 1f + Pick(nextInt, -20, 21) * 0.001f;
                AddSpawn(spawns, 325, ox, oy, dx, dy, 75);
            }
            if (s.Ai1 >= 120f) { s.Ai1 = 0f; s.Ai0 = 0f; }
        }
        else if (s.Ai0 == 4f)
        {
            num891 = 4f;
            s.Ai1 += 1f;
            if (s.Ai1 % 10f == 0f)
            {
                float speed = 12f;
                float ox = s.CenterXPx;
                float oy = s.CenterYPx + 30f;
                float dx = playerCx - ox;
                float dy = playerTop - oy;
                dy -= MathF.Abs(dx) * 0.2f;
                speed += MathF.Abs(dx) * 0.002f;
                if (speed > 16f) speed = 16f;
                dx += Pick(nextInt, -50, 51);
                dy -= Pick(nextInt, 50, 201);
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len > 0f) { float n = speed / len; dx *= n; dy *= n; }
                dx *= 1f + Pick(nextInt, -30, 31) * 0.005f;
                dy *= 1f + Pick(nextInt, -30, 31) * 0.005f;
                int id = 326 + Pick(nextInt, 0, 3);
                AddSpawn(spawns, id, ox, oy, dx, dy, 50);
            }
            if (s.Ai1 >= 240f) { s.Ai1 = 0f; s.Ai0 = 0f; }
        }

        if (MathF.Abs(s.CenterXPx - ctx.PlayerCenterXPx) < 50f)
            flag62 = true;

        if (flag62)
        {
            s.VelocityXPx *= 0.9f;
            if (s.VelocityXPx > -0.1f && s.VelocityXPx < 0.1f)
                s.VelocityXPx = 0f;
        }
        else
        {
            if (s.Direction > 0)
                s.VelocityXPx = (s.VelocityXPx * 20f + num891) / 21f;
            if (s.Direction < 0)
                s.VelocityXPx = (s.VelocityXPx * 20f - num891) / 21f;
        }

        bool flag63 = left < playerLeft && left + w > playerRight &&
            top + h < playerBottom - 16f;
        if (flag63)
        {
            s.VelocityYPx += 0.5f;
        }
        else if (ctx.BottomSolid)
        {
            if (s.VelocityYPx > 0f) s.VelocityYPx = 0f;
            if (s.VelocityYPx > -0.2f) s.VelocityYPx -= 0.025f;
            else s.VelocityYPx -= 0.2f;
            if (s.VelocityYPx < -4f) s.VelocityYPx = -4f;
        }
        else
        {
            if (s.VelocityYPx < 0f) s.VelocityYPx = 0f;
            if (s.VelocityYPx < 0.1f) s.VelocityYPx += 0.025f;
            else s.VelocityYPx += 0.5f;
        }
        if (s.VelocityYPx > 10f) s.VelocityYPx = 10f;

        s.CenterXPx += s.VelocityXPx;
        s.CenterYPx += s.VelocityYPx;
        FinishDespawn(ref s.DespawnTicks, ref s.Despawned);
    }

    public static void Ensure58Arms(ref State58 s)
    {
        if (s.ArmsInitialized) return;
        s.ArmsInitialized = true;
        s.LeftArm = new Arm59
        {
            CenterXPx = s.CenterXPx,
            CenterYPx = s.CenterYPx,
            Side = -1,
            SpriteDirection = 1,
            Active = true,
        };
        s.RightArm = new Arm59
        {
            CenterXPx = s.CenterXPx,
            CenterYPx = s.CenterYPx,
            Side = 1,
            Ai3 = 150f,
            SpriteDirection = -1,
            Active = true,
        };
    }

    // ===== aiStyle 58 + 59: Pumpking 327 and its two arms 328 =====
    public static void Step58(ref State58 s, in Context ctx,
        List<SpawnEvent> spawns, Func<int, int, int> nextInt)
    {
        if (s.Despawned) return;
        const int w = 100, h = 100;
        float left = s.CenterXPx - w * 0.5f;
        float top = s.CenterYPx - h * 0.5f;
        float playerLeft = ctx.PlayerLeftXPx;
        float playerTop = ctx.PlayerTopYPx;
        float playerCx = ctx.PlayerCenterXPx;
        float playerCy = ctx.PlayerCenterYPx;
        float playerRight = ctx.PlayerRightXPx;
        float playerBottom = ctx.PlayerBottomYPx;

        // localAI0 frame tick / localAI1 frame
        s.LocalAi0 += 1f;
        if (s.LocalAi0 > 6f) { s.LocalAi0 = 0f; s.LocalAi1 += 1f; if (s.LocalAi1 > 4f) s.LocalAi1 = 0f; }

        s.LocalAi2 += 1f;
        if (s.LocalAi2 > 300f)
        {
            s.LocalAi2 = 0f;
            s.Ai3 = Pick(nextInt, 0, 3);
        }
        else if (s.Ai3 == 0f && s.LocalAi2 % 30f == 0f && s.LocalAi2 > 30f)
        {
            float ox = s.CenterXPx;
            float oy = s.CenterYPx + 30f;
            float dx = playerCx - ox;
            float dy = playerTop - oy;
            dx += Pick(nextInt, -50, 51);
            dy += Pick(nextInt, 50, 201);
            dy *= 0.2f;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            const float sp = 5f;
            if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
            int id = 326 + Pick(nextInt, 0, 3);
            AddSpawn(spawns, id, ox, oy, dx, dy, 40);
        }

        bool spawnedArmsThisTick = false;
        if (s.Ai0 == 0f)
        {
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            s.Ai0 = 1f;
            Ensure58Arms(ref s);
            spawnedArmsThisTick = true;
        }

        bool targetInvalid = !ctx.PlayerActive || ctx.PlayerDead ||
            MathF.Abs(left - playerLeft) > 2000f ||
            MathF.Abs(top - playerTop) > 2000f;
        if (targetInvalid)
        {
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            if (!ctx.PlayerActive || ctx.PlayerDead ||
                MathF.Abs(left - playerLeft) > 2000f ||
                MathF.Abs(top - playerTop) > 2000f)
                s.Ai1 = 2f;
        }

        if (ctx.DayTime)
        {
            s.VelocityYPx += 0.3f;
            s.VelocityXPx *= 0.9f;
        }
        else if (s.Ai1 == 0f)
        {
            s.Ai2 += 1f;
            if (s.Ai2 >= 300f)
            {
                if (s.Ai3 != 1f)
                {
                    s.Ai1 = 0f;
                    s.Ai2 = 0f;
                }
                else
                {
                    s.Ai1 = 1f;
                    s.Ai2 = 0f;
                    FaceTarget(ref s.Direction, s.CenterXPx, ctx);
                }
            }
            float dx = playerCx - s.CenterXPx;
            float dy = playerCy - 200f - s.CenterYPx;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            int num933 = 6;
            if (s.Ai3 == 1f)
            {
                if (len > 900f) num933 = 12;
                else if (len > 600f) num933 = 10;
                else if (len > 300f) num933 = 8;
            }
            if (len > 50f)
            {
                float n = num933 / len;
                s.VelocityXPx = (s.VelocityXPx * 14f + dx * n) / 15f;
                s.VelocityYPx = (s.VelocityYPx * 14f + dy * n) / 15f;
            }
        }
        else if (s.Ai1 == 1f)
        {
            s.Ai2 += 1f;
            if (s.Ai2 >= 600f || s.Ai3 != 1f)
            {
                s.Ai1 = 0f;
                s.Ai2 = 0f;
            }
            float dx = playerCx - s.CenterXPx;
            float dy = playerCy - s.CenterYPx;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len > 0f)
            {
                float n = 16f / len;
                s.VelocityXPx = (s.VelocityXPx * 49f + dx * n) / 50f;
                s.VelocityYPx = (s.VelocityYPx * 49f + dy * n) / 50f;
            }
        }
        else if (s.Ai1 == 2f)
        {
            s.VelocityYPx += 0.1f;
            if (s.VelocityYPx < 0f) s.VelocityYPx *= 0.95f;
            s.VelocityXPx *= 0.95f;
            EncourageDespawn(ref s.DespawnTicks, 500);
        }
        s.Rotation = s.VelocityXPx * -0.02f;

        s.CenterXPx += s.VelocityXPx;
        s.CenterYPx += s.VelocityYPx;

        FaceTarget(ref s.Direction, s.CenterXPx, ctx);
        if (s.ArmsInitialized && !spawnedArmsThisTick)
            StepArm59(ref s.LeftArm, in s, in ctx, spawns, nextInt);
        if (s.ArmsInitialized && !spawnedArmsThisTick)
            StepArm59(ref s.RightArm, in s, in ctx, spawns, nextInt);
        FinishDespawn(ref s.DespawnTicks, ref s.Despawned);
    }

    private static void StepArm59(ref Arm59 arm, in State58 parent,
        in Context ctx, List<SpawnEvent> spawns, Func<int, int, int> nextInt)
    {
        if (!arm.Active) return;
        const int w = 80, h = 80;
        int side = arm.Side == 0 ? -1 : arm.Side;
        arm.SpriteDirection = -side;
        float armLeft = arm.CenterXPx - w * 0.5f;
        float armTop = arm.CenterYPx - h * 0.5f;
        float parentTopLeftY = parent.CenterYPx - 50f;
        float playerCx = ctx.PlayerCenterXPx;
        float playerCy = ctx.PlayerCenterYPx;
        float playerTop = ctx.PlayerTopYPx;

        if (parent.Ai3 == 2f)
        {
            arm.LocalAi1 += 1f;
            if (arm.LocalAi1 > 90f)
            {
                arm.LocalAi1 = 0f;
                float vx0 = arm.CenterXPx;
                float vy0 = arm.CenterYPx + 30f;
                float dx = playerCx - vx0;
                float dy = playerTop - vy0;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 1f) len = 1f;
                float n = 0.01f / len;
                dx *= n;
                dy *= n;
                AddSpawn(spawns, 329, arm.CenterXPx, arm.CenterYPx,
                    dx, dy, 60, arm.Rotation, arm.SpriteDirection);
            }
        }

        if (ctx.DayTime)
        {
            arm.VelocityYPx += 0.3f;
            arm.VelocityXPx *= 0.9f;
        }
        else if (arm.Ai2 == 0f || arm.Ai2 == 3f)
        {
            if (parent.Ai1 == 2f) { /* arm EncourageDespawn */ }
            arm.Ai3 += 1f;
            if (arm.Ai3 >= 180f)
            {
                arm.Ai2 += 1f;
                arm.Ai3 = 0f;
            }
            float dx = (playerCx + parent.CenterXPx) / 2f -
                (170f * side) - arm.CenterXPx;
            float dy = (playerCy + parent.CenterYPx) / 2f + 90f -
                arm.CenterYPx;
            float manhattan = MathF.Abs(playerCx - parent.CenterXPx) +
                MathF.Abs(playerCy - parent.CenterYPx);
            if (manhattan > 700f)
            {
                dx = parent.CenterXPx - 170f * side - arm.CenterXPx;
                dy = parent.CenterYPx + 90f - arm.CenterYPx;
            }
            float len = MathF.Sqrt(dx * dx + dy * dy);
            int speed = 6;
            if (len > 1000f) speed = 21;
            else if (len > 800f) speed = 18;
            else if (len > 600f) speed = 15;
            else if (len > 400f) speed = 12;
            else if (len > 200f) speed = 9;
            if (side < 0 && arm.CenterXPx > parent.CenterXPx) dx -= 4f;
            if (side > 0 && arm.CenterXPx < parent.CenterXPx) dx += 4f;
            if (len > 0f)
            {
                float n = speed / len;
                arm.VelocityXPx = (arm.VelocityXPx * 14f + dx * n) / 15f;
                arm.VelocityYPx = (arm.VelocityYPx * 14f + dy * n) / 15f;
            }
            if (MathF.Sqrt(dx * dx + dy * dy) > 20f)
                arm.Rotation = MathF.Atan2(dy, dx) + 1.5707964f;
        }
        else if (arm.Ai2 == 1f)
        {
            float dx = parent.CenterXPx - 200f * side - arm.CenterXPx;
            float dy = parentTopLeftY + 230f - arm.CenterYPx;
            arm.Rotation = MathF.Atan2(dy, dx) + 1.5707964f;
            arm.VelocityXPx *= 0.95f;
            arm.VelocityYPx -= 0.3f;
            if (arm.VelocityYPx < -14f) arm.VelocityYPx = -14f;
            if (armTop < parentTopLeftY - 200f)
            {
                arm.Ai2 = 2f;
                dx = playerCx - arm.CenterXPx;
                dy = playerCy - arm.CenterYPx;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len > 0f)
                {
                    float n = 18f / len;
                    arm.VelocityXPx = dx * n;
                    arm.VelocityYPx = dy * n;
                }
            }
        }
        else if (arm.Ai2 == 2f)
        {
            float manhattan = MathF.Abs(arm.CenterXPx - parent.CenterXPx) +
                MathF.Abs(arm.CenterYPx - parent.CenterYPx);
            if (armTop > ctx.PlayerTopYPx || arm.VelocityYPx < 0f ||
                manhattan > 800f)
                arm.Ai2 = 3f;
        }
        else if (arm.Ai2 == 4f)
        {
            float dx = parent.CenterXPx - 200f * side - arm.CenterXPx;
            float dy = parentTopLeftY + 230f - arm.CenterYPx;
            arm.Rotation = MathF.Atan2(dy, dx) + 1.5707964f;
            arm.VelocityYPx *= 0.95f;
            arm.VelocityXPx += 0.3f * (-side);
            if (arm.VelocityXPx < -14f) arm.VelocityXPx = -14f;
            if (arm.VelocityXPx > 14f) arm.VelocityXPx = 14f;
            if (arm.CenterXPx < parent.CenterXPx - 500f ||
                arm.CenterXPx > parent.CenterXPx + 500f)
            {
                arm.Ai2 = 5f;
                dx = playerCx - arm.CenterXPx;
                dy = playerCy - arm.CenterYPx;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len > 0f)
                {
                    float n = 17f / len;
                    arm.VelocityXPx = dx * n;
                    arm.VelocityYPx = dy * n;
                }
            }
        }
        else if (arm.Ai2 == 5f)
        {
            float manhattan = MathF.Abs(arm.CenterXPx - parent.CenterXPx) +
                MathF.Abs(arm.CenterYPx - parent.CenterYPx);
            if ((arm.VelocityXPx > 0f && arm.CenterXPx > playerCx) ||
                (arm.VelocityXPx < 0f && arm.CenterXPx < playerCx) ||
                manhattan > 800f)
                arm.Ai2 = 0f;
        }

        arm.CenterXPx += arm.VelocityXPx;
        arm.CenterYPx += arm.VelocityYPx;
    }

    // ===== aiStyle 60: IceQueen 345 =====
    public static void Step60(ref State60 s, in Context ctx,
        List<SpawnEvent> spawns, Func<int, int, int> nextInt)
    {
        if (s.Despawned) return;
        const int h = 140;
        float top = s.CenterYPx - h * 0.5f;
        float playerCx = ctx.PlayerCenterXPx;
        float playerCy = ctx.PlayerCenterYPx;
        float playerTop = ctx.PlayerTopYPx;
        float hp = ctx.HpFraction;

        if (ctx.DayTime)
        {
            if (s.VelocityXPx > 0f) s.VelocityXPx += 0.25f;
            else s.VelocityXPx -= 0.25f;
            s.VelocityYPx -= 0.1f;
            s.Rotation = s.VelocityXPx * 0.05f;
        }
        else if (s.Ai0 == 0f)
        {
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            if (s.Ai2 == 0f)
                s.Ai2 = s.CenterXPx < playerCx ? 1f : -1f;
            float num957 = MathF.Abs(s.CenterXPx - playerCx);
            const float num956 = 800f;
            if (s.CenterXPx < playerCx && s.Ai2 < 0f && num957 > num956)
                s.Ai2 = 0f;
            if (s.CenterXPx > playerCx && s.Ai2 > 0f && num957 > num956)
                s.Ai2 = 0f;
            float num958 = 0.45f, num959 = 7f;
            if (hp < 0.75f) { num958 = 0.55f; num959 = 8f; }
            if (hp < 0.5f) { num958 = 0.7f; num959 = 10f; }
            if (hp < 0.25f) { num958 = 0.8f; num959 = 11f; }
            s.VelocityXPx += s.Ai2 * num958;
            if (s.VelocityXPx > num959) s.VelocityXPx = num959;
            if (s.VelocityXPx < -num959) s.VelocityXPx = -num959;
            float num960 = playerTop - (top + h);
            if (num960 < 150f) s.VelocityYPx -= 0.2f;
            if (num960 > 200f) s.VelocityYPx += 0.2f;
            if (s.VelocityYPx > 8f) s.VelocityYPx = 8f;
            if (s.VelocityYPx < -8f) s.VelocityYPx = -8f;
            s.Rotation = s.VelocityXPx * 0.05f;
            if ((num957 < 500f || s.Ai3 < 0f) && top < playerTop)
            {
                s.Ai3 += 1f;
                int num961 = 13;
                if (hp < 0.75f) num961 = 12;
                if (hp < 0.5f) num961 = 11;
                if (hp < 0.25f) num961 = 10;
                num961++;
                if (s.Ai3 > num961) s.Ai3 = -num961;
                if (s.Ai3 == 0f)
                {
                    float ox = s.CenterXPx + s.VelocityXPx * 7f;
                    float oy = s.CenterYPx;
                    float dx = playerCx - ox;
                    float dy = playerCy - oy;
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    float sp = 6f;
                    if (hp < 0.75f) sp = 7f;
                    if (hp < 0.5f) sp = 8f;
                    if (hp < 0.25f) sp = 9f;
                    if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                    AddSpawn(spawns, 348, ox, oy, dx, dy, 42);
                }
            }
            else if (s.Ai3 < 0f)
            {
                s.Ai3 += 1f;
            }
            s.Ai1 += Pick(nextInt, 1, 4);
            if (s.Ai1 > 800f && num957 < 600f)
                s.Ai0 = -1f;
        }
        else if (s.Ai0 == 1f)
        {
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            float num967 = 0.15f, num968 = 7f;
            if (hp < 0.75f) { num967 = 0.17f; num968 = 8f; }
            if (hp < 0.5f) { num967 = 0.2f; num968 = 9f; }
            if (hp < 0.25f) { num967 = 0.25f; num968 = 10f; }
            num967 -= 0.05f;
            num968 -= 1f;
            if (s.CenterXPx < playerCx)
            {
                s.VelocityXPx += num967;
                if (s.VelocityXPx < 0f) s.VelocityXPx *= 0.98f;
            }
            if (s.CenterXPx > playerCx)
            {
                s.VelocityXPx -= num967;
                if (s.VelocityXPx > 0f) s.VelocityXPx *= 0.98f;
            }
            if (s.VelocityXPx > num968 || s.VelocityXPx < -num968)
                s.VelocityXPx *= 0.95f;
            float num969 = playerTop - (top + h);
            if (num969 < 180f) s.VelocityYPx -= 0.1f;
            if (num969 > 200f) s.VelocityYPx += 0.1f;
            if (s.VelocityYPx > 6f) s.VelocityYPx = 6f;
            if (s.VelocityYPx < -6f) s.VelocityYPx = -6f;
            s.Rotation = s.VelocityXPx * 0.01f;
            s.Ai3 += 1f;
            int num970 = 15;
            if (hp < 0.75f) num970 = 14;
            if (hp < 0.5f) num970 = 12;
            if (hp < 0.25f) num970 = 10;
            if (hp < 0.1f) num970 = 8;
            num970 += 3;
            if (s.Ai3 >= num970)
            {
                s.Ai3 = 0f;
                float ox = s.CenterXPx;
                float oy = top + h - 14f;
                if (!ctx.BottomPointSolid)
                {
                    float vy = s.VelocityYPx;
                    if (vy < 0f) vy = 0f;
                    vy += 3f;
                    float vx = s.VelocityXPx * 0.25f;
                    int extra = Pick(nextInt, 0, 5);
                    AddSpawn(spawns, 349, ox, oy, vx, vy, 37,
                        extra);
                }
            }
            s.Ai1 += Pick(nextInt, 1, 4);
            if (s.Ai1 > 600f) s.Ai0 = -1f;
        }
        else if (s.Ai0 == 2f)
        {
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            float cx = s.CenterXPx;
            float cy = s.CenterYPx - 20f;
            float num973 = Pick(nextInt, -1000, 1001);
            float num974 = Pick(nextInt, -1000, 1001);
            float len0 = MathF.Sqrt(num973 * num973 + num974 * num974);
            const float num976 = 15f;
            s.VelocityXPx *= 0.95f;
            s.VelocityYPx *= 0.95f;
            if (len0 < 0.001f) { num973 = 15f; num974 = 0f; }
            else
            {
                float n = num976 / len0;
                num973 *= n;
                num974 *= n;
            }
            s.Rotation += 0.2f;
            float ox = cx + num973 * 4f;
            float oy = cy + num974 * 4f;
            s.Ai3 += 1f;
            int num977 = 7;
            if (hp < 0.75f) num977--;
            if (hp < 0.5f) num977 -= 2;
            if (hp < 0.25f) num977 -= 3;
            if (hp < 0.1f) num977 -= 4;
            if (s.Ai3 > num977)
            {
                s.Ai3 = 0f;
                AddSpawn(spawns, 349, ox, oy, num973, num974, 35);
            }
            s.Ai1 += Pick(nextInt, 1, 4);
            if (s.Ai1 > 500f) s.Ai0 = -1f;
        }

        if (s.Ai0 == -1f)
        {
            int num979 = Pick(nextInt, 0, 3);
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
            if (MathF.Abs(s.CenterXPx - playerCx) > 1000f)
                num979 = 0;
            s.Ai0 = num979;
            s.Ai1 = 0f;
            s.Ai2 = 0f;
            s.Ai3 = 0f;
        }

        s.CenterXPx += s.VelocityXPx;
        s.CenterYPx += s.VelocityYPx;
        FinishDespawn(ref s.DespawnTicks, ref s.Despawned);
    }

    // ===== aiStyle 61: SantaNK1 346 =====
    public static void Step61(ref State61 s, in Context ctx,
        List<SpawnEvent> spawns, Func<int, int, int> nextInt)
    {
        if (s.Despawned) return;
        const int w = 112, h = 140;
        float left = s.CenterXPx - w * 0.5f;
        float top = s.CenterYPx - h * 0.5f;
        float playerLeft = ctx.PlayerLeftXPx;
        float playerRight = ctx.PlayerRightXPx;
        float playerTop = ctx.PlayerTopYPx;
        float playerBottom = ctx.PlayerBottomYPx;
        float playerCx = ctx.PlayerCenterXPx;
        float playerCy = ctx.PlayerCenterYPx;
        float hp = ctx.HpFraction;

        float num980 = 2f;
        if (!ctx.DayTime)
            FaceTarget(ref s.Direction, s.CenterXPx, ctx);
        bool flag64 = false;
        float distance = MathF.Sqrt(
            (playerCx - s.CenterXPx) * (playerCx - s.CenterXPx) +
            (playerCy - s.CenterYPx) * (playerCy - s.CenterYPx));
        bool flag65 = ctx.PlayerActive && !ctx.PlayerDead && distance <= 2000f;
        if (hp < 0.75f) num980 = 3f;
        if (hp < 0.5f) num980 = 4f;
        if (hp < 0.25f) num980 = 5f;

        if (ctx.DayTime)
        {
            EncourageDespawn(ref s.DespawnTicks, 10);
            num980 = 8f;
            if (s.VelocityXPx == 0f) s.VelocityXPx = 0.1f;
        }
        else if (s.Ai0 == 0f)
        {
            s.Ai1 += 1f;
            if (s.Ai1 >= 300f)
            {
                FaceTarget(ref s.Direction, s.CenterXPx, ctx);
                s.Ai1 = 0f;
                s.Ai0 = 1f;
            }
        }
        else if (s.Ai0 == 1f)
        {
            s.Ai1 += 1f;
            flag64 = true;
            if (flag65)
            {
                int num981 = 16;
                if (hp < 0.25f) num981 = 8;
                else if (hp < 0.5f) num981 = 11;
                else if (hp < 0.75f) num981 = 14;
                if (s.Ai1 % num981 == 0f)
                {
                    float ox = s.CenterXPx + s.Direction * 50f;
                    float oy = s.CenterYPx + Pick(nextInt, 15, 36);
                    float dx = playerCx - ox;
                    float dy = playerCy - oy;
                    dx += Pick(nextInt, -40, 41);
                    dy += Pick(nextInt, -40, 41);
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    const float sp = 15f;
                    if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                    dx *= 1f + Pick(nextInt, -20, 21) * 0.015f;
                    dy *= 1f + Pick(nextInt, -20, 21) * 0.015f;
                    AddSpawn(spawns, 180, ox, oy, dx, dy, 36);
                }
            }
            if (s.Ai1 > 240f) { s.Ai0 = 0f; s.Ai1 = 0f; }
        }

        int num987 = 600, num988 = 1200, num989 = 2700;
        if (hp < 0.25f)
        {
            num987 = (int)(num987 * 0.5);
            num988 = (int)(num988 * 0.5);
            num989 = (int)(num989 * 0.5);
        }
        else if (hp < 0.5f)
        {
            num987 = (int)(num987 * 0.75);
            num988 = (int)(num988 * 0.75);
            num989 = (int)(num989 * 0.75);
        }
        else if (hp < 0.75f)
        {
            num987 = (int)(num987 * 0.9);
            num988 = (int)(num988 * 0.9);
            num989 = (int)(num989 * 0.9);
        }

        if (Pick(nextInt, 0, num987) == 0)
        {
            float ox = s.CenterXPx - s.Direction * 24f;
            float oy = s.CenterYPx - 64f;
            float vx = Pick(nextInt, 1, 100) * s.Direction;
            float vy = 1f;
            float len = MathF.Sqrt(vx * vx + vy * vy);
            if (len > 0f) { float n = 1f / len; vx *= n; vy *= n; }
            AddSpawn(spawns, 352, ox, oy, vx, vy, 80);
        }
        if (Pick(nextInt, 0, num988) == 0)
            s.LocalAi1 = 1f;
        if (s.LocalAi1 >= 1f)
        {
            s.LocalAi1 += 1f;
            if (flag65 && s.LocalAi1 % 12f == 0f)
            {
                float ox = s.CenterXPx - s.Direction * 24f;
                float oy = s.CenterYPx - 64f;
                float dx = playerCx - ox;
                float dy = playerCy - oy;
                dx += Pick(nextInt, -50, 51);
                dy += Pick(nextInt, -50, 51);
                float len = MathF.Sqrt(dx * dx + dy * dy);
                const float sp = 12.5f;
                if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                dx *= 1f + Pick(nextInt, -20, 21) * 0.015f;
                dy *= 1f + Pick(nextInt, -20, 21) * 0.015f;
                AddSpawn(spawns, 350, ox, oy, dx, dy, 42);
            }
            if (s.LocalAi1 >= 100f) s.LocalAi1 = 0f;
        }
        if (Pick(nextInt, 0, num989) == 0)
            s.LocalAi2 = 2f;
        if (s.LocalAi2 > 0f)
        {
            s.LocalAi2 += 1f;
            if (s.LocalAi2 % 9f == 0f)
            {
                float ox = s.CenterXPx - s.Direction * 24f;
                float oy = s.CenterYPx - 64f;
                float dx = Pick(nextInt, -100, 101);
                float dy = -300f;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                const float sp = 11f;
                if (len > 0f) { float n = sp / len; dx *= n; dy *= n; }
                dx *= 1f + Pick(nextInt, -20, 21) * 0.01f;
                dy *= 1f + Pick(nextInt, -20, 21) * 0.01f;
                AddSpawn(spawns, 351, ox, oy, dx, dy, 50);
            }
            if (s.LocalAi2 >= 100f) s.LocalAi2 = 0f;
        }

        if (MathF.Abs(s.CenterXPx - playerCx) < 50f)
            flag64 = true;
        if (flag64)
        {
            s.VelocityXPx *= 0.9f;
            if (s.VelocityXPx > -0.1f && s.VelocityXPx < 0.1f)
                s.VelocityXPx = 0f;
        }
        else
        {
            if (s.Direction > 0)
                s.VelocityXPx = (s.VelocityXPx * 20f + num980) / 21f;
            if (s.Direction < 0)
                s.VelocityXPx = (s.VelocityXPx * 20f - num980) / 21f;
        }

        bool flag66 = left < playerLeft && left + w > playerRight &&
            top + h < playerBottom - 16f;
        if (flag66)
        {
            s.VelocityYPx += 0.5f;
        }
        else if (ctx.BottomSolid)
        {
            if (s.VelocityYPx > 0f) s.VelocityYPx = 0f;
            if (s.VelocityYPx > -0.2f) s.VelocityYPx -= 0.025f;
            else s.VelocityYPx -= 0.2f;
            if (s.VelocityYPx < -4f) s.VelocityYPx = -4f;
        }
        else
        {
            if (s.VelocityYPx < 0f) s.VelocityYPx = 0f;
            if (s.VelocityYPx < 0.1f) s.VelocityYPx += 0.025f;
            else s.VelocityYPx += 0.5f;
        }
        if (s.VelocityYPx > 10f) s.VelocityYPx = 10f;

        s.CenterXPx += s.VelocityXPx;
        s.CenterYPx += s.VelocityYPx;
        FinishDespawn(ref s.DespawnTicks, ref s.Despawned);
    }
}
