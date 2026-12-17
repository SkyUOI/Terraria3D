using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Goblin Army enemy definitions and the Goblin Tinkerer town NPC.</summary>
internal static class VanillaGoblinEntities
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("GoblinPeon", new EntityType(
            DisplayName: "Goblin Peon",
            Category: EntityCategory.Enemy,
            BaseHealth: 60,
            Defense: 4,
            MoveSpeed: 2.6f,
            KnockbackResistance: 0.35f,
            IsFlying: false,
            ContactDamage: 12,
            AggroRange: 26.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        mod.AddEntity("GoblinThief", new EntityType(
            DisplayName: "Goblin Thief",
            Category: EntityCategory.Enemy,
            BaseHealth: 80,
            Defense: 6,
            MoveSpeed: 3.2f,
            KnockbackResistance: 0.3f,
            IsFlying: false,
            ContactDamage: 20,
            AggroRange: 26.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        mod.AddEntity("GoblinWarrior", new EntityType(
            DisplayName: "Goblin Warrior",
            Category: EntityCategory.Enemy,
            BaseHealth: 110,
            Defense: 8,
            MoveSpeed: 2.4f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 25,
            AggroRange: 28.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        mod.AddEntity("GoblinArcher", new EntityType(
            DisplayName: "Goblin Archer",
            Category: EntityCategory.Enemy,
            BaseHealth: 80,
            Defense: 6,
            MoveSpeed: 2.2f,
            KnockbackResistance: 0.35f,
            IsFlying: false,
            ContactDamage: 20,
            AggroRange: 30.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        mod.AddEntity("GoblinSorcerer", new EntityType(
            DisplayName: "Goblin Sorcerer",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 2,
            MoveSpeed: 1.8f,
            KnockbackResistance: 0.3f,
            IsFlying: false,
            ContactDamage: 20,
            AggroRange: 30.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 2));

        mod.AddEntity("GoblinSummoner", new EntityType(
            DisplayName: "Goblin Summoner",
            Category: EntityCategory.Enemy,
            BaseHealth: 2000,
            Defense: 26,
            MoveSpeed: 2.2f,
            KnockbackResistance: 0.8f,
            IsFlying: false,
            ContactDamage: 80,
            AggroRange: 42.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("GoblinTinkerer", new EntityType(
            DisplayName: "Goblin Tinkerer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));
    }
}
