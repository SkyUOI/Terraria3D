using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 bow batch: SpecialBowCatalog stats for 25 non-channel bows
/// (WoodenBow 39, AshWoodBow 5282, BeesKnees 2888, BorealWoodBow 2747,
/// CopperBow 3504, DemonBow 44, EbonwoodBow 655, GoldBow 3516, HellwingBow 3019,
/// IceBow 725, IronBow 99, LeadBow 3492, PalmWoodBow 2515, PearlwoodBow 661,
/// PlatinumBow 3480, RichMahoganyBow 658, ShadewoodBow 923, ShadowFlameBow 3052,
/// SilverBow 3510, TendonBow 796, TinBow 3498, TungstenBow 3486,
/// DaedalusStormbow 3029, ChlorophyteShotbow 1229, BloodRainBow 4381).
/// Consumes any Arrow ammo from Ammo slots then main inventory and spawns
/// SpecialArrowProjectile with special bow patterns. Phantasm (3540 channel)
/// and dedicated Tsunami/Eventide/DD2/Pulse bows remain on their own paths.
/// </summary>
public partial class Player
{
    public int SpecialArrowProjectilesSpawned { get; private set; }
    public int SpecialArrowAmmoConsumed { get; private set; }
    public int SpecialBowUses { get; private set; }

    internal bool TryUseVanillaSpecialArrowBow(string itemId)
    {
        if (!SpecialBowCatalog.TryGet(itemId, out var def)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;

        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;

        if (!TryConsumeSpecialArrowAmmo(out var ammo))
            return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected.PrefixId);
        int ammoProjectileId = ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : SpecialBowCatalog.WoodenArrowProjectileId;
        int projectileId = ResolveSpecialBowProjectile(def, ammoProjectileId);
        // Vanilla PickAmmo applies bow-specific projectile overrides first, then
        // hasMoltenQuiver converts only a remaining WoodenArrow (Projectile 1)
        // into FlamingArrow (Projectile 2) with +2 ammo damage.
        int ammoDamage = ammo.Damage;
        if (Equipment.HasSharpBarb)
            ammoDamage += 1;
        if (Equipment.HasMoltenQuiver &&
            projectileId == SpecialBowCatalog.WoodenArrowProjectileId)
        {
            projectileId = SpecialArrowCatalog.FlamingArrowProjectileId;
            ammoDamage += 2;
        }
        int arrowDamage = ComputeArrowDamageFromParts(itemBaseDamage, ammoDamage);
        bool magicQuiver = Equipment.HasMagicQuiver;
        float knockback = def.Knockback * (prefix?.KnockbackMult ?? 1f) *
            (magicQuiver ? 1.1f : 1f) + ammo.Knockback;
        int critChance = RangedCritChance +
            Math.Max(selected.Type.CritBonus, def.CritBonus) + SelectedItemPrefixCritBonus;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float speedPx = (def.ShootSpeedPxPerTick + ammo.ShootSpeedPxPerTick) * shootSpeedMult;
        if (magicQuiver)
            speedPx *= 1.1f;
        if (Buffs.HasBuff("Archery") && speedPx < 20f)
        {
            speedPx *= ArrowSpeedMultiplier;
            if (speedPx > 20f) speedPx = 20f;
        }

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;

        var spec = SpecialArrowCatalog.GetProjectileSpec(projectileId);
        // MagicQuiver raises arrow extraUpdates to 1 when it was 0; velocity must
        // convert using the resulting MaxUpdates (two physics substeps per tick).
        int effectiveMaxUpdates = Math.Max(spec.MaxUpdates, magicQuiver ? 2 : 1);
        float speedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
            speedPx, effectiveMaxUpdates);
        float spreadScale = SpecialRangedWeaponCatalog.SpreadWorldPerPxTick(effectiveMaxUpdates);

        switch (def.Kind)
        {
            case SpecialBowKind.Hellwing:
                {
                    // Projectile 485 (when ammo projectile is 1): initial velocity
                    // rotated ±0.19635 rad, steering target ±0.3927 rad.
                    float initialAngle = (float)GD.RandRange(
                        -SpecialBowCatalog.HellwingInitialSpreadHalfRadians,
                        SpecialBowCatalog.HellwingInitialSpreadHalfRadians);
                    Vector3 initialVelocity = (forward * speedWorld).Rotated(up, initialAngle);
                    var arrow = SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage,
                        critChance, knockback, initialVelocity, origin);
                    if (projectileId == SpecialBowCatalog.HellwingProjectileId)
                    {
                        float steerAngle = (float)GD.RandRange(
                            -SpecialBowCatalog.HellwingSteerSpreadHalfRadians,
                            SpecialBowCatalog.HellwingSteerSpreadHalfRadians);
                        arrow.SteeringTargetVelocity =
                            (forward * speedWorld).Rotated(up, steerAngle);
                    }
                    break;
                }
            case SpecialBowKind.ShadowFlame:
                {
                    Vector3 velocity = forward * speedWorld;
                    SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage, critChance,
                        knockback, velocity, origin);
                    break;
                }
            case SpecialBowKind.DaedalusStormbow:
                {
                    int count = SpecialBowCatalog.StormbowBaseCount;
                    bool piercing = false;
                    foreach (float pierceId in SpecialBowCatalog.StormbowPiercingProjectileIds)
                    {
                        if ((int)pierceId == projectileId)
                        {
                            piercing = true;
                            break;
                        }
                    }
                    if (piercing)
                    {
                        if (GD.Randf() < SpecialBowCatalog.StormbowPiercingReduceChance)
                            count--;
                    }
                    else if (GD.Randf() < SpecialBowCatalog.StormbowExtraChance)
                    {
                        count++;
                    }
                    Vector3 target = _camera3D.GlobalPosition + forward * 16f;
                    for (int k = 0; k < count; k++)
                    {
                        float lateral = (float)GD.RandRange(
                            -SpecialBowCatalog.StormbowSpawnLateralPx -
                            SpecialBowCatalog.StormbowSpawnExtraLateralPx,
                            SpecialBowCatalog.StormbowSpawnLateralPx +
                            SpecialBowCatalog.StormbowSpawnExtraLateralPx) *
                            SpecialArrowCatalog.WorldUnitsPerPixel;
                        float depth = (float)GD.RandRange(-50, 50) *
                            SpecialArrowCatalog.WorldUnitsPerPixel;
                        float above = (SpecialBowCatalog.StormbowSpawnAbovePx +
                            SpecialBowCatalog.StormbowSpawnStepAbovePx * k) *
                            SpecialArrowCatalog.WorldUnitsPerPixel;
                        Vector3 spawnPos = target + right * lateral + forward * depth +
                            Vector3.Up * above;
                        Vector3 toTarget = target - spawnPos;
                        if (toTarget.LengthSquared() < 0.0001f) toTarget = Vector3.Down;
                        Vector3 velocity = toTarget.Normalized() * speedWorld;
                        velocity = SpreadVelocityPlanar(velocity, right, up,
                            SpecialBowCatalog.StormbowSpreadRange,
                            SpecialBowCatalog.StormbowSpreadFactor, spreadScale);
                        float speedFactor = (float)GD.RandRange(
                            SpecialBowCatalog.StormbowMinSpeedPercent,
                            SpecialBowCatalog.StormbowMaxSpeedPercent) / 100f;
                        Vector3 rightComp = right * velocity.Dot(right);
                        velocity = velocity - rightComp + rightComp * speedFactor;
                        SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage, critChance,
                            knockback, velocity, spawnPos);
                    }
                    break;
                }
            case SpecialBowKind.BloodRainBow:
                {
                    int count = GD.RandRange(SpecialBowCatalog.BloodRainSpawnMinCount,
                        SpecialBowCatalog.BloodRainSpawnMaxCount);
                    if (GD.Randf() < SpecialBowCatalog.BloodRainExtraChance)
                        count++;
                    Vector3 target = _camera3D.GlobalPosition + forward * 16f;
                    for (int k = 0; k < count; k++)
                    {
                        float lateral = (float)GD.RandRange(
                            -(SpecialBowCatalog.BloodRainSpawnLateralPx +
                              SpecialBowCatalog.BloodRainSpawnExtraLateralPx),
                            SpecialBowCatalog.BloodRainSpawnLateralPx +
                            SpecialBowCatalog.BloodRainSpawnExtraLateralPx) *
                            SpecialArrowCatalog.WorldUnitsPerPixel;
                        float above = (SpecialBowCatalog.BloodRainSpawnAbovePx +
                            GD.Randf() * SpecialBowCatalog.BloodRainSpawnStepAbovePx) *
                            SpecialArrowCatalog.WorldUnitsPerPixel;
                        Vector3 spawnPos = target + right * lateral + Vector3.Up * above;
                        Vector3 toTarget = target - spawnPos;
                        if (toTarget.LengthSquared() < 0.0001f) toTarget = Vector3.Down;
                        Vector3 velocity = toTarget.Normalized() * speedWorld;
                        float dx = GD.RandRange(-SpecialBowCatalog.BloodRainSpreadRangeX,
                            SpecialBowCatalog.BloodRainSpreadRangeX) *
                            SpecialBowCatalog.BloodRainSpreadFactor;
                        float dy = GD.RandRange(-SpecialBowCatalog.BloodRainSpreadRangeY,
                            SpecialBowCatalog.BloodRainSpreadRangeY) *
                            SpecialBowCatalog.BloodRainSpreadFactor;
                        velocity += right * (dx * spreadScale) + up * (dy * spreadScale);
                        float speedFactor = (float)GD.RandRange(
                            SpecialBowCatalog.BloodRainMinSpeedPercent,
                            SpecialBowCatalog.BloodRainMaxSpeedPercent) / 100f;
                        Vector3 rightComp = right * velocity.Dot(right);
                        velocity = velocity - rightComp + rightComp * speedFactor;
                        SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage, critChance,
                            knockback, velocity, spawnPos);
                    }
                    break;
                }
            case SpecialBowKind.ChlorophyteShotbow:
                {
                    int count = SpecialBowCatalog.ChlorophyteShotbowBaseCount;
                    if (GD.Randf() < SpecialBowCatalog.ChlorophyteShotbowExtraChance)
                        count++;
                    Vector3 velocity = forward * speedWorld;
                    for (int i = 0; i < count; i++)
                    {
                        if (i > 0)
                        {
                            velocity = SpreadVelocityPlanar(velocity, right, up,
                                SpecialBowCatalog.ChlorophyteShotbowSpreadRange,
                                SpecialBowCatalog.ChlorophyteShotbowSpreadFactor, spreadScale);
                        }
                        SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage, critChance,
                            knockback, velocity, origin);
                    }
                    break;
                }
            default:
                {
                    SpawnSpecialArrowProjectile(projectileId, itemId, arrowDamage, critChance,
                        knockback, forward * speedWorld, origin);
                    break;
                }
        }
        SpecialBowUses++;
        PlayItemUseOrBow(selected);
        return true;
    }

    private static int ResolveSpecialBowProjectile(SpecialBowDefinition def, int ammoProjectileId)
    {
        if (def.ForcedProjectileId > 0) return def.ForcedProjectileId;
        if (def.Kind == SpecialBowKind.Hellwing &&
            ammoProjectileId == SpecialBowCatalog.WoodenArrowProjectileId)
            return SpecialBowCatalog.HellwingProjectileId;
        // Player.cs PickAmmo line 44710: Bees Knees converts Wooden Arrow (Projectile 1)
        // into Projectile 469; other arrow types keep their own projectile.
        if (def.ItemId == "BeesKnees" &&
            ammoProjectileId == SpecialBowCatalog.WoodenArrowProjectileId)
            return SpecialArrowCatalog.BeesKneesProjectileId;
        return ammoProjectileId;
    }

    internal SpecialArrowProjectile SpawnSpecialArrowProjectile(int projectileId,
        string sourceItemId, int damage, int critChance, float knockback, Vector3 velocity,
        Vector3 origin)
    {
        var arrow = SpecialArrowProjectile.Create(projectileId, this, sourceItemId, damage,
            knockback, velocity, critChance, SelectedItemPrefixArmorPenetration);
        _main!.AddChild(arrow);
        arrow.GlobalPosition = origin;
        arrow.HallowStarTriggerY = null;
        // Projectile.Update: magicQuiver raises extraUpdates to 1 for arrows
        // whose native extraUpdates is below 1.
        if (Equipment.HasMagicQuiver && arrow.IsVanillaArrowProjectile &&
            arrow.ExtraUpdates < 1)
            arrow.ExtraUpdates = 1;
        SpecialArrowProjectilesSpawned++;
        return arrow;
    }

    private bool TryConsumeSpecialArrowAmmo(out SpecialRangedAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        SpecialRangedAmmoInfo? found = null;
        for (int i = 0; i < Inventory.Ammo.Length && stack == null; i++)
        {
            var candidate = Inventory.Ammo[i];
            if (candidate.IsEmpty) continue;
            if (SpecialRangedWeaponCatalog.TryGetAmmo(candidate.ItemId, out var info) &&
                info.Kind == "arrow")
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
                info.Kind == "arrow")
            {
                stack = candidate;
                found = info;
            }
        }
        if (stack == null || found == null) return false;
        ammo = found;
        float saveChance = Mathf.Clamp(Equipment.GetAmmoSaveChanceForAmmo("arrow"), 0f, 1f);
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        if (!saved && found.Consumable)
        {
            stack.Amount--;
            if (stack.Amount <= 0)
                stack.Clear();
            SpecialArrowAmmoConsumed++;
        }
        return true;
    }

    /// <summary>Rendered showcase helper: spawn an arrow projectile directly in 3D.</summary>
    public SpecialArrowProjectile SpawnSpecialArrowProjectileForShowcase(int projectileId,
        Vector3 origin, Vector3 velocity, int damage = 30) =>
        SpawnSpecialArrowProjectile(projectileId, "WoodenBow", damage, 0, 3.5f,
            velocity, origin);
}
