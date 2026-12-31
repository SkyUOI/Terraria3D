using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 festive launcher batch: Snowman Cannon (1946) with homing
/// snowman rockets 338-341 / 803-810 + fragments 862/863, and Celebration Mk2
/// (3930) with held Projectile 714 and firework rockets 715-718.
/// </summary>
public partial class Player
{
    public int FestiveLauncherVolleysFired { get; private set; }
    public int FestiveLauncherProjectilesSpawned { get; private set; }
    public int CelebrationVolleysFired { get; private set; }
    public int CelebrationRocketsSpawned { get; private set; }

    /// <summary>Test/showcase hook: forces Celebration firework mode 0-6; -1 = vanilla cycling.</summary>
    public int CelebrationForcedModeForTest { get; set; } = -1;

    public bool IsCelebrationMk2Selected() =>
        Inventory.SelectedItem?.ItemId == "Celeb2";

    internal bool TryUseVanillaFestiveLauncherWeapon(string itemId)
    {
        if (!FestiveLauncherCatalog.TryGet(itemId, out var def)) return false;
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;

        if (def.Kind == FestiveLauncherKind.CelebrationMk2)
        {
            if (!HasFestiveLauncherAmmo())
                return true;
            var held = FindActiveCelebrationHeld();
            if (held == null)
            {
                held = new CelebrationHeldProjectile
                {
                    Name = "CelebrationHeldProjectile",
                    OwnerPlayer = this,
                    SourceItemId = def.ItemId,
                };
                _main.AddChild(held);
                held.GlobalPosition = _camera3D.GlobalPosition + forward * 0.85f;
            }
            held.RefreshChannel(forward, CelebrationForcedModeForTest);
            if (selected != null)
                PlayItemUseOrBow(selected);
            return true;
        }

        if (!TryConsumeFestiveLauncherAmmo(def.WeaponAmmoSaveChance, out var ammo))
            return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        float prefixKnockback = prefix?.KnockbackMult ?? 1f;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        int rawTotalDamage = itemBaseDamage + ammo.Damage;
        int volleyDamage = rawTotalDamage <= 0 ? 0 : ComputeRangedDamage(rawTotalDamage);
        float knockback = def.Knockback * prefixKnockback + ammo.Knockback;
        float speedWorld = def.ShootSpeedPxPerTick * shootSpeedMult *
            FestiveLauncherCatalog.PxPerUpdateToWorldPerSec();
        int critChance = RangedCritChance +
            Math.Max(selected?.Type?.CritBonus ?? 0, 0) +
            SelectedItemPrefixCritBonus;
        int projectileId = ammo.SnowmanProjectileId;
        if (projectileId <= 0) return true;
        var projectile = FestiveLauncherProjectile.Create(projectileId, this, def.ItemId,
            volleyDamage, knockback, forward * speedWorld, critChance,
            SelectedItemPrefixArmorPenetration);
        _main.AddChild(projectile);
        projectile.GlobalPosition = _camera3D.GlobalPosition + forward * 0.9f;
        FestiveLauncherProjectilesSpawned++;
        FestiveLauncherVolleysFired++;
        if (selected != null)
            PlayItemUseOrBow(selected);
        return true;
    }

    private CelebrationHeldProjectile? FindActiveCelebrationHeld()
    {
        if (GetTree() == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("celebration_held_projectile"))
        {
            if (node is CelebrationHeldProjectile held && held.OwnerPlayer == this &&
                !held.Finished && !held.IsQueuedForDeletion())
                return held;
        }
        return null;
    }

    internal bool TryFireCelebrationVolley(CelebrationHeldProjectile held, int mode)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.ItemId != "Celeb2") return false;
        if (!FestiveLauncherCatalog.TryGet("Celeb2", out var def)) return false;
        if (!TryConsumeFestiveLauncherAmmo(def.WeaponAmmoSaveChance, out var ammo))
            return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected.PrefixId);
        float prefixKnockback = prefix?.KnockbackMult ?? 1f;
        int volleyDamage = ComputeRangedDamage(itemBaseDamage + ammo.Damage);
        float knockback = def.Knockback * prefixKnockback + ammo.Knockback;
        int critChance = RangedCritChance +
            Math.Max(selected.Type?.CritBonus ?? 0, 0) +
            SelectedItemPrefixCritBonus;
        int projectileId = ammo.CelebrationProjectileId;
        if (projectileId <= 0) return false;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f)
            forward = held.AimDirection.LengthSquared() > 0.001f
                ? held.AimDirection : Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;

        float speedPx = FestiveLauncherCatalog.CelebrationRocketSpeedPxPerTick +
            (mode == 3 ? FestiveLauncherCatalog.CelebrationModeThreeBonusSpeedPxPerTick : 0f);
        float speedWorld = speedPx *
            FestiveLauncherCatalog.PxPerUpdateToWorldPerSec(FestiveLauncherCatalog.CelebrationExtraUpdates);
        float firstHalf = FestiveLauncherCatalog.CelebrationFirstSpreadHalfRad;
        float secondHalf = FestiveLauncherCatalog.CelebrationSecondSpreadHalfRad;
        float a = (float)GD.RandRange(-firstHalf, firstHalf);
        float b = (float)GD.RandRange(-secondHalf, secondHalf);
        float angle = a + b;
        float azimuth = (float)GD.RandRange(0.0, Mathf.Tau);
        Vector3 perp = right * Mathf.Cos(azimuth) + up * Mathf.Sin(azimuth);
        Vector3 dir = (forward * Mathf.Cos(angle) + perp * Mathf.Sin(angle)).Normalized();
        Vector3 velocity = dir * speedWorld;

        SpawnCelebrationRocket(projectileId, volleyDamage, knockback, velocity, critChance,
            SelectedItemPrefixArmorPenetration, mode, 0f, origin);
        if (mode == 4)
        {
            SpawnCelebrationRocket(projectileId, volleyDamage, knockback, velocity, critChance,
                SelectedItemPrefixArmorPenetration, mode, 1f, origin);
        }
        else if (mode == 5)
        {
            float fan = FestiveLauncherCatalog.CelebrationModeFiveFanAngleRad;
            SpawnCelebrationRocket(projectileId, volleyDamage, knockback,
                velocity.Rotated(up, fan), critChance, SelectedItemPrefixArmorPenetration, mode, 0f, origin);
            SpawnCelebrationRocket(projectileId, volleyDamage, knockback,
                velocity.Rotated(up, -fan), critChance, SelectedItemPrefixArmorPenetration, mode, 0f, origin);
        }
        CelebrationVolleysFired++;
        FestiveLauncherVolleysFired++;
        return true;
    }

    private void SpawnCelebrationRocket(int projectileId, int damage, float knockback,
        Vector3 velocity, int critChance, int armorPenetration, int mode, float extraPhase,
        Vector3 origin)
    {
        var rocket = FestiveLauncherProjectile.Create(projectileId, this, "Celeb2",
            damage, knockback, velocity, critChance, armorPenetration, mode, extraPhase);
        _main!.AddChild(rocket);
        rocket.GlobalPosition = origin;
        CelebrationRocketsSpawned++;
        FestiveLauncherProjectilesSpawned++;
    }

    private bool HasFestiveLauncherAmmo()
    {
        foreach (var stack in Inventory.Ammo)
        {
            if (!stack.IsEmpty && FestiveLauncherCatalog.TryGetAmmo(stack.ItemId, out _))
                return true;
        }
        foreach (var stack in Inventory.Main)
        {
            if (!stack.IsEmpty && FestiveLauncherCatalog.TryGetAmmo(stack.ItemId, out _))
                return true;
        }
        return false;
    }

    private bool TryConsumeFestiveLauncherAmmo(float weaponSaveChance,
        out FestiveLauncherAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        FestiveLauncherAmmoInfo? found = null;
        foreach (var candidate in Inventory.Ammo)
        {
            if (candidate.IsEmpty) continue;
            if (FestiveLauncherCatalog.TryGetAmmo(candidate.ItemId, out var info))
            {
                stack = candidate;
                found = info;
                break;
            }
        }
        if (stack == null)
        {
            foreach (var candidate in Inventory.Main)
            {
                if (candidate.IsEmpty) continue;
                if (FestiveLauncherCatalog.TryGetAmmo(candidate.ItemId, out var info))
                {
                    stack = candidate;
                    found = info;
                    break;
                }
            }
        }
        if (stack == null || found == null) return false;
        ammo = found;
        float equipmentSave = Equipment.GetAmmoSaveChanceForAmmo("rocket");
        float saveChance = 1f - (1f - Mathf.Clamp(equipmentSave, 0f, 1f)) *
            (1f - Mathf.Clamp(weaponSaveChance, 0f, 1f));
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        if (!saved)
        {
            stack.Amount--;
            if (stack.Amount <= 0)
                stack.Clear();
        }
        return true;
    }
}
