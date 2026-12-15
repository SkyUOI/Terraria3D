using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Overworld, evil-biome, celestial-pillar and Hardmode enemy definitions.</summary>
internal static class VanillaEnemyEntities
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("GreenSlime", new EntityType(
            DisplayName: "Green Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 50,
            Defense: 2,
            MoveSpeed: 1.5f,
            KnockbackResistance: 0.3f,
            IsFlying: false,
            ContactDamage: 7,
            AggroRange: 12.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 5));

        mod.AddEntity("BlueSlime", new EntityType(
            DisplayName: "Blue Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 75,
            Defense: 4,
            MoveSpeed: 1.7f,
            KnockbackResistance: 0.4f,
            IsFlying: false,
            ContactDamage: 10,
            AggroRange: 14.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        mod.AddEntity("DemonEye", new EntityType(
            DisplayName: "Demon Eye",
            Category: EntityCategory.Enemy,
            BaseHealth: 60,
            Defense: 2,
            MoveSpeed: 3.0f,
            KnockbackResistance: 0.2f,
            IsFlying: true,
            ContactDamage: 8,
            AggroRange: 20.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        mod.AddEntity("EaterOfSouls", new EntityType(
            DisplayName: "Eater of Souls",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 8,
            MoveSpeed: 3.4f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 22.0f,
            SpawnBiomes: ["Corruption"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        mod.AddEntity("Crimera", new EntityType(
            DisplayName: "Crimera",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 8,
            MoveSpeed: 3.4f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 22.0f,
            SpawnBiomes: ["Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        mod.AddEntity("SolarSolenian", new EntityType(
            DisplayName: "Solar Solenian",
            Category: EntityCategory.Enemy,
            BaseHealth: 800,
            Defense: 30,
            MoveSpeed: 4.8f,
            KnockbackResistance: 0.4f,
            IsFlying: true,
            ContactDamage: 90,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        mod.AddEntity("VortexRifleman", new EntityType(
            DisplayName: "Vortex Rifleman",
            Category: EntityCategory.Enemy,
            BaseHealth: 800,
            Defense: 40,
            MoveSpeed: 4.5f,
            KnockbackResistance: 0.4f,
            IsFlying: true,
            ContactDamage: 100,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        mod.AddEntity("NebulaBrain", new EntityType(
            DisplayName: "Nebula Brain",
            Category: EntityCategory.Enemy,
            BaseHealth: 1300,
            Defense: 20,
            MoveSpeed: 3.8f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 75,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        mod.AddEntity("StardustCellBig", new EntityType(
            DisplayName: "Stardust Cell",
            Category: EntityCategory.Enemy,
            BaseHealth: 300,
            Defense: 50,
            MoveSpeed: 5.5f,
            KnockbackResistance: 0.3f,
            IsFlying: true,
            ContactDamage: 120,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        mod.AddEntity("Wraith", new EntityType(
            DisplayName: "Wraith",
            Category: EntityCategory.Enemy,
            BaseHealth: 160,
            Defense: 16,
            MoveSpeed: 4.5f,
            KnockbackResistance: 0.7f,
            IsFlying: true,
            ContactDamage: 65,
            AggroRange: 30.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 2));

        mod.AddEntity("Zombie", new EntityType(
            DisplayName: "Zombie",
            Category: EntityCategory.Enemy,
            BaseHealth: 45,
            Defense: 6,
            MoveSpeed: 2.2f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 14,
            AggroRange: 18.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));
    }
}
