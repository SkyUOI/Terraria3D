using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Wall of Flesh drops:
/// - Breaker Blade (Item 426): useStyle 1, useTime/useAnimation 35, damage 70, knockback 8,
///   melee, no autoReuse. Player.cs 36609: against a target with life >= 90% of lifeMax,
///   final damage is multiplied by 2.5 (truncated) before Main.DamageVar.
/// - Clockwork Assault Rifle (Item 434): useStyle 5, useAnimation 12, useTime 4,
///   reuseDelay 14, shoot 10, Bullet ammo, damage 17, knockback 0, shootSpeed 7.75,
///   autoReuse. Player.cs 40249/44792: three-round burst; only the first shot
///   (ItemAnimationJustStarted) consumes ammo. At itemAnimation &lt; 10 each shot adds
///   rand(-20,21)*0.01 px/tick per axis and multiplies velocity by 1.05; at itemAnimation
///   &lt; 5 it instead adds rand(-40,41)*0.01 px/tick per axis and multiplies by 1.1.
///   Each follow-up ItemCheck_Shoot call runs PickAmmo again (so it still needs an
///   available bullet, picks its projectile/stats, but does not consume it). With no
///   prefix, shots fire at tick offsets 0/4/8 and autoReuse restarts every 24 ticks;
///   prefix use-speed rounds useTime/useAnimation/reuseDelay independently (Item.cs 374-376).
/// 3D mapping: 2D aim-plane offsets map to camera right/up with the same px/tick scale,
/// and the 12-tick animation/reuse timing is advanced by a fixed 60 Hz ticker in _Process.
/// </summary>
public partial class Player
{
    public const string BreakerBladeItemId = "BreakerBlade";
    public const float BreakerBladeDamageMultiplier = 2.5f;
    public const float BreakerBladeHighHealthThreshold = 0.9f;

    public const string ClockworkAssaultRifleItemId = "ClockworkAssaultRifle";

    public int ClockworkAssaultRifleBurstsStarted { get; private set; }
    public int ClockworkAssaultRifleShotsFired { get; private set; }
    public int ClockworkAssaultRifleFollowUpShotsFired { get; private set; }
    public bool ClockworkAssaultRifleBurstActive => _clockworkBurstActive;
    public int ClockworkAssaultRifleTicksUntilNextShot =>
        _clockworkBurstActive ? _clockworkTicksUntilNextShot : 0;
    public int ClockworkAssaultRifleAnimationTicks =>
        _clockworkBurstActive ? _clockworkAnimationTicks : 0;
    public int ClockworkAssaultRifleShotsRemaining =>
        _clockworkBurstActive ? _clockworkBurstShotsRemaining : 0;

    /// <summary>
    /// Test hook for the two vanilla per-axis spread rolls in the burst block.
    /// int.MinValue uses random rolls; otherwise the value is clamped into each roll range.
    /// </summary>
    public int ClockworkSpreadRollOverrideForTest { get; set; } = int.MinValue;

    private bool _clockworkBurstActive;
    private int _clockworkBurstShotsRemaining;
    private int _clockworkAnimationTicks;
    private int _clockworkShotIntervalTicks;
    private int _clockworkTicksUntilNextShot;
    private int _clockworkPrefixId;
    private int _clockworkWeaponCritBonus;
    private double _clockworkTickAccumulator;

    public void ResetClockworkAssaultRifleForTest()
    {
        _clockworkBurstActive = false;
        _clockworkBurstShotsRemaining = 0;
        _clockworkAnimationTicks = 0;
        _clockworkShotIntervalTicks = 0;
        _clockworkTicksUntilNextShot = 0;
        _clockworkPrefixId = 0;
        _clockworkWeaponCritBonus = 0;
        _clockworkTickAccumulator = 0;
        ClockworkAssaultRifleBurstsStarted = 0;
        ClockworkAssaultRifleShotsFired = 0;
        ClockworkAssaultRifleFollowUpShotsFired = 0;
        ClockworkSpreadRollOverrideForTest = int.MinValue;
    }

    public int BreakerBladeDamageForTest(int damage, int currentLife, int maxLife) =>
        ApplyBreakerBladeBonusDamage(damage, currentLife, maxLife);

    internal static bool IsBreakerBladeHighHealthTarget(int currentLife, int maxLife) =>
        maxLife > 0 &&
        (float)currentLife >= (float)maxLife * BreakerBladeHighHealthThreshold;

    internal static int ApplyBreakerBladeBonusDamage(int damage, int currentLife, int maxLife) =>
        IsBreakerBladeHighHealthTarget(currentLife, maxLife)
            ? (int)(damage * BreakerBladeDamageMultiplier)
            : damage;

    private static int ApplyBreakerBladeBonusDamage(int damage, Entity target)
    {
        if (target.Health == null) return damage;
        return ApplyBreakerBladeBonusDamage(damage, target.Health.CurrentHealth,
            target.Health.MaxHealth);
    }

    /// <summary>Deterministic burst-tick driver for tests (one tick = 1/60s).</summary>
    public void AdvanceClockworkAssaultRifleForTest(int ticks)
    {
        if (ticks <= 0) return;
        for (int i = 0; i < ticks && _clockworkBurstActive; i++)
            StepClockworkBurstTick();
    }

    internal void TickClockworkAssaultRifle(float dt)
    {
        if (!_clockworkBurstActive)
        {
            _clockworkTickAccumulator = 0;
            return;
        }
        if (IsDead)
        {
            CancelClockworkBurst();
            return;
        }
        _clockworkTickAccumulator += Math.Max(0f, dt) * 60.0;
        int ticks = (int)_clockworkTickAccumulator;
        if (ticks <= 0) return;
        _clockworkTickAccumulator -= ticks;
        for (int i = 0; i < ticks && _clockworkBurstActive; i++)
            StepClockworkBurstTick();
    }

    private void CancelClockworkBurst()
    {
        _clockworkBurstActive = false;
        _clockworkBurstShotsRemaining = 0;
        _clockworkAnimationTicks = 0;
        _clockworkShotIntervalTicks = 0;
        _clockworkTicksUntilNextShot = 0;
        _clockworkTickAccumulator = 0;
    }

    internal bool TryUseVanillaClockworkAssaultRifle(SpecialGunWeaponDefinition def)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        int useAnimationTicks = Math.Max(1, (int)Math.Round(
            SpecialGunCatalog.ClockworkUseAnimationTicks * useSpeedMult));
        int useTimeTicks = Math.Max(1, (int)Math.Round(
            SpecialGunCatalog.ClockworkUseTimeTicks * useSpeedMult));
        int reuseDelayTicks = Math.Max(0, (int)Math.Round(
            SpecialGunCatalog.ClockworkReuseDelayTicks * useSpeedMult));
        // Vanilla start-to-start cycle: ApplyItemAnimation sets itemAnimation = useAnimation
        // and reuseDelay = Item.reuseDelay; autoReuse starts reuseDelay on the final animation
        // tick (overlapping one tick), so the period is useAnimation + reuseDelay - 2 ticks.
        int cycleTicks = Math.Max(1, useAnimationTicks + reuseDelayTicks - 2);
        _useCooldown = cycleTicks / 60f;
        _swingDuration = useAnimationTicks / 60f;
        _swingTimer = _swingDuration;
        CancelClockworkBurst();
        if (_main == null || _camera3D == null) return true;
        if (!TryConsumeSpecialGunAmmo(def.AmmoKind, def.WeaponAmmoSaveChance, out var ammo))
            return true;

        _clockworkPrefixId = selected.PrefixId;
        _clockworkWeaponCritBonus = Math.Max(selected.Type.CritBonus, def.CritBonus);
        int firstShotAnimation = Math.Max(0, useAnimationTicks - 1);
        if (!FireClockworkShot(def, _clockworkPrefixId, _clockworkWeaponCritBonus, ammo,
                firstShotAnimation))
            return true;
        ClockworkAssaultRifleBurstsStarted++;
        ClockworkAssaultRifleShotsFired++;
        SpecialGunVolleysFired++;
        PlayItemUseOrBow(selected);
        if (SpecialGunCatalog.ClockworkBurstShotCount > 1)
        {
            _clockworkBurstActive = true;
            _clockworkBurstShotsRemaining = SpecialGunCatalog.ClockworkBurstShotCount - 1;
            _clockworkAnimationTicks = firstShotAnimation;
            _clockworkShotIntervalTicks = useTimeTicks;
            _clockworkTicksUntilNextShot = useTimeTicks;
            _clockworkTickAccumulator = 0;
        }
        return true;
    }

    private void StepClockworkBurstTick()
    {
        if (!_clockworkBurstActive) return;
        if (_clockworkAnimationTicks > 0)
            _clockworkAnimationTicks--;
        if (_clockworkBurstShotsRemaining > 0)
        {
            _clockworkTicksUntilNextShot--;
            if (_clockworkTicksUntilNextShot <= 0)
            {
                if (_clockworkAnimationTicks > 0)
                    FireClockworkFollowUpShot();
                _clockworkBurstShotsRemaining--;
                if (_clockworkBurstShotsRemaining > 0)
                    _clockworkTicksUntilNextShot = _clockworkShotIntervalTicks;
            }
        }
        if (_clockworkBurstShotsRemaining <= 0)
            _clockworkBurstActive = false;
    }

    private void FireClockworkFollowUpShot()
    {
        if (!TryPickAmmoForClockworkWithoutConsuming(out var ammo)) return;
        if (!SpecialGunCatalog.TryGet(ClockworkAssaultRifleItemId, out var def)) return;
        if (!FireClockworkShot(def, _clockworkPrefixId, _clockworkWeaponCritBonus, ammo,
                _clockworkAnimationTicks))
            return;
        ClockworkAssaultRifleShotsFired++;
        ClockworkAssaultRifleFollowUpShotsFired++;
    }

    private bool TryPickAmmoForClockworkWithoutConsuming(out SpecialGunAmmoInfo ammo)
    {
        // Vanilla PickAmmo slot order: ammo slots then main inventory. It runs on every
        // ItemCheck_Shoot; follow-up shots set flag = true because !ItemAnimationJustStarted
        // so the selected ammo contributes stats/projectile but is never consumed.
        for (int i = 0; i < Inventory.Ammo.Length; i++)
        {
            var candidate = Inventory.Ammo[i];
            if (candidate.IsEmpty) continue;
            if (SpecialGunCatalog.TryGetAmmo(candidate.ItemId, out var info) &&
                info.Kind == "bullet")
            {
                ammo = info;
                return true;
            }
        }
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var candidate = Inventory.Main[i];
            if (candidate.IsEmpty) continue;
            if (SpecialGunCatalog.TryGetAmmo(candidate.ItemId, out var info) &&
                info.Kind == "bullet")
            {
                ammo = info;
                return true;
            }
        }
        ammo = null!;
        return false;
    }

    private int NextClockworkSpreadRoll(int minInclusive, int maxInclusive)
    {
        if (ClockworkSpreadRollOverrideForTest != int.MinValue)
            return Math.Clamp(ClockworkSpreadRollOverrideForTest, minInclusive, maxInclusive);
        return GD.RandRange(minInclusive, maxInclusive);
    }

    private bool FireClockworkShot(SpecialGunWeaponDefinition def, int prefixId,
        int weaponCritBonus, SpecialGunAmmoInfo ammo, int animationTicks)
    {
        if (_main == null || _camera3D == null) return false;
        var prefix = ItemPrefix.Get(prefixId);
        int projectileId = def.AmmoKind == "bullet" && ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : def.ProjectileId;
        if (projectileId <= 0) return false;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, prefixId);
        // Vanilla GetWeaponDamage multiplies weapon damage and PickAmmo adds the
        // scaled ammo damage separately (both floors), then Nano Bullet's 1.25x is
        // applied to the combined Damage value.
        int weaponDamage = itemBaseDamage > 0 ? ComputeRangedDamage(itemBaseDamage) : 0;
        int ammoDamage = ammo.Damage > 0 ? ComputeRangedDamage(ammo.Damage) : 0;
        int damage = SpecialAmmoCatalog.ApplyPickAmmoDamageMultiplier(
            projectileId, weaponDamage + ammoDamage);
        float knockback = def.Knockback * (prefix?.KnockbackMult ?? 1f) + ammo.Knockback;
        // Item.Prefix scales sItem.shootSpeed; PickAmmo adds unscaled ammo.shootSpeed.
        float baseSpeedPx = def.ShootSpeedPxPerTick * (prefix?.ShootSpeedMult ?? 1f) +
            ammo.ShootSpeedPxPerTick;
        int maxUpdates = SpecialAmmoCatalog.TryGetProjectileSpec(projectileId,
            out var ammoProjectileSpec)
            ? ammoProjectileSpec.MaxUpdates
            : SpecialGunCatalog.GetProjectileSpec(projectileId).MaxUpdates;
        float speedWorld = SpecialGunCatalog.PxPerTickToWorldPerSec(baseSpeedPx, maxUpdates);
        float spreadScale = SpecialGunCatalog.WorldUnitsPerPixel *
            SpecialGunCatalog.TicksPerSecond * maxUpdates;
        int critChance = RangedCritChance + weaponCritBonus + (prefix?.CritBonus ?? 0);
        int armorPenetration = (prefix?.ArmorPenetration ?? 0) +
            Equipment.AccessoryArmorPenetration;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        Vector3 velocity = forward * speedWorld;
        if (animationTicks < SpecialGunCatalog.ClockworkSecondBranchAnimationThreshold)
        {
            if (animationTicks < SpecialGunCatalog.ClockworkThirdBranchAnimationThreshold)
            {
                int range = SpecialGunCatalog.ClockworkThirdSpreadRange;
                velocity += right * (NextClockworkSpreadRoll(-range, range) *
                    SpecialGunCatalog.ClockworkSpreadFactor * spreadScale);
                velocity += up * (NextClockworkSpreadRoll(-range, range) *
                    SpecialGunCatalog.ClockworkSpreadFactor * spreadScale);
                velocity *= SpecialGunCatalog.ClockworkThirdSpeedMultiplier;
            }
            else
            {
                int range = SpecialGunCatalog.ClockworkSecondSpreadRange;
                velocity += right * (NextClockworkSpreadRoll(-range, range) *
                    SpecialGunCatalog.ClockworkSpreadFactor * spreadScale);
                velocity += up * (NextClockworkSpreadRoll(-range, range) *
                    SpecialGunCatalog.ClockworkSpreadFactor * spreadScale);
                velocity *= SpecialGunCatalog.ClockworkSecondSpeedMultiplier;
            }
        }

        if (SpecialAmmoCatalog.IsBulletProjectile(projectileId))
        {
            SpawnSpecialAmmoProjectileWithStats(projectileId, def.ItemId, damage, critChance,
                knockback, velocity, origin, armorPenetration);
        }
        else
        {
            var projectile = SpecialGunProjectile.Create(projectileId, this, def.ItemId,
                damage, knockback, velocity, critChance, armorPenetration);
            _main.AddChild(projectile);
            projectile.GlobalPosition = origin;
        }
        SpecialGunProjectilesSpawned++;
        return true;
    }
}
