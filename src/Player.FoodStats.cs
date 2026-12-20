using Godot;
using Terraria3D.entities;

namespace Terraria3D;

/// <summary>
/// Well Fed food-buff helper stats (vanilla Player.cs buffType 26/206/207):
/// minionKB += 0.5/0.75/1.0 and pickSpeed -= 0.05/0.10/0.15 (clamped to 0.3).
/// Added as a partial class so the owner-claimed Player.cs WIP is not modified.
/// </summary>
public partial class Player : CharacterBody3D, IDamageable
{
    public float MinionKnockbackBonus => Buffs.GetCombinedEffects().MinionKnockbackBonus;

    /// <summary>Vanilla pickSpeed multiplier (1.0 base; Well Fed reduces by 5/10/15%, min 0.3).</summary>
    public float PickSpeedMultiplier => Mathf.Max(0.3f, 1f - Buffs.GetCombinedEffects().PickSpeedReduction);
}
