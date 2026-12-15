using System.Collections.Generic;
using Terraria3D;
using Terraria3D.entities;

namespace Terraria3D.modding.hooks;

/// <summary>
/// Mods create an instance of this class in Mod.Load() to receive
/// item-related game events for ALL items. The modloader discovers
/// GlobalItem instances via reflection and subscribes them automatically.
/// </summary>
public class GlobalItem
{
    /// <summary>
    /// Called when an item's damage is being calculated, before defense
    /// reduction. Return the (possibly modified) damage value.
    /// </summary>
    public virtual int ModifyDamage(string itemId, int baseDamage, DamageType type) =>
        baseDamage;

    /// <summary>Called when a player hits an entity with an item.</summary>
    public virtual void OnHitEntity(
        string itemId, IDamageable target, int damage, DamageType type)
    { }

    /// <summary>
    /// Called when a player right-clicks with an item in hand.
    /// Return true if the event was handled (vanilla behavior is skipped).
    /// </summary>
    public virtual bool OnUseItem(string itemId, Player player) => false;

    /// <summary>Called each tick while the item is held in the hotbar.</summary>
    public virtual void OnHoldItem(string itemId, Player player, double delta) { }

    /// <summary>
    /// Called when the item's tooltip is being built. Add or modify lines.
    /// </summary>
    public virtual void ModifyTooltip(string itemId, List<string> tooltipLines) { }
}
