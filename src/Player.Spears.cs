using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Vanilla 1.4.6.2 spear / jousting-lance melee weapons (AI_019_Spears).</summary>
public partial class Player
{
    private SpearProjectile? _activeSpear;

    /// <summary>Aim origin for 3D spear thrusts (camera eye in this adaptation).</summary>
    public Vector3 SpearAimOrigin =>
        _camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up * 1.1f;

    /// <summary>Test/showcase access to the most recently spawned spear thrust.</summary>
    public SpearProjectile? ActiveSpearForTest => _activeSpear;

    internal bool TryUseSpearWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!SpearWeaponCatalog.TryGet(itemId, out var def)) return false;
        if (_camera3D == null || _main == null) return true;

        // Channeled jousting lances keep a single active thrust while held; do not spawn a
        // duplicate on each held-use repeat.
        if (def.IsLance && _activeSpear != null && GodotObject.IsInstanceValid(_activeSpear) &&
            !_activeSpear.Finished && _activeSpear.SourceItemId == itemId)
            return true;

        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? -1);
        float prefixSpeed = prefix?.SpeedBonus ?? 0f;
        float meleeSpeed = Math.Max(0.25f, MeleeSpeedMultiplier);
        float animationTicks = def.UseTimeTicks / Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
        float useSeconds = Math.Max(1f / 60f, animationTicks / 60f);
        _useCooldown = useSeconds;
        _swingDuration = useSeconds;
        _swingTimer = useSeconds;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        int critChance = Math.Max(weaponCritBonus, def.CritChanceBonus) + MeleeCritChance;
        int damage = ComputeMeleeDamage(itemBaseDamage);
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();

        var spear = new SpearProjectile
        {
            Name = def.ItemId + "SpearProjectile",
            OwnerPlayer = this,
            Definition = def,
            SourceItemId = def.ItemId,
            ProjectileId = def.ProjectileId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = (prefix?.ArmorPenetration ?? 0) + Equipment.AccessoryArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(def.Knockback),
            IsLance = def.IsLance,
            Forward = forward,
            AnimationMax = animationTicks,
            ShootSpeedPxPerTick = def.ShootSpeedPxPerTick,
            HitboxMeleeSpeed = meleeSpeed,
            SpriteName = def.SpriteName,
            SpritePixelWorldSize = def.SpritePixelWorldSize,
            Color = def.Color,
            DustColor = def.DustColor,
        };
        _main.AddChild(spear);
        _activeSpear = spear;
        if (selected != null) PlayItemUseOrSwing(selected);
        return true;
    }

    /// <summary>Apply vanilla melee flask imbue (Weapon Imbue buffs) to a spear hit.</summary>
    public int ApplySpearFlaskImbue(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true, isDirectMelee: false);
}
