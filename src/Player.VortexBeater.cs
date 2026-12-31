using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Vortex Beater (Item 3475): channeled held Projectile 615
/// (aiStyle 75) fires any Bullet ammo projectile every 5 updates and an extra
/// homing Projectile 616 (Damage+20, Knockback*1.25) every 7th volley.
/// </summary>
public partial class Player
{
    public int VortexBeaterVolleysFired { get; private set; }
    public int VortexBeaterMainShotsSpawned { get; private set; }
    public int VortexBeaterSpecialShotsSpawned { get; private set; }

    /// <summary>Test/showcase hook: forces Projectile 615 initial ai[0] (0..95); -1 = random.</summary>
    public int VortexBeaterInitialAi0OverrideForTest { get; set; } = -1;

    public bool IsVortexBeaterSelected() =>
        Inventory.SelectedItem?.ItemId == VortexBeaterCatalog.ItemId;

    internal Vector3 GetVortexBeaterAimDirection(Vector3 fallback)
    {
        if (_camera3D != null)
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            if (forward.LengthSquared() > 0.001f)
                return forward;
        }
        return fallback.LengthSquared() > 0.001f ? fallback.Normalized() : Vector3.Forward;
    }

    internal bool TryUseVanillaVortexBeater(string itemId)
    {
        if (itemId != VortexBeaterCatalog.ItemId) return false;
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        float useSeconds = VortexBeaterCatalog.UseTimeTicks / 60f * useSpeedMult;
        _useCooldown = useSeconds;
        _swingDuration = useSeconds;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null || selected?.Type == null) return true;
        if (!HasVortexBeaterBulletAmmo()) return true;

        Vector3 forward = GetVortexBeaterAimDirection(Vector3.Forward);
        var held = FindActiveVortexBeaterHeld();
        if (held == null)
        {
            held = new VortexBeaterHeldProjectile
            {
                Name = "VortexBeaterHeldProjectile",
                OwnerPlayer = this,
                SourceItemId = itemId,
                ForcedInitialAi0 = VortexBeaterInitialAi0OverrideForTest,
            };
            _main.AddChild(held);
            held.GlobalPosition = _camera3D.GlobalPosition + forward * 0.85f;
        }
        held.RefreshChannel(forward);
        return true;
    }

    private VortexBeaterHeldProjectile? FindActiveVortexBeaterHeld()
    {
        if (GetTree() == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("vortex_beater_held_projectile"))
        {
            if (node is VortexBeaterHeldProjectile held && held.OwnerPlayer == this &&
                !held.Finished && !held.IsQueuedForDeletion())
                return held;
        }
        return null;
    }

    private bool HasVortexBeaterBulletAmmo()
    {
        foreach (var stack in Inventory.Ammo)
        {
            if (!stack.IsEmpty && SpecialRangedWeaponCatalog.TryGetAmmo(stack.ItemId, out var info) &&
                info.Kind == "bullet")
                return true;
        }
        foreach (var stack in Inventory.Main)
        {
            if (!stack.IsEmpty && SpecialRangedWeaponCatalog.TryGetAmmo(stack.ItemId, out var info) &&
                info.Kind == "bullet")
                return true;
        }
        return false;
    }

    internal bool TryFireVortexBeaterVolley(VortexBeaterHeldProjectile held, bool fireSpecial616)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.ItemId != VortexBeaterCatalog.ItemId || selected.Type == null) return false;
        if (!TryConsumeSpecialRangedAmmo("bullet", VortexBeaterCatalog.WeaponAmmoSaveChance,
                out var ammo))
            return false;

        var prefix = ItemPrefix.Get(selected.PrefixId);
        int baseDamage = ItemPrefix.ApplyWeaponDamage(VortexBeaterCatalog.BaseDamage,
            selected.PrefixId);
        int ammoProjectileId = ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : SpecialAmmoCatalog.BulletProjectileId;
        int combinedDamage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(
            ammoProjectileId, baseDamage + ammo.Damage);
        int damage = ComputeRangedDamage(combinedDamage);
        float knockback = (VortexBeaterCatalog.BaseKnockback + ammo.Knockback) *
            (prefix?.KnockbackMult ?? 1f);
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float speedPx = (VortexBeaterCatalog.BaseShootSpeedPxPerUpdate +
            ammo.ShootSpeedPxPerTick) * shootSpeedMult;
        var ammoSpec = SpecialAmmoCatalog.GetProjectileSpec(ammoProjectileId);
        float speedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
            speedPx, ammoSpec.MaxUpdates);

        Vector3 forward = GetVortexBeaterAimDirection(held.AimDirection);
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        int critChance = RangedCritChance +
            Math.Max(selected.Type.CritBonus, 0) + SelectedItemPrefixCritBonus;

        // AI_075: held aim velocity rotated ±0.06545 rad, then each main shot
        // rotated ±0.09817 rad around it.
        const float heldAimHalf = 0.06544985f;
        float aimAngle = (float)GD.RandRange(-heldAimHalf, heldAimHalf);
        Vector3 heldAim = forward.Rotated(up, aimAngle);
        float mainAngle = (float)GD.RandRange(
            -VortexBeaterCatalog.MainSpreadHalfRadians,
            VortexBeaterCatalog.MainSpreadHalfRadians);
        Vector3 mainDir = heldAim.Rotated(up, mainAngle);

        SpawnSpecialAmmoProjectileWithStats(ammoProjectileId, VortexBeaterCatalog.ItemId,
            damage, critChance, knockback, mainDir * speedWorld, origin,
            SelectedItemPrefixArmorPenetration);
        VortexBeaterMainShotsSpawned++;
        VortexBeaterVolleysFired++;

        if (fireSpecial616)
        {
            // Projectile 616: extraUpdates 2 (MaxUpdates 3), timeLeft 90*MaxUpdates,
            // speed 8 px/update rotated ±0.19635 rad, damage +20, knockback *1.25.
            float specialAngle = (float)GD.RandRange(
                -VortexBeaterCatalog.SpecialSpreadHalfRadians,
                VortexBeaterCatalog.SpecialSpreadHalfRadians);
            Vector3 specialDir = heldAim.Rotated(up, specialAngle);
            float specialSpeedWorld = VortexBeaterCatalog.PxPerUpdateToWorldPerSec(
                VortexBeaterCatalog.SpecialShootSpeedPxPerUpdate,
                VortexBeaterCatalog.SpecialExtraUpdates);
            SpawnVortexBeaterShot616(damage + VortexBeaterCatalog.SpecialDamageBonus,
                knockback * VortexBeaterCatalog.SpecialKnockbackMultiplier,
                specialDir * specialSpeedWorld, origin, critChance);
            VortexBeaterSpecialShotsSpawned++;
        }
        return true;
    }

    private SpecialAmmoProjectile SpawnVortexBeaterShot616(int damage, float knockback,
        Vector3 velocity, Vector3 origin, int critChance)
    {
        var shot = SpecialAmmoProjectile.Create(
            VortexBeaterCatalog.ShotProjectileId, this, VortexBeaterCatalog.ItemId,
            damage, knockback, velocity, critChance, SelectedItemPrefixArmorPenetration);
        shot.ExtraUpdates = VortexBeaterCatalog.SpecialExtraUpdates;
        shot.TimeLeftUpdates = VortexBeaterCatalog.SpecialTimeLeftUpdates;
        shot.RemainingUpdates = VortexBeaterCatalog.SpecialTimeLeftUpdates;
        shot.SpriteName = VortexBeaterCatalog.SpecialSpriteName;
        shot.SpritePixelWorldSize = VortexBeaterCatalog.SpecialSpritePixelWorldSize;
        shot.CollisionRadius = VortexBeaterCatalog.SpecialCollisionRadius;
        shot.PierceRemaining = 1;
        shot.ExplodeOnDeath = true;
        shot.ExplosionRadius = VortexBeaterCatalog.SpecialExplosionRadiusWorld;
        shot.StaticHitCooldownTicks = 0;
        shot.Homing = true;
        shot.HomingDelayUpdates = VortexBeaterCatalog.SpecialHomingDelayUpdates;
        shot.HomingRangePx = VortexBeaterCatalog.SpecialHomingRangePx;
        shot.HomingHoldRangePx = VortexBeaterCatalog.SpecialHomingHoldRangePx;
        shot.HomingBlend = VortexBeaterCatalog.SpecialHomingBlend;
        shot.BoltColor = VortexBeaterCatalog.SpecialColor;
        shot.LightColor = VortexBeaterCatalog.SpecialColor;
        shot.ExplosionColor = VortexBeaterCatalog.SpecialExplosionColor;
        _main!.AddChild(shot);
        shot.GlobalPosition = origin;
        shot.AddToGroup("vortex_beater_shot_projectile");
        return shot;
    }

    /// <summary>Rendered showcase helper: spawn a frozen Projectile 616 preview.</summary>
    public SpecialAmmoProjectile SpawnVortexBeaterShot616ForShowcase(Vector3 origin,
        Vector3 velocity, int damage = 70)
    {
        var shot = SpawnVortexBeaterShot616(damage, 4f, velocity, origin, 0);
        shot.SetPhysicsProcess(false);
        return shot;
    }

    /// <summary>Rendered showcase helper: spawn an optional frozen 615/616 preview.</summary>
    public VortexBeaterHeldProjectile SpawnVortexBeaterHeldForShowcase(Vector3 position)
    {
        var held = new VortexBeaterHeldProjectile
        {
            Name = "VortexBeaterHeldShowcase",
            OwnerPlayer = this,
            ForcedInitialAi0 = 0,
        };
        _main!.AddChild(held);
        held.GlobalPosition = position;
        held.SetPhysicsProcess(false);
        return held;
    }
}
