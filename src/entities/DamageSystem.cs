using System;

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
/// Centralised damage math so every damageable entity uses the same formula.
/// </summary>
public static class DamageCalculator
{
    /// <summary>
    /// Classic Terraria defense formula: net damage = max(1, raw - defense * 0.5).
    /// Knockback resistance only reduces knockback, never damage (so knockback-immune bosses still take damage).
    /// </summary>
    public static int Calculate(int baseDamage, DamageType _type, int defense, float _knockbackResistance)
    {
        float defenseFactor = defense * 0.5f;
        return Math.Max(1, (int)(baseDamage - defenseFactor));
    }

    /// <summary>Knockback force after resistance.</summary>
    public static float Knockback(float baseForce, float resistance)
    {
        return baseForce * (1.0f - resistance);
    }
}
