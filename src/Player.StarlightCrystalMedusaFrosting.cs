using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 projectile weapon batch:
/// - Starlight (Item 4923, internal id PiercingStarlight): useStyle 13 / channel /
///   noMelee melee, useAnimation 18, useTime 6, damage 80, crit 10, knockBack 4,
///   shootSpeed 15, shoot 927. Channeled held Projectile 927 aiStyle 75 sweeps a
///   40*scale px wide rect 0..5*width*scale px along aim, 4-update owner immunity,
///   SoundID.Item1 every 6 ticks; ai[1] = item scale * melee-speed scale remap.
/// - Crystal Serpent (Item 3209): magic, mana 9, useStyle 5, useTime/useAnimation 29,
///   damage 40, knockBack 4.4, shoot 521, shootSpeed 8.5, autoReuse; pulse 521
///   (extraUpdates 1, penetrate 1, alpha fade) bursts into 3-5 Projectile 522 shards
///   (damage * 0.8, KB * 0.8, 7-10 px/tick, gravity 0.2, X drag 0.98, 40 updates, bounce).
/// - Medusa Head (Item 3269): magic, mana 15, useStyle 4, useAnimation/useTime 20,
///   autoReuse, reuseDelay 10, damage 40, knockBack 2, channel, noMelee/noUseGraphic,
///   shoot 535. ItemCheck_PayMana_ShouldSkipManaUse skips item-use mana; held
///   Projectile 535 fires up to 3 instant LOS rays (Projectile 536) within 320 px
///   every 15 ticks and consumes 15 mana per volley, plus 4 decorative rays.
/// - Wand of Frosting (Item 5147): magic, mana 2, useStyle 1, useAnimation/useTime 26,
///   damage 15, crit 10, shoot 979, shootSpeed 7, no autoReuse; Projectile 979
///   penetrates 2, 1/2 Frostburn for 1/3 60-240 ticks else 60-120 ticks, lives 40
///   updates and after 20 updates applies X*0.99 and Y+0.1 px/update gravity.
/// 3D mappings are documented on the projectile classes.
/// </summary>
public partial class Player
{
    public const string StarlightItemId = "PiercingStarlight";
    public const string CrystalSerpentItemId = "CrystalSerpent";
    public const string MedusaHeadItemId = "MedusaHead";
    public const string WandOfFrostingItemId = "WandofFrosting";

    public const int StarlightProjectileId = StarlightHeldProjectile.VanillaProjectileId;
    public const int CrystalPulseProjectileId = CrystalSerpentProjectile.VanillaPulseProjectileId;
    public const int CrystalShardProjectileId = CrystalSerpentProjectile.VanillaShardProjectileId;
    public const int MedusaHeadProjectileId = MedusaHeadHeldProjectile.VanillaProjectileId;
    public const int MedusaHeadRayProjectileId = MedusaHeadHeldProjectile.VanillaRayProjectileId;
    public const int WandOfFrostingProjectileId = WandOfFrostingProjectile.VanillaProjectileId;

    public const int StarlightUseTimeTicks = 6;
    public const int StarlightUseAnimationTicks = 18;
    public const float StarlightShootSpeedPxPerTick = 15f;
    public const int CrystalSerpentUseTimeTicks = 29;
    public const int CrystalSerpentManaCost = 9;
    public const float CrystalSerpentShootSpeedPxPerUpdate = 8.5f;
    public const int MedusaHeadUseTimeTicks = 20;
    public const int MedusaHeadUseAnimationTicks = 20;
    public const int MedusaHeadManaCost = 15;
    public const int WandOfFrostingUseTimeTicks = 26;
    public const int WandOfFrostingManaCost = 2;
    public const float WandOfFrostingShootSpeedPxPerUpdate = 7f;

    public int StarlightHeldSpawnedForTest { get; private set; }
    public int CrystalSerpentShotsFiredForTest { get; private set; }
    public int CrystalSerpentShardsSpawnedForTest { get; private set; }
    public int MedusaHeadHeldSpawnedForTest { get; private set; }
    public int MedusaHeadVolleysFiredForTest { get; private set; }
    public int MedusaHeadRaysFiredForTest { get; private set; }
    public int MedusaHeadTargetedRaysFiredForTest { get; private set; }
    public int MedusaHeadDecorativeRaysFiredForTest { get; private set; }
    public int WandOfFrostingShotsFiredForTest { get; private set; }

    public int CrystalSerpentShardCountOverrideForTest { get; set; } = -1;
    public float CrystalSerpentShardSpeedOverrideForTest { get; set; } = -1f;
    public Vector3 CrystalSerpentShardDirectionOverrideForTest { get; set; } = Vector3.Zero;

    public void ResetStarlightCrystalMedusaFrostingForTest()
    {
        StarlightHeldSpawnedForTest = 0;
        CrystalSerpentShotsFiredForTest = 0;
        CrystalSerpentShardsSpawnedForTest = 0;
        MedusaHeadHeldSpawnedForTest = 0;
        MedusaHeadVolleysFiredForTest = 0;
        MedusaHeadRaysFiredForTest = 0;
        MedusaHeadTargetedRaysFiredForTest = 0;
        MedusaHeadDecorativeRaysFiredForTest = 0;
        WandOfFrostingShotsFiredForTest = 0;
        CrystalSerpentShardCountOverrideForTest = -1;
        CrystalSerpentShardSpeedOverrideForTest = -1f;
        CrystalSerpentShardDirectionOverrideForTest = Vector3.Zero;
    }

    public StarlightHeldProjectile? ActiveStarlightHeldForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("starlight_held"))
        {
            if (node is StarlightHeldProjectile held && held.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(held) && !held.Finished)
                return held;
        }
        return null;
    }

    public MedusaHeadHeldProjectile? ActiveMedusaHeadHeldForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("medusa_head_held"))
        {
            if (node is MedusaHeadHeldProjectile held && held.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(held) && !held.Finished)
                return held;
        }
        return null;
    }

    public float StarlightScaleForMeleeSpeedForTest(float attackSpeed) =>
        StarlightScaleForMeleeSpeed(attackSpeed);

    /// <summary>
    /// Vanilla Player.cs 40926: ai[1] = GetAdjustedItemScale(item) *
    /// Utils.Remap(meleeSpeed, 1f, 1f / 3f, 1f, 2f), with internal meleeSpeed = 1 /
    /// attackSpeed (capped at 3x attack speed). Simplifies to 1 + 1.5*(1 - 1/attackSpeed).
    /// </summary>
    public static float StarlightScaleForMeleeSpeed(float attackSpeed)
    {
        attackSpeed = Mathf.Clamp(attackSpeed, 0.25f, 3f);
        float internalMeleeSpeed = 1f / attackSpeed;
        float remapped = (internalMeleeSpeed - 1f) / (1f / 3f - 1f) + 1f;
        return Mathf.Max(0.1f, remapped);
    }

    internal bool TryUseStarlightHeld(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return true;
        StarlightHeldProjectile? existing = ActiveStarlightHeldForTest();
        if (existing != null && existing.SourceItemId == itemId)
        {
            existing.RefreshAim();
            return true;
        }
        if (existing != null)
            existing.ForceFinish();
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float itemScale = (prefix?.SizeMult ?? 1f) * MeleeScaleMultiplier;
        float ai1 = itemScale * StarlightScaleForMeleeSpeed(MeleeSpeedMultiplier);
        float shootSpeedPx = StarlightShootSpeedPxPerTick * (prefix?.ShootSpeedMult ?? 1f);
        var held = new StarlightHeldProjectile
        {
            Name = "Starlight927",
            OwnerPlayer = this,
            SourceItemId = itemId,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = SelectedWeaponCritChance(weaponCritBonus),
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 4f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration +
                Equipment.AccessoryArmorPenetration,
            Ai1Scale = ai1,
            ShootSpeedPxPerTick = shootSpeedPx,
        };
        _main.AddChild(held);
        held.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        StarlightHeldSpawnedForTest++;
        return true;
    }

    internal void SpawnCrystalSerpentShot(int baseDamage)
    {
        if (_main == null) return;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float shootSpeedPx = CrystalSerpentShootSpeedPxPerUpdate *
            (prefix?.ShootSpeedMult ?? 1f);
        var pulse = CrystalSerpentProjectile.CreatePulse(
            this, AimOrigin + forward * 0.85f, forward, shootSpeedPx,
            ComputeMagicDamage(baseDamage),
            MagicCritChance + SelectedItemCriticalBonus,
            ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 4.4f),
            SelectedItemPrefixArmorPenetration);
        pulse.ShardCountOverrideForTest = CrystalSerpentShardCountOverrideForTest;
        pulse.ShardSpeedPxOverrideForTest = CrystalSerpentShardSpeedOverrideForTest;
        pulse.ShardDirectionOverrideForTest = CrystalSerpentShardDirectionOverrideForTest;
        _main.AddChild(pulse);
        pulse.GlobalPosition = AimOrigin + forward * 0.85f;
        CrystalSerpentShotsFiredForTest++;
    }

    internal void SpawnWandOfFrostingShot(int baseDamage)
    {
        if (_main == null) return;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float shootSpeedPx = WandOfFrostingShootSpeedPxPerUpdate *
            (prefix?.ShootSpeedMult ?? 1f);
        var bolt = new WandOfFrostingProjectile
        {
            Name = "WandOfFrosting979",
            OwnerPlayer = this,
            SourceItemId = WandOfFrostingItemId,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 0f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
        };
        _main.AddChild(bolt);
        bolt.GlobalPosition = AimOrigin + forward * 0.85f;
        WandOfFrostingShotsFiredForTest++;
    }

    internal bool TryUseMedusaHead(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return true;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _swingDuration = MedusaHeadUseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        _useCooldown = Mathf.Max(_useCooldown,
            MedusaHeadUseTimeTicks / 60f * useSpeedMult);

        MedusaHeadHeldProjectile? existing = ActiveMedusaHeadHeldForTest();
        if (existing != null && existing.SourceItemId == MedusaHeadItemId)
        {
            existing.RefreshAim();
            return true;
        }
        if (existing != null)
            existing.ForceFinish();
        var held = new MedusaHeadHeldProjectile
        {
            Name = "MedusaHead535",
            OwnerPlayer = this,
            SourceItemId = MedusaHeadItemId,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 2f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
        };
        _main.AddChild(held);
        held.GlobalPosition = GlobalPosition + Vector3.Up * MedusaHeadHeldProjectile.HeadHeightWorld;
        MedusaHeadHeldSpawnedForTest++;
        return true;
    }

    internal bool TrySpendMedusaHeadVolleyMana()
    {
        int cost = ApplySelectedItemManaCost(MedusaHeadManaCost);
        if (Mana < cost) return false;
        Mana -= cost;
        return true;
    }

    internal bool HasLineOfSightForMedusaHead(Vector3 origin, Vector3 targetCenter) =>
        HarpyCharmHasLineOfSight(origin, targetCenter);

    internal bool HasLineOfSightForStarlight(Vector3 origin, Vector3 targetCenter) =>
        HarpyCharmHasLineOfSight(origin, targetCenter);

    internal void NotifyCrystalSerpentShardsSpawned(int count)
    {
        if (count > 0)
            CrystalSerpentShardsSpawnedForTest += count;
    }

    internal void NotifyMedusaHeadVolley(int targetedCount, int decorativeCount)
    {
        MedusaHeadVolleysFiredForTest++;
        MedusaHeadRaysFiredForTest += targetedCount + decorativeCount;
        MedusaHeadTargetedRaysFiredForTest += targetedCount;
        MedusaHeadDecorativeRaysFiredForTest += decorativeCount;
    }
}
