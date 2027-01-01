using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 special weapon batch:
/// - Flying Knife (Item 3030 / Projectile 491): channel useStyle 1, noMelee melee,
///   noUseGraphic, useTime/useAnimation 15, damage 40, KB 4.5, shootSpeed 17,
///   shoot 491. ItemCheck_CanUseItem allows only one active 491.
/// - Keybrand (Item 671 / Projectile 1074): crit 16, autoReuse, useStyle 1,
///   useTime/useAnimation 20, damage 105, KB 6.5, melee, shootSpeed 15.9,
///   ShootsOnUseRelease; direct melee hits also use NPC.KeyBrandStrike, release
///   while swinging throws 1074, pressing use again recalls it.
/// - Flamethrower (Item 506 / Projectile 85): ranged useStyle 5, autoReuse,
///   useAnimation 30, useTime 6, shootSpeed 7, Gel ammo, damage 35, KB 0.3.
/// - Harpoon (Item 160 / Projectile 23): ranged autoReuse noMelee useStyle 5,
///   useTime/useAnimation 30, shootSpeed 15, damage 25, KB 6.
/// </summary>
public partial class Player
{
    public const string FlyingKnifeItemId = "FlyingKnife";
    public const string KeybrandItemId = "Keybrand";
    public const string FlamethrowerItemId = "Flamethrower";
    public const string HarpoonItemId = "Harpoon";

    public const int FlyingKnifeProjectileId = FlyingKnifeProjectile.VanillaProjectileId;
    public const int KeybrandProjectileId = KeybrandProjectile.VanillaProjectileId;
    public const int FlamethrowerProjectileId = FlamethrowerFlame.VanillaProjectileId;
    public const int HarpoonProjectileId = HarpoonProjectile.VanillaProjectileId;

    public const int FlyingKnifeUseTimeTicks = 15;
    public const int FlyingKnifeUseAnimationTicks = 15;
    public const float FlyingKnifeShootSpeedPxPerTick = 17f;
    public const int KeybrandUseTimeTicks = 20;
    public const int KeybrandUseAnimationTicks = 20;
    public const float KeybrandShootSpeedPxPerTick = 15.9f;
    public const int FlamethrowerUseTimeTicks = 6;
    public const int FlamethrowerUseAnimationTicks = 30;
    public const float FlamethrowerShootSpeedPxPerTick = 7f;
    public const int HarpoonUseTimeTicks = 30;
    public const int HarpoonUseAnimationTicks = 30;
    public const float HarpoonShootSpeedPxPerTick = 15f;

    public int FlyingKnifeSpawnedForTest { get; private set; }
    public int KeybrandSwingsForTest { get; private set; }
    public int KeybrandProjectilesSpawnedForTest { get; private set; }
    public int KeybrandProjectileRecallsForTest { get; private set; }
    public int FlamethrowerShotsFiredForTest { get; private set; }
    public int HarpoonShotsFiredForTest { get; private set; }
    public float HarpoonBleedDurationOverrideForTest { get; set; } = -1f;

    private bool _keybrandSwingThrowPending;
    private Timer? _keybrandReleaseTimer;

    public void ResetFlyingKnifeKeybrandHarpoonForTest()
    {
        FlyingKnifeSpawnedForTest = 0;
        KeybrandSwingsForTest = 0;
        KeybrandProjectilesSpawnedForTest = 0;
        KeybrandProjectileRecallsForTest = 0;
        FlamethrowerShotsFiredForTest = 0;
        HarpoonShotsFiredForTest = 0;
        HarpoonBleedDurationOverrideForTest = -1f;
        _keybrandSwingThrowPending = false;
        if (_keybrandReleaseTimer != null && GodotObject.IsInstanceValid(_keybrandReleaseTimer))
        {
            _keybrandReleaseTimer.Stop();
            _keybrandReleaseTimer.QueueFree();
        }
        _keybrandReleaseTimer = null;
    }

    internal bool HasPendingKeybrandThrowRequest => _keybrandSwingThrowPending;

    public FlyingKnifeProjectile? ActiveFlyingKnifeForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("flying_knife_projectile"))
        {
            if (node is FlyingKnifeProjectile projectile && projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) && !projectile.Finished)
                return projectile;
        }
        return null;
    }

    public KeybrandProjectile? ActiveKeybrandProjectileForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("keybrand_projectile"))
        {
            if (node is KeybrandProjectile projectile && projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) && !projectile.Finished)
                return projectile;
        }
        return null;
    }

    public System.Collections.Generic.List<HarpoonProjectile> ActiveHarpoonProjectilesForTest()
    {
        var result = new System.Collections.Generic.List<HarpoonProjectile>();
        if (!IsInsideTree()) return result;
        foreach (Node node in GetTree().GetNodesInGroup("harpoon_projectile"))
        {
            if (node is HarpoonProjectile projectile && projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) && !projectile.Finished)
                result.Add(projectile);
        }
        return result;
    }

    public System.Collections.Generic.List<FlamethrowerFlame> ActiveFlamethrowerFlamesForTest()
    {
        var result = new System.Collections.Generic.List<FlamethrowerFlame>();
        if (!IsInsideTree()) return result;
        foreach (Node node in GetTree().GetNodesInGroup("flamethrower_flame"))
        {
            if (node is FlamethrowerFlame flame && flame.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(flame) && !flame.Finished)
                result.Add(flame);
        }
        return result;
    }

    private float ApplyRangedWeaponKnockback(float baseKnockback) =>
        baseKnockback * SelectedItemPrefixKnockbackMult;

    public static int KeybrandStrikeDamageForTest(int damage, int life, int lifeMax) =>
        KeybrandProjectile.ApplyKeybrandStrike(damage, life, lifeMax);

    internal int ApplyKeybrandStrikeBonus(int damage, Entity target)
    {
        if (target.Health == null) return damage;
        return KeybrandProjectile.ApplyKeybrandStrike(
            damage, target.Health.CurrentHealth, target.Health.MaxHealth);
    }

    internal void EmitKeybrandDirectHitDust(Entity target)
    {
        if (_main == null) return;
        VanillaDustBurst.Spawn(_main, target.GlobalPosition + Vector3.Up * 0.75f,
            57, 6, 1.2f, 0.4f, 0.4f, 0.8f, "keybrand_hit_dust", noGravity: true);
    }

    /// <summary>
    /// Item 3030 / Projectile 491. Returns true when a new projectile was spawned
    /// (so the caller plays the item's UseSound); an active projectile is only
    /// re-aimed, matching ItemCheck_CanUseItem allowing one active 491.
    /// </summary>
    internal bool TryUseFlyingKnifeProjectile(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float meleeSpeed = Mathf.Max(0.25f, MeleeSpeedMultiplier);
        float prefixSpeed = prefix?.SpeedBonus ?? 0f;

        FlyingKnifeProjectile? existing = ActiveFlyingKnifeForTest();
        if (existing != null)
        {
            existing.RefreshAim();
            return false;
        }

        float timingScale = Mathf.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
        _swingDuration = FlyingKnifeUseAnimationTicks / 60f / timingScale;
        _swingTimer = _swingDuration;
        _useCooldown = Mathf.Max(1f / 60f,
            FlyingKnifeUseTimeTicks / 60f / timingScale);

        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float shootSpeedPx = FlyingKnifeShootSpeedPxPerTick *
            (prefix?.ShootSpeedMult ?? 1f) / meleeSpeed;
        Vector3 spawnPos = AimOrigin + forward * 0.85f;
        var projectile = new FlyingKnifeProjectile
        {
            Name = "FlyingKnife491",
            OwnerPlayer = this,
            SourceItemId = selected.ItemId ?? FlyingKnifeItemId,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = SelectedWeaponCritChance(weaponCritBonus),
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 4.5f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        FlyingKnifeSpawnedForTest++;
        return true;
    }

    internal void NotifyKeybrandSwingStarted()
    {
        KeybrandSwingsForTest++;
        _keybrandSwingThrowPending = true;
        if (!IsInsideTree()) return;
        if (_keybrandReleaseTimer == null ||
            !GodotObject.IsInstanceValid(_keybrandReleaseTimer))
        {
            _keybrandReleaseTimer = new Timer
            {
                Name = "KeybrandReleaseTimer",
                WaitTime = 1f / 60f,
                OneShot = false,
                ProcessCallback = Timer.TimerProcessCallback.Physics,
            };
            AddChild(_keybrandReleaseTimer);
            _keybrandReleaseTimer.Timeout += OnKeybrandReleaseTimerTimeout;
            _keybrandReleaseTimer.Start();
        }
    }

    private void OnKeybrandReleaseTimerTimeout()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsPhysicsProcessing() ||
            !_keybrandSwingThrowPending)
        {
            if (_keybrandReleaseTimer != null &&
                GodotObject.IsInstanceValid(_keybrandReleaseTimer))
            {
                _keybrandReleaseTimer.Stop();
                _keybrandReleaseTimer.QueueFree();
            }
            _keybrandReleaseTimer = null;
            return;
        }
        TickKeybrandReleaseThrow();
        if (!_keybrandSwingThrowPending)
        {
            if (_keybrandReleaseTimer != null &&
                GodotObject.IsInstanceValid(_keybrandReleaseTimer))
            {
                _keybrandReleaseTimer.Stop();
                _keybrandReleaseTimer.QueueFree();
            }
            _keybrandReleaseTimer = null;
        }
    }

    /// <summary>Blocks a new swing while Projectile 1074 is active and recalls it.</summary>
    internal bool TryInterceptKeybrandRecall()
    {
        KeybrandProjectile? active = ActiveKeybrandProjectileForTest();
        if (active == null) return false;
        if (!active.Returning)
        {
            active.RequestRecall();
            KeybrandProjectileRecallsForTest++;
        }
        return true;
    }

    /// <summary>
    /// Player.cs ItemCheck_OwnerOnlyCode shoots Projectile 1074 when a
    /// ShootsOnUseRelease item is released while itemAnimation > 0 and
    /// itemTime == 0. The watcher calls this every physics frame in real play;
    /// tests can call it deterministically.
    /// </summary>
    internal bool TickKeybrandReleaseThrow()
    {
        if (!_keybrandSwingThrowPending) return false;
        if (Inventory.SelectedItem?.ItemId != KeybrandItemId ||
            IsDead || HasBuff("Stoned"))
        {
            _keybrandSwingThrowPending = false;
            return false;
        }
        if (UseInputHeld)
            return false;
        if (_swingTimer <= 0f)
        {
            _keybrandSwingThrowPending = false;
            return false;
        }
        _keybrandSwingThrowPending = false;
        return SpawnKeybrandProjectile();
    }

    public bool ProcessKeybrandReleaseForTest() => TickKeybrandReleaseThrow();

    private bool SpawnKeybrandProjectile()
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null || selected.ItemId != KeybrandItemId) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float meleeSpeed = Mathf.Max(0.25f, MeleeSpeedMultiplier);
        float shootSpeedPx = KeybrandShootSpeedPxPerTick *
            (prefix?.ShootSpeedMult ?? 1f) / meleeSpeed;
        int baseDamage = ComputeSelectedWeaponBaseDamage(selected.Type);
        Vector3 spawnPos = AimOrigin + forward * 0.85f;
        var projectile = new KeybrandProjectile
        {
            Name = "Keybrand1074",
            OwnerPlayer = this,
            SourceItemId = KeybrandItemId,
            Damage = ComputeMeleeDamage(baseDamage),
            // Vanilla Player.meleeCrit starts at 4 and adds Item.crit 16 -> 20%.
            CritChance = SelectedWeaponCritChance() + 4,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 6.5f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
            SpinDirection = 1f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        _swingTimer = 0f;
        KeybrandProjectilesSpawnedForTest++;
        return true;
    }

    internal bool TryFireFlamethrower(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!TryConsumeAmmo("gel", 0f, out _)) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float shootSpeedPx = FlamethrowerShootSpeedPxPerTick *
            (prefix?.ShootSpeedMult ?? 1f);
        Vector3 spawnPos = AimOrigin + forward * 0.9f;
        var flame = new FlamethrowerFlame
        {
            Name = "FlamethrowerFlame",
            OwnerPlayer = this,
            SourceItemId = selected.ItemId ?? FlamethrowerItemId,
            Damage = ComputeRangedDamage(baseDamage),
            CritChance = RangedCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplyRangedWeaponKnockback(selected.Type.KnockBack ?? 0.3f),
            ArmorPenetration = FlamethrowerFlame.BaseArmorPenetration +
                SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
            UseFrostburnVariant = false,
        };
        _main.AddChild(flame);
        flame.GlobalPosition = spawnPos;
        FlamethrowerShotsFiredForTest++;
        return true;
    }

    internal bool TryFireHarpoon(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float shootSpeedPx = HarpoonShootSpeedPxPerTick *
            (prefix?.ShootSpeedMult ?? 1f);
        Vector3 spawnPos = AimOrigin + forward * 0.85f;
        var projectile = new HarpoonProjectile
        {
            Name = "Harpoon23",
            OwnerPlayer = this,
            SourceItemId = selected.ItemId ?? HarpoonItemId,
            Damage = ComputeRangedDamage(baseDamage),
            CritChance = RangedCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplyRangedWeaponKnockback(selected.Type.KnockBack ?? 6f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
            BleedDurationSecondsOverrideForTest = HarpoonBleedDurationOverrideForTest,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        HarpoonShotsFiredForTest++;
        return true;
    }
}

