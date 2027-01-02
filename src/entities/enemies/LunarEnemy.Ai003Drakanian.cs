using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 SolarDrakanian / SolarSpearman 518 runtime
/// (runtime TypeId "SolarDrakanian", SetDefaults 12935-12945; speed-5/.1/.95
/// branch 49145-49188; flag8=true door push, flag25=false, flag10=true stuck
/// counter, flag5 normal jumps; day-discouraged NotDiscouraged default path
/// 50823-50850; transformed from 416 rider AI_075 at 30456).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003DrakanianNpcId = 518;
    public const float LunarAi003DrakanianBaseKnockbackResist = 0.4f;
    public const float LunarAi003SolarDrakanianMaxSpeedPx = 5f;

    /// <summary>
    /// Vanilla GetKnockbackMultiplier_ScaledByDifficulty for type 518's
    /// knockBackResist 0.4: KnockbackToEnemiesMultiplier is 1.0 in
    /// Journey/Classic, 0.9 in Expert, 0.8 in Master/Legendary.
    /// </summary>
    public static float ResolveLunarAi003DrakanianKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003DrakanianBaseKnockbackResist * difficultyMult;
    }

    private bool _lunarAi003DrakanianActive;
    private Enemy.Ai003FighterProfile _lunarAi003DrakanianProfile;
    private Enemy.Ai003FighterState _lunarAi003DrakanianState;
    private float _lunarAi003DrakanianAccumulator;
    private bool _lunarAi003DrakanianJustHit;
    private bool _lunarAi003DrakanianHasLastPos;
    private Vector3 _lunarAi003DrakanianLastPos;
    private bool _lunarAi003DrakanianGrounded;
    private int _lunarAi003DrakanianStepUps;
    private int _lunarAi003DrakanianDoorInteractions;

    public bool IsLunarAi003Drakanian => _lunarAi003DrakanianActive;
    public float LunarAi003DrakanianAi0 => _lunarAi003DrakanianState.Ai0;
    public float LunarAi003DrakanianAi1 => _lunarAi003DrakanianState.Ai1;
    public float LunarAi003DrakanianAi2 => _lunarAi003DrakanianState.Ai2;
    public float LunarAi003DrakanianAi3 => _lunarAi003DrakanianState.Ai3;
    public Vector3 LunarAi003DrakanianVelocityPx => _lunarAi003DrakanianState.VelocityPx;
    public Vector3 LunarAi003DrakanianHeading => _lunarAi003DrakanianState.Heading;
    public int LunarAi003DrakanianFacingSign => _lunarAi003DrakanianState.FacingSign;
    public float LunarAi003DrakanianMaxSpeedPx => _lunarAi003DrakanianProfile.BaseMaxSpeedPx;
    public bool LunarAi003DrakanianDoorPushAllowed =>
        _lunarAi003DrakanianProfile.DoorPushAllowed;
    public bool LunarAi003DrakanianGrounded => _lunarAi003DrakanianGrounded;
    public bool LunarAi003DrakanianDespawnEncouraged =>
        _lunarAi003DrakanianState.DespawnEncouraged;
    public int LunarAi003DrakanianStepUps => _lunarAi003DrakanianStepUps;
    public int LunarAi003DrakanianDoorInteractions =>
        _lunarAi003DrakanianDoorInteractions;

    private void ConfigureLunarAi003Drakanian()
    {
        _lunarAi003DrakanianActive =
            TypeId is "SolarDrakanian" or "SolarSpearman" or
                "Drakanian" or "LunarEnemy_518";
        if (!_lunarAi003DrakanianActive) return;
        _lunarAi003DrakanianProfile =
            Enemy.ResolveAi003FighterProfile("SolarDrakanian");
        if (!_lunarAi003DrakanianProfile.Valid)
        {
            _lunarAi003DrakanianActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003DrakanianKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003DrakanianPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003DrakanianState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003DrakanianAccumulator = 0f;
        _lunarAi003DrakanianJustHit = false;
        _lunarAi003DrakanianHasLastPos = false;
        _lunarAi003DrakanianLastPos = GlobalPosition;
        _lunarAi003DrakanianGrounded = true;
        _lunarAi003DrakanianStepUps = 0;
        _lunarAi003DrakanianDoorInteractions = 0;
    }

    private void SyncLunarAi003DrakanianKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003DrakanianKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003DrakanianPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003DrakanianHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 1.05f;
    }

    private float LunarAi003DrakanianRadius()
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
        return 1.05f;
    }

    private bool ProbeLunarAi003DrakanianGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003DrakanianHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003DrakanianTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003DrakanianHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003DrakanianWorldCanHit(Player target)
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

    private void ProbeLunarAi003DrakanianAhead(Vector3 heading, float radius,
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

        float halfHeight = LunarAi003DrakanianHalfHeight();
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

    private PlacedHouseItem? FindLunarAi003DrakanianDoorAhead(Vector3 heading)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.GetTree() == null || heading.LengthSquared() < 0.000001f)
            return null;
        PlacedHouseItem? result = null;
        float bestDistance = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.IsQueuedForDeletion() ||
                door.GetParent() != main || door.IsOpen) continue;
            Vector3 delta = door.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.Y) > 1.8f) continue;
            Vector3 flat = LunarAi003DrakanianHorizontal(delta);
            float forward = flat.Dot(heading);
            if (forward < 0.15f || forward > 1.7f) continue;
            float lateral = Mathf.Abs(flat.Dot(
                new Vector3(-heading.Z, 0f, heading.X)));
            if (lateral > 1.3f) continue;
            float distance = flat.Length();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                result = door;
            }
        }
        return result;
    }

    private static Vector3 LunarAi003DrakanianHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 LunarAi003DrakanianNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private bool TryTickLunarAi003Drakanian(float dt)
    {
        if (!_lunarAi003DrakanianActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003DrakanianPlayer();
        if (target == null) return true;
        _lunarAi003DrakanianAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003DrakanianAccumulator);
        if (steps <= 0) return true;
        _lunarAi003DrakanianAccumulator -= steps;
        bool justHit = _lunarAi003DrakanianJustHit;
        _lunarAi003DrakanianJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003DrakanianTick(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003DrakanianTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003DrakanianKnockback(main);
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
            targetHeading = LunarAi003DrakanianNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeLunarAi003DrakanianGrounded();
        float halfHeight = LunarAi003DrakanianHalfHeight();
        float radius = LunarAi003DrakanianRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003DrakanianTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003DrakanianProfile.DayDiscouragedImmune;

        bool moved = _lunarAi003DrakanianHasLastPos &&
            LunarAi003DrakanianHorizontal(GlobalPosition - _lunarAi003DrakanianLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003DrakanianLastPos = GlobalPosition;
        _lunarAi003DrakanianHasLastPos = true;

        Vector3 heading = LunarAi003DrakanianNormalize(
            _lunarAi003DrakanianState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003DrakanianState.Ai3 < Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003DrakanianAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        PlacedHouseItem? door = _lunarAi003DrakanianProfile.DoorPushAllowed
            ? FindLunarAi003DrakanianDoorAhead(probeHeading)
            : null;
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        bool doorGraveyardSkipReset = false;
        if (doorAhead && onFloor && graveyard &&
            _lunarAi003DrakanianState.Ai2 >=
                Enemy.Ai003FighterDoorPushTicks - 1f)
            doorGraveyardSkipReset = GD.RandRange(0, 59) == 0;

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        bool expertJump = false;
        if (targetValid && expert && onFloor &&
            horizontalDistancePx < Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx < Enemy.Ai003FighterExpertVerticalLimitPx &&
                LunarAi003DrakanianWorldCanHit(target))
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
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = doorGraveyardSkipReset,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
        };

        _lunarAi003DrakanianGrounded = onFloor;
        _lunarAi003DrakanianState = Enemy.StepAi003FighterState(
            _lunarAi003DrakanianState, _lunarAi003DrakanianProfile, ctx);
        if (_lunarAi003DrakanianState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003DrakanianState.DoorBreakRequested)
        {
            if (door != null && main != null && door.TakeDoor(main))
                _lunarAi003DrakanianDoorInteractions++;
            else
                _lunarAi003DrakanianState.Ai3 =
                    Enemy.Ai003FighterStuckThresholdTicks;
        }
        else if (_lunarAi003DrakanianState.DoorInteractRequested)
        {
            if (door != null && !door.IsDoorLocked && main != null &&
                door.UseDoorFrom(main, GlobalPosition))
                _lunarAi003DrakanianDoorInteractions++;
            else
                _lunarAi003DrakanianState.Ai3 =
                    Enemy.Ai003FighterStuckThresholdTicks;
        }

        Vector3 stateHeading = LunarAi003DrakanianNormalize(
            _lunarAi003DrakanianState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f) stateHeading = heading;
        float stateAlong = LunarAi003DrakanianHorizontal(
            _lunarAi003DrakanianState.VelocityPx).Dot(stateHeading);
        if (onFloor && stepPossible &&
            _lunarAi003DrakanianState.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _lunarAi003DrakanianStepUps++;
        }

        Vector3 motion = _lunarAi003DrakanianState.VelocityPx *
            Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && _lunarAi003DrakanianState.VelocityPx.Y <= 0f)
                _lunarAi003DrakanianState.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f &&
                _lunarAi003DrakanianState.VelocityPx.Y > 0f)
                _lunarAi003DrakanianState.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal =
                    LunarAi003DrakanianHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = LunarAi003DrakanianHorizontal(
                        _lunarAi003DrakanianState.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        _lunarAi003DrakanianState.VelocityPx.X = horizontal.X;
                        _lunarAi003DrakanianState.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = _lunarAi003DrakanianState.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    public void ResetLunarAi003DrakanianStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003DrakanianPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003DrakanianState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003DrakanianAccumulator = 0f;
        _lunarAi003DrakanianJustHit = false;
        _lunarAi003DrakanianHasLastPos = false;
        _lunarAi003DrakanianLastPos = GlobalPosition;
        _lunarAi003DrakanianGrounded = true;
        _lunarAi003DrakanianStepUps = 0;
        _lunarAi003DrakanianDoorInteractions = 0;
    }

    public void SetLunarAi003DrakanianStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003DrakanianStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003DrakanianStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003DrakanianState.Ai0 = ai0;
        _lunarAi003DrakanianState.Ai1 = ai1;
        _lunarAi003DrakanianState.Ai2 = ai2;
        _lunarAi003DrakanianState.Ai3 = ai3;
        _lunarAi003DrakanianState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003DrakanianState.Heading = h.Normalized();
                _lunarAi003DrakanianState.FacingSign =
                    _lunarAi003DrakanianState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003DrakanianForTest(int ticks)
    {
        if (!_lunarAi003DrakanianActive || IsDead) return;
        var target = ResolveLunarAi003DrakanianPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003DrakanianJustHit;
            _lunarAi003DrakanianJustHit = false;
            StepLunarAi003DrakanianTick(target, justHit);
        }
    }
}
