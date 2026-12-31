using System;
using Godot;

namespace Terraria3D.world;

/// <summary>Logical vanilla 2D tile state returned by a track collision source.</summary>
public readonly record struct MinecartTrackTile(int FrontFrame, int BackFrame);

/// <summary>Abstract 2D tile lookup used by the pure TrackCollision port.</summary>
public interface IMinecartTrackTileSource
{
    bool TryGetTrackTile(int tileX, int tileY, out MinecartTrackTile tile);
}

public enum MinecartTrackState
{
    NoTrack = -1,
    AboveTrack = 0,
    OnTrack = 1,
    BelowTrack = 2,
    AboveFront = 3,
    AboveBack = 4,
    OnFront = 5,
    OnBack = 6,
}

/// <summary>Result of one vanilla TrackCollision step (screen-pixel coordinates, Y down).</summary>
public readonly record struct MinecartCollisionResult(
    Vector2 Position,
    Vector2 Velocity,
    Vector2 LastBoost,
    Vector2 MagnetPosition,
    MinecartTrackState FinalState,
    int FinalTileX,
    int FinalTileY,
    int FinalColumn,
    bool OnTrack,
    bool BouncyBumper,
    bool UsedRamp,
    bool HitSwitch,
    bool BoostLeft,
    bool BoostRight,
    bool HitRegularBumper,
    bool HitOpenEnd);

/// <summary>Vanilla Minecart.GetWheelsPositions / TrackRotation output in screen pixels.</summary>
public readonly record struct MinecartWheelGeometry(
    Vector2 LeftWheel,
    Vector2 RightWheel,
    float RotationRadians,
    float GfxOffsetPixels);

/// <summary>
/// Pure port of Terraria 1.4.6.2 <c>Minecart.TrackCollision</c>.
/// Coordinates use the vanilla logical tile space of 16 pixels per tile and screen
/// Y-down pixels (0.5 world units per tile maps to 16 px at runtime). The magnet point
/// starts at <c>Position + (Width/2 - 25, Height/2) + (25, 26)</c>, steps through 2-pixel
/// grid boundaries in the velocity direction, and evaluates the exact
/// Above/On/Below Front/Back state machine, -1/-2/-3/-4 TileHeight markers, pressure
/// (bit3) and booster (bit4/bit5) flags.
/// </summary>
public static class MinecartTrackCollision
{
    public const int TilePixels = 16;
    public const int StepPixels = 2;
    public const float DefaultGravity = 0.4f;
    public const int DefaultWidth = 20;
    public const int DefaultHeight = 42;
    public const float MinecartTextureWidth = 50f;
    public const float MagnetOffsetX = 25f;
    public const float MagnetOffsetY = 26f;
    public const float WheelOffsetX = 12f;

    private static int TileHeight(int frame, int column)
    {
        if (frame < 0 || frame >= VanillaTrackFrames.FrameCount) return -1;
        if ((uint)column >= 8u) column = 0;
        return VanillaTrackFrames.TileHeight[frame][column];
    }

    private static int FrontFrame(MinecartTrackTile tile) =>
        tile.FrontFrame >= 0 && tile.FrontFrame < VanillaTrackFrames.FrameCount ? tile.FrontFrame : -1;

    private static int BackFrame(MinecartTrackTile tile) =>
        tile.BackFrame >= 0 && tile.BackFrame < VanillaTrackFrames.FrameCount ? tile.BackFrame : -1;

    public static MinecartCollisionResult Process(
        IMinecartTrackTileSource world,
        ref Vector2 position,
        ref Vector2 velocity,
        ref Vector2 lastBoost,
        int width = DefaultWidth,
        int height = DefaultHeight,
        bool followDown = false,
        bool followUp = false,
        int fallStart = 0,
        bool trackOnly = false)
    {
        if (followDown && followUp)
        {
            followDown = false;
            followUp = false;
        }

        Vector2 vector = new(width / 2f - MinecartTextureWidth / 2f, height / 2f);
        Vector2 vector2 = position + vector + new Vector2(MagnetOffsetX, MagnetOffsetY);
        Vector2 vector3 = velocity;
        float num = vector3.Length();
        if (num > 0f) vector3 /= num;
        else vector3 = Vector2.Zero;
        Vector2 vector4 = vector2;
        MinecartTrackTile tile = default;
        bool flag = false;
        bool flag2 = true;
        int num2 = -1;
        int num3 = -1;
        int num4 = -1;
        MinecartTrackState trackState = MinecartTrackState.NoTrack;
        bool flag3 = false;
        bool flag4 = false;
        bool flag5 = false;
        bool flag6 = false;
        bool hitRegularBumper = false;
        bool hitOpenEnd = false;
        bool bouncyBumper = false;
        bool boostLeft = false;
        bool boostRight = false;
        Vector2 vector5 = Vector2.Zero;
        Vector2 vector6 = Vector2.Zero;
        int finalTileX = -1;
        int finalTileY = -1;
        int finalColumn = -1;
        int guard = 0;

        while (true)
        {
            if (++guard > 4096) break;
            int num5 = (int)(vector4.X / TilePixels);
            int num6 = (int)(vector4.Y / TilePixels);
            int num7 = (int)vector4.X % TilePixels;
            if (num7 < 0) num7 += TilePixels;
            num7 /= StepPixels;
            if (flag2)
                num4 = num7;

            bool flag7 = num7 != num4;
            if ((trackState == MinecartTrackState.OnBack ||
                 trackState == MinecartTrackState.OnTrack ||
                 trackState == MinecartTrackState.OnFront) && num5 != num2)
            {
                int num8 = trackState != MinecartTrackState.OnBack
                    ? FrontFrame(tile) : BackFrame(tile);
                int connection = vector3.X < 0f
                    ? MinecartTrackRules.LeftConnection(num8)
                    : MinecartTrackRules.RightConnection(num8);
                switch (connection)
                {
                    case 0:
                        num6--;
                        vector4.Y -= 2f;
                        break;
                    case 2:
                        num6++;
                        vector4.Y += 2f;
                        break;
                }
            }

            MinecartTrackState trackState2 = MinecartTrackState.NoTrack;
            bool flag8 = false;
            if (num5 != num2 || num6 != num3)
            {
                if (flag2)
                    flag2 = false;
                else
                    flag8 = true;

                if (world.TryGetTrackTile(num5, num6, out tile))
                    flag = FrontFrame(tile) >= 0;
                else
                    flag = false;
            }

            if (flag)
            {
                MinecartTrackState trackState3 = MinecartTrackState.NoTrack;
                int num9 = FrontFrame(tile);
                int num10 = BackFrame(tile);
                int num11 = TileHeight(num9, num7);
                switch (num11)
                {
                    case -4:
                        if (trackState == MinecartTrackState.OnFront)
                        {
                            if (trackOnly)
                            {
                                vector4 -= vector6;
                                num = 0f;
                                trackState2 = MinecartTrackState.OnFront;
                                flag6 = true;
                            }
                            else
                            {
                                trackState2 = MinecartTrackState.NoTrack;
                                flag5 = true;
                                hitOpenEnd = true;
                            }
                        }
                        break;
                    case -1:
                        if (trackState == MinecartTrackState.OnFront)
                        {
                            vector4 -= vector6;
                            num = 0f;
                            trackState2 = MinecartTrackState.OnFront;
                            flag6 = true;
                            hitRegularBumper = true;
                        }
                        break;
                    case -2:
                        if (trackState != MinecartTrackState.OnFront)
                            break;
                        if (trackOnly)
                        {
                            vector4 -= vector6;
                            num = 0f;
                            trackState2 = MinecartTrackState.OnFront;
                            flag6 = true;
                            break;
                        }
                        if (vector3.X < 0f)
                        {
                            float num14 = (num5 * 16f + (num7 + 1) * 2f) - vector4.X;
                            vector4.X += num14;
                            num += num14 / vector3.X;
                        }
                        vector3.X = -vector3.X;
                        bouncyBumper = true;
                        trackState2 = MinecartTrackState.OnFront;
                        break;
                    case -3:
                        if (trackState == MinecartTrackState.OnFront)
                        {
                            trackState = MinecartTrackState.NoTrack;
                            float angle = velocity.X > 0f
                                ? (MinecartTrackRules.LeftConnection(num9) != 2
                                    ? Mathf.Pi / 4f : -Mathf.Pi / 4f)
                                : (MinecartTrackRules.RightConnection(num9) != 2
                                    ? -Mathf.Pi / 4f : Mathf.Pi / 4f);
                            vector5 = new Vector2(velocity.X, velocity.X * Mathf.Sin(angle));
                            vector5.X = velocity.X;
                            flag4 = true;
                            num = 0f;
                        }
                        break;
                    default:
                        {
                            float num12 = num6 * 16f + num11;
                            if (num5 != num2 && trackState == MinecartTrackState.NoTrack &&
                                vector4.Y > num12 && vector4.Y - num12 < 2f)
                            {
                                flag8 = false;
                                trackState = MinecartTrackState.AboveFront;
                            }

                            MinecartTrackState trackState4 = vector4.Y < num12
                                ? MinecartTrackState.AboveTrack
                                : (vector4.Y > num12 ? MinecartTrackState.BelowTrack : MinecartTrackState.OnTrack);
                            if (num10 != -1 && num10 >= 0)
                            {
                                float num13 = num6 * 16f + TileHeight(num10, num7);
                                trackState3 = vector4.Y < num13
                                    ? MinecartTrackState.AboveTrack
                                    : (vector4.Y > num13 ? MinecartTrackState.BelowTrack : MinecartTrackState.OnTrack);
                            }

                            switch (trackState4)
                            {
                                case MinecartTrackState.OnTrack:
                                    trackState2 = trackState3 == MinecartTrackState.OnTrack
                                        ? MinecartTrackState.OnTrack : MinecartTrackState.OnFront;
                                    break;
                                case MinecartTrackState.AboveTrack:
                                    trackState2 = trackState3 switch
                                    {
                                        MinecartTrackState.OnTrack => MinecartTrackState.OnBack,
                                        MinecartTrackState.BelowTrack => MinecartTrackState.AboveFront,
                                        MinecartTrackState.AboveTrack => MinecartTrackState.AboveTrack,
                                        _ => MinecartTrackState.AboveFront,
                                    };
                                    break;
                                case MinecartTrackState.BelowTrack:
                                    trackState2 = trackState3 switch
                                    {
                                        MinecartTrackState.OnTrack => MinecartTrackState.OnBack,
                                        MinecartTrackState.AboveTrack => MinecartTrackState.AboveBack,
                                        MinecartTrackState.BelowTrack => MinecartTrackState.BelowTrack,
                                        _ => MinecartTrackState.BelowTrack,
                                    };
                                    break;
                            }
                            break;
                        }
                }
            }

            if (!flag8)
            {
                if (trackState != trackState2)
                {
                    bool flag9 = false;
                    if (flag7 || vector3.Y > 0f)
                    {
                        switch (trackState)
                        {
                            case MinecartTrackState.AboveTrack:
                                switch (trackState2)
                                {
                                    case MinecartTrackState.AboveFront:
                                        trackState2 = MinecartTrackState.OnBack;
                                        break;
                                    case MinecartTrackState.AboveBack:
                                        trackState2 = MinecartTrackState.OnFront;
                                        break;
                                    case MinecartTrackState.AboveTrack:
                                        trackState2 = MinecartTrackState.OnTrack;
                                        break;
                                }
                                break;
                            case MinecartTrackState.AboveFront:
                                if (trackState2 == MinecartTrackState.BelowTrack)
                                    trackState2 = MinecartTrackState.OnFront;
                                break;
                            case MinecartTrackState.AboveBack:
                                if (trackState2 == MinecartTrackState.BelowTrack)
                                    trackState2 = MinecartTrackState.OnBack;
                                break;
                            case MinecartTrackState.OnFront:
                                trackState2 = MinecartTrackState.OnFront;
                                flag9 = true;
                                break;
                            case MinecartTrackState.OnBack:
                                trackState2 = MinecartTrackState.OnBack;
                                flag9 = true;
                                break;
                            case MinecartTrackState.OnTrack:
                                {
                                    int num15 = TileHeight(FrontFrame(tile), num7);
                                    int backFrameForTrack = BackFrame(tile) >= 0 ? BackFrame(tile) : FrontFrame(tile);
                                    int num16 = TileHeight(backFrameForTrack, num7);
                                    trackState2 = followDown
                                        ? (num15 >= num16 ? MinecartTrackState.OnFront : MinecartTrackState.OnBack)
                                        : (!followUp
                                            ? MinecartTrackState.OnFront
                                            : (num15 >= num16 ? MinecartTrackState.OnBack : MinecartTrackState.OnFront));
                                    flag9 = true;
                                    break;
                                }
                        }

                        int num17 = -1;
                        switch (trackState2)
                        {
                            case MinecartTrackState.OnTrack:
                            case MinecartTrackState.OnFront:
                                num17 = FrontFrame(tile);
                                break;
                            case MinecartTrackState.OnBack:
                                num17 = BackFrame(tile);
                                break;
                        }

                        if (num17 != -1)
                        {
                            if (!flag9 && velocity.Y > DefaultGravity)
                            {
                                // Minecart landing sound / wheel sparks (visual/audio callback).
                            }

                            if (trackState == MinecartTrackState.AboveFront &&
                                MinecartTrackRules.TrackTypeOfFrame(num17) == MinecartTrackRules.PressureTrackType)
                                flag3 = true;

                            vector3.Y = 0f;
                            vector4.Y = num6 * 16f + TileHeight(num17, num7);
                        }
                    }
                }
            }
            else if (trackState2 == MinecartTrackState.OnFront ||
                     trackState2 == MinecartTrackState.OnBack ||
                     trackState2 == MinecartTrackState.OnTrack)
            {
                if (flag && MinecartTrackRules.TrackTypeOfFrame(FrontFrame(tile)) ==
                    MinecartTrackRules.PressureTrackType)
                    flag3 = true;

                vector3.Y = 0f;
            }

            if (trackState2 == MinecartTrackState.OnFront)
            {
                int num19 = FrontFrame(tile);
                if (MinecartTrackRules.TrackTypeOfFrame(num19) == MinecartTrackRules.BoosterTrackType &&
                    lastBoost.X == 0f && lastBoost.Y == 0f)
                {
                    lastBoost = new Vector2(num5, num6);
                    if (MinecartTrackRules.BoostLeftOfFrame(num19))
                        boostLeft = true;
                    else
                        boostRight = true;
                }
            }

            num4 = num7;
            trackState = trackState2;
            num2 = num5;
            num3 = num6;
            finalTileX = num5;
            finalTileY = num6;
            finalColumn = num7;
            if (num > 0f)
            {
                float num20 = vector4.X % 2f;
                float num21 = vector4.Y % 2f;
                float num22 = 3f;
                float num23 = 3f;
                if (vector3.X < 0f)
                    num22 = num20 + 0.125f;
                else if (vector3.X > 0f)
                    num22 = 2f - num20;

                if (vector3.Y < 0f)
                    num23 = num21 + 0.125f;
                else if (vector3.Y > 0f)
                    num23 = 2f - num21;

                if (num22 == 3f && num23 == 3f)
                    break;

                float num24 = vector3.X == 0f ? float.PositiveInfinity : MathF.Abs(num22 / vector3.X);
                float num25 = vector3.Y == 0f ? float.PositiveInfinity : MathF.Abs(num23 / vector3.Y);
                float num26 = num24 < num25 ? num24 : num25;
                if (float.IsFinite(num26))
                {
                    if (num26 > num)
                    {
                        vector6 = vector3 * num;
                        num = 0f;
                    }
                    else
                    {
                        vector6 = vector3 * num26;
                        num -= num26;
                    }

                    vector4 += vector6;
                    continue;
                }
            }

            if (lastBoost.X != num2 || lastBoost.Y != num3)
                lastBoost = Vector2.Zero;

            break;
        }

        bool hitSwitch = flag3;
        bool usedRamp = flag4;
        if (flag5)
        {
            velocity.X = vector4.X - vector2.X;
            velocity.Y = DefaultGravity;
        }
        else if (flag4)
        {
            velocity = vector5;
        }
        else if (bouncyBumper)
        {
            velocity.X = -velocity.X;
            position.X = vector4.X - MagnetOffsetX - vector.X - velocity.X;
            if (vector3.Y == 0f)
                velocity.Y = 0f;
        }
        else
        {
            if (flag6)
                velocity.X = vector4.X - vector2.X;
            if (vector3.Y == 0f)
                velocity.Y = 0f;
        }

        position.Y += vector4.Y - vector2.Y - velocity.Y;
        position.Y = MathF.Round(position.Y, 2);
        bool onTrack = trackState == MinecartTrackState.OnTrack ||
            trackState is MinecartTrackState.OnFront or MinecartTrackState.OnBack;

        return new MinecartCollisionResult(
            position, velocity, lastBoost, vector4, trackState,
            finalTileX, finalTileY, finalColumn,
            onTrack, bouncyBumper, usedRamp, hitSwitch, boostLeft, boostRight,
            hitRegularBumper, hitOpenEnd);
    }

    /// <summary>
    /// Exact port of Minecart.GetWheelsPositions + Minecart.TrackRotation:
    /// run two trackOnly TrackCollision probes with WheelOffset (-12,0) and (+12,0)
    /// starting from the same player Position and shared lastBoost, then return
    /// left/right wheel positions, rotation = atan2(rightY-leftY, rightX-leftX)
    /// and the vanilla gfx offset.
    /// </summary>
    public static MinecartWheelGeometry ComputeWheelGeometry(
        IMinecartTrackTileSource world,
        Vector2 position,
        int width = DefaultWidth,
        int height = DefaultHeight,
        bool followDown = false,
        bool followUp = false)
    {
        Vector2 leftWheel = position;
        Vector2 rightWheel = position;
        Vector2 lastBoost = Vector2.Zero;
        Vector2 leftVelocity = new(-WheelOffsetX, 0f);
        Process(world, ref leftWheel, ref leftVelocity, ref lastBoost,
            width, height, followDown, followUp, fallStart: 0, trackOnly: true);
        leftWheel += leftVelocity;

        Vector2 rightVelocity = new(WheelOffsetX, 0f);
        Process(world, ref rightWheel, ref rightVelocity, ref lastBoost,
            width, height, followDown, followUp, fallStart: 0, trackOnly: true);
        rightWheel += rightVelocity;

        float dy = rightWheel.Y - leftWheel.Y;
        float dx = rightWheel.X - leftWheel.X;
        float slope = MathF.Abs(dx) < 0.0001f ? 0f : dy / dx;
        float yAt = leftWheel.Y + (position.X - leftWheel.X) * slope;
        float rotation = MathF.Abs(dx) < 0.0001f ? 0f : MathF.Atan2(dy, dx);
        float frac = (position.X - (int)position.X) * slope;
        return new MinecartWheelGeometry(leftWheel, rightWheel, rotation, yAt - position.Y + frac);
    }
}
