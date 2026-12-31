using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_064 (NPC.cs 28702-28888) for Firefly 355, LightningBug 358,
/// Lavafly 654 and Shimmerfly 677. Pure state uses vanilla screen pixels
/// (X right, Y down); the runtime maps X to world X and screen Y to -world Y.
/// noGravity is always true. ai[0]/ai[1] are the desired screen velocity,
/// ai[3] is the random .75..1.10 scale. localAI[0] is the steering timer,
/// localAI[1] the rest/avoidance timer, localAI[2] the glow timer and
/// localAI[3] the far-flight latch. Shimmerfly 677 has noTileCollide, world
/// edge repulsion, glow/rest timers skipped (the else-if chain), enemy/player
/// avoidance and roll = velocity.X * 0.3.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai064Firefly = 355;
    public const int Ai064LightningBug = 358;
    public const int Ai064Lavafly = 654;
    public const int Ai064Shimmerfly = 677;
    public const float Ai064SpeedSmoothing = 80f;
    public const float Ai064CollisionDamping = 0.2f;
    public const float Ai064VerticalDamping = 0.9f;
    public const float Ai064MaxAvoidSpeedPx = 8f;
    public const float Ai064MaxShimmerBoundarySpeedPx = 3f;
    public const float Ai064LightningLightR = 0.10124999f;
    public const float Ai064LightningLightG = 0.21374999f;
    public const float Ai064LightningLightB = 0.225f;
    public const float Ai064LavaLightR = 0.225f;
    public const float Ai064LavaLightG = 0.105000004f;
    public const float Ai064LavaLightB = 0.060000002f;
    public const float Ai064DefaultLightR = 0.109500006f;
    public const float Ai064DefaultLightG = 0.15f;
    public const float Ai064DefaultLightB = 0.0615f;

    public struct Ai064State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public float Scale;
        public int LocalAi0;
        public int LocalAi1;
        public int LocalAi2;
        public int LocalAi3;
        public float RotationRadians;
        public bool LightComputed;
        public float LightR;
        public float LightG;
        public float LightB;
    }

    public struct Ai064Context
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetTopYPx;
        public bool IsDay;
        public bool BelowSurfacePlus10;
        public bool NearWorldLeft;
        public bool NearWorldRight;
        public bool NearWorldTop;
        public bool NearWorldBottom;
        public int DownBlockedTiles4;
        public bool SolidBelow30;
        public int AvoidCount;
        public float AvoidSumX;
        public float AvoidSumY;
    }

    public static bool IsAi064NpcId(int npcId) =>
        npcId is Ai064Firefly or Ai064LightningBug or Ai064Lavafly or Ai064Shimmerfly;

    public static bool IsAi064Type(string typeId) => Ai064NpcId(typeId) != 0;

    public static int Ai064NpcId(string typeId) => typeId switch
    {
        "Firefly" => Ai064Firefly,
        "LightningBug" => Ai064LightningBug,
        "Lavafly" => Ai064Lavafly,
        "Shimmerfly" => Ai064Shimmerfly,
        _ => 0,
    };

    public static float Ai064WidthPx(int npcId) =>
        npcId == Ai064LightningBug ? 12f : 10f;

    public static float Ai064HeightPx(int npcId) =>
        npcId == Ai064LightningBug ? 12f : 10f;

    public static Ai064State InitialAi064State(float centerXPx = 0f,
        float centerYPx = 0f, int direction = 1) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Direction = direction == 0 ? 1 : direction,
            Scale = 0f,
        };

    private static float Ai064SafeLength(float x, float y) =>
        MathF.Sqrt(x * x + y * y);

    /// <summary>
    /// One fixed 60 Hz AI_064 tick. RNG callback follows vanilla
    /// Main.rand.Next(minInclusive, maxExclusive).
    /// </summary>
    public static Ai064State StepAi064State(Ai064State state, int npcId,
        in Ai064Context ctx, Func<int, int, int> next)
    {
        state.LightComputed = false;
        state.LightR = 0f;
        state.LightG = 0f;
        state.LightB = 0f;
        float desiredX = state.Ai0;
        float desiredY = state.Ai1;

        // Main.netMode != 1: single-player / host steering update.
        state.LocalAi0 -= 1;
        if (state.Scale == 0f)
            state.Scale = next(75, 111) * 0.01f;
        if (state.LocalAi0 <= 0)
        {
            state.LocalAi0 = next(60, 180);
            float distanceX = MathF.Abs(state.PositionXPx - ctx.TargetCenterXPx);
            if (ctx.TargetAlive && distanceX > 700f && state.LocalAi3 == 0)
            {
                float speed = next(50, 151) * 0.01f;
                if (distanceX > 1000f)
                    speed = next(150, 201) * 0.01f;
                else if (distanceX > 850f)
                    speed = next(100, 151) * 0.01f;
                int dirX = state.Direction * next(100, 251);
                int dirY = next(-50, 51);
                float selfTopY = state.PositionYPx -
                    Ai064HeightPx(npcId) * 0.5f;
                if (selfTopY > ctx.TargetTopYPx - 100f)
                    dirY -= next(100, 251);
                float len = Ai064SafeLength(dirX, dirY);
                float norm = len > 0.0001f ? speed / len : 0f;
                desiredX = dirX * norm;
                desiredY = dirY * norm;
            }
            else if (ctx.TargetAlive)
            {
                state.LocalAi3 = 1;
                float speed = next(5, 151) * 0.01f;
                int dirX = next(-100, 101);
                int dirY = next(-100, 101);
                float len = Ai064SafeLength(dirX, dirY);
                float norm = len > 0.0001f ? speed / len : 0f;
                desiredX = dirX * norm;
                desiredY = dirY * norm;
            }
        }

        if (npcId == Ai064Shimmerfly)
        {
            bool flag68 = true;
            // Point = center.ToTileCoordinates(); vanilla edge bands 40 tiles.
            if (ctx.NearWorldLeft)
            {
                desiredX += 0.5f;
                if (desiredX > 3f) desiredX = 3f;
                flag68 = false;
            }
            else if (ctx.NearWorldRight)
            {
                desiredX -= 0.5f;
                if (desiredX < -3f) desiredX = -3f;
                flag68 = false;
            }
            if (ctx.NearWorldTop)
            {
                desiredY += 0.5f;
                if (desiredY > 3f)
                    state.VelocityYPx = 3f;
                flag68 = false;
            }
            else if (ctx.NearWorldBottom)
            {
                desiredY -= 0.5f;
                if (desiredY < -3f) desiredY = -3f;
                flag68 = false;
            }
            if (state.LocalAi1 > 0)
            {
                state.LocalAi1--;
            }
            else if (flag68)
            {
                state.LocalAi1 = 15;
                if (ctx.AvoidCount > 0)
                {
                    float zeroX = ctx.AvoidSumX / ctx.AvoidCount * 2f;
                    float zeroY = ctx.AvoidSumY / ctx.AvoidCount * 2f;
                    state.VelocityXPx += zeroX;
                    state.VelocityYPx += zeroY;
                    float len = Ai064SafeLength(state.VelocityXPx,
                        state.VelocityYPx);
                    if (len > Ai064MaxAvoidSpeedPx)
                    {
                        float k = Ai064MaxAvoidSpeedPx / len;
                        state.VelocityXPx *= k;
                        state.VelocityYPx *= k;
                    }
                    state.LocalAi0 = 10;
                }
            }
        }
        else if (state.LocalAi2 > 0)
        {
            if (state.LocalAi2 > 3)
            {
                if (npcId == Ai064LightningBug)
                {
                    state.LightR = Ai064LightningLightR * state.Scale;
                    state.LightG = Ai064LightningLightG * state.Scale;
                    state.LightB = Ai064LightningLightB * state.Scale;
                }
                else if (npcId == Ai064Lavafly)
                {
                    state.LightR = Ai064LavaLightR * state.Scale;
                    state.LightG = Ai064LavaLightG * state.Scale;
                    state.LightB = Ai064LavaLightB * state.Scale;
                }
                else
                {
                    state.LightR = Ai064DefaultLightR * state.Scale;
                    state.LightG = Ai064DefaultLightG * state.Scale;
                    state.LightB = Ai064DefaultLightB * state.Scale;
                }
                state.LightComputed = true;
            }
            state.LocalAi2 -= 1;
        }
        else if (state.LocalAi1 > 0)
        {
            state.LocalAi1 -= 1;
        }
        else
        {
            state.LocalAi1 = next(30, 180);
            if (!ctx.IsDay || ctx.BelowSurfacePlus10)
                state.LocalAi2 = next(10, 30);
        }

        // Velocity smoothing toward desired vector: (v * 79 + desired) / 80.
        state.VelocityXPx = (state.VelocityXPx *
            (Ai064SpeedSmoothing - 1f) + desiredX) / Ai064SpeedSmoothing;
        state.VelocityYPx = (state.VelocityYPx *
            (Ai064SpeedSmoothing - 1f) + desiredY) / Ai064SpeedSmoothing;
        if (state.VelocityYPx > 0f)
        {
            // Vanilla loops 4 downward rows; each solid/liquid hit toggles
            // desired Y and damps current velocity.Y by 0.9.
            int hits = Math.Clamp(ctx.DownBlockedTiles4, 0, 4);
            for (int i = 0; i < hits; i++)
            {
                desiredY *= -1f;
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx *= Ai064VerticalDamping;
            }
        }
        if (state.VelocityYPx < 0f && !ctx.SolidBelow30)
        {
            desiredY *= -1f;
            if (state.VelocityYPx < 0f)
                state.VelocityYPx *= Ai064VerticalDamping;
        }
        if (state.CollideX)
        {
            desiredX = state.VelocityXPx < 0f
                ? MathF.Abs(desiredX)
                : -MathF.Abs(desiredX);
            state.VelocityXPx *= -Ai064CollisionDamping;
        }
        state.CollideX = false;
        state.CollideY = false;
        if (npcId == Ai064Shimmerfly)
            state.RotationRadians = state.VelocityXPx * 0.3f;
        if (state.VelocityXPx < 0f)
            state.Direction = -1;
        if (state.VelocityXPx > 0f)
            state.Direction = 1;
        state.Ai0 = desiredX;
        state.Ai1 = desiredY;
        return state;
    }

    private bool _isAi064;
    private Ai064State _ai064;
    private float _ai064TickAccumulator;
    private float _ai064Z;
    private bool _ai064Initialized;
    private OmniLight3D? _ai064Light;

    public bool IsAi064ForTest => _isAi064;
    public int Ai064NpcIdRuntimeForTest => Ai064NpcId(TypeId);
    public float Ai064DesiredXPx => _ai064.Ai0;
    public float Ai064DesiredYPx => _ai064.Ai1;
    public float Ai064VelocityXPx => _ai064.VelocityXPx;
    public float Ai064VelocityYPx => _ai064.VelocityYPx;
    public float Ai064Scale => _ai064.Scale;
    public int Ai064Direction => _ai064.Direction;
    public int Ai064LocalAi0 => _ai064.LocalAi0;
    public int Ai064LocalAi1 => _ai064.LocalAi1;
    public int Ai064LocalAi2 => _ai064.LocalAi2;
    public int Ai064LocalAi3 => _ai064.LocalAi3;
    public float Ai064RotationRadians => _ai064.RotationRadians;
    public bool Ai064LightEmitting => _ai064.LightComputed;
    public float Ai064LightR => _ai064.LightR;
    public float Ai064LightG => _ai064.LightG;
    public float Ai064LightB => _ai064.LightB;
    public int Ai064TicksProcessed { get; private set; }
    public int Ai064LastAvoidCount { get; private set; }
    public bool Ai064LightNodeVisible =>
        _ai064Light != null && _ai064Light.Visible &&
        GodotObject.IsInstanceValid(_ai064Light);

    public void SetAi064StateForTest(int localAi0, int localAi1, int localAi2,
        int localAi3, float desiredXPx, float desiredYPx, float scale,
        int direction, float velocityXPx, float velocityYPx)
    {
        _ai064.LocalAi0 = localAi0;
        _ai064.LocalAi1 = localAi1;
        _ai064.LocalAi2 = localAi2;
        _ai064.LocalAi3 = localAi3;
        _ai064.Ai0 = desiredXPx;
        _ai064.Ai1 = desiredYPx;
        _ai064.Scale = scale;
        _ai064.Direction = direction == 0 ? 1 : direction;
        _ai064.VelocityXPx = velocityXPx;
        _ai064.VelocityYPx = velocityYPx;
        _ai064.CollideX = false;
        _ai064.CollideY = false;
        _ai064.RotationRadians = 0f;
    }

    public void AdvanceAi064ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi064RuntimeTick();
    }

    private void InitializeAi064Runtime()
    {
        _isAi064 = true;
        float px = Ai024Pixel;
        _ai064 = InitialAi064State(
            GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai064Z = GlobalPosition.Z;
        _ai064Initialized = true;
    }

    private OmniLight3D EnsureAi064Light()
    {
        if (_ai064Light != null && GodotObject.IsInstanceValid(_ai064Light))
            return _ai064Light;
        _ai064Light = new OmniLight3D
        {
            Name = "Ai064Glow",
            Position = Vector3.Zero,
            LightColor = Colors.White,
            LightEnergy = 1f,
            OmniRange = 2.5f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_ai064Light);
        return _ai064Light;
    }

    private void StepAi064RuntimeTick()
    {
        if (IsDead) return;
        int npcId = Ai064NpcId(TypeId);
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
        bool targetAlive = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        _ai064.PositionXPx = GlobalPosition.X / px;
        _ai064.PositionYPx = -GlobalPosition.Y / px;
        float targetCenterX = targetAlive ? target!.GlobalPosition.X / px : 0f;
        float targetCenterY = targetAlive ? -target!.GlobalPosition.Y / px : 0f;
        var ctx = new Ai064Context
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = targetCenterX,
            TargetTopYPx = targetCenterY - Ai024PlayerHeightPx * 0.5f,
            IsDay = main != null && !main.IsNight,
            BelowSurfacePlus10 = false,
            NearWorldLeft = false,
            NearWorldRight = false,
            NearWorldTop = false,
            NearWorldBottom = false,
            DownBlockedTiles4 = 0,
            SolidBelow30 = false,
            AvoidCount = 0,
            AvoidSumX = 0f,
            AvoidSumY = 0f,
        };
        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            float surface = BiomeDetector.GetSurfaceHeight(local.X, local.Z);
            ctx.BelowSurfacePlus10 = local.Y < surface - 10f;
            if (npcId == Ai064Shimmerfly)
            {
                ctx.NearWorldLeft = local.X < WorldPlan.MinWorldX + 40;
                ctx.NearWorldRight = local.X > WorldPlan.MaxWorldX - 40;
                ctx.NearWorldTop = local.Y > WorldPlan.SkyCeilingY - 40;
                ctx.NearWorldBottom = local.Y < WorldPlan.MinWorldY + 40;
            }
            if (npcId != Ai064Shimmerfly)
            {
                // Query both scans every tick: the smoothed velocity inside
                // StepAi064State can change sign and then selects which scan
                // vanilla reads this tick.
                QueryAi064DownColumn(main, local, true, true,
                    out int blocked4, out bool solid30);
                ctx.DownBlockedTiles4 = blocked4;
                ctx.SolidBelow30 = solid30;
            }
        }
        if (npcId == Ai064Shimmerfly)
        {
            QueryAi064Avoidance(main, px,
                out int count, out float sumX, out float sumY);
            ctx.AvoidCount = count;
            ctx.AvoidSumX = sumX;
            ctx.AvoidSumY = sumY;
            Ai064LastAvoidCount = count;
        }
        int Next(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        var step = StepAi064State(_ai064, npcId, ctx, Next);
        _ai064 = step;
        Ai064TicksProcessed++;

        // Apply exact pixel velocity and collide with solid voxels unless 677
        // (NPC.noTileCollide = true).
        bool noTileCollide = npcId == Ai064Shimmerfly;
        float w = Ai064WidthPx(npcId);
        float h = Ai064HeightPx(npcId);
        ResolveAi064Movement(main, noTileCollide, w, h);
        _ai064.PositionXPx = GlobalPosition.X / px;
        _ai064.PositionYPx = -GlobalPosition.Y / px;

        var light = EnsureAi064Light();
        if (_ai064.LightComputed && !noTileCollide)
        {
            light.Visible = true;
            light.LightColor = new Color(_ai064.LightR, _ai064.LightG,
                _ai064.LightB);
        }
        else
        {
            light.Visible = false;
        }
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai064.VelocityXPx) > 0.01f)
            _heading = new Vector3(_ai064.Direction, 0f, 0f);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _bobPhase += (1f / 60f) * 2.4f;
            Update3dAnimation(1f / 60f);
            _model3d.Scale *= _ai064.Scale > 0f ? _ai064.Scale : 1f;
            if (npcId == Ai064Shimmerfly)
            {
                Vector3 rot = _model3d.Rotation;
                rot.Z = _ai064.RotationRadians;
                _model3d.Rotation = rot;
            }
        }
    }

    private void AdvanceAi064Runtime(float delta)
    {
        if (!_ai064Initialized) return;
        _ai064TickAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai064TickAccumulator);
        _ai064TickAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi064RuntimeTick();
    }

    private static void QueryAi064DownColumn(Main main, Vector3 localCenter,
        bool scanDown4, bool scanDown30, out int blocked4, out bool solid30)
    {
        blocked4 = 0;
        solid30 = false;
        var terrain = main.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        int tileX = Mathf.FloorToInt(localCenter.X);
        int tileY = Mathf.FloorToInt(localCenter.Y);
        int tileZ = Mathf.FloorToInt(localCenter.Z);
        var fluids = main.FluidSystem;
        if (scanDown4)
        {
            for (int i = 0; i < 4; i++)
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
                    blocked4++;
            }
        }
        if (scanDown30)
        {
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
    }

    private void QueryAi064Avoidance(Main? main, float px,
        out int count, out float sumX, out float sumY)
    {
        count = 0;
        sumX = 0f;
        sumY = 0f;
        Vector3 self = GlobalPosition;
        float enemyRadius = 100f * px;
        if (main != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not Enemy enemy || enemy.IsDead ||
                    enemy.IsQueuedForDeletion() || enemy.ContactDamage <= 0)
                    continue;
                Vector3 delta = self - enemy.GlobalPosition;
                if (delta.Length() > enemyRadius) continue;
                sumX += ScreenDirX(delta);
                sumY += ScreenDirY(delta);
                count++;
            }
        }
        float playerRadius = 150f * px;
        foreach (Node node in GetTree().GetNodesInGroup("player"))
        {
            if (node is not Player player || player.IsDead ||
                player.IsQueuedForDeletion()) continue;
            Vector3 delta = self - player.GlobalPosition;
            if (delta.Length() > playerRadius) continue;
            sumX += ScreenDirX(delta);
            sumY += ScreenDirY(delta);
            count++;
        }
    }

    private static float ScreenDirX(Vector3 delta) =>
        delta.LengthSquared() > 0.000001f ? delta.Normalized().X : 0f;

    private static float ScreenDirY(Vector3 delta) =>
        delta.LengthSquared() > 0.000001f ? -delta.Normalized().Y : 0f;

    private void ResolveAi064Movement(Main? main, bool noTileCollide,
        float widthPx, float heightPx)
    {
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai064.VelocityXPx * px;
        float stepY = -_ai064.VelocityYPx * px;
        if (!noTileCollide && Mathf.Abs(stepX) > 1e-7f &&
            Ai064BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f),
                widthPx, heightPx))
        {
            hitX = true;
            _ai064.VelocityXPx = 0f;
        }
        else
        {
            pos += new Vector3(stepX, 0f, 0f);
        }
        if (!noTileCollide && Mathf.Abs(stepY) > 1e-7f &&
            Ai064BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f),
                widthPx, heightPx))
        {
            hitY = true;
            _ai064.VelocityYPx = 0f;
        }
        else
        {
            pos += new Vector3(0f, stepY, 0f);
        }
        pos.Z = _ai064Z;
        GlobalPosition = pos;
        _ai064.CollideX = hitX;
        _ai064.CollideY = hitY;
    }

    private static bool Ai064BoxHitsSolid(Main? main, Vector3 worldCenter,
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
