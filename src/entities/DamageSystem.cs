using System;
using Godot;

namespace Terraria3D.entities;

/// <summary>Damage classification. Mirrors classic Terraria damage types.</summary>
public enum DamageType
{
    Melee,
    Ranged,
    Magic,
    Summon,
    Fall,
    Lava,
    Contact,
    Cold,
}

/// <summary>
/// Vanilla Terraria 1.4.6.2 damage math (Main.CalculateDamageNPCsTake,
/// Main.CalculateDamagePlayersTake, NPC.StrikeNPC, Player.Hurt, NPC.checkArmorPenetration).
/// </summary>
public static class DamageCalculator
{
    /// <summary>
    /// Vanilla Main.CalculateDamageNPCsTake: NPCs always use 0.5 defense effectiveness.
    /// </summary>
    public static double CalculateDamageNpcsTake(int damage, int defense) =>
        Math.Max(1.0, damage - defense * 0.5);

    /// <summary>
    /// Vanilla Main.CalculateDamagePlayersTake: players use 0.5/0.75/1.0 defense
    /// effectiveness in Classic/Expert/Master (PVP always uses 0.5).
    /// </summary>
    public static double CalculateDamagePlayersTake(int damage, int defense, string? difficulty, bool pvp = false)
    {
        double num = damage - defense * 0.5;
        if (!pvp)
        {
            if (difficulty is "Master" or "Legendary") num = damage - defense;
            else if (difficulty is "Expert") num = damage - defense * 0.75;
        }
        return Math.Max(1.0, num);
    }

    /// <summary>Vanilla NPC.checkArmorPenetration: returns the bonus added to damage.</summary>
    public static int CheckArmorPenetration(int defense, int armorPenetration)
    {
        if (armorPenetration <= 0 || defense <= 0) return 0;
        return armorPenetration > defense ? defense / 2 : armorPenetration / 2;
    }

    /// <summary>
    /// Vanilla NPC.StrikeNPC_Inner: defense is applied before the critical strike
    /// multiplier, and armor penetration is added to incoming damage first.
    /// </summary>
    public static int CalculateNpcHit(int baseDamage, int defense, bool crit = false, int armorPenetration = 0)
    {
        int dmg = baseDamage + CheckArmorPenetration(defense, armorPenetration);
        double num = CalculateDamageNpcsTake(dmg, defense) * (crit ? 2.0 : 1.0);
        return (int)Math.Max(1.0, num);
    }

    /// <summary>
    /// Vanilla Player.Hurt: difficulty-scaled defense, then endurance, then a floor of 1.
    /// </summary>
    public static int CalculatePlayerHit(int damage, int defense, string? difficulty, float endurance, bool pvp = false)
    {
        double num2 = CalculateDamagePlayersTake(damage, defense, difficulty, pvp);
        num2 = (int)((1f - endurance) * num2);
        if (num2 < 1.0) num2 = 1.0;
        return (int)num2;
    }

    /// <summary>
    /// Classic Terraria defense formula: net damage = max(1, raw - defense * 0.5).
    /// Kept for callers that use the raw NPC damage helper directly.
    /// </summary>
    public static int Calculate(int baseDamage, DamageType _type, int defense, float _knockbackResistance) =>
        (int)CalculateDamageNpcsTake(baseDamage, defense);

    /// <summary>Knockback force after resistance.</summary>
    public static float Knockback(float baseForce, float resistance)
    {
        return baseForce * (1.0f - resistance);
    }

    /// <summary>
    /// Vanilla projectile crit roll: rolled per target hit (Projectile.Damage_PVE_Inner)
    /// unless already forced by a special effect/tag.
    /// </summary>
    public static bool RollHitCrit(bool forcedCrit, int critChance) =>
        forcedCrit || (critChance > 0 && GD.RandRange(1, 100) <= critChance);
}
