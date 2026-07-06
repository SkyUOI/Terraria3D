using System.Collections.Generic;
using Terraria3D;
using Terraria3D.entities;
using Terraria3D.entities.components;

namespace Terraria3D.modding.hooks;

/// <summary>
/// Mods create an instance of this class in Mod.Load() to receive
/// entity-related game events for ALL entities.
/// </summary>
public class GlobalEntity
{
    /// <summary>Called when an entity spawns, after its data is applied.</summary>
    public virtual void OnSpawn(Entity entity) { }

    /// <summary>
    /// Called when an entity takes damage, before the damage is applied.
    /// Return the (possibly modified) damage value.
    /// </summary>
    public virtual int ModifyDamage(Entity entity, int baseDamage, DamageType type) =>
        baseDamage;

    /// <summary>Called when an entity dies, before loot drops.</summary>
    public virtual void OnPreKill(Entity entity) { }

    /// <summary>Called when an entity dies, after loot drops.</summary>
    public virtual void OnKill(Entity entity) { }

    /// <summary>Called to modify the loot table entries before they are rolled.</summary>
    public virtual void ModifyLoot(Entity entity, List<LootEntry> loot) { }
}
