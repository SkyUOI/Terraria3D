using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 sword projectile weapons: broadsword swing + sword beam/sickle/seed
/// projectiles, and Bladetongue's on-hit ichor spit (Projectile 524).
/// </summary>
public partial class Player
{
    public int SwordSwingHits { get; private set; }
    public int SwordProjectilesSpawned { get; private set; }
    public int IchorSpitsSpawned { get; private set; }

    internal bool TryUseVanillaSwordWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!SwordBeamWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_main == null || _camera3D == null) return true;

        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? -1);
        float prefixSpeed = prefix?.SpeedBonus ?? 0f;
        float meleeSpeed = Math.Max(0.25f, MeleeSpeedMultiplier);
        float speedFactor = Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
        float useSeconds = def.UseTimeTicks / 60f / speedFactor;
        _useCooldown = useSeconds;
        _swingDuration = def.UseAnimationTicks / 60f / speedFactor;
        _swingTimer = _swingDuration;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        int critChance = SelectedWeaponCritChance(def.CritChanceBonus);
        bool critical = RollCritical(critChance);
        int armorPenetration = (prefix?.ArmorPenetration ?? 0) + Equipment.AccessoryArmorPenetration;
        int swingDamage = ComputeMeleeDamage(itemBaseDamage);
        int projectileDamage = ComputeMeleeDamage(itemBaseDamage);

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        float knockback = ApplySelectedPrefixKnockback(def.Knockback);
        PerformSwordMeleeSwing(def, selected, swingDamage, critical, armorPenetration, critChance, knockback);
        if (def.SpawnsProjectileOnUse)
            SpawnSwordProjectile(def, itemId, projectileDamage, forward,
                _camera3D.GlobalPosition + forward * 0.9f, knockback,
                def.SpriteName, def.SpritePixelWorldSize, def.Color, def.LightColor,
                critChance: critChance, armorPenetration: armorPenetration);
        if (selected != null) PlayItemUseOrSwing(selected);
        return true;
    }

    private void PerformSwordMeleeSwing(SwordBeamWeaponDefinition def, ItemStack? selected, int damage,
        bool critical, int armorPenetration, int critChance, float knockback)
    {
        if (_camera3D == null) return;
        var spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState == null) return;
        float meleeScale = MeleeScaleMultiplier;
        var sphere = new SphereShape3D { Radius = 1.0f * meleeScale };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = sphere,
            Transform = new Transform3D(Basis.Identity,
                _camera3D.GlobalPosition - _camera3D.GlobalBasis.Z * (2.5f * meleeScale)),
            CollisionMask = 1,
        };
        IDamageable? hitTarget = null;
        foreach (var result in spaceState.IntersectShape(query))
        {
            var collider = result["collider"].As<Node>();
            if (collider is entities.npcs.Npc) continue;
            if (collider is IDamageable target && target != this && !target.IsDead)
            {
                hitTarget = target;
                break;
            }
        }
        if (hitTarget == null) return;

        int dealtDamage = damage;
        if (hitTarget is Entity flaskTarget)
            dealtDamage = ApplyFlaskImbueToEntity(flaskTarget, dealtDamage, applyNaniteDamageBoost: true);
        Vector3 knockbackDir = (hitTarget.GlobalPosition - GlobalPosition).Normalized();
        hitTarget.TakeDamage(dealtDamage, knockbackDir, knockback, DamageType.Melee, critical,
            rollDamageVariance: true, armorPenetration: armorPenetration);
        SwordSwingHits++;

        if (def.SpawnsIchorOnHit && _camera3D != null)
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            Vector3 right = _camera3D.GlobalBasis.X.Normalized();
            Vector3 raw = forward * 100f +
                right * (float)GD.RandRange(-25.0, 26.0) +
                Vector3.Up * (float)GD.RandRange(-75.0, 76.0);
            if (raw.LengthSquared() < 0.001f) raw = forward;
            Vector3 direction = raw.Normalized();
            float speedPx = (float)GD.RandRange(
                SwordBeamWeaponCatalog.IchorSpeedMinPxPerTick,
                SwordBeamWeaponCatalog.IchorSpeedMaxPxPerTick) *
                (SwordBeamWeaponCatalog.IchorExtraUpdates + 1);
            float speedWorld = SwordBeamWeaponCatalog.PxPerTickToWorldPerSec(speedPx);
            Vector3 origin = hitTarget is Node3D hitNode
                ? hitNode.GlobalPosition + Vector3.Up * 0.7f
                : GlobalPosition + forward * 1.8f;
            SpawnSwordProjectile(def, def.ItemId,
                Math.Max(1, (int)(damage * SwordBeamWeaponCatalog.IchorDamageMultiplier)),
                direction, origin, knockback * SwordBeamWeaponCatalog.IchorKnockbackMultiplier,
                def.SpriteName, def.SpritePixelWorldSize, def.Color, def.LightColor,
                fixedSpeedWorld: speedWorld, pierce: SwordBeamWeaponCatalog.IchorPierce,
                lifeSeconds: SwordBeamWeaponCatalog.IchorLifeSeconds,
                critChance: critChance, armorPenetration: armorPenetration);
            IchorSpitsSpawned++;
        }
    }

    private VanillaSwordProjectile? SpawnSwordProjectile(SwordBeamWeaponDefinition def, string sourceItemId,
        int damage, Vector3 direction, Vector3 origin, float knockback, string spriteName,
        float pixelSize, Color color, Color lightColor, float? fixedSpeedWorld = null,
        int? pierce = null, float? lifeSeconds = null, int critChance = 0, int armorPenetration = 0)
    {
        if (_main == null) return null;
        if (direction.LengthSquared() < 0.001f) direction = Vector3.Forward;
        direction = direction.Normalized();
        float speed = fixedSpeedWorld ?? SwordBeamWeaponCatalog.ProjectileSpeedWorld(def);
        var projectile = new VanillaSwordProjectile
        {
            Name = sourceItemId + "SwordProjectile",
            OwnerPlayer = this,
            Definition = def,
            SourceItemId = sourceItemId,
            ProjectileId = def.ProjectileId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = armorPenetration,
            Knockback = knockback,
            Velocity = direction * speed,
            SpriteName = spriteName,
            SpritePixelWorldSize = pixelSize,
            Color = color,
            LightColor = lightColor,
            LifeSeconds = lifeSeconds ?? def.LifeSeconds,
            PierceRemaining = pierce ?? def.Pierce,
            CollisionRadius = def.CollisionRadius,
            StaticImmunitySeconds = def.StaticImmunitySeconds,
            HitBuffId = def.HitBuffId,
            HitBuffMinSeconds = def.HitBuffMinSeconds,
            HitBuffMaxSeconds = def.HitBuffMaxSeconds,
            VelocityDampingPerTick = def.VelocityDampingPerTick,
            GravityWorldPerSec2 = SwordBeamWeaponCatalog.GravityWorldPerSecSquared(def),
            GravityDelayTicks = def.GravityDelayTicks,
            HorizontalDragPerTick = def.HorizontalDragPerTick,
            TileCollide = def.TileCollide,
            OrientAlongVelocity = def.OrientAlongVelocity,
            SpinRadiansPerSecond = def.SpinRadiansPerSecond,
            SpawnsSeedsOnDeath = def.SpawnsSeedsOnDeath,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        SwordProjectilesSpawned++;
        return projectile;
    }

    /// <summary>Apply vanilla melee flask imbue (Weapon Imbue buffs) to sword projectile hits.</summary>
    public int ApplySwordFlaskImbue(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true, isDirectMelee: false);
}
