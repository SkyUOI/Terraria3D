using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Vanilla 1.4.6.2 boomerang / chakram melee weapons (BoomerangWeaponCatalog).</summary>
public partial class Player
{
    internal bool TryThrowBoomerangWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!BoomerangWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_camera3D == null || _main == null) return true;

        float prefixSpeed = ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? -1)?.SpeedBonus ?? 0f;
        float useSeconds = def.UseTimeTicks / 60f /
            Math.Max(0.25f, (1f + prefixSpeed) * MeleeSpeedMultiplier);
        _useCooldown = Math.Max(1f / 60f, useSeconds);

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.85f;
        var prefix = ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? -1);
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = MeleeCritChance + Math.Max(0, weaponCritBonus);
        var projectile = new BoomerangProjectile
        {
            Name = def.ItemId + "Boomerang",
            OwnerPlayer = this,
            SourceItemId = def.ItemId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = (prefix?.ArmorPenetration ?? 0) + Equipment.AccessoryArmorPenetration,
            Kind = DamageType.Melee,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            Color = def.Color,
            SpriteName = def.SpriteName,
            SpriteFrames = def.SpriteFrames,
            SpriteColumns = def.SpriteColumns,
            SpriteRows = def.SpriteRows,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            SpriteFps = def.SpriteFps,
            Velocity = forward * BoomerangWeaponCatalog.InitialSpeedWorld(def),
            CollisionRadius = def.CollisionRadius,
            OutboundTicks = def.OutboundTicks,
            DoesOutboundHoming = def.DoesOutboundHoming,
            HomingRangeWorld = BoomerangWeaponCatalog.HomingRangeWorld(def),
            HomingTargetSpeedWorld = BoomerangWeaponCatalog.HomingTargetSpeedWorld(def),
            HomingAccelPerTick = BoomerangWeaponCatalog.HomingAccelWorldPerTick(def),
            HomingStartTicks = BoomerangWeaponCatalog.HomingStartTicks(def),
            HomingExpireTicks = BoomerangWeaponCatalog.HomingExpireTicks(def),
            ReturnSpeedWorld = BoomerangWeaponCatalog.ReturnSpeedWorld(def),
            ReturnAccelPerTick = BoomerangWeaponCatalog.ReturnAccelWorldPerTick(def),
            ZeroVelocityOnReturn = def.ZeroVelocityOnReturn,
            ReflectOutboundOnTerrain = def.ReflectOutboundOnTerrain,
            UsesLocalImmunity = def.UsesLocalImmunity,
            LocalHitCooldownSeconds = def.LocalHitCooldownSeconds,
            KillDistanceWorld = def.KillDistanceWorld,
            HitBuffId = def.HitBuffId,
            HitBuffSeconds = def.HitBuffSeconds,
            HitBuffChance = def.HitBuffChance,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        return true;
    }
}
