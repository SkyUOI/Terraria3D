using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 legacy Bullet-ammo weapons that previously consumed only
/// MusketBall through Player.TryConsumeAmmo: SDMG (1553), Chain Gun (1929) and
/// Pew-matic Horn (5117). They now resolve any bullet from ammo slots then main
/// inventory (Endless Musket Pouch never consumed), apply ammo damage/knockback/
/// shootSpeed, prefix modifiers, weapon ammo-save chances and vanilla spread.
/// Xenopopper (2797) is handled in Player.MartianItems.cs + XenopopperBubble.cs.
/// </summary>
public partial class Player
{
    public int LegacyBulletGunShots { get; private set; }

    private static bool IsLegacyBulletGun(string? itemId) =>
        itemId is "SDMG" or "ChainGun" or "PewMaticHorn";

    internal bool TryUseVanillaLegacyBulletGun(string itemId)
    {
        if (!IsLegacyBulletGun(itemId)) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var type = selected.Type;

        int baseDamage;
        float weaponKnockback;
        int useTimeTicks;
        float weaponShootSpeedPx;
        int weaponCritBonus;
        float ammoSaveChance;
        switch (itemId)
        {
            case "SDMG":
                baseDamage = 85; weaponKnockback = 2.5f; useTimeTicks = 5;
                weaponShootSpeedPx = 12f; weaponCritBonus = 10; ammoSaveChance = 2f / 3f;
                break;
            case "ChainGun":
                baseDamage = 38; weaponKnockback = 1.75f; useTimeTicks = 4;
                weaponShootSpeedPx = 14f; weaponCritBonus = 0; ammoSaveChance = 2f / 3f;
                break;
            default: // PewMaticHorn
                baseDamage = 20; weaponKnockback = 1f; useTimeTicks = 15;
                weaponShootSpeedPx = 14f; weaponCritBonus = 0; ammoSaveChance = 0f;
                break;
        }

        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        float useSeconds = useTimeTicks / 60f * useSpeedMult;
        _useCooldown = useSeconds;
        _swingDuration = useSeconds;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        if (!TryConsumeSpecialRangedAmmo("bullet", ammoSaveChance, out var ammo))
            return true;

        int ammoProjectileId = ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : SpecialAmmoCatalog.BulletProjectileId;
        int combinedDamage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(
            ammoProjectileId, baseDamage + ammo.Damage);
        int damage = ComputeRangedDamage(combinedDamage);
        float knockback = (weaponKnockback + ammo.Knockback) * (prefix?.KnockbackMult ?? 1f);
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float speedPxPerTick = (weaponShootSpeedPx + ammo.ShootSpeedPxPerTick) * shootSpeedMult;
        int critChance = RangedCritChance +
            Math.Max(type.CritBonus, weaponCritBonus) + SelectedItemPrefixCritBonus;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;

        if (itemId == "PewMaticHorn")
        {
            // Item 5117: PickAmmo stats apply but projToShoot is forced to 968;
            // block 39460 adds ±15*0.075 px/tick spread per axis.
            float speedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
                speedPxPerTick, 1);
            Vector3 velocity = SpreadVelocityPlanar(forward * speedWorld, right, up,
                15, 0.075f, SpecialRangedWeaponCatalog.SpreadWorldPerPxTick(1));
            var hornShot = new GunProjectile
            {
                Name = "PewMaticHornShot",
                Velocity = velocity,
                Damage = damage,
                CritChance = critChance,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                OwnerPlayer = this,
                Kind = DamageType.Ranged,
                Knockback = knockback,
                BoltColor = new Color(0.95f, 0.86f, 0.55f),
                ExplosionRadius = 0f,
                SpriteName = "Projectile_968",
                SpriteFrames = 24,
                SpritePixelWorldSize = 0.03125f,
                SpriteFps = 30f,
                LifeSeconds = 1.6f,
            };
            _main.AddChild(hornShot);
            hornShot.GlobalPosition = origin;
            LegacyBulletGunShots++;
            PlayItemUseOrBow(selected);
            return true;
        }

        var spec = SpecialAmmoCatalog.GetProjectileSpec(ammoProjectileId);
        float spreadScale = SpecialRangedWeaponCatalog.SpreadWorldPerPxTick(spec.MaxUpdates);
        float shotSpeedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
            speedPxPerTick, spec.MaxUpdates);
        Vector3 baseVelocity = forward * shotSpeedWorld;
        Vector3 shotVelocity;
        if (itemId == "SDMG")
        {
            // ItemCheck_Shoot block 39640: ±40*0.005 px/tick per axis.
            shotVelocity = SpreadVelocityPlanar(baseVelocity, right, up,
                40, 0.005f, spreadScale);
        }
        else
        {
            // Chain Gun: pre-spread block 39145 ±50*0.03 and post block 39633 ±40*0.03.
            shotVelocity = SpreadVelocityPlanar(baseVelocity, right, up,
                50, 0.03f, spreadScale);
            shotVelocity = SpreadVelocityPlanar(shotVelocity, right, up,
                40, 0.03f, spreadScale);
        }

        SpawnSpecialAmmoProjectileWithStats(ammoProjectileId, itemId, damage, critChance,
            knockback, shotVelocity, origin, SelectedItemPrefixArmorPenetration);
        LegacyBulletGunShots++;
        PlayItemUseOrBow(selected);
        return true;
    }
}
