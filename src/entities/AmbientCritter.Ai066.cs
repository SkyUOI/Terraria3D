using System;
using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_066 (NPC.cs 28892-28968) for ground worms/critters:
/// Worm 357, TruffleWorm 374, GoldWorm 448, EnchantedNightcrawler 484,
/// Grubby 485, Sluggy 486, Buggy 487 and Maggot 606.
/// Pure state uses vanilla screen pixels (X right, Y down). Ground movement
/// only runs while velocity.Y == 0 (walking on the floor): ai[0]==1 moves at
/// 0.2 px/tick (0.25 Grubby, 0.325 Sluggy, 0.4 Buggy, x3 TruffleWorm) after
/// TargetClosest direction selection, and localAI[1] alternates active
/// (600..1799 ticks) and rest (300..899 ticks). NPC.Update gravity is 0.3
/// px/tick^2 capped at 10; collision is voxel AABB in the runtime.
/// EnchantedNightcrawler emits a randomized light each tick using
/// Main.essScale (fixed 1.0 in this port); TruffleWorm counts 90 ticks within
/// 160 px of a living player, shifts down 16 px and transforms into 375
/// TruffleWormDigger.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai066Worm = 357;
    public const int Ai066TruffleWorm = 374;
    public const int Ai066GoldWorm = 448;
    public const int Ai066EnchantedNightcrawler = 484;
    public const int Ai066Grubby = 485;
    public const int Ai066Sluggy = 486;
    public const int Ai066Buggy = 487;
    public const int Ai066Maggot = 606;
    public const float Ai066BaseSpeedPx = 0.2f;
    public const float Ai066GrubbySpeedPx = 0.25f;
    public const float Ai066SluggySpeedPx = 0.325f;
    public const float Ai066BuggySpeedPx = 0.4f;
    public const float Ai066TruffleMultiplier = 3f;
    public const float Ai066GravityPxPerTickSq = 0.3f;
    public const float Ai066MaxFallPx = 10f;
    public const float Ai066EssScaleDefault = 1f;
    public const float Ai066TruffleTransformDistancePx = 160f;
    public const int Ai066TruffleTransformTicks = 90;
    public const float Ai066TruffleTransformShiftPx = 16f;
    public const int Ai066TruffleDiggerNpcId = 375;

    public struct Ai066State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public int Ai1;
        public int LocalAi1;
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public bool LightComputed;
        public float LightR;
        public float LightG;
        public float LightB;
        public bool TransformsToTruffleDigger;
    }

    public struct Ai066Context
    {
        public bool TargetValid;
        public float TargetCenterXPx;
        public float EssScale;
        public bool PlayerWithin160Px;
    }

    public static bool IsAi066NpcId(int npcId) =>
        npcId is Ai066Worm or Ai066TruffleWorm or Ai066GoldWorm or
            Ai066EnchantedNightcrawler or Ai066Grubby or Ai066Sluggy or
            Ai066Buggy or Ai066Maggot;

    public static bool IsAi066Type(string typeId) => Ai066NpcId(typeId) != 0;

    public static int Ai066NpcId(string typeId) => typeId switch
    {
        "Worm" => Ai066Worm,
        "TruffleWorm" => Ai066TruffleWorm,
        "GoldWorm" => Ai066GoldWorm,
        "EnchantedNightcrawler" => Ai066EnchantedNightcrawler,
        "Grubby" => Ai066Grubby,
        "Sluggy" => Ai066Sluggy,
        "Buggy" => Ai066Buggy,
        "Maggot" => Ai066Maggot,
        _ => 0,
    };

    public static float Ai066WidthPx(int npcId) =>
        npcId == Ai066TruffleWorm ? 20f : 10f;

    public static float Ai066HeightPx(int npcId) =>
        npcId == Ai066TruffleWorm ? 10f : 4f;

    public static float Ai066SpeedPx(int npcId)
    {
        float speed = npcId switch
        {
            Ai066Grubby => Ai066GrubbySpeedPx,
            Ai066Sluggy => Ai066SluggySpeedPx,
            Ai066Buggy => Ai066BuggySpeedPx,
            _ => Ai066BaseSpeedPx,
        };
        return npcId == Ai066TruffleWorm
            ? speed * Ai066TruffleMultiplier
            : speed;
    }

    public static Ai066State InitialAi066State(float centerXPx = 0f,
        float centerYPx = 0f) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai0 = 0f,
            Ai1 = 0,
            LocalAi1 = 0,
            Direction = 0,
            SpriteDirection = 0,
        };

    public static Ai066State StepAi066State(Ai066State state, int npcId,
        in Ai066Context ctx, Func<int, int, int> next)
    {
        state.LightComputed = false;
        state.LightR = 0f;
        state.LightG = 0f;
        state.LightB = 0f;
        state.TransformsToTruffleDigger = false;

        if (npcId == Ai066EnchantedNightcrawler)
        {
            float num = next(90, 111) * 0.01f *
                (ctx.EssScale + 0.5f) / 2f;
            state.LightComputed = true;
            state.LightR = 0.3f * num;
            state.LightG = 0.1f * num;
            state.LightB = 0.25f * num;
        }

        if (state.VelocityYPx == 0f)
        {
            if (state.Ai0 == 1f)
            {
                if (state.Direction == 0)
                {
                    state.Direction = ctx.TargetValid &&
                        ctx.TargetCenterXPx < state.PositionXPx ? -1 : 1;
                }
                if (state.CollideX)
                    state.Direction *= -1;
                state.VelocityXPx = Ai066SpeedPx(npcId) * state.Direction;
            }
            else
            {
                state.VelocityXPx = 0f;
            }

            state.LocalAi1 -= 1;
            if (state.LocalAi1 <= 0)
            {
                if (state.Ai0 == 1f)
                {
                    state.Ai0 = 0f;
                    state.LocalAi1 = next(300, 900);
                }
                else
                {
                    state.Ai0 = 1f;
                    state.LocalAi1 = next(600, 1800);
                }
            }
        }
        else if (state.Direction == 0)
        {
            state.Direction = 1;
            if (state.VelocityXPx < 0f)
                state.Direction = -1;
        }
        state.CollideX = false;
        state.CollideY = false;

        if (npcId != Ai066TruffleWorm)
            return state;

        state.SpriteDirection = state.Direction;
        if (ctx.PlayerWithin160Px && state.Ai1 < Ai066TruffleTransformTicks)
            state.Ai1++;
        if (state.Ai1 == Ai066TruffleTransformTicks)
        {
            state.PositionYPx += Ai066TruffleTransformShiftPx;
            state.TransformsToTruffleDigger = true;
        }
        return state;
    }

    /// <summary>
    /// NPC.Update gravity after AI: +0.3 px/tick^2 down capped at 10.
    /// </summary>
    public static float Ai066ApplyGravity(float velocityYPx) =>
        MathF.Min(Ai066MaxFallPx, velocityYPx + Ai066GravityPxPerTickSq);

    /// <summary>
    /// Gravity + voxel tile collision for one 60 Hz tick. Updates the state's
    /// pixel position and CollideX/CollideY flags; callers apply the position
    /// back onto their Node3D. Both AmbientCritter (AI_066 critters) and
    /// GraveyardCritter (Maggot 606) share this exact step.
    /// </summary>
    public static void ApplyAi066Physics(ref Ai066State state, int npcId,
        Main? main, float z)
    {
        float px = Ai024Pixel;
        state.VelocityYPx = Ai066ApplyGravity(state.VelocityYPx);
        Vector3 pos = new(state.PositionXPx * px, -state.PositionYPx * px, z);
        float width = Ai066WidthPx(npcId);
        float height = Ai066HeightPx(npcId);
        bool hitX = false;
        bool hitY = false;
        float stepX = state.VelocityXPx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai066BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f),
                width, height))
        {
            hitX = true;
            state.VelocityXPx = 0f;
        }
        else
        {
            pos.X += stepX;
        }
        float stepY = -state.VelocityYPx * px;
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai066BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f),
                width, height))
        {
            hitY = true;
            state.VelocityYPx = 0f;
        }
        else
        {
            pos.Y += stepY;
        }
        state.PositionXPx = pos.X / px;
        state.PositionYPx = -pos.Y / px;
        state.CollideX = hitX;
        state.CollideY = hitY;
    }

    public static bool Ai066BoxHitsSolid(Main? main, Vector3 worldCenter,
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

    private bool _isAi066;
    private Ai066State _ai066;
    private float _ai066Accumulator;
    private float _ai066Z;
    private bool _ai066Initialized;
    private bool _ai066Transformed;
    private OmniLight3D? _ai066Light;

    public bool IsAi066ForTest => _isAi066;
    public float Ai066Ai0 => _ai066.Ai0;
    public int Ai066Ai1 => _ai066.Ai1;
    public int Ai066LocalAi1 => _ai066.LocalAi1;
    public int Ai066Direction => _ai066.Direction;
    public float Ai066VelocityXPx => _ai066.VelocityXPx;
    public float Ai066VelocityYPx => _ai066.VelocityYPx;
    public bool Ai066LightEmitting => _ai066.LightComputed;
    public float Ai066LightR => _ai066.LightR;
    public float Ai066LightG => _ai066.LightG;
    public float Ai066LightB => _ai066.LightB;
    public int Ai066TicksProcessed { get; private set; }
    public int Ai066TransformCount { get; private set; }
    public bool Ai066TransformedToDigger => _ai066Transformed;
    public bool Ai066LightNodeVisible =>
        _ai066Light != null && _ai066Light.Visible &&
        GodotObject.IsInstanceValid(_ai066Light);

    public void SetAi066StateForTest(float ai0, int ai1, int localAi1,
        int direction, float vx, float vy, bool collideX)
    {
        _ai066.Ai0 = ai0;
        _ai066.Ai1 = ai1;
        _ai066.LocalAi1 = localAi1;
        _ai066.Direction = direction;
        _ai066.SpriteDirection = direction;
        _ai066.VelocityXPx = vx;
        _ai066.VelocityYPx = vy;
        _ai066.CollideX = collideX;
        _ai066.CollideY = false;
        _ai066.TransformsToTruffleDigger = false;
    }

    public void AdvanceAi066ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && !IsQueuedForDeletion(); i++)
            StepAi066RuntimeTick();
    }

    private void InitializeAi066Runtime()
    {
        _isAi066 = true;
        float px = Ai024Pixel;
        _ai066 = InitialAi066State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai066Z = GlobalPosition.Z;
        _ai066Initialized = true;
    }

    private OmniLight3D EnsureAi066Light()
    {
        if (_ai066Light != null && GodotObject.IsInstanceValid(_ai066Light))
            return _ai066Light;
        _ai066Light = new OmniLight3D
        {
            Name = "Ai066Glow",
            Position = Vector3.Zero,
            LightColor = Colors.White,
            LightEnergy = 1f,
            OmniRange = 2.5f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_ai066Light);
        return _ai066Light;
    }

    private void StepAi066RuntimeTick()
    {
        if (IsDead || IsQueuedForDeletion() || _ai066Transformed) return;
        int npcId = Ai066NpcId(TypeId);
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
        _ai066.PositionXPx = GlobalPosition.X / px;
        _ai066.PositionYPx = -GlobalPosition.Y / px;
        float targetX = targetValid ? target!.GlobalPosition.X / px : 0f;
        float targetY = targetValid ? -target!.GlobalPosition.Y / px : 0f;
        float dx = targetX - _ai066.PositionXPx;
        float dy = targetY - _ai066.PositionYPx;
        bool within160 = targetValid &&
            MathF.Sqrt(dx * dx + dy * dy) <= Ai066TruffleTransformDistancePx;
        var ctx = new Ai066Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetX,
            EssScale = Ai066EssScaleDefault,
            PlayerWithin160Px = within160,
        };
        int Next(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        _ai066 = StepAi066State(_ai066, npcId, ctx, Next);
        Ai066TicksProcessed++;
        if (_ai066.TransformsToTruffleDigger)
        {
            Vector3 shifted = new(_ai066.PositionXPx * px,
                -_ai066.PositionYPx * px, _ai066Z);
            GlobalPosition = shifted;
            _ai066Transformed = true;
            Ai066TransformCount++;
            FormTransformCount++;
            LastTransformFrom = TypeId;
            LastTransformTo = "TruffleWormDigger";
            main?.SpawnManager?.SpawnMinion("TruffleWormDigger", shifted);
            QueueFree();
            return;
        }
        ApplyAi066Physics(ref _ai066, npcId, main, _ai066Z);
        GlobalPosition = new Vector3(_ai066.PositionXPx * px,
            -_ai066.PositionYPx * px, _ai066Z);
        if (npcId == Ai066EnchantedNightcrawler)
        {
            var light = EnsureAi066Light();
            if (_ai066.LightComputed)
            {
                light.Visible = true;
                light.LightColor = new Color(_ai066.LightR, _ai066.LightG,
                    _ai066.LightB);
            }
            else
            {
                light.Visible = false;
            }
        }
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai066.Direction) > 0 && _model3d != null &&
            GodotObject.IsInstanceValid(_model3d))
        {
            _heading = new Vector3(_ai066.Direction, 0f, 0f);
            Update3dAnimation(1f / 60f);
        }
    }

    private void AdvanceAi066Runtime(float delta)
    {
        if (!_ai066Initialized || _ai066Transformed) return;
        _ai066Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai066Accumulator);
        _ai066Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead && !IsQueuedForDeletion() &&
            !_ai066Transformed; i++)
            StepAi066RuntimeTick();
    }
}
