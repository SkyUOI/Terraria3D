using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_007_TownEntities runtime for Explosive Bunny NPC 614 (NPC.cs
/// 14369-14379, 45242-45254, 45541-45546): shares Ai007Town pure core and
/// terrain/fluid probes with wild ground critters, scans hostile enemies with
/// Ai007Town.ScanDanger for the type-614 immediate speed boost 1.5/.1, and
/// spawns the Projectile 281 128 px explosion at center on death.
/// </summary>
public partial class Enemy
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
    private Vector3 _heading;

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
    public bool Ai007CritterIsExplosiveBunny => _ai007CritterProfile.IsCritter614;
    public int Ai007CritterTicksProcessed { get; private set; }
    public int Ai007CritterWalkStarts { get; private set; }
    public int Ai007CritterJumps { get; private set; }

    private void InitializeAi007CritterRuntime()
    {
        _ai007CritterProfile = Ai007Town.ResolveCritterProfile(TypeId);
        _isAi007Critter = _ai007CritterProfile.Valid;
        _ai007CritterInitialized = false;
        _ai007CritterHasPrev = false;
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

        if (_ai007CritterProfile.IsCritter614 && main != null)
        {
            var scan = ScanAi007CritterThreats(main, px);
            ctx.ThreatNearby = scan.ThreatNearby;
            ctx.ThreatStinky = scan.ThreatStinky;
            ctx.ThreatDirection = scan.Direction;
            ctx.ThreatLeftSlot = scan.LeftSlot;
            ctx.ThreatRightSlot = scan.RightSlot;
            ctx.ThreatLeftReachable = scan.LeftReachable;
            ctx.ThreatRightReachable = scan.RightReachable;
            ctx.ThreatNearestAbsDxPx = scan.NearestAbsDxPx;
            ctx.ThreatLeftCenterXPx = scan.LeftCenterXPx;
            ctx.ThreatLeftCenterYPx = scan.LeftCenterYPx;
            ctx.ThreatRightCenterXPx = scan.RightCenterXPx;
            ctx.ThreatRightCenterYPx = scan.RightCenterYPx;
            ctx.ThreatLeftWidthPx = scan.LeftWidthPx;
            ctx.ThreatLeftHeightPx = scan.LeftHeightPx;
            ctx.ThreatRightWidthPx = scan.RightWidthPx;
            ctx.ThreatRightHeightPx = scan.RightHeightPx;
            _ai007LastDangerScan = scan;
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

    public void StartAi007CritterWalkForTest(int direction)
    {
        if (!_isAi007Critter) return;
        _ai007CritterState.Ai0 = 1f;
        _ai007CritterState.Ai1 = 500f;
        _ai007CritterState.Ai2 = 0f;
        _ai007CritterState.Ai3 = 0f;
        _ai007CritterState.Direction = direction == 0 ? 1 : direction;
        _ai007CritterState.SpriteDirection = _ai007CritterState.Direction;
        _ai007CritterState.VelocityXPx = 0f;
        _ai007CritterState.VelocityYPx = 0f;
        _ai007CritterState.CollideX = false;
        _ai007CritterState.CollideY = false;
        _ai007CritterHasPrev = false;
        _ai007CritterAccumulator = 0f;
    }

    public void AdvanceAi007CritterForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && _isAi007Critter; i++)
            StepAi007CritterRuntimeTick();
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

    private readonly List<Ai007Town.ThreatCandidate> _ai007ThreatCandidates = [];
    private readonly List<Ai007Town.StinkyPlayerCandidate> _ai007StinkyPlayers = [];
    private Ai007Town.DangerScanResult _ai007LastDangerScan;
    public bool Ai007CritterThreatNearby => _ai007LastDangerScan.ThreatNearby;
    public int Ai007CritterThreatDirection => _ai007LastDangerScan.Direction;
    public int Ai007CritterThreatLeftSlot => _ai007LastDangerScan.LeftSlot;
    public int Ai007CritterThreatRightSlot => _ai007LastDangerScan.RightSlot;
    public float Ai007CritterThreatNearestAbsDxPx =>
        _ai007LastDangerScan.NearestAbsDxPx;
    public int ExplosiveBunnyExplosions { get; private set; }
    public int ExplosiveBunnyLastExplosionDamage { get; private set; }
    public bool ExplosiveBunnyLastExplosionHitPlayer { get; private set; }
    public const float ExplosiveBunnyExplosionRadiusPx = 64f;
    public const int ExplosiveBunnyExplosionBaseDamage = 175;

    public static int ResolveExplosiveBunnyExplosionDamage(string? difficulty,
        bool fromStatue)
    {
        if (fromStatue) return 0;
        float mult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(ExplosiveBunnyExplosionBaseDamage * mult));
    }

    private Ai007Town.DangerScanResult ScanAi007CritterThreats(Main? main, float px)
    {
        _ai007ThreatCandidates.Clear();
        _ai007StinkyPlayers.Clear();
        float selfX = GlobalPosition.X / px;
        float selfY = -GlobalPosition.Y / px;
        var tree = main?.GetTree();
        if (tree != null)
        {
            int slot = 0;
            foreach (Node node in tree.GetNodesInGroup("enemy"))
            {
                if (node is not Enemy other || other == this ||
                    !GodotObject.IsInstanceValid(other) || other.IsDead ||
                    other.IsQueuedForDeletion())
                    continue;
                float cx = other.GlobalPosition.X / px;
                float cy = -other.GlobalPosition.Y / px;
                float dx = cx - selfX;
                float dy = cy - selfY;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                bool noTile = other.IsFlying || other.CollisionMask == 0;
                bool los = !noTile || Ai007CritterHasLineOfSight(main,
                    other.GlobalPosition);
                if (!noTile && !Ai007CritterHasLineOfSight(main,
                    other.GlobalPosition))
                    los = false;
                _ai007ThreatCandidates.Add(new Ai007Town.ThreatCandidate
                {
                    Slot = slot,
                    CenterXPx = cx,
                    CenterYPx = cy,
                    Active = true,
                    IsCritterThatCanTurnOnPlayer = false,
                    IsType690 = other.TypeId == "StatueMimic",
                    Friendly = other.ContactDamage <= 0,
                    Stinky = false,
                    DistancePx = dist,
                    NoTileCollide = noTile,
                    CanHitLine = los,
                    IsSkeleton = false,
                    Chaseable = true,
                    WidthPx = 18f,
                    HeightPx = 40f,
                });
                slot++;
            }
        }
        return Ai007Town.ScanDanger(_ai007CritterProfile, selfX, selfY, false,
            CollectionsMarshal.AsSpan(_ai007ThreatCandidates),
            CollectionsMarshal.AsSpan(_ai007StinkyPlayers));
    }

    private static bool Ai024BoxHitsSolid(Main? main, Vector3 worldCenter,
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

    // Vanilla NPC 614 on-death Projectile 281 (NPC.cs 66179-66185; Projectile.cs
    // 24142-24220, 3216-3226, 65253-65311): 128x128 explosion box centered at
    // the bunny, damage 175 (0 when SpawnedFromStatue) times hostile projectile
    // difficulty scaling, plus dust/gore cues and no normal death sound.
    private void SpawnExplosiveBunnyDeathExplosion()
    {
        ExplosiveBunnyExplosions++;
        var main = Player?.MainScene;
        int damage = ResolveExplosiveBunnyExplosionDamage(
            main?.WorldDifficulty, SpawnedFromStatue);
        ExplosiveBunnyLastExplosionDamage = damage;
        ExplosiveBunnyLastExplosionHitPlayer = false;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, 31, 20,
                1.8f, 0.7f, 0.55f, 1.5f, "explosive_bunny_burst");
            VanillaDustBurst.Spawn(main, GlobalPosition, 6, 10,
                2.4f, 0.7f, 0.55f, 1.5f, "explosive_bunny_burst",
                noGravity: true);
        }
        var target = Player;
        if (damage > 0 && target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead)
        {
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float radius = ExplosiveBunnyExplosionRadiusPx * Ai007Town.Pixel;
            if (delta.Length() <= radius)
            {
                Vector3 dir = delta.LengthSquared() > 0.000001f
                    ? delta.Normalized() : Vector3.Up;
                target.TakeDamage(damage, dir, 0f, DamageType.Contact);
                ExplosiveBunnyLastExplosionHitPlayer = true;
            }
        }
    }

    protected override bool ShouldPlayDefaultNpcKillSound =>
        TypeId != "ExplosiveBunny" && base.ShouldPlayDefaultNpcKillSound;
}
