using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 special ranged weapon effects (Item.cs + Player.ItemCheck_Shoot):
/// Shotgun/Tactical Shotgun/Quad-Barrel Shotgun/Onyx Blaster pellet patterns,
/// Minishark/Megashark rapid-fire ammo saves, Sniper Rifle/Uzi high-velocity
/// Projectile 242 bullets, and Pulse Bow Projectile 357 bouncing bolts.
/// </summary>
public partial class Player
{
    public int SpecialRangedVolleysFired { get; private set; }
    public int SpecialRangedProjectilesSpawned { get; private set; }
    public int SpecialRangedBlackBoltsSpawned { get; private set; }

    public float GetSpecialRangedAmmoSaveChanceForTest(string itemId) =>
        SpecialRangedWeaponCatalog.TryGet(itemId, out var def) ? def.WeaponAmmoSaveChance : 0f;

    public int GetSpecialRangedAmmoSlotAmountForTest(int slot) =>
        slot >= 0 && slot < Inventory.Ammo.Length && !Inventory.Ammo[slot].IsEmpty
            ? Inventory.Ammo[slot].Amount
            : 0;

    internal bool TryUseVanillaSpecialRangedWeapon(string itemId)
    {
        if (!SpecialRangedWeaponCatalog.TryGet(itemId, out var def)) return false;
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        if (!TryConsumeSpecialRangedAmmo(def.AmmoKind, def.WeaponAmmoSaveChance, out var ammo))
            return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        int primaryProjectileId = ResolveSpecialRangedProjectileId(def, ammo);
        bool arrowAmmo = def.AmmoKind == "arrow";
        int ammoDamage = ammo.Damage;
        if (arrowAmmo)
        {
            if (Equipment.HasSharpBarb)
                ammoDamage += 1;
            // Vanilla hasMoltenQuiver converts Projectile 1 to a FlamingArrow (+2 ammo
            // damage) during PickAmmo even when ItemCheck_Shoot later forces PulseBolt 357.
            if (Equipment.HasMoltenQuiver &&
                ammo.ProjectileId == SpecialArrowCatalog.WoodenArrowProjectileId)
                ammoDamage += 2;
        }
        int volleyDamage;
        if (arrowAmmo)
        {
            volleyDamage = ComputeArrowDamageFromParts(itemBaseDamage, ammoDamage);
        }
        else
        {
            int combinedDamage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(
                primaryProjectileId, itemBaseDamage + ammoDamage);
            volleyDamage = ComputeRangedDamage(combinedDamage);
        }
        bool magicQuiver = arrowAmmo && Equipment.HasMagicQuiver;
        float knockback = def.Knockback * (prefix?.KnockbackMult ?? 1f) *
            (magicQuiver ? 1.1f : 1f) + ammo.Knockback;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float baseSpeedPx = (def.ShootSpeedPxPerTick + ammo.ShootSpeedPxPerTick) * shootSpeedMult;
        if (magicQuiver)
            baseSpeedPx *= 1.1f;
        if (arrowAmmo && Buffs.HasBuff("Archery") && baseSpeedPx < 20f)
        {
            baseSpeedPx *= ArrowSpeedMultiplier;
            if (baseSpeedPx > 20f) baseSpeedPx = 20f;
        }

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        int critChance = RangedCritChance +
            Math.Max(selected?.Type?.CritBonus ?? 0, def.CritBonus) +
            SelectedItemPrefixCritBonus;

        int primaryMaxUpdates = SpecialAmmoCatalog.TryGetProjectileSpec(primaryProjectileId,
            out var ammoProjectileSpec)
            ? ammoProjectileSpec.MaxUpdates
            : SpecialRangedWeaponCatalog.GetProjectileSpec(def.ProjectileId).MaxUpdates;
        if (magicQuiver && arrowAmmo && primaryMaxUpdates < 2)
            primaryMaxUpdates = 2;
        float primarySpreadScale = SpecialRangedWeaponCatalog.SpreadWorldPerPxTick(primaryMaxUpdates);
        float primarySpeedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
            baseSpeedPx, primaryMaxUpdates);
        Vector3 baseVelocity = forward * primarySpeedWorld;

        switch (def.Pattern)
        {
            case SpecialRangedFirePattern.Shotgun:
                {
                    int shotCount = def.MinProjectiles == def.MaxProjectiles
                        ? def.MinProjectiles
                        : GD.RandRange(def.MinProjectiles, def.MaxProjectiles);
                    for (int i = 0; i < shotCount; i++)
                    {
                        Vector3 velocity = SpreadVelocityPlanar(baseVelocity, right, up,
                            def.SpreadRange, def.SpreadFactor, primarySpreadScale);
                        SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                            critChance, knockback, velocity, origin);
                    }
                    break;
                }
            case SpecialRangedFirePattern.QuadBarrel:
                {
                    // Center shot is exact; 7 extra bullets get radial + per-axis spread.
                    SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                        critChance, knockback, baseVelocity, origin);
                    for (int i = 0; i < SpecialRangedWeaponCatalog.QuadRadialExtraProjectiles; i++)
                    {
                        float theta = SpecialRangedWeaponCatalog.QuadRadialAngle * GD.Randf();
                        Vector3 perpendicular = right.Rotated(forward, theta);
                        float radial = (GD.Randf() * 2f - 1f) * SpecialRangedWeaponCatalog.QuadRadialSpeedPx;
                        Vector3 velocity = baseVelocity + perpendicular * (radial * primarySpreadScale);
                        if (velocity.LengthSquared() < 0.0001f) velocity = baseVelocity;
                        velocity = velocity.Normalized() * primarySpeedWorld;
                        velocity = SpreadVelocityPlanar(velocity, right, up,
                            def.SpreadRange, def.SpreadFactor, primarySpreadScale);
                        SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                            critChance, knockback, velocity, origin);
                    }
                    break;
                }
            case SpecialRangedFirePattern.OnyxBlaster:
                {
                    const float onyxAngleStep = Mathf.Pi / 4f;
                    for (int i = 0; i < 2; i++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            float angle = onyxAngleStep * (GD.Randf() * 0.5f + 0.5f);
                            if (side == 1) angle = -angle;
                            Vector3 perpendicular = right.Rotated(forward, angle);
                            float radial = (GD.Randf() * 2f - 1f) * 2f;
                            Vector3 velocity = baseVelocity + perpendicular * (radial * primarySpreadScale);
                            SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                                critChance, knockback, velocity, origin);
                        }
                    }
                    if (def.SecondaryProjectileId > 0)
                    {
                        var boltSpec = SpecialRangedWeaponCatalog.GetProjectileSpec(def.SecondaryProjectileId);
                        float boltSpeedPx = baseSpeedPx * def.SecondarySpeedMultiplier;
                        float boltSpeedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
                            boltSpeedPx, boltSpec.MaxUpdates);
                        int boltDamage = (int)(volleyDamage * def.SecondaryDamageMultiplier);
                        SpawnSpecialRangedProjectile(def, def.SecondaryProjectileId, boltDamage,
                            critChance, knockback,
                            forward * boltSpeedWorld, origin);
                    }
                    break;
                }
            case SpecialRangedFirePattern.MinisharkSpread:
            case SpecialRangedFirePattern.UziSpread:
                {
                    for (int i = 0; i < def.MinProjectiles; i++)
                    {
                        Vector3 velocity = SpreadVelocityPlanar(baseVelocity, right, up,
                            def.SpreadRange, def.SpreadFactor, primarySpreadScale);
                        SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                            critChance, knockback, velocity, origin);
                    }
                    break;
                }
            default:
                {
                    int shotCount = Math.Max(1, def.MinProjectiles);
                    for (int i = 0; i < shotCount; i++)
                    {
                        SpawnSpecialRangedProjectile(def, primaryProjectileId, volleyDamage,
                            critChance, knockback, baseVelocity, origin);
                    }
                    break;
                }
        }
        SpecialRangedVolleysFired++;
        if (selected != null)
            PlayItemUseOrBow(selected);
        return true;
    }

    private static int ResolveSpecialRangedProjectileId(SpecialRangedWeaponDefinition def,
        SpecialRangedAmmoInfo ammo)
    {
        // Vanilla Player.ItemCheck_Shoot: projToShoot starts as ammo.shoot, then
        // Sniper Rifle 1254 / Uzi 1265 convert 14 -> 242 only when projToShoot == 14.
        // Pulse Bow 2223 unconditionally forces Projectile 357 after PickAmmo.
        if (def.AmmoKind == "bullet" && ammo.ProjectileId > 0)
        {
            int projectileId = ammo.ProjectileId;
            if (projectileId == SpecialAmmoCatalog.BulletProjectileId &&
                def.ProjectileId == SpecialAmmoCatalog.HighVelocityBulletProjectileId)
                projectileId = SpecialAmmoCatalog.HighVelocityBulletProjectileId;
            return projectileId;
        }
        return def.ProjectileId;
    }

    private void SpawnSpecialRangedProjectile(
        SpecialRangedWeaponDefinition def, int projectileId, int damage, int critChance,
        float knockback, Vector3 velocity, Vector3 origin)
    {
        if (SpecialAmmoCatalog.IsBulletProjectile(projectileId))
        {
            SpawnSpecialAmmoProjectile(projectileId, def.ItemId, damage, critChance, knockback,
                velocity, origin);
            SpecialRangedProjectilesSpawned++;
            return;
        }
        var spec = SpecialRangedWeaponCatalog.GetProjectileSpec(projectileId);
        var projectile = new SpecialRangedProjectile
        {
            Name = projectileId == 661 ? "OnyxBlackBolt" : def.ItemId + "SpecialShot",
            OwnerPlayer = this,
            SourceItemId = def.ItemId,
            ProjectileId = projectileId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Kind = DamageType.Ranged,
            Knockback = knockback,
            Velocity = velocity,
            BoltColor = spec.Color,
            LightColor = spec.Color,
            ExplosionColor = spec.ExplosionColor,
            SpriteName = spec.SpriteName,
            SpritePixelWorldSize = spec.PixelWorldSize,
            CollisionRadius = spec.CollisionRadius,
            LifeSeconds = spec.LifeSeconds,
            ExtraUpdates = spec.ExtraUpdates,
            PierceRemaining = spec.Pierce,
            ExplosionRadius = spec.ExplosionRadiusWorld,
            BounceOnTerrain = spec.BounceOnTerrain,
            HitDamageDecay = spec.HitDamageDecay,
            BounceDamageDecay = spec.BounceDamageDecay,
            ExplodeOnDeath = spec.ExplodeOnDeath,
        };
        _main!.AddChild(projectile);
        projectile.GlobalPosition = origin;
        SpecialRangedProjectilesSpawned++;
        if (projectileId == 661)
            SpecialRangedBlackBoltsSpawned++;
    }

    private bool TryConsumeSpecialRangedAmmo(string ammoKind, float weaponSaveChance,
        out SpecialRangedAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        SpecialRangedAmmoInfo? found = null;
        for (int i = 0; i < Inventory.Ammo.Length && stack == null; i++)
        {
            var candidate = Inventory.Ammo[i];
            if (candidate.IsEmpty) continue;
            if (SpecialRangedWeaponCatalog.TryGetAmmo(candidate.ItemId, out var info) &&
                info.Kind == ammoKind)
            {
                stack = candidate;
                found = info;
            }
        }
        for (int i = 0; i < Inventory.Main.Length && stack == null; i++)
        {
            var candidate = Inventory.Main[i];
            if (candidate.IsEmpty) continue;
            if (SpecialRangedWeaponCatalog.TryGetAmmo(candidate.ItemId, out var info) &&
                info.Kind == ammoKind)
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

    private static Vector3 SpreadVelocityPlanar(Vector3 velocity, Vector3 right, Vector3 up,
        int range, float factor, float spreadScale)
    {
        if (range <= 0 || factor <= 0f) return velocity;
        float dx = GD.RandRange(-range, range) * factor;
        float dy = GD.RandRange(-range, range) * factor;
        return velocity + right * (dx * spreadScale) + up * (dy * spreadScale);
    }
}
