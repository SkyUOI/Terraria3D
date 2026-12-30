using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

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
    /// Returns false only when <paramref name="itemId"/> is not a catalog weapon.
    /// </summary>
    internal bool TryCastMissingMagicWeapon(string itemId, int baseDamage)
    {
        if (!MagicWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_camera3D == null || _main == null) return true;

        int manaCost = Math.Max(1, (int)(def.ManaCost * ManaCostMultiplier));
        if (Mana < manaCost) return true;
        Mana -= manaCost;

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
        int damage = ComputeMagicDamage(baseDamage, RollCritical(MagicCritChance));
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
            Kind = DamageType.Magic,
            Knockback = def.Knockback,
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
                float radius = Mathf.Lerp(minOffset, maxOffset, GD.Randf()) * MagicWeaponCatalog.WorldUnitsPerPixel;
                float angle = GD.Randf() * Mathf.Tau;
                Vector3 radial = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
                Vector3 playerCenter = GlobalPosition + Vector3.Up * 1.2f;
                spawnPos = playerCenter + radial * radius;
                Vector3 target = cameraPosition + forward * 12f;
                Vector3 toTarget = target - spawnPos;
                direction = toTarget.LengthSquared() > 0.001f
                    ? toTarget.Normalized().Lerp(forward, 0.25f).Normalized()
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
        int damage = ComputeMagicDamage(scaledBaseDamage, RollCritical(MagicCritChance));
        var projectile = new MagicProjectile
        {
            Name = def.ItemId + "Projectile",
            Position = spawnPos,
            Velocity = direction * def.SpeedWorldPerSec,
            Damage = damage,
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
            ArmorPenetration = Mathf.RoundToInt(def.ArmorPenetration),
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
