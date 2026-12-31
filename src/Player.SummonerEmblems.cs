using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 accessorized stat helpers:
/// - Hercules Beetle (1167) / Papyrus Scarab (1864) minionKB +2 each (stacking);
///   applied to minion hits and summon/whip weapon knockback.
/// - Aggro stat: Flesh Knuckles (3016), Berserker's Glove (3992), Hero Shield (3998)
///   +400; Putrid Scent (3015), Recon Scope (4005), Arcane Flower (3991),
///   Scout's Sling (6175), Stalker's Quiver (4006) -400 each.
/// </summary>
public partial class Player
{
    public int MinionKnockbackBonusFromEquipment => Equipment.MinionKnockbackBonus;
    public int AggroIncrease => Equipment.AggroIncrease;
    public int AggroOffset => Equipment.AggroOffset;

    /// <summary>Test hook mirroring AttackDispatch whip knockback (summon + minionKB).</summary>
    public float WhipKnockbackForTest(float baseKnockback) =>
        ApplySelectedPrefixKnockback(baseKnockback) + MinionKnockbackBonus;
}
