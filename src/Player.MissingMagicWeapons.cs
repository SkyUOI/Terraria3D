using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Remaining vanilla 1.4.6.2 magic weapons and 1.4.6 gem-staff features.
/// Stats and spawn geometry are defined in <see cref="MagicWeaponCatalog"/>;
/// source references are kept alongside each catalog entry.
/// </summary>
public partial class Player
{
    /// <summary>
    /// Casts any magic weapon in <see cref="MagicWeaponCatalog"/> (Space Gun, Demon Scythe,
    /// gem staves, Flower of Frost, Golden Shower, Inferno Fork, Spectre Staff, Sky Fracture, ...).
    /// Returns false when <paramref name="itemId"/> is not a catalog weapon, the camera/main
    /// is unavailable, or mana is insufficient (vanilla ItemCheck_PayMana fails the use).
    /// </summary>
    internal bool TryCastMissingMagicWeapon(string itemId, int baseDamage)
    {
        // Vanilla Item 1129 Hive Wand is a tileWand (tileWand = 1124 Hive, createTile 225
        // HiveBlock), not a magic weapon despite the "Wand" name.
        if (itemId == "HiveWand")
        {
            TryUseHiveWand();
            return true;
        }
        if (!MagicWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_camera3D == null || _main == null) return false;

        int manaCost = ApplySelectedItemManaCost(def.ManaCost);
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        if (def.ItemId == "BookofSkulls")
        {
            SpawnBookOfSkulls(def, baseDamage);
            return true;
        }
        if (def.ItemId == "StaffofEarth")
        {
            SpawnStaffOfEarth(def, baseDamage);
            return true;
        }
        if (def.ItemId == "RainbowGun")
        {
            SpawnRainbowGun(def, baseDamage);
            return true;
        }
        if (def.ItemId == "SharpTears")
        {
            SpawnSharpTears(def, baseDamage);
            return true;
        }
        if (def.ItemId is "NettleBurst" or "CrystalVileShard")
        {
            SpawnMagicChainWeapon(def.ItemId, baseDamage, def.Knockback);
            return true;
        }

        if (def.HazardKind == MagicHazardKind.ShadowbeamBeam)
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            SpawnShadowbeamBeam(def, baseDamage, _camera3D.GlobalPosition, forward);
            return true;
        }
        if (def.ItemId == "MagicalHarp")
        {
            SpawnMagicalHarp(def, baseDamage, _camera3D.GlobalPosition);
            return true;
        }
        if (def.ItemId == "SoulDrain")
        {
            SpawnSoulDrain(def, baseDamage);
            return true;
        }
        if (def.HazardKind != MagicHazardKind.None)
        {
            SpawnCatalogMagicHazard(def, baseDamage, _camera3D.GlobalPosition);
            return true;
        }

        if (def.ProjectileCount > 1)
        {
            for (int i = 0; i < def.ProjectileCount; i++)
            {
                float phase = def.SwirlPhaseStep * i;
                SpawnCatalogMagicWeapon(def, baseDamage, _camera3D.GlobalPosition, phase);
            }
            return true;
        }

        SpawnCatalogMagicWeapon(def, baseDamage, _camera3D.GlobalPosition, 0f);
        return true;
    }

    public int SoulDrainStacks { get; private set; }
    public int SoulDrainHealingTotal { get; private set; }
    public int SharpTearsCastsForTest { get; private set; }
    public float SharpTearsScaleOverrideForTest { get; set; } = -1f;
    public int SkyFractureSpawnAttemptsForTest { get; private set; }
    public float SkyFractureInitialAngleOverrideForTest { get; set; } = -9999f;
    public float SkyFractureRadiusPxOverrideForTest { get; set; } = -1f;
    private float _soulDrainHealAccumulator;

    /// <summary>
    /// Vanilla Life Drain (item 3006) soul-drain regeneration bookkeeping: while the item
    /// is selected, every hostile within 1100 px (34.375 units) carrying the SoulDrain
    /// debuff (applied by Projectile 476) adds regeneration stacks. The 3D port converts
    /// those stacks into 4 HP/s per stack (vanilla feeds Player.lifeRegen/lifeRegenTime).
    /// </summary>
    private void UpdateSoulDrainRegen(float dt)
    {
        if (dt <= 0f) return;
        if (IsDead || Inventory.SelectedItem?.ItemId != "SoulDrain")
        {
            SoulDrainStacks = 0;
            _soulDrainHealAccumulator = 0f;
            return;
        }
        const float range = 1100f * (0.5f / 16f);
        int stacks = 0;
        foreach (Entity entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (entity.IsDead || !entity.HasDebuff("SoulDrain")) continue;
            if (entity.GlobalPosition.DistanceTo(GlobalPosition) <= range)
                stacks++;
        }
        SoulDrainStacks = stacks;
        if (stacks <= 0)
        {
            _soulDrainHealAccumulator = 0f;
            return;
        }
        _soulDrainHealAccumulator += stacks * 4f * dt;
        int heal = (int)_soulDrainHealAccumulator;
        if (heal > 0)
        {
            _soulDrainHealAccumulator -= heal;
            int before = Health;
            Health = Math.Min(EffectiveMaxHealth, Health + heal);
            SoulDrainHealingTotal += Math.Max(0, Health - before);
        }
    }

    private MagicBeamProjectile SpawnShadowbeamBeam(
        MagicWeaponDefinition def, int baseDamage, Vector3 cameraPosition, Vector3 forward)
    {
        int damage = ComputeMagicDamage(baseDamage);
        int critChance = MagicCritChance + SelectedItemCriticalBonus;
        Vector3 spawnPos = cameraPosition + forward * 0.85f;
        var beam = new MagicBeamProjectile
        {
            Name = "ShadowbeamStaffBeam",
            OwnerPlayer = this,
            SourceItemId = def.ItemId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            Kind = DamageType.Magic,
            Direction = forward,
            MaxDistance = 56.25f,
            CollisionRadius = 0.7f,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            Color = def.Color,
            VisualDuration = def.LifeSeconds,
        };
        _main!.AddChild(beam);
        beam.GlobalPosition = spawnPos;
        return beam;
    }

    private MagicProjectile? SpawnMagicalHarp(
        MagicWeaponDefinition def, int baseDamage, Vector3 cameraPosition)
    {
        if (_camera3D == null || _main == null) return null;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        Vector3 target = ResolveMagicAimPoint(40f, 14f);
        Vector3 playerCenter = GlobalPosition + Vector3.Up * 1.2f;
        Vector3 toTarget = target - playerCenter;
        // Vanilla: vector8 += random vector in 40px circle, then velocity =
        // (vector8 / remap(dist, 540, 960, 20, 60)) * 2, ai[2] = |velocity| / remap.
        float angle = GD.Randf() * Mathf.Tau;
        float radius = Mathf.Sqrt(GD.Randf()) * (40f * (0.5f / 16f));
        toTarget += (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
        float distance = toTarget.Length();
        if (distance < 0.05f) return null;
        float distancePx = distance / (0.5f / 16f);
        float remapTicks = Mathf.Lerp(20f, 60f, Mathf.Clamp((distancePx - 540f) / (960f - 540f), 0f, 1f));
        float pitchNormalized = Mathf.Clamp(distancePx / 900f, 0f, 1f);
        float ai0Pitch = pitchNormalized * 2f - 1f;
        // Vanilla Projectile AI style 21: Main.musicPitch = ai[0] before playing Item26.
        var soundManager = Terraria3D.audio.SoundManager.Instance;
        if (soundManager != null) soundManager.MusicPitch = ai0Pitch;
        float targetSpeedPx = 3f * Mathf.Abs(ai0Pitch / 2f + 0.5f);
        float targetSpeedWorld = targetSpeedPx * (0.5f / 16f) * 60f;
        float initialSpeedWorld = distance * 120f / remapTicks;
        float decelPerTick = initialSpeedWorld / remapTicks;
        int spriteId = 76 + GD.RandRange(0, 2);
        int damage = ComputeMagicDamage(baseDamage);
        var bolt = new MagicProjectile
        {
            Name = "MagicalHarpNote",
            Position = cameraPosition + forward * 0.85f,
            Velocity = toTarget / distance * initialSpeedWorld,
            Damage = damage,
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            PierceRemaining = def.Pierce,
            BoltColor = def.Color,
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = $"Projectile_{spriteId}",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            SpriteFps = def.SpriteFps,
            LifeSeconds = def.LifeSeconds,
            CollisionRadius = def.CollisionRadius,
            BounceOnTerrain = def.BounceOnTerrain,
            MaxTerrainBounces = def.MaxTerrainBounces,
            TerrainBounceDamping = def.TerrainBounceDamping,
            DieOnTerrain = def.DieOnTerrain,
            UsesLocalNPCImmunity = def.UsesLocalImmunity,
            LocalHitCooldownSeconds = def.LocalHitCooldownSeconds,
            LinearDecelerationPerTick = decelPerTick,
            LinearDecelerationFloor = targetSpeedWorld,
            TrailColor = new Color(def.Color.R, def.Color.G, def.Color.B, 0.45f),
            TrailIntervalSeconds = 0.07f,
        };
        bolt.SourceItemId = def.ItemId;
        _main.AddChild(bolt);
        bolt.GlobalPosition = bolt.Position;
        return bolt;
    }

    private MagicProjectile? SpawnSoulDrain(MagicWeaponDefinition def, int baseDamage)
    {
        if (_camera3D == null || _main == null) return null;
        // Player.Shoot item 3006: GetFarthestSpawnPositionOnLine toward the cursor; the
        // first terrain hit along the camera ray is the farthest reachable 3D point.
        Vector3 target = ResolveMagicAimPoint(48f, 12f);
        int damage = ComputeMagicDamage(baseDamage);
        var field = new MagicProjectile
        {
            Name = "SoulDrainField",
            Position = target,
            Velocity = Vector3.Zero,
            Damage = damage,
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            PierceRemaining = def.Pierce,
            BoltColor = def.Color,
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = def.SpriteName,
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            SpriteFps = def.SpriteFps,
            LifeSeconds = def.LifeSeconds,
            CollisionRadius = def.CollisionRadius,
            InitialScale = def.InitialScale,
            DieOnTerrain = false,
            HitBuffId = def.HitBuffId,
            HitBuffSeconds = def.HitBuffSeconds,
            TrailColor = new Color(def.Color.R, def.Color.G, def.Color.B, 0.5f),
            TrailIntervalSeconds = 0.06f,
        };
        field.SourceItemId = def.ItemId;
        _main.AddChild(field);
        field.GlobalPosition = target;
        return field;
    }

    /// <summary>
    /// Vanilla Item 4270 / Player.cs 39808-39814 / FindSharpTearsSpot: aim point
    /// jittered within 8 px, find an open tile next to solid terrain within 200 px of
    /// the clamped aim point (or fall back to the player's nearby tile), spawn at a
    /// random point in that tile and direct a stationary 35-tick blade toward the aim.
    /// </summary>
    private SharpTearsProjectile? SpawnSharpTears(MagicWeaponDefinition def, int baseDamage)
    {
        if (_camera3D == null || _main == null) return null;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        Vector3 target = ResolveMagicAimPoint(48f, 12f);
        float jitterAngle = GD.Randf() * Mathf.Tau;
        float jitterRadius = Mathf.Sqrt(GD.Randf()) * 8f * MagicWeaponCatalog.WorldUnitsPerPixel;
        target += (right * Mathf.Cos(jitterAngle) + up * Mathf.Sin(jitterAngle)) * jitterRadius;

        Vector3 spawnPos;
        Vector3 direction;
        const float maxSolidDistance = 200f * MagicWeaponCatalog.WorldUnitsPerPixel;
        var terrainHit = RaycastTerrain(48f);
        Vector3 terrainCenter = Vector3.Zero;
        Vector3 openCenter = Vector3.Zero;
        bool hasTerrainSpot = false;
        if (terrainHit != null && _main.Terrain != null)
        {
            terrainCenter = _main.Terrain.ToGlobal((Vector3)terrainHit.Position + Vector3.One * 0.5f);
            openCenter = _main.Terrain.ToGlobal((Vector3)terrainHit.PreviousPosition + Vector3.One * 0.5f);
            hasTerrainSpot = terrainCenter.DistanceTo(target) <= maxSolidDistance &&
                openCenter.DistanceTo(terrainCenter) <= 1.1f;
        }
        if (hasTerrainSpot)
        {
            // FindSharpTearsSpot scans solid tiles within 200 px and prefers an
            // opening tile; PreviousPosition is the open voxel the aim ray passed through.
            float spread = 8f * MagicWeaponCatalog.WorldUnitsPerPixel;
            spawnPos = openCenter +
                right * ((GD.Randf() * 2f - 1f) * spread) +
                up * ((GD.Randf() * 2f - 1f) * spread);
            direction = target - spawnPos;
            if (direction.LengthSquared() < 0.04f)
                direction = terrainCenter - openCenter;
        }
        else
        {
            // No solid opening near the aim point: fallback near the player tile.
            // Map the 2D player-centered screen tile to the camera plane at aim height
            // so the first-person blade starts in front of the player instead of at
            // body height offset far above/below the crosshair.
            spawnPos = _camera3D.GlobalPosition + forward * 1.0f +
                right * ((GD.Randf() * 2f - 1f) * 0.5f) +
                up * ((GD.Randf() * 2f - 1f) * 0.25f);
            direction = target - spawnPos;
        }
        if (direction.LengthSquared() < 0.01f) direction = forward;
        direction = direction.Normalized();

        float ai1 = SharpTearsScaleOverrideForTest >= 0f
            ? SharpTearsScaleOverrideForTest
            : GD.Randf() * 0.5f + 0.8f;
        var projectile = new SharpTearsProjectile
        {
            Name = "SharpTears756",
            OwnerPlayer = this,
            BasePosition = spawnPos,
            AimDirection = direction,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            ArmorPenetration = SelectedItemPrefixArmorPenetration + Equipment.AccessoryArmorPenetration,
            Ai1Scale = ai1,
        };
        _main.AddChild(projectile);
        SharpTearsCastsForTest++;
        return projectile;
    }

    private bool IsSkyFractureLineBlocked(Vector3 from, Vector3 to)
    {
        if (_main?.Terrain == null) return false;
        Vector3 delta = to - from;
        float distance = delta.Length();
        if (distance <= 1e-4f) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(from, delta / distance, distance + 0.04f);
        return hit != null;
    }

    private Vector3 ResolveMagicAimPoint(float maxBlocks, float fallbackDistance)
    {
        if (_main?.Terrain != null)
        {
            var hit = RaycastTerrain(maxBlocks);
            if (hit != null)
                return _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
        }
        Vector3 forward = -_camera3D!.GlobalBasis.Z.Normalized();
        return _camera3D.GlobalPosition + forward * fallbackDistance;
    }

    private MagicHazardProjectile SpawnCatalogMagicHazard(
        MagicWeaponDefinition def, int baseDamage, Vector3 cameraPosition)
    {
        Vector3 forward = -_camera3D!.GlobalBasis.Z.Normalized();
        int damage = ComputeMagicDamage(baseDamage);
        int critChance = MagicCritChance + SelectedItemCriticalBonus;
        Vector3 spawnPos = cameraPosition + forward * 0.85f;
        Vector3 target = Vector3.Zero;
        bool hasTarget = false;
        switch (def.HazardKind)
        {
            case MagicHazardKind.NimbusCloud:
                target = ResolveMagicAimPoint(18f, 8f);
                hasTarget = true;
                break;
            case MagicHazardKind.ClingerWall:
                target = ResolveMagicAimPoint(24f, 5f);
                spawnPos = target;
                break;
        }
        var hazard = new MagicHazardProjectile
        {
            Name = def.ItemId + "Hazard",
            HazardKind = def.HazardKind,
            OwnerPlayer = this,
            SourceItemId = def.ItemId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = Mathf.RoundToInt(def.ArmorPenetration) + Equipment.AccessoryArmorPenetration,
            Kind = DamageType.Magic,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            Color = def.Color,
            SpriteName = def.SpriteName,
            SpriteFrames = def.SpriteFrames,
            SpriteColumns = def.SpriteColumns,
            SpriteRows = def.SpriteRows,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            SpriteFps = def.SpriteFps,
            LifeSeconds = def.LifeSeconds,
            Velocity = def.HazardKind == MagicHazardKind.MagnetSphere
                ? forward * def.SpeedWorldPerSec
                : Vector3.Zero,
            TargetPosition = target,
            HasTarget = hasTarget,
            TravelSpeed = def.SpeedWorldPerSec,
        };
        _main!.AddChild(hazard);
        hazard.GlobalPosition = spawnPos;
        return hazard;
    }

    /// <summary>Test entry point for catalog magic weapons (same path as <see cref="TryCastMissingMagicWeapon"/>).</summary>
    public bool CastCatalogMagicWeaponForTest(string itemId, int baseDamage) =>
        TryCastMissingMagicWeapon(itemId, baseDamage);

    public float GetUseCooldownForTest() => _useCooldown;

    // Vanilla Hive Wand (Item 1129): tileWand 1124 Hive consumed, places tile 225 HiveBlock.
    private bool TryUseHiveWand()
    {
        _useCooldown = Mathf.Max(_useCooldown, 10f / 60f); // vanilla useTime 10
        if (_main?.Terrain == null || _camera3D == null || Inventory.CountItem("Hive") <= 0)
            return false;
        int tileBoost = TileInteractionBoost("HiveWand", placement: true);
        float reach = TileInteractionRayDistanceBlocks(tileBoost);
        using var hit = RaycastTerrain(reach);
        if (hit == null) return false;
        int hitModel = _main.GetVoxelModel(hit.Position);
        Vector3I target = Blocks.IsCuttableModel(hitModel) ? hit.Position : hit.PreviousPosition;
        if (!IsInTileInteractionRange(target, tileBoost)) return false;
        return PlaceHiveBlockAt(target);
    }

    /// <summary>Place a HiveBlock voxel through the Hive Wand (consumes one Hive item).</summary>
    public bool PlaceHiveBlockAt(Vector3I voxelPos)
    {
        if (_main?.Terrain == null || Inventory.CountItem("Hive") <= 0) return false;
        string blockId = Blocks.BlockIdFromItem("Hive") ?? "HiveBlock";
        int modelId = Blocks.Model(blockId);
        if (modelId <= 0) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int existingModel = (int)tool.GetVoxel(voxelPos);
        if (existingModel != 0 && !Blocks.IsCuttableModel(existingModel)) return false;
        Vector3 worldCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        Vector3 delta = worldCenter - GlobalPosition;
        float halfW = GetBodyRadius() + 0.1f;
        float halfH = GetFeetOffsetY() + 0.05f;
        if (Mathf.Abs(delta.X) < halfW && Mathf.Abs(delta.Z) < halfW && delta.Y > -halfH && delta.Y < halfH)
            return false;
        if (!Inventory.ConsumeItem("Hive", 1)) return false;
        tool.SetVoxel(voxelPos, (ulong)modelId);
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        _main.Persistence?.RecordVoxelEdit(voxelPos, modelId);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, modelId);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
        if (BlockPalette.IsTrackBlock(blockId))
            RefreshTrackConnectivity(voxelPos);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, voxelPos);
        return true;
    }

    private MagicProjectile SpawnCatalogMagicWeapon(
        MagicWeaponDefinition def, int baseDamage, Vector3 cameraPosition, float phase)
    {
        Vector3 forward = -_camera3D!.GlobalBasis.Z.Normalized();
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        Vector3 spawnPos;
        Vector3 direction;

        if (def.RandomSpawnOffsetMaxPx > 0f)
        {
            // Ruby Staff: pointPosition += random circular edge (12 px), no aim remap.
            // Sky Fracture: spawn 20..60 px around the player, then aim at the cursor with
            // 25% blend back toward the firing direction.
            float minOffset = def.RandomSpawnOffsetMinPx;
            float maxOffset = def.RandomSpawnOffsetMaxPx;
            if (def.ItemId == "SkyFracture")
            {
                Vector3 playerCenter = GlobalPosition + Vector3.Up * 1.2f;
                Vector3 target = ResolveMagicAimPoint(48f, 12f);
                float angle = SkyFractureInitialAngleOverrideForTest > -9000f
                    ? SkyFractureInitialAngleOverrideForTest
                    : GD.Randf() * Mathf.Tau;
                float radiusPx = SkyFractureRadiusPxOverrideForTest > 0f
                    ? SkyFractureRadiusPxOverrideForTest
                    : Mathf.Lerp(minOffset, maxOffset, GD.Randf());
                Vector3 radial = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
                Vector3 candidate = playerCenter + radial * (radiusPx * MagicWeaponCatalog.WorldUnitsPerPixel);
                int attempts = 0;
                for (int attempt = 0; attempt < 50; attempt++)
                {
                    if (attempt > 0)
                    {
                        angle = GD.Randf() * Mathf.Tau;
                        radiusPx = Mathf.Lerp(minOffset, maxOffset, GD.Randf());
                        radial = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
                        candidate = playerCenter + radial * (radiusPx * MagicWeaponCatalog.WorldUnitsPerPixel);
                    }
                    attempts++;
                    // Vanilla Collision.CanHit(playerCenter, candidate + radial*8px).
                    Vector3 probeEnd = candidate + radial * (8f * MagicWeaponCatalog.WorldUnitsPerPixel);
                    if (!IsSkyFractureLineBlocked(playerCenter, probeEnd)) break;
                }
                SkyFractureSpawnAttemptsForTest = attempts;
                spawnPos = candidate;
                direction = target - spawnPos;
                direction = direction.LengthSquared() > 0.001f
                    ? direction.Normalized().Lerp(forward, 0.25f).Normalized()
                    : forward;
            }
            else
            {
                float radius = Mathf.Lerp(minOffset, maxOffset, GD.Randf()) * MagicWeaponCatalog.WorldUnitsPerPixel;
                float angle = GD.Randf() * Mathf.Tau;
                spawnPos = cameraPosition + forward * 0.85f +
                    (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized() * radius;
                direction = forward;
            }
        }
        else
        {
            spawnPos = cameraPosition + forward * 0.85f;
            direction = forward;
        }

        if (def.SpreadRadians > 0f)
        {
            direction = direction.Rotated(up, (float)GD.RandRange(-def.SpreadRadians, def.SpreadRadians));
            direction = direction.Rotated(right, (float)GD.RandRange(-def.SpreadRadians, def.SpreadRadians)).Normalized();
        }

        // Vanilla gem-staff features apply (int)(damage * multiplier) truncation before spawning.
        int scaledBaseDamage = Mathf.Max(1, (int)(baseDamage * def.DamageMultiplier));
        // PackGemStaffFeatures.RepeatsGem: wearing the matching gem robe adds +4 damage
        // (and +1 knockback) to that staff's bolts.
        if (MatchingGemRobe(def.ItemId) is { } robeId && Equipment.BodyArmor?.ItemId == robeId)
            scaledBaseDamage += 4;
        int damage = ComputeMagicDamage(scaledBaseDamage);
        var projectile = new MagicProjectile
        {
            Name = def.ItemId + "Projectile",
            Position = spawnPos,
            Velocity = direction * def.SpeedWorldPerSec,
            Damage = damage,
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            PierceRemaining = def.Pierce,
            BoltColor = def.Color,
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = def.SpriteName,
            SpriteFrames = def.SpriteFrames,
            SpriteColumns = def.SpriteColumns,
            SpriteRows = def.SpriteRows,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            SpriteFps = def.SpriteFps,
            LifeSeconds = def.LifeSeconds,
            CollisionRadius = def.CollisionRadius,
            InitialScale = def.InitialScale,
            AirDragPerTick = def.AirDragPerTick,
            GravityScale = MagicWeaponCatalog.GravityScaleFor(def),
            GravityDelaySeconds = def.GravityDelayTicks / 60f,
            DieOnTerrain = def.DieOnTerrain,
            BounceOnTerrain = def.BounceOnTerrain,
            MaxTerrainBounces = def.MaxTerrainBounces,
            TerrainBounceDamping = def.TerrainBounceDamping,
            TerrainBounceConsumesPierce = def.TerrainBounceConsumesPierce,
            HitBuffId = def.HitBuffId,
            HitBuffSeconds = def.HitBuffSeconds,
            HitBuffSecondsMax = def.HitBuffSecondsMax,
            HitBuffChance = def.HitBuffChance,
            HomingRange = def.HomingRange,
            HomingSpeed = def.HomingSpeed > 0f ? def.HomingSpeed : def.SpeedWorldPerSec,
            HomingTurn = def.HomingTurn,
            AccelerationStartTicks = def.AccelerationStartTicks,
            AccelerationEndTicks = def.AccelerationEndTicks,
            AccelerationPerTick = def.AccelerationPerTick,
            DecelerationStartTicks = def.DecelerationStartTicks,
            DecelerationPerTick = def.DecelerationPerTick,
            KillSpeed = def.KillSpeedWorld,
            SpinRadiansPerTick = def.SpinRadiansPerTick,
            ShrinkAfterTicks = def.ShrinkAfterTicks,
            ShrinkPerTick = def.ShrinkPerTick,
            SwirlAmplitude = def.SwirlAmplitude,
            SwirlPeriodTicks = def.SwirlPeriodTicks,
            SwirlPhase = phase,
            CurveAccelerationMin = def.CurveAccelerationMinPx,
            CurveAccelerationMax = def.CurveAccelerationMaxPx,
            CurveGrowthPerTick = def.CurveGrowthPerTick,
            CurveSpeedCap = def.CurveSpeedCapWorld,
            ExplodeOnDeath = def.ExplodeOnDeath,
            ExplosionRadius = def.ExplosionRadius,
            ExplosionDamage = def.ExplodeOnDeath
                ? Mathf.Max(1, (int)(damage * def.ExplosionDamageScale))
                : 0,
            ExplosionColor = def.ExplosionColor,
            ExplosionBuffId = def.ExplosionBuffId,
            ExplosionBuffSeconds = def.ExplosionBuffSeconds,
            ExplosionBuffSecondsMax = def.ExplosionBuffSecondsMax,
            UsesLocalNPCImmunity = def.UsesLocalImmunity,
            LocalHitCooldownSeconds = def.LocalHitCooldownSeconds,
            UsesStaticNPCImmunity = def.UsesStaticImmunity,
            StaticHitCooldownSeconds = def.StaticHitCooldownSeconds,
            ArmorPenetration = Mathf.RoundToInt(def.ArmorPenetration) + Equipment.AccessoryArmorPenetration,
            MaxFallSpeed = def.ItemId == "ToxicFlask" ? 32f * (0.5f / 16f) * 60f : 0f,
            TrailColor = new Color(def.Color.R, def.Color.G, def.Color.B, 0.55f),
            TrailIntervalSeconds = 0.06f,
        };
        projectile.SourceItemId = def.ItemId;
        _main!.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        return projectile;
    }

    private static string? MatchingGemRobe(string itemId) => itemId switch
    {
        "AmethystStaff" => "AmethystRobe",
        "TopazStaff" => "TopazRobe",
        "SapphireStaff" => "SapphireRobe",
        "EmeraldStaff" => "EmeraldRobe",
        "AmberStaff" => "AmberRobe",
        "RubyStaff" => "RubyRobe",
        "DiamondStaff" => "DiamondRobe",
        _ => null,
    };
}
