using System;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_007_TownEntities runtime for wild ground critters (Bunny through
/// GemBunny and goldfish walkers): uses the shared pure Ai007Town core with
/// terrain/fluid probes, fixed 60 Hz capsule movement, one-tile StepUp, gravity
/// and the existing TransformCritterForm runtime switching (AI_068 waterfowl /
/// weather fish walkers). Documented deviations: squirrel turn-on-player
/// (CritterThatCanTurnOnPlayers -> AI_003) is not ported, mouse squeak and gold
/// critter light/dust visuals are omitted, and home tile is resolved from the
/// spawn/landing column rather than UpdateHomeTileState.
/// </summary>
public partial class AmbientCritter
{
    private Ai007Town.Profile _ai007CritterProfile;
    private Ai007Town.State _ai007CritterState;
    private bool _isAi007Critter;
    private bool _ai007CritterInitialized;
    private string _ai007CritterType = string.Empty;
    private float _ai007CritterAccumulator;
    private float _ai007CritterZ;
    private float _ai007CritterHalfHeightWorld = 0.3125f;
    private float _ai007CritterHalfWidthWorld = 0.28125f;
    private int _ai007CritterHomeX;
    private int _ai007CritterHomeY;
    private bool _ai007CritterHasHome;
    private bool _ai007CritterHasPrev;
    private Vector3 _ai007CritterPrevPos;
    private float _ai007CritterPrevVx;
    private float _ai007CritterPrevVy;
    private bool _ai007CritterHostile;
    private Enemy.Ai003FighterProfile _ai007CritterFighterProfile;
    private Enemy.Ai003FighterState _ai007CritterFighterState;
    private bool _ai007CritterFighterHasLastPos;
    private Vector3 _ai007CritterFighterLastPos;

    public bool IsAi007CritterForTest => _isAi007Critter;
    public float Ai007CritterAi0 => _ai007CritterState.Ai0;
    public float Ai007CritterAi1 => _ai007CritterState.Ai1;
    public float Ai007CritterLocalAi3 => _ai007CritterState.LocalAi3;
    public int Ai007CritterDirection => _ai007CritterState.Direction;
    public float Ai007CritterVelocityXPx => _ai007CritterState.VelocityXPx;
    public float Ai007CritterVelocityYPx => _ai007CritterState.VelocityYPx;
    public bool Ai007CritterOnFloor => _ai007CritterState.OnFloor;
    public bool Ai007CritterWet => _ai007CritterState.Wet;
    public int Ai007CritterHomeX => _ai007CritterHomeX;
    public int Ai007CritterHomeY => _ai007CritterHomeY;
    public bool Ai007CritterHasHome => _ai007CritterHasHome;
    public int Ai007CritterTicksProcessed { get; private set; }
    public int Ai007CritterWalkStarts { get; private set; }
    public int Ai007CritterJumps { get; private set; }
    public bool Ai007CritterHostile => _ai007CritterHostile;
    public int Ai007CritterHostileTicks { get; private set; }
    public int Ai007CritterTurnOnPlayerRollOverrideForTest { get; set; } = -1;

    private void InitializeAi007CritterRuntime()
    {
        _ai007CritterProfile = Ai007Town.ResolveCritterProfile(TypeId);
        _isAi007Critter = _ai007CritterProfile.Valid;
        _ai007CritterInitialized = false;
        _ai007CritterHasPrev = false;
        _ai007CritterHostile = false;
        _ai007CritterFighterHasLastPos = false;
        if (!_isAi007Critter) return;

        _ai007CritterType = TypeId;
        ReadAi007CritterColliderExtents();
        _ai007CritterZ = GlobalPosition.Z;
        float px = Ai007Town.Pixel;
        _ai007CritterState = Ai007Town.InitialState(1,
            GlobalPosition.X / px, -GlobalPosition.Y / px);
        _ai007CritterState.PositionXPx = GlobalPosition.X / px;
        _ai007CritterState.PositionYPx = -GlobalPosition.Y / px;
        _ai007CritterAccumulator = 0f;
        _ai007CritterInitialized = true;
        ResolveAi007CritterHome();
    }

    private void DeactivateAi007CritterRuntime()
    {
        _isAi007Critter = false;
        _ai007CritterInitialized = false;
        _ai007CritterHasHome = false;
        _ai007CritterHostile = false;
        _ai007CritterFighterHasLastPos = false;
    }

    private void ReadAi007CritterColliderExtents()
    {
        _ai007CritterHalfHeightWorld = 0.3125f;
        _ai007CritterHalfWidthWorld = 0.28125f;
        if (HitCollider?.Shape is BoxShape3D box)
        {
            _ai007CritterHalfHeightWorld = MathF.Max(0.05f, box.Size.Y * 0.5f);
            _ai007CritterHalfWidthWorld = MathF.Max(0.05f, box.Size.X * 0.5f);
        }
    }

    private void ResolveAi007CritterHome()
    {
        _ai007CritterHasHome = false;
        var main = Player?.MainScene;
        if (main?.Terrain == null) return;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        int tileX = Mathf.FloorToInt(local.X);
        int tileZ = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        int floorCellY = int.MinValue;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool != null)
        {
            for (int y = startY + 2; y >= startY - 24; y--)
            {
                int model = (int)tool.GetVoxel(new Vector3I(tileX, y, tileZ));
                if (Blocks.IsSolidModel(model))
                {
                    floorCellY = y;
                    break;
                }
            }
        }
        if (floorCellY == int.MinValue) return;
        _ai007CritterHasHome = true;
        _ai007CritterHomeX = tileX;
        _ai007CritterHomeY = -floorCellY - 1;
    }

    private static bool Ai007CritterSolidAt(Main? main, VoxelTool? tool,
        int x, int y, int z)
    {
        if (main?.Terrain == null || tool == null) return false;
        return Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z)));
    }

    private static bool Ai007CritterFluidAt(Main? main, int x, int y, int z)
    {
        var fluids = main?.FluidSystem;
        if (fluids == null || main?.Terrain == null) return false;
        Vector3 world = main.Terrain.ToGlobal(new Vector3(
            x + 0.5f, y + 0.5f, z + 0.5f));
        return fluids.GetFluidAt(world) != FluidType.None;
    }

    private static bool Ai007CritterRegionClear(Main? main, VoxelTool? tool,
        int x0, int x1, int y0, int y1, int z)
    {
        int minX = Math.Min(x0, x1);
        int maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1);
        int maxY = Math.Max(y0, y1);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                if (Ai007CritterSolidAt(main, tool, x, y, z)) return false;
        return true;
    }

    private bool Ai007CritterIsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) != FluidType.None) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up *
            _ai007CritterHalfHeightWorld * 0.6f) != FluidType.None;
    }

    private bool Ai007CritterDrowning()
    {
        if (_ai007CritterProfile.CanBreathUnderWater) return false;
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        return fluids.GetFluidAt(GlobalPosition) != FluidType.None &&
            fluids.GetFluidAt(GlobalPosition + Vector3.Up *
                _ai007CritterHalfHeightWorld * 0.8f) != FluidType.None;
    }

    private bool Ai007CritterOnFloorProbe() =>
        IsOnFloor() || TestMove(GlobalTransform, Vector3.Down * 0.04f);

    private void StepAi007CritterRuntimeTick()
    {
        if (!_isAi007Critter || !_ai007CritterInitialized || IsDead) return;
        if (_ai007CritterHostile)
        {
            StepAi007CritterHostileTick();
            return;
        }
        var main = Player?.MainScene;
        float px = Ai007Town.Pixel;
        Vector3 worldPos = GlobalPosition;
        float cx = worldPos.X / px;
        float cy = -worldPos.Y / px;
        _ai007CritterState.PositionXPx = cx;
        _ai007CritterState.PositionYPx = cy;
        _ai007CritterState.OnFloor = Ai007CritterOnFloorProbe();
        bool wet = Ai007CritterIsWet();
        _ai007CritterState.Wet = wet;

        bool isNight = main?.IsNight == true;
        bool raining = main?.WorldEvents?.IsRaining == true ||
            main?.DayCycleNode?.RainActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool slimeRain = main?.WorldEvents?.IsSlimeRain == true;
        bool flag = isNight || raining || eclipse || slimeRain;
        bool drowning = Ai007CritterDrowning();

        var ctx = new Ai007Town.Context
        {
            Flag = flag,
            IsNight = isNight,
            Homeless = false,
            HasHome = _ai007CritterHasHome,
            CanTeleportHome = false,
            CanHomeLeash = true,
            DrowningCurrently = drowning,
            WillDrownAtFeet = drowning,
            AvoidFallingAhead = false,
            KeepWalkingAhead = false,
            LifeFraction = Health != null && Health.MaxHealth > 0
                ? Mathf.Clamp((float)Health.CurrentHealth / Health.MaxHealth, 0f, 1f)
                : 1f,
            HomeFloorX = _ai007CritterHomeX,
            HomeFloorY = _ai007CritterHomeY,
        };

        Vector3 local = main?.Terrain != null
            ? main.Terrain.ToLocal(worldPos) : Vector3.Zero;
        int tileX = Mathf.FloorToInt(local.X);
        int tileZ = Mathf.FloorToInt(local.Z);
        float halfHeightLocal = _ai007CritterHalfHeightWorld / Constants.BlockSize;
        int floorCellY = Mathf.FloorToInt(local.Y - halfHeightLocal - 0.05f);
        int feetCellY = floorCellY + 1;
        ctx.MyTileX = tileX;
        ctx.MyTileY = -floorCellY - 1;
        ctx.AtMyHomeFloor = ctx.MyTileX == ctx.HomeFloorX &&
            ctx.MyTileY == ctx.HomeFloorY;
        ctx.AtGoodRestingSpot = _ai007CritterHasHome &&
            Ai007Town.IsInAGoodRestingSpot(!isNight, _ai007CritterState.Ai0,
                ctx.MyTileX, ctx.MyTileY, ctx.HomeFloorX, ctx.HomeFloorY);
        ctx.CanHomeLeash = !flag || ctx.AtGoodRestingSpot;

        using var tool = main?.Terrain?.GetVoxelTool();
        int dir = _ai007CritterState.Direction == 0 ? 1 : _ai007CritterState.Direction;
        int aheadTileX = Mathf.FloorToInt(local.X + dir * 0.9375f);
        ctx.AheadHeadSolid = Ai007CritterSolidAt(main, tool, aheadTileX,
            feetCellY + 2, tileZ);
        ctx.AheadMidSolid = Ai007CritterSolidAt(main, tool, aheadTileX,
            feetCellY + 1, tileZ);
        ctx.AheadFeetSolid = Ai007CritterSolidAt(main, tool, aheadTileX,
            feetCellY, tileZ);
        ctx.AheadFeetTopSlope = false;
        ctx.JumpSixClear =
            Ai007CritterRegionClear(main, tool, aheadTileX - dir * 2,
                aheadTileX - dir, feetCellY + 1, feetCellY + 5, tileZ) &&
            Ai007CritterRegionClear(main, tool, aheadTileX, aheadTileX,
                feetCellY + 3, feetCellY + 5, tileZ);
        ctx.JumpFiveClear =
            Ai007CritterRegionClear(main, tool, aheadTileX - dir * 2,
                aheadTileX - dir, feetCellY + 1, feetCellY + 4, tileZ) &&
            Ai007CritterRegionClear(main, tool, aheadTileX, aheadTileX,
                feetCellY + 2, feetCellY + 4, tileZ);
        ctx.JumpLowClear = Ai007CritterRegionClear(main, tool,
            aheadTileX - dir * 2, aheadTileX, feetCellY + 1,
            feetCellY + 3, tileZ);

        float halfHeightPx = _ai007CritterHalfHeightWorld / px;
        float bottomScreenPx = cy + halfHeightPx;
        int num26 = Mathf.FloorToInt((bottomScreenPx - 16f) / 16f);
        ctx.BottomAboveTileTopOver20 = bottomScreenPx - num26 * 16f > 20f;

        int supportCount = 0;
        int supportY = Mathf.FloorToInt(local.Y - halfHeightLocal - 0.05f);
        for (int dx = -1; dx <= 1; dx++)
            if (Ai007CritterSolidAt(main, tool, tileX + dx, supportY, tileZ))
                supportCount++;
        ctx.FloorSupportCount = supportCount;

        ctx.LiquidAboveFeetTiles = 0;
        for (int i = 0; i <= 10; i++)
        {
            if (!Ai007CritterFluidAt(main, aheadTileX - dir,
                feetCellY + i, tileZ)) break;
            ctx.LiquidAboveFeetTiles++;
        }

        if (_ai007CritterHasPrev)
        {
            bool unchanged = _ai007CritterPrevPos.DistanceSquaredTo(worldPos) <
                0.0000005f;
            ctx.StuckCondition = unchanged &&
                Mathf.Abs(_ai007CritterPrevVx -
                    _ai007CritterState.VelocityXPx) < 0.001f;
        }

        var turnTarget = Player;
        bool turnTargetAlive = turnTarget != null &&
            GodotObject.IsInstanceValid(turnTarget) && !turnTarget.IsDead;
        if (_ai007CritterProfile.CanTurnOnPlayer && turnTargetAlive &&
            turnTarget != null)
        {
            ctx.CritterCanHitPlayer = Ai007CritterHasLineOfSight(main,
                turnTarget.GlobalPosition);
            ctx.CritterBadLuckSuccess = ctx.CritterCanHitPlayer &&
                RollAi007CritterTurnOnPlayer(turnTarget);
        }

        float previousAi0 = _ai007CritterState.Ai0;
        _ai007CritterState = Ai007Town.Step(_ai007CritterState,
            _ai007CritterProfile, ctx,
            (min, maxExclusive) => GD.RandRange(min, maxExclusive - 1));
        Ai007CritterTicksProcessed++;
        if (previousAi0 != 1f && _ai007CritterState.Ai0 == 1f)
            Ai007CritterWalkStarts++;
        if (_ai007CritterState.Jumped)
            Ai007CritterJumps++;
        if (_ai007CritterProfile.CanTurnOnPlayer &&
            _ai007CritterState.Ai3 != 0f && !_ai007CritterHostile)
            BeginAi007CritterHostile(main, turnTarget);

        // ---- Fixed 60 Hz voxel-box movement (mask is 0 on critters, so reuse
        // the same voxel box probes as AI_024 instead of PhysicsServer bodies) ----
        float widthPx = _ai007CritterHalfWidthWorld * 2f / px;
        float heightPx = _ai007CritterHalfHeightWorld * 2f / px;
        bool movingForward = _ai007CritterState.VelocityXPx > 0.001f ||
            _ai007CritterState.VelocityXPx < -0.001f;
        bool stepUp = _ai007CritterState.OnFloor &&
            _ai007CritterState.VelocityYPx <= 0.05f && movingForward &&
            ctx.AheadFeetSolid && !ctx.AheadMidSolid && !ctx.AheadHeadSolid;
        if (stepUp)
        {
            Vector3 lifted = GlobalPosition + Vector3.Up *
                (Constants.BlockSize + 0.02f);
            if (!Ai024BoxHitsSolid(main, lifted, widthPx, heightPx))
                GlobalPosition = lifted;
            else
                stepUp = false;
        }
        bool landed = false;
        float moveDx = _ai007CritterState.VelocityXPx * px;
        if (MathF.Abs(moveDx) > 0.0000001f)
        {
            Vector3 nextX = GlobalPosition + new Vector3(moveDx, 0f, 0f);
            if (Ai024BoxHitsSolid(main, nextX, widthPx, heightPx))
            {
                _ai007CritterState.VelocityXPx = 0f;
                _ai007CritterState.CollideX = true;
            }
            else
            {
                GlobalPosition = nextX;
            }
        }
        if (stepUp)
        {
            float drop = Constants.BlockSize + 0.04f;
            int parts = 24;
            float part = drop / parts;
            for (int i = 0; i < parts; i++)
            {
                Vector3 nextY = GlobalPosition + Vector3.Down * part;
                if (Ai024BoxHitsSolid(main, nextY, widthPx, heightPx))
                {
                    landed = true;
                    break;
                }
                GlobalPosition = nextY;
            }
            if (landed) _ai007CritterState.VelocityYPx = 0f;
        }
        else
        {
            float moveVy = _ai007CritterState.VelocityYPx;
            if (_ai007CritterState.OnFloor && moveVy > 0f) moveVy = 0f;
            if (MathF.Abs(moveVy) > 0.00001f)
            {
                float dy = -moveVy * px;
                int parts = Math.Max(1,
                    (int)MathF.Ceiling(MathF.Abs(dy) / 0.02f));
                float part = dy / parts;
                bool blocked = false;
                for (int i = 0; i < parts; i++)
                {
                    Vector3 nextY = GlobalPosition + new Vector3(0f, part, 0f);
                    if (Ai024BoxHitsSolid(main, nextY, widthPx, heightPx))
                    {
                        blocked = true;
                        break;
                    }
                    GlobalPosition = nextY;
                }
                if (blocked)
                {
                    if (dy < 0f) landed = true;
                    _ai007CritterState.VelocityYPx = 0f;
                    _ai007CritterState.CollideY = true;
                }
            }
        }
        bool floorProbe = landed || Ai024BoxHitsSolid(main,
            GlobalPosition + Vector3.Down * 0.04f, widthPx, heightPx);
        if (floorProbe && _ai007CritterState.VelocityYPx >= 0f)
        {
            _ai007CritterState.OnFloor = true;
            _ai007CritterState.VelocityYPx = 0f;
            _ai007CritterState.CollideY = true;
        }
        else
        {
            _ai007CritterState.OnFloor = false;
        }

        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y,
            _ai007CritterZ);
        _ai007CritterState.PositionXPx = GlobalPosition.X / px;
        _ai007CritterState.PositionYPx = -GlobalPosition.Y / px;
        Velocity = new Vector3(_ai007CritterState.VelocityXPx * px * 60f,
            -_ai007CritterState.VelocityYPx * px * 60f, 0f);
        _ai007CritterPrevPos = GlobalPosition;
        _ai007CritterPrevVx = _ai007CritterState.VelocityXPx;
        _ai007CritterPrevVy = _ai007CritterState.VelocityYPx;
        _ai007CritterHasPrev = true;
        _heading = new Vector3(_ai007CritterState.Direction, 0f, 0f);
        Update3dAnimation(1f / 60f);
    }

    private void AdvanceAi007CritterRuntime(float delta)
    {
        if (!_isAi007Critter || !_ai007CritterInitialized) return;
        _ai007CritterAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai007CritterAccumulator);
        _ai007CritterAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi007CritterRuntimeTick();
    }

    public void ResetAi007CritterForTest(int direction)
    {
        if (!_isAi007Critter) return;
        float px = Ai007Town.Pixel;
        _ai007CritterState = Ai007Town.InitialState(direction,
            GlobalPosition.X / px, -GlobalPosition.Y / px);
        _ai007CritterState.PositionXPx = GlobalPosition.X / px;
        _ai007CritterState.PositionYPx = -GlobalPosition.Y / px;
        _ai007CritterState.OnFloor = Ai007CritterOnFloorProbe();
        _ai007CritterHasPrev = false;
        _ai007CritterAccumulator = 0f;
        _ai007CritterHostile = false;
        _ai007CritterFighterHasLastPos = false;
        ResolveAi007CritterHome();
    }

    public void SetAi007CritterStateForTest(float ai0, float ai1, float ai2,
        float localAi3, int direction, float vx, float vy)
    {
        _ai007CritterState.Ai0 = ai0;
        _ai007CritterState.Ai1 = ai1;
        _ai007CritterState.Ai2 = ai2;
        _ai007CritterState.LocalAi3 = localAi3;
        _ai007CritterState.Direction = direction == 0 ? 1 : direction;
        _ai007CritterState.SpriteDirection = _ai007CritterState.Direction;
        _ai007CritterState.VelocityXPx = vx;
        _ai007CritterState.VelocityYPx = vy;
        _ai007CritterState.CollideX = false;
        _ai007CritterState.CollideY = false;
    }

    public void AdvanceAi007CritterForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && _isAi007Critter; i++)
            StepAi007CritterRuntimeTick();
    }

    private bool RollAi007CritterTurnOnPlayer(Player target)
    {
        if (Ai007CritterTurnOnPlayerRollOverrideForTest >= 0)
            return Ai007CritterTurnOnPlayerRollOverrideForTest == 0;
        string name = (target.PlayerName ?? string.Empty).Trim()
            .ToLowerInvariant();
        if (name is "cenx" or "cblox" or "jade lightning" or "cenigit")
            return true;
        // Luck.RollOnlyBadLuckExtreme(3000): only negative luck can trigger,
        // then Main.rand.Next(3000 / 10) == 0.
        float luck = target.Luck;
        if (luck < 0f && GD.Randf() < -luck)
            return GD.RandRange(0, 3000 / 10 - 1) == 0;
        return false;
    }

    private bool Ai007CritterHasLineOfSight(Main? main, Vector3 targetWorld)
    {
        if (main?.Terrain == null) return true;
        Vector3 origin = GlobalPosition;
        Vector3 delta = targetWorld - origin;
        float dist = delta.Length();
        if (dist < 0.001f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        var hit = tool.Raycast(origin, delta / dist, dist);
        return hit == null || hit.Distance > 0.15f;
    }

    private void BeginAi007CritterHostile(Main? main, Player? target)
    {
        _ai007CritterHostile = true;
        _ai007CritterFighterProfile =
            Enemy.ResolveAi003FighterProfile(TypeId);
        // Vanilla AI_007 CritterThatCanTurnOnPlayers: if lifeMax == 5 set
        // lifeMax/life = 25, defense = defDefense + 6, damage = 20, aiStyle = 3.
        if (Health != null)
        {
            Health.MaxHealth = 25;
            Health.CurrentHealth = 25;
            Health.Defense = 6;
        }
        ContactDamage = 20;
        int dir = _ai007CritterState.Direction == 0
            ? 1 : _ai007CritterState.Direction;
        if (target != null && GodotObject.IsInstanceValid(target))
        {
            float dx = target.GlobalPosition.X - GlobalPosition.X;
            if (MathF.Abs(dx) > 0.001f) dir = dx < 0f ? -1 : 1;
        }
        Vector3 heading = new(dir, 0f, 0f);
        _ai007CritterFighterState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = dir,
        };
        _ai007CritterFighterHasLastPos = false;
        _ = main;
    }

    private void StepAi007CritterHostileTick()
    {
        if (!_ai007CritterFighterProfile.Valid)
        {
            BeginAi007CritterHostile(Player?.MainScene, Player);
            return;
        }
        var main = Player?.MainScene;
        var target = Player;
        bool targetAlive = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        float px = Ai007Town.Pixel;
        float wPx = _ai007CritterHalfWidthWorld * 2f / px;
        float hPx = _ai007CritterHalfHeightWorld * 2f / px;
        float dirX = _ai007CritterFighterState.Heading.X < 0f ? -1f : 1f;
        Vector3 targetHeading = new(dirX, 0f, 0f);
        if (targetAlive && target != null)
        {
            float dx = target.GlobalPosition.X - GlobalPosition.X;
            if (MathF.Abs(dx) > 0.001f)
                dirX = dx < 0f ? -1f : 1f;
            targetHeading = new Vector3(dirX, 0f, 0f);
        }
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        bool playerOverlap = false;
        float playerBottom = GlobalPosition.Y;
        if (targetAlive && target != null)
        {
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / px;
            verticalDeltaPx = delta.Y / px;
            targetCenterDistancePx = delta.Length() / px;
            playerOverlap = horizontal < 0.45f && Mathf.Abs(delta.Y) < 0.8f;
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
        }

        bool onFloor = _ai007CritterState.OnFloor ||
            Ai007CritterOnFloorProbe();
        float selfBottom = GlobalPosition.Y - _ai007CritterHalfHeightWorld;
        float selfTop = GlobalPosition.Y + _ai007CritterHalfHeightWorld;

        bool footSolid = false;
        bool torsoBlocked = false;
        bool headBlocked = false;
        bool aboveHeadBlocked = false;
        bool stepPossible = false;
        bool ledgeNoFloor = false;
        var terrain = main?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 probeHeading = targetHeading;
                Vector3 feet = GlobalPosition - Vector3.Up *
                    _ai007CritterHalfHeightWorld;
                Vector3 probe = feet + probeHeading *
                    (_ai007CritterHalfWidthWorld + 0.06f) + Vector3.Up * 0.05f;
                Vector3 localProbe = terrain.ToLocal(probe);
                int cx = Mathf.FloorToInt(localProbe.X);
                int cy = Mathf.FloorToInt(localProbe.Y);
                int cz = Mathf.FloorToInt(localProbe.Z);
                bool SolidCell(int x, int y, int z) =>
                    Ai007CritterSolidAt(main, tool, x, y, z);
                footSolid = SolidCell(cx, cy, cz);
                torsoBlocked = SolidCell(cx, cy + 1, cz);
                headBlocked = SolidCell(cx, cy + 2, cz);
                aboveHeadBlocked = SolidCell(cx, cy + 3, cz);
                stepPossible = footSolid && !torsoBlocked && !headBlocked &&
                    !aboveHeadBlocked && !SolidCell(cx, cy + 4, cz);
                bool floorAhead = SolidCell(cx, cy - 1, cz);
                Vector3 nextProbe = terrain.ToLocal(probe +
                    probeHeading * (Constants.BlockSize * 0.99f));
                int nx = Mathf.FloorToInt(nextProbe.X);
                int ny = Mathf.FloorToInt(nextProbe.Y);
                int nz = Mathf.FloorToInt(nextProbe.Z);
                bool floorNext = SolidCell(nx, ny - 1, nz);
                bool verticallyClear = !footSolid && !torsoBlocked &&
                    !headBlocked && !aboveHeadBlocked;
                ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
            }
        }

        bool moved = _ai007CritterFighterHasLastPos &&
            new Vector3(GlobalPosition.X - _ai007CritterFighterLastPos.X, 0f,
                GlobalPosition.Z - _ai007CritterFighterLastPos.Z)
                .LengthSquared() > 0.00000001f;
        _ai007CritterFighterLastPos = GlobalPosition;
        _ai007CritterFighterHasLastPos = true;
        bool lineOfSight = targetAlive && target != null &&
            Ai007CritterHasLineOfSight(main, target.GlobalPosition);

        var ctx = new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading,
            TargetValid = targetAlive,
            Discouraged = false,
            DayAboveSurface = false,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = false,
            PlayerOverlap = playerOverlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            TinyStepOffset = false,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = !targetAlive || target == null ||
                playerBottom >= selfBottom - 0.01f,
            ExpertJumpAvailable = false,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            SwipeTimeAndDepthAllowed = false,
            SwipeTargetHasLineOfSight = false,
            DoorAhead = false,
            DoorLocked = false,
            BloodMoon = false,
            GoodWorld = false,
            DoorGraveyardSkipReset = false,
            InsideUnbreakableWalls = false,
            ExpertMode = false,
            MushiJumpAvailable = false,
            NailheadHitRollSuccess = false,
            Wet = _ai007CritterState.Wet,
            WetTargetCanHit = false,
            NearWall = false,
            DashLineOfSight = lineOfSight,
            AttackLineOfSight = lineOfSight,
            TargetFrozen = false,
            AttackRoll = 0,
            AttackJustHitReduction = 0,
            HasChatteringTeethBomb = false,
            ClownAttackRoll = 0,
            ClownVelocityRollX = 3,
            ClownVelocityRollY = 6,
            SwampAmbushStartRoll = 1,
            SwampAmbushDuration = 0f,
            ZombieMermanJumpUpPx = 0f,
            LifeFraction = Health != null && Health.MaxHealth > 0
                ? Mathf.Clamp((float)Health.CurrentHealth / Health.MaxHealth, 0f, 1f)
                : 1f,
            MedusaLowLife = false,
            MedusaGazeLineOfSight = false,
            PlayerFacingMedusa = false,
            TargetHasStoned = false,
            TargetCreativeGodMode = false,
            RemixWorld = false,
            GnomeShouldTurnToStone = false,
            GnomeGroundSolid = false,
            GnomeFurnitureFits = false,
            GnomeObstacleCeilingBlocked = false,
            WallTransformAvailable = false,
        };

        _ai007CritterFighterState = Enemy.StepAi003FighterState(
            _ai007CritterFighterState, _ai007CritterFighterProfile, ctx);
        Ai007CritterHostileTicks++;

        // ---- 2D X-plane voxel box movement for the converted fighter ----
        bool movingForward = _ai007CritterFighterState.VelocityPx.X > 0.001f ||
            _ai007CritterFighterState.VelocityPx.X < -0.001f;
        bool stepUp = onFloor && stepPossible && movingForward &&
            _ai007CritterFighterState.VelocityPx.Y <= 0.001f;
        if (stepUp)
        {
            Vector3 lifted = GlobalPosition + Vector3.Up *
                (Constants.BlockSize + 0.02f);
            if (!Ai024BoxHitsSolid(main, lifted, wPx, hPx))
                GlobalPosition = lifted;
            else
                stepUp = false;
        }
        bool landed = false;
        float moveDx = _ai007CritterFighterState.VelocityPx.X * px;
        if (MathF.Abs(moveDx) > 0.0000001f)
        {
            Vector3 nextX = GlobalPosition + new Vector3(moveDx, 0f, 0f);
            if (Ai024BoxHitsSolid(main, nextX, wPx, hPx))
            {
                _ai007CritterFighterState.VelocityPx.X = 0f;
                _ai007CritterState.CollideX = true;
            }
            else
            {
                GlobalPosition = nextX;
            }
        }
        if (stepUp)
        {
            float drop = Constants.BlockSize + 0.04f;
            int parts = 24;
            float part = drop / parts;
            for (int i = 0; i < parts; i++)
            {
                Vector3 nextY = GlobalPosition + Vector3.Down * part;
                if (Ai024BoxHitsSolid(main, nextY, wPx, hPx))
                {
                    landed = true;
                    break;
                }
                GlobalPosition = nextY;
            }
            if (landed) _ai007CritterFighterState.VelocityPx.Y = 0f;
        }
        else
        {
            float moveVy = _ai007CritterFighterState.VelocityPx.Y;
            if (onFloor && moveVy < 0f) moveVy = 0f;
            if (MathF.Abs(moveVy) > 0.00001f)
            {
                float dy = moveVy * px;
                int parts = Math.Max(1,
                    (int)MathF.Ceiling(MathF.Abs(dy) / 0.02f));
                float part = dy / parts;
                bool blocked = false;
                for (int i = 0; i < parts; i++)
                {
                    Vector3 nextY = GlobalPosition + new Vector3(0f, part, 0f);
                    if (Ai024BoxHitsSolid(main, nextY, wPx, hPx))
                    {
                        blocked = true;
                        break;
                    }
                    GlobalPosition = nextY;
                }
                if (blocked)
                {
                    if (dy < 0f) landed = true;
                    _ai007CritterFighterState.VelocityPx.Y = 0f;
                    _ai007CritterState.CollideY = true;
                }
            }
        }
        bool floorProbe = landed || Ai024BoxHitsSolid(main,
            GlobalPosition + Vector3.Down * 0.04f, wPx, hPx);
        _ai007CritterState.OnFloor = floorProbe;
        if (floorProbe && _ai007CritterFighterState.VelocityPx.Y <= 0f)
            _ai007CritterFighterState.VelocityPx.Y = 0f;

        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y,
            _ai007CritterZ);
        _ai007CritterState.PositionXPx = GlobalPosition.X / px;
        _ai007CritterState.PositionYPx = -GlobalPosition.Y / px;
        _ai007CritterState.Wet = Ai007CritterIsWet();
        Velocity = new Vector3(_ai007CritterFighterState.VelocityPx.X * px * 60f,
            _ai007CritterFighterState.VelocityPx.Y * px * 60f, 0f);
        _heading = new Vector3(
            _ai007CritterFighterState.FacingSign == 0
                ? 1 : _ai007CritterFighterState.FacingSign, 0f, 0f);
        if (playerOverlap && targetAlive && target != null)
            DealContactDamageToPlayerForTest(target, 3f);
        Update3dAnimation(1f / 60f);
    }
}
