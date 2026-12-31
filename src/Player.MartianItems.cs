using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Martian Madness drop weapon / tool mechanics (vanilla 1.4.6.2):
/// - XenoStaff (2749): summon minion Projectile 423 (4 frames) firing Projectile 433 lasers.
/// - LaserMachinegun (2795): 60 damage, 6 mana, fires 2 Projectile 440 bolts at 20 px/tick.
/// - ChargedBlasterCannon (2882): 100 damage, 14 mana, launches Projectile 459 charge orb.
/// - ArcSurge (6173): 180 damage, 18 mana, instant lightning arc Projectile 1122 (AI_203).
/// - ElectrosphereLauncher (2796): 40 damage, consumes Rocket ammo, Projectile 442 rocket
///   detonating into spinning Projectile 443 electrosphere.
/// - Xenopopper (2797): 45 damage, consumes Bullet ammo, 4-5 Projectile 444 bubbles that burst
///   into aimed ranged bullets after 60 ticks (aiStyle 78).
/// - LaserDrill (2798): 230 pick power, 6-tick use, tileBoost 11, Projectile 445 beam.
/// - InfluxWaver (2880): 100 damage sword launching teleporting Projectile 451 blade (AI_081).
/// </summary>
public partial class Player
{
    public int LaserDrillBeamCount { get; private set; }
    public int ArcSurgeCastCount { get; private set; }
    public int XenopopperVolleyCount { get; private set; }
    public int ElectrosphereShotCount { get; private set; }
    public int InfluxWaverCastCount { get; private set; }

    private bool TryFireLaserMachinegun(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        int manaCost = ApplySelectedItemManaCost(6);
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        int damage = ComputeMagicDamage(baseDamage);
        // Item 2795 shoots Projectile 440 at shootSpeed 20 px/tick; AI_075 fires two bolts
        // per volley with ±0.098 rad spread.
        for (int i = 0; i < 2; i++)
        {
            float angle = i == 0 ? -0.098f : 0.098f;
            Vector3 dir = forward.Rotated(spreadAxis, angle).Normalized();
            var bolt = new MagicProjectile
            {
                Name = "LaserMachinegunBolt",
                Position = origin,
                Velocity = dir * 37.5f,
                Damage = damage,
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(2f),
                PierceRemaining = 1,
                BoltColor = new Color(0.45f, 1f, 0.55f),
                Kind = DamageType.Magic,
                OwnerPlayer = this,
                SpriteName = "Projectile_440",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.05f,
                SpriteFps = 8f,
                LifeSeconds = 1.5f,
                CollisionRadius = 0.35f,
            };
            _main.AddChild(bolt);
            bolt.GlobalPosition = origin;
        }
        return true;
    }

    private bool TryFireChargedBlasterCannon(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        int manaCost = ApplySelectedItemManaCost(14);
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.95f;
        var orb = new MagicProjectile
        {
            Name = "ChargedBlasterOrb",
            Position = origin,
            Velocity = forward * 26.25f, // vanilla shootSpeed 14 px/tick
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(2f),
            PierceRemaining = 3,
            BoltColor = new Color(0.35f, 0.9f, 1f),
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = "Projectile_459",
            SpriteFrames = 3,
            SpritePixelWorldSize = 0.032f,
            SpriteFps = 12f,
            LifeSeconds = 1.8f,
            CollisionRadius = 0.75f,
        };
        _main.AddChild(orb);
        orb.GlobalPosition = origin;
        return true;
    }

    private bool TryFireArcSurge(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        int manaCost = ApplySelectedItemManaCost(18);
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 origin = GlobalPosition + Vector3.Up * 0.95f +
            _camera3D.GlobalBasis.X.Normalized() * 0.35f;
        Vector3 target = _camera3D.GlobalPosition + forward * 5f;
        var hit = RaycastTerrain(10f);
        if (hit != null)
            target = _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
        Vector3 fromHand = target - origin;
        if (fromHand.Length() > 5.4f)
            target = origin + fromHand.Normalized() * 5.0f;

        // Vanilla item UseItem: main projectile 1122 at mouse (within shootSpeed*20 px reach)
        // plus up to two extra arcs at valid targets in front of the player.
        var arcPoints = new List<Vector3> { target };
        var hostiles = new List<(Entity Entity, float Distance)>();
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (entity == null || entity.IsDead) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 to = center - origin;
            float distance = to.Length();
            if (distance > 18f || distance < 0.5f) continue;
            if (to.Normalized().Dot(forward) < 0.25f) continue;
            hostiles.Add((entity, distance));
        }
        hostiles.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        int extra = 0;
        foreach (var (entity, _) in hostiles)
        {
            if (extra >= 2) break;
            Vector3 point = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (point.DistanceTo(target) < 0.8f) continue;
            arcPoints.Add(point);
            extra++;
        }

        int damage = ComputeMagicDamage(baseDamage);
        foreach (Vector3 point in arcPoints)
        {
            var arc = new ArcSurgeLightning
            {
                Name = "ArcSurgeLightning",
                OwnerPlayer = this,
                StartPoint = origin,
                EndPoint = point,
                Damage = damage,
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                Knockback = ApplySelectedPrefixKnockback(4f),
            };
            _main.AddChild(arc);
        }
        ArcSurgeCastCount++;
        return true;
    }

    private bool TryFireElectrosphereLauncher(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!TryConsumeAmmo("rocket", 0f, out int ammoDamage)) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.95f;
        int damage = ComputeRangedDamage(baseDamage + ammoDamage);
        var rocket = new ElectrosphereRocket
        {
            Name = "ElectrosphereRocket",
            Position = origin,
            Velocity = forward * 22.5f, // vanilla shootSpeed 12 px/tick
            Damage = damage,
            CritChance = RangedCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(2f),
            OwnerPlayer = this,
        };
        _main.AddChild(rocket);
        rocket.GlobalPosition = origin;
        ElectrosphereShotCount++;
        return true;
    }

    private bool TryFireXenopopper(int baseDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        if (!TryConsumeSpecialRangedAmmo("bullet", 0f, out var ammo)) return false;
        var prefix = ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? 0);
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        int projectileId = ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : SpecialAmmoCatalog.BulletProjectileId;
        var ammoSpec = SpecialAmmoCatalog.GetProjectileSpec(projectileId);
        int combinedDamage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(
            projectileId, baseDamage + ammo.Damage);
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 1.35f;
        int damage = ComputeRangedDamage(combinedDamage);
        int critChance = RangedCritChance + critBonus;
        int count = 4 + (GD.RandRange(0, 3) == 0 ? 1 : 0);
        // Vanilla localAI[1] = shootSpeed(12) + ammo shootSpeed, used as projectile px/tick.
        float bulletSpeedPx = (12f + ammo.ShootSpeedPxPerTick) * shootSpeedMult;
        float bulletSpeedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
            bulletSpeedPx, ammoSpec.MaxUpdates);
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        float knockback = ApplySelectedPrefixKnockback(3f + ammo.Knockback);
        for (int i = 0; i < count; i++)
        {
            float angleDegrees = (float)GD.RandRange(-60.0, 60.0);
            Vector3 driftDir = forward.Rotated(spreadAxis, Mathf.DegToRad(angleDegrees)).Normalized();
            float driftSpeed = bulletSpeedWorld * (float)GD.RandRange(0.05, 0.25);
            var bubble = new XenopopperBubble
            {
                Name = "XenopopperBubble",
                Position = origin,
                Velocity = driftDir * driftSpeed,
                AimDirection = forward,
                Damage = damage,
                CritChance = critChance,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                AmmoProjectileId = projectileId,
                AmmoSourceItemId = "Xenopopper",
                BulletSpeed = bulletSpeedWorld,
                Knockback = knockback,
                OwnerPlayer = this,
            };
            _main.AddChild(bubble);
            bubble.GlobalPosition = origin;
        }
        XenopopperVolleyCount++;
        return true;
    }

    private void FireInfluxWaverProjectile(int baseDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        var blade = new InfluxWaverBlade
        {
            Name = "InfluxWaverBlade",
            Position = origin,
            OwnerPlayer = this,
            Direction = forward,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = critBonus + MeleeCritChance,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(4.5f),
        };
        _main.AddChild(blade);
        blade.GlobalPosition = origin;
        InfluxWaverCastCount++;
    }

    private void SpawnLaserDrillBeam(Vector3 endPoint)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 start = GlobalPosition + Vector3.Up * 0.82f +
            _camera3D.GlobalBasis.X.Normalized() * 0.32f;
        var beam = new LaserDrillBeam
        {
            Name = "LaserDrillBeam",
            StartPoint = start,
            EndPoint = endPoint,
        };
        _main.AddChild(beam);
        LaserDrillBeamCount++;
        SoundManager.PlayLegacyNamedCue("Item_132");
    }
}
