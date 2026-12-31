using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Vanilla 1.4.6.2 yoyo weapons (Projectile.cs aiStyle 99 / AI_099_2_Yoyos).</summary>
public partial class Player
{
    private VanillaYoyoProjectile? _activeVanillaYoyo;

    /// <summary>Test/showcase access to the most recently spawned vanilla yoyo.</summary>
    public VanillaYoyoProjectile? ActiveVanillaYoyoForTest => _activeVanillaYoyo;

    internal bool TryUseVanillaYoyoWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!YoyoWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_main == null) return true;

        // One active yoyo per owner: channeled held-use repeats must not spawn a second one.
        if (_activeVanillaYoyo != null && GodotObject.IsInstanceValid(_activeVanillaYoyo) &&
            !_activeVanillaYoyo.Finished && !_activeVanillaYoyo.IsReturning)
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

        var yoyo = new VanillaYoyoProjectile
        {
            Name = def.ItemId + "YoyoProjectile",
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
            RangeWorld = YoyoWeaponCatalog.ComputeRangeWorld(def, meleeSpeed),
            TopSpeedWorldPerSec = YoyoWeaponCatalog.ComputeTopSpeedWorldPerSec(def, meleeSpeed),
            LifetimeSeconds = YoyoWeaponCatalog.ComputeLifetimeSeconds(def, meleeSpeed),
            SpriteName = def.SpriteName,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            Color = def.Color,
            LightColor = def.LightColor,
        };
        _main.AddChild(yoyo);
        _activeVanillaYoyo = yoyo;
        if (selected != null) PlayItemUseOrSwing(selected);
        return true;
    }

    /// <summary>Apply vanilla melee flask imbue (Weapon Imbue buffs) to a yoyo hit.</summary>
    public int ApplyYoyoFlaskImbue(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true, isDirectMelee: false);
}
