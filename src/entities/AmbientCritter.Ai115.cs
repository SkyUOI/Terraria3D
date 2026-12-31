using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_115_LadyBugs (NPC.cs 40340-40452) for LadyBug 604,
/// GoldLadyBug 605 and Stinkbug 669. noGravity 10x10 critters using screen
/// pixel coordinates (X right, Y down) mapped to world X and -world Y.
/// ai[1] is a .7...9 scale, ai[0] is the steering angle, ai[2] alternates
/// mode 0 (wind-drifted flight steering, solid/liquid vertical scans and
/// wall bounce) and mode 1 (slow ground/liquid-seeking movement).
/// localAI[0] is the 60..180 tick timer. Pure state consumes RNG through
/// explicit delegates matching vanilla Main.rand order.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai115LadyBug = 604;
    public const int Ai115GoldLadyBug = 605;
    public const int Ai115Stinkbug = 669;
    public const float Ai115ScaleBase = 0.7f;
    public const float Ai115ScaleSpan = 0.2f;
    public const int Ai115TimerMin = 60;
    public const int Ai115TimerMaxExclusive = 181;
    public const float Ai115FarDistancePx = 700f;
    public const float Ai115WindScale = 0.8f;
    public const float Ai115FlightLerp = 0.0125f;
    public const float Ai115GroundLerp = 0.05f;
    public const float Ai115FallLerp = 0.005f;
    public const float Ai115GroundYStep = 0.2f;
    public const float Ai115FallTargetPx = 2f;

    public struct Ai115State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public int Ai2;
        public int LocalAi0;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
    }

    public struct Ai115Context
    {
        public bool TargetValid;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetDistancePx;
        public float WindSpeedTarget;
        public int DownBlocked4SolidLiquid;
        public bool DownBlocked30SolidLiquid;
        public bool AheadLiquid4;
    }

    public static bool IsAi115NpcId(int npcId) =>
        npcId is Ai115LadyBug or Ai115GoldLadyBug or Ai115Stinkbug;

    public static bool IsAi115Type(string typeId) => Ai115NpcId(typeId) != 0;

    public static int Ai115NpcId(string typeId) => typeId switch
    {
        "LadyBug" => Ai115LadyBug,
        "GoldLadyBug" => Ai115GoldLadyBug,
        "Stinkbug" => Ai115Stinkbug,
        _ => 0,
    };

    public static Ai115State InitialAi115State(float centerXPx = 0f,
        float centerYPx = 0f) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Direction = 1,
        };

    private static float Ai115AngleToTarget(in Ai115State state,
        in Ai115Context ctx) =>
        MathF.Atan2(ctx.TargetCenterYPx - state.PositionYPx,
            ctx.TargetCenterXPx - state.PositionXPx);

    public static Ai115State StepAi115State(Ai115State state,
        in Ai115Context ctx, Func<int, int, int> nextInt,
        Func<float> nextFloat, Func<float> nextFloatDirection)
    {
        // Scale roll first (single-player local block top).
        if (state.Ai1 == 0f)
            state.Ai1 = nextFloat() * Ai115ScaleSpan + Ai115ScaleBase;

        state.LocalAi0 -= 1;
        if (state.LocalAi0 <= 0)
        {
            state.LocalAi0 = nextInt(Ai115TimerMin, Ai115TimerMaxExclusive);
            if (nextInt(0, 5) == 0)
            {
                if (state.Ai2 == 0)
                {
                    state.Ai2 = 1;
                    state.Ai0 = 0f;
                }
                else if (state.Ai2 == 1)
                {
                    if (ctx.TargetValid)
                    {
                        state.Direction = ctx.TargetCenterXPx <
                            state.PositionXPx ? -1 : 1;
                    }
                    state.Ai2 = 0;
                    state.Ai0 = nextFloat() * (MathF.PI * 2f);
                    if (ctx.TargetDistancePx > Ai115FarDistancePx)
                    {
                        state.Ai0 = Ai115AngleToTarget(state, ctx) +
                            nextFloatDirection() * 0.3f;
                    }
                }
            }
            // Unconditional TargetClosest + random steering angle after the
            // optional mode toggle; overwrites the inner angle if both run.
            if (ctx.TargetValid)
            {
                state.Direction = ctx.TargetCenterXPx <
                    state.PositionXPx ? -1 : 1;
            }
            state.Ai0 = nextFloat() * (MathF.PI * 2f);
            if (ctx.TargetDistancePx > Ai115FarDistancePx)
            {
                state.Ai0 = Ai115AngleToTarget(state, ctx) +
                    nextFloatDirection() * 0.3f;
            }
        }

        // scale = ai[1] is represented by state.Ai1.
        if (state.Ai2 == 0)
        {
            float valueX = MathF.Cos(state.Ai0) +
                ctx.WindSpeedTarget * Ai115WindScale;
            float valueY = MathF.Sin(state.Ai0);
            state.VelocityXPx += (valueX - state.VelocityXPx) *
                Ai115FlightLerp;
            state.VelocityYPx += (valueY - state.VelocityYPx) *
                Ai115FlightLerp;
            if (state.VelocityYPx > 0f)
            {
                int hits = Math.Clamp(ctx.DownBlocked4SolidLiquid, 0, 4);
                for (int i = 0; i < hits; i++)
                {
                    state.Ai0 = -state.Ai0;
                    if (state.VelocityYPx > 0f)
                        state.VelocityYPx *= 0.9f;
                }
            }
            if (state.VelocityYPx < 0f)
            {
                if (!ctx.DownBlocked30SolidLiquid)
                {
                    state.Ai0 = -state.Ai0;
                    if (state.VelocityYPx < 0f)
                        state.VelocityYPx *= 0.9f;
                }
            }
            if (state.CollideX)
            {
                state.Ai0 = -state.Ai0 + MathF.PI;
                state.VelocityXPx *= -0.2f;
            }
        }
        else
        {
            if (state.VelocityYPx > 0f && ctx.AheadLiquid4)
            {
                if (ctx.TargetValid)
                {
                    state.Direction = ctx.TargetCenterXPx <
                        state.PositionXPx ? -1 : 1;
                }
                state.VelocityYPx = -1f;
                state.Ai2 = 0;
                state.Ai0 = nextFloat() * (MathF.PI / 4f) - MathF.PI / 2f;
                if (ctx.TargetDistancePx > Ai115FarDistancePx)
                {
                    state.Ai0 = Ai115AngleToTarget(state, ctx) +
                        nextFloatDirection() * 0.3f;
                }
                state.CollideX = false;
                state.CollideY = false;
                return state;
            }
            if (state.VelocityYPx != 0f)
            {
                state.VelocityXPx *= 0.98f;
                state.VelocityYPx += (Ai115FallTargetPx - state.VelocityYPx) *
                    Ai115FallLerp;
            }
            else
            {
                state.VelocityXPx += ((float)state.Direction -
                    state.VelocityXPx) * Ai115GroundLerp;
                state.VelocityYPx += (0f - state.VelocityYPx) *
                    Ai115GroundLerp;
                state.VelocityYPx += Ai115GroundYStep;
                if (state.CollideX)
                {
                    state.Direction *= -1;
                    state.VelocityXPx *= -0.2f;
                }
            }
        }

        state.Direction = state.VelocityXPx > 0f ? 1 : -1;
        state.CollideX = false;
        state.CollideY = false;
        return state;
    }

    private bool _isAi115;
    private Ai115State _ai115;
    private float _ai115Accumulator;
    private float _ai115Z;
    private bool _ai115Initialized;

    public bool IsAi115ForTest => _isAi115;
    public float Ai115Angle => _ai115.Ai0;
    public float Ai115Scale => _ai115.Ai1;
    public int Ai115Mode => _ai115.Ai2;
    public int Ai115LocalAi0 => _ai115.LocalAi0;
    public int Ai115Direction => _ai115.Direction;
    public float Ai115VelocityXPx => _ai115.VelocityXPx;
    public float Ai115VelocityYPx => _ai115.VelocityYPx;
    public int Ai115TicksProcessed { get; private set; }
    public int Ai115ModeOneTicks { get; private set; }

    public void SetAi115StateForTest(int localAi0, int mode, float angle,
        float scale, int direction, float vx, float vy, bool collideX)
    {
        _ai115.LocalAi0 = localAi0;
        _ai115.Ai2 = mode;
        _ai115.Ai0 = angle;
        _ai115.Ai1 = scale;
        _ai115.Direction = direction;
        _ai115.VelocityXPx = vx;
        _ai115.VelocityYPx = vy;
        _ai115.CollideX = collideX;
        _ai115.CollideY = false;
    }

    public void AdvanceAi115ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi115RuntimeTick();
    }

    private void InitializeAi115Runtime()
    {
        _isAi115 = true;
        float px = Ai024Pixel;
        _ai115 = InitialAi115State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai115Z = GlobalPosition.Z;
        _ai115Initialized = true;
    }

    private void StepAi115RuntimeTick()
    {
        if (IsDead) return;
        float px = Ai024Pixel;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var target = Player;
        if (target == null)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0)
                target = players[0] as Player;
        }
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        _ai115.PositionXPx = GlobalPosition.X / px;
        _ai115.PositionYPx = -GlobalPosition.Y / px;
        float targetX = targetValid ? target!.GlobalPosition.X / px : 0f;
        float targetY = targetValid ? -target!.GlobalPosition.Y / px : 0f;
        float dx = targetX - _ai115.PositionXPx;
        float dy = targetY - _ai115.PositionYPx;
        var ctx = new Ai115Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetX,
            TargetCenterYPx = targetY,
            TargetDistancePx = MathF.Sqrt(dx * dx + dy * dy),
            WindSpeedTarget = main?.WorldEvents?.WindSpeedTarget ?? 0f,
            DownBlocked4SolidLiquid = 0,
            DownBlocked30SolidLiquid = false,
            AheadLiquid4 = false,
        };
        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            if (_ai115.Ai2 == 0)
            {
                if (_ai115.VelocityYPx > 0f)
                {
                    QueryAi115Column(main, local, 0, 4, true, true,
                        out int blocked4, out _);
                    ctx.DownBlocked4SolidLiquid = blocked4;
                }
                if (_ai115.VelocityYPx < 0f)
                {
                    QueryAi115Column(main, local, 0, 30, true, true,
                        out _, out bool blocked30);
                    ctx.DownBlocked30SolidLiquid = blocked30;
                }
            }
            else if (_ai115.VelocityYPx > 0f)
            {
                QueryAi115Column(main, local, _ai115.Direction, 4,
                    false, true, out _, out bool liquid);
                ctx.AheadLiquid4 = liquid;
            }
        }
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        float NextFloat() => GD.Randf();
        float NextFloatDirection() => GD.Randf() * 2f - 1f;
        _ai115 = StepAi115State(_ai115, ctx, NextInt, NextFloat,
            NextFloatDirection);
        Ai115TicksProcessed++;
        if (_ai115.Ai2 == 1) Ai115ModeOneTicks++;
        ResolveAi115Movement(main);
        _ai115.PositionXPx = GlobalPosition.X / px;
        _ai115.PositionYPx = -GlobalPosition.Y / px;
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai115.VelocityXPx) > 0.01f)
            _heading = new Vector3(Mathf.Sign(_ai115.VelocityXPx), 0f, 0f);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _bobPhase += (1f / 60f) * 2.4f;
            Update3dAnimation(1f / 60f);
            _model3d.Scale *= _ai115.Ai1 > 0f ? _ai115.Ai1 : 1f;
        }
    }

    private void AdvanceAi115Runtime(float delta)
    {
        if (!_ai115Initialized) return;
        _ai115Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai115Accumulator);
        _ai115Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi115RuntimeTick();
    }

    private static void QueryAi115Column(Main main, Vector3 localCenter,
        int xOffset, int rows, bool solidCounts, bool liquidCounts,
        out int matches, out bool any)
    {
        matches = 0;
        any = false;
        var terrain = main.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        int tileX = Mathf.FloorToInt(localCenter.X) + xOffset;
        int tileY = Mathf.FloorToInt(localCenter.Y);
        int tileZ = Mathf.FloorToInt(localCenter.Z);
        var fluids = main.FluidSystem;
        for (int i = 0; i < rows; i++)
        {
            int y = tileY - i;
            bool match = false;
            if (solidCounts)
            {
                int model = (int)tool.GetVoxel(new Vector3I(tileX, y, tileZ));
                if (Blocks.IsSolidModel(model)) match = true;
            }
            if (!match && liquidCounts && fluids != null)
            {
                Vector3 world = new(
                    (tileX + 0.5f) * Constants.BlockSize,
                    (y + 0.5f) * Constants.BlockSize,
                    (tileZ + 0.5f) * Constants.BlockSize);
                if (fluids.GetFluidAt(world) != FluidType.None)
                    match = true;
            }
            if (match)
            {
                matches++;
                any = true;
            }
        }
    }

    private void ResolveAi115Movement(Main? main)
    {
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai115.VelocityXPx * px;
        float stepY = -_ai115.VelocityYPx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai115BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f)))
        {
            hitX = true;
            _ai115.VelocityXPx = 0f;
        }
        else
        {
            pos.X += stepX;
        }
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai115BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f)))
        {
            hitY = true;
            _ai115.VelocityYPx = 0f;
        }
        else
        {
            pos.Y += stepY;
        }
        pos.Z = _ai115Z;
        GlobalPosition = pos;
        _ai115.CollideX = hitX;
        _ai115.CollideY = hitY;
    }

    private static bool Ai115BoxHitsSolid(Main? main, Vector3 worldCenter)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldCenter);
        const float half = 5f / 16f;
        int minX = Mathf.FloorToInt(local.X - half + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + half - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - half + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + half - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - half + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + half - 0.0001f);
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
}
