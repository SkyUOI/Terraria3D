using System;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_065_Butterflies (NPC.cs 38004-38200) for Butterfly 356,
/// GoldButterfly 444, HellButterfly 653 and EmpressButterfly 661.
/// Pure state uses vanilla screen pixels (X right, Y down); the runtime maps
/// X to world X and screen Y to -world Y with fixed Z. noGravity flight.
/// ai[0]/ai[1] desired screen velocity, ai[2] butterfly style 1..8 for 356/444/653
/// (or the fade/despawn counter for 661), ai[3] random .75..1.10 scale,
/// localAI[0] 90..239 steering timer, localAI[1] 15 (10 for 661) avoidance
/// timer. 356 maps catchItem to 1994 + ai[2] - 1. 661 fades out and despawns
/// at ai[2] >= 60, becomes immune at ai[2] >= num4/2, and uses rainbow glow.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai065Butterfly = 356;
    public const int Ai065GoldButterfly = 444;
    public const int Ai065HellButterfly = 653;
    public const int Ai065EmpressButterfly = 661;
    public const float Ai065SpeedSmoothing = 60f;
    public const float Ai065CollisionDamping = 0.2f;
    public const float Ai065VerticalDamping = 0.9f;
    public const float Ai065MaxAvoidSpeedPx = 16f;
    public const int Ai065DespawnFadeTicks = 60;
    public const int Ai065DefaultFadeLimit = 50;
    public const float Ai065OpacityStart = 60f;
    public const float Ai065HellLightR = 0.6f;
    public const float Ai065HellLightG = 0.3f;
    public const float Ai065HellLightB = 0.1f;

    public struct Ai065State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public int Ai2;
        public float Ai3;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public int LocalAi0;
        public int LocalAi1;
        public int LocalAi3;
        public bool LightComputed;
        public float LightR;
        public float LightG;
        public float LightB;
        public float Opacity;
        public bool DontTakeDamage;
        public bool Despawned;
    }

    public struct Ai065Context
    {
        public bool TargetValid;
        public bool TargetIsPlayer;
        public float TargetCenterXPx;
        public float TargetTopYPx;
        public float TargetDistancePx;
        public bool TargetInHallow;
        public bool RemixWorld;
        public int DownBlockedTiles3;
        public bool SolidBelow30;
        public int AvoidCount;
        public float AvoidSumX;
        public float AvoidSumY;
        public float TimeWrappedHourly;
    }

    public static bool IsAi065NpcId(int npcId) =>
        npcId is Ai065Butterfly or Ai065GoldButterfly or Ai065HellButterfly or
            Ai065EmpressButterfly;

    public static bool IsAi065Type(string typeId) => Ai065NpcId(typeId) != 0;

    public static int Ai065NpcId(string typeId) => typeId switch
    {
        "Butterfly" => Ai065Butterfly,
        "GoldButterfly" => Ai065GoldButterfly,
        "HellButterfly" => Ai065HellButterfly,
        "EmpressButterfly" => Ai065EmpressButterfly,
        _ => 0,
    };

    public static float Ai065WidthPx(int npcId) => 10f;
    public static float Ai065HeightPx(int npcId) => 10f;

    public static Ai065State InitialAi065State(float centerXPx = 0f,
        float centerYPx = 0f, int initialStyle = 0, int direction = 1) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai2 = initialStyle,
            Ai3 = 0f,
            Direction = direction == 0 ? 1 : direction,
            Opacity = 1f,
        };

    /// <summary>
    /// Vanilla Main.hslToRgb with saturation 1, luminosity .5: bytes are
    /// rounded with banker's rounding and normalized back to floats.
    /// </summary>
    public static Color Ai065HslToRgb(float hue, float saturation,
        float luminosity)
    {
        if (MathF.Abs(saturation) < 0.00001f)
        {
            byte grey = (byte)Math.Round((double)luminosity * 255.0);
            return new Color(grey / 255f, grey / 255f, grey / 255f);
        }
        double h = hue;
        double num2 = luminosity < 0.5f
            ? (double)luminosity * (1.0 + saturation)
            : (double)(luminosity + saturation - luminosity * saturation);
        double t = 2.0 * luminosity - num2;
        double r = Hue2Rgb(h + 1.0 / 3.0, t, num2);
        double g = Hue2Rgb(h, t, num2);
        double b = Hue2Rgb(h - 1.0 / 3.0, t, num2);
        byte rb = (byte)Math.Round(r * 255.0);
        byte gb = (byte)Math.Round(g * 255.0);
        byte bb = (byte)Math.Round(b * 255.0);
        return new Color(rb / 255f, gb / 255f, bb / 255f);
    }

    private static double Hue2Rgb(double c, double t1, double t2)
    {
        if (c < 0.0) c += 1.0;
        if (c > 1.0) c -= 1.0;
        if (6.0 * c < 1.0)
            return t1 + (t2 - t1) * 6.0 * c;
        if (2.0 * c < 1.0)
            return t2;
        if (3.0 * c < 2.0)
            return t1 + (t2 - t1) * (2.0 / 3.0 - c) * 6.0;
        return t1;
    }

    public static int Ai065StyleForRoll(int roll)
    {
        int r = ((roll % 100) + 100) % 100;
        if (r == 0) return 6;
        if (r < 3) return 2;
        if (r < 9) return 3;
        if (r < 19) return 8;
        if (r < 34) return 4;
        if (r < 53) return 7;
        if (r >= 75) return 1;
        return 5;
    }

    public static Ai065State StepAi065State(Ai065State state, int npcId,
        in Ai065Context ctx, Func<int, int, int> next)
    {
        state.LightComputed = false;
        state.LightR = 0f;
        state.LightG = 0f;
        state.LightB = 0f;
        state.Despawned = false;
        float desiredX = state.Ai0;
        float desiredY = state.Ai1;

        if (npcId == Ai065EmpressButterfly)
        {
            Color rainbow = Ai065HslToRgb(
                ctx.TimeWrappedHourly * 0.33f % 1f, 1f, 0.5f);
            state.LightR = rainbow.R * 0.3f + 0.1f;
            state.LightG = rainbow.G * 0.3f + 0.1f;
            state.LightB = rainbow.B * 0.3f + 0.1f;
            state.LightComputed = true;
            const int num3 = Ai065DespawnFadeTicks;
            bool flag = false;
            int num4 = Ai065DefaultFadeLimit;
            if (!ctx.TargetValid || ctx.TargetDistancePx >= 300f)
                flag = true;
            if (!ctx.RemixWorld && ctx.TargetValid && ctx.TargetIsPlayer &&
                !ctx.TargetInHallow)
            {
                num4 = num3;
                flag = true;
            }
            state.Ai2 = Math.Clamp(state.Ai2 + (flag ? 1 : -1), 0, num4);
            if (state.Ai2 >= num3)
            {
                state.Despawned = true;
                return state;
            }
            // Utils.GetLerpValue(num3, num4 / 2f, ai[2], clamped: true)
            float from = num3;
            float to = num4 / 2f;
            state.Opacity = Math.Clamp(
                (state.Ai2 - from) / (to - from), 0f, 1f);
            state.DontTakeDamage = state.Ai2 >= num4 / 2;
        }

        // Single-player style selection (661 skips this and uses ai[2] fade).
        if (state.Ai2 == 0 && npcId != Ai065EmpressButterfly)
            state.Ai2 = Ai065StyleForRoll(next(0, 100));
        if (state.Ai3 == 0f)
            state.Ai3 = next(75, 111) * 0.01f;

        state.LocalAi0 -= 1;
        if (state.LocalAi0 <= 0)
        {
            state.LocalAi0 = next(90, 240);
            if (ctx.TargetValid)
            {
                float distanceX = MathF.Abs(state.PositionXPx - ctx.TargetCenterXPx);
                if (distanceX > 700f && state.LocalAi3 == 0)
                {
                    // Vanilla rolls 50..150 before the threshold overrides.
                    float speed = next(50, 151) * 0.01f;
                    if (distanceX > 1000f)
                        speed = next(150, 201) * 0.01f;
                    else if (distanceX > 850f)
                        speed = next(100, 151) * 0.01f;
                    int dirX = state.Direction * next(100, 251);
                    int dirY = next(-50, 51);
                    float selfTopY = state.PositionYPx - Ai065HeightPx(npcId) * 0.5f;
                    if (selfTopY > ctx.TargetTopYPx - 100f)
                        dirY -= next(100, 251);
                    float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
                    float norm = len > 0.0001f ? speed / len : 0f;
                    desiredX = dirX * norm;
                    desiredY = dirY * norm;
                }
                else
                {
                    state.LocalAi3 = 1;
                    float speed = next(26, 301) * 0.01f;
                    int dirX = next(-100, 101);
                    int dirY = next(-100, 101);
                    float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
                    float norm = len > 0.0001f ? speed / len : 0f;
                    desiredX = dirX * norm;
                    desiredY = dirY * norm;
                }
            }
        }

        // Smoothing uses the 60x denominator (AI_065 unlike AI_064/024's 80).
        state.VelocityXPx = (state.VelocityXPx * (Ai065SpeedSmoothing - 1f) +
            desiredX) / Ai065SpeedSmoothing;
        state.VelocityYPx = (state.VelocityYPx * (Ai065SpeedSmoothing - 1f) +
            desiredY) / Ai065SpeedSmoothing;
        if (state.VelocityYPx > 0f)
        {
            int hits = Math.Clamp(ctx.DownBlockedTiles3, 0, 3);
            for (int i = 0; i < hits; i++)
            {
                desiredY *= -1f;
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx *= Ai065VerticalDamping;
            }
        }
        if (state.VelocityYPx < 0f && !ctx.SolidBelow30)
        {
            desiredY *= -1f;
            if (state.VelocityYPx < 0f)
                state.VelocityYPx *= Ai065VerticalDamping;
        }

        if (state.LocalAi1 > 0)
        {
            state.LocalAi1 -= 1;
        }
        else
        {
            state.LocalAi1 = npcId == Ai065EmpressButterfly ? 10 : 15;
            if (ctx.AvoidCount > 0)
            {
                float zeroX = ctx.AvoidSumX / ctx.AvoidCount * 2f;
                float zeroY = ctx.AvoidSumY / ctx.AvoidCount * 2f;
                state.VelocityXPx += zeroX;
                state.VelocityYPx += zeroY;
                float len = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
                    state.VelocityYPx * state.VelocityYPx);
                if (len > Ai065MaxAvoidSpeedPx)
                {
                    float k = Ai065MaxAvoidSpeedPx / len;
                    state.VelocityXPx *= k;
                    state.VelocityYPx *= k;
                }
            }
        }

        if (state.CollideX)
        {
            desiredX = state.VelocityXPx < 0f
                ? MathF.Abs(desiredX)
                : -MathF.Abs(desiredX);
            state.VelocityXPx *= -Ai065CollisionDamping;
        }
        state.CollideX = false;
        state.CollideY = false;
        if (state.VelocityXPx < 0f)
            state.Direction = -1;
        if (state.VelocityXPx > 0f)
            state.Direction = 1;
        state.Ai0 = desiredX;
        state.Ai1 = desiredY;

        if (npcId == Ai065HellButterfly)
        {
            state.LightComputed = true;
            state.LightR = Ai065HellLightR;
            state.LightG = Ai065HellLightG;
            state.LightB = Ai065HellLightB;
        }
        return state;
    }

    private bool _isAi065;
    private Ai065State _ai065;
    private float _ai065Accumulator;
    private float _ai065Z;
    private float _ai065Clock;
    private bool _ai065Initialized;
    private OmniLight3D? _ai065Light;
    private int _ai065HallowCheckCountdown;
    private bool _ai065CachedTargetInHallow;

    public bool IsAi065ForTest => _isAi065;
    public int Ai065NpcIdRuntimeForTest => Ai065NpcId(TypeId);
    public float Ai065DesiredXPx => _ai065.Ai0;
    public float Ai065DesiredYPx => _ai065.Ai1;
    public int Ai065Style => _ai065.Ai2;
    public float Ai065Scale => _ai065.Ai3;
    public int Ai065Direction => _ai065.Direction;
    public float Ai065VelocityXPx => _ai065.VelocityXPx;
    public float Ai065VelocityYPx => _ai065.VelocityYPx;
    public int Ai065LocalAi0 => _ai065.LocalAi0;
    public int Ai065LocalAi1 => _ai065.LocalAi1;
    public int Ai065LocalAi3 => _ai065.LocalAi3;
    public bool Ai065LightEmitting => _ai065.LightComputed;
    public float Ai065LightR => _ai065.LightR;
    public float Ai065LightG => _ai065.LightG;
    public float Ai065LightB => _ai065.LightB;
    public float Ai065Opacity => _ai065.Opacity;
    public bool Ai065DontTakeDamage => _ai065.DontTakeDamage;
    public bool Ai065Despawned { get; private set; }
    public int Ai065DespawnCount { get; private set; }
    public int Ai065TicksProcessed { get; private set; }
    public int Ai065LastAvoidCount { get; private set; }
    public float Ai065ClockForTest => _ai065Clock;
    public bool Ai065LightNodeVisible =>
        _ai065Light != null && _ai065Light.Visible &&
        GodotObject.IsInstanceValid(_ai065Light);

    public static bool IsButterflyStyleType(string typeId) =>
        typeId == "Butterfly";

    public void SetAi065StateForTest(int localAi0, int localAi1,
        int ai2, int localAi3, float desiredXPx, float desiredYPx,
        float scale, int direction, float velocityXPx, float velocityYPx,
        float opacity = 1f, bool dontTakeDamage = false)
    {
        _ai065.LocalAi0 = localAi0;
        _ai065.LocalAi1 = localAi1;
        _ai065.Ai2 = ai2;
        _ai065.LocalAi3 = localAi3;
        _ai065.Ai0 = desiredXPx;
        _ai065.Ai1 = desiredYPx;
        _ai065.Ai3 = scale;
        _ai065.Direction = direction == 0 ? 1 : direction;
        _ai065.VelocityXPx = velocityXPx;
        _ai065.VelocityYPx = velocityYPx;
        _ai065.CollideX = false;
        _ai065.CollideY = false;
        _ai065.Opacity = opacity;
        _ai065.DontTakeDamage = dontTakeDamage;
        _ai065.Despawned = false;
        Ai065Despawned = false;
    }

    public void AdvanceAi065ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && !IsQueuedForDeletion(); i++)
            StepAi065RuntimeTick();
    }

    private void InitializeAi065Runtime()
    {
        _isAi065 = true;
        float px = Ai024Pixel;
        int initialStyle = 0;
        if (TypeId == "Butterfly")
        {
            for (int i = 0; i < CritterCatalog.ButterflyCatchItems.Length; i++)
            {
                if (CritterCatalog.ButterflyCatchItems[i] == CatchItemId)
                {
                    initialStyle = i + 1;
                    break;
                }
            }
        }
        _ai065 = InitialAi065State(GlobalPosition.X / px,
            -GlobalPosition.Y / px, initialStyle);
        _ai065Z = GlobalPosition.Z;
        _ai065Clock = 0f;
        _ai065Initialized = true;
    }

    private OmniLight3D EnsureAi065Light()
    {
        if (_ai065Light != null && GodotObject.IsInstanceValid(_ai065Light))
            return _ai065Light;
        _ai065Light = new OmniLight3D
        {
            Name = "Ai065Glow",
            Position = Vector3.Zero,
            LightColor = Colors.White,
            LightEnergy = 1f,
            OmniRange = 2.5f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_ai065Light);
        return _ai065Light;
    }

    private void StepAi065RuntimeTick()
    {
        if (IsDead || IsQueuedForDeletion()) return;
        int npcId = Ai065NpcId(TypeId);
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
        _ai065.PositionXPx = GlobalPosition.X / px;
        _ai065.PositionYPx = -GlobalPosition.Y / px;
        float targetX = targetValid ? target!.GlobalPosition.X / px : 0f;
        float targetY = targetValid ? -target!.GlobalPosition.Y / px : 0f;
        float dx = targetX - _ai065.PositionXPx;
        float dy = targetY - _ai065.PositionYPx;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (npcId == Ai065EmpressButterfly && targetValid)
        {
            if (_ai065HallowCheckCountdown <= 0)
            {
                _ai065HallowCheckCountdown = 15;
                _ai065CachedTargetInHallow =
                    QueryAi065PlayerInHallow(main, target!);
            }
            _ai065HallowCheckCountdown--;
        }
        bool targetInHallow = _ai065CachedTargetInHallow;
        var ctx = new Ai065Context
        {
            TargetValid = targetValid,
            TargetIsPlayer = targetValid,
            TargetCenterXPx = targetX,
            TargetTopYPx = targetY - Ai024PlayerHeightPx * 0.5f,
            TargetDistancePx = distance,
            TargetInHallow = targetInHallow,
            RemixWorld = WorldPlan.RemixWorld,
            DownBlockedTiles3 = 0,
            SolidBelow30 = false,
            AvoidCount = 0,
            AvoidSumX = 0f,
            AvoidSumY = 0f,
            TimeWrappedHourly = _ai065Clock,
        };
        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            QueryAi065DownColumn(main, local, out int blocked3,
                out bool solid30);
            ctx.DownBlockedTiles3 = blocked3;
            ctx.SolidBelow30 = solid30;
        }
        QueryAi065Avoidance(main, px, out int avoidCount,
            out float avoidSumX, out float avoidSumY);
        ctx.AvoidCount = avoidCount;
        ctx.AvoidSumX = avoidSumX;
        ctx.AvoidSumY = avoidSumY;
        Ai065LastAvoidCount = avoidCount;
        int Next(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        var step = StepAi065State(_ai065, npcId, ctx, Next);
        _ai065 = step;
        _ai065Clock += 1f / 60f;
        Ai065TicksProcessed++;
        if (_ai065.Despawned)
        {
            Ai065Despawned = true;
            Ai065DespawnCount++;
            var lightNode = EnsureAi065Light();
            lightNode.Visible = false;
            QueueFree();
            return;
        }
        DamageImmune = _ai065.DontTakeDamage;
        float w = Ai065WidthPx(npcId);
        float h = Ai065HeightPx(npcId);
        ResolveAi065Movement(main, w, h);
        _ai065.PositionXPx = GlobalPosition.X / px;
        _ai065.PositionYPx = -GlobalPosition.Y / px;
        if (TypeId == "Butterfly")
            SyncAi065ButterflyStyle();

        var light = EnsureAi065Light();
        if (_ai065.LightComputed)
        {
            light.Visible = true;
            light.LightColor = new Color(_ai065.LightR, _ai065.LightG,
                _ai065.LightB);
        }
        else
        {
            light.Visible = false;
        }
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai065.VelocityXPx) > 0.01f)
            _heading = new Vector3(_ai065.Direction, 0f, 0f);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _bobPhase += (1f / 60f) * 2.4f;
            Update3dAnimation(1f / 60f);
            _model3d.Scale *= _ai065.Ai3 > 0f ? _ai065.Ai3 : 1f;
        }
    }

    private void AdvanceAi065Runtime(float delta)
    {
        if (!_ai065Initialized) return;
        _ai065Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai065Accumulator);
        _ai065Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead && !IsQueuedForDeletion(); i++)
            StepAi065RuntimeTick();
    }

    private void SyncAi065ButterflyStyle()
    {
        int style = Mathf.Clamp(_ai065.Ai2, 1, 8);
        string item = CritterCatalog.ButterflyCatchItemForStyle(style);
        CatchItemId = item;
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite == null) return;
        int start = (style - 1) * 3;
        if (sprite.WalkStartFrame == start) return;
        sprite.IdleFrame = start;
        sprite.WalkStartFrame = start;
        sprite.WalkFrameCount = 3;
        sprite.Rebuild();
    }

    private static bool QueryAi065PlayerInHallow(Main? main, Player player)
    {
        if (main?.Terrain == null) return false;
        Vector3I voxel = (Vector3I)main.Terrain.ToLocal(
            player.GlobalPosition).Floor();
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var set = BiomeDetector.GetBiomeSet(voxel, tool);
        return set.Contains("Hallow");
    }

    private static void QueryAi065DownColumn(Main main, Vector3 localCenter,
        out int blocked3, out bool solid30)
    {
        blocked3 = 0;
        solid30 = false;
        var terrain = main.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        int tileX = Mathf.FloorToInt(localCenter.X);
        int tileY = Mathf.FloorToInt(localCenter.Y);
        int tileZ = Mathf.FloorToInt(localCenter.Z);
        var fluids = main.FluidSystem;
        for (int i = 0; i < 3; i++)
        {
            int y = tileY - i;
            int model = (int)tool.GetVoxel(new Vector3I(tileX, y, tileZ));
            bool liquid = false;
            if (fluids != null)
            {
                Vector3 world = new(
                    (tileX + 0.5f) * Constants.BlockSize,
                    (y + 0.5f) * Constants.BlockSize,
                    (tileZ + 0.5f) * Constants.BlockSize);
                liquid = fluids.GetFluidAt(world) != FluidType.None;
            }
            if (Blocks.IsSolidModel(model) || liquid)
                blocked3++;
        }
        for (int i = 0; i < 30; i++)
        {
            int y = tileY - i;
            int model = (int)tool.GetVoxel(new Vector3I(tileX, y, tileZ));
            if (Blocks.IsSolidModel(model))
            {
                solid30 = true;
                break;
            }
        }
    }

    private void QueryAi065Avoidance(Main? main, float px, out int count,
        out float sumX, out float sumY)
    {
        count = 0;
        sumX = 0f;
        sumY = 0f;
        if (main == null) return;
        Vector3 self = GlobalPosition;
        float radius = 100f * px;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is not Enemy enemy || enemy.IsDead ||
                enemy.IsQueuedForDeletion() || enemy.ContactDamage <= 0)
                continue;
            Vector3 delta = self - enemy.GlobalPosition;
            if (delta.Length() > radius) continue;
            if (delta.LengthSquared() > 0.000001f)
            {
                Vector3 n = delta.Normalized();
                sumX += n.X;
                sumY += -n.Y;
            }
            count++;
        }
    }

    private void ResolveAi065Movement(Main? main, float widthPx,
        float heightPx)
    {
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai065.VelocityXPx * px;
        float stepY = -_ai065.VelocityYPx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai065BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f),
                widthPx, heightPx))
        {
            hitX = true;
            _ai065.VelocityXPx = 0f;
        }
        else
        {
            pos += new Vector3(stepX, 0f, 0f);
        }
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai065BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f),
                widthPx, heightPx))
        {
            hitY = true;
            _ai065.VelocityYPx = 0f;
        }
        else
        {
            pos += new Vector3(0f, stepY, 0f);
        }
        pos.Z = _ai065Z;
        GlobalPosition = pos;
        _ai065.CollideX = hitX;
        _ai065.CollideY = hitY;
    }

    private static bool Ai065BoxHitsSolid(Main? main, Vector3 worldCenter,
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
