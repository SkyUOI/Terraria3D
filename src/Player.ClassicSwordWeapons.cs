using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 classic broadsword batch:
/// - Night's Edge (273): useAnimation/useTime 25, autoReuse, noMelee, shootsEveryUse:
///   two Projectile 972 aiStyle190 spins (40 damage, KB 4.5, penetrate 2, local -1):
///   first ai1=itemAnimationMax with spin +-1, second ai1=30 with ai0=+-0.1 aimed
///   along shootSpeed 5 px/tick and AI_190's 45 px forward offset / +0.4 scale ramp.
/// - Excalibur (368): useAnimation/useTime 20, autoReuse, noMelee, shootsEveryUse:
///   Projectile 982 gold aiStyle190 spin (72 damage, KB 4.5, scale 1..1.6, penetrate 3,
///   local immunity -1, ai1=itemAnimationMax).
/// - Classic broadsword timings (vanilla Item.cs useTime/useAnimation):
///   IronBroadsword 20/20, WoodenSword 20/20, Cutlass 16/16,
///   CopperBroadsword 20/21, SilverBroadsword 20/20, GoldBroadsword 18/18,
///   BreakerBlade 35/35 (Item 426, no autoReuse), SlapHand 20/20 (Item 3258),
///   TentacleSpike 21/21 (Item 5094, no autoReuse), HamBat 20/20 (Item 5096),
///   BatBat 40/40 (Item 5097, no autoReuse).
/// </summary>
public partial class Player
{
    public int NightsEdgeSlashesSpawnedForTest { get; private set; }
    public int ExcaliburSlashesSpawnedForTest { get; private set; }
    private int _classicSwordSpinCounter;

    public void ResetClassicSwordWeaponsForTest()
    {
        NightsEdgeSlashesSpawnedForTest = 0;
        ExcaliburSlashesSpawnedForTest = 0;
        _classicSwordSpinCounter = 0;
    }

    internal static bool TryGetClassicSwordTiming(string? itemId, out float useTimeTicks,
        out float useAnimationTicks)
    {
        (useTimeTicks, useAnimationTicks) = itemId switch
        {
            "IronBroadsword" => (20f, 20f),
            "WoodenSword" => (20f, 20f),
            "Cutlass" => (16f, 16f),
            "CopperBroadsword" => (20f, 21f),
            "SilverBroadsword" => (20f, 20f),
            "GoldBroadsword" => (18f, 18f),
            "BreakerBlade" => (35f, 35f),
            "SlapHand" => (20f, 20f),
            "TentacleSpike" => (21f, 21f),
            "HamBat" => (20f, 20f),
            "BatBat" => (40f, 40f),
            "NightsEdge" => (25f, 25f),
            "Excalibur" => (20f, 20f),
            _ => (0f, 0f),
        };
        return useTimeTicks > 0f;
    }

    internal void FireClassicSwordProjectile(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        float knockback = ApplySelectedPrefixKnockback(
            Inventory.SelectedItem?.Type?.KnockBack ?? 4.5f);
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration;
        float itemScale = MeleeScaleMultiplier;
        int spin = _classicSwordSpinCounter++ % 2 == 0 ? 1 : -1;
        float duration = Mathf.Max(1f / 60f, _swingDuration);

        if (itemId == "Excalibur")
        {
            var excalibur = new TrueSwordSlashProjectile
            {
                Name = "ExcaliburSlash",
                OwnerPlayer = this,
                Damage = damage,
                CritChance = critChance,
                Knockback = knockback,
                ArmorPenetration = armorPenetration,
                IsClassicExcalibur = true,
                MaxTargets = 3,
                DurationSeconds = duration,
                SpinDirection = spin,
                AimDirection = forward,
                ItemScale = itemScale,
            };
            _main.AddChild(excalibur);
            excalibur.GlobalPosition = center;
            ExcaliburSlashesSpawnedForTest++;
            return;
        }

        var first = new TrueSwordSlashProjectile
        {
            Name = "NightsEdgeSlash",
            OwnerPlayer = this,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            MaxTargets = 2,
            DurationSeconds = duration,
            SpinDirection = spin,
            SpinTurns = 1f,
            StartAngleOffsetRadians = Mathf.Pi,
            AimDirection = forward,
            ItemScale = itemScale,
        };
        _main.AddChild(first);
        first.GlobalPosition = center;
        NightsEdgeSlashesSpawnedForTest++;

        var second = new TrueSwordSlashProjectile
        {
            Name = "NightsEdgeForwardSlash",
            OwnerPlayer = this,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            MaxTargets = 2,
            DurationSeconds = 30f / 60f,
            SpinDirection = spin,
            SpinTurns = 0.1f,
            StartAngleOffsetRadians = 0.1f * Mathf.Pi,
            ForwardOffsetPx = 45f,
            ForwardOffsetScaleBonus = 0.4f,
            AimDirection = forward,
            ItemScale = itemScale,
        };
        _main.AddChild(second);
        second.GlobalPosition = center;
        NightsEdgeSlashesSpawnedForTest++;
    }
}
