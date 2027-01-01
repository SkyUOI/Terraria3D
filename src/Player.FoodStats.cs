using Godot;
using Terraria3D.entities;

namespace Terraria3D;

/// <summary>
/// Well Fed food-buff helper stats (vanilla Player.cs buffType 26/206/207):
/// minionKB += 0.5/0.75/1.0, pickSpeed -= 0.05/0.10/0.15 (clamped to 0.3), and the
/// Expert/Master natural-regeneration penalty lifted while any Well Fed tier is active.
/// </summary>
public partial class Player : CharacterBody3D, IDamageable
{
    public float MinionKnockbackBonus =>
        Buffs.GetCombinedEffects().MinionKnockbackBonus +
        (Equipment.SkyStoneActive ? 0.5f : 0f) +
        Equipment.MinionKnockbackBonus;

    /// <summary>
    /// Vanilla Player.pickSpeed multiplier: 1.0 base minus buff reductions (Mining potion
    /// 0.25, Well Fed 0.05/0.10/0.15), mining armor pieces (0.1 each) and chiselSpeed
    /// accessories (Ancient Chisel / Hand Of Creation 0.25 once), clamped to a 0.3 minimum.
    /// </summary>
    public float PickSpeedMultiplier => Mathf.Max(0.3f,
        1f - Buffs.GetCombinedEffects().PickSpeedReduction - Equipment.PickSpeedReduction -
        PermanentPickSpeedReduction);

    public float EquipmentPickSpeedReduction => Equipment.PickSpeedReduction;
    public bool HasChiselSpeedEquipment => Equipment.HasChiselSpeed;

    /// <summary>True when any Well Fed food buff tier is active (BuffID.Sets.IsWellFed 26/206/207).</summary>
    public bool HasWellFedBuff =>
        Buffs.HasBuff("WellFed1") || Buffs.HasBuff("WellFed2") || Buffs.HasBuff("WellFed3");

    /// <summary>
    /// Vanilla natural regen interval approximation: Expert/Master halves natural regeneration
    /// unless Well Fed is active (Player.cs: Main.expertMode &amp;&amp; !wellFed), so Well Fed removes
    /// the Expert regen penalty relative to the project's Classic 4.5s / Band 1.0s cadence.
    /// </summary>
    public float NaturalHealthRegenInterval
    {
        get
        {
            bool shinyStone = Equipment.HasAccessory("ShinyStone");
            float interval = Equipment.HasAccessory("BandOfRegeneration") ||
                Equipment.HasAccessory("CharmofMyths") ? 1.0f : 4.5f;
            if (shinyStone)
                interval /= ShinyStoneRegenMultiplier;
            if (_main?.IsExpertOrMaster == true && !HasWellFedBuff)
                interval *= shinyStone ? 4f / 3f : 2f;
            // Vanilla crimsonRegen adds +1 lifeRegenTime/tick (doubling accrual) and x1.5
            // regen points; the project's fixed-interval approximation divides by 3.
            if (Equipment.HasCrimsonSet)
                interval /= CrimsonHealthRegenIntervalFactor;
            return interval;
        }
    }

    public const float CrimsonHealthRegenIntervalFactor = 3f;
    public bool CrimsonRegenActive => Equipment.HasCrimsonSet;
}
