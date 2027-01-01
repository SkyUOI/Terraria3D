using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 special gun batch: Star Cannon (197), Super Star Cannon (4060),
/// Piranha Gun (1156), Dart Pistol (3007), Dart Rifle (3008), Nail Gun (3107)
/// and Stynger (1258) with their projectiles, ammo, effects and explosions.
/// </summary>
public partial class Player
{
    public int SpecialGunVolleysFired { get; private set; }
    public int SpecialGunProjectilesSpawned { get; private set; }
    public int PiranhaProjectilesSpawned { get; private set; }

    private const ulong PiranhaChannelPulseMs = 900UL;
    private ulong _piranhaPulseMsec;

    public bool PiranhaChannelActive =>
        Time.GetTicksMsec() - _piranhaPulseMsec <= PiranhaChannelPulseMs;

    internal bool TryUseVanillaSpecialGunWeapon(string itemId)
    {
        if (!SpecialGunCatalog.TryGet(itemId, out var def)) return false;
        if (def.Pattern == SpecialGunFirePattern.ClockworkBurst)
            return TryUseVanillaClockworkAssaultRifle(def);
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        float prefixKnockback = prefix?.KnockbackMult ?? 1f;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        int critChance = RangedCritChance +
            Math.Max(selected?.Type?.CritBonus ?? 0, def.CritBonus) +
            SelectedItemPrefixCritBonus;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;

        if (def.Channel)
        {
            _piranhaPulseMsec = Time.GetTicksMsec();
            int active = 0;
            foreach (Node node in GetTree().GetNodesInGroup("piranha_projectile"))
            {
                if (node is PiranhaProjectile piranha && piranha.OwnerPlayer == this && !piranha.Finished)
                    active++;
            }
            int needed = Math.Max(0, SpecialGunCatalog.PiranhaMaxActive - active);
            int damage = ComputeRangedDamage(itemBaseDamage);
            float piranhaKnockback = def.Knockback * prefixKnockback;
            float piranhaSpeedWorld = SpecialGunCatalog.PxPerTickToWorldPerSec(
                def.ShootSpeedPxPerTick * shootSpeedMult, 1);
            float piranhaSpreadScale = SpecialGunCatalog.WorldUnitsPerPixel *
                SpecialGunCatalog.TicksPerSecond;
            for (int i = 0; i < needed; i++)
            {
                Vector3 velocity = SpreadVelocityPlanar(forward * piranhaSpeedWorld, right, up,
                    def.SpreadRange, def.SpreadFactor, piranhaSpreadScale);
                var piranha = new PiranhaProjectile
                {
                    Name = "PiranhaProjectile",
                    OwnerPlayer = this,
                    SourceItemId = def.ItemId,
                    Damage = damage,
                    CritChance = critChance,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = piranhaKnockback,
                    Velocity = velocity,
                };
                _main.AddChild(piranha);
                piranha.GlobalPosition = origin;
                PiranhaProjectilesSpawned++;
                SpecialGunProjectilesSpawned++;
            }
            SpecialGunVolleysFired++;
            if (selected != null)
                PlayItemUseOrBow(selected);
            return true;
        }

        SpecialGunAmmoInfo? ammo = null;
        if (!string.IsNullOrEmpty(def.AmmoKind))
        {
            if (!TryConsumeSpecialGunAmmo(def.AmmoKind, def.WeaponAmmoSaveChance, out var consumedAmmo))
                return true;
            ammo = consumedAmmo;
        }
        int projectileId = def.ProjectileId != 0 ? def.ProjectileId : (ammo?.ProjectileId ?? 0);
        if (def.AmmoKind == "bullet" && ammo != null && ammo.ProjectileId > 0)
            projectileId = ammo.ProjectileId;
        if (projectileId <= 0) return true;
        int rawTotalDamage = itemBaseDamage + (ammo?.Damage ?? 0);
        rawTotalDamage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(projectileId, rawTotalDamage);
        int volleyDamage = rawTotalDamage <= 0 ? 0 : ComputeRangedDamage(rawTotalDamage);
        float knockback = def.Knockback * prefixKnockback + (ammo?.Knockback ?? 0f);
        float baseSpeedPx = (def.ShootSpeedPxPerTick +
            (ammo?.ShootSpeedPxPerTick ?? 0f)) * shootSpeedMult;
        int maxUpdates = SpecialAmmoCatalog.TryGetProjectileSpec(projectileId,
            out var ammoProjectileSpec)
            ? ammoProjectileSpec.MaxUpdates
            : SpecialGunCatalog.GetProjectileSpec(projectileId).MaxUpdates;
        float speedWorld = SpecialGunCatalog.PxPerTickToWorldPerSec(baseSpeedPx, maxUpdates);
        float spreadScale = SpecialGunCatalog.WorldUnitsPerPixel * SpecialGunCatalog.TicksPerSecond *
            maxUpdates;
        if (def.SpawnOffsetXRangePx > 0f || def.SpawnOffsetYMaxPx > 0f)
        {
            float offsetX = GD.RandRange(SpecialGunCatalog.StyngerSpawnOffsetXRandMin,
                SpecialGunCatalog.StyngerSpawnOffsetXRandMax) * SpecialGunCatalog.StyngerSpawnOffsetXFactor;
            float offsetY = GD.RandRange(SpecialGunCatalog.StyngerSpawnOffsetYRandMin,
                SpecialGunCatalog.StyngerSpawnOffsetYRandMax) * SpecialGunCatalog.StyngerSpawnOffsetYFactor;
            origin += right * (offsetX * SpecialGunCatalog.WorldUnitsPerPixel) -
                up * (offsetY * SpecialGunCatalog.WorldUnitsPerPixel);
        }
        int shotCount = 1;
        if (def.Pattern == SpecialGunFirePattern.MultiPellets)
            shotCount = GD.RandRange(def.MinProjectiles, def.MaxProjectiles);
        else if (def.Pattern == SpecialGunFirePattern.Fireworks)
            shotCount = Math.Max(1, def.MinProjectiles);
        for (int i = 0; i < shotCount; i++)
        {
            Vector3 shotVelocity = ComputeSpecialGunShotVelocity(def, forward, right, up,
                speedWorld, spreadScale);
            int shotProjectileId = def.Pattern == SpecialGunFirePattern.Fireworks
                ? SpecialGunCatalog.FireworksFirstProjectileId +
                    GD.RandRange(0, SpecialGunCatalog.FireworksLastProjectileId -
                        SpecialGunCatalog.FireworksFirstProjectileId)
                : projectileId;
            if (SpecialAmmoCatalog.IsBulletProjectile(shotProjectileId))
            {
                SpawnSpecialAmmoProjectile(shotProjectileId, def.ItemId, volleyDamage,
                    critChance, knockback, shotVelocity, origin);
            }
            else
            {
                var projectile = SpecialGunProjectile.Create(shotProjectileId, this, def.ItemId,
                    volleyDamage, knockback, shotVelocity, critChance,
                    SelectedItemPrefixArmorPenetration);
                _main.AddChild(projectile);
                projectile.GlobalPosition = origin;
            }
            SpecialGunProjectilesSpawned++;
        }
        SpecialGunVolleysFired++;
        if (selected != null)
            PlayItemUseOrBow(selected);
        return true;
    }

    private static Vector3 ComputeSpecialGunShotVelocity(SpecialGunWeaponDefinition def,
        Vector3 forward, Vector3 right, Vector3 up, float speedWorld, float spreadScale)
    {
        Vector3 baseVelocity = forward * speedWorld;
        if (def.Pattern != SpecialGunFirePattern.Gatligator)
        {
            return SpreadVelocityPlanar(baseVelocity, right, up,
                def.SpreadRange, def.SpreadFactor, spreadScale);
        }
        // Player.cs line 39145 pre-spread ±50*0.03 px/tick normalized then multiplied by
        // speed, plus line 39448 post-spread ±40*0.05 and 1/3 chance per-axis ±40% jitter.
        float dx = GD.RandRange(-SpecialGunCatalog.GatligatorPreSpreadRange,
                SpecialGunCatalog.GatligatorPreSpreadRange) * SpecialGunCatalog.GatligatorPreSpreadFactor +
            GD.RandRange(-SpecialGunCatalog.GatligatorPostSpreadRange,
                SpecialGunCatalog.GatligatorPostSpreadRange) * SpecialGunCatalog.GatligatorPostSpreadFactor;
        float dy = GD.RandRange(-SpecialGunCatalog.GatligatorPreSpreadRange,
                SpecialGunCatalog.GatligatorPreSpreadRange) * SpecialGunCatalog.GatligatorPreSpreadFactor +
            GD.RandRange(-SpecialGunCatalog.GatligatorPostSpreadRange,
                SpecialGunCatalog.GatligatorPostSpreadRange) * SpecialGunCatalog.GatligatorPostSpreadFactor;
        Vector3 velocity = baseVelocity + right * (dx * spreadScale) + up * (dy * spreadScale);
        if (GD.RandRange(0, 2) == 0)
        {
            float forwardFactor = 1f + GD.RandRange(-SpecialGunCatalog.GatligatorSpeedJitterRange,
                SpecialGunCatalog.GatligatorSpeedJitterRange) * SpecialGunCatalog.GatligatorSpeedJitterFactor;
            float lateralFactor = 1f + GD.RandRange(-SpecialGunCatalog.GatligatorSpeedJitterRange,
                SpecialGunCatalog.GatligatorSpeedJitterRange) * SpecialGunCatalog.GatligatorSpeedJitterFactor;
            velocity = forward * (speedWorld * forwardFactor) +
                right * (velocity.Dot(right) * lateralFactor) +
                up * (velocity.Dot(up) * lateralFactor);
        }
        return velocity;
    }

    private bool TryConsumeSpecialGunAmmo(string ammoKind, float weaponSaveChance,
        out SpecialGunAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        SpecialGunAmmoInfo? found = null;
        for (int i = 0; i < Inventory.Ammo.Length && stack == null; i++)
        {
            var candidate = Inventory.Ammo[i];
            if (candidate.IsEmpty) continue;
            if (SpecialGunCatalog.TryGetAmmo(candidate.ItemId, out var info) && info.Kind == ammoKind)
            {
                stack = candidate;
                found = info;
            }
        }
        for (int i = 0; i < Inventory.Main.Length && stack == null; i++)
        {
            var candidate = Inventory.Main[i];
            if (candidate.IsEmpty) continue;
            if (SpecialGunCatalog.TryGetAmmo(candidate.ItemId, out var info) && info.Kind == ammoKind)
            {
                stack = candidate;
                found = info;
            }
        }
        if (stack == null || found == null) return false;
        ammo = found;
        float equipmentSave = Equipment.GetAmmoSaveChanceForAmmo(ammoKind);
        float saveChance = 1f - (1f - Mathf.Clamp(equipmentSave, 0f, 1f)) *
            (1f - Mathf.Clamp(weaponSaveChance, 0f, 1f));
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        if (!saved && found.Consumable)
        {
            stack.Amount--;
            if (stack.Amount <= 0)
                stack.Clear();
        }
        return true;
    }
}
