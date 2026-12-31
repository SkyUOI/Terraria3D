using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 mana accessories:
/// - Mana Flower (555), Magnet Flower (4000), Arcane Flower (3991): manaFlower flag.
///   Mana Flower auto-uses a mana potion via QuickMana when a cast lacks mana
///   (CheckMana -> QuickMana) and all three subtract 0.08 from manaCost (data-driven
///   manaCostReduction in items.json). Arcane Flower also has aggro -400, +5 magic crit
///   and +5% magic damage; Magnet Flower also has manaMagnet.
/// - Celestial Magnet (2219), Celestial Emblem (2220), Celestial Cuffs (2221),
///   Magnet Flower (4000): manaMagnet flag; +300px (9.375m) mana-star grab range.
///   Celestial Emblem also grants +15% magic damage (data-driven).
/// - Magic Cuffs (1595), Celestial Cuffs (2221): magicCuffs flag; taking damage restores
///   mana equal to raw incoming damage before defense, capped at max mana.
/// </summary>
public partial class Player
{
    public int MagicCuffsManaRestoredForTest { get; private set; }

    public bool HasManaFlowerAccessory => Equipment.HasManaFlower;
    public bool HasManaMagnetAccessory => Equipment.HasManaMagnet;
    public bool HasMagicCuffsAccessory => Equipment.HasMagicCuffs;

    /// <summary>
    /// Vanilla Player.CheckMana: if current mana is insufficient and manaFlower is equipped,
    /// try QuickMana once, then test the cost again. Returns whether the cast can be paid.
    /// </summary>
    private bool EnsureManaAvailableForCast(int manaCost)
    {
        if (manaCost <= 0 || Mana >= manaCost) return true;
        if (Equipment.HasManaFlower)
            QuickMana();
        return Mana >= manaCost;
    }

    /// <summary>Vanilla Player.Hurt magicCuffs block: statMana += num (pre-defense damage), capped.</summary>
    internal void RestoreManaFromMagicCuffs(int incomingDamage)
    {
        if (incomingDamage <= 0 || !Equipment.HasMagicCuffs) return;
        int before = Mana;
        Mana = Math.Min(EffectiveMaxMana, Mana + incomingDamage);
        MagicCuffsManaRestoredForTest += Math.Max(0, Mana - before);
    }

    public bool EnsureManaAvailableForCastForTest(int manaCost) => EnsureManaAvailableForCast(manaCost);

    public void ResetManaAccessoriesTestState()
    {
        MagicCuffsManaRestoredForTest = 0;
    }
}
