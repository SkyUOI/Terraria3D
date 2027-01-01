using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla NPC 551 Betsy AI_110_Betsy (NPC.cs SetDefaults 14030-14047,
/// AI_110 52112-52509). Fixed-Z side-view mapping: screen X -> world X,
/// screen Y down -> -Godot Y at the spawn plane Z.
/// </summary>
public partial class Boss
{
    public const float Ai110Pixel = 0.03125f;
    public const float Ai110WidthPx = 190f;
    public const float Ai110HeightPx = 90f;
    public const float Ai110IdleTicks = 10f;
    public const float Ai110RepositionTicks = 30f;
    public const float Ai110ProjectileClassicDamage = 35f;
    public const float Ai110Accel = 0.45f;
    public const float Ai110FlySpeed = 7.5f;
    public const float Ai110DashTicks = 30f;
    public const float Ai110DashSpeed = 23f;
    public const float Ai110FlameWindupTicks = 40f;
    public const float Ai110FlameTotalTicks = 120f;
    public const float Ai110FlameSpeed = 10f;
    public const float Ai110FireballWindupTicks = 60f;
    public const float Ai110FireballVolleyTicks = 60f;
    public const float Ai110FireballTailTicks = 60f;
    public const float Ai110FireballTotalTicks = 180f;
    public const float Ai110FireballSpeed = 12f;
    public const float Ai110CircleTicks = 60f;
    public const float Ai110CircleSpeed = 32f;
    public const float Ai110SummonTicks = 90f;
    public const float Ai110SummonScreamTick = 20f;
    public const float Ai110SummonWyvernTicks1 = 20f;
    public const float Ai110SummonWyvernTicks2 = 45f;
    public const float Ai110SummonWyvernTicks3 = 70f;
    public const float Ai110CircleOmega = MathF.PI * 2f / 60f;

    public struct Ai110State
    {
        public float CenterXPx;
        public float CenterYScreenPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
    }

    public struct Ai110Context
    {
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public int NearbyWyvernCount;
    }

    public struct Ai110Events
    {
        public bool AttackSelected;
        public int AttackState;
        public bool WindAttackSound;
        public bool FlameBreathSound;
        public bool FlameBreathSpawned;
        public float FlameOriginXPx;
        public float FlameOriginYPx;
        public float FlameVelocityXPx;
        public float FlameVelocityYPx;
        public bool FireballSpawned;
        public float FireballOriginXPx;
        public float FireballOriginYPx;
        public float FireballVelocityXPx;
        public float FireballVelocityYPx;
        public bool FlyingCircleSound;
        public bool SummonScreamSound;
        public bool GroundDestruction;
        public bool WyvernSummon;

        public void Reset()
        {
            AttackSelected = false;
            AttackState = 0;
            WindAttackSound = false;
            FlameBreathSound = false;
            FlameBreathSpawned = false;
            FlameOriginXPx = 0f;
            FlameOriginYPx = 0f;
            FlameVelocityXPx = 0f;
            FlameVelocityYPx = 0f;
            FireballSpawned = false;
            FireballOriginXPx = 0f;
            FireballOriginYPx = 0f;
            FireballVelocityXPx = 0f;
            FireballVelocityYPx = 0f;
            FlyingCircleSound = false;
            SummonScreamSound = false;
            GroundDestruction = false;
            WyvernSummon = false;
        }
    }

    public delegate int Ai110NextInt(int minInclusive, int maxExclusive);

    private static void Ai110Normalize(float x, float y,
        out float nx, out float ny)
    {
        float len = MathF.Sqrt(x * x + y * y);
        if (len <= 0.000001f)
        {
            nx = 0f;
            ny = 0f;
            return;
        }
        nx = x / len;
        ny = y / len;
    }

    private static float Ai110Distance(float x1, float y1,
        float x2, float y2) =>
        MathF.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));

    private static void Ai110SimpleFly(ref float vx, ref float vy,
        float desiredX, float desiredY, float moveSpeed)
    {
        if (vx < desiredX)
        {
            vx += moveSpeed;
            if (vx < 0f && desiredX > 0f) vx += moveSpeed;
        }
        else if (vx > desiredX)
        {
            vx -= moveSpeed;
            if (vx > 0f && desiredX < 0f) vx -= moveSpeed;
        }
        if (vy < desiredY)
        {
            vy += moveSpeed;
            if (vy < 0f && desiredY > 0f) vy += moveSpeed;
        }
        else if (vy > desiredY)
        {
            vy -= moveSpeed;
            if (vy > 0f && desiredY < 0f) vy -= moveSpeed;
        }
    }

    private static void Ai110Rotate(ref float x, ref float y, float angle)
    {
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        float nx = x * cos - y * sin;
        float ny = x * sin + y * cos;
        x = nx;
        y = ny;
    }

    private static float Ai110WrapAngle(float angle) =>
        angle - MathF.PI * 2f * MathF.Floor((angle + MathF.PI) /
            (MathF.PI * 2f));

    private static float Ai110AngleTowards(float cur, float target,
        float maxChange)
    {
        cur = Ai110WrapAngle(cur);
        target = Ai110WrapAngle(target);
        if (cur < target)
        {
            if (target - cur > MathF.PI)
                cur += MathF.PI * 2f;
        }
        else if (cur - target > MathF.PI)
        {
            cur -= MathF.PI * 2f;
        }
        cur += Math.Clamp(target - cur, -maxChange, maxChange);
        return Ai110WrapAngle(cur);
    }

    private static void Ai110DirectionTo(float fromX, float fromY,
        float toX, float toY, out float dx, out float dy)
    {
        Ai110Normalize(toX - fromX, toY - fromY, out dx, out dy);
    }

    private static int Ai110AttackDirectionCode(float dx, float dy)
    {
        if (MathF.Abs(dy) > MathF.Abs(dx) * 2f)
            return dy > 0f ? 1 : 5;
        if (MathF.Abs(dx) > MathF.Abs(dy) * 2f)
            return 3;
        return dy > 0f ? 2 : 4;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_110_Betsy.</summary>
    public static Ai110State StepAi110Betsy(Ai110State state,
        in Ai110Context ctx, Ai110NextInt nextInt,
        ref Ai110Events events)
    {
        events.Reset();
        if (state.Direction == 0) state.Direction = 1;
        if (state.SpriteDirection == 0)
            state.SpriteDirection = state.Direction;

        const float num2Base = 1f;
        float num2 = num2Base;
        int num3 = 35;
        int num4 = 35;
        const float num5 = 10f;
        const float num6 = 0.45f;
        const float num7 = 7.5f;
        const float num8 = 30f;
        const float num9 = 30f;
        const float num10 = 23f;
        const float num11 = 600f;
        const float num12 = 12f;
        const float num13 = 40f;
        const float num14 = 80f;
        const float num15 = num13 + num14;
        const float num16 = 1500f;
        const float num17 = 60f;
        const float num18 = 13f;
        const float amount = 1f / 30f;
        const float num19 = 12f;
        const int num20 = 10;
        const int num21 = 6 * num20;
        const float num22 = 60f;
        const float num23 = num17 + num21 + num22;
        const float num24 = 60f;
        const float num25 = 1f;
        const float num26 = MathF.PI * 2f * (num25 / num24);
        const float num27 = 0.1f;
        const float num28 = 32f;
        const float num29 = 90f;
        const float num30 = 20f;
        _ = num3;
        _ = num4;
        float tx = ctx.TargetCenterXPx;
        float ty = ctx.TargetCenterYPx;

        int stateId = (int)state.Ai0;
        if (stateId == 0)
        {
            state.Ai1 += 1f;
            if (state.Ai1 >= num5)
            {
                state.Ai1 = 0f;
                state.Ai0 = 1f;
                state.Ai2 = 0f;
            }
        }
        else if (stateId == 1)
        {
            if (state.Ai2 == 0f)
                state.Ai2 = state.CenterXPx < tx ? 1f : -1f;
            float destX = tx + -state.Ai2 * 300f;
            float destY = ty - 200f;
            Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                destX, destY, out float dx, out float dy);
            float desiredX = dx * num7;
            float desiredY = dy * num7;
            Ai110SimpleFly(ref state.VelocityXPx, ref state.VelocityYScreenPx,
                desiredX, desiredY, num6);
            int num31 = state.CenterXPx < tx ? 1 : -1;
            state.Direction = num31;
            state.SpriteDirection = num31;
            state.Ai1 += 1f;
            if (state.Ai1 >= num8)
            {
                int num32 = 1;
                if (state.Ai3 == 5f && nextInt(0, 3) == 0)
                    state.Ai3 += 1f;
                switch ((int)state.Ai3)
                {
                    case 0:
                    case 1:
                    case 3:
                        num32 = 2;
                        break;
                    case 2:
                        num32 = 3;
                        break;
                    case 4:
                        num32 = 4;
                        break;
                    case 5:
                        num32 = 5;
                        break;
                    case 6:
                        num32 = 3;
                        break;
                    case 7:
                        num32 = 6;
                        break;
                }
                state.Ai0 = num32;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 += 1f;
                if (state.Ai3 >= 8f)
                    state.Ai3 = 0f;
                events.AttackSelected = true;
                events.AttackState = num32;
                switch (num32)
                {
                    case 2:
                        Ai110DirectionTo(state.CenterXPx,
                            state.CenterYScreenPx, tx, ty,
                            out float v2x, out float v2y);
                        state.SpriteDirection = v2x > 0f ? 1 : -1;
                        state.Rotation = MathF.Atan2(v2y, v2x);
                        if (state.SpriteDirection == -1)
                            state.Rotation += MathF.PI;
                        state.VelocityXPx = v2x * num10;
                        state.VelocityYScreenPx = v2y * num10;
                        break;
                    case 3:
                        {
                            float v3x = tx > state.CenterXPx ? 1f : -1f;
                            state.SpriteDirection = v3x > 0f ? 1 : -1;
                            state.VelocityXPx = v3x * -2f;
                            state.VelocityYScreenPx = 0f;
                            break;
                        }
                    case 5:
                        Ai110DirectionTo(state.CenterXPx,
                            state.CenterYScreenPx, tx, ty,
                            out float vx5, out float vy5);
                        state.SpriteDirection = vx5 > 0f ? 1 : -1;
                        state.Rotation = MathF.Atan2(vy5, vx5);
                        if (state.SpriteDirection == -1)
                            state.Rotation += MathF.PI;
                        state.VelocityXPx = vx5 * num28;
                        state.VelocityYScreenPx = vy5 * num28;
                        break;
                }
            }
        }
        else if (stateId == 2)
        {
            if (state.Ai1 == 0f)
                events.WindAttackSound = true;
            state.Ai1 += 1f;
            if (state.Ai1 >= num9)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
            }
        }
        else if (stateId == 3)
        {
            state.Ai1 += 1f;
            int num33 = state.CenterXPx < tx ? 1 : -1;
            state.Ai2 = num33;
            if (state.Ai1 < num13)
            {
                float v4x = tx + num33 * -num11;
                float v4y = ty - 250f;
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    v4x, v4y, out float dx5, out float dy5);
                float v5x = dx5 * num12;
                float v5y = dy5 * num12;
                if (Ai110Distance(state.CenterXPx, state.CenterYScreenPx,
                        v4x, v4y) < num12)
                {
                    state.CenterXPx = v4x;
                    state.CenterYScreenPx = v4y;
                }
                else
                {
                    state.CenterXPx += v5x;
                    state.CenterYScreenPx += v5y;
                }
                if (Ai110Distance(v4x, v4y, state.CenterXPx,
                        state.CenterYScreenPx) < 16f)
                    state.Ai1 = num13 - 1f;
                num2 = 1.5f;
            }
            if (state.Ai1 == num13)
            {
                int num34 = tx > state.CenterXPx ? 1 : -1;
                state.VelocityXPx = num34 * 10f;
                state.VelocityYScreenPx = 0f;
                state.Direction = num34;
                state.SpriteDirection = num34;
                events.FlameBreathSpawned = true;
                events.FlameOriginXPx = state.CenterXPx;
                events.FlameOriginYPx = state.CenterYScreenPx;
                events.FlameVelocityXPx = state.VelocityXPx;
                events.FlameVelocityYPx = state.VelocityYScreenPx;
                events.FlameBreathSound = true;
            }
            if (state.Ai1 >= num13)
            {
                num2 = 1.5f;
                if (MathF.Abs(tx - state.CenterXPx) > 550f &&
                    MathF.Abs(state.VelocityXPx) < 20f)
                    state.VelocityXPx += MathF.Sign(state.VelocityXPx) * 0.5f;
            }
            if (state.Ai1 >= num15)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
            }
        }
        else if (stateId == 4)
        {
            int num35 = state.CenterXPx < tx ? 1 : -1;
            state.Ai2 = num35;
            if (state.Ai1 < num17)
            {
                float v6x = tx + num35 * -num16;
                float v6y = ty - 350f;
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    v6x, v6y, out float dx6, out float dy6);
                float valueX = dx6 * num18;
                float valueY = dy6 * num18;
                state.VelocityXPx += (valueX - state.VelocityXPx) * amount;
                state.VelocityYScreenPx +=
                    (valueY - state.VelocityYScreenPx) * amount;
                int num36 = state.CenterXPx < tx ? 1 : -1;
                state.Direction = num36;
                state.SpriteDirection = num36;
                if (Ai110Distance(v6x, v6y, state.CenterXPx,
                        state.CenterYScreenPx) < 16f)
                    state.Ai1 = num17 - 1f;
                num2 = 1.5f;
            }
            else if (state.Ai1 == num17)
            {
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    tx, ty, out float vx, out float vy);
                vy *= 0.25f;
                Ai110Normalize(vx, vy, out float nx, out float ny);
                if (nx == 0f && ny == 0f)
                {
                    nx = state.Direction;
                    ny = 0f;
                }
                state.SpriteDirection = nx > 0f ? 1 : -1;
                state.Rotation = MathF.Atan2(ny, nx);
                if (state.SpriteDirection == -1)
                    state.Rotation += MathF.PI;
                state.VelocityXPx = nx * num19;
                state.VelocityYScreenPx = ny * num19;
            }
            else
            {
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    tx, ty, out float d1x, out float _);
                state.CenterXPx += d1x * 7f;
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    tx, ty - 400f, out float _, out float d2y);
                state.CenterYScreenPx += d2y * 6f;
                if (state.Ai1 <= num23 - num22)
                    num2 = 1.5f;
                float num37 = 30f;
                float offX = (110f + num37) * state.Direction;
                float offY = 20f;
                Ai110Rotate(ref offX, ref offY, state.Rotation);
                int num38 = (int)(state.Ai1 - num17 + 1f);
                if (num38 <= num21 && num38 % num20 == 0)
                {
                    events.FireballSpawned = true;
                    events.FireballOriginXPx = state.CenterXPx + offX;
                    events.FireballOriginYPx = state.CenterYScreenPx + offY;
                    events.FireballVelocityXPx = state.VelocityXPx;
                    events.FireballVelocityYPx = state.VelocityYScreenPx;
                }
            }
            if (state.Ai1 > num23 - num22)
                state.VelocityYScreenPx -= 0.1f;
            state.Ai1 += 1f;
            if (state.Ai1 >= num23)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
            }
        }
        else if (stateId == 5)
        {
            float angle = -num26 * state.Direction;
            Ai110Rotate(ref state.VelocityXPx, ref state.VelocityYScreenPx,
                angle);
            state.CenterYScreenPx -= num27;
            Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                tx, ty, out float dx7, out float dy7);
            state.CenterXPx += dx7 * 10f;
            state.CenterYScreenPx += dy7 * 10f;
            state.Rotation -= num26 * state.Direction;
            num2 *= 0.7f;
            if (state.Ai1 == 1f)
                events.FlyingCircleSound = true;
            state.Ai1 += 1f;
            if (state.Ai1 >= num24)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.VelocityXPx /= 2f;
                state.VelocityYScreenPx /= 2f;
            }
        }
        else if (stateId == 6)
        {
            if (state.Ai1 == 0f)
            {
                float dest2X = tx;
                float dest2Y = ty - 200f;
                Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx,
                    dest2X, dest2Y, out float dx8, out float dy8);
                float desired2X = dx8 * num7 * 2f;
                float desired2Y = dy8 * num7 * 2f;
                Ai110SimpleFly(ref state.VelocityXPx,
                    ref state.VelocityYScreenPx, desired2X, desired2Y,
                    num6 * 2f);
                int num39 = state.CenterXPx < tx ? 1 : -1;
                state.Direction = num39;
                state.SpriteDirection = num39;
                state.Ai2 += 1f;
                if (Ai110Distance(state.CenterXPx, state.CenterYScreenPx,
                        tx, ty) < 350f || state.Ai2 >= 180f)
                    state.Ai1 = 1f;
            }
            else
            {
                if (state.Ai1 == 1f)
                    events.SummonScreamSound = true;
                if (state.Ai1 < num30)
                {
                    state.VelocityXPx *= 0.95f;
                    state.VelocityYScreenPx *= 0.95f;
                }
                else
                {
                    state.VelocityXPx *= 0.98f;
                    state.VelocityYScreenPx *= 0.98f;
                }
                if (state.Ai1 == num30)
                {
                    if (state.VelocityYScreenPx > 0f)
                        state.VelocityYScreenPx /= 3f;
                    state.VelocityYScreenPx -= 3f;
                }
                num2 *= 0.85f;
                if (state.Ai1 == 20f || state.Ai1 == 25f ||
                    state.Ai1 == 30f)
                    events.GroundDestruction = true;
                bool flag3 = state.Ai1 == 20f || state.Ai1 == 45f ||
                    state.Ai1 == 70f;
                if (ctx.NearbyWyvernCount > 4)
                    flag3 = false;
                if (flag3)
                    events.WyvernSummon = true;
                state.Ai1 += 1f;
            }
            if (state.Ai1 >= num29)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
            }
        }

        state.LocalAi0 += num2;
        if (state.LocalAi0 >= 36f)
            state.LocalAi0 = 0f;
        state.LocalAi1 += 1f;
        if (state.LocalAi1 >= 60f)
            state.LocalAi1 = 0f;

        Ai110DirectionTo(state.CenterXPx, state.CenterYScreenPx, tx, ty,
            out float rdx, out float rdy);
        float num46 = MathF.Atan2(rdy, rdx);
        float num47 = 0.04f;
        switch ((int)state.Ai0)
        {
            case 2:
            case 5:
                num47 = 0f;
                break;
            case 3:
                num47 = 0.01f;
                num46 = 0f;
                if (state.SpriteDirection == -1)
                    num46 -= MathF.PI;
                if (state.Ai1 >= num13)
                {
                    num46 += state.SpriteDirection * MathF.PI / 12f;
                    num47 = 0.05f;
                }
                break;
            case 4:
                num47 = 0.01f;
                num46 = MathF.PI;
                if (state.SpriteDirection == 1)
                    num46 += MathF.PI;
                break;
            case 6:
                num47 = 0.02f;
                num46 = 0f;
                if (state.SpriteDirection == -1)
                    num46 -= MathF.PI;
                break;
        }
        if (state.SpriteDirection == -1)
            num46 += MathF.PI;
        if (num47 != 0f)
            state.Rotation = Ai110AngleTowards(state.Rotation, num46, num47);

        state.CenterXPx += state.VelocityXPx;
        state.CenterYScreenPx += state.VelocityYScreenPx;
        return state;
    }

    private bool _ai110Active;
    private bool _ai110StatePositionInitialized;
    private Ai110State _ai110State;
    private Ai110Events _ai110Events;
    private float _ai110Accumulator;
    private float _ai110AnchorZ;
    private int _ai110NextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    public bool IsAi110Betsy => _ai110Active;
    public int Ai110TicksProcessed { get; private set; }
    public float Ai110CenterXPx => _ai110State.CenterXPx;
    public float Ai110CenterYScreenPx => _ai110State.CenterYScreenPx;
    public float Ai110VelocityXPx => _ai110State.VelocityXPx;
    public float Ai110VelocityYScreenPx => _ai110State.VelocityYScreenPx;
    public float Ai110Rotation => _ai110State.Rotation;
    public float Ai110Ai1 => _ai110State.Ai1;
    public float Ai110Ai2 => _ai110State.Ai2;
    public float Ai110Ai3 => _ai110State.Ai3;
    public float Ai110LocalAi0 => _ai110State.LocalAi0;
    public int Ai110Direction => _ai110State.Direction;
    public int Ai110SpriteDirection => _ai110State.SpriteDirection;

    private void InitializeAi110Betsy()
    {
        _ai110Active = TypeId == "Betsy";
        if (!_ai110Active) return;
        _ai110State = new Ai110State
        {
            CenterXPx = 0f,
            CenterYScreenPx = 0f,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
            Rotation = 0f,
            Direction = 1,
            SpriteDirection = 1,
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
        };
        _ai110StatePositionInitialized = false;
        _ai110Accumulator = 0f;
        _ai110AnchorZ = 0f;
        Ai110TicksProcessed = 0;
        BetsyAttackCount = 0;
        BetsyFireballsSpawned = 0;
        BetsyFlameBreathsSpawned = 0;
        BetsyWyvernsSpawned = 0;
        BetsyCircleAttacks = 0;
        LastBetsyAttack = string.Empty;
        _betsyLastFrame = -1;
        _betsyWingFrame = -1;
        _betsyAnimClock = 0f;
        _betsyWyverns.Clear();
    }

    private void EnsureAi110PositionInitialized()
    {
        if (!_ai110Active || _ai110StatePositionInitialized) return;
        _ai110StatePositionInitialized = true;
        Vector3 p = GlobalPosition;
        _ai110AnchorZ = p.Z;
        _ai110State.CenterXPx = p.X / Ai110Pixel;
        _ai110State.CenterYScreenPx = -p.Y / Ai110Pixel;
        ScanAi110Target(out float tx, out _, out bool found);
        if (found)
        {
            _ai110State.Direction =
                _ai110State.CenterXPx < tx ? 1 : -1;
            _ai110State.SpriteDirection = _ai110State.Direction;
        }
    }

    private Vector3 Ai110PixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai110Pixel, -yScreenPx * Ai110Pixel, _ai110AnchorZ);

    private void ScanAi110Target(out float tx, out float ty, out bool found)
    {
        float cx = _ai110State.CenterXPx;
        float cy = _ai110State.CenterYScreenPx;
        tx = cx;
        ty = cy;
        found = false;
        float bestDistSq = float.MaxValue;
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
                Vector3 w = crystal.GlobalPosition + Vector3.Up * 0.85f;
                float px = w.X / Ai110Pixel;
                float py = -w.Y / Ai110Pixel;
                float dx = px - cx;
                float dy = py - cy;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    tx = px;
                    ty = py;
                    found = true;
                }
            }
        }
        if (Player != null && GodotObject.IsInstanceValid(Player) &&
            !Player.IsDead)
        {
            Vector3 w = Player.GlobalPosition;
            float px = w.X / Ai110Pixel;
            float py = -w.Y / Ai110Pixel;
            float dx = px - cx;
            float dy = py - cy;
            float d2 = dx * dx + dy * dy;
            if (d2 <= bestDistSq)
            {
                tx = px;
                ty = py;
                found = true;
            }
        }
    }

    private int CountAi110NearbyWyverns()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("boss_minion"))
        {
            if (node is BetsyWyvern wyvern &&
                GodotObject.IsInstanceValid(wyvern) &&
                !wyvern.IsQueuedForDeletion() && !wyvern.IsDead)
                count++;
        }
        foreach (Node node in tree.GetNodesInGroup("dd2_enemy"))
        {
            if (node is OldOnesArmyEnemy enemy && enemy.NpcId == 560 &&
                GodotObject.IsInstanceValid(enemy) &&
                !enemy.IsQueuedForDeletion() && !enemy.IsDead)
                count++;
        }
        return count;
    }

    private static string Ai110AttackName(int attackState) => attackState switch
    {
        2 => "WindDash",
        3 => "FlameBreath",
        4 => "FireballVolley",
        5 => "FlyingCircle",
        6 => "SummonWyverns",
        _ => string.Empty,
    };

    /// <summary>Force a Betsy AI_110 attack state (tests/showcase).</summary>
    public void ForceBetsyAttack(string kind)
    {
        if (TypeId != "Betsy" || IsDead) return;
        EnsureComInitialized();
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        if (!_ai110Active) InitializeAi110Betsy();
        EnsureAi110PositionInitialized();
        ScanAi110Target(out float tx, out float ty, out bool found);
        if (!found)
        {
            tx = _ai110State.CenterXPx;
            ty = _ai110State.CenterYScreenPx;
        }
        switch (kind)
        {
            case "Idle":
                _ai110State.Ai0 = 0f;
                _ai110State.Ai1 = 0f;
                _ai110State.Ai2 = 0f;
                break;
            case "Reposition":
                _ai110State.Ai0 = 1f;
                _ai110State.Ai1 = 0f;
                _ai110State.Ai2 = 0f;
                break;
            case "Dash":
                ForceAi110EnterAttack(2, tx, ty);
                break;
            case "FlameBreath":
                ForceAi110EnterAttack(3, tx, ty);
                break;
            case "FireballVolley":
                ForceAi110EnterAttack(4, tx, ty);
                break;
            case "Circle":
                ForceAi110EnterAttack(5, tx, ty);
                break;
            case "Summon":
                ForceAi110EnterAttack(6, tx, ty);
                break;
        }
    }

    private void ForceAi110EnterAttack(int attack, float tx, float ty)
    {
        _ai110State.Ai0 = attack;
        _ai110State.Ai1 = 0f;
        _ai110State.Ai2 = 0f;
        LastBetsyAttack = Ai110AttackName(attack);
        BetsyAttackCount++;
        switch (attack)
        {
            case 2:
                Ai110DirectionTo(_ai110State.CenterXPx,
                    _ai110State.CenterYScreenPx, tx, ty,
                    out float vx2, out float vy2);
                _ai110State.SpriteDirection = vx2 > 0f ? 1 : -1;
                _ai110State.Rotation = MathF.Atan2(vy2, vx2);
                if (_ai110State.SpriteDirection == -1)
                    _ai110State.Rotation += MathF.PI;
                _ai110State.VelocityXPx = vx2 * Ai110DashSpeed;
                _ai110State.VelocityYScreenPx = vy2 * Ai110DashSpeed;
                break;
            case 3:
                {
                    float v3x = tx > _ai110State.CenterXPx ? 1f : -1f;
                    _ai110State.SpriteDirection = v3x > 0f ? 1 : -1;
                    _ai110State.VelocityXPx = v3x * -2f;
                    _ai110State.VelocityYScreenPx = 0f;
                    break;
                }
            case 5:
                Ai110DirectionTo(_ai110State.CenterXPx,
                    _ai110State.CenterYScreenPx, tx, ty,
                    out float vx5, out float vy5);
                _ai110State.SpriteDirection = vx5 > 0f ? 1 : -1;
                _ai110State.Rotation = MathF.Atan2(vy5, vx5);
                if (_ai110State.SpriteDirection == -1)
                    _ai110State.Rotation += MathF.PI;
                _ai110State.VelocityXPx = vx5 * Ai110CircleSpeed;
                _ai110State.VelocityYScreenPx = vy5 * Ai110CircleSpeed;
                BetsyCircleAttacks++;
                break;
        }
    }

    private void TickBetsy(float dt)
    {
        if (!_ai110Active) InitializeAi110Betsy();
        if (!_ai110Active) return;
        EnsureAi110PositionInitialized();
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        if (IsDead || dt <= 0f) return;
        _ai110Accumulator += dt * 60f;
        int steps = (int)_ai110Accumulator;
        if (steps <= 0)
        {
            Velocity = Vector3.Zero;
            return;
        }
        _ai110Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi110RuntimeTick();
        }
        Velocity = Vector3.Zero;
        UpdateBetsyPresentation(dt);
    }

    private void StepAi110RuntimeTick()
    {
        ScanAi110Target(out float tx, out float ty, out bool found);
        if (!found)
        {
            tx = _ai110State.CenterXPx;
            ty = _ai110State.CenterYScreenPx;
        }
        var ctx = new Ai110Context
        {
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            NearbyWyvernCount = CountAi110NearbyWyverns(),
        };
        _ai110State = StepAi110Betsy(_ai110State, ctx,
            _ai110NextIntRuntime, ref _ai110Events);
        Ai110TicksProcessed++;
        ApplyAi110Events();
        if (IsDead || IsQueuedForDeletion()) return;
        GlobalPosition = Ai110PixelToWorld(_ai110State.CenterXPx,
            _ai110State.CenterYScreenPx);
    }

    private void ApplyAi110Events()
    {
        var ev = _ai110Events;
        if (ev.AttackSelected)
        {
            string name = Ai110AttackName(ev.AttackState);
            if (!string.IsNullOrEmpty(name))
            {
                LastBetsyAttack = name;
                BetsyAttackCount++;
            }
            if (ev.AttackState == 5)
                BetsyCircleAttacks++;
        }
        if (ev.WindAttackSound)
        {
            PlayDd2BossSound("dd2_betsy_wind_attack");
            Dd2BossAttackSoundCount++;
            SpawnDd2Dust(GlobalPosition, 5, new Color(1f, 0.42f, 0.22f), 1.6f);
        }
        if (ev.FlameBreathSound)
        {
            PlayDd2BossSound("dd2_betsy_flame_breath");
            Dd2BossAttackSoundCount++;
        }
        if (ev.FlameBreathSpawned)
        {
            var projectile = SpawnBetsyProjectile("FlameBreath",
                BetsyBreathOrigin, Vector3.Zero,
                BetsyHazardDamage((int)Ai110ProjectileClassicDamage),
                78f / 60f, "Projectile_687");
            if (projectile != null)
            {
                BetsyFlameBreathsSpawned++;
                SpawnDd2Dust(BetsyBreathOrigin, 6,
                    new Color(1f, 0.5f, 0.22f), 1.8f);
            }
        }
        if (ev.FireballSpawned)
        {
            Vector3 origin = Ai110PixelToWorld(ev.FireballOriginXPx,
                ev.FireballOriginYPx);
            Vector3 velocity = new(
                ev.FireballVelocityXPx * Ai110Pixel * 60f,
                -ev.FireballVelocityYPx * Ai110Pixel * 60f, 0f);
            var projectile = SpawnBetsyProjectile("Fireball", origin,
                velocity, BetsyHazardDamage((int)Ai110ProjectileClassicDamage),
                5.0f, "Projectile_686");
            if (projectile != null)
            {
                BetsyFireballsSpawned++;
                PlayDd2BossSound("dd2_betsy_fireball_shot");
                Dd2BossAttackSoundCount++;
                SpawnDd2Dust(origin, 3, new Color(1f, 0.5f, 0.22f), 1.2f);
            }
        }
        if (ev.FlyingCircleSound)
        {
            PlayDd2BossSound("dd2_betsy_flying_circle_attack");
            Dd2BossAttackSoundCount++;
        }
        if (ev.SummonScreamSound)
        {
            PlayDd2BossSound("dd2_betsy_scream");
            Dd2BossAttackSoundCount++;
        }
        if (ev.GroundDestruction)
        {
            SpawnDd2Dust(GlobalPosition + Vector3.Down * 1.5f, 8,
                new Color(1f, 0.56f, 0.3f), 2.0f);
        }
        if (ev.WyvernSummon)
            SpawnAi110SummonWyverns();
    }

    private void SpawnAi110SummonWyverns()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true)
            return;
        var portals = new List<Node3D>();
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
            {
                if (node is Node3D portal &&
                    GodotObject.IsInstanceValid(portal) &&
                    !portal.IsQueuedForDeletion())
                    portals.Add(portal);
            }
        }
        if (portals.Count == 0)
        {
            SpawnAi110WyvernFallback();
            return;
        }
        float angle = (float)GD.RandRange(0.0, MathF.PI * 2f);
        float scale = 0.6f + (float)GD.RandRange(0.0, 0.4f);
        float vector8X = _ai110State.CenterXPx +
            MathF.Cos(angle) * 2f * 300f * scale;
        float vector8Y = _ai110State.CenterYScreenPx +
            MathF.Sin(angle) * 300f * scale;
        ScanAi110Target(out float tx, out float ty, out bool found);
        if (!found)
        {
            tx = _ai110State.CenterXPx;
            ty = _ai110State.CenterYScreenPx;
        }
        if (Ai110Distance(vector8X, vector8Y, tx, ty) > 100f)
        {
            Vector3 pos = Ai110PixelToWorld(vector8X, vector8Y);
            if (main.SpawnManager.SpawnBetsyWyvern(this, pos) is { } wyvern)
            {
                _betsyWyverns.Add(wyvern);
                BetsyWyvernsSpawned++;
                SoundManager.PlayTrackedSoundBySoundName(
                    "dd2_betsy_summon", pos);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            Node3D portal = portals[GD.RandRange(0, portals.Count - 1)];
            Vector3 pos = portal.GlobalPosition + Vector3.Up * 1.1f;
            if (main.SpawnManager.SpawnBetsyWyvern(this, pos) is { } wyvern2)
            {
                _betsyWyverns.Add(wyvern2);
                BetsyWyvernsSpawned++;
                SoundManager.PlayTrackedSoundBySoundName(
                    "dd2_betsy_summon", pos);
            }
        }
    }

    private void SpawnAi110WyvernFallback()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true ||
            Player == null)
            return;
        _betsyWyverns.RemoveAll(w => w == null ||
            !GodotObject.IsInstanceValid(w) || w.IsDead ||
            w.IsQueuedForDeletion());
        if (_betsyWyverns.Count >= 4) return;
        float angle = (float)GD.RandRange(0.0, MathF.PI * 2f);
        float radius = 10f + (float)GD.RandRange(0.0, 4.0);
        Vector3 basePos = Player.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * radius,
            2.5f + (float)GD.RandRange(0.0, 1.5),
            Mathf.Sin(angle) * radius);
        var wyvern = main.SpawnManager.SpawnBetsyWyvern(this, basePos);
        if (wyvern == null) return;
        _betsyWyverns.Add(wyvern);
        BetsyWyvernsSpawned++;
        PlayDd2BossSound("dd2_betsy_summon");
        Dd2BossAttackSoundCount++;
    }

    private Vector3 Ai110BreathOrigin3D()
    {
        float ox = 102f * _ai110State.SpriteDirection;
        float oy = 30f;
        Ai110Rotate(ref ox, ref oy, _ai110State.Rotation);
        return Ai110PixelToWorld(_ai110State.CenterXPx + ox,
            _ai110State.CenterYScreenPx + oy);
    }

    private Vector3 Ai110BreathDirection3D()
    {
        float ox = 102f * _ai110State.SpriteDirection;
        float oy = 30f;
        Ai110Rotate(ref ox, ref oy, _ai110State.Rotation);
        float len = MathF.Sqrt(ox * ox + oy * oy);
        if (len <= 0.000001f)
            return _ai110State.SpriteDirection >= 0
                ? Vector3.Right : Vector3.Left;
        return new Vector3(ox / len, -oy / len, 0f);
    }

    private void UpdateBetsyPresentation(float dt)
    {
        _betsyAnimClock += dt;
        UpdateBetsyWings();
        if (MainSprite == null) return;
        int state = (int)_ai110State.Ai0;
        int tick = (int)_ai110State.Ai1;
        int frame;
        switch (state)
        {
            case 3:
                frame = BetsyBreathFrame(tick, 40, 25, 120);
                break;
            case 4:
                if (tick < 5) frame = 5;
                else if (tick < 54) frame = 6;
                else if (tick < 57) frame = 7;
                else if (tick < 60) frame = 8;
                else if (tick < 123) frame = 9 + (tick / 3) % 2;
                else if (tick < 128) frame = 8;
                else if (tick < 133) frame = 7;
                else frame = 0;
                break;
            case 5:
                frame = 3;
                break;
            case 6:
                {
                    int phaseTick = Mathf.Max(0, tick / 8);
                    if (tick < 20)
                    {
                        int cycle = (int)(_betsyAnimClock * 8f) % 4;
                        frame = 1 + cycle;
                    }
                    else
                    {
                        int[] seq = [1, 2, 3, 4, 3, 4, 3, 2, 1, 2, 3, 4];
                        frame = seq[Mathf.Clamp(phaseTick, 0, seq.Length - 1)];
                    }
                    break;
                }
            default:
                frame = (int)(_betsyAnimClock * 9f) % 5;
                break;
        }
        if (frame != _betsyLastFrame)
        {
            _betsyLastFrame = frame;
            MainSprite.ShowFrame(frame);
        }
    }
}
