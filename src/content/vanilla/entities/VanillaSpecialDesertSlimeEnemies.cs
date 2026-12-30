using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Frost Legion, costume/special slimes, armed zombie variants, Underground Desert/
/// Sandstorm enemies and rare special variants. Health, defense, contact damage and
/// knockback follow vanilla NPC.SetDefaults for 1.4.5.8; speed/aggro are 3D adaptations.
/// </summary>
internal static class VanillaSpecialDesertSlimeEnemies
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
        // Snowman Gangsta: 200 HP, 20 DEF, 50 DMG, 0.60 resistance.
        mod.AddEntity("SnowmanGangsta", Enemy("Snowman Gangsta", 200, 20, 50, 0.60f, false, 2.4f, 24f, 2, ["Snow"], 0, 200));
        // Mister Stabby: 240 HP, 26 DEF, 65 DMG, 0.60 resistance.
        mod.AddEntity("MisterStabby", Enemy("Mister Stabby", 240, 26, 65, 0.60f, false, 2.6f, 24f, 2, ["Snow"], 0, 200));
        // Snow Balla: 220 HP, 22 DEF, 55 DMG, 0.60 resistance.
        mod.AddEntity("SnowBalla", Enemy("Snow Balla", 220, 22, 55, 0.60f, false, 2.2f, 26f, 2, ["Snow"], 0, 200));
        // Umbrella Slime: 35 HP, 5 DEF, 10 DMG, 0.25 resistance.
        mod.AddEntity("UmbrellaSlime", Enemy("Umbrella Slime", 35, 5, 10, 0.25f, false, 1.8f, 18f, 3, SurfaceBiomes, 0, 200));
        // Blood Crawler: 60 HP, 8 DEF, 30 DMG, 0.50 resistance.
        mod.AddEntity("BloodCrawlerWall", Enemy("Blood Crawler", 60, 8, 30, 0.50f, true, 3.4f, 22f, 4, ["Crimson"], 6, 400));
        // Slime: 25 HP, 2 DEF, 7 DMG, 0.00 resistance.
        mod.AddEntity("SlimeMasked", Enemy("Slime", 25, 2, 7, 0.00f, false, 1.7f, 16f, 3, SurfaceBiomes, 0, 200));
        // Slime: 25 HP, 2 DEF, 7 DMG, 0.00 resistance.
        mod.AddEntity("SlimeRibbonWhite", Enemy("Slime", 25, 2, 7, 0.00f, false, 1.7f, 16f, 3, SurfaceBiomes, 0, 200));
        // Slime: 23 HP, 2 DEF, 6 DMG, 0.00 resistance.
        mod.AddEntity("SlimeRibbonYellow", Enemy("Slime", 23, 2, 6, 0.00f, false, 1.7f, 16f, 3, SurfaceBiomes, 0, 200));
        // Slime: 29 HP, 3 DEF, 8 DMG, 0.00 resistance.
        mod.AddEntity("SlimeRibbonGreen", Enemy("Slime", 29, 3, 8, 0.00f, false, 1.8f, 16f, 3, SurfaceBiomes, 0, 200));
        // Slime: 22 HP, 1 DEF, 5 DMG, 0.00 resistance.
        mod.AddEntity("SlimeRibbonRed", Enemy("Slime", 22, 1, 5, 0.00f, false, 1.7f, 16f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 50 HP, 8 DEF, 16 DMG, 0.55 resistance.
        mod.AddEntity("ArmedZombiePincussion", Enemy("Zombie", 50, 8, 16, 0.55f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 40 HP, 6 DEF, 13 DMG, 0.45 resistance.
        mod.AddEntity("ArmedZombieSlimed", Enemy("Zombie", 40, 6, 13, 0.45f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 8 DEF, 13 DMG, 0.55 resistance.
        mod.AddEntity("ArmedZombieSwamp", Enemy("Zombie", 45, 8, 13, 0.55f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 4 DEF, 16 DMG, 0.45 resistance.
        mod.AddEntity("ArmedZombieTwiggy", Enemy("Zombie", 45, 4, 16, 0.45f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 38 HP, 4 DEF, 12 DMG, 0.40 resistance.
        mod.AddEntity("ArmedZombieCenx", Enemy("Zombie", 38, 4, 12, 0.40f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Basilisk: 270 HP, 34 DEF, 65 DMG, 0.70 resistance.
        mod.AddEntity("DesertBeast", Enemy("Basilisk", 270, 34, 65, 0.70f, false, 2.8f, 26f, 2, ["Desert"], 6, 400));
        // Desert Spirit: 220 HP, 20 DEF, 40 DMG, 1.00 resistance.
        mod.AddEntity("DesertDjinn", Enemy("Desert Spirit", 220, 20, 40, 1.00f, false, 2.4f, 28f, 2, ["Desert"], 6, 400));
        // Tortured Soul: 400 HP, 20 DEF, 14 DMG, 0.70 resistance.
        mod.AddEntity("DemonTaxCollector", Enemy("Tortured Soul", 400, 20, 14, 0.70f, false, 2.2f, 24f, 2, ["Desert"], 6, 400));
        // Spiked Slime: 50 HP, 5 DEF, 14 DMG, 0.00 resistance.
        mod.AddEntity("SlimeSpiked", Enemy("Spiked Slime", 50, 5, 14, 0.00f, false, 1.8f, 18f, 3, ["Desert"], 6, 400));
        // Sand Slime: 50 HP, 5 DEF, 15 DMG, 0.30 resistance.
        mod.AddEntity("SandSlime", Enemy("Sand Slime", 50, 5, 15, 0.30f, false, 1.6f, 18f, 3, ["Desert"], 6, 400));
        // Sand Elemental: 5000 HP, 30 DEF, 40 DMG, 0.95 resistance.
        mod.AddEntity("SandElemental", Enemy("Sand Elemental", 5000, 30, 40, 0.95f, false, 1.4f, 32f, 1, ["Desert"], 0, 200));
        // Sand Shark: 360 HP, 20 DEF, 50 DMG, 0.10 resistance.
        mod.AddEntity("SandShark", Enemy("Sand Shark", 360, 20, 50, 0.10f, true, 3.6f, 28f, 2, ["Desert"], 6, 400));
        // Bone Biter: 380 HP, 24 DEF, 60 DMG, 0.20 resistance.
        mod.AddEntity("SandsharkCorrupt", Enemy("Bone Biter", 380, 24, 60, 0.20f, true, 3.6f, 28f, 2, ["Corruption"], 6, 400));
        // Flesh Reaver: 400 HP, 22 DEF, 64 DMG, 0.20 resistance.
        mod.AddEntity("SandsharkCrimson", Enemy("Flesh Reaver", 400, 22, 64, 0.20f, true, 3.6f, 28f, 2, ["Crimson"], 6, 400));
        // Crystal Thresher: 450 HP, 26 DEF, 54 DMG, 0.30 resistance.
        mod.AddEntity("SandsharkHallow", Enemy("Crystal Thresher", 450, 26, 54, 0.30f, true, 3.6f, 28f, 2, ["Hallow"], 6, 400));
        // Angry Tumbler: 50 HP, 6 DEF, 30 DMG, 0.20 resistance.
        mod.AddEntity("Tumbleweed", Enemy("Angry Tumbler", 50, 6, 30, 0.20f, false, 3.0f, 20f, 3, ["Desert"], 0, 200));
        // Zombie: 45 HP, 6 DEF, 14 DMG, 0.50 resistance.
        mod.AddEntity("TorchZombie", Enemy("Zombie", 45, 6, 14, 0.50f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Zombie: 45 HP, 6 DEF, 14 DMG, 0.50 resistance.
        mod.AddEntity("ArmedTorchZombie", Enemy("Zombie", 45, 6, 14, 0.50f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Gnome: 25 HP, 0 DEF, 10 DMG, 0.00 resistance.
        mod.AddEntity("Gnome", Enemy("Gnome", 25, 0, 10, 0.00f, false, 2.0f, 16f, 2, SurfaceBiomes, 0, 200));
        // Angry Dandelion: 50 HP, 0 DEF, 15 DMG, 1.00 resistance.
        mod.AddEntity("Dandelion", Enemy("Angry Dandelion", 50, 0, 15, 1.00f, false, 1.5f, 20f, 2, ["Forest"], 0, 200));
        // Blood Mummy: 180 HP, 18 DEF, 60 DMG, 0.50 resistance.
        mod.AddEntity("BloodMummy", Enemy("Blood Mummy", 180, 18, 60, 0.50f, false, 2.0f, 24f, 2, ["Desert", "Crimson"], 0, 400));
        // Rock Golem: 1000 HP, 35 DEF, 85 DMG, 0.90 resistance.
        mod.AddEntity("RockGolem", Enemy("Rock Golem", 1000, 35, 85, 0.90f, false, 2.4f, 28f, 1, CavernBiomes, 6, 400));
        // Maggot Zombie: 45 HP, 6 DEF, 14 DMG, 0.50 resistance.
        mod.AddEntity("MaggotZombie", Enemy("Maggot Zombie", 45, 6, 14, 0.50f, false, 2.2f, 18f, 3, SurfaceBiomes, 0, 200));
        // Golden Slime: 300 HP, 5 DEF, 5 DMG, 0.00 resistance.
        mod.AddEntity("GoldenSlime", Enemy("Golden Slime", 300, 5, 5, 0.00f, false, 2.2f, 16f, 1, ["Hallow"], 0, 200));
        // Shimmer Slime: 80 HP, 5 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("ShimmerSlime", Enemy("Shimmer Slime", 80, 5, 20, 0.00f, false, 2.0f, 18f, 2, CavernBiomes, 6, 400));
        // Moss Zombie: 60 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("MossZombie", Enemy("Moss Zombie", 60, 10, 18, 0.55f, false, 2.2f, 20f, 3, SurfaceBiomes, 0, 200));
        // Orca: 400 HP, 20 DEF, 50 DMG, 0.30 resistance.
        mod.AddEntity("Orca", Enemy("Orca", 400, 20, 50, 0.30f, true, 3.2f, 24f, 2, ["Ocean"], 0, 200));
        // Librarian Skeleton: 70 HP, 2 DEF, 18 DMG, 0.40 resistance.
        mod.AddEntity("LibrarianSkeleton", Enemy("Librarian Skeleton", 70, 2, 18, 0.40f, false, 2.0f, 24f, 2, ["Dungeon"], 6, 400));
        // Granite Elemental: 40 HP, 8 DEF, 24 DMG, 0.40 resistance.
        mod.AddEntity("GraniteFlyer", Enemy("Granite Elemental", 40, 8, 24, 0.40f, true, 2.6f, 22f, 3, CavernBiomes, 6, 400));
    }
}
