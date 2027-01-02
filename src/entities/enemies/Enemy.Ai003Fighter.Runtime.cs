using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

public partial class Enemy
{
    private void ConfigureAi003Fighter()
    {
        _ai003FighterProfile = ResolveAi003FighterProfile(TypeId);
        _ai003FighterActive = _ai003FighterProfile.Valid;
        if (!_ai003FighterActive) return;
        _ai003FighterBaseContactDamage = ContactDamage;
        if (_ai003FighterProfile.HasGoblinSummoner)
            _ai003GoblinBaseDefense = Health?.Defense ?? 0;
        ResetAi003FighterState();
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void ResetAi003FighterState()
    {
        _ai003FighterState = new Ai003FighterState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Alpha = _ai003FighterProfile.HasPsychoStealth
                ? Ai003FighterPsychoAlphaHidden
                : _ai003FighterProfile.HasZombieMerman
                    ? Ai003FighterZombieMermanAlphaStart : 0f,
        };
        _ai003FighterTickAccumulator = 0f;
        _ai003FighterJustHit = false;
        _ai003FighterHasLastPos = false;
        _ai003FighterLastPos = GlobalPosition;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        if (_ai003FighterProfile.HasSwipeAttack &&
            ContactDamage != _ai003FighterBaseContactDamage)
            ContactDamage = _ai003FighterBaseContactDamage;
        _ai003FighterNailheadShotsFired = 0;
        _ai003FighterNailheadLastShotDamage = 0;
        _ai003FighterNailheadLastVolleyCount = 0;
        _ai003FighterEyezorShotsFired = 0;
        _ai003FighterEyezorLastShotDamage = 0;
        _ai003FighterEyezorLastShotVelocityPx = Vector3.Zero;
        _ai003FighterIceGolemShotsFired = 0;
        _ai003FighterIceGolemLastShotDamage = 0;
        _ai003FighterIceGolemLastShotVelocityPx = Vector3.Zero;
        _ai003FighterClownBombsThrown = 0;
        _ai003FighterClownTeethSpawned = 0;
        _ai003FighterJumps = 0;
        _ai003FighterStepUps = 0;
        _ai003FighterDoorInteractions = 0;
        _ai003FighterLunges = 0;
        _ai003FighterLihzahrdTransforms = 0;
        _ai003DesertScorpionWallTransforms = 0;
        _ai003WallTransforms = 0;
        _ai003FighterCreeperRecluseShotsFired = 0;
        _ai003FighterChaosTeleports = 0;
        _ai003FighterVampireBatTransforms = 0;
        _ai003FighterGnomePetrified = false;
        _ai003FighterRockGolemShotsFired = 0;
        _ai003FighterRockGolemLastShotDamage = 0;
        _ai003FighterRockGolemLastShotVelocityPx = Vector3.Zero;
        _ai003FighterRockGolemBouldersSpawned = 0;
        if (_ai003FighterProfile.HasGoblinSummoner)
            ResetAi003GoblinSummonerState();
        if (_ai003FighterProfile.HasGraniteGolem)
            DamageImmune = false;
    }

    private void ApplyAi003LihzahrdCrawlerTransform()
    {
        if (TypeId != "Lihzahrd" || !_ai003FighterProfile.HasLihzahrd)
            return;
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get("LihzahrdCrawler");
        var newStats = NpcDifficultyScaling.ApplyForEntity(this, "LihzahrdCrawler", newData);
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : NpcDifficultyScaling.ApplyForEntity(this, TypeId, oldData).LifeMax;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(
            oldLife, oldMax, newStats.LifeMax);
        TypeId = "LihzahrdCrawler";
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newStats.Damage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newStats.LifeMax;
            Health.CurrentHealth = newLife;
            Health.Defense = newStats.Defense;
            Health.KnockbackResistance = newStats.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable("LihzahrdCrawler");
        _ai003FighterProfile = ResolveAi003FighterProfile("LihzahrdCrawler");
        _ai003FighterBaseContactDamage = ContactDamage;
        _ai003FighterLihzahrdTransforms++;

        // Transform(199) swaps sprite/collider defaults and visuals while
        // preserving the same NPC entity and post-Step fighter state.
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;
    }

    /// <summary>
    /// Approximate vanilla Collision.TryChangingSizeFromBottomCenter for the
    /// ground/wall creeper hitbox swap by requiring clear upward headroom.
    /// The 3D mapping keeps the entity bottom anchor unchanged.
    /// </summary>
    private bool Ai003WallTransformSpaceAvailable(string targetTypeId)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        using var hit = tool.Raycast(GlobalPosition + Vector3.Up * 0.2f,
            Vector3.Up, 0.45f);
        return hit == null;
    }

    /// <summary>
    /// Vanilla NPC.NPCCanStickToWalls (NPC.cs 47248-47265): scan the 3x3 tile
    /// grid around center and count cells with background walls > 4. In 3D a
    /// background wall is a wall face opening into the air cell, so each of
    /// the 3x3 XY cells at the enemy's Z column counts once when any face has
    /// a wall. The adjusted transformed hitbox center is approximated at the
    /// current center (see tracker deviations).
    /// </summary>
    private bool Ai003CanStickToWalls()
    {
        var walls = Player?.MainScene?.Walls;
        if (walls == null) return false;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        int walledCells = 0;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector3I cell = center + new Vector3I(dx, dy, 0);
                bool hasWall = false;
                for (int i = 0; i < Ai003WallNormals.Length; i++)
                {
                    Vector3I normal = Ai003WallNormals[i];
                    if (walls.HasWall(cell - normal, normal))
                    {
                        hasWall = true;
                        break;
                    }
                }
                if (!hasWall) continue;
                walledCells++;
                if (walledCells > 4) return true;
            }
        }
        return false;
    }

    private void ApplyTransformedNpcDefaults(string newTypeId)
    {
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get(newTypeId);
        var newStats = NpcDifficultyScaling.ApplyForEntity(this, newTypeId, newData);
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : NpcDifficultyScaling.ApplyForEntity(this, TypeId, oldData).LifeMax;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(oldLife, oldMax,
            newStats.LifeMax);
        TypeId = newTypeId;
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newStats.Damage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newStats.LifeMax;
            Health.CurrentHealth = newLife;
            Health.Defense = newStats.Defense;
            Health.KnockbackResistance = newStats.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable(newTypeId);

        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;
    }

    private void ApplyAi003WallTransform()
    {
        string targetTypeId = _ai003FighterProfile.WallTransformTypeId;
        if (string.IsNullOrEmpty(targetTypeId) ||
            !_ai003FighterProfile.HasWallTransform ||
            !EntityRegistry.Exists(targetTypeId))
            return;
        ApplyTransformedNpcDefaults(targetTypeId);
        _ai003FighterActive = false;
        _ai003FighterProfile = default;
        _ai003FighterState = default;
        _ai003FighterTickAccumulator = 0f;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        _ai003WallTransforms++;
        if (targetTypeId == "DesertScorpionWall")
            _ai003DesertScorpionWallTransforms++;
        ConfigureWallCreeperAi040();
        // Vanilla Transform(...) clears ai[] then sets localAI[1]=12; because
        // the new type is a wall form, the ground-form decrement at 49682 is
        // skipped on this tick, so cooldown starts at 12.
        _wallCreeperState.LocalAi1 = Ai003FighterWallTransformCooldownTicks;
    }

    private void ApplyWallCreeperGroundTransform(string groundTypeId)
    {
        if (string.IsNullOrEmpty(groundTypeId) ||
            !EntityRegistry.Exists(groundTypeId))
            return;
        ApplyTransformedNpcDefaults(groundTypeId);
        _wallCreeperAi040Active = false;
        _wallCreeperKind = WallCreeperAi040Kind.None;
        _wallCreeperState = default;
        _wallCreeperTickAccumulator = 0f;
        _wallCreeperJustHit = false;
        _wallCreeperPrevCollideX = false;
        _wallCreeperPrevCollideY = false;
        _wallCreeperPrevCollideZ = false;
        _wallCreeperOldVelocityPx = Vector3.Zero;
        _wallCreeperGroundTransforms++;
        ConfigureAi003Fighter();
        // Vanilla AI_040 Transform clears ai[] and sets localAI[1]=12 after
        // the type becomes a ground form, so 25193 does not decrement here.
        _ai003FighterState.LocalAi1 = Ai003FighterWallTransformCooldownTicks;
    }

    private void ApplyAi003VampireBatTransform()
    {
        if (TypeId != "Vampire" || !_ai003FighterProfile.HasVampire)
            return;
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get("VampireBat");
        var newStats = NpcDifficultyScaling.ApplyForEntity(this, "VampireBat", newData);
        Vector3 preservedVelocity = _ai003FighterState.VelocityPx;
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : NpcDifficultyScaling.ApplyForEntity(this, TypeId, oldData).LifeMax;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(
            oldLife, oldMax, newStats.LifeMax);
        TypeId = "VampireBat";
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newStats.Damage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newStats.LifeMax;
            Health.CurrentHealth = newLife;
            Health.Defense = newStats.Defense;
            Health.KnockbackResistance = newStats.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable("VampireBat");
        _ai003FighterVampireBatTransforms++;

        // Transform(158) swaps sprite/model defaults while preserving the same
        // entity, its bottom anchor, velocity and health ratio.
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;

        _ai003FighterActive = false;
        _ai003FighterProfile = default;
        _ai003FighterState = default;
        _ai003FighterTickAccumulator = 0f;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        ConfigureDemon();
        _demonState.VelocityPxPerTick = preservedVelocity;
    }

    private float Ai003ColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.95f;
    }

    private float Ai003ColliderRadius()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        return 0.45f;
    }

    private static bool Ai003WallAllowsWind(string wallId)
    {
        if (string.IsNullOrEmpty(wallId)) return true;
        return WallCatalog.TryGetWallId(wallId, out int wallType) &&
            wallType is 150 or 138 or 145 or 107 or 152 or 140 or 139 or 141
                or 106 or 245 or 315 or 317;
    }

    private bool Ai003GnomeInPlaceWithWind(Main main, float halfHeight,
        float radius)
    {
        var terrain = main.Terrain;
        if (terrain == null) return false;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * halfHeight);
        int topX = Mathf.FloorToInt(localTop.X);
        int topY = Mathf.FloorToInt(localTop.Y);
        int topZ = Mathf.FloorToInt(localTop.Z);
        // WorldGen.DoesWindBlowAtThisHeight in normal worlds: above surface.
        if (topY <= BiomeDetector.GetSurfaceHeight(topX, topZ))
            return false;

        Vector3 localMin = terrain.ToLocal(GlobalPosition -
            new Vector3(radius, halfHeight, radius));
        Vector3 localMax = terrain.ToLocal(GlobalPosition +
            new Vector3(radius, halfHeight, radius));
        int minX = Mathf.FloorToInt(localMin.X);
        int maxX = Mathf.FloorToInt(localMax.X);
        int minY = Mathf.FloorToInt(localMin.Y);
        int maxY = Mathf.FloorToInt(localMax.Y);
        int minZ = Mathf.FloorToInt(localMin.Z);
        int maxZ = Mathf.FloorToInt(localMax.Z);
        var fluids = main.FluidSystem;
        var walls = main.Walls;
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector3I cell = new(x, y, z);
                    if (fluids != null)
                    {
                        Vector3 worldCenter = terrain.ToGlobal(
                            new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                        if (fluids.GetFluidAt(worldCenter) != FluidType.None)
                            return false;
                    }
                    if (walls == null) continue;
                    foreach (Vector3I normal in Ai003WallNormals)
                    {
                        Vector3I solidCell = cell - normal;
                        if (!walls.HasWall(solidCell, normal)) continue;
                        if (!Ai003WallAllowsWind(
                                walls.GetWallId(solidCell, normal)))
                            return false;
                    }
                }
            }
        }
        return true;
    }

    private bool Ai003GnomeShouldTurnToStone(float halfHeight, float radius)
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * halfHeight);
        if (WorldPlan.RemixTerrainActive)
        {
            // NPC.cs 47277-47278: Don't Dig Up gnomes petrify in the deepest
            // 350-tile band instead of the daytime wind rule.
            return localTop.Y < WorldPlan.MinWorldY + 350f;
        }
        bool night = main.DayCycleNode?.IsNight == true;
        if (night) return false;
        return Ai003GnomeInPlaceWithWind(main, halfHeight, radius);
    }

    private bool TryGetAi003GnomePetrifyOrigin(out Vector3I origin,
        out bool furnitureFits)
    {
        origin = default;
        furnitureFits = false;
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 localFeet = terrain.ToLocal(GlobalPosition -
            Vector3.Up * Ai003ColliderHalfHeight());
        int cellX = Mathf.FloorToInt(localFeet.X);
        int cellZ = Mathf.FloorToInt(localFeet.Z);
        int floorY = Mathf.FloorToInt(localFeet.Y - 0.05f);
        var floorCell = new Vector3I(cellX, floorY, cellZ);
        if (!Blocks.IsSolidModel((int)tool.GetVoxel(floorCell)))
            return false;
        origin = floorCell + Vector3I.Up;
        Vector2I size = PlacedHouseItem.FloorSize("GardenGnome");
        furnitureFits = size != Vector2I.Zero &&
            PlacedHouseItem.FloorFits(main, origin, size);
        return true;
    }

    private bool Ai003GnomeCeilingBlocked(Main? main, float halfHeight)
    {
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 localFeet = terrain.ToLocal(GlobalPosition -
            Vector3.Up * halfHeight);
        int cellX = Mathf.FloorToInt(localFeet.X);
        int cellZ = Mathf.FloorToInt(localFeet.Z);
        int floorY = Mathf.FloorToInt(localFeet.Y - 0.05f);
        var ceilingCell = new Vector3I(
            cellX, floorY + Ai003FighterGnomeCeilingCheckUpVoxels, cellZ);
        return Blocks.IsSolidModel((int)tool.GetVoxel(ceilingCell));
    }

    private void SpawnAi003GnomeDust(Main? main, int count)
    {
        if (main == null || count <= 0) return;
        VanillaDustBurst.Spawn(main,
            GlobalPosition + Vector3.Up * 0.2f, 43, count,
            0.25f, 0.5f, 0.45f, 0.5f, "gore_gnome");
    }

    private void ApplyAi003GnomePetrify(Vector3I origin)
    {
        if (TypeId != "Gnome" || !_ai003FighterProfile.HasGnome)
            return;
        var main = Player?.MainScene;
        if (main?.Terrain == null) return;
        Vector2I size = PlacedHouseItem.FloorSize("GardenGnome");
        if (size == Vector2I.Zero ||
            !PlacedHouseItem.FloorFits(main, origin, size))
            return;
        var furniture = PlacedHouseItem.SpawnSyncedFurniture(
            main, "GardenGnome", origin, isNetworkProxy: false);
        if (furniture == null) return;
        main.Network?.NotifyFurniturePlaced(furniture);
        SpawnAi003GnomeDust(main, 5);

        // Vanilla sets life=0/active=false directly after placing tile 567 and
        // still tallies the kill/banner without running the normal loot path.
        _ai003FighterGnomePetrified = true;
        _ai003FighterActive = false;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        Velocity = Vector3.Zero;
        if (Health != null)
            Health.CurrentHealth = 0;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.CreditBannerKill(TypeId);
        main.WorldEvents?.RecordEnemyKill(TypeId);
        main.Network?.NotifyEntityDied(this);
        Terraria3D.modding.hooks.HookManager.Fire("OnPreKill", this);
        Terraria3D.modding.hooks.HookManager.Fire("OnKill", this);
        QueueFree();
    }

    private bool ProbeAi003Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool Ai003TopAboveWorldSurface()
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * Ai003ColliderHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool Ai003WorldCanHit(Player target, float targetOffsetY = 0.8f,
        float selfOffsetY = 0f)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 from = GlobalPosition + Vector3.Up * selfOffsetY;
        Vector3 to = target.GlobalPosition + Vector3.Up * targetOffsetY;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool TryResolveAi003ChaosTeleportFloorCell(
        Player target, out Vector3I floorCell)
    {
        floorCell = Ai003ChaosTeleportFloorCellOverride;
        if (floorCell.X != int.MinValue) return true;

        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I selfCell = FluidSystem.WorldToCell(GlobalPosition);
        Vector3I targetCell = FluidSystem.WorldToCell(target.GlobalPosition);
        int manhattan = Mathf.Abs(selfCell.X - targetCell.X) +
            Mathf.Abs(selfCell.Y - targetCell.Y) +
            Mathf.Abs(selfCell.Z - targetCell.Z);
        if (manhattan * 16 > 2000) return false;

        int range = Ai003FighterChaosElementalTeleportSearchRadiusTiles;
        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 selfFeet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 predictedPlayer = target.GlobalPosition +
            target.Velocity * (20f / 60f);
        float clearLimit = Ai003FighterChaosElementalTeleportTelefragTiles *
            Constants.BlockSize + 0.75f;
        bool Solid(Vector3I cell)
        {
            int model = (int)tool.GetVoxel(cell);
            return model != 0 && Blocks.IsSolidModel(model);
        }
        bool IntersectsPlayer(Vector3 point, Vector3 playerPos)
        {
            Vector3 delta = point - playerPos;
            return Mathf.Abs(delta.X) <= clearLimit &&
                Mathf.Abs(delta.Y) <= clearLimit &&
                Mathf.Abs(delta.Z) <= clearLimit;
        }

        for (int attempt = 0;
             attempt < Ai003FighterChaosElementalTeleportAttempts; attempt++)
        {
            int fx = targetCell.X + GD.RandRange(-range, range);
            int fz = targetCell.Z + GD.RandRange(-range, range);
            int startY = targetCell.Y + GD.RandRange(-range, range);
            for (int fy = startY; fy >= targetCell.Y - range; fy--)
            {
                Vector3I cell = new(fx, fy, fz);
                if (!Solid(cell)) continue;
                Vector3 topWorld = terrain.ToGlobal(
                    new Vector3(fx + 0.5f, fy + 1f, fz + 0.5f));
                if (Mathf.Abs(topWorld.X - selfFeet.X) <=
                        Constants.BlockSize * 1.01f &&
                    Mathf.Abs(topWorld.Z - selfFeet.Z) <=
                        Constants.BlockSize * 1.01f &&
                    Mathf.Abs(topWorld.Y - selfFeet.Y) <=
                        Constants.BlockSize * 1.01f)
                    continue;
                bool clear = true;
                for (int dx = -1; dx <= 1 && clear; dx++)
                {
                    for (int dz = -1; dz <= 1 && clear; dz++)
                    {
                        for (int up = 1; up <= 4; up++)
                        {
                            if (!Solid(new Vector3I(fx + dx, fy + up, fz + dz)))
                                continue;
                            clear = false;
                            break;
                        }
                    }
                }
                if (!clear) continue;
                Vector3 candidateCenter = topWorld +
                    Vector3.Up * (halfHeight + 0.02f);
                if (IntersectsPlayer(candidateCenter, target.GlobalPosition) ||
                    IntersectsPlayer(candidateCenter, predictedPlayer))
                    break;
                floorCell = cell;
                return true;
            }
        }
        return false;
    }

    private void ApplyAi003ChaosTeleport(Vector3I floorCell)
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return;
        Vector3 topWorld = terrain.ToGlobal(new Vector3(
            floorCell.X + 0.5f, floorCell.Y + 1f, floorCell.Z + 0.5f));
        GlobalPosition = topWorld +
            Vector3.Up * (Ai003ColliderHalfHeight() + 0.02f);
        _ai003FighterState.Ai3 = Ai003FighterChaosElementalTeleportReset;
        Velocity = Vector3.Zero;
        _ai003FighterChaosTeleports++;
    }

    private void ProbeAi003Ahead(Vector3 heading, float radius,
        out bool footSolid, out bool torsoBlocked, out bool headBlocked,
        out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 probe = feet + heading * (radius + 0.06f) + Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) => Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        footSolid = Solid(feetCell);
        torsoBlocked = Solid(feetCell + Vector3I.Up);
        headBlocked = Solid(feetCell + Vector3I.Up * 2);
        aboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        // Terraria AI_003 zombies/skeletons are 40-46 px tall: after stepping
        // onto a 16 px ledge the feet occupy the old feet cell + 1, head + 3.
        // Our 3D capsule is 1.9 m (3.8 voxels), so require cell +4 clear too.
        stepPossible = footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked && !Solid(feetCell + Vector3I.Up * 4);

        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !footSolid && !torsoBlocked && !headBlocked && !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private PlacedHouseItem? FindAi003DoorAhead(Vector3 heading)
    {
        var main = Player?.MainScene;
        if (main?.GetTree() == null || heading.LengthSquared() < 0.000001f) return null;
        PlacedHouseItem? result = null;
        float bestDistance = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.IsQueuedForDeletion() ||
                door.GetParent() != main || door.IsOpen) continue;
            Vector3 delta = door.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.Y) > 1.8f) continue;
            Vector3 flat = Horizontal3(delta);
            float forward = flat.Dot(heading);
            if (forward < 0.15f || forward > 1.7f) continue;
            float lateral = Mathf.Abs(flat.Dot(new Vector3(-heading.Z, 0f, heading.X)));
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

    private void TickAi003Fighter(float dt)
    {
        if (!_ai003FighterActive || IsDead || dt <= 0f)
        {
            _ai003FighterDisplayVelocity = Vector3.Zero;
            return;
        }
        _ai003FighterTickAccumulator += dt * 60f;
        int steps = (int)_ai003FighterTickAccumulator;
        if (steps <= 0)
        {
            _ai003FighterDisplayVelocity = Vector3.Zero;
            return;
        }
        _ai003FighterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !_ai003FighterActive) break;
            StepAi003FighterRuntimeTick();
        }
        _ai003FighterDisplayVelocity = _ai003FighterActive
            ? Horizontal3(_ai003FighterState.VelocityPx) *
                (Ai003FighterPixel * 60f)
            : Vector3.Zero;
    }

    private void StepAi003FighterRuntimeTick(bool applyMovement = true)
    {
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        Player? target = aggroTarget.LocalPlayer;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (_ai003FighterProfile.HasGoblinSummoner)
        {
            ApplyAi003GoblinSummonerDefense(
                _ai003FighterState.Ai3 < 0f,
                _ai003FighterState.Ai3 == 1f,
                main?.WorldDifficulty);
        }
        if (_ai003FighterProfile.HasButcher && Health != null)
        {
            // NPC.cs 48466-48472: airborne Butcher has no knockback (vanilla
            // knockBackResist=0); otherwise 0.25 scaled by difficulty.
            float knockbackResist = Mathf.Abs(_ai003FighterState.VelocityPx.Y) >
                Ai003FighterButcherKnockbackAirThresholdPx
                ? 0f
                : Ai003ButcherKnockbackResist(main?.WorldDifficulty);
            Health.KnockbackResistance = 1f - knockbackResist;
        }
        bool targetValid = aggroTarget.Found && !aggroTarget.NoAggroForNpc;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        if (targetValid)
        {
            Vector3 targetPos = aggroTarget.Position;
            if (aggroTarget.ShouldFaceTarget)
                targetHeading = Normalize3Heading(targetPos - GlobalPosition);
            float feetOffset = target != null ? target.FeetOffsetY : 0.8f;
            playerBottom = targetPos.Y - feetOffset;
            Vector3 delta = targetPos - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeAi003Grounded();
        _ai003FighterGroundedLastTick = onFloor;
        float halfHeight = Ai003ColliderHalfHeight();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
        {
            // TargetClosest for aiStyle 3 sets directionY = -1 when the player's
            // bottom is at or above the NPC bottom (NPC.cs 64785-64789, 47288).
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
        }

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = Ai003TopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool swipeTimeAndDepthAllowed = night || !topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool goblinArmy = main?.WorldEvents?.ActiveInvasion == "GoblinArmy";
        bool pirateInvasion = main?.WorldEvents?.ActiveInvasion == "PirateInvasion";
        bool rockGolemChargeActive = _ai003FighterProfile.HasRockGolem &&
            _ai003FighterState.Ai2 > 0f;
        bool discouraged = dayAboveSurface && !SpawnedFromStatue && !graveyard && !eclipse &&
            !_ai003FighterProfile.DayDiscouragedImmune &&
            !(WorldPlan.DontStarveWorld &&
                _ai003FighterProfile.DontStarveDayExempt) &&
            !(goblinArmy && _ai003FighterProfile.GoblinArmyDayExempt) &&
            !(pirateInvasion && _ai003FighterProfile.PirateInvasionDayExempt) &&
            !rockGolemChargeActive;

        // Vanilla compares current position against oldPosition captured before
        // the previous tick's collision move; capture this tick's start position
        // now so the next tick observes whether this tick moved.
        bool moved = !applyMovement || (_ai003FighterHasLastPos &&
            Horizontal3(GlobalPosition - _ai003FighterLastPos).LengthSquared() > 0.00000001f);
        _ai003FighterLastPos = GlobalPosition;
        _ai003FighterHasLastPos = true;
        bool justHit = _ai003FighterJustHit;
        _ai003FighterJustHit = false;

        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f ? targetHeading : Vector3.Right;
        // The pure step updates TargetClosest before the movement probes; use the
        // expected post-target heading so look-ahead matches that tick's facing.
        float stuckThreshold = Ai003StuckThresholdTicks(_ai003FighterProfile);
        Vector3 probeHeading = heading;
        if (_ai003FighterState.Ai3 < stuckThreshold && !discouraged &&
            targetValid && targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        float radius = Ai003ColliderRadius();
        ProbeAi003Ahead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor);
        PlacedHouseItem? door = _ai003FighterProfile.DoorPushAllowed
            ? FindAi003DoorAhead(probeHeading)
            : null;
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        bool doorGraveyardSkipReset = false;
        if (doorAhead && onFloor && graveyard &&
            _ai003FighterState.Ai2 >= Ai003FighterDoorPushTicks - 1f)
            doorGraveyardSkipReset = GD.RandRange(0, 59) == 0;

        bool expert = LootComponent.IsExpertDifficulty(main?.WorldDifficulty);
        bool expertJump = false;
        if (targetValid && target != null && expert && onFloor &&
            horizontalDistancePx < Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) / Ai003FighterPixel;
            if (verticalGapPx > 0f && verticalGapPx < Ai003FighterExpertVerticalLimitPx &&
                Ai003WorldCanHit(target))
                expertJump = true;
        }

        bool mushiJumpAvailable = false;
        if (_ai003FighterProfile.HasMushiJump && onFloor && targetValid && target != null)
        {
            float targetCenterAboveTopPx =
                (target.GlobalPosition.Y - (GlobalPosition.Y + halfHeight)) /
                Ai003FighterPixel;
            if (targetCenterAboveTopPx > Ai003FighterMushiJumpTargetAbovePx &&
                Ai003WorldCanHit(target, 0f))
                mushiJumpAvailable = true;
        }

        bool wet = false;
        bool wetTargetCanHit = false;
        float zombieMermanJumpUpPx = 0f;
        if (_ai003FighterProfile.HasZombieMerman ||
            _ai003FighterProfile.HasCreatureFromTheDeep)
        {
            var fluids = main?.FluidSystem;
            if (fluids != null)
            {
                // Approximate vanilla Collision.WetCollision over the full NPC
                // box by sampling center plus near-feet and near-head points.
                wet = fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
                    fluids.GetFluidAt(GlobalPosition - Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
                    fluids.GetFluidAt(GlobalPosition + Vector3.Up * (halfHeight * 0.8f)) != FluidType.None;
            }
            if (wet && targetValid && target != null)
                wetTargetCanHit = Ai003WorldCanHit(target, 0f);
            if (_ai003FighterProfile.HasZombieMerman &&
                !wet && onFloor && targetValid && target != null &&
                playerBottom > selfTop &&
                horizontalDistancePx < Ai003FighterExpertHorizontalLimitPx &&
                Ai003WorldCanHit(target))
            {
                float gapPx = (playerBottom - selfBottom) / Ai003FighterPixel;
                int heightTiles = (int)((gapPx - 16f) / 16f);
                if (heightTiles < 14)
                {
                    zombieMermanJumpUpPx = heightTiles < 7 ? 8.8f
                        : heightTiles < 8 ? 9.2f
                        : heightTiles < 9 ? 9.7f
                        : heightTiles < 10 ? 10.3f
                        : heightTiles < 11 ? 10.6f
                        : 11f;
                }
            }
            if (_ai003FighterProfile.HasCreatureFromTheDeep && Health != null)
            {
                // NPC.cs 47388/47439: wet knockBackResist=0; dry 0.4 scaled by
                // difficulty. Repo uses inverted 1 - knockBackResist.
                float knockbackResist = wet
                    ? 0f
                    : Ai003CreatureDeepKnockbackResist(main?.WorldDifficulty);
                Health.KnockbackResistance = 1f - knockbackResist;
            }
        }

        bool nearWall = false;
        bool dashLineOfSight = false;
        if (_ai003FighterProfile.HasThePossessed)
        {
            nearWall = Ai003HasNearbyBackgroundWall(main);
            if (nearWall && targetValid && target != null)
                dashLineOfSight = Ai003WorldCanHit(target, 0f);
            if (Health != null)
            {
                // NPC.cs 48474-48476: 0.45 scaled by difficulty; 0 while
                // ai[2]==1 dash. Repo uses inverted 1 - knockBackResist.
                float knockbackResist = _ai003FighterState.Ai2 == 1f
                    ? 0f
                    : Ai003FighterThePossessedKnockbackResist *
                        Ai003DifficultyKnockbackMultiplier(main?.WorldDifficulty);
                Health.KnockbackResistance = 1f - knockbackResist;
            }
        }

        bool attackLineOfSight = false;
        bool targetFrozen = false;
        int attackRoll = 0;
        int attackJustHitReduction = 0;
        bool medusaLowLife = false;
        bool medusaGazeLineOfSight = false;
        bool playerFacingMedusa = false;
        bool targetHasStoned = false;
        bool targetCreativeGodMode = false;
        if (_ai003FighterProfile.HasMedusa)
        {
            medusaLowLife = Health != null &&
                Ai003IsMedusaLowLife(Health.CurrentHealth, Health.MaxHealth);
            if (targetValid && target != null)
            {
                targetHasStoned = target.HasBuff("Stoned");
                targetCreativeGodMode = target.Godmode;
                playerFacingMedusa =
                    Ai003PlayerFacesPosition(target, GlobalPosition);
            }
        }
        if (_ai003FighterProfile.HasEyezor ||
            _ai003FighterProfile.HasIceGolem ||
            _ai003FighterProfile.HasSwampThing ||
            _ai003FighterProfile.HasMedusa ||
            _ai003FighterProfile.HasGnome ||
            _ai003FighterProfile.HasRockGolem ||
            _ai003FighterProfile.HasPirateRanged)
        {
            if (targetValid && target != null)
            {
                targetFrozen = target.HasBuff("Frozen");
                attackLineOfSight = Ai003WorldCanHit(target, 0f);
                if (_ai003FighterProfile.HasMedusa)
                {
                    medusaGazeLineOfSight = attackLineOfSight ||
                        Ai003WorldCanHit(target, 0f,
                            Ai003FighterMedusaGazeUpperOffsetPx *
                                Ai003FighterPixel) ||
                        Ai003WorldCanHit(target, 0f,
                            -Ai003FighterMedusaGazeLowerOffsetPx *
                                Ai003FighterPixel);
                }
            }
            if (_ai003FighterProfile.HasEyezor)
            {
                attackRoll = Ai003AttackRollOverride >= 0
                    ? Ai003AttackRollOverride
                    : GD.RandRange(Ai003FighterEyezorRollMin, Ai003FighterEyezorRollMax);
                if (justHit)
                    attackJustHitReduction = GD.RandRange(0, 29);
            }
            else if (_ai003FighterProfile.HasIceGolem)
            {
                attackRoll = Ai003AttackRollOverride >= 0
                    ? Ai003AttackRollOverride
                    : GD.RandRange(Ai003FighterIceGolemRollMin, Ai003FighterIceGolemRollMax);
                if (justHit && GD.RandRange(0, 2) == 0)
                    attackJustHitReduction = GD.RandRange(0, 29);
            }
        }

        int swampAmbushStartRoll = 1;
        float swampAmbushDuration = 0f;
        if (_ai003FighterProfile.HasSwampThing)
        {
            swampAmbushStartRoll = Ai003SwampAmbushRollOverride >= 0
                ? Ai003SwampAmbushRollOverride
                : GD.RandRange(0, Ai003FighterSwampThingAmbushRollMax);
            swampAmbushDuration = GD.RandRange(-480, -60);
        }

        bool hasChatteringTeethBomb = false;
        int clownAttackRoll = 0;
        int clownVelocityRollX = 3;
        int clownVelocityRollY = 6;
        if (_ai003FighterProfile.HasClown)
        {
            hasChatteringTeethBomb = Ai003ChatteringTeethBombCount() > 0;
            clownAttackRoll = Ai003ClownAttackRollOverride >= 0
                ? Ai003ClownAttackRollOverride
                : GD.RandRange(0, 4);
            clownVelocityRollX = GD.RandRange(3, 7);
            clownVelocityRollY = GD.RandRange(6, 8);
        }

        bool swipeLineOfSight = false;
        if (_ai003FighterProfile.HasSwipeAttack && _ai003FighterState.Ai2 == 0f &&
            onFloor && targetValid && target != null &&
            swipeTimeAndDepthAllowed && !dayAboveSurface &&
            targetCenterDistancePx < _ai003FighterProfile.SwipeRangePx)
        {
            // AI_003 uses Collision.CanHit center-to-center; Player/Enemy
            // GlobalPosition are both capsule centers.
            swipeLineOfSight = Ai003WorldCanHit(target, 0f);
        }

        float maxHealth = Health != null ? Mathf.Max(1, Health.MaxHealth) : 1;
        float lifeFraction = Health != null
            ? Mathf.Clamp((float)Health.CurrentHealth / maxHealth, 0f, 1f)
            : 1f;

        bool nailheadRollSuccess = false;
        if (_ai003FighterProfile.HasNailheadVolley && justHit)
        {
            float afterCooldown = _ai003FighterState.LocalAi3 > 0f
                ? _ai003FighterState.LocalAi3 - 1f : 0f;
            if (afterCooldown <= 0f)
            {
                int roll = Ai003NailheadRollOverride >= 0
                    ? Ai003NailheadRollOverride
                    : GD.RandRange(0, 2);
                nailheadRollSuccess = roll == 0;
            }
        }

        bool gnomeShouldTurnToStone = false;
        bool gnomeGroundSolid = false;
        bool gnomeFurnitureFits = false;
        bool gnomeCeilingBlocked = false;
        Vector3I gnomeOrigin = default;
        if (_ai003FighterProfile.HasGnome)
        {
            gnomeShouldTurnToStone =
                Ai003GnomeShouldTurnToStone(halfHeight, radius);
            if (gnomeShouldTurnToStone)
            {
                gnomeGroundSolid = TryGetAi003GnomePetrifyOrigin(
                    out gnomeOrigin, out gnomeFurnitureFits);
                SpawnAi003GnomeDust(main, 1);
            }
            gnomeCeilingBlocked = Ai003GnomeCeilingBlocked(main, halfHeight);
        }

        int pirateFireJitterX = 0;
        int pirateFireJitterY = 0;
        if (_ai003FighterProfile.HasPirateRanged)
        {
            int range = PirateFireJitterRange(
                _ai003FighterProfile.PirateRangedTypeId,
                _ai003FighterState.LocalAi2 >= 20f);
            pirateFireJitterX = GD.RandRange(-range, range);
            pirateFireJitterY = GD.RandRange(-range, range);
        }
        bool creeperRecluseCanHit = false;
        int creeperRecluseAttackRoll = 0;
        int creeperRecluseHitRoll = 0;
        if (_ai003FighterProfile.HasCreeperRecluseShot)
        {
            if (targetValid && target != null)
                creeperRecluseCanHit = Ai003WorldCanHit(target, 0f);
            creeperRecluseAttackRoll = GD.RandRange(
                Ai003FighterCreeperRecluseAttackRollMin,
                Ai003FighterCreeperRecluseAttackRollMax - 1);
            creeperRecluseHitRoll = GD.RandRange(
                Ai003FighterCreeperRecluseHitRollMin,
                Ai003FighterCreeperRecluseHitRollMax - 1);
        }
        int goblinApparitionCount = 0;
        int goblinChaosBallRoll = 0;
        bool goblinLandingFloorSolid = false;
        bool goblinBodyOverlapsSolid = false;
        if (_ai003FighterProfile.HasGoblinSummoner)
        {
            goblinApparitionCount = CountLiveShadowFlameApparitions();
            goblinChaosBallRoll = Ai003GoblinChaosBallRollOverride >= 0
                ? Ai003GoblinChaosBallRollOverride
                : GD.RandRange(20, 179);
            var goblinTerrain = main?.Terrain;
            if (goblinTerrain != null)
            {
                using var goblinTool = goblinTerrain.GetVoxelTool();
                if (goblinTool != null)
                {
                    bool Solid(Vector3I cell) =>
                        Blocks.IsSolidModel((int)goblinTool.GetVoxel(cell));
                    float goblinBottom = GlobalPosition.Y - halfHeight;
                    Vector3I landingCell = FluidSystem.WorldToCell(new Vector3(
                        GlobalPosition.X,
                        goblinBottom - 12f * Ai003FighterPixel,
                        GlobalPosition.Z));
                    for (int dx = -1; dx <= 1 && !goblinLandingFloorSolid; dx++)
                    {
                        for (int dz = -1; dz <= 1 && !goblinLandingFloorSolid; dz++)
                        {
                            if (Solid(new Vector3I(
                                landingCell.X + dx, landingCell.Y,
                                landingCell.Z + dz)))
                                goblinLandingFloorSolid = true;
                        }
                    }
                    float bodyRadius = Ai003ColliderRadius();
                    for (int dx = -1; dx <= 1 && !goblinBodyOverlapsSolid; dx++)
                    {
                        for (int dy = -1; dy <= 1 && !goblinBodyOverlapsSolid; dy++)
                        {
                            for (int dz = -1; dz <= 1 && !goblinBodyOverlapsSolid; dz++)
                            {
                                Vector3 sample = GlobalPosition + new Vector3(
                                    dx * bodyRadius * 0.8f,
                                    dy * halfHeight * 0.8f,
                                    dz * bodyRadius * 0.8f);
                                if (Solid(FluidSystem.WorldToCell(sample)))
                                    goblinBodyOverlapsSolid = true;
                            }
                        }
                    }
                }
            }
        }
        var ctx = new Ai003FighterContext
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
            SwipeTimeAndDepthAllowed = swipeTimeAndDepthAllowed,
            SwipeTargetHasLineOfSight = swipeLineOfSight,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = doorGraveyardSkipReset,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            MushiJumpAvailable = mushiJumpAvailable,
            NailheadHitRollSuccess = nailheadRollSuccess,
            Wet = wet,
            WetTargetCanHit = wetTargetCanHit,
            NearWall = nearWall,
            DashLineOfSight = dashLineOfSight,
            AttackLineOfSight = attackLineOfSight,
            TargetFrozen = targetFrozen,
            AttackRoll = attackRoll,
            AttackJustHitReduction = attackJustHitReduction,
            HasChatteringTeethBomb = hasChatteringTeethBomb,
            ClownAttackRoll = clownAttackRoll,
            ClownVelocityRollX = clownVelocityRollX,
            ClownVelocityRollY = clownVelocityRollY,
            SwampAmbushStartRoll = swampAmbushStartRoll,
            SwampAmbushDuration = swampAmbushDuration,
            ZombieMermanJumpUpPx = zombieMermanJumpUpPx,
            LifeFraction = lifeFraction,
            MedusaLowLife = medusaLowLife,
            MedusaGazeLineOfSight = medusaGazeLineOfSight,
            PlayerFacingMedusa = playerFacingMedusa,
            TargetHasStoned = targetHasStoned,
            TargetCreativeGodMode = targetCreativeGodMode,
            RemixWorld = WorldPlan.RemixTerrainActive,
            PirateTargetHidden = targetValid && target != null &&
                target.Stealth <= 0.0001f && target.UseCooldownRemaining <= 0f,
            PirateStartJitterXPx = _ai003FighterProfile.HasPirateRanged
                ? GD.RandRange(-40, 40) : 0,
            PirateStartJitterYScreenPx = _ai003FighterProfile.HasPirateRanged
                ? GD.RandRange(-40, 40) : 0,
            PirateFireJitterXPx = pirateFireJitterX,
            PirateFireJitterYScreenPx = pirateFireJitterY,
            GnomeShouldTurnToStone = gnomeShouldTurnToStone,
            GnomeGroundSolid = gnomeGroundSolid,
            GnomeFurnitureFits = gnomeFurnitureFits,
            GnomeObstacleCeilingBlocked = gnomeCeilingBlocked,
            Confused = false,
            CreeperRecluseCanHit = creeperRecluseCanHit,
            CreeperRecluseAttackRoll = creeperRecluseAttackRoll,
            CreeperRecluseHitRoll = creeperRecluseHitRoll,
            WallTransformAvailable = _ai003FighterProfile.HasWallTransform &&
                Ai003CanStickToWalls() &&
                Ai003WallTransformSpaceAvailable(
                    _ai003FighterProfile.WallTransformTypeId),
            GoblinApparitionCount = goblinApparitionCount,
            GoblinChaosBallRoll = goblinChaosBallRoll,
            GoblinLandingFloorSolid = goblinLandingFloorSolid,
            GoblinBodyOverlapsSolid = goblinBodyOverlapsSolid,
        };
        bool graniteGolemStoneTick = _ai003FighterProfile.HasGraniteGolem &&
            _ai003FighterState.Ai2 < 0f;
        if (_ai003FighterProfile.HasGraniteGolem)
            DamageImmune = graniteGolemStoneTick;
        _ai003FighterState = StepAi003FighterState(_ai003FighterState, _ai003FighterProfile, ctx);
        if (_ai003FighterState.GoblinShadowflameSpawnRequested)
            SpawnAi003GoblinSummonerShadowFlame();
        if (_ai003FighterState.GoblinChaosBallSpawnRequested)
            SpawnAi003GoblinSummonerChaosBall();
        if (_ai003FighterState.WallTransformRequested &&
            _ai003FighterProfile.HasWallTransform)
        {
            ApplyAi003WallTransform();
            return;
        }
        if (_ai003FighterState.RockGolemProjectileTriggered &&
            _ai003FighterProfile.HasRockGolem &&
            targetValid && target != null)
        {
            SpawnAi003RockGolemProjectile(target, main);
        }
        if (_ai003FighterState.GnomePetrifyTriggered)
        {
            ApplyAi003GnomePetrify(gnomeOrigin);
            return;
        }
        if (_ai003FighterState.VampireBatTransformTriggered)
        {
            ApplyAi003VampireBatTransform();
            // Move once with the preserved AI velocity on the transform tick;
            // VampireBat's AI_014 flight resumes from the next tick.
            Vector3 batMotion = _demonState.VelocityPxPerTick * DemonPixel;
            var batCollision = MoveAndCollide(batMotion);
            if (batCollision != null)
                _demonState = BounceDemonState(_demonState, batCollision.GetNormal());
            return;
        }
        if (_ai003FighterState.TransformationTriggered)
            ApplyAi003LihzahrdCrawlerTransform();
        if (_ai003FighterState.ChaosTeleportRequested &&
            _ai003FighterProfile.HasChaosElemental &&
            targetValid && target != null &&
            TryResolveAi003ChaosTeleportFloorCell(target, out Vector3I floorCell))
            ApplyAi003ChaosTeleport(floorCell);
        if (_ai003FighterState.MedusaGazeApplied &&
            _ai003FighterProfile.HasMedusa &&
            targetValid && target != null &&
                !target.HasBuff("Stoned") && !target.Godmode)
        {
            float seconds = Mathf.Max(
                1, _ai003FighterState.MedusaGazeDurationTicks) / 60f;
            target.ApplyBuff("Stoned", seconds);
        }
        ApplyAi003VisualAlpha();
        if (_ai003FighterState.CreeperRecluseShotTriggered &&
            main?.SpawnManager != null)
        {
            SpawnAi003CreeperRecluseShot(main, target);
        }
        if (_ai003FighterState.ShotTriggered && main?.SpawnManager != null)
        {
            if (_ai003FighterProfile.HasPirateRanged)
                SpawnAi003PirateRangedShot(main);
            else if (_ai003FighterProfile.HasNailheadVolley)
                SpawnAi003NailheadVolley(main);
            else if (_ai003FighterProfile.HasEyezor)
                SpawnAi003EyezorShot(main);
            else if (_ai003FighterProfile.HasIceGolem)
                SpawnAi003IceGolemShot(main);
        }
        if (_ai003FighterProfile.HasClown && main != null)
        {
            if (_ai003FighterState.ClownBombTriggered)
                SpawnAi003ClownHappyBomb(main,
                    _ai003FighterState.ClownBombVelocityPx);
            else if (_ai003FighterState.ClownTeethTriggered)
                SpawnAi003ClownTeeth(main);
        }
        if (_ai003FighterState.JumpedThisTick)
            _ai003FighterJumps++;
        if (_ai003FighterState.LungeThisTick)
            _ai003FighterLunges++;
        if (_ai003FighterProfile.HasSwipeAttack)
        {
            int swipeDamage = (int)(_ai003FighterBaseContactDamage *
                Ai003FighterSwipeDamageMultiplier);
            int desiredDamage = _ai003FighterState.SwipeActive
                ? swipeDamage
                : _ai003FighterBaseContactDamage;
            if (ContactDamage != desiredDamage)
                ContactDamage = desiredDamage;
        }

        if (_ai003FighterState.DoorBreakRequested)
        {
            if (door != null && main != null && door.TakeDoor(main))
                _ai003FighterDoorInteractions++;
            else
                _ai003FighterState.Ai3 = stuckThreshold;
        }
        else if (_ai003FighterState.DoorInteractRequested)
        {
            if (door != null && !door.IsDoorLocked && main != null &&
                door.UseDoorFrom(main, GlobalPosition))
                _ai003FighterDoorInteractions++;
            else
                _ai003FighterState.Ai3 = stuckThreshold;
        }

        if (_ai003FighterProfile.HasGoblinSummoner &&
            _ai003FighterState.GoblinSummonerAirThisTick)
        {
            // Vanilla ai[3] < 0 sets noGravity + noTileCollide; the custom
            // block already integrated velocity this tick (including -4 falling
            // through generic steering before this move).
            if (applyMovement)
                GlobalPosition +=
                    _ai003FighterState.VelocityPx * Ai003FighterPixel;
            return;
        }

        // Vanilla snaps the NPC up one tile (<= 16.1 px) before movement when
        // a one-tile step with 3 tiles of headroom is ahead. In 3D the capsule
        // needs four clear voxels above the lifted feet; the probe above checks
        // them. Also shift the capsule center over the step cell (capsule
        // radius + skin) so the rounded bottom is supported by the raised tile
        // instead of clipping its side while falling.
        Vector3 stateHeading = Normalize3Heading(_ai003FighterState.Heading);
        float stateAlong = Horizontal3(_ai003FighterState.VelocityPx).Dot(stateHeading);
        if (applyMovement && onFloor && stepPossible &&
            _ai003FighterState.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f &&
            !_ai003FighterState.GoblinSummonerSummonHoldThisTick &&
            !_ai003FighterState.GoblinSummonerAirThisTick &&
            !((_ai003FighterProfile.HasZombieMerman ||
                _ai003FighterProfile.HasCreatureFromTheDeep) && wet) &&
            !(_ai003FighterProfile.HasThePossessed &&
                _ai003FighterState.Ai2 == 1f) &&
            !graniteGolemStoneTick && !_ai003FighterState.SwampAmbushHolding)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _ai003FighterStepUps++;
        }

        if (applyMovement)
        {
            Vector3 motion = _ai003FighterState.VelocityPx * Ai003FighterPixel;
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (normal.Y > 0.5f && _ai003FighterState.VelocityPx.Y <= 0f)
                {
                    _ai003FighterState.VelocityPx.Y = 0f;
                }
                else if (normal.Y < -0.5f && _ai003FighterState.VelocityPx.Y > 0f)
                {
                    _ai003FighterState.VelocityPx.Y = 0f;
                }
                Vector3 normalHorizontal = Horizontal3(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = Horizontal3(_ai003FighterState.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        if ((_ai003FighterProfile.HasZombieMerman ||
                             _ai003FighterProfile.HasCreatureFromTheDeep) && wet)
                        {
                            // Wet branches flip collideX velocity each tick.
                            horizontal -= normalHorizontal * (2f * into);
                        }
                        else
                        {
                            horizontal -= normalHorizontal * into;
                        }
                        _ai003FighterState.VelocityPx.X = horizontal.X;
                        _ai003FighterState.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }

    }

    private bool Ai003HasNearbyBackgroundWall(Main? main)
    {
        // Vanilla NPC.cs 48478-48490 scans the 3x3 tile grid around Center for
        // tile.wall > 0. In 3D, walls live on air-facing faces of solid voxels;
        // map each 3x3 XY cell at the enemy Z level to "any wall face opens
        // into this cell".
        var walls = main?.Walls;
        if (walls == null) return false;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector3I cell = center + new Vector3I(dx, dy, 0);
                for (int i = 0; i < Ai003WallNormals.Length; i++)
                {
                    Vector3I normal = Ai003WallNormals[i];
                    if (walls.HasWall(cell - normal, normal))
                        return true;
                }
            }
        }
        return false;
    }

    private static float Ai003DifficultyKnockbackMultiplier(string? difficulty)
    {
        // KnockbackToEnemiesMultiplier is 1.0 at Classic/Journey, 0.9 at
        // Expert, 0.8 at Master/Legendary.
        return difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
    }

    private static float Ai003ButcherKnockbackResist(string? difficulty) =>
        Ai003FighterButcherKnockbackResist * Ai003DifficultyKnockbackMultiplier(difficulty);

    private static float Ai003CreatureDeepKnockbackResist(string? difficulty) =>
        Ai003FighterCreatureDeepKnockbackResist * Ai003DifficultyKnockbackMultiplier(difficulty);

    private static int Ai003NailheadShotDamage(string? difficulty)
    {
        // Follow repo hostile-projectile scaling convention (MartianEnemy):
        // GetAttackDamage_ForProjectiles(15,25) then difficulty multiplier.
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        float preShot = expertTier ? 25f : 15f;
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(preShot * multiplier));
    }

    private static int Ai003EyezorShotDamage(string? difficulty)
    {
        // Raw Projectile 83 damage 30; hostile projectile difficulty scaling
        // (Journey .5, Classic 1, Expert 2, Master/Legendary 3) applied at spawn.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterEyezorProjectileDamage * multiplier));
    }

    private static int Ai003RockGolemShotDamage(string? difficulty)
    {
        // Projectile 909 raw damage 20; hostile projectile damage scaling.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterRockGolemProjectileDamage * multiplier));
    }

    private static int Ai003IceGolemShotDamage(string? difficulty)
    {
        // Raw Projectile 257 damage 32; hostile projectile scaling at spawn.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterIceGolemProjectileDamage * multiplier));
    }

    private int Ai003ChatteringTeethBombCount()
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() &&
                enemy.TypeId == "ChatteringTeethBomb")
                count++;
        }
        return count;
    }

    private static int Ai003ClownBombDamage(string? difficulty)
    {
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterClownProjectileDamage * multiplier));
    }

    private Vector3 Ai003ClownSpitOrigin()
    {
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        return GlobalPosition -
            heading * (Ai003FighterClownSpitBackPx * Ai003FighterPixel) +
            Vector3.Up * (Ai003FighterClownSpitUpPx * Ai003FighterPixel);
    }

    private void SpawnAi003ClownHappyBomb(Main main, Vector3 velocityPx)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Vector3 origin = Ai003ClownSpitOrigin();
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f);
        int baseDamage = Ai003ClownBombDamage(main.WorldDifficulty);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(1f, 0.78f, 0.28f), 0,
            11f * Ai003FighterPixel,
            Ai003FighterClownHappyBombFuseTicks / 60f, Player,
            "Projectile_75", 1, Ai003FighterPixel, 8f, true, TypeId, this);
        if (projectile == null) return;
        projectile.ConfigureTreeShakeBomb(
            Ai003FighterClownHappyBombFuseTicks, baseDamage);
        _ai003FighterClownBombsThrown++;
    }

    private void SpawnAi003ClownTeeth(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        int before = Ai003ChatteringTeethBombCount();
        spawner.SpawnMinion("ChatteringTeethBomb", Ai003ClownSpitOrigin());
        if (Ai003ChatteringTeethBombCount() > before)
            _ai003FighterClownTeethSpawned++;
    }

    private static int PirateFireJitterRange(int pirateTypeId, bool captainHeavy)
    {
        if (pirateTypeId == 214) return 45;
        if (pirateTypeId == 215) return 40;
        if (pirateTypeId == 216 && !captainHeavy) return 50;
        return 40;
    }

    private void SpawnAi003PirateRangedShot(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        int ptype = _ai003FighterProfile.PirateRangedTypeId;
        bool heavy = _ai003FighterState.PirateRangedHeavyShot;
        string sprite;
        int baseDamage;
        if (ptype == 214)
        {
            sprite = "Projectile_180";
            baseDamage = 25;
        }
        else if (ptype == 215)
        {
            sprite = "Projectile_82";
            baseDamage = 35;
        }
        else
        {
            sprite = heavy ? "Projectile_240" : "Projectile_180";
            baseDamage = heavy ? 100 : 30;
        }
        string difficulty = main.WorldDifficulty ?? "Classic";
        float projMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int damage = System.Math.Max(1, (int)(baseDamage * projMult));
        Vector3 velocityPx = _ai003FighterState.RangedShotVelocityPx;
        Vector3 origin = GlobalPosition +
            _ai003FighterState.RangedShotOffsetPx * Ai003FighterPixel;
        Vector3 worldVelocity = velocityPx * (Ai003FighterPixel * 60f);
        Color color = sprite == "Projectile_240"
            ? new Color(0.45f, 0.45f, 0.48f)
            : new Color(1f, 0.62f, 0.28f);
        float radius = sprite == "Projectile_240" ? 0.42f
            : sprite == "Projectile_82" ? 0.3f : 0.26f;
        float pixel = sprite switch
        {
            "Projectile_82" => 0.045f,
            "Projectile_180" or "Projectile_240" => 0.06f,
            _ => 0.05f,
        };
        int frames = sprite == "Projectile_82" ? 4 : 1;
        var proj = spawner.SpawnHostileProjectile(origin, worldVelocity, color,
            damage, radius, 4.5f, Player, sprite, frames, pixel, 12f, true,
            TypeId, this);
        if (proj == null) return;
        proj.AddToGroup("pirate_projectile");
        if (this is entities.PirateEnemy pirate)
            pirate.NotifyPirateAiAttackFired();
    }

    private void SpawnAi003CreeperRecluseShot(Main main, Player? target)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Vector3 velocityPx = _ai003FighterState.CreeperRecluseShotVelocityPx;
        if (velocityPx.LengthSquared() <= 0.000001f) return;
        Vector3 worldVelocity = velocityPx * (Ai003FighterPixel * 60f);
        int damage = ResolveAi003CreeperRecluseShotDamage(main.WorldDifficulty);
        var projectile = spawner.SpawnHostileProjectile(
            GlobalPosition,
            worldVelocity,
            new Color(0.55f, 0.85f, 0.35f),
            damage,
            Ai003FighterCreeperRecluseProjectileRadius,
            Ai003FighterCreeperRecluseProjectileLifeSeconds,
            target ?? Player,
            "Projectile_472",
            1,
            Ai003FighterCreeperRecluseProjectilePixelSize,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.HomingTurnRatePerSecond = 0f;
        projectile.HitBuffId = "Venom";
        projectile.HitBuffDurationSeconds = GD.RandRange(
            Ai003FighterCreeperRecluseVenomMinTicks,
            Ai003FighterCreeperRecluseVenomMaxTicks - 1) / 60f;
        projectile.HitBuffChance = 1f;
        _ai003FighterCreeperRecluseShotsFired++;
    }

    public void SetAi003LocalAiForTest(float localAi2, float localAi3)
    {
        _ai003FighterState.LocalAi2 = localAi2;
        _ai003FighterState.LocalAi3 = localAi3;
    }

    public void SetAi003LocalAi0ForTest(float localAi0)
    {
        _ai003FighterState.LocalAi0 = localAi0;
    }

    public void SetAi003LocalAi1ForTest(float localAi1)
    {
        _ai003FighterState.LocalAi1 = localAi1;
    }

    private void SpawnAi003IceGolemShot(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        Vector3 toTarget = target.GlobalPosition - GlobalPosition;
        if (heading.LengthSquared() < 0.000001f)
            heading = Normalize3Heading(toTarget);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        // Vanilla: (position.X+width/2, position.Y+20) + 10*dir; height 114 =>
        // center Y = top+57, so spawn is 37px above center.
        Vector3 origin = GlobalPosition +
            heading * (10f * Ai003FighterPixel) +
            Vector3.Up * (37f * Ai003FighterPixel);
        Vector3 toTargetFromOrigin = target.GlobalPosition - origin;
        Vector3 horizontal = Horizontal3(toTargetFromOrigin);
        float horizontalDistance = horizontal.Length();
        Vector3 horizontalDir = horizontalDistance > 0.00001f
            ? horizontal / horizontalDistance : heading;
        float jitterX = GD.RandRange(-40, 40);
        float jitterY = GD.RandRange(-40, 40);
        Vector3 aimPx = horizontalDir *
                (horizontalDistance / Ai003FighterPixel + jitterX) +
            Vector3.Up * (toTargetFromOrigin.Y / Ai003FighterPixel + jitterY);
        if (aimPx.LengthSquared() < 0.000001f)
            aimPx = horizontalDir;
        Vector3 velocityPx = aimPx.Normalized() * Ai003FighterIceGolemProjectileSpeedPx;
        origin += velocityPx * (Ai003FighterPixel * 3f);
        float updateScale = Ai003FighterIceGolemProjectileExtraUpdates + 1;
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f * updateScale);
        int damage = Ai003IceGolemShotDamage(main.WorldDifficulty);
        float lifeSeconds = Ai003FighterIceGolemProjectileLifeTicks /
            (60f * updateScale);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(0.45f, 0.85f, 1f), damage,
            Ai003FighterIceGolemProjectileRadius, lifeSeconds, target,
            "Projectile_257", 1, 0.03125f, 8f, false, TypeId, this);
        if (projectile == null) return;
        projectile.HitDamageType = DamageType.Cold;
        projectile.HitBuffId = "Chilled";
        projectile.HitBuffDurationSeconds =
            Ai003FighterIceGolemChilledTicks / 60f;
        projectile.HitBuffChance = 1f;
        projectile.SecondaryHitBuffId = "Frozen";
        projectile.SecondaryHitBuffDurationSeconds =
            Ai003FighterIceGolemFrozenTicks / 60f;
        projectile.SecondaryHitBuffChance = 0.2f;
        projectile.SecondaryHitBuffOnlyIfPrimaryMissed = false;
        _ai003FighterIceGolemShotsFired++;
        _ai003FighterIceGolemLastShotDamage = damage;
        _ai003FighterIceGolemLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003RockGolemProjectile(Player target, Main? main)
    {
        if (main == null) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 delta = targetCenter - GlobalPosition;
        Vector3 aimPx = delta.LengthSquared() > 0.000001f
            ? delta.Normalized() * Ai003FighterRockGolemProjectileSpeedPx
            : Vector3.Right * Ai003FighterRockGolemProjectileSpeedPx;
        double jitterLimit = Ai003FighterRockGolemProjectileJitterPx;
        Vector3 jitter = new(
            (float)GD.RandRange(-jitterLimit, jitterLimit),
            (float)GD.RandRange(-jitterLimit, jitterLimit),
            0f);
        Vector3 velocityPx = aimPx + jitter;
        velocityPx = velocityPx.LengthSquared() > 0.000001f
            ? velocityPx.Normalized() * Ai003FighterRockGolemProjectileSpeedPx
            : aimPx;
        int damage = Ai003RockGolemShotDamage(main.WorldDifficulty);
        var projectile = RockGolemRockProjectile.Spawn(
            main, target, GlobalPosition, velocityPx, damage);
        if (projectile == null) return;
        _ai003FighterRockGolemShotsFired++;
        _ai003FighterRockGolemLastShotDamage = damage;
        _ai003FighterRockGolemLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003RockGolemGoodWorldBoulder()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null || main.Network?.IsClient == true) return;
        var boulder = RockGolemBoulderProjectile.Spawn(
            main, Player, GlobalPosition);
        if (boulder == null) return;
        boulder.Damage = Ai003FighterRockGolemBoulderDamage;
        boulder.Knockback = Ai003FighterRockGolemBoulderKnockback;
        _ai003FighterRockGolemBouldersSpawned++;
    }

    private void SpawnAi003EyezorShot(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        Vector3 toTarget = target.GlobalPosition - GlobalPosition;
        if (heading.LengthSquared() < 0.000001f)
            heading = Normalize3Heading(toTarget);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        // Vanilla spawn: center X, top+12 (8px above center), +6*dir forward.
        Vector3 origin = GlobalPosition +
            heading * (6f * Ai003FighterPixel) +
            Vector3.Up * (8f * Ai003FighterPixel);
        Vector3 toTargetFromOrigin = target.GlobalPosition - origin;
        Vector3 horizontal = Horizontal3(toTargetFromOrigin);
        float horizontalDistance = horizontal.Length();
        Vector3 horizontalDir = horizontalDistance > 0.00001f
            ? horizontal / horizontalDistance : heading;
        float jitterX = GD.RandRange(-40, 40);
        float jitterY = GD.RandRange(-30, -1);
        Vector3 aimPx = horizontalDir *
                (horizontalDistance / Ai003FighterPixel + jitterX) +
            Vector3.Up * (toTargetFromOrigin.Y / Ai003FighterPixel + jitterY);
        if (aimPx.LengthSquared() < 0.000001f)
            aimPx = horizontalDir;
        Vector3 velocityPx = aimPx.Normalized() * Ai003FighterEyezorProjectileSpeedPx;
        origin += velocityPx * (Ai003FighterPixel * 3f);
        float updateScale = Ai003FighterEyezorProjectileExtraUpdates + 1;
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f * updateScale);
        int damage = Ai003EyezorShotDamage(main.WorldDifficulty);
        float lifeSeconds = Ai003FighterEyezorProjectileLifeTicks /
            (60f * updateScale);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(1f, 0.35f, 0.35f), damage,
            Ai003FighterEyezorProjectileRadius, lifeSeconds, target,
            "Projectile_83", 1, 0.03125f, 8f, false, TypeId, this);
        if (projectile == null) return;
        _ai003FighterEyezorShotsFired++;
        _ai003FighterEyezorLastShotDamage = damage;
        _ai003FighterEyezorLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003NailheadVolley(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 aimDelta = targetValid && target != null
            ? target.GlobalPosition - GlobalPosition : Vector3.Zero;
        bool canHitLine = targetValid && target != null && Ai003WorldCanHit(target, 0f);
        Vector3 horizontalAxis = Normalize3Heading(aimDelta);
        if (horizontalAxis.LengthSquared() < 0.000001f)
            horizontalAxis = Normalize3Heading(_ai003FighterState.Heading);
        if (horizontalAxis.LengthSquared() < 0.000001f)
            horizontalAxis = Vector3.Right;

        Vector2? blendDirection = null;
        if (canHitLine)
        {
            float horizontalDistance = Horizontal3(aimDelta).Length();
            Vector2 player2D = new(horizontalDistance, -aimDelta.Y);
            if (player2D.LengthSquared() > 0.000001f)
                player2D = player2D.Normalized();
            Vector2 blended = new Vector2(-1f, -1f) + player2D;
            blendDirection = blended.LengthSquared() > 0.000001f
                ? blended.Normalized()
                : new Vector2(-1f, -1f).Normalized();
        }

        int count = GD.RandRange(Ai003FighterNailheadVolleyMin,
            Ai003FighterNailheadVolleyMax);
        int shotDamage = Ai003NailheadShotDamage(main.WorldDifficulty);
        bool exactTargetShot = canHitLine;
        int spawned = 0;
        Vector3 origin = GlobalPosition + Vector3.Up *
            (Ai003FighterNailheadOriginUpPx * Ai003FighterPixel);
        Color boltColor = new(1f, 0.39f, 0.08f);
        for (int i = 0; i < count; i++)
        {
            float speedPx = GD.RandRange((int)Ai003FighterNailheadSpeedMinPx,
                (int)Ai003FighterNailheadSpeedMaxPx);
            Vector3 direction;
            if (exactTargetShot && target != null && aimDelta.LengthSquared() > 0.000001f)
            {
                direction = aimDelta.Normalized();
                exactTargetShot = false;
            }
            else
            {
                Vector2 random2D = new(GD.RandRange(-100, 100), GD.RandRange(-100, 100));
                if (random2D.LengthSquared() < 0.000001f)
                    random2D = Vector2.Right;
                random2D = random2D.Normalized();
                if (canHitLine && blendDirection.HasValue)
                {
                    Vector2 blended = random2D + blendDirection.Value;
                    if (blended.LengthSquared() > 0.000001f)
                        random2D = blended.Normalized();
                }
                direction = horizontalAxis * random2D.X + Vector3.Up * (-random2D.Y);
                if (direction.LengthSquared() < 0.000001f)
                    direction = horizontalAxis;
                else
                    direction = direction.Normalized();
            }
            Vector3 velocity = direction * (speedPx * Ai003FighterPixel * 60f);
            var projectile = spawner.SpawnHostileProjectile(origin, velocity, boltColor,
                shotDamage, 0.12f, Ai003FighterNailheadLifeSeconds, target,
                "Projectile_498", 1, 0.03f, 8f, false, TypeId, this);
            if (projectile == null) continue;
            // Projectile 498: after 50 ticks horizontal velocity *=0.98/tick
            // and velocity.Y +=0.15 px/tick^2 (screen down).
            projectile.ArcGravity = Ai003FighterNailheadGravityPx *
                Ai003FighterPixel * 3600f;
            projectile.ArcGravityDelaySeconds =
                Ai003FighterNailheadGravityStartTicks / 60f;
            projectile.DragPerSecond = -60f *
                Mathf.Log(Ai003FighterNailheadDragPerTick);
            projectile.DragStartSeconds =
                Ai003FighterNailheadGravityStartTicks / 60f;
            spawned++;
        }
        _ai003FighterNailheadShotsFired += spawned;
        _ai003FighterNailheadLastShotDamage = shotDamage;
        _ai003FighterNailheadLastVolleyCount = count;
    }

    private void ApplyAi003VisualAlpha()
    {
        if (!_ai003FighterProfile.HasPsychoStealth &&
            !_ai003FighterProfile.HasZombieMerman) return;
        float opacity = 1f - Mathf.Clamp(_ai003FighterState.Alpha, 0f, 255f) / 255f;
        _model3d?.SetOpacity(opacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")
            ?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = 1f - opacity;
    }

    public void ResetAi003FighterForTest(Vector3 heading)
    {
        if (!_ai003FighterActive) return;
        ResetAi003FighterState();
        SetAi003Heading(ref _ai003FighterState, heading);
        if (Mathf.Abs(_ai003FighterState.Heading.X) > 0.0001f)
            _ai003FighterState.FacingSign = _ai003FighterState.Heading.X < 0f ? -1 : 1;
        ApplyAi003VisualAlpha();
    }

    public void SetAi003FighterStateForTest(float ai0, float ai1, float ai2, float ai3,
        Vector3 velocityPx, Vector3 heading)
    {
        _ai003FighterState.Ai0 = ai0;
        _ai003FighterState.Ai1 = ai1;
        _ai003FighterState.Ai2 = ai2;
        _ai003FighterState.Ai3 = ai3;
        _ai003FighterState.VelocityPx = velocityPx;
        Vector3 normalized = Normalize3Heading(heading);
        _ai003FighterState.Heading = normalized.LengthSquared() > 0.000001f
            ? normalized
            : Vector3.Right;
        if (Mathf.Abs(_ai003FighterState.Heading.X) > 0.0001f)
            _ai003FighterState.FacingSign = _ai003FighterState.Heading.X < 0f ? -1 : 1;
    }

    /// <summary>Test hook: run fixed 60 Hz runtime ticks with physics processing disabled.</summary>
    public void AdvanceAi003FighterForTest(int ticks)
    {
        if (!_ai003FighterActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || !_ai003FighterActive) return;
            StepAi003FighterRuntimeTick();
        }
    }
}
