using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 bee weapons and Hive Pack strongBees:
/// - BeeGun (1121): 1-3 bees +1/6 +1/6 (+1/3 strongBees), Projectile 181/566, mana 5,
///   12-tick use, homing 6/6.8 px/tick, pierce 3/4, life 10/11s, static immunity 10 ticks,
///   beeDamage +0..1/+1..3, beeKB.
/// - WaspGun (1155): 2-4 Projectile 189 wasps, mana 10, 18-tick use, speed 9 px/tick,
///   armor penetration 10 (+5 strongBees), damage +5 strongBees.
/// - BeeKeeper (1123): on-hit spawns 1-3 (+1/3 strongBees) homing bees for dmg/3,
///   beeType/beeDamage/beeKB(0), melee projectile flag.
/// - HiveBackpack (3333): strongBees flag enabling Projectile 566 and bonuses above
///   (retaliation bees already use this flag in Player.RetaliationAccessories).
/// </summary>
public partial class Player
{
    public const float BeeWorldUnitsPerPixel = 1f / 32f;
    public const float BeePxPerTickToWorld = BeeWorldUnitsPerPixel * 60f;
    public const float BeeHomingRangeWorld = 800f * BeeWorldUnitsPerPixel;

    public int BeeProjectileTypeOverrideForTest { get; set; }
    public int BeeCountOverrideForTest { get; set; } = -1;
    public int BeeGunShotsForTest { get; private set; }
    public int WaspGunShotsForTest { get; private set; }
    public int BeeKeeperBeeBurstsForTest { get; private set; }
    public int BeeProjectilesSpawnedForTest { get; private set; }
    public int BeesKneesBeeBurstsForTest { get; private set; }
    public int BeenadeThrowsForTest { get; private set; }
    public int BeenadeBeeBurstsForTest { get; private set; }
    public int LastBeenadeBeeCount { get; private set; }
    public int BeenadeBeeCountOverrideForTest { get; set; } = -1;

    public bool StrongBeesActive => Equipment.HasHiveBackpack;

    public void ResetBeeWeaponsForTest()
    {
        BeeProjectileTypeOverrideForTest = 0;
        BeeCountOverrideForTest = -1;
        BeeGunShotsForTest = 0;
        WaspGunShotsForTest = 0;
        BeeKeeperBeeBurstsForTest = 0;
        BeeProjectilesSpawnedForTest = 0;
        BeesKneesBeeBurstsForTest = 0;
        BeenadeThrowsForTest = 0;
        BeenadeBeeBurstsForTest = 0;
        LastBeenadeBeeCount = 0;
        BeenadeBeeCountOverrideForTest = -1;
    }

    private int RollBeeType(bool strongBees)
    {
        int forced = BeeProjectileTypeOverrideForTest;
        if (forced == 566) return strongBees ? 566 : 181;
        if (forced == 181) return 181;
        return strongBees && GD.RandRange(0, 1) == 0 ? 566 : 181;
    }

    private static int RollBeeDamage(int baseDamage, int beeType) =>
        beeType == 566 ? baseDamage + GD.RandRange(1, 3) : baseDamage + GD.RandRange(0, 1);

    private static float RollBeeKnockback(float baseKnockback, int beeType) =>
        beeType == 566 ? 0.5f + baseKnockback * 1.1f : baseKnockback;

    private int RollBeeGunCount(bool strongBees)
    {
        if (BeeCountOverrideForTest >= 0) return BeeCountOverrideForTest;
        int count = GD.RandRange(1, 3);
        if (GD.RandRange(0, 5) == 0) count++;
        if (GD.RandRange(0, 5) == 0) count++;
        if (strongBees && GD.RandRange(0, 2) == 0) count++;
        return count;
    }

    private int RollWaspGunCount() =>
        BeeCountOverrideForTest >= 0 ? BeeCountOverrideForTest : GD.RandRange(2, 4);

    private int RollBeeKeeperCount(bool strongBees)
    {
        if (BeeCountOverrideForTest >= 0) return BeeCountOverrideForTest;
        int count = GD.RandRange(1, 3);
        if (strongBees && GD.RandRange(0, 2) == 0) count++;
        return count;
    }

    private static Vector3 BeeSpreadDirection(Vector3 forward, Vector3 right, Vector3 up)
    {
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float yaw = (float)GD.RandRange(-0.07, 0.07);
        float pitch = (float)GD.RandRange(-0.07, 0.07);
        return forward.Rotated(up.LengthSquared() > 0.001f ? up.Normalized() : Vector3.Up, yaw)
            .Rotated(right.LengthSquared() > 0.001f ? right.Normalized() : Vector3.Right, pitch)
            .Normalized();
    }

    private MagicProjectile SpawnBeeProjectile(int beeType, Vector3 origin, Vector3 velocityOrDirection,
        float speedPx, int damage, float knockback, int pierce, int armorPenetration,
        DamageType kind, int critChance, bool applyDamageVariance, string sourceItemId, string name)
    {
        bool strong = beeType == 566;
        bool wasp = beeType == 189;
        string sprite = wasp ? "Projectile_189" : strong ? "Projectile_566" : "Projectile_181";
        float homingSpeedPx = wasp ? 9f : strong ? 6.8f : 6f;
        float homingTurn = wasp ? 0.20f : strong ? 0.14f : 0.10f;
        float pixelWorld = wasp ? 0.04f : strong ? 0.03f : 0.04f;
        float lifeSeconds = strong ? 11f : 10f;
        float collisionRadius = strong ? 0.45f : 0.40f;
        Vector3 velocity = velocityOrDirection.LengthSquared() > 0.000001f
            ? velocityOrDirection.Normalized() * (speedPx * BeePxPerTickToWorld)
            : Vector3.Forward * (speedPx * BeePxPerTickToWorld);
        var bee = new MagicProjectile
        {
            Name = name,
            Velocity = velocity,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = applyDamageVariance,
            OwnerPlayer = this,
            Kind = kind,
            SpriteName = sprite,
            SpriteFrames = 4,
            SpriteColumns = 1,
            SpriteRows = 4,
            SpritePixelWorldSize = pixelWorld,
            SpriteFps = 14f,
            LifeSeconds = lifeSeconds,
            CollisionRadius = collisionRadius,
            Knockback = knockback,
            PierceRemaining = pierce,
            ArmorPenetration = armorPenetration,
            BoltColor = wasp ? new Color(1f, 0.78f, 0.20f) : new Color(1f, 0.82f, 0.25f),
            HomingRange = BeeHomingRangeWorld,
            HomingSpeed = homingSpeedPx * BeePxPerTickToWorld,
            HomingTurn = homingTurn,
            UsesStaticNPCImmunity = true,
            ImmunityKey = wasp ? "Projectile_189" : "Projectile_181",
            StaticHitCooldownSeconds = 10f / 60f,
            DieOnTerrain = true,
            SourceItemId = sourceItemId,
            SkipLegacySpecDefaults = true,
        };
        _main!.AddChild(bee);
        bee.GlobalPosition = origin;
        BeeProjectilesSpawnedForTest++;
        return bee;
    }

    private bool TryCastBeeGun(string itemId, int baseDamage)
    {
        bool strongBees = Equipment.HasHiveBackpack;
        int baseMana = itemId == "BeeGun" ? 5 : 10;
        int manaCost = ApplySelectedItemManaCost(baseMana);
        if (_camera3D == null || _main == null || Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.85f;
        int magicDamage = ComputeMagicDamage(baseDamage);
        int crit = MagicCritChance + SelectedItemCriticalBonus;
        int baseArmorPen = SelectedItemPrefixArmorPenetration;

        if (itemId == "BeeGun")
        {
            int count = RollBeeGunCount(strongBees);
            float baseKb = ApplySelectedPrefixKnockback(Inventory.SelectedItem?.Type?.KnockBack ?? 0.25f);
            for (int i = 0; i < count; i++)
            {
                int beeType = RollBeeType(strongBees);
                Vector3 dir = BeeSpreadDirection(forward, right, up);
                int damage = RollBeeDamage(magicDamage, beeType);
                float kb = RollBeeKnockback(baseKb, beeType);
                SpawnBeeProjectile(beeType, origin, dir, beeType == 566 ? 6.8f : 6f,
                    damage, kb, beeType == 566 ? 4 : 3, baseArmorPen,
                    DamageType.Magic, crit, true, "BeeGun", "BeeGunBee");
            }
            BeeGunShotsForTest++;
            return true;
        }

        int waspCount = RollWaspGunCount();
        float waspKb = ApplySelectedPrefixKnockback(Inventory.SelectedItem?.Type?.KnockBack ?? 0.25f);
        int waspDamage = magicDamage + (strongBees ? 5 : 0);
        int waspArmorPen = baseArmorPen + 10 + (strongBees ? 5 : 0);
        for (int i = 0; i < waspCount; i++)
        {
            Vector3 dir = BeeSpreadDirection(forward, right, up);
            SpawnBeeProjectile(189, origin, dir, 9f, waspDamage, waspKb, 3, waspArmorPen,
                DamageType.Magic, crit, true, "WaspGun", "WaspGunBee");
        }
        WaspGunShotsForTest++;
        return true;
    }

    private void SpawnBeeKeeperBees(Vector3 hitPosition, Vector3 direction, int hitDamage)
    {
        if (_main == null) return;
        bool strongBees = Equipment.HasHiveBackpack;
        int count = RollBeeKeeperCount(strongBees);
        int baseDamage = Math.Max(1, hitDamage / 3);
        Vector3 dir = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Forward;
        Vector3 spawn = GlobalPosition + Vector3.Up * 0.7f + dir * 0.6f;
        for (int i = 0; i < count; i++)
        {
            int beeType = RollBeeType(strongBees);
            int damage = RollBeeDamage(baseDamage, beeType);
            float kb = RollBeeKnockback(0f, beeType);
            float nx = (float)GD.RandRange(-0.14, 0.14);
            float ny = (float)GD.RandRange(-0.14, 0.14);
            float nz = (float)GD.RandRange(-0.14, 0.14);
            Vector3 initial = dir * 0.4f + new Vector3(nx, ny, nz);
            SpawnBeeProjectile(beeType, spawn, initial, initial.Length(),
                damage, kb, beeType == 566 ? 4 : 3, SelectedItemPrefixArmorPenetration,
                DamageType.Melee, MeleeCritChance + SelectedItemCriticalBonus, false,
                "BeeKeeper", "BeeKeeperBee");
        }
        BeeKeeperBeeBurstsForTest++;
        _ = hitPosition;
    }

    /// <summary>Deterministic test hook mirroring BeeKeeper on-hit bee burst.</summary>
    public void SpawnBeeKeeperBeesForTest(Vector3 hitPosition, Vector3 direction, int hitDamage)
    {
        SpawnBeeKeeperBees(hitPosition, direction, hitDamage);
    }

    /// <summary>Direct bee/wasp spawn hook for deterministic tests and rendered showcases.</summary>
    public MagicProjectile SpawnBeeProjectileForTest(int beeType, Vector3 origin, Vector3 direction,
        float speedPx, int damage, float knockback, string sourceItemId)
    {
        return SpawnBeeProjectile(beeType, origin, direction, speedPx, damage, knockback,
            beeType == 566 ? 4 : 3, 10, DamageType.Magic, 0, true, sourceItemId, sourceItemId + "Bee");
    }

    /// <summary>
    /// Vanilla Item 1130 Beenade: thrown Projectile 183 (aiStyle 14), shootSpeed 6,
    /// useTime 15, damage 12, knockback 1, ranged, single target hit, fuse 180 ticks.
    /// Gravity +0.2 px/tick^2 starts after 5 ticks; terrain collisions bounce at 0.5x.
    /// </summary>
    private bool TryThrowBeenade(int baseDamage, int weaponCritBonus)
    {
        if (_camera3D == null || _main == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        int damage = ComputeRangedDamage(baseDamage);
        int crit = RangedCritChance + SelectedItemCriticalBonus + weaponCritBonus;
        float knockback = ApplySelectedPrefixKnockback(Inventory.SelectedItem?.Type?.KnockBack ?? 1f);
        _ = CreateBeenadeProjectile(origin, forward, damage, crit, knockback);
        BeenadeThrowsForTest++;
        return true;
    }

    private MagicProjectile CreateBeenadeProjectile(Vector3 origin, Vector3 forward,
        int damage, int crit, float knockback)
    {
        const float pxWorld = 0.5f / 16f;
        var projectile = new MagicProjectile
        {
            Name = "BeenadeProjectile",
            Position = origin,
            Velocity = forward * (6f * pxWorld * 60f),
            Damage = damage,
            CritChance = crit,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            SpriteName = "Projectile_183",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = pxWorld,
            SpriteFps = 8f,
            LifeSeconds = 180f / 60f,
            CollisionRadius = 0.38f,
            Knockback = knockback,
            PierceRemaining = 1,
            GravityScale = 0.2f * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = 5f / 60f,
            MaxFallSpeed = 16f * pxWorld * 60f,
            BounceOnTerrain = true,
            MaxTerrainBounces = -1,
            TerrainBounceDamping = 0.5f,
            TerrainBounceMinSpeedPx = 1f,
            DieOnTerrain = true,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            SourceItemId = "Beenade",
            SkipLegacySpecDefaults = true,
        };
        _main!.AddChild(projectile);
        projectile.GlobalPosition = origin;
        return projectile;
    }

    /// <summary>Rendered showcase helper: spawn a configured Projectile 183 Beenade.</summary>
    public MagicProjectile? SpawnBeenadeForShowcase(Vector3 origin, Vector3 direction)
    {
        if (_main == null) return null;
        Vector3 dir = direction.LengthSquared() > 0.0001f
            ? direction.Normalized() : Vector3.Forward;
        return CreateBeenadeProjectile(origin, dir, 12, 0, 1f);
    }

    /// <summary>Rendered showcase helper: spawn a configured Projectile 374 Hornet stinger.</summary>
    public MagicProjectile? SpawnHornetStingerForShowcase(Vector3 origin, Vector3 direction)
    {
        if (_main == null) return null;
        Vector3 dir = direction.LengthSquared() > 0.0001f
            ? direction.Normalized() : Vector3.Forward;
        return SummonMinion.CreateHornetStinger(_main, this, origin, dir, 12, 2f);
    }

    /// <summary>
    /// Vanilla Projectile 183 Kill_Inner: 15-24 bees (no strongBees count bonus) using
    /// owner beeType/beeDamage(projectile damage)/beeKB(0), random ±0.7 px/tick scatter.
    /// </summary>
    internal void SpawnBeenadeBees(Vector3 position, int baseDamage, int armorPenetration)
    {
        if (_main == null || _main.Network?.IsClient == true) return;
        bool strongBees = Equipment.HasHiveBackpack;
        int count = BeenadeBeeCountOverrideForTest >= 0
            ? BeenadeBeeCountOverrideForTest : GD.RandRange(15, 24);
        LastBeenadeBeeCount = count;
        for (int i = 0; i < count; i++)
        {
            int beeType = RollBeeType(strongBees);
            int damage = RollBeeDamage(baseDamage, beeType);
            float kb = RollBeeKnockback(0f, beeType);
            float sx = (float)GD.RandRange(-0.7, 0.7);
            float sy = (float)GD.RandRange(-0.7, 0.7);
            float sz = (float)GD.RandRange(-0.35, 0.35);
            Vector3 initial = new(sx, sz, sy);
            float speedPx = initial.Length();
            if (speedPx < 0.05f)
            {
                initial = Vector3.Up;
                speedPx = 0.25f;
            }
            SpawnBeeProjectile(beeType, position, initial, speedPx, damage, kb,
                beeType == 566 ? 4 : 3, armorPenetration, DamageType.Ranged, 0, true,
                "Beenade", "BeenadeBee");
        }
        BeenadeBeeBurstsForTest++;
    }

    /// <summary>
    /// Vanilla Projectile 469 Kill_Inner (Bee's Knees arrow): 6 loop slots, odd indices
    /// skipped with 1/3 chance (so 3-6 bees), spawn offset back 8 px per index along the
    /// arrow velocity, velocity = oldVelocity/6 + random ±0.35 px/tick, beeType/damage
    /// with int(damage/3), beeKB(0), ranged=true, penetrate=2.
    /// </summary>
    internal void SpawnBeesKneesBees(Vector3 position, Vector3 arrowVelocity,
        int arrowDamage, int armorPenetration)
    {
        if (_main == null || _main.Network?.IsClient == true) return;
        bool strongBees = Equipment.HasHiveBackpack;
        Vector3 oldDirection = arrowVelocity.LengthSquared() > 0.0001f
            ? arrowVelocity.Normalized() : Vector3.Forward;
        Vector3 oldVelocityPx = arrowVelocity / BeePxPerTickToWorld;
        int baseDamage = arrowDamage / 3;
        for (int i = 0; i < 6; i++)
        {
            if (i % 2 == 1 && GD.RandRange(0, 2) != 0)
                continue;
            int beeType = RollBeeType(strongBees);
            int damage = RollBeeDamage(baseDamage, beeType);
            float kb = RollBeeKnockback(0f, beeType);
            Vector3 jitter = new(
                (float)GD.RandRange(-0.35, 0.35),
                (float)GD.RandRange(-0.35, 0.35),
                (float)GD.RandRange(-0.35, 0.35));
            Vector3 velocityPx = oldVelocityPx / 6f + jitter;
            float speedPx = velocityPx.Length();
            Vector3 direction = speedPx > 0.0001f ? velocityPx / speedPx : oldDirection;
            if (speedPx <= 0.0001f) speedPx = 1.33f;
            Vector3 spawn = position - oldDirection * (8f * i * BeeWorldUnitsPerPixel);
            SpawnBeeProjectile(beeType, spawn, direction, speedPx, damage, kb, 2,
                armorPenetration, DamageType.Ranged, 0, true, "BeesKnees", "BeesKneesBee");
        }
        BeesKneesBeeBurstsForTest++;
    }
}
