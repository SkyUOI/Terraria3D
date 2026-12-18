using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Remaining Dungeon variants, classic biome/rare enemies and visual variants of
/// zombies, skeletons and Demon Eyes. Health, defense, contact damage and knockback
/// follow vanilla NPC.SetDefaults for 1.4.8.5; speed/aggro are 3D adaptations.
/// </summary>
internal static class VanillaClassicVariantEnemies
{
    private static EntityType Enemy(
        string name, int health, int defense, int damage, float knockbackResistance,
        bool flying, float speed, float aggro, int maxCount, string[] biomes,
        int minDepth, int maxDepth) => new(
        DisplayName: name, Category: EntityCategory.Enemy, BaseHealth: health,
        Defense: defense, MoveSpeed: speed, KnockbackResistance: knockbackResistance,
        IsFlying: flying, ContactDamage: damage, AggroRange: aggro, SpawnBiomes: biomes,
        MinSpawnDepth: minDepth, MaxSpawnDepth: maxDepth, MaxSpawnCount: maxCount);

    private static readonly string[] SurfaceBiomes = ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"];
    private static readonly string[] CavernBiomes = ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"];

    public static void Register(TerrariaMod mod)
    {
        // Blue Armored Bones: 550 HP, 50 DEF, 45 DMG, 0.85 resistance.
        mod.AddEntity("BlueArmoredBonesNoPants", Enemy("Blue Armored Bones", 550, 50, 45, 0.85f, false, 2.0f, 26f, 2, ["Dungeon"], 6, 400));
        // Blue Armored Bones: 500 HP, 54 DEF, 85 DMG, 0.80 resistance.
        mod.AddEntity("BlueArmoredBonesSword", Enemy("Blue Armored Bones", 500, 54, 85, 0.80f, false, 2.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Hell Armored Bones: 500 HP, 54 DEF, 40 DMG, 0.80 resistance.
        mod.AddEntity("HellArmoredBonesMace", Enemy("Hell Armored Bones", 500, 54, 40, 0.80f, false, 2.2f, 26f, 2, ["Dungeon"], 6, 400));
        // Hell Armored Bones: 500 HP, 34 DEF, 75 DMG, 0.60 resistance.
        mod.AddEntity("HellArmoredBonesSword", Enemy("Hell Armored Bones", 500, 34, 75, 0.60f, false, 2.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Ragged Caster: 450 HP, 28 DEF, 35 DMG, 0.50 resistance.
        mod.AddEntity("RaggedCasterOpenCoat", Enemy("Ragged Caster", 450, 28, 35, 0.50f, false, 2.0f, 28f, 2, ["Dungeon"], 6, 400));
        // Necromancer: 450 HP, 24 DEF, 35 DMG, 0.50 resistance.
        mod.AddEntity("NecromancerArmored", Enemy("Necromancer", 450, 24, 35, 0.50f, false, 2.0f, 28f, 2, ["Dungeon"], 6, 400));
        // Corrupt Slime: 170 HP, 20 DEF, 55 DMG, 0.00 resistance.
        mod.AddEntity("CorruptSlime", Enemy("Corrupt Slime", 170, 20, 55, 0.00f, false, 1.8f, 18f, 2, ["Corruption"], 0, 200));
        // Arapaima: 200 HP, 30 DEF, 75 DMG, 0.00 resistance.
        mod.AddEntity("Arapaima", Enemy("Arapaima", 200, 30, 75, 0.00f, true, 3.0f, 24f, 3, ["Jungle"], 0, 400));
        // Tim: 200 HP, 4 DEF, 20 DMG, 0.40 resistance.
        mod.AddEntity("Tim", Enemy("Tim", 200, 4, 20, 0.40f, false, 2.0f, 26f, 1, CavernBiomes, 6, 400));
        // Lost Girl: 250 HP, 30 DEF, 10 DMG, 0.50 resistance.
        mod.AddEntity("LostGirl", Enemy("Lost Girl", 250, 30, 10, 0.50f, false, 1.5f, 20f, 1, CavernBiomes, 6, 400));
        // Nymph: 300 HP, 16 DEF, 35 DMG, 0.60 resistance.
        mod.AddEntity("Nymph", Enemy("Nymph", 300, 16, 35, 0.60f, false, 2.4f, 24f, 1, CavernBiomes, 6, 400));
        // Angry Nimbus: 300 HP, 24 DEF, 50 DMG, 0.70 resistance.
        mod.AddEntity("AngryNimbus", Enemy("Angry Nimbus", 300, 24, 50, 0.70f, true, 3.2f, 28f, 1, SurfaceBiomes, 0, 200));
        // Cochineal Beetle: 40 HP, 10 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("CochinealBeetle", Enemy("Cochineal Beetle", 40, 10, 20, 0.00f, false, 1.6f, 16f, 2, CavernBiomes, 6, 400));
        // Cyan Beetle: 40 HP, 10 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("CyanBeetle", Enemy("Cyan Beetle", 40, 10, 20, 0.00f, false, 1.6f, 16f, 2, CavernBiomes, 6, 400));
        // Lac Beetle: 40 HP, 10 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("LacBeetle", Enemy("Lac Beetle", 40, 10, 20, 0.00f, false, 1.6f, 16f, 2, CavernBiomes, 6, 400));
        // Hornet: 50 HP, 16 DEF, 22 DMG, 0.70 resistance.
        mod.AddEntity("HornetFatty", Enemy("Hornet", 50, 16, 22, 0.70f, true, 3.6f, 22f, 3, ["Jungle"], 6, 400));
        // Hornet: 42 HP, 12 DEF, 28 DMG, 0.40 resistance.
        mod.AddEntity("HornetHoney", Enemy("Hornet", 42, 12, 28, 0.40f, true, 3.6f, 22f, 3, ["Jungle"], 6, 400));
        // Hornet: 38 HP, 14 DEF, 30 DMG, 0.55 resistance.
        mod.AddEntity("HornetLeafy", Enemy("Hornet", 38, 14, 30, 0.55f, true, 3.6f, 22f, 3, ["Jungle"], 6, 400));
        // Hornet: 42 HP, 6 DEF, 32 DMG, 0.45 resistance.
        mod.AddEntity("HornetSpikey", Enemy("Hornet", 42, 6, 32, 0.45f, true, 3.8f, 24f, 3, ["Jungle"], 6, 400));
        // Hornet: 38 HP, 4 DEF, 34 DMG, 0.40 resistance.
        mod.AddEntity("HornetStingy", Enemy("Hornet", 38, 4, 34, 0.40f, true, 4.0f, 24f, 3, ["Jungle"], 6, 400));
        // Jungle Creeper: 400 HP, 28 DEF, 100 DMG, 0.75 resistance.
        mod.AddEntity("JungleCreeperWall", Enemy("Jungle Creeper", 400, 28, 100, 0.75f, true, 2.6f, 26f, 3, ["Jungle"], 6, 400));
        // Black Recluse: 350 HP, 40 DEF, 100 DMG, 0.75 resistance.
        mod.AddEntity("BlackRecluseWall", Enemy("Black Recluse", 350, 40, 100, 0.75f, true, 2.8f, 26f, 2, CavernBiomes, 6, 400));
        // Blood Feeder: 150 HP, 20 DEF, 50 DMG, 0.00 resistance.
        mod.AddEntity("BloodFeeder", Enemy("Blood Feeder", 150, 20, 50, 0.00f, true, 3.0f, 24f, 3, ["Crimson"], 6, 400));
        // Blood Jelly: 150 HP, 20 DEF, 75 DMG, 0.00 resistance.
        mod.AddEntity("BloodJelly", Enemy("Blood Jelly", 150, 20, 75, 0.00f, true, 2.4f, 24f, 2, ["Crimson"], 6, 400));
        // Lihzahrd: 400 HP, 30 DEF, 60 DMG, 1.00 resistance.
        mod.AddEntity("LihzahrdCrawler", Enemy("Lihzahrd", 400, 30, 60, 1.00f, false, 2.6f, 24f, 3, ["Temple"], 6, 400));
        // Bee: 10 HP, 2 DEF, 15 DMG, 0.50 resistance.
        mod.AddEntity("BeeSmall", Enemy("Bee", 10, 2, 15, 0.50f, true, 4.0f, 20f, 5, ["Jungle"], 6, 400));
        // Zombie: 40 HP, 5 DEF, 15 DMG, 0.50 resistance.
        mod.AddEntity("BaldZombie", Enemy("Zombie", 40, 5, 15, 0.50f, false, 2.4f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 38 HP, 4 DEF, 12 DMG, 0.40 resistance.
        mod.AddEntity("FemaleZombie", Enemy("Zombie", 38, 4, 12, 0.40f, false, 2.3f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 50 HP, 8 DEF, 16 DMG, 0.55 resistance.
        mod.AddEntity("PincushionZombie", Enemy("Zombie", 50, 8, 16, 0.55f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 40 HP, 6 DEF, 13 DMG, 0.45 resistance.
        mod.AddEntity("SlimedZombie", Enemy("Zombie", 40, 6, 13, 0.45f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 8 DEF, 13 DMG, 0.55 resistance.
        mod.AddEntity("SwampZombie", Enemy("Zombie", 45, 8, 13, 0.55f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 4 DEF, 16 DMG, 0.45 resistance.
        mod.AddEntity("TwiggyZombie", Enemy("Zombie", 45, 4, 16, 0.45f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 40 HP, 6 DEF, 20 DMG, 0.40 resistance.
        mod.AddEntity("ZombieDoctor", Enemy("Zombie", 40, 6, 20, 0.40f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 60 HP, 8 DEF, 15 DMG, 0.50 resistance.
        mod.AddEntity("ZombieSuperman", Enemy("Zombie", 60, 8, 15, 0.50f, false, 2.4f, 20f, 2, SurfaceBiomes, 0, 200));
        // Zombie: 34 HP, 14 DEF, 20 DMG, 0.70 resistance.
        mod.AddEntity("ZombiePixie", Enemy("Zombie", 34, 14, 20, 0.70f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 6 DEF, 14 DMG, 0.50 resistance.
        mod.AddEntity("ZombieXmas", Enemy("Zombie", 45, 6, 14, 0.50f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 6 DEF, 14 DMG, 0.50 resistance.
        mod.AddEntity("ZombieSweater", Enemy("Zombie", 45, 6, 14, 0.50f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Frozen Zombie: 50 HP, 8 DEF, 16 DMG, 0.55 resistance.
        mod.AddEntity("ZombieEskimo", Enemy("Frozen Zombie", 50, 8, 16, 0.55f, false, 2.0f, 18f, 3, ["Snow"], 0, 200));
        // Frozen Zombie: 50 HP, 8 DEF, 16 DMG, 0.55 resistance.
        mod.AddEntity("ArmedZombieEskimo", Enemy("Frozen Zombie", 50, 8, 16, 0.55f, false, 2.0f, 18f, 3, ["Snow"], 0, 200));
        // Skeleton: 55 HP, 12 DEF, 20 DMG, 0.50 resistance.
        mod.AddEntity("HeadacheSkeleton", Enemy("Skeleton", 55, 12, 20, 0.50f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 65 HP, 8 DEF, 18 DMG, 0.50 resistance.
        mod.AddEntity("MisassembledSkeleton", Enemy("Skeleton", 65, 8, 18, 0.50f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 60 HP, 8 DEF, 22 DMG, 0.50 resistance.
        mod.AddEntity("PantlessSkeleton", Enemy("Skeleton", 60, 8, 22, 0.50f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 115 HP, 0 DEF, 23 DMG, 0.35 resistance.
        mod.AddEntity("SkeletonTopHat", Enemy("Skeleton", 115, 0, 23, 0.35f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 65 HP, 10 DEF, 18 DMG, 0.50 resistance.
        mod.AddEntity("SkeletonAstonaut", Enemy("Skeleton", 65, 10, 18, 0.50f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 70 HP, 10 DEF, 22 DMG, 0.60 resistance.
        mod.AddEntity("SkeletonAlien", Enemy("Skeleton", 70, 10, 22, 0.60f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Skeleton: 55 HP, 12 DEF, 20 DMG, 0.50 resistance.
        mod.AddEntity("BoneThrowingSkeleton2", Enemy("Skeleton", 55, 12, 20, 0.50f, false, 2.4f, 24f, 3, CavernBiomes, 6, 400));
        // Skeleton: 65 HP, 8 DEF, 18 DMG, 0.50 resistance.
        mod.AddEntity("BoneThrowingSkeleton3", Enemy("Skeleton", 65, 8, 18, 0.50f, false, 2.4f, 24f, 3, CavernBiomes, 6, 400));
        // Skeleton: 60 HP, 8 DEF, 22 DMG, 0.50 resistance.
        mod.AddEntity("BoneThrowingSkeleton4", Enemy("Skeleton", 60, 8, 22, 0.50f, false, 2.4f, 24f, 3, CavernBiomes, 6, 400));
        // Demon Eye: 65 HP, 4 DEF, 18 DMG, 0.30 resistance.
        mod.AddEntity("CataractEye", Enemy("Demon Eye", 65, 4, 18, 0.30f, true, 3.2f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 60 HP, 2 DEF, 16 DMG, 0.15 resistance.
        mod.AddEntity("SleepyEye", Enemy("Demon Eye", 60, 2, 16, 0.15f, true, 3.0f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 50 HP, 2 DEF, 18 DMG, 0.20 resistance.
        mod.AddEntity("DialatedEye", Enemy("Demon Eye", 50, 2, 18, 0.20f, true, 3.2f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 60 HP, 0 DEF, 20 DMG, 0.20 resistance.
        mod.AddEntity("GreenEye", Enemy("Demon Eye", 60, 0, 20, 0.20f, true, 3.2f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 60 HP, 4 DEF, 14 DMG, 0.20 resistance.
        mod.AddEntity("PurpleEye", Enemy("Demon Eye", 60, 4, 14, 0.20f, true, 3.0f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 75 HP, 6 DEF, 16 DMG, 0.30 resistance.
        mod.AddEntity("DemonEyeOwl", Enemy("Demon Eye", 75, 6, 16, 0.30f, true, 3.2f, 22f, 3, SurfaceBiomes, 0, 200));
        // Demon Eye: 60 HP, 4 DEF, 20 DMG, 0.35 resistance.
        mod.AddEntity("DemonEyeSpaceship", Enemy("Demon Eye", 60, 4, 20, 0.35f, true, 3.2f, 22f, 3, SurfaceBiomes, 0, 200));
    }
}
