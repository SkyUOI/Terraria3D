using Terraria3D.buffs;

namespace Terraria3D.content.vanilla.world;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Well Fed food buff stat values (Player.cs buffType 26 and 206).
/// Applies their exact defense and movement-speed modifiers after VanillaBuffs registers them.
/// Damage, crit, melee-speed, minion-knockback and pick-speed bonuses are not represented by
/// the current BuffEffect record and remain documented parity gaps.
/// </summary>
internal static class VanillaFoodBuffs
{
    public static void Apply(TerrariaMod mod)
    {
        // Buff 26 Well Fed: +2 defense, moveSpeed += 0.20 (20% increased movement speed).
        mod.ReplaceBuff("WellFed1", new BuffData(
            Name: "Well Fed",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f,
            Effects: new BuffEffect(DefenseBonus: 2, SpeedMultiplier: 0.20f),
            Group: "WellFed"));

        // Buff 206 Plenty Satisfied: +3 defense, moveSpeed += 0.30 (30% increased movement speed).
        mod.ReplaceBuff("WellFed2", new BuffData(
            Name: "Plenty Satisfied",
            Category: BuffCategory.Buff,
            DefaultDuration: 720f,
            Effects: new BuffEffect(DefenseBonus: 3, SpeedMultiplier: 0.30f),
            Group: "WellFed"));
    }
}
