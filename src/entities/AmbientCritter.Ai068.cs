using System;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_068 (NPC.cs 29196-29400) for the flying waterfowl forms
/// Duck2 363, DuckWhite2 365, Seagull2 603 and Grebe2 609.
/// Pure state uses screen pixels (X right, Y down). The runtime maps screen X
/// to world X and screen Y to -world Y with fixed Z.
///
/// ai[0] 0 = swimming / waterline hover; dry ground triggers flight (direction
/// flips). ai[0] 1 = flight: ai[1] advances to 300 landing ticks, while 15-tile
/// column scans and ±0.1/±0.2 vertical steering maintain altitude. Collisions
/// rebound with -0.5 oldVelocity and a minimum 2 px (X) / 1 px (Y) bounce.
/// BirdThatCanPoop spawns Projectile 1080 while flying. On landing dry after
/// 300 ticks it transforms back to type - 1 with ai[2] = 200..399.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai068Duck2 = 363;
    public const int Ai068DuckWhite2 = 365;
    public const int Ai068Seagull2 = 603;
    public const int Ai068Grebe2 = 609;
    public const int Ai068Duck = 362;
    public const int Ai068DuckWhite = 364;
    public const int Ai068Seagull = 602;
    public const int Ai068Grebe = 608;

    public const float Ai068WidthPx = 28f;
    public const float Ai068HeightPx = 22f;
    public const float Ai068GravityPx = 0.3f;
    public const float Ai068MaxFallPx = 10f;
    public const float Ai068SwimSteerPx = 2f;
    public const float Ai068SwimSmooth = 20f;
    public const float Ai068SwimBobPx = 0.1f;
    public const float Ai068SwimMaxRisePx = 8f;
    public const float Ai068WaterlineOffsetPx = 6f;
    public const float Ai068TakeoffImpulsePx = 6f;
    public const int Ai068LandingTicks = 300;
    public const float Ai068FlightAccelPx = 0.1f;
    public const float Ai068FlightDecelPx = 0.05f;
    public const float Ai068MaxHorizontalSpeedPx = 3f;
    public const float Ai068MaxRisePx = 4f;
    public const float Ai068MaxFallSpeedPx = 3f;
    public const float Ai068BounceFactor = -0.5f;
    public const float Ai068MinBounceX = 2f;
    public const float Ai068MinBounceY = 1f;
    public const float Ai068LandingDampX = 0.98f;
    public const float Ai068LandingDownPx = 0.1f;
    public const float Ai068LandingMaxDownPx = 2f;
    public const int Ai068ColumnScanTiles = 15;
    public const int Ai068ColumnNearTiles = 5;
    public const float Ai068ColumnScanLiftPx = 0.1f;
    public const float Ai068ColumnNearLiftPx = 0.2f;
    public const float Ai068ExpandedRectRingPx = 100f;
    public const float Ai068PlayerWidthPx = 20f;
    public const float Ai068PlayerHeightPx = 42f;
    public const int Ai068PoopProjectileId = 1080;
    public const int Ai068TransformAi2Min = 200;
    public const int Ai068TransformAi2MaxExclusive = 400;

    public struct Ai068State
    {
        public float PositionXPx;
        public float PositionYPx;
        public int Ai0;
        public float Ai1;
        public int LocalAi3;
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public float OldVelocityXPx;
        public float OldVelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public bool Wet;
        public bool NoGravity;
        public bool SpawnsDropping;
        public bool TransformsToGround;
        public float TransformAi2;
    }

    public struct Ai068Context
    {
        public bool TargetAlive;
        public bool PlayerDead;
        public bool Wet;
        public bool LifeBelowMax;
        public bool InsidePlayer100Rect;
        public bool PoopCondition;
        public bool PoopRollSuccess;
        public bool InWorldWaterScan;
        public bool ScanOutOfWorldBounds;
        public bool ScanCenterSolid;
        public bool ScanTopSolid;
        public bool ScanBottomSolid;
        public bool ScanBottomLiquid;
        public int LiquidAbove;
        public int LiquidCenter;
        public int LiquidBelow;
        public bool HasWaterSurface;
        public float WaterSurfaceYPx;
        public bool ColumnBlocked;
        public bool ColumnNearBlocked;
    }

    public static bool IsAi068NpcId(int npcId) =>
        npcId is Ai068Duck2 or Ai068DuckWhite2 or Ai068Seagull2 or Ai068Grebe2;

    public static bool IsAi068Type(string typeId) => typeId is
        "Duck2" or "DuckWhite2" or "Seagull2" or "Grebe2";

    public static int Ai068NpcId(string typeId) => typeId switch
    {
        "Duck2" => Ai068Duck2,
        "DuckWhite2" => Ai068DuckWhite2,
        "Seagull2" => Ai068Seagull2,
        "Grebe2" => Ai068Grebe2,
        _ => 0,
    };

    public static string Ai068TypeForNpcId(int npcId) => npcId switch
    {
        Ai068Duck2 => "Duck2",
        Ai068DuckWhite2 => "DuckWhite2",
        Ai068Seagull2 => "Seagull2",
        Ai068Grebe2 => "Grebe2",
        _ => string.Empty,
    };

    public static int Ai068GroundNpcId(int npcId) => npcId switch
    {
        Ai068Duck2 => Ai068Duck,
        Ai068DuckWhite2 => Ai068DuckWhite,
        Ai068Seagull2 => Ai068Seagull,
        Ai068Grebe2 => Ai068Grebe,
        _ => 0,
    };

    public static string Ai068GroundType(int npcId) => Ai068GroundNpcId(npcId) switch
    {
        Ai068Duck => "Duck",
        Ai068DuckWhite => "DuckWhite",
        Ai068Seagull => "Seagull",
        Ai068Grebe => "Grebe",
        _ => string.Empty,
    };

    public static bool IsAi068BirdThatCanPoop(int npcId) => IsAi068NpcId(npcId);

    public static Ai068State InitialAi068State(float centerXPx,
        float centerYPx, int direction = 1) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai0 = 0,
            Ai1 = 0f,
            LocalAi3 = 0,
            Direction = direction == 0 ? 1 : direction,
            SpriteDirection = direction == 0 ? 1 : direction,
            NoGravity = true,
        };

    private static float Ai068TargetWaterlineYPx(Ai068State state,
        in Ai068Context ctx)
    {
        float surfaceY = state.PositionYPx + Ai068HeightPx * 0.5f;
        if (ctx.HasWaterSurface)
        {
            surfaceY = ctx.WaterSurfaceYPx;
        }
        else
        {
            int centerTileY = (int)MathF.Floor(state.PositionYPx / 16f);
            if (ctx.LiquidAbove > 0)
                surfaceY = centerTileY * 16f - ctx.LiquidAbove / 16f;
            else if (ctx.LiquidCenter > 0)
                surfaceY = (centerTileY + 1) * 16f - ctx.LiquidCenter / 16f;
            else if (ctx.LiquidBelow > 0)
                surfaceY = (centerTileY + 2) * 16f - ctx.LiquidBelow / 16f;
        }
        return surfaceY - Ai068WaterlineOffsetPx;
    }

    public static Ai068State StepAi068State(Ai068State state, int npcId,
        in Ai068Context ctx, Func<int, int, int> nextInt)
    {
        state.SpawnsDropping = false;
        state.TransformsToGround = false;
        state.TransformAi2 = 0f;

        if (state.Ai0 == 1 && IsAi068BirdThatCanPoop(npcId) &&
            state.LocalAi3 == 0 && ctx.PoopCondition &&
            ctx.PoopRollSuccess)
        {
            state.LocalAi3 = 1;
            state.SpawnsDropping = true;
        }

        state.NoGravity = true;
        if (state.Ai0 == 0)
        {
            state.NoGravity = false;
            if (ctx.Wet && ctx.InWorldWaterScan)
            {
                state.VelocityXPx = (state.VelocityXPx * 19f +
                    Ai068SwimSteerPx * state.Direction) / Ai068SwimSmooth;
                if (ctx.ScanOutOfWorldBounds || ctx.ScanCenterSolid ||
                    ctx.ScanTopSolid || ctx.ScanBottomSolid ||
                    !ctx.ScanBottomLiquid)
                    state.Direction *= -1;
                state.SpriteDirection = state.Direction;
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx *= 0.5f;
                state.NoGravity = true;
                float waterlineY = Ai068TargetWaterlineYPx(state, ctx);
                if (state.PositionYPx > waterlineY)
                {
                    state.VelocityYPx -= Ai068SwimBobPx;
                    if (state.VelocityYPx < -Ai068SwimMaxRisePx)
                        state.VelocityYPx = -Ai068SwimMaxRisePx;
                    if (state.PositionYPx + state.VelocityYPx < waterlineY)
                        state.VelocityYPx = waterlineY - state.PositionYPx;
                }
                else
                {
                    state.VelocityYPx = waterlineY - state.PositionYPx;
                }
            }

            if (!ctx.Wet)
            {
                state.Ai0 = 1;
                state.Direction = -state.Direction;
                state.SpriteDirection = state.Direction;
                return state;
            }

            if (ctx.InsidePlayer100Rect || ctx.LifeBelowMax)
            {
                state.Ai0 = 1;
                state.VelocityYPx -= Ai068TakeoffImpulsePx;
                state.Direction = -state.Direction;
                state.SpriteDirection = state.Direction;
            }
        }
        else
        {
            if (ctx.PlayerDead)
                return state;

            state.Ai1 += 1f;
            bool landing = state.Ai1 >= Ai068LandingTicks;
            if (landing)
            {
                if (state.VelocityYPx == 0f || state.CollideY || ctx.Wet)
                {
                    state.VelocityXPx = 0f;
                    state.VelocityYPx = 0f;
                    state.Ai0 = 0;
                    state.Ai1 = 0f;
                    if (!ctx.Wet)
                    {
                        state.TransformsToGround = true;
                        state.TransformAi2 = Ai068TransformAi2Min +
                            nextInt(0, Ai068TransformAi2MaxExclusive -
                                Ai068TransformAi2Min);
                    }
                }
                else
                {
                    state.VelocityXPx *= Ai068LandingDampX;
                    state.VelocityYPx += Ai068LandingDownPx;
                    if (state.VelocityYPx > Ai068LandingMaxDownPx)
                        state.VelocityYPx = Ai068LandingMaxDownPx;
                }
                state.CollideX = false;
                state.CollideY = false;
                return state;
            }

            if (state.CollideX)
            {
                state.Direction *= -1;
                state.SpriteDirection = state.Direction;
                state.VelocityXPx = state.OldVelocityXPx * Ai068BounceFactor;
                if (state.Direction == -1 && state.VelocityXPx > 0f &&
                    state.VelocityXPx < Ai068MinBounceX)
                    state.VelocityXPx = Ai068MinBounceX;
                if (state.Direction == 1 && state.VelocityXPx < 0f &&
                    state.VelocityXPx > -Ai068MinBounceX)
                    state.VelocityXPx = -Ai068MinBounceX;
            }

            if (state.CollideY)
            {
                state.VelocityYPx = state.OldVelocityYPx * Ai068BounceFactor;
                if (state.VelocityYPx > 0f && state.VelocityYPx < Ai068MinBounceY)
                    state.VelocityYPx = Ai068MinBounceY;
                if (state.VelocityYPx < 0f && state.VelocityYPx > -Ai068MinBounceY)
                    state.VelocityYPx = -Ai068MinBounceY;
            }

            if (state.Direction == -1 &&
                state.VelocityXPx > -Ai068MaxHorizontalSpeedPx)
            {
                state.VelocityXPx -= Ai068FlightAccelPx;
                if (state.VelocityXPx > Ai068MaxHorizontalSpeedPx)
                    state.VelocityXPx -= Ai068FlightAccelPx;
                else if (state.VelocityXPx > 0f)
                    state.VelocityXPx -= Ai068FlightDecelPx;
                if (state.VelocityXPx < -Ai068MaxHorizontalSpeedPx)
                    state.VelocityXPx = -Ai068MaxHorizontalSpeedPx;
            }
            else if (state.Direction == 1 &&
                state.VelocityXPx < Ai068MaxHorizontalSpeedPx)
            {
                state.VelocityXPx += Ai068FlightAccelPx;
                if (state.VelocityXPx < -Ai068MaxHorizontalSpeedPx)
                    state.VelocityXPx += Ai068FlightAccelPx;
                else if (state.VelocityXPx < 0f)
                    state.VelocityXPx += Ai068FlightDecelPx;
                if (state.VelocityXPx > Ai068MaxHorizontalSpeedPx)
                    state.VelocityXPx = Ai068MaxHorizontalSpeedPx;
            }

            if (!ctx.ColumnBlocked)
                state.VelocityYPx += Ai068ColumnScanLiftPx;
            else
                state.VelocityYPx -= Ai068ColumnScanLiftPx;
            if (ctx.ColumnNearBlocked)
                state.VelocityYPx -= Ai068ColumnNearLiftPx;
            if (state.VelocityYPx > Ai068MaxFallSpeedPx)
                state.VelocityYPx = Ai068MaxFallSpeedPx;
            if (state.VelocityYPx < -Ai068MaxRisePx)
                state.VelocityYPx = -Ai068MaxRisePx;
        }

        state.CollideX = false;
        state.CollideY = false;
        return state;
    }

    /// <summary>NPC.Update gravity after AI when noGravity is false.</summary>
    public static float Ai068ApplyGravity(float velocityYPx)
    {
        velocityYPx += Ai068GravityPx;
        if (velocityYPx > Ai068MaxFallPx)
            velocityYPx = Ai068MaxFallPx;
        return velocityYPx;
    }

    private bool _isAi068;
    private Ai068State _ai068;
    private float _ai068TickAccumulator;
    private float _ai068Z;
    private bool _ai068Initialized;
    private int _ai068PoopRollOverride = -1;

    public bool IsAi068ForTest => _isAi068;
    public int Ai068Ai0 => _ai068.Ai0;
    public float Ai068Ai1 => _ai068.Ai1;
    public int Ai068LocalAi3 => _ai068.LocalAi3;
    public int Ai068Direction => _ai068.Direction;
    public int Ai068SpriteDirection => _ai068.SpriteDirection;
    public float Ai068VelocityXPx => _ai068.VelocityXPx;
    public float Ai068VelocityYPx => _ai068.VelocityYPx;
    public bool Ai068Wet => _ai068.Wet;
    public bool Ai068NoGravity => _ai068.NoGravity;
    public bool Ai068CollideX => _ai068.CollideX;
    public bool Ai068CollideY => _ai068.CollideY;
    public int Ai068PoopShotsSpawned { get; private set; }
    public int Ai068TicksProcessed { get; private set; }
    public int Ai068GroundTransforms { get; private set; }
    public float Ai068LastGroundAi2 { get; private set; }
    public int Ai068PoopRollOverrideForTest
    {
        get => _ai068PoopRollOverride;
        set => _ai068PoopRollOverride = value;
    }

    public void SetAi068PoopRollOverrideForTest(int value) =>
        _ai068PoopRollOverride = value;

    public void SetAi068StateForTest(int ai0, float ai1, int direction,
        float vx, float vy, int localAi3, bool collideX, bool collideY,
        float oldVx, float oldVy)
    {
        _ai068.Ai0 = ai0;
        _ai068.Ai1 = ai1;
        _ai068.Direction = direction == 0 ? 1 : direction;
        _ai068.SpriteDirection = _ai068.Direction;
        _ai068.VelocityXPx = vx;
        _ai068.VelocityYPx = vy;
        _ai068.LocalAi3 = localAi3;
        _ai068.CollideX = collideX;
        _ai068.CollideY = collideY;
        _ai068.OldVelocityXPx = oldVx;
        _ai068.OldVelocityYPx = oldVy;
        _ai068.Ai0 = ai0;
    }

    public void AdvanceAi068ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && _isAi068; i++)
            StepAi068RuntimeTick();
    }

    private void InitializeAi068Runtime()
    {
        _isAi068 = true;
        float px = Ai024Pixel;
        int direction = _heading.X < -0.01f ? -1 : 1;
        _ai068 = InitialAi068State(GlobalPosition.X / px,
            -GlobalPosition.Y / px, direction);
        _ai068Z = GlobalPosition.Z;
        _ai068Initialized = true;
    }

    private void StepAi068RuntimeTick()
    {
        if (IsDead || !_isAi068) return;
        int npcId = Ai068NpcId(TypeId);
        if (npcId == 0) return;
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
        float px = Ai024Pixel;
        const float w = Ai068WidthPx;
        const float h = Ai068HeightPx;
        float cx = GlobalPosition.X / px;
        float cy = -GlobalPosition.Y / px;
        _ai068.PositionXPx = cx;
        _ai068.PositionYPx = cy;

        float playerLeft = 0f, playerRight = 0f, playerTop = 0f, playerBottom = 0f;
        if (targetAlive && target != null)
        {
            float tcx = target.GlobalPosition.X / px;
            float tcy = -target.GlobalPosition.Y / px;
            playerLeft = tcx - Ai068PlayerWidthPx * 0.5f;
            playerRight = tcx + Ai068PlayerWidthPx * 0.5f;
            playerTop = tcy - Ai068PlayerHeightPx * 0.5f;
            playerBottom = tcy + Ai068PlayerHeightPx * 0.5f;
        }
        float birdLeft = cx - w * 0.5f;
        float birdRight = cx + w * 0.5f;
        float birdTop = cy - h * 0.5f;
        float birdBottom = cy + h * 0.5f;
        bool inside100 = targetAlive && Ai024RectsOverlap(
            birdLeft - Ai068ExpandedRectRingPx, birdTop - Ai068ExpandedRectRingPx,
            birdRight + Ai068ExpandedRectRingPx, birdBottom + Ai068ExpandedRectRingPx,
            playerLeft, playerTop, playerRight, playerBottom);
        bool los = targetAlive && target != null &&
            Ai024HasLineOfSight(main, target.GlobalPosition);
        bool poopCondition = targetAlive && target != null &&
            cx >= playerLeft && cx <= playerRight &&
            playerTop > birdBottom && los;

        bool wet = IsWet();
        var ctx = new Ai068Context
        {
            TargetAlive = targetAlive,
            PlayerDead = !targetAlive,
            Wet = wet,
            LifeBelowMax = Health != null && Health.CurrentHealth < Health.MaxHealth,
            InsidePlayer100Rect = inside100,
            PoopCondition = poopCondition,
            PoopRollSuccess = RollAi068PoopLuck(target),
            InWorldWaterScan = false,
            ColumnBlocked = false,
            ColumnNearBlocked = false,
        };

        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            int tileZ = Mathf.FloorToInt(local.Z);
            if (_ai068.Ai0 == 0 && wet)
                QueryAi068WaterScan(main, local, tileZ, h,
                    _ai068.Direction, ref ctx);
            if (_ai068.Ai0 == 0)
                QueryAi068RawLiquids(main, local, tileZ, ref ctx);
            if (_ai068.Ai0 == 1)
                QueryAi068FlightColumn(main, local, tileZ, h,
                    _ai068.Direction, ref ctx);
        }
        if (wet && main != null &&
            QueryAi116118WaterLine(main, GlobalPosition, h,
                out float waterLineYPx))
        {
            ctx.HasWaterSurface = true;
            ctx.WaterSurfaceYPx = waterLineYPx;
        }

        _ai068 = StepAi068State(_ai068, npcId, ctx,
            (min, maxExclusive) => GD.RandRange(min, maxExclusive - 1));
        Ai068TicksProcessed++;

        if (_ai068.SpawnsDropping)
            SpawnAi068Dropping(main, target, targetAlive);
        if (_ai068.TransformsToGround)
        {
            Ai068LastGroundAi2 = _ai068.TransformAi2;
            Ai068GroundTransforms++;
            string groundType = Ai068GroundType(npcId);
            if (!string.IsNullOrEmpty(groundType))
                TransformCritterForm(groundType);
            return;
        }

        if (!_ai068.NoGravity)
            _ai068.VelocityYPx = Ai068ApplyGravity(_ai068.VelocityYPx);
        ResolveAi068Movement(main);
        _ai068.Wet = IsWet();
        _ai068.PositionXPx = GlobalPosition.X / px;
        _ai068.PositionYPx = -GlobalPosition.Y / px;
        Velocity = Vector3.Zero;
        _ai068Z = GlobalPosition.Z;
        if (Mathf.Abs(_ai068.VelocityXPx) > 0.01f ||
            _ai068.Direction != 0)
            _heading = new Vector3(_ai068.Direction, 0f, 0f);
        Update3dAnimation(1f / 60f);
    }

    private void AdvanceAi068Runtime(float delta)
    {
        if (!_ai068Initialized || !_isAi068) return;
        _ai068TickAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai068TickAccumulator);
        _ai068TickAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead && _isAi068; i++)
            StepAi068RuntimeTick();
    }

    private void QueryAi068WaterScan(Main main, Vector3 local, int tileZ,
        float heightPx, int direction, ref Ai068Context ctx)
    {
        ctx.InWorldWaterScan = true;
        int aheadTileX = Mathf.FloorToInt(local.X +
            ((Ai068WidthPx * 0.5f + 8f) / 16f) * direction);
        int topY = Mathf.FloorToInt(local.Y + heightPx / 32f);
        int centerY = Mathf.FloorToInt(local.Y);
        int bottomY = Mathf.FloorToInt(local.Y - heightPx / 32f);
        ctx.ScanCenterSolid = Ai068SolidAt(main, aheadTileX, centerY, tileZ);
        ctx.ScanTopSolid = Ai068SolidAt(main, aheadTileX, topY, tileZ);
        ctx.ScanBottomSolid = Ai068SolidAt(main, aheadTileX, bottomY, tileZ);
        ctx.ScanBottomLiquid = Ai068LiquidAt(main, aheadTileX, bottomY, tileZ);
    }

    private void QueryAi068RawLiquids(Main main, Vector3 local, int tileZ,
        ref Ai068Context ctx)
    {
        int tileX = Mathf.FloorToInt(local.X);
        int centerY = Mathf.FloorToInt(local.Y);
        ctx.LiquidAbove = Ai068LiquidAt(main, tileX, centerY + 1, tileZ)
            ? 255 : 0;
        ctx.LiquidCenter = Ai068LiquidAt(main, tileX, centerY, tileZ)
            ? 255 : 0;
        ctx.LiquidBelow = Ai068LiquidAt(main, tileX, centerY - 1, tileZ)
            ? 255 : 0;
    }

    private void QueryAi068FlightColumn(Main main, Vector3 local, int tileZ,
        float heightPx, int direction, ref Ai068Context ctx)
    {
        int tileX = Mathf.FloorToInt(local.X) + direction;
        int bottomY = Mathf.FloorToInt(local.Y - heightPx / 32f);
        for (int i = 0; i < Ai068ColumnScanTiles; i++)
        {
            int cellY = bottomY - i;
            if (!Ai068SolidAt(main, tileX, cellY, tileZ) &&
                !Ai068LiquidAt(main, tileX, cellY, tileZ))
                continue;
            if (i < Ai068ColumnNearTiles)
                ctx.ColumnNearBlocked = true;
            ctx.ColumnBlocked = true;
            break;
        }
    }

    private static bool Ai068SolidAt(Main main, int tileX, int tileY, int tileZ)
    {
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(new Vector3I(tileX, tileY, tileZ));
        return Blocks.IsSolidModel(model);
    }

    private static bool Ai068LiquidAt(Main main, int tileX, int tileY, int tileZ)
    {
        var fluids = main?.FluidSystem;
        if (fluids == null || main?.Terrain == null) return false;
        Vector3 world = main.Terrain.ToGlobal(new Vector3(
            tileX + 0.5f, tileY + 0.5f, tileZ + 0.5f));
        return fluids.GetFluidAt(world) != FluidType.None;
    }

    private bool RollAi068PoopLuck(Player? target)
    {
        if (_ai068PoopRollOverride >= 0)
            return _ai068PoopRollOverride == 0;
        if (target == null || !GodotObject.IsInstanceValid(target)) return false;
        float luck = target.Luck;
        // Luck.RollOnlyBadLuckExtreme(50): only negative luck can trigger, then
        // Main.rand.Next(50 / 10) == 0 (range 5 -> 20%).
        if (luck < 0f && GD.Randf() < -luck)
            return GD.RandRange(0, 50 / 10 - 1) == 0;
        return false;
    }

    private void SpawnAi068Dropping(Main? main, Player? target, bool targetAlive)
    {
        if (main == null || target == null || !targetAlive ||
            main.Network?.IsClient == true) return;
        // Projectile.NewProjectile(player.Center.X, base.Center.Y, 0, 0, 1080)
        Vector3 origin = new(
            target.GlobalPosition.X,
            GlobalPosition.Y,
            GlobalPosition.Z);
        var proj = BirdDroppingsProjectile.Spawn(main, target, origin);
        if (proj != null)
            Ai068PoopShotsSpawned++;
    }

    private void ResolveAi068Movement(Main? main)
    {
        float oldVx = _ai068.VelocityXPx;
        float oldVy = _ai068.VelocityYPx;
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai068.VelocityXPx * px;
        float stepY = -_ai068.VelocityYPx * px;
        Vector3 nextX = pos + new Vector3(stepX, 0f, 0f);
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextX, Ai068WidthPx, Ai068HeightPx))
        {
            hitX = true;
            _ai068.VelocityXPx = 0f;
        }
        else
        {
            pos = nextX;
        }
        Vector3 nextY = pos + new Vector3(0f, stepY, 0f);
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextY, Ai068WidthPx, Ai068HeightPx))
        {
            hitY = true;
            _ai068.VelocityYPx = 0f;
        }
        else
        {
            pos = nextY;
        }
        pos.Z = _ai068Z;
        GlobalPosition = pos;
        _ai068.OldVelocityXPx = oldVx;
        _ai068.OldVelocityYPx = oldVy;
        _ai068.CollideX = hitX;
        _ai068.CollideY = hitY;
    }
}
