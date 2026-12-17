using Terraria3D.entities;
using Terraria3D.entities.enemies;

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

        // Celestial Pillar faction enemies (all vanilla roster variants).
        foreach (var lunar in LunarEnemyCatalog.All)
        {
            mod.AddEntity(lunar.TypeId, new EntityType(
                DisplayName: lunar.DisplayName,
                Category: EntityCategory.Enemy,
                BaseHealth: lunar.BaseHealth,
                Defense: lunar.Defense,
                MoveSpeed: lunar.MoveSpeed,
                KnockbackResistance: lunar.KnockBackResistance,
                IsFlying: lunar.IsFlying,
                ContactDamage: lunar.ContactDamage,
                AggroRange: 45.0f,
                SpawnBiomes: [],
                MinSpawnDepth: 0,
                MaxSpawnDepth: 8400,
                MaxSpawnCount: System.Math.Max(4, lunar.MaxCount + 2)));
        }


        // Blood Moon fishing roster surfaced by FishingSystem while the Blood Moon is up.
        mod.AddEntity("ZombieMerman", new EntityType(
            DisplayName: "Zombie Merman",
            Category: EntityCategory.Enemy,
            BaseHealth: 400,
            Defense: 20,
            MoveSpeed: 4.0f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 40,
            AggroRange: 80.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 3));
        mod.AddEntity("EyeballFlyingFish", new EntityType(
            DisplayName: "Wandering Eye Fish",
            Category: EntityCategory.Enemy,
            BaseHealth: 300,
            Defense: 18,
            MoveSpeed: 4.8f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 35,
            AggroRange: 80.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 3));
        mod.AddEntity("BloodSquid", new EntityType(
            DisplayName: "Blood Squid",
            Category: EntityCategory.Enemy,
            BaseHealth: 750,
            Defense: 16,
            MoveSpeed: 6.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 60,
            AggroRange: 100.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 3));
        mod.AddEntity("GoblinShark", new EntityType(
            DisplayName: "Hemogoblin Shark",
            Category: EntityCategory.Enemy,
            BaseHealth: 5000,
            Defense: 30,
            MoveSpeed: 4.4f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 70,
            AggroRange: 100.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 2));
        mod.AddEntity("BloodEelHead", new EntityType(
            DisplayName: "Blood Eel",
            Category: EntityCategory.Enemy,
            BaseHealth: 6000,
            Defense: 0,
            MoveSpeed: 6.4f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 90,
            AggroRange: 100.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 2));
        mod.AddEntity("BloodNautilus", new EntityType(
            DisplayName: "Dreadnautilus",
            Category: EntityCategory.Boss,
            BaseHealth: 7000,
            Defense: 24,
            MoveSpeed: 7.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 55,
            AggroRange: 120.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 1));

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
