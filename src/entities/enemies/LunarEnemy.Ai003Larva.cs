using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 Vortex Larva 428 runtime (SetDefaults 12814-12823,
/// localAI[0] 300-tick Transform(427) 48149-48176, slow speed branch
/// 48920-48935, flag5=false 50487-50488, rotation 49622-49627).
/// Reuses the shared Enemy.StepAi003FighterState pure core with the
/// "VortexLarva" profile and adds ground/step-up probes, rotation, dust,
/// and the timer/space-gated Vortex Hornet transform.
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003LarvaNpcId = 428;
    public const float LunarAi003LarvaTransformTicks = 300f;
    public const float LunarAi003LarvaRotationFactor = 0.08f;

    public struct LunarAi003LarvaMetaState
    {
        public float LocalAi0;
        public float Rotation;
        public bool TransformRequested;
    }

    public struct LunarAi003LarvaMetaContext
    {
        public float VelocityXPx;
        public bool Grounded;
        public bool SpaceClear;
        public bool IsClient;
    }

    public static LunarAi003LarvaMetaState StepLunarAi003LarvaMeta(
        LunarAi003LarvaMetaState state, in LunarAi003LarvaMetaContext ctx)
    {
        state.TransformRequested = false;
        state.LocalAi0 += 1f;
        if (state.LocalAi0 >= LunarAi003LarvaTransformTicks &&
            ctx.SpaceClear && !ctx.IsClient)
        {
            state.TransformRequested = true;
            state.LocalAi0 = 0f;
            return state;
        }
        if (ctx.Grounded)
            state.Rotation = 0f;
        else
            state.Rotation += ctx.VelocityXPx * LunarAi003LarvaRotationFactor;
        return state;
    }

    /// <summary>
    /// Vanilla type 428 dust gate: rand.Next(denominator) == 0 with
    /// localAI[0] &lt; 60 / 120 / 180 / 240 / else = 16 / 8 / 4 / 2 / 1.
    /// </summary>
    public static int LunarAi003LarvaDustRateDenominator(float localAi0) =>
        localAi0 < 60f ? 16 :
        localAi0 < 120f ? 8 :
        localAi0 < 180f ? 4 :
        localAi0 < 240f ? 2 : 1;

    private bool _lunarAi003LarvaActive;
    private Enemy.Ai003FighterProfile _lunarAi003LarvaProfile;
    private Enemy.Ai003FighterState _lunarAi003LarvaState;
    private LunarAi003LarvaMetaState _lunarAi003LarvaMeta;
    private float _lunarAi003LarvaAccumulator;
    private bool _lunarAi003LarvaJustHit;
    private bool _lunarAi003LarvaHasLastPos;
    private Vector3 _lunarAi003LarvaLastPos;
    private bool _lunarAi003LarvaGrounded;
    private int _lunarAi003LarvaStepUps;
    private int _lunarAi003LarvaTransforms;

    public bool IsLunarAi003Larva => _lunarAi003LarvaActive;
    public float LunarAi003LarvaAi0 => _lunarAi003LarvaState.Ai0;
    public float LunarAi003LarvaAi1 => _lunarAi003LarvaState.Ai1;
    public float LunarAi003LarvaAi2 => _lunarAi003LarvaState.Ai2;
    public float LunarAi003LarvaAi3 => _lunarAi003LarvaState.Ai3;
    public Vector3 LunarAi003LarvaVelocityPx => _lunarAi003LarvaState.VelocityPx;
    public Vector3 LunarAi003LarvaHeading => _lunarAi003LarvaState.Heading;
    public int LunarAi003LarvaFacingSign => _lunarAi003LarvaState.FacingSign;
    public float LunarAi003LarvaMaxSpeedPx => _lunarAi003LarvaProfile.BaseMaxSpeedPx;
    public bool LunarAi003LarvaNoJump => _lunarAi003LarvaProfile.NoJump;
    public float LunarAi003LarvaLocalAi0 => _lunarAi003LarvaMeta.LocalAi0;
    public float LunarAi003LarvaRotationRadians => _lunarAi003LarvaMeta.Rotation;
    public bool LunarAi003LarvaGrounded => _lunarAi003LarvaGrounded;
    public bool LunarAi003LarvaDespawnEncouraged =>
        _lunarAi003LarvaState.DespawnEncouraged;
    public int LunarAi003LarvaStepUps => _lunarAi003LarvaStepUps;
    public int LunarAi003LarvaTransforms => _lunarAi003LarvaTransforms;

    private void ConfigureLunarAi003Larva()
    {
        _lunarAi003LarvaActive = TypeId == "VortexLarva";
        if (!_lunarAi003LarvaActive) return;
        _lunarAi003LarvaProfile =
            Enemy.ResolveAi003FighterProfile("VortexLarva");
        if (!_lunarAi003LarvaProfile.Valid)
        {
            _lunarAi003LarvaActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        if (Health != null)
            Health.KnockbackResistance = 0f; // vanilla knockBackResist = 1
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003LarvaPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003LarvaState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003LarvaMeta = default;
        _lunarAi003LarvaAccumulator = 0f;
        _lunarAi003LarvaJustHit = false;
        _lunarAi003LarvaHasLastPos = false;
        _lunarAi003LarvaLastPos = GlobalPosition;
        _lunarAi003LarvaGrounded = true;
        _lunarAi003LarvaStepUps = 0;
        _lunarAi003LarvaTransforms = 0;
    }

    private Player? ResolveLunarAi003LarvaPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003LarvaHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.5f;
    }

    private float LunarAi003LarvaRadius()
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
        return 0.5f;
    }

    private bool ProbeLunarAi003LarvaGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003LarvaHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003LarvaTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003LarvaHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003LarvaWorldCanHit(Player target)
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

    private void ProbeLunarAi003LarvaAhead(Vector3 heading, float radius,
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

        float halfHeight = LunarAi003LarvaHalfHeight();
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

    private bool LunarAi003LarvaTransformSpaceClear(Main? main)
    {
        var terrain = main?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = 0; dy <= 1; dy++)
            {
                var cell = new Vector3I(center.X + dx, center.Y + dy, center.Z);
                if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                    return false;
            }
        }
        return true;
    }

    private static Vector3 LunarAi003LarvaHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 LunarAi003LarvaNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private bool TryTickLunarAi003Larva(float dt)
    {
        if (!_lunarAi003LarvaActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003LarvaPlayer();
        if (target == null) return true;
        _lunarAi003LarvaAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003LarvaAccumulator);
        if (steps <= 0) return true;
        _lunarAi003LarvaAccumulator -= steps;
        bool justHit = _lunarAi003LarvaJustHit;
        _lunarAi003LarvaJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003LarvaTick(target, justHit && i == 0);
            if (_lunarAi003LarvaTransforms > 0) return true;
        }
        return true;
    }

    private void StepLunarAi003LarvaTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        bool isClient = main?.Network?.IsClient == true;
        bool spaceClear = LunarAi003LarvaTransformSpaceClear(main);
        // Meta step happens at the top of vanilla AI_003 (48149): timer
        // increment and transform check before movement/rotation.
        var metaCtx = new LunarAi003LarvaMetaContext
        {
            VelocityXPx = 0f,
            Grounded = true,
            SpaceClear = spaceClear,
            IsClient = isClient,
        };
        _lunarAi003LarvaMeta = StepLunarAi003LarvaMeta(
            _lunarAi003LarvaMeta, in metaCtx);
        if (_lunarAi003LarvaMeta.TransformRequested)
        {
            var hornet = main?.SpawnManager?.SpawnLunarEnemy(
                "VortexHornet", GlobalPosition, PillarTypeId);
            if (hornet != null)
            {
                hornet.Velocity = Vector3.Zero;
                _lunarAi003LarvaTransforms++;
            }
            Velocity = Vector3.Zero;
            QueueFree();
            return;
        }
        MaybeSpawnLunarAi003LarvaDust(main);

        bool targetValid = GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        if (targetValid)
        {
            targetHeading = LunarAi003LarvaNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeLunarAi003LarvaGrounded();
        float halfHeight = LunarAi003LarvaHalfHeight();
        float radius = LunarAi003LarvaRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003LarvaTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        // DespawnEncouragement_AIStyle3_Fighters_NotDiscouraged returns true
        // for type 428 (dayImmune): never discouraged.
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003LarvaProfile.DayDiscouragedImmune;

        bool moved = _lunarAi003LarvaHasLastPos &&
            LunarAi003LarvaHorizontal(GlobalPosition - _lunarAi003LarvaLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003LarvaLastPos = GlobalPosition;
        _lunarAi003LarvaHasLastPos = true;

        Vector3 heading = LunarAi003LarvaNormalize(_lunarAi003LarvaState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003LarvaState.Ai3 < Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003LarvaAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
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
            ExpertJumpAvailable = false,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            DoorAhead = false,
            DoorLocked = false,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
        };

        _lunarAi003LarvaGrounded = onFloor;
        _lunarAi003LarvaState = Enemy.StepAi003FighterState(
            _lunarAi003LarvaState, _lunarAi003LarvaProfile, ctx);
        if (_lunarAi003LarvaState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        // Rotation uses pre-collision velocity after AI speed/gravity
        // (vanilla 49622-49627).
        Vector3 stateHeading = LunarAi003LarvaNormalize(
            _lunarAi003LarvaState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f) stateHeading = heading;
        float stateAlong = LunarAi003LarvaHorizontal(
            _lunarAi003LarvaState.VelocityPx).Dot(stateHeading);
        if (Mathf.Abs(_lunarAi003LarvaState.VelocityPx.Y) < 0.0001f)
            _lunarAi003LarvaMeta.Rotation = 0f;
        else
            _lunarAi003LarvaMeta.Rotation +=
                stateAlong * LunarAi003LarvaRotationFactor;
        if (onFloor && stepPossible && _lunarAi003LarvaState.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _lunarAi003LarvaStepUps++;
        }

        Vector3 motion = _lunarAi003LarvaState.VelocityPx *
            Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && _lunarAi003LarvaState.VelocityPx.Y <= 0f)
                _lunarAi003LarvaState.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f && _lunarAi003LarvaState.VelocityPx.Y > 0f)
                _lunarAi003LarvaState.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal = LunarAi003LarvaHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = LunarAi003LarvaHorizontal(
                        _lunarAi003LarvaState.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        _lunarAi003LarvaState.VelocityPx.X = horizontal.X;
                        _lunarAi003LarvaState.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = _lunarAi003LarvaState.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    private void MaybeSpawnLunarAi003LarvaDust(Main? main)
    {
        if (main == null || main.Network?.IsClient == true) return;
        int denominator = LunarAi003LarvaDustRateDenominator(
            _lunarAi003LarvaMeta.LocalAi0);
        if (denominator > 1 &&
            GD.RandRange(0, denominator - 1) != 0)
            return;
        Terraria3D.entities.VanillaDustBurst.Spawn(main, GlobalPosition,
            229, 1, 0.35f, 0.6f, 0.4f, 1f, "lunar_enemy_dust", true);
    }

    public void ResetLunarAi003LarvaStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003LarvaPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003LarvaState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003LarvaMeta = default;
        _lunarAi003LarvaAccumulator = 0f;
        _lunarAi003LarvaJustHit = false;
        _lunarAi003LarvaHasLastPos = false;
        _lunarAi003LarvaLastPos = GlobalPosition;
        _lunarAi003LarvaGrounded = true;
        _lunarAi003LarvaStepUps = 0;
    }

    public void SetLunarAi003LarvaStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003LarvaStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003LarvaStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003LarvaState.Ai0 = ai0;
        _lunarAi003LarvaState.Ai1 = ai1;
        _lunarAi003LarvaState.Ai2 = ai2;
        _lunarAi003LarvaState.Ai3 = ai3;
        _lunarAi003LarvaState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003LarvaState.Heading = h.Normalized();
                _lunarAi003LarvaState.FacingSign =
                    _lunarAi003LarvaState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void SetLunarAi003LarvaTimerForTest(float localAi0)
    {
        _lunarAi003LarvaMeta.LocalAi0 = localAi0;
        _lunarAi003LarvaMeta.TransformRequested = false;
    }

    public void SetLunarAi003LarvaRotationForTest(float rotation)
    {
        _lunarAi003LarvaMeta.Rotation = rotation;
    }

    public void AdvanceLunarAi003LarvaForTest(int ticks)
    {
        if (!_lunarAi003LarvaActive || IsDead) return;
        var target = ResolveLunarAi003LarvaPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion() ||
                _lunarAi003LarvaTransforms > 0) return;
            bool justHit = _lunarAi003LarvaJustHit;
            _lunarAi003LarvaJustHit = false;
            StepLunarAi003LarvaTick(target, justHit);
        }
    }
}
