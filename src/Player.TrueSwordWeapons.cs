using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 True Excalibur (674 / Projectile 983 + 982) and True Night's Edge
/// (675 / Projectile 972 + 973) shoot-every-use melee weapons:
/// - True Excalibur: useAnimation/useTime 18, autoReuse, noMelee, damage 72, KB 4.5,
///   shootSpeed 11; fires Projectile 983 (damage) and 982 (damage 0 visual copy) as
///   aiStyle 190 cones, 18-tick full spin, scale 1.2..2.2, penetrate 6.
///   The duplicate 982 visual is folded into TrueSwordSlashProjectile's layered draw.
/// - True Night's Edge: useAnimation/useTime 32, autoReuse, noMelee, damage 70, KB 4.75,
///   shootSpeed 14; fires Projectile 972 (full damage, 32-tick aiStyle 190 spin,
///   scale 1..1.2, penetrate 2) and Projectile 973 (Damage / 2 = 35, aiStyle 191 flying
///   spinning blade, penetrate 3, local immunity 10 ticks, timeLeft 90).
/// </summary>
public partial class Player
{
    public int TrueSwordSlashesSpawnedForTest { get; private set; }
    public int TrueNightsEdgeBladesSpawnedForTest { get; private set; }
    private int _trueSwordSpinCounter;

    public void ResetTrueSwordWeaponsForTest()
    {
        TrueSwordSlashesSpawnedForTest = 0;
        TrueNightsEdgeBladesSpawnedForTest = 0;
        _trueSwordSpinCounter = 0;
    }

    /// <summary>
    /// Melee projectile flask/magmaStone hook used by the aiStyle 190/191 projectiles
    /// (vanilla Projectile.StatusNPC uses the projectile branch for these hits).
    /// </summary>
    internal int ApplyMeleeProjectileEffects(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true,
            isDirectMelee: false, applyMagmaStone: true);

    private void FireTrueSwordWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        var selected = Inventory.SelectedItem;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        int fullDamage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        float knockback = ApplySelectedPrefixKnockback(selected?.Type?.KnockBack ??
            (itemId == "TrueExcalibur" ? 4.5f : 4.75f));
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration;
        float itemScale = MeleeScaleMultiplier;
        int spin = _trueSwordSpinCounter++ % 2 == 0 ? 1 : -1;
        _swingDuration = _useCooldown;
        _swingTimer = _swingDuration;

        if (itemId == "TrueExcalibur")
        {
            // Player.cs 40745-40750: Projectile 983 (damage) + 982 (damage 0 visual),
            // both aiStyle 190, ai1 = itemAnimationMax (18), velocity (direction, 0).
            var slash = new TrueSwordSlashProjectile
            {
                Name = "TrueExcaliburSlash",
                OwnerPlayer = this,
                Damage = fullDamage,
                CritChance = critChance,
                Knockback = knockback,
                ArmorPenetration = armorPenetration,
                IsTrueExcalibur = true,
                MaxTargets = 6,
                DurationSeconds = 18f / 60f,
                SpinDirection = spin,
                AimDirection = forward,
                ItemScale = itemScale,
            };
            _main.AddChild(slash);
            slash.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
            TrueSwordSlashesSpawnedForTest++;
            return;
        }

        // True Night's Edge (Player.cs 40737-40742):
        // Projectile 972 full damage slash (32 ticks, penetrate 2) + Projectile 973
        // secondary spinning blade (Damage / 2 = 35, penetrate 3, timeLeft 90).
        var nightSlash = new TrueSwordSlashProjectile
        {
            Name = "TrueNightsEdgeSlash",
            OwnerPlayer = this,
            Damage = fullDamage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            IsTrueExcalibur = false,
            MaxTargets = 2,
            DurationSeconds = 32f / 60f,
            SpinDirection = spin,
            AimDirection = forward,
            ItemScale = itemScale,
        };
        _main.AddChild(nightSlash);
        nightSlash.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        TrueSwordSlashesSpawnedForTest++;

        var blade = new TrueNightsEdgeBladeProjectile
        {
            Name = "TrueNightsEdgeBlade",
            OwnerPlayer = this,
            Damage = Mathf.Max(1, fullDamage / 2),
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            AimDirection = forward,
            SpinDirection = spin,
            ItemScale = itemScale,
            DurationSeconds = 90f / 60f,
        };
        _main.AddChild(blade);
        blade.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        TrueNightsEdgeBladesSpawnedForTest++;
    }
}
