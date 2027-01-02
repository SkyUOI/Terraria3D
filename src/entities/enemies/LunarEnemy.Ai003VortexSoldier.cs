using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 VortexSoldier 429 runtime (runtime TypeId "Vortexian",
/// SetDefaults 12802-12813; speed-4 branch 48743-48816; flag8=true door push,
/// flag10=true stuck counter, flag5 normal jumps; NotDiscouraged always true
/// via DespawnEncouragement case 429).
/// </summary>
public partial class LunarEnemy
{
    public const float LunarAi003VortexSoldierBaseKnockbackResist = 0.6f;
    public const float LunarAi003VortexSoldierMaxSpeedPx = 4f;

    /// <summary>
    /// Vanilla GetKnockbackMultiplier_ScaledByDifficulty for type 429's
    /// knockBackResist 0.6: KnockbackToEnemiesMultiplier is 1.0 in
    /// Journey/Classic, 0.9 in Expert, 0.8 in Master/Legendary.
    /// </summary>
    public static float ResolveLunarAi003VortexSoldierKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003VortexSoldierBaseKnockbackResist * difficultyMult;
    }

    private bool _lunarAi003SoldierActive;
    private Enemy.Ai003FighterProfile _lunarAi003SoldierProfile;
    private Enemy.Ai003FighterState _lunarAi003SoldierState;
    private float _lunarAi003SoldierAccumulator;
    private bool _lunarAi003SoldierJustHit;
    private bool _lunarAi003SoldierHasLastPos;
    private Vector3 _lunarAi003SoldierLastPos;
    private bool _lunarAi003SoldierGrounded;
    private int _lunarAi003SoldierStepUps;
    private int _lunarAi003SoldierDoorInteractions;

    public bool IsLunarAi003VortexSoldier => _lunarAi003SoldierActive;
    public float LunarAi003SoldierAi0 => _lunarAi003SoldierState.Ai0;
    public float LunarAi003SoldierAi1 => _lunarAi003SoldierState.Ai1;
    public float LunarAi003SoldierAi2 => _lunarAi003SoldierState.Ai2;
    public float LunarAi003SoldierAi3 => _lunarAi003SoldierState.Ai3;
    public Vector3 LunarAi003SoldierVelocityPx => _lunarAi003SoldierState.VelocityPx;
    public Vector3 LunarAi003SoldierHeading => _lunarAi003SoldierState.Heading;
    public int LunarAi003SoldierFacingSign => _lunarAi003SoldierState.FacingSign;
    public float LunarAi003SoldierMaxSpeedPx => _lunarAi003SoldierProfile.BaseMaxSpeedPx;
    public bool LunarAi003SoldierDoorPushAllowed =>
        _lunarAi003SoldierProfile.DoorPushAllowed;
    public bool LunarAi003SoldierGrounded => _lunarAi003SoldierGrounded;
    public bool LunarAi003SoldierDespawnEncouraged =>
        _lunarAi003SoldierState.DespawnEncouraged;
    public int LunarAi003SoldierStepUps => _lunarAi003SoldierStepUps;
    public int LunarAi003SoldierDoorInteractions =>
        _lunarAi003SoldierDoorInteractions;

    private void ConfigureLunarAi003VortexSoldier()
    {
        _lunarAi003SoldierActive =
            TypeId is "Vortexian" or "VortexSoldier";
        if (!_lunarAi003SoldierActive) return;
        _lunarAi003SoldierProfile =
            Enemy.ResolveAi003FighterProfile("VortexSoldier");
        if (!_lunarAi003SoldierProfile.Valid)
        {
            _lunarAi003SoldierActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003VortexSoldierKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003SoldierPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003SoldierState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003SoldierAccumulator = 0f;
        _lunarAi003SoldierJustHit = false;
        _lunarAi003SoldierHasLastPos = false;
        _lunarAi003SoldierLastPos = GlobalPosition;
        _lunarAi003SoldierGrounded = true;
        _lunarAi003SoldierStepUps = 0;
        _lunarAi003SoldierDoorInteractions = 0;
    }

    private void SyncLunarAi003VortexSoldierKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003VortexSoldierKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003SoldierPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003SoldierHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.75f;
    }

    private float LunarAi003SoldierRadius()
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
        return 0.75f;
    }

    private bool ProbeLunarAi003SoldierGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003SoldierHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003SoldierTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003SoldierHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003SoldierWorldCanHit(Player target)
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

    private void ProbeLunarAi003SoldierAhead(Vector3 heading, float radius,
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

        float halfHeight = LunarAi003SoldierHalfHeight();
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

    private PlacedHouseItem? FindLunarAi003SoldierDoorAhead(Vector3 heading)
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
            Vector3 flat = LunarAi003SoldierHorizontal(delta);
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

    private static Vector3 LunarAi003SoldierHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 LunarAi003SoldierNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private bool TryTickLunarAi003VortexSoldier(float dt)
    {
        if (!_lunarAi003SoldierActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003SoldierPlayer();
        if (target == null) return true;
        _lunarAi003SoldierAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003SoldierAccumulator);
        if (steps <= 0) return true;
        _lunarAi003SoldierAccumulator -= steps;
        bool justHit = _lunarAi003SoldierJustHit;
        _lunarAi003SoldierJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003SoldierTick(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003SoldierTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003VortexSoldierKnockback(main);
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
            targetHeading = LunarAi003SoldierNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeLunarAi003SoldierGrounded();
        float halfHeight = LunarAi003SoldierHalfHeight();
        float radius = LunarAi003SoldierRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003SoldierTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003SoldierProfile.DayDiscouragedImmune;

        bool moved = _lunarAi003SoldierHasLastPos &&
            LunarAi003SoldierHorizontal(GlobalPosition - _lunarAi003SoldierLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003SoldierLastPos = GlobalPosition;
        _lunarAi003SoldierHasLastPos = true;

        Vector3 heading = LunarAi003SoldierNormalize(
            _lunarAi003SoldierState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003SoldierState.Ai3 < Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003SoldierAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        PlacedHouseItem? door = _lunarAi003SoldierProfile.DoorPushAllowed
            ? FindLunarAi003SoldierDoorAhead(probeHeading)
            : null;
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        bool doorGraveyardSkipReset = false;
        if (doorAhead && onFloor && graveyard &&
            _lunarAi003SoldierState.Ai2 >=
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
                LunarAi003SoldierWorldCanHit(target))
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

        _lunarAi003SoldierGrounded = onFloor;
        _lunarAi003SoldierState = Enemy.StepAi003FighterState(
            _lunarAi003SoldierState, _lunarAi003SoldierProfile, ctx);
        if (_lunarAi003SoldierState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003SoldierState.DoorBreakRequested)
        {
            if (door != null && main != null && door.TakeDoor(main))
                _lunarAi003SoldierDoorInteractions++;
            else
                _lunarAi003SoldierState.Ai3 =
                    Enemy.Ai003FighterStuckThresholdTicks;
        }
        else if (_lunarAi003SoldierState.DoorInteractRequested)
        {
            if (door != null && !door.IsDoorLocked && main != null &&
                door.UseDoorFrom(main, GlobalPosition))
                _lunarAi003SoldierDoorInteractions++;
            else
                _lunarAi003SoldierState.Ai3 =
                    Enemy.Ai003FighterStuckThresholdTicks;
        }

        Vector3 stateHeading = LunarAi003SoldierNormalize(
            _lunarAi003SoldierState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f) stateHeading = heading;
        float stateAlong = LunarAi003SoldierHorizontal(
            _lunarAi003SoldierState.VelocityPx).Dot(stateHeading);
        if (onFloor && stepPossible &&
            _lunarAi003SoldierState.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _lunarAi003SoldierStepUps++;
        }

        Vector3 motion = _lunarAi003SoldierState.VelocityPx *
            Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && _lunarAi003SoldierState.VelocityPx.Y <= 0f)
                _lunarAi003SoldierState.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f &&
                _lunarAi003SoldierState.VelocityPx.Y > 0f)
                _lunarAi003SoldierState.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal =
                    LunarAi003SoldierHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = LunarAi003SoldierHorizontal(
                        _lunarAi003SoldierState.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        _lunarAi003SoldierState.VelocityPx.X = horizontal.X;
                        _lunarAi003SoldierState.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = _lunarAi003SoldierState.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    public void ResetLunarAi003SoldierStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003SoldierPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003SoldierState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003SoldierAccumulator = 0f;
        _lunarAi003SoldierJustHit = false;
        _lunarAi003SoldierHasLastPos = false;
        _lunarAi003SoldierLastPos = GlobalPosition;
        _lunarAi003SoldierGrounded = true;
        _lunarAi003SoldierStepUps = 0;
        _lunarAi003SoldierDoorInteractions = 0;
    }

    public void SetLunarAi003SoldierStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003SoldierStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003SoldierStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003SoldierState.Ai0 = ai0;
        _lunarAi003SoldierState.Ai1 = ai1;
        _lunarAi003SoldierState.Ai2 = ai2;
        _lunarAi003SoldierState.Ai3 = ai3;
        _lunarAi003SoldierState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003SoldierState.Heading = h.Normalized();
                _lunarAi003SoldierState.FacingSign =
                    _lunarAi003SoldierState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003SoldierForTest(int ticks)
    {
        if (!_lunarAi003SoldierActive || IsDead) return;
        var target = ResolveLunarAi003SoldierPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003SoldierJustHit;
            _lunarAi003SoldierJustHit = false;
            StepLunarAi003SoldierTick(target, justHit);
        }
    }
}
