using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Vanilla 1.4.6.2 channeled flail weapons (Projectile.cs aiStyle 15 / AI_015_Flails).</summary>
public partial class Player
{
    private VanillaFlailProjectile? _activeVanillaFlail;

    /// <summary>Test/showcase access to the most recently spawned vanilla flail.</summary>
    public VanillaFlailProjectile? ActiveVanillaFlailForTest => _activeVanillaFlail;

    internal bool TryUseVanillaFlailWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!FlailWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_main == null) return true;

        if (_activeVanillaFlail != null && GodotObject.IsInstanceValid(_activeVanillaFlail) &&
            !_activeVanillaFlail.Finished && !_activeVanillaFlail.IsReturning)
            return true;

        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? -1);
        float prefixSpeed = prefix?.SpeedBonus ?? 0f;
        float meleeSpeed = Math.Max(0.25f, MeleeSpeedMultiplier);
        float useSeconds = def.UseTimeTicks / 60f /
            Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
        _useCooldown = useSeconds;
        _swingDuration = useSeconds;
        _swingTimer = useSeconds;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        int critChance = SelectedWeaponCritChance(def.CritChanceBonus);
        int damage = ComputeMeleeDamage(itemBaseDamage);
        Vector3 direction = AimDirection;
        if (direction.LengthSquared() < 0.001f) direction = Vector3.Forward;
        direction = direction.Normalized();

        var flail = new VanillaFlailProjectile
        {
            Name = def.ItemId + "FlailProjectile",
            OwnerPlayer = this,
            Definition = def,
            SourceItemId = def.ItemId,
            ProjectileId = def.ProjectileId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = (prefix?.ArmorPenetration ?? 0) + Equipment.AccessoryArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            InitialDirection = direction,
            ThrowSpeedWorld = FlailWeaponCatalog.ThrowSpeedWorld(def),
            RetractSpeedWorld = FlailWeaponCatalog.RetractSpeedWorld(def),
            OutRangeWorld = FlailWeaponCatalog.OutRangeWorld(def),
            ReturnKillDistanceWorld = FlailWeaponCatalog.ReturnKillDistanceWorld(def),
            TimeoutTicks = def.TimeoutTicks,
            SpriteName = def.SpriteName,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            Color = def.Color,
            LightColor = def.LightColor,
        };
        _main.AddChild(flail);
        _activeVanillaFlail = flail;
        if (selected != null) PlayItemUseOrSwing(selected);
        return true;
    }

    /// <summary>Apply vanilla melee flask imbue (Weapon Imbue buffs) to a flail hit.</summary>
    public int ApplyFlailFlaskImbue(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true, isDirectMelee: false);
}
