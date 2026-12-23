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

        // Vanilla NPC.SetDefaults(-4) Pinky (netID -4, Blue Slime netID 1 variant):
        // 150 HP, 5 defense, 5 damage, 0.6 spawn scale, rarity 2, value 10000.
        mod.AddEntity("Pinky", new EntityType(
            DisplayName: "Pinky",
            Category: EntityCategory.Enemy,
            BaseHealth: 150,
            Defense: 5,
            MoveSpeed: 1.7f,
            KnockbackResistance: 0.4f,
            IsFlying: false,
            ContactDamage: 5,
            AggroRange: 14.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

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

        // Pirate Invasion bestiary roster (NPC 212-216/252/662 and Flying Dutchman 491).
        foreach (var pirate in new (string Id, string Name, int Hp, int Def, int Dmg, float Speed, bool Flying, float Kb, float Aggro)[]
        {
            ("PirateDeckhand", "Pirate Deckhand", 300, 17, 35, 2.5f, false, 0.4f, 120f),
            ("PirateCorsair", "Pirate Corsair", 450, 22, 50, 3.0f, false, 0.2f, 120f),
            ("PirateDeadeye", "Pirate Deadeye", 225, 14, 30, 3.2f, false, 0.3f, 120f),
            ("PirateCrossbower", "Pirate Crossbower", 350, 20, 35, 3.0f, false, 0.35f, 120f),
            ("PirateCaptain", "Pirate Captain", 3000, 30, 70, 2.8f, false, 1.0f, 120f),
            ("Parrot", "Parrot", 100, 12, 80, 4.5f, true, 0.3f, 120f),
            ("PirateGhost", "Pirate's Curse", 500, 22, 75, 6.2f, true, 0.2f, 120f),
        })
        {
            mod.AddEntity(pirate.Id, new EntityType(
                DisplayName: pirate.Name,
                Category: EntityCategory.Enemy,
                BaseHealth: pirate.Hp,
                Defense: pirate.Def,
                MoveSpeed: pirate.Speed,
                KnockbackResistance: pirate.Kb,
                IsFlying: pirate.Flying,
                ContactDamage: pirate.Dmg,
                AggroRange: pirate.Aggro,
                SpawnBiomes: [],
                MinSpawnDepth: 0,
                MaxSpawnDepth: 8400,
                MaxSpawnCount: 99));
        }
        mod.AddEntity("PirateShip", new EntityType(
            DisplayName: "Flying Dutchman",
            Category: EntityCategory.Boss,
            BaseHealth: 50,
            Defense: 100,
            MoveSpeed: 6.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 0,
            AggroRange: 150.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 1));

        // Martian Madness bestiary roster (NPC 381-391, 399, 520 and Saucer 392/395).
        foreach (var martian in new (string Id, string Name, int Hp, int Def, int Dmg, float Speed, bool Flying, float Kb, float Aggro)[]
        {
            ("BrainScrambler", "Brain Scrambler", 350, 25, 50, 4.2f, false, 0.5f, 120f),
            ("RayGunner", "Ray Gunner", 350, 25, 50, 3.6f, false, 0.5f, 120f),
            ("MartianOfficer", "Martian Officer", 300, 50, 75, 3.4f, false, 0.5f, 120f),
            ("ForceBubble", "Bubble Shield", 1000, 20, 0, 0f, true, 1.0f, 120f),
            ("GrayGrunt", "Gray Grunt", 750, 30, 80, 3.2f, false, 1.0f, 120f),
            ("MartianEngineer", "Martian Engineer", 400, 34, 40, 3.5f, false, 0.4f, 120f),
            ("MartianTurret", "Tesla Turret", 200, 40, 10, 0f, false, 1.0f, 120f),
            ("MartianDrone", "Martian Drone", 300, 16, 60, 6.5f, true, 0.4f, 120f),
            ("GigaZapper", "Gigazapper", 600, 38, 75, 4.4f, false, 0.4f, 120f),
            ("ScutlixRider", "Scutlix Gunner", 350, 30, 65, 4.2f, false, 0.5f, 120f),
            ("Scutlix", "Scutlix", 600, 30, 85, 4.2f, false, 0.1f, 120f),
            ("MartianWalker", "Martian Walker", 2000, 40, 60, 2.2f, false, 1.0f, 120f),
            ("MartianProbe", "Martian Probe", 500, 5, 5, 5.6f, true, 1.0f, 120f),
        })
        {
            mod.AddEntity(martian.Id, new EntityType(
                DisplayName: martian.Name,
                Category: EntityCategory.Enemy,
                BaseHealth: martian.Hp,
                Defense: martian.Def,
                MoveSpeed: martian.Speed,
                KnockbackResistance: martian.Kb,
                IsFlying: martian.Flying,
                ContactDamage: martian.Dmg,
                AggroRange: martian.Aggro,
                SpawnBiomes: [],
                MinSpawnDepth: 0,
                MaxSpawnDepth: 8400,
                MaxSpawnCount: 99));
        }
        mod.AddEntity("MartianSaucer", new EntityType(
            DisplayName: "Martian Saucer",
            Category: EntityCategory.Boss,
            BaseHealth: 10000,
            Defense: 0,
            MoveSpeed: 6.0f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 80,
            AggroRange: 150.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 1));

    }
}
