using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Boss entity definitions for Classic, Hardmode and endgame encounters.</summary>
internal static class VanillaBossEntities
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("EyeOfCthulhu", new EntityType(
            DisplayName: "Eye of Cthulhu",
            Category: EntityCategory.Boss,
            BaseHealth: 2800,
            Defense: 12,
            MoveSpeed: 5.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 15,
            AggroRange: 64.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("KingSlime", new EntityType(
            DisplayName: "King Slime",
            Category: EntityCategory.Boss,
            BaseHealth: 2000,
            Defense: 10,
            MoveSpeed: 4.0f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 40,
            AggroRange: 56.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Skeletron", new EntityType(
            DisplayName: "Skeletron",
            Category: EntityCategory.Boss,
            BaseHealth: 4400,
            Defense: 10,
            MoveSpeed: 6.2f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 32,
            AggroRange: 72.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("WallOfFlesh", new EntityType(
            DisplayName: "Wall of Flesh",
            Category: EntityCategory.Boss,
            BaseHealth: 8000,
            Defense: 12,
            MoveSpeed: 4.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 50,
            AggroRange: 96.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        mod.AddEntity("MoonLord", new EntityType(
            DisplayName: "Moon Lord",
            Category: EntityCategory.Boss,
            BaseHealth: 50000,
            Defense: 70,
            MoveSpeed: 6.8f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 0,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        mod.AddEntity("EaterOfWorlds", new EntityType(
            DisplayName: "Eater of Worlds",
            Category: EntityCategory.Boss,
            BaseHealth: 10050,
            Defense: 2,
            MoveSpeed: 6.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 80.0f,
            SpawnBiomes: ["Forest", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 300,
            MaxSpawnCount: 1));

        foreach (var def in new[]
        {
            ("BrainOfCthulhu", "Brain of Cthulhu", 1250, 14, 30, 4.8f, true, 2.35f, 80f),
            ("QueenBee", "Queen Bee", 3400, 8, 30, 5.2f, true, 2.15f, 80f),
            ("Retinazer", "Retinazer", 20000, 10, 45, 5.3f, true, 1.9f, 90f),
            ("Spazmatism", "Spazmatism", 23000, 10, 50, 5.5f, true, 1.9f, 90f),
            ("TheDestroyer", "The Destroyer", 80000, 0, 70, 7.5f, true, 1.9f, 120f),
            ("SkeletronPrime", "Skeletron Prime", 28000, 24, 47, 5.6f, true, 2.0f, 100f),
            ("Plantera", "Plantera", 30000, 14, 50, 5.0f, true, 2.2f, 100f),
            ("Golem", "Golem", 15000, 26, 72, 3.6f, false, 2.6f, 100f),
            ("LunaticCultist", "Lunatic Cultist", 32000, 42, 50, 5.0f, true, 1.5f, 110f),
        })
        {
            mod.AddEntity(def.Item1, new EntityType(
                DisplayName: def.Item2,
                Category: EntityCategory.Boss,
                BaseHealth: def.Item3,
                Defense: def.Item4,
                MoveSpeed: def.Item6,
                KnockbackResistance: 1.0f,
                IsFlying: def.Item7,
                ContactDamage: def.Item5,
                AggroRange: def.Item9,
                SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
                MinSpawnDepth: 0,
                MaxSpawnDepth: 400,
                MaxSpawnCount: 1));
        }
        mod.AddEntity("DukeFishron", new EntityType(
            DisplayName: "Duke Fishron",
            Category: EntityCategory.Boss,
            BaseHealth: 60000,
            Defense: 50,
            MoveSpeed: 7.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 100,
            AggroRange: 110.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow", "Ocean"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("EmpressOfLight", new EntityType(
            DisplayName: "Empress of Light",
            Category: EntityCategory.Boss,
            BaseHealth: 70000,
            Defense: 50,
            MoveSpeed: 6.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 80,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("QueenSlime", new EntityType(
            DisplayName: "Queen Slime",
            Category: EntityCategory.Boss,
            BaseHealth: 18000,
            Defense: 26,
            MoveSpeed: 5.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 60,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("QueenSlimeMinionBlue", new EntityType(
            DisplayName: "Crystal Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 150,
            Defense: 35,
            MoveSpeed: 4.5f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 40,
            AggroRange: 80.0f,
            SpawnBiomes: ["Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 99));
        mod.AddEntity("QueenSlimeMinionPink", new EntityType(
            DisplayName: "Bouncy Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 150,
            Defense: 35,
            MoveSpeed: 5.5f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 40,
            AggroRange: 80.0f,
            SpawnBiomes: ["Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 99));
        mod.AddEntity("QueenSlimeMinionPurple", new EntityType(
            DisplayName: "Heavenly Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 120,
            Defense: 30,
            MoveSpeed: 6.0f,
            KnockbackResistance: 0.8f,
            IsFlying: true,
            ContactDamage: 50,
            AggroRange: 80.0f,
            SpawnBiomes: ["Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 99));
        mod.AddEntity("Betsy", new EntityType(
            DisplayName: "Betsy",
            Category: EntityCategory.Boss,
            BaseHealth: 50000,
            Defense: 38,
            MoveSpeed: 14.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 80,
            AggroRange: 150.0f,
            SpawnBiomes: ["Snow", "Forest", "Desert", "Jungle", "Corruption", "Crimson", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("DarkMage", new EntityType(
            DisplayName: "Dark Mage",
            Category: EntityCategory.Boss,
            BaseHealth: 800,
            Defense: 18,
            MoveSpeed: 4.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 40,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Snow", "Desert", "Jungle", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("DarkMageT3", new EntityType(
            DisplayName: "Dark Mage T3",
            Category: EntityCategory.Boss,
            BaseHealth: 4000,
            Defense: 38,
            MoveSpeed: 4.4f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 90,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Snow", "Desert", "Jungle", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("OgreT3", new EntityType(
            DisplayName: "Ogre T3",
            Category: EntityCategory.Boss,
            BaseHealth: 13000,
            Defense: 40,
            MoveSpeed: 3.4f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 90,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Snow", "Desert", "Jungle", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("Ogre", new EntityType(
            DisplayName: "Ogre",
            Category: EntityCategory.Boss,
            BaseHealth: 5000,
            Defense: 34,
            MoveSpeed: 3.2f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 70,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Snow", "Desert", "Jungle", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("Deerclops", new EntityType(
            DisplayName: "Deerclops",
            Category: EntityCategory.Boss,
            BaseHealth: 7000,
            Defense: 10,
            MoveSpeed: 5.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 20,
            AggroRange: 120.0f,
            SpawnBiomes: ["Snow", "Forest", "Desert", "Jungle", "Corruption", "Crimson", "Hallow"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
        mod.AddEntity("Creeper", new EntityType(
            DisplayName: "Creeper",
            Category: EntityCategory.Enemy,
            BaseHealth: 100,
            Defense: 10,
            MoveSpeed: 3.5f,
            KnockbackResistance: 0.8f,
            IsFlying: true,
            ContactDamage: 20,
            AggroRange: 80f,
            SpawnBiomes: ["Forest", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 99));
        // Vanilla NPC 68: lethal pre-Skeletron Dungeon sentry (9999 HP / defense / damage).
        mod.AddEntity("DungeonGuardian", new EntityType(
            DisplayName: "Dungeon Guardian",
            Category: EntityCategory.Boss,
            BaseHealth: 9999,
            Defense: 9999,
            MoveSpeed: 15.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 9999,
            AggroRange: 180.0f,
            SpawnBiomes: ["Dungeon"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 4));
    }
}
