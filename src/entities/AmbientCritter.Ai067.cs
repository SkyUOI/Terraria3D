using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_067 (NPC.cs 28969-29195) for Snail 359, GlowingSnail 360 and
/// MagmaSnail 655. Pure state uses screen pixels (X right, Y down) and center
/// position; top-left derived formulas match vanilla NPC.width/height offsets.
/// Normal movement (ai[2]==0) glues the snail to floors/walls with speed .3
/// (359) or .6 (360/655), rotating toward cardinal targets 0/1.57/3.14/4.71
/// with .1 smoothing and toggling direction/directionY from collideX/Y probes.
/// ai[2]>0 enters gravity-affected falling/climbing mode (ai2=2 from the
/// 1/7200 random or 6 collision-free ticks), can decrement on grounded
/// non-slope support, and exits to climbing via collideX+grounded.
/// GlowingSnail emits (0.1,0.2,0.7) and MagmaSnail (0.6,0.3,0.1).
/// Snail 359 rolls ai[3] .80..1.10 and resizes width/height floor(12*scale).
/// </summary>
public partial class AmbientCritter
{
    public const int Ai067Snail = 359;
    public const int Ai067GlowingSnail = 360;
    public const int Ai067MagmaSnail = 655;
    public const float Ai067SnailSpeedPx = 0.3f;
    public const float Ai067GlowSpeedPx = 0.6f;
    public const float Ai067ScaleMin = 0.80f;
    public const float Ai067ScaleSpan = 0.30f;
    public const float Ai067BaseSizePx = 12f;
    public const float Ai067GlowWidthPx = 14f;
    public const float Ai067GravityPxPerTickSq = 0.3f;
    public const float Ai067MaxFallPx = 10f;
    public const float Ai067RotationStep = 0.1f;
    public const float Ai067RotationWrap = 6.28f;
    public const float Ai067RotationPi = 3.14f;
    public const float Ai067RotationHalfPi = 1.57f;
    public const float Ai067RotationThreeHalfPi = 4.71f;
    public const float Ai067GlowingLightR = 0.1f;
    public const float Ai067GlowingLightG = 0.2f;
    public const float Ai067GlowingLightB = 0.7f;
    public const float Ai067MagmaLightR = 0.6f;
    public const float Ai067MagmaLightG = 0.3f;
    public const float Ai067MagmaLightB = 0.1f;
    public const int Ai067RandomFallChance = 7200;
    public const int Ai067AirborneTicksToFall = 5;
    public const float Ai067StuckTicksLimit = 10f;

    public struct Ai067State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float BodyWidthPx;
        public float BodyHeightPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public int Direction;
        public int DirectionY;
        public int SpriteDirection;
        public float LocalAi1X;
        public float LocalAi2;
        public float LocalAi3;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public float Rotation;
        public bool NoGravity;
        public bool Shimmered;
        public bool LightComputed;
        public float LightR;
        public float LightG;
        public float LightB;
    }

    public struct Ai067Context
    {
        public bool TargetValid;
        public float TargetCenterXPx;
        public bool InShimmer;
        public bool FloorBehindSolid;
        public bool WallAheadBottomSlope;
    }

    public static bool IsAi067NpcId(int npcId) =>
        npcId is Ai067Snail or Ai067GlowingSnail or Ai067MagmaSnail;

    public static bool IsAi067Type(string typeId) => Ai067NpcId(typeId) != 0;

    public static int Ai067NpcId(string typeId) => typeId switch
    {
        "Snail" => Ai067Snail,
        "GlowingSnail" => Ai067GlowingSnail,
        "MagmaSnail" => Ai067MagmaSnail,
        _ => 0,
    };

    public static float Ai067SpeedPx(int npcId) =>
        npcId is Ai067GlowingSnail or Ai067MagmaSnail
            ? Ai067GlowSpeedPx
            : Ai067SnailSpeedPx;

    public static float Ai067DefaultWidthPx(int npcId) =>
        npcId == Ai067Snail ? Ai067BaseSizePx : Ai067GlowWidthPx;

    public static float Ai067DefaultHeightPx(int npcId) =>
        npcId == Ai067Snail ? Ai067BaseSizePx : Ai067GlowWidthPx;

    public static Ai067State InitialAi067State(int npcId, float centerXPx,
        float centerYPx)
    {
        float size = Ai067DefaultWidthPx(npcId);
        return new Ai067State
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            BodyWidthPx = size,
            BodyHeightPx = Ai067DefaultHeightPx(npcId),
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            Ai3 = 0f,
            Direction = 0,
            DirectionY = 1,
            SpriteDirection = 1,
            NoGravity = true,
        };
    }

    public static Ai067State StepAi067State(Ai067State state, int npcId,
        in Ai067Context ctx, Func<int, int, int> nextInt)
    {
        state.Shimmered = false;
        state.LightComputed = false;
        state.LightR = 0f;
        state.LightG = 0f;
        state.LightB = 0f;
        if (ctx.InShimmer)
        {
            state.Shimmered = true;
            return state;
        }

        // Type 359 resizes from ai[3] before the scale roll check.
        if (npcId == Ai067Snail && state.Ai3 != 0f)
        {
            int newSize = (int)(Ai067BaseSizePx * state.Ai3);
            if (newSize != (int)state.BodyWidthPx)
            {
                float oldWidth = state.BodyWidthPx;
                float topLeftX = state.PositionXPx - oldWidth * 0.5f;
                topLeftX = topLeftX + oldWidth * 0.5f - newSize - 2f;
                state.BodyWidthPx = newSize;
                state.PositionXPx = topLeftX + newSize * 0.5f;
            }
            if (newSize != (int)state.BodyHeightPx)
            {
                float oldHeight = state.BodyHeightPx;
                float topLeftY = state.PositionYPx - oldHeight * 0.5f;
                topLeftY = topLeftY + oldHeight - newSize;
                state.BodyHeightPx = newSize;
                state.PositionYPx = topLeftY + newSize * 0.5f;
            }
        }
        if (npcId == Ai067Snail && state.Ai3 == 0f)
            state.Ai3 = nextInt(80, 111) * 0.01f;

        if (npcId == Ai067GlowingSnail)
        {
            state.LightComputed = true;
            state.LightR = Ai067GlowingLightR;
            state.LightG = Ai067GlowingLightG;
            state.LightB = Ai067GlowingLightB;
        }
        else if (npcId == Ai067MagmaSnail)
        {
            state.LightComputed = true;
            state.LightR = Ai067MagmaLightR;
            state.LightG = Ai067MagmaLightG;
            state.LightB = Ai067MagmaLightB;
        }

        float speed = Ai067SpeedPx(npcId);
        if (state.Ai0 == 0f)
        {
            if (ctx.TargetValid)
            {
                state.Direction = ctx.TargetCenterXPx < state.PositionXPx
                    ? -1 : 1;
            }
            state.DirectionY = 1;
            state.Ai0 = 1f;
            if (state.Direction > 0)
                state.SpriteDirection = 1;
        }

        bool flag71 = false;
        if (state.Ai2 == 0f && nextInt(0, Ai067RandomFallChance) == 0)
            state.Ai2 = 2f;
        if (!state.CollideX && !state.CollideY)
        {
            state.LocalAi3 += 1f;
            if (state.LocalAi3 > Ai067AirborneTicksToFall)
                state.Ai2 = 2f;
        }
        else
        {
            state.LocalAi3 = 0f;
        }

        if (state.Ai2 > 0f)
        {
            state.Ai1 = 0f;
            state.Ai0 = 1f;
            state.DirectionY = 1;
            if (state.VelocityYPx > speed)
                state.Rotation += state.Direction * 0.1f;
            else
                state.Rotation = 0f;
            state.SpriteDirection = state.Direction;
            state.VelocityXPx = speed * state.Direction;
            state.NoGravity = false;
            if (ctx.FloorBehindSolid && state.CollideY)
                state.Ai2 -= 1f;
            if (ctx.WallAheadBottomSlope)
                state.Direction *= -1;
            if (state.CollideX && state.VelocityYPx == 0f)
            {
                flag71 = true;
                state.Ai2 = 0f;
                state.DirectionY = -1;
                state.Ai1 = 1f;
            }
            if (state.VelocityYPx == 0f)
            {
                float topLeftX = state.PositionXPx - state.BodyWidthPx * 0.5f;
                if (state.LocalAi1X == topLeftX)
                {
                    state.LocalAi2 += 1f;
                    if (state.LocalAi2 > Ai067StuckTicksLimit)
                    {
                        state.Direction = 1;
                        state.VelocityXPx = speed * state.Direction;
                        state.LocalAi2 = 0f;
                    }
                }
                else
                {
                    state.LocalAi2 = 0f;
                    state.LocalAi1X = topLeftX;
                }
            }
            if (state.Ai2 != 0f)
                return state;
        }

        state.NoGravity = true;
        if (state.Ai1 == 0f)
        {
            if (state.CollideY)
                state.Ai0 = 2f;
            if (!state.CollideY && state.Ai0 == 2f)
            {
                state.Direction = -state.Direction;
                state.Ai1 = 1f;
                state.Ai0 = 1f;
            }
            if (state.CollideX)
            {
                state.DirectionY = -state.DirectionY;
                state.Ai1 = 1f;
            }
        }
        else
        {
            if (state.CollideX)
                state.Ai0 = 2f;
            if (!state.CollideX && state.Ai0 == 2f)
            {
                state.DirectionY = -state.DirectionY;
                state.Ai1 = 0f;
                state.Ai0 = 1f;
            }
            if (state.CollideY)
            {
                state.Direction = -state.Direction;
                state.Ai1 = 0f;
            }
        }

        if (!flag71)
        {
            float oldRotation = state.Rotation;
            float target = oldRotation;
            if (state.DirectionY < 0)
            {
                if (state.Direction < 0)
                {
                    if (state.CollideX)
                    {
                        target = Ai067RotationHalfPi;
                        state.SpriteDirection = -1;
                    }
                    else if (state.CollideY)
                    {
                        target = Ai067RotationPi;
                        state.SpriteDirection = 1;
                    }
                }
                else if (state.CollideY)
                {
                    target = Ai067RotationPi;
                    state.SpriteDirection = -1;
                }
                else if (state.CollideX)
                {
                    target = Ai067RotationThreeHalfPi;
                    state.SpriteDirection = 1;
                }
            }
            else if (state.Direction < 0)
            {
                if (state.CollideY)
                {
                    target = 0f;
                    state.SpriteDirection = -1;
                }
                else if (state.CollideX)
                {
                    target = Ai067RotationHalfPi;
                    state.SpriteDirection = 1;
                }
            }
            else if (state.CollideX)
            {
                target = Ai067RotationThreeHalfPi;
                state.SpriteDirection = -1;
            }
            else if (state.CollideY)
            {
                target = 0f;
                state.SpriteDirection = 1;
            }

            float rotation = oldRotation;
            if (rotation > Ai067RotationWrap)
                rotation -= Ai067RotationWrap;
            if (rotation < 0f)
                rotation += Ai067RotationWrap;
            float diff = MathF.Abs(rotation - target);
            if (rotation > target)
            {
                if (diff > Ai067RotationPi)
                {
                    rotation += Ai067RotationStep;
                }
                else
                {
                    rotation -= Ai067RotationStep;
                    if (rotation < target)
                        rotation = target;
                }
            }
            if (rotation < target)
            {
                if (diff > Ai067RotationPi)
                {
                    rotation -= Ai067RotationStep;
                }
                else
                {
                    rotation += Ai067RotationStep;
                    if (rotation > target)
                        rotation = target;
                }
            }
            state.Rotation = rotation;
        }

        state.VelocityXPx = speed * state.Direction;
        state.VelocityYPx = speed * state.DirectionY;
        return state;
    }

    private bool _isAi067;
    private Ai067State _ai067;
    private float _ai067Accumulator;
    private float _ai067Z;
    private bool _ai067Initialized;
    private OmniLight3D? _ai067Light;

    public bool IsAi067ForTest => _isAi067;
    public float Ai067Ai0 => _ai067.Ai0;
    public float Ai067Ai1 => _ai067.Ai1;
    public float Ai067Ai2 => _ai067.Ai2;
    public float Ai067Scale => _ai067.Ai3;
    public float Ai067BodyWidthPx => _ai067.BodyWidthPx;
    public float Ai067BodyHeightPx => _ai067.BodyHeightPx;
    public int Ai067Direction => _ai067.Direction;
    public int Ai067DirectionY => _ai067.DirectionY;
    public int Ai067SpriteDirection => _ai067.SpriteDirection;
    public float Ai067LocalAi1X => _ai067.LocalAi1X;
    public float Ai067LocalAi2 => _ai067.LocalAi2;
    public float Ai067LocalAi3 => _ai067.LocalAi3;
    public float Ai067VelocityXPx => _ai067.VelocityXPx;
    public float Ai067VelocityYPx => _ai067.VelocityYPx;
    public float Ai067Rotation => _ai067.Rotation;
    public bool Ai067NoGravity => _ai067.NoGravity;
    public bool Ai067Shimmered => _ai067.Shimmered;
    public bool Ai067LightEmitting => _ai067.LightComputed;
    public float Ai067LightR => _ai067.LightR;
    public float Ai067LightG => _ai067.LightG;
    public float Ai067LightB => _ai067.LightB;
    public int Ai067TicksProcessed { get; private set; }
    public bool Ai067LightNodeVisible =>
        _ai067Light != null && _ai067Light.Visible &&
        GodotObject.IsInstanceValid(_ai067Light);

    public void SetAi067StateForTest(float ai0, float ai1, float ai2,
        float ai3, int direction, int directionY, float vx, float vy,
        bool collideX, bool collideY, float rotation)
    {
        _ai067.Ai0 = ai0;
        _ai067.Ai1 = ai1;
        _ai067.Ai2 = ai2;
        _ai067.Ai3 = ai3;
        _ai067.Direction = direction;
        _ai067.DirectionY = directionY;
        _ai067.SpriteDirection = direction == 0 ? 1 : direction;
        _ai067.VelocityXPx = vx;
        _ai067.VelocityYPx = vy;
        _ai067.CollideX = collideX;
        _ai067.CollideY = collideY;
        _ai067.Rotation = rotation;
        _ai067.LocalAi1X = 0f;
        _ai067.LocalAi2 = 0f;
        _ai067.LocalAi3 = 0f;
        _ai067.NoGravity = true;
    }

    public void AdvanceAi067ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi067RuntimeTick();
    }

    private void InitializeAi067Runtime()
    {
        _isAi067 = true;
        float px = Ai024Pixel;
        _ai067 = InitialAi067State(Ai067NpcId(TypeId),
            GlobalPosition.X / px, -GlobalPosition.Y / px);
        _ai067Z = GlobalPosition.Z;
        _ai067Initialized = true;
    }

    private OmniLight3D EnsureAi067Light()
    {
        if (_ai067Light != null && GodotObject.IsInstanceValid(_ai067Light))
            return _ai067Light;
        _ai067Light = new OmniLight3D
        {
            Name = "Ai067Glow",
            Position = Vector3.Zero,
            LightColor = Colors.White,
            LightEnergy = 1f,
            OmniRange = 2.5f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_ai067Light);
        return _ai067Light;
    }

    private void StepAi067RuntimeTick()
    {
        if (IsDead) return;
        int npcId = Ai067NpcId(TypeId);
        if (npcId == 0) return;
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
        _ai067.PositionXPx = GlobalPosition.X / px;
        _ai067.PositionYPx = -GlobalPosition.Y / px;
        var ctx = new Ai067Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetValid ? target!.GlobalPosition.X / px : 0f,
            InShimmer = false,
            FloorBehindSolid = false,
            WallAheadBottomSlope = false,
        };
        if (main?.Terrain != null)
            ctx.FloorBehindSolid = QueryAi067FloorBehind(main, _ai067, _ai067Z);
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        _ai067 = StepAi067State(_ai067, npcId, ctx, NextInt);
        Ai067TicksProcessed++;
        if (_ai067.Shimmered)
        {
            Velocity = Vector3.Zero;
            return;
        }
        ApplyAi067Physics(main, px);
        GlobalPosition = new Vector3(_ai067.PositionXPx * px,
            -_ai067.PositionYPx * px, _ai067Z);
        Velocity = Vector3.Zero;
        var light = EnsureAi067Light();
        if (_ai067.LightComputed)
        {
            light.Visible = true;
            light.LightColor = new Color(_ai067.LightR, _ai067.LightG,
                _ai067.LightB);
        }
        else
        {
            light.Visible = false;
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            float scale = _ai067.Ai3 > 0f ? _ai067.Ai3 : 1f;
            _model3d.Scale = Vector3.One * scale;
            float yaw = _ai067.Direction >= 0
                ? Mathf.Pi / 2f : -Mathf.Pi / 2f;
            _model3d.Rotation = new Vector3(0f, yaw, _ai067.Rotation);
        }
    }

    private void AdvanceAi067Runtime(float delta)
    {
        if (!_ai067Initialized) return;
        _ai067Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai067Accumulator);
        _ai067Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi067RuntimeTick();
    }

    private void ApplyAi067Physics(Main? main, float px)
    {
        if (!_ai067.NoGravity)
        {
            _ai067.VelocityYPx = Mathf.Min(Ai067MaxFallPx,
                _ai067.VelocityYPx + Ai067GravityPxPerTickSq);
        }
        Vector3 pos = new(_ai067.PositionXPx * px,
            -_ai067.PositionYPx * px, _ai067Z);
        bool hitX = false;
        bool hitY = false;
        float stepX = _ai067.VelocityXPx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai067BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f),
                _ai067.BodyWidthPx, _ai067.BodyHeightPx))
        {
            hitX = true;
            _ai067.VelocityXPx = 0f;
        }
        else
        {
            pos.X += stepX;
        }
        float stepY = -_ai067.VelocityYPx * px;
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai067BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f),
                _ai067.BodyWidthPx, _ai067.BodyHeightPx))
        {
            hitY = true;
            _ai067.VelocityYPx = 0f;
        }
        else
        {
            pos.Y += stepY;
        }
        GlobalPosition = pos;
        _ai067.CollideX = hitX;
        _ai067.CollideY = hitY;
        _ai067.PositionXPx = pos.X / px;
        _ai067.PositionYPx = -pos.Y / px;
    }

    private static bool QueryAi067FloorBehind(Main main, Ai067State state,
        float z)
    {
        float px = Ai024Pixel;
        float screenX = state.PositionXPx -
            state.Direction * state.BodyWidthPx * 0.5f;
        float screenY = state.PositionYPx +
            state.BodyHeightPx * 0.5f + 8f;
        Vector3 probe = new(screenX * px, -screenY * px, z);
        Vector3 local = main.Terrain.ToLocal(probe);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I cell = new(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int model = (int)tool.GetVoxel(cell);
        return Blocks.IsSolidModel(model);
    }

    private static bool Ai067BoxHitsSolid(Main? main, Vector3 worldCenter,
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
}
