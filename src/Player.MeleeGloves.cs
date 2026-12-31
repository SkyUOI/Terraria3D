using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 melee glove / claw / magma accessories:
/// - Titan Glove (536): kbGlove (melee knockback x2) + meleeScaleGlove (melee hitbox x1.1).
/// - Power Glove (897): Titan + autoReuseGlove + meleeSpeed +0.12.
/// - Mechanical Glove (936): Power + meleeDamage +0.12.
/// - Fire Gauntlet (1343): Mechanical + magmaStone (melee hits inflict Hellfire/OnFire3).
/// - Feral Claws (211): autoReuseGlove + meleeSpeed +0.12.
/// - Berserker's Glove (3992): kbGlove + autoReuseGlove + meleeScaleGlove + meleeSpeed +0.12
///   + defense 8 (aggro +400 is not modeled by the 3D NPC targeting).
/// - Magma Stone (1322): magmaStone (same Hellfire proc as Fire Gauntlet).
/// Melee speed/damage/defense bonuses are data-driven ItemType fields already present in
/// items.json; this partial owns the non-stat flags, held-use, hitbox scale, knockback and proc.
/// </summary>
public partial class Player
{
    public const float MeleeGloveScaleMultiplier = 1.1f;
    public const float MeleeGloveKnockbackMultiplier = 2f;

    public int MagmaStoneDirectRollOverrideForTest { get; set; } = -1;
    public int MagmaStoneProjectileRollOverrideForTest { get; set; } = -1;
    public int MagmaStoneProcsForTest { get; private set; }
    public string MagmaStoneLastBuffIdForTest { get; private set; } = string.Empty;
    public float MagmaStoneLastSecondsForTest { get; private set; }

    public bool HasKbGlove =>
        Equipment.HasAccessory("TitanGlove") || Equipment.HasAccessory("PowerGlove") ||
        Equipment.HasAccessory("MechanicalGlove") || Equipment.HasAccessory("FireGauntlet") ||
        Equipment.HasAccessory("BerserkerGlove");

    public bool HasAutoReuseGlove =>
        Equipment.HasAccessory("PowerGlove") || Equipment.HasAccessory("MechanicalGlove") ||
        Equipment.HasAccessory("FireGauntlet") || Equipment.HasAccessory("FeralClaws") ||
        Equipment.HasAccessory("BerserkerGlove");

    public bool HasMeleeScaleGlove => HasKbGlove;

    public bool HasMagmaStone =>
        Equipment.HasAccessory("FireGauntlet") || Equipment.HasAccessory("MagmaStone");

    public float MeleeScaleMultiplier => HasMeleeScaleGlove ? MeleeGloveScaleMultiplier : 1f;

    /// <summary>Vanilla sItem.melee classification shared with meleeSpeed/glove rules.</summary>
    public bool SelectedItemIsMeleeWeapon
    {
        get
        {
            var selected = Inventory.SelectedItem;
            return selected != null && !selected.IsEmpty && selected.Type != null &&
                UsesMeleeSpeedBonus(selected.ItemId, selected.Type);
        }
    }

    private bool SelectedItemIsAutoswingSummon =>
        Inventory.SelectedItem is { IsEmpty: false, ItemId: { } id } &&
        id.EndsWith("Whip", StringComparison.Ordinal);

    /// <summary>
    /// Vanilla TryAllowingItemReuse autoReuseGlove: melee items except Flying Knife (3030),
    /// plus summoner weapons that scale with attack speed (whips).
    /// </summary>
    public bool SelectedItemGloveAutoswingEligible =>
        (SelectedItemIsMeleeWeapon && Inventory.SelectedItem?.ItemId != "FlyingKnife") ||
        SelectedItemIsAutoswingSummon;

    public float SelectedItemKnockbackForTest(float baseKnockback) =>
        ApplySelectedPrefixKnockback(baseKnockback);

    public int ComputeMeleeDamageForTest(int baseDamage) => ComputeMeleeDamage(baseDamage);

    /// <summary>
    /// Deterministic direct-melee hit hook (same flask + magmaStone path as real melee hits).
    /// </summary>
    public int ApplyMeleeHitEffectsForTest(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true,
            isDirectMelee: true, applyMagmaStone: true);

    /// <summary>
    /// Deterministic melee-projectile hit hook (vanilla Projectile.StatusNPC magmaStone
    /// distribution differs from Player.StatusNPC direct melee).
    /// </summary>
    public int ApplyMeleeProjectileHitEffectsForTest(Entity target, int damage) =>
        ApplyFlaskImbueToEntity(target, damage, applyNaniteDamageBoost: true,
            isDirectMelee: false, applyMagmaStone: true);

    /// <summary>
    /// Vanilla Player.StatusNPC / Projectile.StatusNPC magmaStone: Fire Gauntlet melee
    /// hits inflict Hellfire (OnFire3).
    /// - Direct melee: Next(4)==0 -> 6s, else Next(2)==0 -> 4s, else 2s
    ///   (single 0..7 roll: 0-1 = 6s, 2-4 = 4s, 5-7 = 2s).
    /// - Melee projectile: Next(7)==0 -> 6s, else Next(3)==0 -> 2s, else 1s
    ///   (single 0..6 roll: 0 = 6s, 1-2 = 2s, 3-6 = 1s).
    /// </summary>
    internal void ApplyMagmaStoneMeleeProc(Entity target, bool projectile)
    {
        if (target == null || target.IsDead || !HasMagmaStone) return;
        float seconds;
        if (projectile)
        {
            int roll = MagmaStoneProjectileRollOverrideForTest >= 0
                ? MagmaStoneProjectileRollOverrideForTest
                : GD.RandRange(0, 6);
            seconds = roll == 0 ? 6f : roll <= 2 ? 2f : 1f;
        }
        else
        {
            int roll = MagmaStoneDirectRollOverrideForTest >= 0
                ? MagmaStoneDirectRollOverrideForTest
                : GD.RandRange(0, 7);
            seconds = roll <= 1 ? 6f : roll <= 4 ? 4f : 2f;
        }
        target.ApplyEntityDebuff("OnFire3", seconds);
        MagmaStoneProcsForTest++;
        MagmaStoneLastBuffIdForTest = "OnFire3";
        MagmaStoneLastSecondsForTest = seconds;
    }

    public void ResetMeleeGloveTestState()
    {
        MagmaStoneDirectRollOverrideForTest = -1;
        MagmaStoneProjectileRollOverrideForTest = -1;
        MagmaStoneProcsForTest = 0;
        MagmaStoneLastBuffIdForTest = string.Empty;
        MagmaStoneLastSecondsForTest = 0f;
    }
}
