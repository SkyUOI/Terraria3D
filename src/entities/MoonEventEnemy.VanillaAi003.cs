using System;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_003 ground-fighter runtime for the Pumpkin/Frost Moon roster:
/// Scarecrows 305-314, Splinterling 326, Zombie Elves 338-340, Gingerbread Man
/// 342, Yeti 343, Nutcracker 348, Spinning Nutcracker 349 and Krampus 351.
/// </summary>
public partial class MoonEventEnemy
{
    private bool _moonAi003Active;
    private Enemy.Ai003FighterProfile _moonAi003Profile;
    private Enemy.Ai003FighterState _moonAi003State;
    private int _moonAi003NpcId;
    private string _moonAi003ProfileType = string.Empty;
    private float _moonAi003Accumulator;
    private bool _moonAi003JustHit;
    private bool _moonAi003HasLastPos;
    private Vector3 _moonAi003LastPos;
    private bool _moonAi003Grounded;
    private int _moonAi003JumpCount;
    private int _moonAi003StepUpCount;

    public bool IsMoonAi003 => _moonAi003Active;
    public int MoonAi003NpcId => _moonAi003NpcId;
    public string MoonAi003ProfileType => _moonAi003ProfileType;
    public float MoonAi003MaxSpeedPx => _moonAi003Profile.BaseMaxSpeedPx;
    public float MoonAi003Ai0 => _moonAi003State.Ai0;
    public float MoonAi003Ai1 => _moonAi003State.Ai1;
    public float MoonAi003Ai2 => _moonAi003State.Ai2;
    public float MoonAi003Ai3 => _moonAi003State.Ai3;
    public int MoonAi003FacingSign => _moonAi003State.FacingSign;
    public Vector3 MoonAi003VelocityPx => _moonAi003State.VelocityPx;
    public Vector3 MoonAi003Heading => _moonAi003State.Heading;
    public bool MoonAi003Grounded => _moonAi003Grounded;
    public bool MoonAi003DespawnEncouraged => _moonAi003State.DespawnEncouraged;
    public int MoonAi003JumpCount => _moonAi003JumpCount;
    public int MoonAi003StepUpCount => _moonAi003StepUpCount;

    public static bool IsMoonAi003GroundNpc(int npcId) => npcId is
        >= 305 and <= 314 or 326 or 338 or 339 or 340 or 342 or 343 or 348 or 349 or 351;

    private static string MoonAi003ProfileName(int npcId) => $"MoonEnemy_{npcId}";

    private bool ConfigureMoonAi003()
    {
        _moonAi003NpcId = NpcId;
        _moonAi003ProfileType = MoonAi003ProfileName(NpcId);
        _moonAi003Profile = Enemy.ResolveAi003FighterProfile(_moonAi003ProfileType);
        _moonAi003Active = _moonAi003Profile.Valid;
        if (!_moonAi003Active) return false;
        IsFlying = false;
        Vector3 heading = new(1f, 0f, 0f);
        var target = ResolveVanillaAiPlayer();
        if (target != null)
        {
            Vector3 delta = target.GlobalPosition + Vector3.Up * 0.85f - GlobalPosition;
            Vector3 flat = new(delta.X, 0f, delta.Z);
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _moonAi003State = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
            VelocityPx = Velocity / (Enemy.Ai003FighterPixel * 60f),
        };
        _moonAi003Accumulator = 0f;
        _moonAi003JustHit = false;
        _moonAi003HasLastPos = false;
        _moonAi003LastPos = GlobalPosition;
        _moonAi003Grounded = true;
        _moonAi003JumpCount = 0;
        _moonAi003StepUpCount = 0;
        return true;
    }

    private void TickVanillaAi003(float dt)
    {
        if (IsDead || dt <= 0f) return;
        if (!_moonAi003Active || _moonAi003NpcId != NpcId ||
            _moonAi003ProfileType != MoonAi003ProfileName(NpcId))
        {
            if (!ConfigureMoonAi003()) return;
        }
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        _moonAi003Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_moonAi003Accumulator);
        if (steps <= 0) return;
        _moonAi003Accumulator -= steps;
        bool justHit = _moonAi003JustHit;
        _moonAi003JustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepMoonAi003Tick(target, justHit && i == 0);
        }
    }

    private CollisionShape3D? MoonAi003ShapeNode() =>
        HitCollider ?? GetNodeOrNull<CollisionShape3D>("HitCollider");

    private float MoonAi003ColliderHalfHeight()
    {
        var node = MoonAi003ShapeNode();
        if (node?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(node.Scale.Y);
        return 0.95f;
    }

    private float MoonAi003ColliderRadius()
    {
        var node = MoonAi003ShapeNode();
        if (node?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(node.Scale.X), Mathf.Abs(node.Scale.Z));
        if (node?.Shape is CapsuleShape3D capsule)
            return capsule.Radius *
                Mathf.Max(Mathf.Abs(node.Scale.X), Mathf.Abs(node.Scale.Z));
        if (node?.Shape is SphereShape3D sphere)
            return sphere.Radius *
                Mathf.Max(Mathf.Abs(node.Scale.X), Mathf.Abs(node.Scale.Z));
        return 0.45f;
    }

    private bool ProbeMoonAi003Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = MoonAi003ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool MoonAi003TopAboveWorldSurface()
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * MoonAi003ColliderHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool MoonAi003WorldCanHit(Player target, float targetOffsetY = 0.8f,
        float selfOffsetY = 0f)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 from = GlobalPosition + Vector3.Up * selfOffsetY;
        Vector3 to = target.GlobalPosition + Vector3.Up * targetOffsetY;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void ProbeMoonAi003Ahead(Vector3 heading, float radius,
        out bool footSolid, out bool torsoBlocked, out bool headBlocked,
        out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = MainScene?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        float halfHeight = MoonAi003ColliderHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 probe = feet + heading * (radius + 0.06f) + Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) => Blocks.IsSolidModel((int)tool.GetVoxel(cell));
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

    private static Vector3 MoonAi003Horizontal(Vector3 value) => new(value.X, 0f, value.Z);

    private static Vector3 MoonAi003Normalize3(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f ? value.Normalized() : Vector3.Zero;
    }

    private void StepMoonAi003Tick(Player target, bool justHit)
    {
        var main = MainScene;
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
            targetHeading = MoonAi003Normalize3(target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeMoonAi003Grounded();
        float halfHeight = MoonAi003ColliderHalfHeight();
        float radius = MoonAi003ColliderRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = MoonAi003TopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_moonAi003Profile.DayDiscouragedImmune;

        bool moved = _moonAi003HasLastPos &&
            MoonAi003Horizontal(GlobalPosition - _moonAi003LastPos)
                .LengthSquared() > 0.00000001f;
        _moonAi003LastPos = GlobalPosition;
        _moonAi003HasLastPos = true;

        Vector3 heading = MoonAi003Normalize3(_moonAi003State.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_moonAi003State.Ai3 < Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid && targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeMoonAi003Ahead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor);

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        bool expertJump = false;
        if (targetValid && expert && onFloor &&
            horizontalDistancePx < Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) / Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx < Enemy.Ai003FighterExpertVerticalLimitPx &&
                MoonAi003WorldCanHit(target))
                expertJump = true;
        }

        var fluids = main?.FluidSystem;
        bool wet = fluids != null && (
            fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition - Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition + Vector3.Up * (halfHeight * 0.8f)) != FluidType.None);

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
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
        };

        _moonAi003Grounded = onFloor;
        _moonAi003State = Enemy.StepAi003FighterState(
            _moonAi003State, _moonAi003Profile, ctx);
        if (_moonAi003State.JumpedThisTick)
            _moonAi003JumpCount++;
        if (_moonAi003State.DespawnEncouraged) _vanillaAiDespawnClock.Encourage(10);
        if (StepVanillaAiDespawnClock(target)) return;

        Vector3 stateHeading = MoonAi003Normalize3(_moonAi003State.Heading);
        float stateAlong = MoonAi003Horizontal(_moonAi003State.VelocityPx).Dot(stateHeading);
        if (onFloor && stepPossible && _moonAi003State.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _moonAi003StepUpCount++;
        }

        Vector3 motion = _moonAi003State.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _moonAi003State.VelocityPx.Y <= 0f)
        {
            _moonAi003State.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _moonAi003State.VelocityPx.Y > 0f)
        {
            _moonAi003State.VelocityPx.Y = 0f;
        }
        Vector3 normalHorizontal = MoonAi003Horizontal(normal);
        if (normalHorizontal.LengthSquared() > 0.01f)
        {
            normalHorizontal = normalHorizontal.Normalized();
            Vector3 horizontal = MoonAi003Horizontal(_moonAi003State.VelocityPx);
            float into = horizontal.Dot(normalHorizontal);
            if (into < 0f)
            {
                horizontal -= normalHorizontal * into;
                _moonAi003State.VelocityPx.X = horizontal.X;
                _moonAi003State.VelocityPx.Z = horizontal.Z;
            }
        }
    }
}
