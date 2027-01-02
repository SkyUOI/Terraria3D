using System;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Fixed-60Hz AI_003 runtime for Martian Madness ground/ranged NPCs:
/// 381 Brain Scrambler, 382 Ray Gunner, 383 Martian Officer, 385 Gray
/// Grunt, 386 Martian Engineer, 389 Gigazapper and 391 Scutlix.
/// Uses the pure Enemy.StepAi003FighterState core and adds the Martian
/// projectile / engineer deployment interactions.
/// </summary>
public partial class MartianEnemy
{
    private bool _ai003MartianActive;
    private Enemy.Ai003FighterProfile _ai003MartianProfile;
    private Enemy.Ai003FighterState _ai003MartianState;
    private float _ai003MartianAccumulator;
    private bool _ai003MartianHasLastPos;
    private Vector3 _ai003MartianLastPos;
    private bool _ai003MartianJustHit;
    private int _ai003MartianJumps;
    private int _ai003MartianStepUps;
    private int _ai003MartianDoorInteractions;
    private int _ai003MartianGigaShots;
    private int _ai003MartianEngineerTurrets;
    private int _ai003MartianRangedShots;
    private int _ai003MartianLastRangedShotDamage;
    private Vector3 _ai003MartianLastRangedShotVelocityPx;
    private Vector3 _ai003MartianLastRangedShotOrigin;
    private Vector3 _ai003MartianDisplayVelocity;

    public bool IsAi003Martian => _ai003MartianActive;
    public bool IsAi003MartianRanged =>
        _ai003MartianActive && _ai003MartianProfile.HasMartianRanged;
    public Enemy.Ai003FighterProfile Ai003MartianProfile => _ai003MartianProfile;
    public float Ai003MartianBaseMaxSpeedPx =>
        _ai003MartianProfile.BaseMaxSpeedPx;
    public float Ai003MartianAi0 => _ai003MartianState.Ai0;
    public float Ai003MartianAi1 => _ai003MartianState.Ai1;
    public float Ai003MartianAi2 => _ai003MartianState.Ai2;
    public float Ai003MartianAi3 => _ai003MartianState.Ai3;
    public Vector3 Ai003MartianVelocityPx => _ai003MartianState.VelocityPx;
    public Vector3 Ai003MartianHeading => _ai003MartianState.Heading;
    public int Ai003MartianJumps => _ai003MartianJumps;
    public int Ai003MartianStepUps => _ai003MartianStepUps;
    public int Ai003MartianDoorInteractions => _ai003MartianDoorInteractions;
    public int Ai003MartianGigaShots => _ai003MartianGigaShots;
    public int Ai003MartianEngineerTurrets => _ai003MartianEngineerTurrets;
    public int Ai003MartianRangedShots => _ai003MartianRangedShots;
    public int Ai003MartianLastRangedShotDamage => _ai003MartianLastRangedShotDamage;
    public Vector3 Ai003MartianLastRangedShotVelocityPx =>
        _ai003MartianLastRangedShotVelocityPx;
    public Vector3 Ai003MartianLastRangedShotOrigin =>
        _ai003MartianLastRangedShotOrigin;
    public float Ai003MartianWalkerAimTimer => _ai003MartianState.WalkerAimTimer;
    public float Ai003MartianWalkerAimAngle => _ai003MartianState.WalkerAimAngle;

    public static bool IsAi003MartianNpc(int npcId) => npcId is
        381 or 382 or 383 or 385 or 386 or 389 or 391 or 520;

    private void EnsureAi003MartianConfigured()
    {
        if (_ai003MartianActive) return;
        _ai003MartianProfile =
            Enemy.ResolveAi003FighterProfile($"MartianEnemy_{NpcId}");
        _ai003MartianActive = _ai003MartianProfile.Valid;
        if (!_ai003MartianActive) return;
        _ai003MartianState = new Enemy.Ai003FighterState
        {
            Heading = Vector3.Right,
            FacingSign = 1,
        };
        _ai003MartianAccumulator = 0f;
        _ai003MartianHasLastPos = false;
        _ai003MartianLastPos = GlobalPosition;
        _ai003MartianJustHit = false;
        _ai003MartianJumps = 0;
        _ai003MartianStepUps = 0;
        _ai003MartianDoorInteractions = 0;
        _ai003MartianGigaShots = 0;
        _ai003MartianEngineerTurrets = 0;
        _ai003MartianRangedShots = 0;
        _ai003MartianLastRangedShotDamage = 0;
        _ai003MartianLastRangedShotVelocityPx = Vector3.Zero;
        _ai003MartianLastRangedShotOrigin = Vector3.Zero;
        _ai003MartianDisplayVelocity = Vector3.Zero;
    }

    private static Vector3 MartianAi003Horizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 MartianAi003Normalize(Vector3 value)
    {
        Vector3 horizontal = MartianAi003Horizontal(value);
        return horizontal.LengthSquared() > 0.000001f
            ? horizontal.Normalized()
            : Vector3.Zero;
    }

    private CollisionShape3D? MartianAi003Shape()
    {
        return GetNodeOrNull<CollisionShape3D>("HitCollider");
    }

    private float MartianAi003ColliderHalfHeight()
    {
        var node = MartianAi003Shape();
        if (node?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(node.Scale.Y);
        return 0.65f;
    }

    private float MartianAi003ColliderRadius()
    {
        var node = MartianAi003Shape();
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

    private bool ProbeMartianAi003Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = MartianAi003ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool MartianAi003TopAboveWorldSurface()
    {
        var main = GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * MartianAi003ColliderHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool MartianAi003WorldCanHit(Player target,
        float selfOffsetY = 0f)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 from = GlobalPosition + Vector3.Up * selfOffsetY;
        Vector3 to = target.GlobalPosition;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void ProbeMartianAi003Ahead(Vector3 heading, float radius,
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

        float halfHeight = MartianAi003ColliderHalfHeight();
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
        bool verticallyClear = !footSolid && !torsoBlocked &&
            !headBlocked && !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private PlacedHouseItem? FindMartianAi003DoorAhead(Vector3 heading)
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
            Vector3 flat = MartianAi003Horizontal(delta);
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

    private int CountMartianAi003Npc(int npcId)
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("martian_enemy"))
        {
            if (node is MartianEnemy enemy && GodotObject.IsInstanceValid(enemy) &&
                !enemy.IsDead && !enemy.IsQueuedForDeletion() &&
                enemy.NpcId == npcId)
                count++;
        }
        return count;
    }

    private void TickAi003Martian(float dt)
    {
        if (NpcId == 0 || IsDead || dt <= 0f) return;
        EnsureAi003MartianConfigured();
        if (!_ai003MartianActive) return;
        _ai003MartianAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_ai003MartianAccumulator);
        if (steps <= 0) return;
        _ai003MartianAccumulator -= steps;
        bool justHit = _ai003MartianJustHit;
        _ai003MartianJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi003MartianRuntimeTick(justHit && i == 0);
        }
        _ai003MartianDisplayVelocity = MartianAi003Horizontal(
            _ai003MartianState.VelocityPx) *
            (Enemy.Ai003FighterPixel * 60f);
        Velocity = _ai003MartianDisplayVelocity;
    }

    private void StepAi003MartianRuntimeTick(bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0
                ? players[0] as Player
                : null;
        }
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        if (targetValid && target != null)
        {
            targetHeading = MartianAi003Normalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeMartianAi003Grounded();
        float halfHeight = MartianAi003ColliderHalfHeight();
        float radius = MartianAi003ColliderRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.IsNight == true;
        bool topAboveSurface = MartianAi003TopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool martianInvasion = main?.WorldEvents?.MartianMadnessActive == true;
        bool discouraged = dayAboveSurface && !SpawnedFromStatue && !graveyard &&
            !eclipse && !martianInvasion;

        bool moved = _ai003MartianHasLastPos &&
            MartianAi003Horizontal(GlobalPosition - _ai003MartianLastPos)
                .LengthSquared() > 0.00000001f;
        _ai003MartianLastPos = GlobalPosition;
        _ai003MartianHasLastPos = true;

        float stuckThreshold = 60f;
        Vector3 heading = MartianAi003Normalize(_ai003MartianState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_ai003MartianState.Ai3 < stuckThreshold && !discouraged &&
            targetValid && targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeMartianAi003Ahead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);
        PlacedHouseItem? door = _ai003MartianProfile.DoorPushAllowed
            ? FindMartianAi003DoorAhead(probeHeading)
            : null;
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        bool doorGraveyardSkipReset = false;
        if (doorAhead && onFloor && graveyard &&
            _ai003MartianState.Ai2 >=
                Enemy.Ai003FighterDoorPushTicks - 1f)
            doorGraveyardSkipReset = GD.RandRange(0, 59) == 0;

        bool expert = LootComponent.IsExpertDifficulty(main?.WorldDifficulty);
        bool expertJump = false;
        if (targetValid && target != null && expert && onFloor &&
            horizontalDistancePx < Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx < Enemy.Ai003FighterExpertVerticalLimitPx &&
                MartianAi003WorldCanHit(target))
                expertJump = true;
        }

        bool attackLineOfSight = false;
        bool closeLineOfSight = false;
        if (targetValid && target != null)
        {
            // NPC.cs 50297: Walker 520 start-attack LOS is from
            // base.Top + (0,20), i.e. 35 px above center in Godot Y.
            float attackLosOffsetY = NpcId == 520
                ? Enemy.Ai003FighterMartianWalkerMuzzleUpPx *
                    Enemy.Ai003FighterPixel
                : 0f;
            attackLineOfSight = MartianAi003WorldCanHit(
                target, attackLosOffsetY);
            float closeRangePx = _ai003MartianProfile
                .MartianRangedCloseRangePx;
            bool centerLineOfSight = attackLosOffsetY == 0f
                ? attackLineOfSight
                : MartianAi003WorldCanHit(target);
            closeLineOfSight = targetCenterDistancePx < closeRangePx &&
                centerLineOfSight;
        }
        bool engineerCapReached = false;
        if (_ai003MartianProfile.HasMartianEngineer)
        {
            int turrets = CountMartianAi003Npc(387);
            int engineers = CountMartianAi003Npc(386);
            engineerCapReached = turrets >= 4 * Mathf.Max(1, engineers);
        }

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
            TinyStepOffset = false,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            SwipeTimeAndDepthAllowed = false,
            SwipeTargetHasLineOfSight = false,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = WorldPlan.GetGoodWorld,
            DoorGraveyardSkipReset = doorGraveyardSkipReset,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            MartianAttackLineOfSight = attackLineOfSight,
            MartianCloseLineOfSight = closeLineOfSight,
            EngineerTurretCapReached = engineerCapReached,
            MartianAimStartJitterXPx = GD.RandRange(-40, 40),
            MartianAimStartJitterYPx = GD.RandRange(-40, 40),
            MartianAimFireJitterXPx = GD.RandRange(-100, 100),
            MartianAimFireJitterYPx = GD.RandRange(-100, 100),
            MartianAimFireScaleXPercent = GD.RandRange(85, 115),
            MartianAimFireScaleYPercent = GD.RandRange(85, 115),
            MartianAimFireJitter2XPx = GD.RandRange(-100, 100),
            MartianAimFireJitter2YPx = GD.RandRange(-100, 100),
            MartianAimFireScale2XPercent = GD.RandRange(85, 115),
            MartianAimFireScale2YPercent = GD.RandRange(85, 115),
            GigaZapperCooldownRoll = GD.RandRange(0, 2),
        };

        var state = Enemy.StepAi003FighterState(
            _ai003MartianState, _ai003MartianProfile, ctx);
        _ai003MartianState = state;
        if (state.DespawnEncouraged)
            RequestMartianDespawnEncourage(10);

        if (state.EngineerTurretSpawnRequested &&
            _ai003MartianProfile.HasMartianEngineer)
        {
            TrySpawnEngineerTurretAi003(main);
        }
        if (state.GigaZapperShotTriggered)
            SpawnAi003GigaZapperProjectile(main);
        if (state.ShotTriggered && _ai003MartianProfile.HasMartianRanged)
            SpawnAi003RangedProjectile(main, state);

        if (state.DoorBreakRequested)
        {
            if (door != null && main != null && door.TakeDoor(main))
                _ai003MartianDoorInteractions++;
            else
                _ai003MartianState.Ai3 = stuckThreshold;
        }
        else if (state.DoorInteractRequested)
        {
            if (door != null && !door.IsDoorLocked && main != null &&
                door.UseDoorFrom(main, GlobalPosition))
                _ai003MartianDoorInteractions++;
            else
                _ai003MartianState.Ai3 = stuckThreshold;
        }
        state = _ai003MartianState;

        state = MoveAi003Martian(state, onFloor, stepPossible, radius);
        if (state.JumpedThisTick)
            _ai003MartianJumps++;
        _ai003MartianState = state;
    }

    private Enemy.Ai003FighterState MoveAi003Martian(
        Enemy.Ai003FighterState state, bool onFloor, bool stepPossible,
        float radius)
    {
        Vector3 stateHeading = MartianAi003Normalize(state.Heading);
        float stateAlong = MartianAi003Horizontal(state.VelocityPx)
            .Dot(stateHeading);
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _ai003MartianStepUps++;
        }

        Vector3 motion = state.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return state;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && state.VelocityPx.Y <= 0f)
            state.VelocityPx.Y = 0f;
        else if (normal.Y < -0.5f && state.VelocityPx.Y > 0f)
            state.VelocityPx.Y = 0f;
        Vector3 normalHorizontal = MartianAi003Horizontal(normal);
        if (normalHorizontal.LengthSquared() > 0.01f)
        {
            normalHorizontal = normalHorizontal.Normalized();
            Vector3 horizontal = MartianAi003Horizontal(state.VelocityPx);
            float into = horizontal.Dot(normalHorizontal);
            if (into < 0f)
            {
                horizontal -= normalHorizontal * into;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
            }
        }
        return state;
    }

    private void SpawnAi003RangedProjectile(Main? main,
        Enemy.Ai003FighterState state)
    {
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        float px = Enemy.Ai003FighterPixel;
        float extraUpdates = NpcId is 382 or 520 ? 4f : 1f;
        Vector3 origin = GlobalPosition + state.RangedShotOffsetPx * px;
        Vector3 velocity = state.RangedShotVelocityPx *
            (px * 60f * extraUpdates);
        var projectile = main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, new Color(0.45f, 0.88f, 1f),
            ShotDamage, 0.32f, 60f, Player, Data.Projectile,
            NpcId == 381 ? 4 : 1,
            NpcId == 381 ? 0.05f : 0.06f,
            12f, false, TypeId, this);
        if (projectile == null) return;
        if (NpcId == 381)
        {
            // Vanilla Projectile 436: 3/5 chance Confused (31) for 300 ticks,
            // penetrates once, Item_12 at first update.
            projectile.HitBuffId = "Confused";
            projectile.HitBuffDurationSeconds = 5f;
            projectile.HitBuffChance = 0.6f;
        }
        projectile.AddToGroup("martian_projectile");
        main.Network?.TrackHostBossProjectile(projectile);
        PlayEnemySound("Item_12");
        AttackCount++;
        _ai003MartianRangedShots++;
        _ai003MartianLastRangedShotDamage = ShotDamage;
        _ai003MartianLastRangedShotVelocityPx = state.RangedShotVelocityPx;
        _ai003MartianLastRangedShotOrigin = origin;
    }

    private void SpawnAi003GigaZapperProjectile(Main? main)
    {
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        float px = Enemy.Ai003FighterPixel;
        Vector3 heading = MartianAi003Normalize(_ai003MartianState.Heading);
        if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
        Vector3 origin = GlobalPosition + Vector3.Down * (8f * px);
        // Projectile 437 has extraUpdates=2 (3 updates/tick), speed 6/update.
        Vector3 velocity = heading * (6f * 3f * px * 60f);
        var projectile = main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, new Color(0.45f, 0.88f, 1f),
            ShotDamage, 0.32f, 20f / (3f * 60f), Player,
            "Projectile_437", 1, 0.07f, 12f, false, TypeId, this);
        if (projectile == null) return;
        projectile.HitBuffId = "Electrified";
        projectile.HitBuffDurationSeconds = GD.RandRange(4, 8);
        projectile.HitBuffChance = 1f;
        projectile.AddToGroup("martian_projectile");
        main.Network?.TrackHostBossProjectile(projectile);
        PlayEnemySound("Item_12");
        AttackCount++;
        _ai003MartianGigaShots++;
    }

    private bool TrySpawnEngineerTurretAi003(Main? main)
    {
        if (main == null || main.Network?.IsClient == true) return false;
        var terrain = main.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        bool Solid(Vector3I cell) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        for (int attempt = 0; attempt < 100; attempt++)
        {
            int dx = GD.RandRange(-5, 4);
            int dz = GD.RandRange(-5, 4);
            if (Mathf.Abs(dx) <= 2 && Mathf.Abs(dz) <= 2) continue;
            for (int y = center.Y + 5; y >= center.Y - 5; y--)
            {
                var floorCell = new Vector3I(center.X + dx, y, center.Z + dz);
                if (!Solid(floorCell)) continue;
                bool clear = true;
                for (int k = 1; k <= 4; k++)
                {
                    if (!Solid(floorCell + Vector3I.Up * k)) continue;
                    clear = false;
                    break;
                }
                if (!clear) continue;
                Vector3 spawnPos = terrain.ToGlobal(new Vector3(
                    floorCell.X + 0.5f, floorCell.Y + 1f, floorCell.Z + 0.5f));
                if (main.FluidSystem?.GetFluidAt(spawnPos + Vector3.Up * 0.1f)
                    == FluidType.Lava) continue;
                var turret = Spawn(main, 387, spawnPos);
                if (turret == null) continue;
                TurretsDeployed++;
                _ai003MartianEngineerTurrets++;
                return true;
            }
        }
        return false;
    }

    /// <summary>Deterministic test helper for setting AI_003 state fields.</summary>
    public void SetAi003MartianStateForTest(float ai1, float ai2,
        Vector3 velocityPx)
    {
        EnsureAi003MartianConfigured();
        if (!_ai003MartianActive) return;
        _ai003MartianState.Ai1 = ai1;
        _ai003MartianState.Ai2 = ai2;
        _ai003MartianState.VelocityPx = velocityPx;
        _ai003MartianAccumulator = 0f;
    }

    /// <summary>Deterministic test helper: step the runtime without frame waits.</summary>
    public void AdvanceAi003MartianForTest(int ticks)
    {
        if (!IsAi003MartianNpc(NpcId) || IsDead) return;
        EnsureAi003MartianConfigured();
        if (!_ai003MartianActive) return;
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi003MartianRuntimeTick(false);
        }
        _ai003MartianDisplayVelocity = MartianAi003Horizontal(
            _ai003MartianState.VelocityPx) *
            (Enemy.Ai003FighterPixel * 60f);
        Velocity = _ai003MartianDisplayVelocity;
    }
}
