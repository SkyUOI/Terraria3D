using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Friendly graveyard ambient critters: Maggot (NPC 606) and Rat (NPC 610).</summary>
internal static class VanillaGraveyardCritters
{
    public static void Register(TerrariaMod mod)
    {
        // NPC 606 Maggot: 5 HP, 0 DEF, 0 DMG, friendly critter, catch item 4363.
        mod.AddEntity("Maggot", new EntityType(
            DisplayName: "Maggot",
            Category: EntityCategory.Critter,
            BaseHealth: 5,
            Defense: 0,
            MoveSpeed: 0.65f,
            KnockbackResistance: 0f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Graveyard"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 5));

        // NPC 610 Rat: 5 HP, 0 DEF, 0 DMG, friendly critter, catch item 4375.
        mod.AddEntity("Rat", new EntityType(
            DisplayName: "Rat",
            Category: EntityCategory.Critter,
            BaseHealth: 5,
            Defense: 0,
            MoveSpeed: 1.15f,
            KnockbackResistance: 0f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Graveyard"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 5));
    }
}
