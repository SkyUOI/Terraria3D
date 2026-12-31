using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Vanilla 1.4.6.2 special chain weapons (Projectile.cs aiStyle 13 / Anchor 383).</summary>
public partial class Player
{
    private VanillaChainProjectile? _activeChainWeapon;

    /// <summary>Test/showcase access to the most recently spawned special chain projectile.</summary>
    public VanillaChainProjectile? ActiveChainWeaponForTest => _activeChainWeapon;

    internal bool TryUseVanillaChainWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!ChainWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_main == null) return true;

        if (_activeChainWeapon != null && GodotObject.IsInstanceValid(_activeChainWeapon) &&
            !_activeChainWeapon.Finished && !_activeChainWeapon.IsReturning)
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

        var chain = new VanillaChainProjectile
        {
            Name = def.ItemId + "ChainProjectile",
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
            ThrowSpeedWorld = ChainWeaponCatalog.ThrowSpeedWorld(def),
            ReturnSpeedWorld = ChainWeaponCatalog.ReturnSpeedWorld(def),
            ReturnThresholdWorld = ChainWeaponCatalog.ReturnThresholdWorld(def),
            SpriteName = def.SpriteName,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            Color = def.Color,
            LightColor = def.LightColor,
        };
        _main.AddChild(chain);
        _activeChainWeapon = chain;
        if (selected != null) PlayItemUseOrSwing(selected);
        return true;
    }

    /// <summary>Apply vanilla melee flask imbue (Weapon Imbue buffs) to a chain weapon hit.</summary>
    public int ApplyChainFlaskImbue(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true, isDirectMelee: false);
}
