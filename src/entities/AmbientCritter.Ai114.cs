using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_114_Dragonflies (NPC.cs 40454-40602) for Black/Blue/Green/
/// Orange/Red/Yellow/Gold Dragonfly 595-601. Pure state uses screen pixels
/// (X right, Y down). localAI[0] initializes home ai[2]/ai[3] to the center
/// and velocity=(NextVector2Circular(5,3)+NextVector2CircularEdge(5,3))*.4.
/// ai[0] mode 0 damps velocity .94 and after 60+Next(60) ticks steers back to
/// home (<=16 random circular, <=96 normalized*1 + circular(1,.5), >96 *3).
/// Mode 1 lasts 4 ticks (200 if home distance >112), scans 3 downward tiles
/// solid/liquid (velocity.Y*=.9 then -.2 per hit) and 30 solid rows for
/// upward velocity. Wet forces velocity.Y=-3. localAI[1] 15-tick avoidance
/// scans hostile enemies <=100px and players <=150px, adds averaged
/// DirectionFrom*2 (cap16) and retargets home 10px past center; otherwise
/// at home <16px picks Next(30 or 4 cattail) and relocates to a cattail or
/// ground column target (m -= Next(3,6)).
/// </summary>
public partial class AmbientCritter
{
    public const int Ai114FirstDragonfly = 595;
    public const int Ai114LastDragonfly = 601;
    public const float Ai114Damp = 0.94f;
    public const int Ai114RandomHomeTimerMin = 60;
    public const int Ai114RandomHomeTimerMaxExclusive = 60;
    public const float Ai114HomeNearPx = 16f;
    public const float Ai114HomeSteerPx = 96f;
    public const float Ai114HomeLongPx = 112f;
    public const int Ai114Mode1Ticks = 4;
    public const int Ai114Mode1FarTicks = 200;
    public const int Ai114AvoidanceCooldown = 15;
    public const float Ai114AvoidanceEnemyPx = 100f;
    public const float Ai114AvoidancePlayerPx = 150f;
    public const float Ai114AvoidanceScale = 2f;
    public const float Ai114MaxAvoidSpeedPx = 16f;
    public const int Ai114CattailTileId = 519;
    public const int Ai114CattailScan = 30;
    public const int Ai114DefaultScan = 4;
    public const int Ai114GroundDropMin = 3;
    public const int Ai114GroundDropMaxExclusive = 6;

    public struct Ai114State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public int LocalAi0;
        public int LocalAi1;
        public int Direction;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool CollideX;
        public bool CollideY;
    }

    public struct Ai114Context
    {
        public int DownBlocked3SolidLiquid;
        public bool SolidBelow30;
        public bool Wet;
        public int AvoidCount;
        public float AvoidSumX;
        public float AvoidSumY;
        public bool HomeTileIsCattail;
        public bool CattailFound;
        public int CattailTileX;
        public int CattailTileY;
        public bool GroundFound;
        public int GroundColumnTileX;
        public int GroundStopTileY;
    }

    public static bool IsAi114NpcId(int npcId) =>
        npcId >= Ai114FirstDragonfly && npcId <= Ai114LastDragonfly;

    public static bool IsAi114Type(string typeId) => typeId switch
    {
        "BlackDragonfly" => true,
        "BlueDragonfly" => true,
        "GreenDragonfly" => true,
        "OrangeDragonfly" => true,
        "RedDragonfly" => true,
        "YellowDragonfly" => true,
        "GoldDragonfly" => true,
        _ => false,
    };

    public static int Ai114NpcId(string typeId) => typeId switch
    {
        "BlackDragonfly" => 595,
        "BlueDragonfly" => 596,
        "GreenDragonfly" => 597,
        "OrangeDragonfly" => 598,
        "RedDragonfly" => 599,
        "YellowDragonfly" => 600,
        "GoldDragonfly" => 601,
        _ => 0,
    };

    public static Ai114State InitialAi114State(float centerXPx,
        float centerYPx) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Direction = 1,
        };

    private static Vector2 Ai114Circular(float halfWidth, float halfHeight,
        Func<float> nextFloat)
    {
        float angle = nextFloat() * (MathF.PI * 2f);
        float mag = nextFloat();
        return new Vector2(MathF.Cos(angle) * halfWidth * mag,
            MathF.Sin(angle) * halfHeight * mag);
    }

    private static Vector2 Ai114CircularEdge(float halfWidth,
        float halfHeight, Func<float> nextFloat)
    {
        float angle = nextFloat() * (MathF.PI * 2f);
        return new Vector2(MathF.Cos(angle) * halfWidth,
            MathF.Sin(angle) * halfHeight);
    }

    public static Ai114State StepAi114State(Ai114State state,
        in Ai114Context ctx, Func<int, int, int> nextInt,
        Func<float> nextFloat)
    {
        if (state.LocalAi0 == 0)
        {
            state.LocalAi0 = 1;
            state.Ai2 = state.PositionXPx;
            state.Ai3 = state.PositionYPx;
            Vector2 v = Ai114Circular(5f, 3f, nextFloat) +
                Ai114CircularEdge(5f, 3f, nextFloat);
            state.VelocityXPx = v.X * 0.4f;
            state.VelocityYPx = v.Y * 0.4f;
            state.Ai1 = 0f;
            state.Ai0 = 1f;
        }

        if ((int)state.Ai0 == 0)
        {
            state.VelocityXPx *= Ai114Damp;
            state.VelocityYPx *= Ai114Damp;
            state.Ai1 += 1f;
            if (state.Ai1 >= 60 + nextInt(0, 60))
            {
                float homeDx = state.Ai2 - state.PositionXPx;
                float homeDy = state.Ai3 - state.PositionYPx;
                float homeDist = MathF.Sqrt(homeDx * homeDx + homeDy * homeDy);
                if (homeDist > Ai114HomeSteerPx)
                {
                    if (homeDist > 0.0001f)
                    {
                        float k = 3f / homeDist;
                        state.VelocityXPx = homeDx * k;
                        state.VelocityYPx = homeDy * k;
                    }
                    else
                    {
                        state.VelocityXPx = 0f;
                        state.VelocityYPx = 0f;
                    }
                }
                else if (homeDist > Ai114HomeNearPx)
                {
                    float inv = homeDist > 0.0001f ? 1f / homeDist : 0f;
                    Vector2 rnd = Ai114Circular(1f, 0.5f, nextFloat);
                    state.VelocityXPx = homeDx * inv + rnd.X;
                    state.VelocityYPx = homeDy * inv + rnd.Y;
                }
                else
                {
                    Vector2 v = Ai114Circular(5f, 3f, nextFloat) +
                        Ai114CircularEdge(5f, 3f, nextFloat);
                    state.VelocityXPx = v.X * 0.4f;
                    state.VelocityYPx = v.Y * 0.4f;
                }
                state.Ai1 = 0f;
                state.Ai0 = 1f;
            }
        }
        else if ((int)state.Ai0 == 1)
        {
            float homeDx = state.Ai2 - state.PositionXPx;
            float homeDy = state.Ai3 - state.PositionYPx;
            float homeDist = MathF.Sqrt(homeDx * homeDx + homeDy * homeDy);
            int duration = homeDist > Ai114HomeLongPx
                ? Ai114Mode1FarTicks : Ai114Mode1Ticks;
            state.Ai1 += 1f;
            if (state.Ai1 >= duration)
            {
                state.Ai1 = 0f;
                state.Ai0 = 0f;
            }

            int hits = Math.Clamp(ctx.DownBlocked3SolidLiquid, 0, 3);
            for (int i = 0; i < hits; i++)
            {
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx *= 0.9f;
                state.VelocityYPx -= 0.2f;
            }
            if (state.VelocityYPx < 0f && !ctx.SolidBelow30)
            {
                if (state.VelocityYPx < 0f)
                    state.VelocityYPx *= 0.9f;
            }
        }

        if (state.VelocityXPx != 0f)
            state.Direction = state.VelocityXPx > 0f ? 1 : -1;
        if (ctx.Wet)
            state.VelocityYPx = -3f;

        if (state.LocalAi1 > 0)
        {
            state.LocalAi1 -= 1;
            return state;
        }
        state.LocalAi1 = Ai114AvoidanceCooldown;
        if (ctx.AvoidCount > 0)
        {
            float zeroX = ctx.AvoidSumX / ctx.AvoidCount * Ai114AvoidanceScale;
            float zeroY = ctx.AvoidSumY / ctx.AvoidCount * Ai114AvoidanceScale;
            state.VelocityXPx += zeroX;
            state.VelocityYPx += zeroY;
            float len = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
                state.VelocityYPx * state.VelocityYPx);
            if (len > Ai114MaxAvoidSpeedPx)
            {
                float k = Ai114MaxAvoidSpeedPx / len;
                state.VelocityXPx *= k;
                state.VelocityYPx *= k;
            }
            state.Ai1 = -10f;
            state.Ai0 = 1f;
            state.Ai2 = state.PositionXPx + zeroX * 10f;
            state.Ai3 = state.PositionYPx + zeroY * 10f;
        }
        else
        {
            float homeDx = state.Ai2 - state.PositionXPx;
            float homeDy = state.Ai3 - state.PositionYPx;
            if (homeDx * homeDx + homeDy * homeDy >=
                Ai114HomeNearPx * Ai114HomeNearPx)
                return state;
            int maxValue = ctx.HomeTileIsCattail
                ? Ai114CattailScan : Ai114DefaultScan;
            if (nextInt(0, maxValue) != 0)
                return state;
            if (ctx.CattailFound)
            {
                state.Ai2 = ctx.CattailTileX * 16f;
                state.Ai3 = ctx.CattailTileY * 16f;
                return state;
            }
            if (ctx.GroundFound)
            {
                int m = ctx.GroundStopTileY - nextInt(
                    Ai114GroundDropMin, Ai114GroundDropMaxExclusive);
                state.Ai2 = ctx.GroundColumnTileX * 16f;
                state.Ai3 = m * 16f;
            }
        }
        return state;
    }

    private bool _isAi114;
    private Ai114State _ai114;
    private float _ai114Accumulator;
    private float _ai114Z;
    private bool _ai114Initialized;

    public bool IsAi114ForTest => _isAi114;
    public float Ai114Mode => _ai114.Ai0;
    public float Ai114Timer => _ai114.Ai1;
    public float Ai114HomeXPx => _ai114.Ai2;
    public float Ai114HomeYPx => _ai114.Ai3;
    public int Ai114LocalAi0 => _ai114.LocalAi0;
    public int Ai114LocalAi1 => _ai114.LocalAi1;
    public int Ai114Direction => _ai114.Direction;
    public float Ai114VelocityXPx => _ai114.VelocityXPx;
    public float Ai114VelocityYPx => _ai114.VelocityYPx;
    public int Ai114TicksProcessed { get; private set; }
    public int Ai114LastAvoidCount { get; private set; }

    public void SetAi114StateForTest(float mode, float timer, float homeX,
        float homeY, int localAi0, int localAi1, int direction, float vx,
        float vy, bool collideX)
    {
        _ai114.Ai0 = mode;
        _ai114.Ai1 = timer;
        _ai114.Ai2 = homeX;
        _ai114.Ai3 = homeY;
        _ai114.LocalAi0 = localAi0;
        _ai114.LocalAi1 = localAi1;
        _ai114.Direction = direction;
        _ai114.VelocityXPx = vx;
        _ai114.VelocityYPx = vy;
        _ai114.CollideX = collideX;
        _ai114.CollideY = false;
    }

    public void AdvanceAi114ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi114RuntimeTick();
    }

    private void InitializeAi114Runtime()
    {
        _isAi114 = true;
        float px = Ai024Pixel;
        _ai114 = InitialAi114State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai114Z = GlobalPosition.Z;
        _ai114Initialized = true;
    }

    private void StepAi114RuntimeTick()
    {
        if (IsDead) return;
        if (!IsAi114Type(TypeId)) return;
        float px = Ai024Pixel;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        _ai114.PositionXPx = GlobalPosition.X / px;
        _ai114.PositionYPx = -GlobalPosition.Y / px;
        var ctx = new Ai114Context
        {
            Wet = IsWet(),
            HomeTileIsCattail = false,
            CattailFound = false,
            GroundFound = false,
        };
        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            QueryAi114DownColumns(main, local, out int blocked3,
                out bool solid30);
            ctx.DownBlocked3SolidLiquid = blocked3;
            ctx.SolidBelow30 = solid30;
            float homeDx = _ai114.Ai2 - _ai114.PositionXPx;
            float homeDy = _ai114.Ai3 - _ai114.PositionYPx;
            if (homeDx * homeDx + homeDy * homeDy <
                Ai114HomeNearPx * Ai114HomeNearPx)
            {
                QueryAi114Ground(main, local, _ai114.PositionYPx,
                    out bool groundFound, out int columnTileX,
                    out int stopTileY);
                ctx.GroundFound = groundFound;
                ctx.GroundColumnTileX = columnTileX;
                ctx.GroundStopTileY = stopTileY;
            }
        }
        QueryAi114Avoidance(main, px, out int avoidCount,
            out float avoidSumX, out float avoidSumY);
        ctx.AvoidCount = avoidCount;
        ctx.AvoidSumX = avoidSumX;
        ctx.AvoidSumY = avoidSumY;
        Ai114LastAvoidCount = avoidCount;

        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        float NextFloat() => GD.Randf();
        _ai114 = StepAi114State(_ai114, ctx, NextInt, NextFloat);
        Ai114TicksProcessed++;
        ResolveAi114Movement(main);
        _ai114.PositionXPx = GlobalPosition.X / px;
        _ai114.PositionYPx = -GlobalPosition.Y / px;
        Velocity = Vector3.Zero;
        if (Mathf.Abs(_ai114.VelocityXPx) > 0.01f)
            _heading = new Vector3(Mathf.Sign(_ai114.VelocityXPx), 0f, 0f);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _bobPhase += (1f / 60f) * 2.4f;
            Update3dAnimation(1f / 60f);
        }
    }

    private void AdvanceAi114Runtime(float delta)
    {
        if (!_ai114Initialized) return;
        _ai114Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai114Accumulator);
        _ai114Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi114RuntimeTick();
    }

    private static void QueryAi114DownColumns(Main main, Vector3 localCenter,
        out int blocked3SolidLiquid, out bool solid30)
    {
        blocked3SolidLiquid = 0;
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
            if (fluids != null && !Blocks.IsSolidModel(model))
            {
                Vector3 world = new(
                    (tileX + 0.5f) * Constants.BlockSize,
                    (y + 0.5f) * Constants.BlockSize,
                    (tileZ + 0.5f) * Constants.BlockSize);
                liquid = fluids.GetFluidAt(world) != FluidType.None;
            }
            if (Blocks.IsSolidModel(model) || liquid)
                blocked3SolidLiquid++;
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

    private static void QueryAi114Ground(Main main, Vector3 localCenter,
        float centerScreenYPx, out bool found, out int columnTileX,
        out int stopScreenTileY)
    {
        found = false;
        columnTileX = (int)(localCenter.X);
        stopScreenTileY = 0;
        int centerScreenTileY = (int)(centerScreenYPx / 16f);
        int tileX = Mathf.FloorToInt(localCenter.X);
        int tileZ = Mathf.FloorToInt(localCenter.Z);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        for (int i = 0; i < 300; i++)
        {
            int screenTileY = centerScreenTileY + i;
            int localTileY = -(screenTileY + 1);
            int model = (int)tool.GetVoxel(new Vector3I(tileX, localTileY,
                tileZ));
            if (Blocks.IsSolidModel(model))
            {
                found = true;
                stopScreenTileY = screenTileY;
                return;
            }
        }
    }

    private void QueryAi114Avoidance(Main? main, float px, out int count,
        out float sumX, out float sumY)
    {
        count = 0;
        sumX = 0f;
        sumY = 0f;
        Vector3 self = GlobalPosition;
        if (main != null)
        {
            float enemyRadius = Ai114AvoidanceEnemyPx * px;
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not enemies.Enemy enemy || enemy.IsDead ||
                    enemy.IsQueuedForDeletion() || enemy.ContactDamage <= 0)
                    continue;
                Vector3 delta = self - enemy.GlobalPosition;
                if (delta.Length() > enemyRadius) continue;
                if (delta.LengthSquared() > 0.000001f)
                {
                    Vector3 n = delta.Normalized();
                    sumX += n.X;
                    sumY += -n.Y;
                }
                count++;
            }
        }
        float playerRadius = Ai114AvoidancePlayerPx * px;
        foreach (Node node in GetTree().GetNodesInGroup("player"))
        {
            if (node is not Player player || player.IsDead ||
                player.IsQueuedForDeletion()) continue;
            Vector3 delta = self - player.GlobalPosition;
            if (delta.Length() > playerRadius) continue;
            if (delta.LengthSquared() > 0.000001f)
            {
                Vector3 n = delta.Normalized();
                sumX += n.X;
                sumY += -n.Y;
            }
            count++;
        }
    }

    private void ResolveAi114Movement(Main? main)
    {
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai114.VelocityXPx * px;
        float stepY = -_ai114.VelocityYPx * px;
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai114BoxHitsSolid(main, pos + new Vector3(stepX, 0f, 0f)))
        {
            hitX = true;
            _ai114.VelocityXPx = 0f;
        }
        else
        {
            pos.X += stepX;
        }
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai114BoxHitsSolid(main, pos + new Vector3(0f, stepY, 0f)))
        {
            hitY = true;
            _ai114.VelocityYPx = 0f;
        }
        else
        {
            pos.Y += stepY;
        }
        pos.Z = _ai114Z;
        GlobalPosition = pos;
        _ai114.CollideX = hitX;
        _ai114.CollideY = hitY;
    }

    private static bool Ai114BoxHitsSolid(Main? main, Vector3 worldCenter)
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
