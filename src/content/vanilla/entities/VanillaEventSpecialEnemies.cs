using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Remaining event, cultist, Mothron and special mimic enemies. Stats follow
/// vanilla NPC.SetDefaults for 1.4.8.5; speed/aggro are 3D adaptations.</summary>
internal static class VanillaEventSpecialEnemies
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
        // Slimer: 60 HP, 20 DEF, 45 DMG, 0.20 resistance.
        mod.AddEntity("Slimer", Enemy("Slimer", 60, 20, 45, 0.20f, true, 2.6f, 22f, 2, ["Corruption"], 0, 200));
        // Hoppin' Jack: 175 HP, 20 DEF, 80 DMG, 0.50 resistance.
        mod.AddEntity("HoppinJack", Enemy("Hoppin' Jack", 175, 20, 80, 0.50f, false, 2.6f, 24f, 1, SurfaceBiomes, 0, 200));
        // Ghost: 50 HP, 4 DEF, 15 DMG, 0.50 resistance.
        mod.AddEntity("Ghost", Enemy("Ghost", 50, 4, 15, 0.50f, true, 2.8f, 20f, 2, SurfaceBiomes, 0, 200));
        // Sharkron: 100 HP, 100 DEF, 100 DMG, 1.00 resistance.
        mod.AddEntity("Sharkron", Enemy("Sharkron", 100, 100, 100, 1.00f, true, 3.8f, 28f, 1, ["Ocean"], 0, 200));
        // Sharkron: 100 HP, 100 DEF, 120 DMG, 1.00 resistance.
        mod.AddEntity("Sharkron2", Enemy("Sharkron", 100, 100, 120, 1.00f, true, 3.8f, 28f, 1, ["Ocean"], 0, 200));
        // Chattering Teeth Bomb: 200 HP, 30 DEF, 120 DMG, 0.50 resistance.
        mod.AddEntity("ChatteringTeethBomb", Enemy("Chattering Teeth Bomb", 200, 30, 120, 0.50f, false, 3.0f, 24f, 1, SurfaceBiomes, 0, 200));
        // Cultist Archer: 210 HP, 14 DEF, 45 DMG, 0.45 resistance.
        mod.AddEntity("CultistArcherBlue", Enemy("Cultist Archer", 210, 14, 45, 0.45f, false, 2.2f, 26f, 2, ["Dungeon"], 0, 200));
        // Cultist Archer: 210 HP, 14 DEF, 45 DMG, 0.45 resistance.
        mod.AddEntity("CultistArcherWhite", Enemy("Cultist Archer", 210, 14, 45, 0.45f, false, 2.2f, 26f, 2, ["Dungeon"], 0, 200));
        // Lunatic Devotee: 400 HP, 0 DEF, 0 DMG, 1.00 resistance.
        mod.AddEntity("CultistDevote", Enemy("Lunatic Devotee", 400, 0, 0, 1.00f, false, 1.8f, 24f, 1, ["Dungeon"], 0, 200));
        // Mothron Egg: 200 HP, 30 DEF, 0 DMG, 0.30 resistance.
        mod.AddEntity("MothronEgg", Enemy("Mothron Egg", 200, 30, 0, 0.30f, false, 1.5f, 20f, 1, SurfaceBiomes, 0, 200));
        // Baby Mothron: 700 HP, 14 DEF, 50 DMG, 0.70 resistance.
        mod.AddEntity("MothronSpawn", Enemy("Baby Mothron", 700, 14, 50, 0.70f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        // Ancient Vision: 2000 HP, 30 DEF, 90 DMG, 1.00 resistance.
        mod.AddEntity("AncientCultistSquidhead", Enemy("Ancient Vision", 2000, 30, 90, 1.00f, true, 3.4f, 30f, 1, ["Dungeon"], 0, 200));
        // Old Shaking Chest: 250 HP, 10 DEF, 0 DMG, 0.70 resistance.
        mod.AddEntity("BoundTownSlimeOld", Enemy("Old Shaking Chest", 250, 10, 0, 0.70f, false, 1.2f, 16f, 1, CavernBiomes, 0, 400));
        // Clumsy Balloon Slime: 1 HP, 0 DEF, 0 DMG, 0.70 resistance.
        mod.AddEntity("BoundTownSlimePurple", Enemy("Clumsy Balloon Slime", 1, 0, 0, 0.70f, true, 1.8f, 16f, 1, CavernBiomes, 0, 400));
        // Statue: 400 HP, 10 DEF, 40 DMG, 1.00 resistance.
        mod.AddEntity("StatueMimic", Enemy("Statue", 400, 10, 40, 1.00f, false, 2.2f, 24f, 1, CavernBiomes, 6, 400));
        // Water Bolt Mimic: 60 HP, 4 DEF, 20 DMG, 0.80 resistance.
        mod.AddEntity("WaterBoltMimic", Enemy("Water Bolt Mimic", 60, 4, 20, 0.80f, true, 2.4f, 24f, 2, ["Dungeon"], 6, 400));
    }
}
