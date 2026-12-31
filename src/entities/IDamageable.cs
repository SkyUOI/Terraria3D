using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Interface for anything that can receive damage — the Player, enemies,
/// NPCs, and bosses. The damage system operates on this interface so it
/// never needs to know the concrete type.
/// </summary>
public interface IDamageable
{
    void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type);

    /// <summary>
    /// Vanilla player-weapon hit: critical strikes are applied after defense and the
    /// caller-provided damage is pre-crit / pre-defense raw weapon damage. Implementers
    /// that do not need this distinction fall back to a doubled critical amount.
    /// </summary>
    void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type,
        bool crit, bool rollDamageVariance = false, int armorPenetration = 0)
    {
        TakeDamage(crit ? amount * 2 : amount, knockbackDirection, knockbackForce, type);
    }

    Vector3 GlobalPosition { get; }
    bool IsDead { get; }
}
