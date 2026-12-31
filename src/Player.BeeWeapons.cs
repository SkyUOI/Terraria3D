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

    public bool StrongBeesActive => Equipment.HasHiveBackpack;

    public void ResetBeeWeaponsForTest()
    {
        BeeProjectileTypeOverrideForTest = 0;
        BeeCountOverrideForTest = -1;
        BeeGunShotsForTest = 0;
        WaspGunShotsForTest = 0;
        BeeKeeperBeeBurstsForTest = 0;
        BeeProjectilesSpawnedForTest = 0;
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
}
