using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Pumpkin Moon / Frost Moon weapon behaviors (vanilla item 1782-1947):
/// CandyCornRifle, JackOLanternLauncher, StakeLauncher, ChainGun, SnowmanCannon, ElfMelter,
/// BatScepter, Razorpine, BlizzardStaff, TheHorsemansBlade, ChristmasTreeSword, NorthPole,
/// RavenStaff (minion) and ScytheWhip (Dark Harvest tag/buff).
/// </summary>
public partial class Player
{
    private sealed record MoonGunSpec(
        string AmmoKind, string Sprite, int Frames, float Pixel, float Fps, float Speed, float Knockback,
        float LifeSeconds, int Pierce, float Gravity, float ExplosionRadius, float HomingRange,
        float HomingSpeed, float HomingTurn, int CritBonus, Color Color, Color ExplosionColor);

    private static readonly System.Collections.Generic.Dictionary<string, MoonGunSpec> MoonGunSpecs = new()
    {
        // Item 1782 CandyCornRifle: shoot 311, useAmmo CandyCorn, useTime 9, crit +6, shootSpeed 10.
        ["CandyCornRifle"] = new("candyCorn", "Projectile_311", 1, 0.045f, 8f, 18.75f, 2f,
            3.0f, 3, 0f, 0f, 0f, 0f, 0f, 6, new Color(1f, 0.72f, 0.25f), new Color(1f, 0.65f, 0.2f)),
        // Item 1784 JackOLanternLauncher: shoot 312, useAmmo JackOLantern, useTime 25, crit +6, shootSpeed 7.
        ["JackOLanternLauncher"] = new("jackOLantern", "Projectile_312", 1, 0.04f, 8f, 13.125f, 5f,
            4.0f, 1, 0f, 2.4f, 0f, 0f, 0f, 6, new Color(1f, 0.55f, 0.18f), new Color(1f, 0.52f, 0.14f)),
        // Item 1835 StakeLauncher: shoot 323 (penetrate 10), useAmmo Stake, useTime 12, crit +10, shootSpeed 9.
        ["StakeLauncher"] = new("stake", "Projectile_323", 1, 0.035f, 8f, 16.875f, 6.5f,
            3.0f, 10, 0f, 0f, 0f, 0f, 0f, 10, new Color(0.82f, 0.74f, 0.55f), new Color(0.82f, 0.74f, 0.55f)),
        // Item 1929 ChainGun: shoot bullet, useAmmo Bullet, useTime 4, shootSpeed 14.
        ["ChainGun"] = new("bullet", "", 1, 0.03f, 12f, 26.25f, 1.75f,
            2.0f, 1, 0f, 0f, 0f, 0f, 0f, 0, new Color(1f, 0.86f, 0.35f), new Color(1f, 0.8f, 0.3f)),
        // Item 1946 SnowmanCannon: shoot 338 (homing rocket), useAmmo Rocket, useTime 15, shootSpeed 15.
        ["SnowmanCannon"] = new("rocket", "Projectile_338", 1, 0.045f, 12f, 28.125f, 4f,
            4.0f, 1, 0f, 2.6f, 14f, 17f, 0.085f, 0, new Color(0.58f, 0.88f, 1f), new Color(0.68f, 0.92f, 1f)),
    };

    private bool IsMoonEventGun(string? itemId) =>
        itemId != null && (itemId == "ElfMelter" || MoonGunSpecs.ContainsKey(itemId));

    private bool TryFireMoonEventGun(string itemId, int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (itemId == "ElfMelter")
            return TryFireElfMelter(baseDamage);
        if (!MoonGunSpecs.TryGetValue(itemId, out var spec)) return false;
        if (!TryConsumeAmmo(spec.AmmoKind, 0f, out int ammoDamage)) return false;

        bool stakeAmmo = spec.AmmoKind == "stake";
        if (stakeAmmo && Equipment.HasSharpBarb)
            ammoDamage += 1;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        float quiverSpeed = 1f;
        if (stakeAmmo && Equipment.HasMagicQuiver)
            quiverSpeed *= 1.1f;
        if (stakeAmmo && Buffs.HasBuff("Archery"))
        {
            float pxPerTick = spec.Speed /
                (SpecialRangedWeaponCatalog.WorldUnitsPerPixel * SpecialRangedWeaponCatalog.TicksPerSecond);
            if (pxPerTick * quiverSpeed < 20f)
                quiverSpeed *= 1.2f;
        }
        int shotDamage = stakeAmmo
            ? ComputeArrowDamageFromParts(baseDamage, ammoDamage)
            : ComputeRangedDamage(baseDamage + ammoDamage);
        float shotKnockback = ApplySelectedPrefixKnockback(spec.Knockback);
        if (stakeAmmo && Equipment.HasMagicQuiver)
            shotKnockback *= 1.1f;
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.9f;
        var projectile = new GunProjectile
        {
            Name = itemId + "Shot",
            Velocity = forward * spec.Speed * quiverSpeed,
            Damage = shotDamage,
            CritChance = RangedCritChance + spec.CritBonus + SelectedItemPrefixCritBonus,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            Knockback = shotKnockback,
            BoltColor = spec.Color,
            ExplosionColor = spec.ExplosionColor,
            ExplosionRadius = spec.ExplosionRadius,
            LifeSeconds = spec.LifeSeconds,
            Gravity = spec.Gravity,
            PierceRemaining = spec.Pierce,
            SpriteName = spec.Sprite,
            SpriteFrames = spec.Frames,
            SpritePixelWorldSize = spec.Pixel,
            SpriteFps = spec.Fps,
            HomingRange = spec.HomingRange,
            HomingSpeed = spec.HomingSpeed,
            HomingTurn = spec.HomingTurn,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        return true;
    }

    private bool TryFireElfMelter(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!TryConsumeAmmo("gel", 0f, out _)) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 2.1f;
        var flame = new ElfMelterFlame
        {
            Name = "ElfMelterFlame",
            OwnerPlayer = this,
            Velocity = forward * 11f,
            Damage = ComputeRangedDamage(baseDamage),
            CritChance = RangedCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(0.425f),
            LifeSeconds = 1.2f,
            PierceRemaining = 4,
            ArmorPenetration = 15,
        };
        _main.AddChild(flame);
        flame.GlobalPosition = spawnPos;
        return true;
    }

    private bool TryCastMoonEventMagic(string itemId, int baseDamage)
    {
        int baseCost = itemId switch
        {
            "BatScepter" => 6,
            "Razorpine" => 5,
            "BlizzardStaff" => 9,
            _ => 0,
        };
        if (baseCost <= 0) return false;
        int manaCost = ApplySelectedItemManaCost(baseCost);
        if (_camera3D == null || _main == null) return false;
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (itemId == "BatScepter")
        {
            // Vanilla item 1801: mana 6, shoot 316 (4-frame homing Bat), useTime 12, shootSpeed 10.
            Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.85f;
            var bat = new MagicProjectile
            {
                Name = "BatScepterBat",
                Position = spawnPos,
                Velocity = forward * 18.75f,
                Damage = ComputeMagicDamage(baseDamage),
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(3f),
                PierceRemaining = 1,
                BoltColor = new Color(0.72f, 0.5f, 1f),
                Kind = DamageType.Magic,
                OwnerPlayer = this,
                SpriteName = "Projectile_316",
                SpriteFrames = 4,
                SpritePixelWorldSize = 0.045f,
                SpriteFps = 10f,
                LifeSeconds = 4.0f,
                HomingRange = 14f,
                HomingSpeed = 22f,
                HomingTurn = 0.12f,
                CollisionRadius = 0.45f,
            };
            _main.AddChild(bat);
            bat.GlobalPosition = spawnPos;
            return true;
        }
        if (itemId == "Razorpine")
        {
            // Vanilla item 1930: mana 5, shoot 336 PineNeedleFriendly, useTime 8, shootSpeed 12.
            Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.85f;
            var needle = new MagicProjectile
            {
                Name = "RazorpineNeedle",
                Position = spawnPos,
                Velocity = forward * 22.5f,
                Damage = ComputeMagicDamage(baseDamage),
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(3.25f),
                PierceRemaining = 1,
                BoltColor = new Color(0.4f, 0.95f, 0.65f),
                Kind = DamageType.Magic,
                OwnerPlayer = this,
                SpriteName = "Projectile_336",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.045f,
                SpriteFps = 8f,
                LifeSeconds = 2.0f,
                CollisionRadius = 0.35f,
            };
            _main.AddChild(needle);
            needle.GlobalPosition = spawnPos;
            return true;
        }
        // Blizzard Staff (item 1931): mana 9, four Projectile_337 icicles fall from the sky onto
        // the aimed surface (5-frame Blizzard sheet), each dealing 58 base magic damage.
        var hit = RaycastTerrain(30f);
        Vector3 target = hit != null
            ? _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f + Vector3.Up * 0.25f)
            : _camera3D.GlobalPosition + forward * 12f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 spread = new((GD.Randf() - 0.5f) * 2.6f, 0f, (GD.Randf() - 0.5f) * 2.6f);
            Vector3 targetPos = target + spread;
            Vector3 start = targetPos + Vector3.Up * (9f + i * 0.9f);
            var icicle = new MagicProjectile
            {
                Name = "BlizzardStaffIcicle",
                Velocity = Vector3.Down * 18.75f,
                Damage = ComputeMagicDamage(baseDamage),
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(4.5f),
                PierceRemaining = 1,
                BoltColor = new Color(0.55f, 0.88f, 1f),
                Kind = DamageType.Magic,
                OwnerPlayer = this,
                SpriteName = "Projectile_337",
                SpriteFrames = 5,
                SpritePixelWorldSize = 0.032f,
                SpriteFps = 15f,
                LifeSeconds = 1.2f,
                CollisionRadius = 0.55f,
            };
            _main.AddChild(icicle);
            icicle.GlobalPosition = start;
        }
        return true;
    }

    private bool TryFireMoonEventMelee(string itemId, int baseDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 1.0f;
        if (itemId == "TheHorsemansBlade")
        {
            // Item 1826: noMelee broadsword that fires Projectile_997 every swing; each enemy hit
            // spawns a homing Projectile_321 flaming pumpkin head (vanilla HorsemansBlade_SpawnPumpkin).
            int dmg = ComputeMeleeDamage(baseDamage);
            int critChance = critBonus + MeleeCritChance;
            var blade = new MagicProjectile
            {
                Name = "HorsemansBladeProjectile",
                Velocity = forward * 16f,
                Damage = dmg,
                CritChance = critChance,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(7.5f),
                PierceRemaining = 3,
                Kind = DamageType.Melee,
                OwnerPlayer = this,
                SpriteName = "Projectile_997",
                SpriteFrames = 4,
                SpritePixelWorldSize = 0.012f,
                SpriteFps = 12f,
                LifeSeconds = 1.1f,
                CollisionRadius = 1.0f,
                BoltColor = new Color(1f, 0.55f, 0.18f),
                SpawnOnHitCount = 1,
                SpawnOnHitSprite = "Projectile_321",
                SpawnOnHitFrames = 3,
                SpawnOnHitPixel = 0.032f,
                SpawnOnHitFps = 12f,
                SpawnOnHitDamage = ComputeMeleeDamage(baseDamage),
                SpawnOnHitKind = DamageType.Melee,
                SpawnOnHitSpeed = 9f,
                SpawnOnHitLife = 4.0f,
                SpawnOnHitPierce = 1,
                SpawnOnHitHomingRange = 30f,
                SpawnOnHitHomingSpeed = 14f,
                SpawnOnHitHomingTurn = 0.1f,
                SpawnOnHitCollisionRadius = 0.75f,
                SpawnOnHitAroundOwner = true,
                SpawnOnHitOwnerRadius = 3.8f,
            };
            _main.AddChild(blade);
            blade.GlobalPosition = spawnPos;
            return true;
        }
        if (itemId == "ChristmasTreeSword")
        {
            // Item 1928: swings Projectile_907 OrnamentStar (penetrate 2) that every 10 ticks launches
            // alternating side Projectile_335 ornament shards for its first 50 ticks.
            int dmg = ComputeMeleeDamage(baseDamage);
            int critChance = critBonus + MeleeCritChance;
            var star = new MagicProjectile
            {
                Name = "ChristmasTreeOrnamentStar",
                Velocity = forward * 9.375f,
                Damage = dmg,
                CritChance = critChance,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(7f),
                PierceRemaining = 2,
                Kind = DamageType.Melee,
                OwnerPlayer = this,
                SpriteName = "Projectile_907",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.045f,
                SpriteFps = 12f,
                LifeSeconds = 100f / 60f,
                CollisionRadius = 0.6f,
                BoltColor = new Color(1f, 0.82f, 0.32f),
                PeriodicChildSprite = "Projectile_335",
                PeriodicChildFrames = 4,
                PeriodicChildPixel = 0.032f,
                PeriodicChildInterval = 10f / 60f,
                PeriodicChildDamage = ComputeMeleeDamage(baseDamage),
                PeriodicChildSpeed = 9f,
                PeriodicChildGravity = 0.5f,
                PeriodicChildLife = 2.2f,
                PeriodicChildMaxAge = 50f / 60f,
                PeriodicChildSideAngle = Mathf.Pi / 2f,
            };
            _main.AddChild(star);
            star.GlobalPosition = spawnPos;
            return true;
        }
        if (itemId == "NorthPole")
        {
            // Item 1947: spear projectile 342 (3 pierce); striking an enemy spawns the frost burst
            // Projectile_343/344 snowflakes (3 spawned here at 0.8 * 0.7 = 56% spear damage).
            int dmg = ComputeMeleeDamage(baseDamage);
            int critChance = critBonus + MeleeCritChance;
            var spear = new MagicProjectile
            {
                Name = "NorthPoleSpear",
                Velocity = forward * 8.9f,
                Damage = dmg,
                CritChance = critChance,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(6.7f),
                PierceRemaining = 3,
                Kind = DamageType.Melee,
                OwnerPlayer = this,
                SpriteName = "Projectile_342",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.02f,
                SpriteFps = 10f,
                LifeSeconds = 0.55f,
                CollisionRadius = 0.75f,
                BoltColor = new Color(0.65f, 0.92f, 1f),
                SpawnOnHitCount = 3,
                SpawnOnHitSprite = "Projectile_344",
                SpawnOnHitFrames = 3,
                SpawnOnHitPixel = 0.032f,
                SpawnOnHitFps = 12f,
                SpawnOnHitDamage = ComputeMeleeDamage(
                    Mathf.Max(1, Mathf.RoundToInt(baseDamage * 0.56f))),
                SpawnOnHitKind = DamageType.Melee,
                SpawnOnHitSpeed = 6f,
                SpawnOnHitGravity = 0.5f,
                SpawnOnHitLife = 2.2f,
                SpawnOnHitPierce = 3,
                SpawnOnHitCollisionRadius = 0.55f,
            };
            _main.AddChild(spear);
            spear.GlobalPosition = spawnPos;
            return true;
        }
        return false;
    }
}
