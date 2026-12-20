using Terraria3D.buffs;

namespace Terraria3D.content.vanilla.world;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Well Fed food buff stat values (Player.cs buffType 26, 206 and 207):
///   * Well Fed: +2 defense, +5% all damage, +2% all crits, +5% melee speed,
///     +0.5 minion knockback, +20% movement speed, -5% pickSpeed.
///   * Plenty Satisfied: +3 defense, +7.5% all damage, +3% all crits, +7.5% melee speed,
///     +0.75 minion knockback, +30% movement speed, -10% pickSpeed.
///   * Exquisitely Stuffed: +4 defense, +10% all damage, +4% all crits, +10% melee speed,
///     +1.0 minion knockback, +40% movement speed, -15% pickSpeed.
/// DamageMultiplier is the all-damage bonus; CritBonus feeds melee/ranged/magic crits;
/// MeleeSpeedBonus adds to MeleeSpeedMultiplier; MinionKnockbackBonus is applied to minion hits;
/// PickSpeedReduction maps to vanilla pickSpeed -= value (clamped at 0.3).
/// MeleeDamageBonus/MeleeCritBonus model vanilla melee-only buff 25 Tipsy (Main.debuff[25]).
/// </summary>
internal static class VanillaFoodBuffs
{
    public static void Apply(TerrariaMod mod)
    {
        // Buff 26 Well Fed: vanilla food items set buffTime per Item.DefaultToFood; 600s is the
        // fallback duration for direct ApplyBuff calls only.
        mod.ReplaceBuff("WellFed1", new BuffData(
            Name: "Well Fed",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f,
            Effects: new BuffEffect(
                DefenseBonus: 2,
                SpeedMultiplier: 0.20f,
                DamageMultiplier: 0.05f,
                CritBonus: 2,
                MeleeSpeedBonus: 0.05f,
                MinionKnockbackBonus: 0.5f,
                PickSpeedReduction: 0.05f),
            Group: "WellFed"));

        // Buff 206 Plenty Satisfied.
        mod.ReplaceBuff("WellFed2", new BuffData(
            Name: "Plenty Satisfied",
            Category: BuffCategory.Buff,
            DefaultDuration: 720f,
            Effects: new BuffEffect(
                DefenseBonus: 3,
                SpeedMultiplier: 0.30f,
                DamageMultiplier: 0.075f,
                CritBonus: 3,
                MeleeSpeedBonus: 0.075f,
                MinionKnockbackBonus: 0.75f,
                PickSpeedReduction: 0.10f),
            Group: "WellFed"));

        // Buff 207 Exquisitely Stuffed (WellFed3); default duration is only a direct-Apply fallback.
        mod.AddBuff("WellFed3", new BuffData(
            Name: "Exquisitely Stuffed",
            Category: BuffCategory.Buff,
            DefaultDuration: 900f,
            Effects: new BuffEffect(
                DefenseBonus: 4,
                SpeedMultiplier: 0.40f,
                DamageMultiplier: 0.10f,
                CritBonus: 4,
                MeleeSpeedBonus: 0.10f,
                MinionKnockbackBonus: 1.0f,
                PickSpeedReduction: 0.15f),
            Group: "WellFed"));

        // Buff 25 Tipsy (vanilla Player.cs buffType 25): defense -4, melee crit +2,
        // melee damage +10%, melee speed +10%; Main.debuff[25] marks it as a debuff.
        // Default 120s matches Ale (7200 ticks); Sake explicitly uses 14400 ticks = 240s.
        mod.AddBuff("Tipsy", new BuffData(
            Name: "Tipsy",
            Category: BuffCategory.Debuff,
            DefaultDuration: 120f,
            Effects: new BuffEffect(
                DefenseBonus: -4,
                MeleeDamageBonus: 0.10f,
                MeleeCritBonus: 2,
                MeleeSpeedBonus: 0.10f)));
    }
}
