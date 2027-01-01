using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_112_FairyCritter (NPC.cs 40768-41233) for NPC 583 FairyCritterPink,
/// 584 FairyCritterGreen and 585 FairyCritterBlue. Pure state uses vanilla
/// screen-space pixels (X right, Y down) and center position. The runtime maps
/// screen X to world X, screen Y to -world Y, keeping Z fixed (same 2D->3D
/// mapping as AmbientCritter.Ai024). States:
/// 0 anchored random wander, flees when live player within 250 px -> 1
/// 1 horizontal flee/flight (max 4.5 px, collide bounce, 20x8 tile column scan)
/// 2 chase player rect; on overlap find fairy treasure -> 3 else -> 6
/// 3 treasure circle (15 tick decel + 195 tick circle, 210 -> 4)
/// 4 approach treasure circle; within 300->5 on treasure hitbox, >300 flee
///    back toward player; 5 orbit ore 200 ticks then despawn (FairyEffects)
/// 6 stay within 100 px of player, collide/find treasure -> 2/3
/// 7 despawn drift (x += .05 dir clamp 10, y -= .025 clamp 5)
/// ai[2]>1 makes the fairy invulnerable; same-type fairies within width*1.5
/// Manhattan px push apart .05 vertical; final direction/spriteDirection
/// update skipped when flag set. ai[2]>1 localAI[1] >= 18000 -> state 7.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai112FairyPink = 583;
    public const int Ai112FairyGreen = 584;
    public const int Ai112FairyBlue = 585;
    public const float Ai112Pixel = 0.03125f;
    public const float Ai112WidthPx = 18f;
    public const float Ai112BodyHeightPx = 20f;
    public const float Ai112FleeRangePx = 250f;
    public const float Ai112TreasureTimerTicks = 18000f;
    public const float Ai112State3CircleEndTicks = 210f;
    public const float Ai112State5CircleEndTicks = 200f;
    public const float Ai112State6StayRangePx = 100f;
    public const float Ai112State4TreasureApproachRangePx = 300f;
    public const float Ai112MaxFleeSpeedPx = 4.5f;
    public const float Ai112GroundScanTiles = 20f;
    public const float Ai112GroundScanDepthTiles = 8f;
    public const float Ai112GroundNearDepthTiles = 5f;
    public const float Ai112StateSeparationFactor = 1.5f;

    public struct Ai112TreasureResult
    {
        public bool Found;
        public int TileX;
        public int TileY;
    }

    public struct Ai112TileInfo
    {
        public bool Active;
        public bool Solid;
        public bool Liquid;
        public bool ValidForOreFinder;
        public int Priority;
        public int TileId;
        public string BlockId;
    }

    public struct Ai112State
    {
        public float Ai0;        // anchor center px / treasure tile X
        public float Ai1;        // anchor center px / treasure tile Y
        public float Ai2;        // state 0..7
        public float Ai3;        // timer
        public float LocalAi0;   // initial velocity latch
        public float LocalAi1;   // 18000-tick treasure timer
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public float OldVelocityXPx;
        public float OldVelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public bool NoTileCollide;
        public bool Invulnerable;
        public bool Done;
        public bool PlaySound;
        public bool Flag;
        public bool EncourageDespawn;
    }

    public struct Ai112Context
    {
        public Vector2 SelfCenterPx;
        public Vector2 TargetCenterPx;
        public float TargetWidthPx;
        public float TargetHeightPx;
        public bool TargetAvailable;
        public bool TargetDead;
        public bool BodySolidCollision;
        public Func<int, int, bool>? TileSolid;
        public Func<int, int, bool>? TileSolidOrLiquid;
        public Func<int, int, Ai112TileInfo>? TileInfo;
        public Func<Ai112TreasureResult>? FindTreasure;
        public Func<int, int>? NextInt;
        public Func<float>? NextFloat;
        public IReadOnlyList<Vector2>? SameTypeNeighborOffsetsPx;
    }

    public static bool IsAi112NpcId(int npcId) =>
        npcId is Ai112FairyPink or Ai112FairyGreen or Ai112FairyBlue;

    public static bool IsAi112Type(string typeId) => Ai112NpcId(typeId) != 0;

    public static int Ai112NpcId(string typeId) => typeId switch
    {
        "FairyCritterPink" => Ai112FairyPink,
        "FairyCritterGreen" => Ai112FairyGreen,
        "FairyCritterBlue" => Ai112FairyBlue,
        _ => 0,
    };

    public static string Ai112TypeForNpcId(int npcId) => npcId switch
    {
        Ai112FairyPink => "FairyCritterPink",
        Ai112FairyGreen => "FairyCritterGreen",
        Ai112FairyBlue => "FairyCritterBlue",
        _ => string.Empty,
    };

    public static int Ai112TileX(float pixelX) => ((int)pixelX) >> 4;

    public static int Ai112TileY(float pixelY) => ((int)pixelY) >> 4;

    private static Vector2 Ai112Lerp(Vector2 a, Vector2 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static Vector2 Ai112DirTo(Vector2 self, Vector2 destination)
    {
        Vector2 delta = destination - self;
        float length = delta.Length();
        return length > 0.000001f ? delta / length : Vector2.Zero;
    }

    private static Vector2 Ai112DirFrom(Vector2 self, Vector2 source)
    {
        Vector2 delta = self - source;
        float length = delta.Length();
        return length > 0.000001f ? delta / length : Vector2.Zero;
    }

    private static Vector2 Ai112ClosestPointInRect(Vector2 point, float cx, float cy,
        float halfW, float halfH) => new(
            Mathf.Clamp(point.X, cx - halfW, cx + halfW),
            Mathf.Clamp(point.Y, cy - halfH, cy + halfH));

    public static bool Ai112RectsIntersect(float ax0, float ay0, float ax1, float ay1,
        float bx0, float by0, float bx1, float by1) =>
        ax0 < bx1 && ax1 > bx0 && ay0 < by1 && ay1 > by0;

    /// <summary>Vanilla GetFairyCircleOffset (NPC.cs 41286) in screen pixels.</summary>
    public static Vector2 Ai112FairyCircleOffset(float elapsedTime, float circleRotation,
        float circleHeight, int direction)
    {
        float angle = MathF.PI * 2f * elapsedTime + MathF.PI * 0.5f;
        float rx = MathF.Cos(angle);
        float ry = MathF.Sin(angle);
        float x = (rx + 0f) * (6f * -direction);
        float y = (ry - 1f) * circleHeight;
        float cos = MathF.Cos(circleRotation);
        float sin = MathF.Sin(circleRotation);
        return new Vector2(x * cos - y * sin, x * sin + y * cos);
    }

    /// <summary>Vanilla GetBirdFlightRecommendation (NPC.cs 41265) adapted to tile callbacks.</summary>
    public static void Ai112BirdFlightRecommendation(int downScanRange, int upRange,
        int tileX, int tileY, int direction,
        Func<int, int, bool>? solidOrLiquid,
        out bool goDownwards, out bool goUpwards)
    {
        int x = tileX + direction;
        goDownwards = true;
        goUpwards = false;
        if (solidOrLiquid == null) return;
        for (int i = tileY; i < tileY + downScanRange; i++)
        {
            if (solidOrLiquid(x, i))
            {
                if (i < tileY + upRange)
                    goUpwards = true;
                goDownwards = false;
                break;
            }
        }
    }

    public static Ai112State InitialAi112State(int direction = 1) => new()
    {
        Ai0 = 0f,
        Ai1 = 0f,
        Ai2 = 0f,
        Ai3 = 0f,
        LocalAi0 = 0f,
        LocalAi1 = 0f,
        Direction = direction == 0 ? 1 : direction,
        SpriteDirection = -(direction == 0 ? 1 : direction),
    };

    /// <summary>One fixed 60 Hz AI_112 fairy critter tick (vanilla screen px math).</summary>
    public static Ai112State StepAi112State(Ai112State state, in Ai112Context ctx)
    {
        if (state.Done) return state;
        state.PlaySound = false;
        state.EncourageDespawn = false;
        state.Flag = false;
        if (state.LocalAi1 < 0f) state.LocalAi1 = 0f;
        bool flag = false;

        if (state.Ai2 > 1f)
        {
            state.LocalAi1 += 1f;
            if (state.LocalAi1 >= Ai112TreasureTimerTicks)
            {
                state.Ai2 = 7f;
                state.Direction = ctx.TargetCenterPx.X < ctx.SelfCenterPx.X ? 1 : -1;
            }
        }

        Vector2 self = ctx.SelfCenterPx;
        Vector2 target = ctx.TargetCenterPx;
        int state2 = (int)state.Ai2;
        switch (state2)
        {
            case 0:
                state.NoTileCollide = false;
                if (state.Ai0 == 0f && state.Ai1 == 0f)
                {
                    state.Ai0 = self.X;
                    state.Ai1 = self.Y;
                }
                if (state.LocalAi0 == 0f)
                {
                    state.LocalAi0 = 1f;
                    float rf0 = ctx.NextFloat != null ? ctx.NextFloat() : 0.5f;
                    float rf1 = ctx.NextFloat != null ? ctx.NextFloat() : 0.5f;
                    int sx = ctx.NextInt != null ? ctx.NextInt(2) * 2 - 1 : 1;
                    int sy = ctx.NextInt != null ? ctx.NextInt(2) * 2 - 1 : 1;
                    float speedX = Mathf.Lerp(2f, 4f, rf0) * sx;
                    float speedY = Mathf.Lerp(1f, 2f, rf1) * sy;
                    state.VelocityXPx = speedX * 0.7f;
                    state.VelocityYPx = speedY * 0.7f;
                }
                Vector2 anchorDelta = new Vector2(state.Ai0, state.Ai1) - self;
                if (anchorDelta.Length() > 20f)
                {
                    Vector2 dirSign = new(
                        anchorDelta.X > 0f ? 1f : -1f,
                        anchorDelta.Y > 0f ? 1f : -1f);
                    state.VelocityXPx += dirSign.X * 0.04f;
                    state.VelocityYPx += dirSign.Y * 0.04f;
                    if (Mathf.Abs(state.VelocityYPx) > 2f)
                        state.VelocityYPx *= 0.95f;
                }
                if (ctx.TargetAvailable && !ctx.TargetDead &&
                    (target - self).Length() < Ai112FleeRangePx)
                {
                    state.Ai2 = 1f;
                    state.Direction = !(target.X > self.X) ? 1 : -1;
                    if (state.VelocityXPx * state.Direction < 0f)
                        state.VelocityXPx = state.Direction * 2f;
                    state.Ai3 = 0f;
                }
                break;
            case 1:
                state.NoTileCollide = false;
                if (state.CollideX)
                {
                    state.Direction *= -1;
                    state.VelocityXPx = state.Direction * 2f;
                }
                if (state.CollideY)
                    state.VelocityYPx = state.OldVelocityYPx > 0f ? 1f : -1f;
                {
                    float maxSpeed = Ai112MaxFleeSpeedPx;
                    int signVel = state.VelocityXPx > 0f ? 1 : state.VelocityXPx < 0f ? -1 : 0;
                    if (signVel != state.Direction || Mathf.Abs(state.VelocityXPx) < maxSpeed)
                    {
                        state.VelocityXPx += state.Direction * 0.04f;
                        if (state.VelocityXPx * state.Direction < 0f)
                        {
                            if (Mathf.Abs(state.VelocityXPx) > maxSpeed)
                                state.VelocityXPx += state.Direction * 0.4f;
                            else
                                state.VelocityXPx += state.Direction * 0.2f;
                        }
                        else if (Mathf.Abs(state.VelocityXPx) > maxSpeed)
                        {
                            state.VelocityXPx = state.Direction * maxSpeed;
                        }
                    }
                    int num13 = (int)(self.X / 16f);
                    int num14 = 20;
                    if (state.Direction < 0) num13 -= num14;
                    int num15 = (int)((self.Y + Ai112BodyHeightPx * 0.5f) / 16f);
                    bool flag5 = true;
                    bool flag6 = false;
                    int num16 = 8;
                    bool stopScan = false;
                    for (int i = num13; i <= num13 + num14 && !stopScan; i++)
                    {
                        for (int j = num15; j < num15 + num16; j++)
                        {
                            if (ctx.TileSolidOrLiquid != null && ctx.TileSolidOrLiquid(i, j))
                            {
                                if (j < num15 + 5) flag6 = true;
                                flag5 = false;
                                stopScan = true;
                                break;
                            }
                        }
                    }
                    if (flag5) state.VelocityYPx += 0.05f;
                    else state.VelocityYPx -= 0.2f;
                    if (flag6) state.VelocityYPx -= 0.3f;
                    if (state.VelocityYPx > 3f) state.VelocityYPx = 3f;
                    if (state.VelocityYPx < -5f) state.VelocityYPx = -5f;
                }
                break;
            case 2:
                state.NoTileCollide = true;
                if (ctx.TargetDead)
                {
                    state.Ai2 = 1f;
                    state.Direction = !(target.X > self.X) ? 1 : -1;
                    if (state.VelocityXPx * state.Direction < 0f)
                        state.VelocityXPx = state.Direction * 2f;
                    state.Ai3 = 0f;
                    break;
                }
                {
                    float rectHalfW = (ctx.TargetWidthPx + 60f) * 0.5f;
                    float rectHalfH = ctx.TargetHeightPx * 0.25f;
                    bool hitTargetRect = Ai112RectsIntersect(
                        self.X - Ai112WidthPx * 0.5f, self.Y - Ai112BodyHeightPx * 0.5f,
                        self.X + Ai112WidthPx * 0.5f, self.Y + Ai112BodyHeightPx * 0.5f,
                        target.X - rectHalfW, target.Y - rectHalfH,
                        target.X + rectHalfW, target.Y + rectHalfH);
                    if (hitTargetRect)
                    {
                        var treasure = ctx.FindTreasure != null ? ctx.FindTreasure() : default;
                        if (treasure.Found)
                        {
                            state.Ai0 = treasure.TileX;
                            state.Ai1 = treasure.TileY;
                            state.Ai2 = 3f;
                            state.Ai3 = 0f;
                        }
                        else
                        {
                            state.Ai2 = 6f;
                            state.Ai3 = 0f;
                        }
                        break;
                    }
                    Vector2 closest = Ai112ClosestPointInRect(self, target.X, target.Y,
                        rectHalfW, rectHalfH);
                    Vector2 value = Ai112DirTo(self, closest) * 2f;
                    float dist = (closest - self).Length();
                    if (dist > 150f) value *= 2f;
                    else if (dist > 80f) value *= 1.5f;
                    Vector2 velocity = new(state.VelocityXPx, state.VelocityYPx);
                    velocity = Ai112Lerp(velocity, value, 0.07f);
                    state.VelocityXPx = velocity.X;
                    state.VelocityYPx = velocity.Y;
                    int pointX = Ai112TileX(self.X);
                    int pointY = Ai112TileY(self.Y);
                    if (state.Ai3 < 300f)
                    {
                        Ai112BirdFlightRecommendation(6, 3, pointX, pointY,
                            state.Direction, ctx.TileSolidOrLiquid,
                            out bool goDown, out bool goUp);
                        if (goDown) state.VelocityYPx += 0.05f;
                        if (goUp) state.VelocityYPx -= 0.02f;
                        if (state.VelocityYPx > 2f) state.VelocityYPx = 2f;
                        if (state.VelocityYPx < -4f) state.VelocityYPx = -4f;
                    }
                    if (ctx.TileSolid != null && ctx.TileSolid(pointX, pointY))
                        state.Ai3 = Mathf.Min(state.Ai3 + 2f, 400f);
                    else
                        state.Ai3 = Mathf.Max(state.Ai3 - 1f, 0f);
                }
                break;
            case 3:
                state.NoTileCollide = true;
                if (state.Ai3 == 15f) state.PlaySound = true;
                if (state.Ai3 <= 15f)
                {
                    state.VelocityXPx *= 0.9f;
                    state.VelocityYPx *= 0.9f;
                }
                else
                {
                    if (target.X > self.X) state.SpriteDirection = -1;
                    else state.SpriteDirection = 1;
                    flag = true;
                    float circleRotation = 0f;
                    float num7 = state.Ai3 - 15f;
                    float circleHeight = 22f;
                    if (num7 <= 65f)
                    {
                        circleRotation = MathF.PI / 8f;
                        circleHeight = 14f;
                    }
                    else if (num7 <= 130f)
                    {
                        circleRotation = -MathF.PI / 8f;
                        circleHeight = 18f;
                    }
                    circleRotation *= state.Direction;
                    Vector2 o1 = Ai112FairyCircleOffset(num7 / 65f, circleRotation,
                        circleHeight, state.Direction);
                    Vector2 o2 = Ai112FairyCircleOffset(num7 / 65f + 1f / 65f,
                        circleRotation, circleHeight, state.Direction);
                    Vector2 velocity = o2 - o1;
                    state.VelocityXPx = velocity.X;
                    state.VelocityYPx = velocity.Y;
                }
                state.Ai3 += 1f;
                if (state.Ai3 >= Ai112State3CircleEndTicks)
                {
                    state.Ai2 = 4f;
                    state.Ai3 = 0f;
                }
                break;
            case 4:
                state.NoTileCollide = true;
                if (ctx.TargetDead)
                {
                    state.Ai2 = 1f;
                    state.Direction = !(target.X > self.X) ? 1 : -1;
                    if (state.VelocityXPx * state.Direction < 0f)
                        state.VelocityXPx = state.Direction * 2f;
                    state.Ai3 = 0f;
                    break;
                }
                {
                    float r2x = state.Ai0 * 16f + 8f;
                    float r2y = state.Ai1 * 16f + 8f;
                    const float r2Half = 2.5f;
                    bool hitTreasureRect = Ai112RectsIntersect(
                        self.X - Ai112WidthPx * 0.5f, self.Y - Ai112BodyHeightPx * 0.5f,
                        self.X + Ai112WidthPx * 0.5f, self.Y + Ai112BodyHeightPx * 0.5f,
                        r2x - r2Half, r2y - r2Half, r2x + r2Half, r2y + r2Half);
                    if (hitTreasureRect)
                    {
                        state.Ai2 = 5f;
                        state.Ai3 = 0f;
                        break;
                    }
                    float num9 = (target - self).Length();
                    float num10 = Ai112State4TreasureApproachRangePx;
                    if (num9 > num10)
                    {
                        if (num9 < num10 + 100f && !ctx.BodySolidCollision)
                        {
                            state.NoTileCollide = false;
                            if (state.CollideX) state.VelocityXPx *= -1f;
                            if (state.CollideY) state.VelocityYPx *= -1f;
                        }
                        flag = true;
                        if (target.X > self.X) state.SpriteDirection = -1;
                        else state.SpriteDirection = 1;
                        Vector2 vector6 = Ai112DirFrom(self, target);
                        if (num9 > num10 + 60f)
                        {
                            state.VelocityXPx += vector6.X * -0.1f;
                            state.VelocityYPx += vector6.Y * -0.1f;
                            if (ctx.NextInt != null && ctx.NextInt(30) == 0)
                                state.PlaySound = true;
                        }
                        else if (num9 < num10 + 30f)
                        {
                            Vector2 destination = Ai112ClosestPointInRect(self, r2x, r2y,
                                r2Half, r2Half);
                            Vector2 vector7 = Ai112DirTo(self, destination);
                            state.VelocityXPx += vector7.X * 0.1f;
                            state.VelocityYPx += vector7.Y * 0.1f;
                        }
                        Vector2 velocity = new(state.VelocityXPx, state.VelocityYPx);
                        if (velocity.Length() > 1f)
                        {
                            velocity *= 1f / velocity.Length();
                            state.VelocityXPx = velocity.X;
                            state.VelocityYPx = velocity.Y;
                        }
                        break;
                    }
                    Vector2 vector8 = Ai112ClosestPointInRect(self, r2x, r2y,
                        r2Half, r2Half);
                    Vector2 value2 = Ai112DirTo(self, vector8);
                    float num11 = (vector8 - self).Length();
                    if (num11 > 150f) value2 *= 3f;
                    else if (num11 > 80f) value2 *= 2f;
                    int pointX = Ai112TileX(self.X);
                    int pointY = Ai112TileY(self.Y);
                    Vector2 vel = new(state.VelocityXPx, state.VelocityYPx);
                    if (state.Ai3 < 300f)
                    {
                        vel = Ai112Lerp(vel, value2, 0.07f);
                        Ai112BirdFlightRecommendation(4, 2, pointX, pointY,
                            state.Direction, ctx.TileSolidOrLiquid,
                            out bool goDown, out bool goUp);
                        if (goDown) vel.Y += 0.05f;
                        if (goUp) vel.Y -= 0.05f;
                        if (vel.Y > 1f) vel.Y = 1f;
                        if (vel.Y < -1f) vel.Y = -1f;
                    }
                    else
                    {
                        vel = Ai112Lerp(vel, value2, 0.07f);
                    }
                    state.VelocityXPx = vel.X;
                    state.VelocityYPx = vel.Y;
                    if (ctx.TileSolid != null && ctx.TileSolid(pointX, pointY))
                        state.Ai3 = Mathf.Min(state.Ai3 + 2f, 400f);
                    else
                        state.Ai3 = Mathf.Max(state.Ai3 - 1f, 0f);
                }
                break;
            case 5:
                state.LocalAi1 = 0f;
                state.NoTileCollide = true;
                if (state.Ai3 == 15f) state.PlaySound = true;
                if (state.Ai3 <= 15f)
                {
                    state.VelocityXPx *= 0.9f;
                    state.VelocityYPx *= 0.9f;
                }
                else
                {
                    flag = true;
                    float num3 = state.Ai3 - 15f;
                    int num5 = (int)(num3 / 50f);
                    float num2 = MathF.Cos(num5 * 1f) * (MathF.PI * 2f) / 16f;
                    float num4 = MathF.Cos(num5 * 2f) * 10f + 8f;
                    num2 *= state.Direction;
                    Vector2 o1 = Ai112FairyCircleOffset(num3 / 50f, num2, num4,
                        state.Direction);
                    Vector2 o2 = Ai112FairyCircleOffset(num3 / 50f + 0.02f, num2, num4,
                        state.Direction);
                    Vector2 velocity = o2 - o1;
                    state.VelocityXPx = velocity.X;
                    state.VelocityYPx = velocity.Y;
                    if (target.X > self.X) state.SpriteDirection = -1;
                    else state.SpriteDirection = 1;
                }
                state.Ai3 += 1f;
                if (state.Ai3 > Ai112State5CircleEndTicks)
                {
                    state.Done = true;
                    state.Ai2 = 7f;
                    break;
                }
                break;
            case 6:
                state.NoTileCollide = true;
                {
                    Vector2 vector = target - self;
                    if (vector.Length() > 100f)
                    {
                        state.Ai2 = 2f;
                        state.Ai3 = 0f;
                        break;
                    }
                    if (!ctx.BodySolidCollision)
                    {
                        state.NoTileCollide = false;
                        if (state.CollideX) state.VelocityXPx *= -1f;
                        if (state.CollideY) state.VelocityYPx *= -1f;
                    }
                    if (vector.Length() > 20f)
                    {
                        Vector2 dirSign = new(
                            vector.X > 0f ? 1f : -1f,
                            vector.Y > 0f ? 1f : -1f);
                        state.VelocityXPx += dirSign.X * 0.04f;
                        state.VelocityYPx += dirSign.Y * 0.04f;
                        if (Mathf.Abs(state.VelocityYPx) > 2f)
                            state.VelocityYPx *= 0.95f;
                    }
                    var treasure = ctx.FindTreasure != null ? ctx.FindTreasure() : default;
                    if (treasure.Found)
                    {
                        state.Ai0 = treasure.TileX;
                        state.Ai1 = treasure.TileY;
                        state.Ai2 = 3f;
                        state.Ai3 = 0f;
                    }
                }
                break;
            case 7:
                state.NoTileCollide = true;
                state.VelocityXPx += 0.05f * state.Direction;
                state.VelocityXPx = Mathf.Clamp(state.VelocityXPx, -10f, 10f);
                state.VelocityYPx -= 0.025f;
                state.VelocityYPx = Mathf.Clamp(state.VelocityYPx, -5f, 5f);
                state.EncourageDespawn = true;
                break;
        }

        state.Invulnerable = state.Ai2 > 1f;

        if (ctx.SameTypeNeighborOffsetsPx != null)
        {
            float limit = Ai112WidthPx * Ai112StateSeparationFactor;
            for (int i = 0; i < ctx.SameTypeNeighborOffsetsPx.Count; i++)
            {
                Vector2 offset = ctx.SameTypeNeighborOffsetsPx[i];
                if (Mathf.Abs(offset.X) + Mathf.Abs(offset.Y) < limit)
                {
                    if (offset.Y > 0f)
                        state.VelocityYPx -= 0.05f;
                    else
                        state.VelocityYPx += 0.05f;
                }
            }
        }

        state.Flag = flag;
        if (!flag)
        {
            state.Direction = state.VelocityXPx >= 0f ? 1 : -1;
            state.SpriteDirection = -state.Direction;
        }
        return state;
    }

    private bool _isAi112;
    private Ai112State _ai112;
    private float _ai112TickAccumulator;
    private float _ai112Z;

    public bool IsAi112ForTest => _isAi112;
    public float Ai112Ai0 => _ai112.Ai0;
    public float Ai112Ai1 => _ai112.Ai1;
    public float Ai112Ai2 => _ai112.Ai2;
    public float Ai112Ai3 => _ai112.Ai3;
    public float Ai112LocalAi1 => _ai112.LocalAi1;
    public Vector3 Ai112VelocityPx => new(_ai112.VelocityXPx, _ai112.VelocityYPx, 0f);
    public int Ai112Direction => _ai112.Direction;
    public int Ai112SpriteDirection => _ai112.SpriteDirection;
    public bool Ai112Invulnerable => _ai112.Invulnerable;
    public bool Ai112NoTileCollide => _ai112.NoTileCollide;
    public bool Ai112Done => _ai112.Done;
    public int Ai112Ticks { get; private set; }
    public int Ai112SoundEvents { get; private set; }
    public int Ai112TreasureSearches { get; private set; }
    public int Ai112Despawns { get; private set; }

    private void InitializeAi112Runtime()
    {
        _isAi112 = IsAi112Type(TypeId);
        if (!_isAi112) return;
        _ai112 = InitialAi112State(1);
        _ai112TickAccumulator = 0f;
        _ai112Z = GlobalPosition.Z;
        Ai112Ticks = 0;
        Ai112SoundEvents = 0;
        Ai112TreasureSearches = 0;
        Ai112Despawns = 0;
    }

    private void AdvanceAi112Runtime(float delta)
    {
        if (!_isAi112 || IsDead || delta <= 0f) return;
        _ai112TickAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai112TickAccumulator);
        _ai112TickAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
        {
            if (_ai112.Done) return;
            StepAi112RuntimeTick();
        }
    }

    private Vector2 Ai112ScreenFromWorld(Vector3 world) =>
        new(world.X / Ai112Pixel, -world.Y / Ai112Pixel);

    private Ai112TileInfo Ai112ReadTile(Main? main, Vector3I cell, int screenTileX,
        int screenTileY)
    {
        var info = new Ai112TileInfo
        {
            BlockId = "Air",
            TileId = -1,
            Priority = 0,
        };
        if (main?.Terrain == null) return info;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return info;
        int model = (int)tool.GetVoxel(cell);
        string blockId = Blocks.Id(model);
        info.Active = model != 0 && !string.Equals(blockId, "Air", StringComparison.Ordinal);
        info.BlockId = blockId;
        info.Solid = info.Active && Blocks.IsSolidModel(model);
        if (info.Active)
        {
            info.TileId = BlockPalette.TileIdOf(blockId);
            info.ValidForOreFinder = true;
            info.Priority = Ai112OrePriorityForTile(info.TileId);
        }
        var fluids = main.FluidSystem;
        if (fluids != null)
        {
            Vector3 worldCenter = new(
                (screenTileX + 0.5f) * Constants.BlockSize,
                -(screenTileY + 0.5f) * Constants.BlockSize,
                GlobalPosition.Z);
            info.Liquid = fluids.GetFluidAt(worldCenter) != FluidType.None;
        }
        return info;
    }

    private static readonly HashSet<int> Ai112FriendlyFairyTiles = new()
    {
        8, 169, 21, 467, 107, 108, 111, 221, 222, 223, 211, 12, 665, 639,
        236, 702, 227,
    };

    private static readonly HashSet<int> Ai112OreTiles = new()
    {
        8, 169, 107, 108, 111, 221, 222, 223, 211,
    };

    public static int Ai112OrePriorityForTile(int tileId) => tileId switch
    {
        28 => 100,
        407 or 404 => 150,
        7 => 200,
        166 => 210,
        6 => 220,
        167 => 230,
        9 => 240,
        168 => 250,
        8 => 260,
        169 => 270,
        22 => 300,
        204 => 310,
        37 => 400,
        21 or 467 or 441 or 468 => 500,
        12 or 665 or 639 => 550,
        107 => 600,
        221 => 610,
        108 => 620,
        222 => 630,
        111 => 640,
        223 => 650,
        129 => 675,
        211 => 700,
        227 => 750,
        656 or 701 => 760,
        751 or 752 => 770,
        236 or 702 => 810,
        _ => 0,
    };

    private Ai112TreasureResult Ai112FindTreasure(Main? main, int centerTileX,
        int centerTileY, int zCell)
    {
        Ai112SearchesIncrement();
        var result = new Ai112TreasureResult();
        if (main?.Terrain == null) return result;
        int bestPriority = -1;
        float bestDist = -1f;
        bool found = false;
        int bestX = 0, bestY = 0;
        Vector2 self = Ai112ScreenFromWorld(GlobalPosition);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return result;
        var fluids = main.FluidSystem;
        for (int tx = centerTileX - 75; tx <= centerTileX + 75; tx++)
        {
            for (int ty = centerTileY - 50; ty <= centerTileY + 50; ty++)
            {
                Vector3I cell = new(tx, -ty - 1, zCell);
                int model = (int)tool.GetVoxel(cell);
                if (model == 0) continue;
                string blockId = Blocks.Id(model);
                if (string.Equals(blockId, "Air", StringComparison.Ordinal)) continue;
                int tileId = BlockPalette.TileIdOf(blockId);
                if (!Ai112FriendlyFairyTiles.Contains(tileId)) continue;
                int priority = Ai112OrePriorityForTile(tileId);
                if (Ai112OreTiles.Contains(tileId))
                {
                    int count = 0;
                    for (int ox = tx - 3; ox <= tx + 3 && count < 40; ox++)
                    {
                        for (int oy = ty - 3; oy <= ty + 3; oy++)
                        {
                            int other = (int)tool.GetVoxel(new Vector3I(ox, -oy - 1, zCell));
                            if (Blocks.Id(other) == blockId)
                            {
                                count++;
                                if (count >= 40) break;
                            }
                        }
                    }
                    if (count < 40) priority = -1;
                }
                float dist = new Vector2(tx * 16f + 8f - self.X,
                    ty * 16f + 8f - self.Y).Length();
                if (bestPriority <= priority && (bestPriority != priority || !(dist >= bestDist)))
                {
                    bestPriority = priority;
                    bestDist = dist;
                    bestX = tx;
                    bestY = ty;
                    found = true;
                }
            }
        }
        if (found)
        {
            result.Found = true;
            result.TileX = bestX;
            result.TileY = bestY;
        }
        return result;
    }

    private void Ai112SearchesIncrement() => Ai112TreasureSearches++;

    private void StepAi112RuntimeTick()
    {
        if (IsDead || !_isAi112) return;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        Player? target = Player;
        if (target == null)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0) target = players[0] as Player;
        }
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target);
        bool targetDead = !targetAvailable || (target is Player { IsDead: true });
        Vector3 targetWorldCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + Vector3.Up * 0.8f;
        Vector2 selfPx = Ai112ScreenFromWorld(GlobalPosition);
        Vector2 targetPx = Ai112ScreenFromWorld(targetWorldCenter);
        int centerTileX = Ai112TileX(selfPx.X);
        int centerTileY = Ai112TileY(selfPx.Y);
        Vector3I selfVoxel = main?.Terrain != null
            ? (Vector3I)main.Terrain.ToLocal(GlobalPosition).Floor()
            : Vector3I.Zero;
        int zCell = selfVoxel.Z;
        bool bodySolid = main != null && Ai024BoxHitsSolid(main, GlobalPosition,
            Ai112WidthPx, Ai112BodyHeightPx);
        var tileCache = new Dictionary<(int X, int Y), Ai112TileInfo>();
        Ai112TileInfo ReadCachedTile(int tx, int ty)
        {
            if (tileCache.TryGetValue((tx, ty), out var cached)) return cached;
            var tile = Ai112ReadTile(main, new Vector3I(tx, -ty - 1, zCell), tx, ty);
            tileCache[(tx, ty)] = tile;
            return tile;
        }
        var neighborOffsets = new List<Vector2>();
        foreach (Node node in GetTree().GetNodesInGroup("ambient_critters"))
        {
            if (node == this || node is not AmbientCritter other ||
                !GodotObject.IsInstanceValid(other) || other.IsDead) continue;
            if (!IsAi112Type(other.TypeId)) continue;
            Vector2 otherPx = Ai112ScreenFromWorld(other.GlobalPosition);
            neighborOffsets.Add(otherPx - selfPx);
        }
        var ctx = new Ai112Context
        {
            SelfCenterPx = selfPx,
            TargetCenterPx = targetPx,
            TargetWidthPx = Ai024PlayerWidthPx,
            TargetHeightPx = Ai024PlayerHeightPx,
            TargetAvailable = targetAvailable,
            TargetDead = targetDead,
            BodySolidCollision = bodySolid,
            TileSolid = (tx, ty) => ReadCachedTile(tx, ty).Solid,
            TileSolidOrLiquid = (tx, ty) =>
            {
                var tile = ReadCachedTile(tx, ty);
                return tile.Solid || tile.Liquid;
            },
            TileInfo = (tx, ty) => ReadCachedTile(tx, ty),
            FindTreasure = () => Ai112FindTreasure(main, centerTileX, centerTileY, zCell),
            NextInt = max => max <= 1 ? 0 : GD.RandRange(0, max - 1),
            NextFloat = () => GD.Randf(),
            SameTypeNeighborOffsetsPx = neighborOffsets,
        };
        _ai112 = StepAi112State(_ai112, ctx);
        Ai112Ticks++;
        if (_ai112.PlaySound) Ai112SoundEvents++;
        if (_ai112.Done)
        {
            Ai112Despawns++;
            DamageImmune = false;
            QueueFree();
            return;
        }
        DamageImmune = _ai112.Invulnerable;
        _ai112.CollideX = false;
        _ai112.CollideY = false;
        float preMoveVx = _ai112.VelocityXPx;
        float preMoveVy = _ai112.VelocityYPx;
        float stepX = _ai112.VelocityXPx * Ai112Pixel;
        float stepY = -_ai112.VelocityYPx * Ai112Pixel;
        bool hitX = false, hitY = false;
        Vector3 pos = GlobalPosition;
        if (_ai112.NoTileCollide)
        {
            pos += new Vector3(stepX, stepY, 0f);
        }
        else
        {
            if (Mathf.Abs(stepX) > 1e-7f)
            {
                Vector3 next = pos + new Vector3(stepX, 0f, 0f);
                if (Ai024BoxHitsSolid(main, next, Ai112WidthPx, Ai112BodyHeightPx))
                    hitX = true;
                else
                    pos = next;
            }
            if (Mathf.Abs(stepY) > 1e-7f)
            {
                Vector3 next = pos + new Vector3(0f, stepY, 0f);
                if (Ai024BoxHitsSolid(main, next, Ai112WidthPx, Ai112BodyHeightPx))
                    hitY = true;
                else
                    pos = next;
            }
        }
        pos.Z = _ai112Z;
        GlobalPosition = pos;
        _ai112.CollideX = hitX;
        _ai112.CollideY = hitY;
        _ai112.OldVelocityXPx = preMoveVx;
        _ai112.OldVelocityYPx = preMoveVy;
        if (hitX) _ai112.VelocityXPx = 0f;
        if (hitY) _ai112.VelocityYPx = 0f;
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai112.VelocityXPx) > 0.01f)
            _heading = new Vector3(_ai112.Direction, 0f, 0f);
    }

    public void ResetAi112RuntimeForTest()
    {
        _ai112 = InitialAi112State(1);
        _ai112TickAccumulator = 0f;
        _ai112Z = GlobalPosition.Z;
        Ai112Ticks = 0;
        Ai112SoundEvents = 0;
        Ai112TreasureSearches = 0;
        Ai112Despawns = 0;
        DamageImmune = false;
    }

    public void SetAi112StateForTest(float ai0, float ai1, float ai2, float ai3,
        int direction, float vx, float vy)
    {
        _ai112.Ai0 = ai0;
        _ai112.Ai1 = ai1;
        _ai112.Ai2 = ai2;
        _ai112.Ai3 = ai3;
        _ai112.Direction = direction == 0 ? 1 : direction;
        _ai112.SpriteDirection = -_ai112.Direction;
        _ai112.VelocityXPx = vx;
        _ai112.VelocityYPx = vy;
        _ai112.CollideX = false;
        _ai112.CollideY = false;
        _ai112.OldVelocityXPx = 0f;
        _ai112.OldVelocityYPx = 0f;
        _ai112.Done = false;
        _ai112.NoTileCollide = ai2 >= 2f;
        DamageImmune = _ai112.Invulnerable;
    }

    public void AdvanceAi112ForTest(int ticks)
    {
        if (!_isAi112) return;
        for (int i = 0; i < Mathf.Max(0, ticks) && !IsDead && !_ai112.Done; i++)
            StepAi112RuntimeTick();
    }
}
