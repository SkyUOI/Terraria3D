using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 VortexHornet 427 runtime (SetDefaults 12824-12834;
/// localAI0 transform/dust 48178-48202; speed branch 49145-49188; special
/// hover/jump branch 49467-49527; despawn case 427 50835; gravity 76290).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003HornetNpcId = 427;
    public const float LunarAi003HornetBaseKnockbackResist = 0.5f;
    public const float LunarAi003HornetTransformThreshold = 1200f;
    public const int LunarAi003HornetTransformMinCellX = -2;
    public const int LunarAi003HornetTransformMinCellY = -3;
    public const int LunarAi003HornetTransformSpan = 5;

    public struct LunarAi003HornetMetaState
    {
        public float LocalAi0;
        public bool TransformRequested;
    }

    public struct LunarAi003HornetMetaContext
    {
        public float VelocityXPx;
        public bool SpaceClear;
        public bool IsClient;
    }

    /// <summary>
    /// Vanilla NPC.cs 48178-48202 localAI0 accumulation:
    /// +1 + |velocity.X|/2 per tick; at >=1200 with a clear 5x5 tile area and
    /// host, resets localAI0 and requests Transform(426).
    /// </summary>
    public static LunarAi003HornetMetaState StepLunarAi003HornetMeta(
        LunarAi003HornetMetaState state,
        in LunarAi003HornetMetaContext ctx)
    {
        state.TransformRequested = false;
        state.LocalAi0 += 1f;
        state.LocalAi0 += Mathf.Abs(ctx.VelocityXPx) / 2f;
        if (state.LocalAi0 >= LunarAi003HornetTransformThreshold &&
            ctx.SpaceClear && !ctx.IsClient)
        {
            state.TransformRequested = true;
            state.LocalAi0 = 0f;
        }
        return state;
    }

    /// <summary>
    /// Vanilla type 427 dust gate: localAI0 &lt; 360 / 720 / 1080 / 1440 / else
    /// = rand.Next(32 / 16 / 6 / 2 / 1) == 0.
    /// </summary>
    public static int LunarAi003HornetDustRateDenominator(float localAi0) =>
        localAi0 < 360f ? 32 :
        localAi0 < 720f ? 16 :
        localAi0 < 1080f ? 6 :
        localAi0 < 1440f ? 2 : 1;

    public static float ResolveLunarAi003HornetKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003HornetBaseKnockbackResist * difficultyMult;
    }

    private bool _lunarAi003HornetActive;
    private Enemy.Ai003FighterProfile _lunarAi003HornetProfile;
    private Enemy.Ai003FighterState _lunarAi003HornetState;
    private LunarAi003HornetMetaState _lunarAi003HornetMeta;
    private float _lunarAi003HornetAccumulator;
    private bool _lunarAi003HornetJustHit;
    private bool _lunarAi003HornetHasLastPos;
    private Vector3 _lunarAi003HornetLastPos;
    private bool _lunarAi003HornetGrounded;
    private int _lunarAi003HornetStepUps;
    private int _lunarAi003HornetTransforms;
    private readonly List<Vector3> _lunarAi003HornetNeighborDeltas = [];

    public bool IsLunarAi003Hornet => _lunarAi003HornetActive;
    public float LunarAi003HornetAi0 => _lunarAi003HornetState.Ai0;
    public float LunarAi003HornetAi1 => _lunarAi003HornetState.Ai1;
    public float LunarAi003HornetAi2 => _lunarAi003HornetState.Ai2;
    public float LunarAi003HornetAi3 => _lunarAi003HornetState.Ai3;
    public Vector3 LunarAi003HornetVelocityPx =>
        _lunarAi003HornetState.VelocityPx;
    public Vector3 LunarAi003HornetHeading =>
        _lunarAi003HornetState.Heading;
    public int LunarAi003HornetFacingSign =>
        _lunarAi003HornetState.FacingSign;
    public float LunarAi003HornetMaxSpeedPx =>
        _lunarAi003HornetProfile.BaseMaxSpeedPx;
    public bool LunarAi003HornetDoorPushAllowed =>
        _lunarAi003HornetProfile.DoorPushAllowed;
    public bool LunarAi003HornetGrounded => _lunarAi003HornetGrounded;
    public bool LunarAi003HornetHovering =>
        _lunarAi003HornetState.Ai2 == 1f &&
        _lunarAi003HornetState.VelocityPx.Y != 0f;
    public float LunarAi003HornetRotation =>
        _lunarAi003HornetState.Rotation;
    public float LunarAi003HornetLocalAi0 => _lunarAi003HornetMeta.LocalAi0;
    public bool LunarAi003HornetDespawnEncouraged =>
        _lunarAi003HornetState.DespawnEncouraged;
    public int LunarAi003HornetStepUps => _lunarAi003HornetStepUps;
    public int LunarAi003HornetTransforms => _lunarAi003HornetTransforms;

    private void ConfigureLunarAi003Hornet()
    {
        _lunarAi003HornetActive = TypeId == "VortexHornet";
        if (!_lunarAi003HornetActive) return;
        _lunarAi003HornetProfile =
            Enemy.ResolveAi003FighterProfile("VortexHornet");
        if (!_lunarAi003HornetProfile.Valid)
        {
            _lunarAi003HornetActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003HornetKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003HornetPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003HornetState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003HornetMeta = default;
        _lunarAi003HornetAccumulator = 0f;
        _lunarAi003HornetJustHit = false;
        _lunarAi003HornetHasLastPos = false;
        _lunarAi003HornetLastPos = GlobalPosition;
        _lunarAi003HornetGrounded = true;
        _lunarAi003HornetStepUps = 0;
        _lunarAi003HornetTransforms = 0;
        _lunarAi003HornetNeighborDeltas.Clear();
    }

    private void SyncLunarAi003HornetKnockback(Main? main)
    {
        if (Health == null) return;
        float resist = ResolveLunarAi003HornetKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003HornetPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003HornetHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.8f;
    }

    private float LunarAi003HornetRadius()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        return 0.8f;
    }

    private bool ProbeLunarAi003HornetGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003HornetHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003HornetTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003HornetHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003HornetWorldCanHit(Player target)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = target.GlobalPosition - GlobalPosition;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(GlobalPosition, delta / dist, castDist);
        return hit == null;
    }

    private void ProbeLunarAi003HornetAhead(Vector3 heading, float radius,
        out bool footSolid, out bool torsoBlocked, out bool headBlocked,
        out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        float halfHeight = LunarAi003HornetHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 probe = feet + heading * (radius + 0.06f) + Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        footSolid = Solid(feetCell);
        torsoBlocked = Solid(feetCell + Vector3I.Up);
        headBlocked = Solid(feetCell + Vector3I.Up * 2);
        aboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        stepPossible = footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked && !Solid(feetCell + Vector3I.Up * 4);

        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(
            probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private bool LunarAi003HornetTransformSpaceClear(Main? main)
    {
        var terrain = main?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        for (int dx = LunarAi003HornetTransformMinCellX;
             dx < LunarAi003HornetTransformMinCellX +
                 LunarAi003HornetTransformSpan;
             dx++)
        {
            for (int dy = LunarAi003HornetTransformMinCellY;
                 dy < LunarAi003HornetTransformMinCellY +
                     LunarAi003HornetTransformSpan;
                 dy++)
            {
                var cell = new Vector3I(center.X + dx, center.Y + dy, center.Z);
                if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                    return false;
            }
        }
        return true;
    }

    private static Vector3 LunarAi003HornetHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 LunarAi003HornetNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private void CollectLunarAi003HornetNeighborDeltas()
    {
        _lunarAi003HornetNeighborDeltas.Clear();
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("lunar_enemy"))
        {
            if (ReferenceEquals(node, this)) continue;
            if (node is not LunarEnemy other ||
                !other._lunarAi003HornetActive ||
                other.IsDead || other.IsQueuedForDeletion()) continue;
            Vector3 delta = other.GlobalPosition - GlobalPosition;
            _lunarAi003HornetNeighborDeltas.Add(
                delta / Enemy.Ai003FighterPixel);
        }
    }

    private bool TryTickLunarAi003Hornet(float dt)
    {
        if (!_lunarAi003HornetActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003HornetPlayer();
        if (target == null) return true;
        _lunarAi003HornetAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003HornetAccumulator);
        if (steps <= 0) return true;
        _lunarAi003HornetAccumulator -= steps;
        bool justHit = _lunarAi003HornetJustHit;
        _lunarAi003HornetJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion() ||
                _lunarAi003HornetTransforms > 0) return true;
            StepLunarAi003HornetTick(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003HornetTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003HornetKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;

        // Top-of-AI localAI0 meta (NPC.cs 48178-48202) uses the previous
        // tick's velocity.X before the generic AI runs.
        Vector3 preHeading = LunarAi003HornetNormalize(
            _lunarAi003HornetState.Heading);
        if (preHeading.LengthSquared() < 0.000001f)
            preHeading = Vector3.Right;
        float preVelocityX = LunarAi003HornetHorizontal(
            _lunarAi003HornetState.VelocityPx).Dot(preHeading);
        float predicted = _lunarAi003HornetMeta.LocalAi0 + 1f +
            Mathf.Abs(preVelocityX) / 2f;
        bool spaceClear = predicted >= LunarAi003HornetTransformThreshold
            ? LunarAi003HornetTransformSpaceClear(main)
            : true;
        var metaCtx = new LunarAi003HornetMetaContext
        {
            VelocityXPx = preVelocityX,
            SpaceClear = spaceClear,
            IsClient = main?.Network?.IsClient == true,
        };
        _lunarAi003HornetMeta = StepLunarAi003HornetMeta(
            _lunarAi003HornetMeta, in metaCtx);
        if (_lunarAi003HornetMeta.TransformRequested)
        {
            var queen = main?.SpawnManager?.SpawnLunarEnemy(
                "VortexHornetQueen", GlobalPosition, PillarTypeId);
            if (queen != null)
            {
                queen.Velocity = Vector3.Zero;
                _lunarAi003HornetTransforms++;
            }
            Velocity = Vector3.Zero;
            QueueFree();
            return;
        }
        MaybeSpawnLunarAi003HornetDust(main);

        bool onFloor = ProbeLunarAi003HornetGrounded();
        float halfHeight = LunarAi003HornetHalfHeight();
        float radius = LunarAi003HornetRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;

        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        bool centerLineOfSight = false;
        if (targetValid)
        {
            targetHeading = LunarAi003HornetNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
            centerLineOfSight = LunarAi003HornetWorldCanHit(target);
        }

        bool moved = _lunarAi003HornetHasLastPos &&
            LunarAi003HornetHorizontal(
                GlobalPosition - _lunarAi003HornetLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003HornetLastPos = GlobalPosition;
        _lunarAi003HornetHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003HornetTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003HornetProfile.DayDiscouragedImmune;

        Vector3 heading = LunarAi003HornetNormalize(
            _lunarAi003HornetState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003HornetState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003HornetAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        bool expertJump = false;
        if (targetValid && expert && onFloor &&
            horizontalDistancePx <
                Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx <
                    Enemy.Ai003FighterExpertVerticalLimitPx &&
                centerLineOfSight)
                expertJump = true;
        }

        var fluids = main?.FluidSystem;
        bool wet = fluids != null && (
            fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition -
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition +
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None);
        float maxHealth = Health != null ? Mathf.Max(1, Health.MaxHealth) : 1;
        float lifeFraction = Health != null
            ? Mathf.Clamp((float)Health.CurrentHealth / maxHealth, 0f, 1f)
            : 1f;

        _lunarAi003HornetNeighborDeltas.Clear();
        if (_lunarAi003HornetState.VelocityPx.Y != 0f &&
            _lunarAi003HornetState.Ai2 == 1f)
            CollectLunarAi003HornetNeighborDeltas();

        var ctx = new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = playerOverlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            DoorAhead = false,
            DoorLocked = false,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = false,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
            VortexHornetCenterLineOfSight = centerLineOfSight,
            VortexHornetNeighborDeltasPx = _lunarAi003HornetNeighborDeltas,
        };

        _lunarAi003HornetGrounded = onFloor;
        _lunarAi003HornetState = Enemy.StepAi003FighterState(
            _lunarAi003HornetState, _lunarAi003HornetProfile, ctx);
        if (_lunarAi003HornetState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        Vector3 stateHeading = LunarAi003HornetNormalize(
            _lunarAi003HornetState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003HornetState(ref _lunarAi003HornetState,
            stateHeading, radius, onFloor, stepPossible);
    }

    private void MoveLunarAi003HornetState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = LunarAi003HornetNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = LunarAi003HornetHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003HornetStepUps++;
            }
        }

        Vector3 motion = state.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && state.VelocityPx.Y <= 0f)
                state.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f && state.VelocityPx.Y > 0f)
                state.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal =
                    LunarAi003HornetHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = LunarAi003HornetHorizontal(
                        state.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = state.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    private void MaybeSpawnLunarAi003HornetDust(Main? main)
    {
        if (main == null || main.Network?.IsClient == true) return;
        int denominator = LunarAi003HornetDustRateDenominator(
            _lunarAi003HornetMeta.LocalAi0);
        if (denominator > 1 &&
            GD.RandRange(0, denominator - 1) != 0)
            return;
        Terraria3D.entities.VanillaDustBurst.Spawn(main, GlobalPosition,
            229, 1, 0.35f, 0.6f, 0.4f, 1f, "lunar_enemy_dust", true);
    }

    public void ResetLunarAi003HornetStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003HornetPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003HornetState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003HornetMeta = default;
        _lunarAi003HornetAccumulator = 0f;
        _lunarAi003HornetJustHit = false;
        _lunarAi003HornetHasLastPos = false;
        _lunarAi003HornetLastPos = GlobalPosition;
        _lunarAi003HornetGrounded = true;
        _lunarAi003HornetStepUps = 0;
        _lunarAi003HornetTransforms = 0;
        _lunarAi003HornetNeighborDeltas.Clear();
    }

    public void SetLunarAi003HornetStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003HornetStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003HornetStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003HornetState.Ai0 = ai0;
        _lunarAi003HornetState.Ai1 = ai1;
        _lunarAi003HornetState.Ai2 = ai2;
        _lunarAi003HornetState.Ai3 = ai3;
        _lunarAi003HornetState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003HornetState.Heading = h.Normalized();
                _lunarAi003HornetState.FacingSign =
                    _lunarAi003HornetState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void SetLunarAi003HornetTimerForTest(float localAi0)
    {
        _lunarAi003HornetMeta.LocalAi0 = localAi0;
        _lunarAi003HornetMeta.TransformRequested = false;
    }

    public void AdvanceLunarAi003HornetForTest(int ticks)
    {
        if (!_lunarAi003HornetActive || IsDead) return;
        var target = ResolveLunarAi003HornetPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion() ||
                _lunarAi003HornetTransforms > 0) return;
            bool justHit = _lunarAi003HornetJustHit;
            _lunarAi003HornetJustHit = false;
            StepLunarAi003HornetTick(target, justHit);
        }
    }
}
