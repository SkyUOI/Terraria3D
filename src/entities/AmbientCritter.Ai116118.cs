using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_116_WaterStriders (NPC.cs 40290-40338) for WaterStrider 612 /
/// GoldWaterStrider 613 and AI_118_Seahorses (NPC.cs 39890-39936) for
/// Seahorse 626 / GoldSeahorse 627. Pure states use screen pixels (X right,
/// Y down). Water line and wet contexts are supplied by the runtime or tests.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai116WaterStrider = 612;
    public const int Ai116GoldWaterStrider = 613;
    public const int Ai118Seahorse = 626;
    public const int Ai118GoldSeahorse = 627;
    public const float Ai116GravityPxPerTickSq = 0.3f;
    public const float Ai116MaxFallPx = 10f;
    public const float Ai116WaterPushPx = 0.8f;
    public const float Ai116MinRiseSpeedPx = -4f;
    public const float Ai116WetPushPx = 0.3f;
    public const float Ai116DampX = 0.9f;
    public const float Ai116GroundDampX = 0.6f;
    public const int Ai116SkipNoneTimerMin = 120;
    public const int Ai116SkipNoneTimerMaxExclusive = 241;
    public const int Ai116SkipDryTimerMin = 60;
    public const int Ai116SkipDryTimerMaxExclusive = 241;
    public const float Ai116HopSpeedPx = 5f;
    public const float Ai116DryHopY = -2f;
    public const float Ai116DryHopLockTicks = 60f;

    public const float Ai118SwimAccelPx = 0.06f;
    public const float Ai118SwimMaxSpeedPx = 3f;
    public const float Ai118SwimDamp = 0.95f;
    public const int Ai118SwimTimerMin = 450;
    public const int Ai118SwimTimerMaxExclusive = 600;
    public const float Ai118DryDampX = 0.95f;
    public const float Ai118DryRotSpin = 0.05f;
    public const float Ai118WetRotFactor = 0.1f;
    public const float Ai118NearSurfacePx = 20f;

    public struct Ai116State
    {
        public float PositionXPx;
        public float PositionYPx;
        public int Ai0;
        public float Ai1;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
    }

    public struct Ai116Context
    {
        public bool HasWaterLine;
        public float WaterLineYPx;
        public bool Wet;
    }

    public struct Ai118State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public float Rotation;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public bool NoGravity;
    }

    public struct Ai118Context
    {
        public bool HasWaterLine;
        public float WaterLineYPx;
        public bool Wet;
    }

    public static bool IsAi116NpcId(int npcId) =>
        npcId is Ai116WaterStrider or Ai116GoldWaterStrider;

    public static bool IsAi116Type(string typeId) => typeId is
        "WaterStrider" or "GoldWaterStrider";

    public static int Ai116NpcId(string typeId) => typeId switch
    {
        "WaterStrider" => Ai116WaterStrider,
        "GoldWaterStrider" => Ai116GoldWaterStrider,
        _ => 0,
    };

    public static bool IsAi118NpcId(int npcId) =>
        npcId is Ai118Seahorse or Ai118GoldSeahorse;

    public static bool IsAi118Type(string typeId) =>
        typeId is "Seahorse" or "GoldSeahorse";

    public static int Ai118NpcId(string typeId) => typeId switch
    {
        "Seahorse" => Ai118Seahorse,
        "GoldSeahorse" => Ai118GoldSeahorse,
        _ => 0,
    };

    public static Ai116State InitialAi116State(float centerXPx,
        float centerYPx) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai0 = 0,
            Ai1 = 0f,
            Direction = 1,
        };

    public static Ai118State InitialAi118State(float centerXPx,
        float centerYPx) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai0 = 0f,
            Ai1 = 0f,
            Rotation = 0f,
            Direction = 1,
        };

    public static Ai116State StepAi116State(Ai116State state,
        in Ai116Context ctx, Func<int, int, int> nextInt,
        Func<float> nextFloatDirection)
    {
        bool flag = false;
        if (ctx.HasWaterLine)
        {
            float num = state.PositionYPx + 5f - 1f;
            if (state.PositionYPx > ctx.WaterLineYPx)
            {
                state.VelocityYPx -= Ai116WaterPushPx;
                if (state.VelocityYPx < Ai116MinRiseSpeedPx)
                    state.VelocityYPx = Ai116MinRiseSpeedPx;
                if (num + state.VelocityYPx < ctx.WaterLineYPx)
                    state.VelocityYPx = ctx.WaterLineYPx - num;
            }
            else
            {
                state.VelocityYPx = MathF.Min(state.VelocityYPx,
                    ctx.WaterLineYPx - num);
                flag = true;
            }
        }
        else if (ctx.Wet)
        {
            state.VelocityYPx -= Ai116WetPushPx;
        }

        if (state.Ai0 != 0)
            return state;

        state.Ai1 += 1f;
        state.VelocityXPx *= Ai116DampX;
        if (state.VelocityYPx == 0f)
            state.VelocityXPx *= Ai116GroundDampX;

        bool flag2 = ctx.Wet || flag;
        bool flag3 = flag2 || state.VelocityYPx == 0f;
        int num2 = nextInt(Ai116SkipNoneTimerMin,
            Ai116SkipNoneTimerMaxExclusive);
        if (!flag2)
            num2 = nextInt(Ai116SkipDryTimerMin,
                Ai116SkipDryTimerMaxExclusive);
        if (!flag3 || state.Ai1 < num2)
            return state;

        state.Ai1 = 0f;
        state.VelocityXPx = nextFloatDirection() * Ai116HopSpeedPx;
        if (!flag2)
        {
            if (state.VelocityYPx == 0f)
                state.VelocityYPx = Ai116DryHopY;
            state.Ai1 = Ai116DryHopLockTicks;
        }
        return state;
    }

    public static Ai118State StepAi118State(Ai118State state,
        in Ai118Context ctx, Func<int, int, int> nextInt,
        Func<float> nextFloat)
    {
        state.NoGravity = ctx.Wet;
        float topY = state.PositionYPx - 10f;
        bool flag = ctx.HasWaterLine &&
            topY - ctx.WaterLineYPx < Ai118NearSurfacePx;
        if (!ctx.Wet)
        {
            if (state.VelocityYPx == 0f)
                state.VelocityXPx *= Ai118DryDampX;
            state.Rotation += (state.VelocityXPx + state.VelocityYPx) *
                0.5f * Ai118DryRotSpin;
        }
        else
        {
            state.Ai1 -= 1f;
            if (state.Ai1 <= 0f)
            {
                state.VelocityXPx += MathF.Cos(state.Ai0) * Ai118SwimAccelPx;
                state.VelocityYPx += MathF.Sin(state.Ai0) * Ai118SwimAccelPx;
                float len = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
                    state.VelocityYPx * state.VelocityYPx);
                if (len > Ai118SwimMaxSpeedPx || len < -Ai118SwimMaxSpeedPx)
                {
                    state.VelocityXPx = MathF.Min(Ai118SwimMaxSpeedPx,
                        MathF.Max(-Ai118SwimMaxSpeedPx, state.VelocityXPx));
                    state.Ai1 = nextInt(Ai118SwimTimerMin,
                        Ai118SwimTimerMaxExclusive);
                    state.Ai0 = nextFloat() * (MathF.PI * 2f);
                    if (flag && state.Ai0 > MathF.PI)
                        state.Ai0 -= MathF.PI;
                }
                else
                {
                    state.VelocityXPx *= Ai118SwimDamp;
                    state.VelocityYPx *= Ai118SwimDamp;
                }
            }
            else
            {
                state.VelocityXPx *= Ai118SwimDamp;
                state.VelocityYPx *= Ai118SwimDamp;
            }
            state.Rotation = state.VelocityXPx * Ai118WetRotFactor;
        }

        bool flag2 = state.CollideY && ctx.Wet &&
            (!flag || state.VelocityYPx < 0f);
        if (state.CollideX || flag2)
        {
            float vx = MathF.Cos(state.Ai0);
            float vy = MathF.Sin(state.Ai0);
            if (state.CollideX)
                vx *= -1f;
            if (flag2)
                vy *= -1f;
            state.Ai0 = MathF.Atan2(vy, vx);
            float len = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
                state.VelocityYPx * state.VelocityYPx);
            state.VelocityXPx = MathF.Cos(state.Ai0) * len;
            state.VelocityYPx = MathF.Sin(state.Ai0) * len;
        }
        return state;
    }

    private bool _isAi116;
    private Ai116State _ai116;
    private float _ai116Accumulator;
    private float _ai116Z;
    private bool _ai116Initialized;

    private bool _isAi118;
    private Ai118State _ai118;
    private float _ai118Accumulator;
    private float _ai118Z;
    private bool _ai118Initialized;

    public bool IsAi116ForTest => _isAi116;
    public int Ai116Ai0 => _ai116.Ai0;
    public float Ai116Ai1 => _ai116.Ai1;
    public float Ai116VelocityXPx => _ai116.VelocityXPx;
    public float Ai116VelocityYPx => _ai116.VelocityYPx;
    public int Ai116TicksProcessed { get; private set; }
    public bool IsAi118ForTest => _isAi118;
    public float Ai118Angle => _ai118.Ai0;
    public float Ai118Timer => _ai118.Ai1;
    public float Ai118VelocityXPx => _ai118.VelocityXPx;
    public float Ai118VelocityYPx => _ai118.VelocityYPx;
    public float Ai118Rotation => _ai118.Rotation;
    public bool Ai118NoGravity => _ai118.NoGravity;
    public int Ai118TicksProcessed { get; private set; }

    public void SetAi116StateForTest(int ai0, float ai1, float vx, float vy,
        bool collideX, bool collideY)
    {
        _ai116.Ai0 = ai0;
        _ai116.Ai1 = ai1;
        _ai116.VelocityXPx = vx;
        _ai116.VelocityYPx = vy;
        _ai116.CollideX = collideX;
        _ai116.CollideY = collideY;
    }

    public void AdvanceAi116ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi116RuntimeTick();
    }

    public void SetAi118StateForTest(float ai0, float ai1, float vx,
        float vy, bool collideX, bool collideY, float rotation)
    {
        _ai118.Ai0 = ai0;
        _ai118.Ai1 = ai1;
        _ai118.VelocityXPx = vx;
        _ai118.VelocityYPx = vy;
        _ai118.CollideX = collideX;
        _ai118.CollideY = collideY;
        _ai118.Rotation = rotation;
    }

    public void AdvanceAi118ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi118RuntimeTick();
    }

    private void InitializeAi116Runtime()
    {
        _isAi116 = true;
        float px = Ai024Pixel;
        _ai116 = InitialAi116State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai116Z = GlobalPosition.Z;
        _ai116Initialized = true;
    }

    private void InitializeAi118Runtime()
    {
        _isAi118 = true;
        float px = Ai024Pixel;
        _ai118 = InitialAi118State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai118Z = GlobalPosition.Z;
        _ai118Initialized = true;
    }

    private void StepAi116RuntimeTick()
    {
        if (IsDead) return;
        float px = Ai024Pixel;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        _ai116.PositionXPx = GlobalPosition.X / px;
        _ai116.PositionYPx = -GlobalPosition.Y / px;
        bool hasLine = QueryAi116118WaterLine(main, GlobalPosition, 10f,
            out float lineY);
        var ctx = new Ai116Context
        {
            HasWaterLine = hasLine,
            WaterLineYPx = lineY,
            Wet = IsWet(),
        };
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        float NextDir() => GD.Randf() * 2f - 1f;
        _ai116 = StepAi116State(_ai116, ctx, NextInt, NextDir);
        Ai116TicksProcessed++;
        _ai116.VelocityYPx = MathF.Min(Ai116MaxFallPx,
            _ai116.VelocityYPx + Ai116GravityPxPerTickSq);
        Vector3 pos = new(_ai116.PositionXPx * px,
            -_ai116.PositionYPx * px, _ai116Z);
        bool hitX = false, hitY = false;
        pos = ApplyAquaticAabb(main, pos, ref _ai116.VelocityXPx,
            ref _ai116.VelocityYPx, ref hitX, ref hitY, 10f, 10f, _ai116Z);
        _ai116.CollideX = hitX;
        _ai116.CollideY = hitY;
        _ai116.PositionXPx = pos.X / px;
        _ai116.PositionYPx = -pos.Y / px;
        GlobalPosition = pos;
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai116.VelocityXPx) > 0.01f)
        {
            _ai116.Direction = _ai116.VelocityXPx > 0f ? 1 : -1;
            _heading = new Vector3(_ai116.Direction, 0f, 0f);
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            Update3dAnimation(1f / 60f);
    }

    private void AdvanceAi116Runtime(float delta)
    {
        if (!_ai116Initialized) return;
        _ai116Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai116Accumulator);
        _ai116Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi116RuntimeTick();
    }

    private void StepAi118RuntimeTick()
    {
        if (IsDead) return;
        float px = Ai024Pixel;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        _ai118.PositionXPx = GlobalPosition.X / px;
        _ai118.PositionYPx = -GlobalPosition.Y / px;
        bool hasLine = QueryAi116118WaterLine(main, GlobalPosition, 20f,
            out float lineY);
        var ctx = new Ai118Context
        {
            HasWaterLine = hasLine,
            WaterLineYPx = lineY,
            Wet = IsWet(),
        };
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        float NextFloat() => GD.Randf();
        _ai118 = StepAi118State(_ai118, ctx, NextInt, NextFloat);
        Ai118TicksProcessed++;
        if (!_ai118.NoGravity)
        {
            _ai118.VelocityYPx = MathF.Min(Ai116MaxFallPx,
                _ai118.VelocityYPx + Ai118GravityPxPerTickSq);
        }
        Vector3 pos = new(_ai118.PositionXPx * px,
            -_ai118.PositionYPx * px, _ai118Z);
        bool hitX = false, hitY = false;
        pos = ApplyAquaticAabb(main, pos, ref _ai118.VelocityXPx,
            ref _ai118.VelocityYPx, ref hitX, ref hitY, 16f, 20f, _ai118Z);
        _ai118.CollideX = hitX;
        _ai118.CollideY = hitY;
        _ai118.PositionXPx = pos.X / px;
        _ai118.PositionYPx = -pos.Y / px;
        GlobalPosition = pos;
        Velocity = Vector3.Zero;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            float yaw = _ai118.VelocityXPx > 0.01f ? Mathf.Pi / 2f :
                _ai118.VelocityXPx < -0.01f ? -Mathf.Pi / 2f : 0f;
            _model3d.Rotation = new Vector3(0f, yaw, _ai118.Rotation);
        }
    }

    private void AdvanceAi118Runtime(float delta)
    {
        if (!_ai118Initialized) return;
        _ai118Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai118Accumulator);
        _ai118Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi118RuntimeTick();
    }

    private const float Ai118GravityPxPerTickSq = 0.3f;

    private static Vector3 ApplyAquaticAabb(Main? main, Vector3 pos,
        ref float vx, ref float vy, ref bool hitX, ref bool hitY,
        float widthPx, float heightPx, float z)
    {
        float px = Ai024Pixel;
        Vector3 p = pos;
        float stepX = vx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai116118BoxHitsSolid(main, p + new Vector3(stepX, 0f, 0f),
                widthPx, heightPx))
        {
            hitX = true;
            vx = 0f;
        }
        else
        {
            p.X += stepX;
        }
        float stepY = -vy * px;
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai116118BoxHitsSolid(main, p + new Vector3(0f, stepY, 0f),
                widthPx, heightPx))
        {
            hitY = true;
            vy = 0f;
        }
        else
        {
            p.Y += stepY;
        }
        p.Z = z;
        return p;
    }

    private static bool Ai116118BoxHitsSolid(Main? main, Vector3 worldCenter,
        float widthPx, float heightPx)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldCenter);
        float halfW = widthPx * 0.5f / 16f;
        float halfH = heightPx * 0.5f / 16f;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - halfW + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + halfW - 0.0001f);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (Blocks.IsSolidModel(model)) return true;
                }
        return false;
    }

    private static bool QueryAi116118WaterLine(Main? main, Vector3 center,
        float heightPx, out float lineScreenYPx)
    {
        lineScreenYPx = 0f;
        var fluids = main?.FluidSystem;
        if (fluids == null) return false;
        float px = Ai024Pixel;
        float maxDownPx = heightPx * 0.5f + 32f;
        float foundWorldY = 0f;
        bool found = false;
        for (float d = 0f; d <= maxDownPx; d += 1f)
        {
            Vector3 p = center + Vector3.Down * (d * px);
            if (fluids.GetFluidAt(p) != FluidType.None)
            {
                foundWorldY = p.Y;
                found = true;
                break;
            }
        }
        if (!found) return false;
        float step = px;
        for (int i = 0; i < 256; i++)
        {
            if (fluids.GetFluidAt(new Vector3(center.X,
                    foundWorldY + step, center.Z)) == FluidType.None)
                break;
            foundWorldY += step;
        }
        lineScreenYPx = -(foundWorldY + step * 0.5f) / px;
        return true;
    }
}
