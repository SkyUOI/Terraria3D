using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Glowing Mushroom, Underground Desert and Hardmode Biome Mimic enemies.
/// Health, defense, contact damage and knockback follow vanilla NPC.SetDefaults
/// for 1.4.8.5; movement speed and aggro range are 3D adaptations.
/// </summary>
internal static class VanillaMushroomDesertMimicEnemies
{
    private static EntityType Enemy(
        string name, int health, int defense, int damage, float knockbackResistance,
        bool flying, float speed, float aggro, int maxCount, string[] biomes,
        int minDepth, int maxDepth) => new(
        DisplayName: name, Category: EntityCategory.Enemy, BaseHealth: health,
        Defense: defense, MoveSpeed: speed, KnockbackResistance: knockbackResistance,
        IsFlying: flying, ContactDamage: damage, AggroRange: aggro, SpawnBiomes: biomes,
        MinSpawnDepth: minDepth, MaxSpawnDepth: maxDepth, MaxSpawnCount: maxCount);

    private static readonly string[] CavernBiomes = ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"];

    public static void Register(TerrariaMod mod)
    {
        // Spore Zombie: 180 HP, 10 DEF, 40 DMG, 0.60 resistance.
        mod.AddEntity("ZombieMushroom", Enemy("Spore Zombie", 180, 10, 40, 0.60f, false, 1.9f, 22f, 3, CavernBiomes, 6, 400));
        // Spore Zombie: 220 HP, 16 DEF, 38 DMG, 0.70 resistance.
        mod.AddEntity("ZombieMushroomHat", Enemy("Spore Zombie", 220, 16, 38, 0.70f, false, 2.0f, 22f, 3, CavernBiomes, 6, 400));
        // Giant Fungi Bulb: 300 HP, 20 DEF, 70 DMG, 1.00 resistance.
        mod.AddEntity("GiantFungiBulb", Enemy("Giant Fungi Bulb", 300, 20, 70, 1.00f, false, 1.2f, 28f, 2, CavernBiomes, 6, 400));
        // Fungi Spore: 1 HP, 0 DEF, 80 DMG, 1.00 resistance.
        mod.AddEntity("FungiSpore", Enemy("Fungi Spore", 1, 0, 80, 1.00f, true, 3.6f, 20f, 4, CavernBiomes, 6, 400));
        // Spore: 1 HP, 0 DEF, 70 DMG, 1.00 resistance.
        mod.AddEntity("Spore", Enemy("Spore", 1, 0, 70, 1.00f, true, 3.4f, 20f, 4, CavernBiomes, 6, 400));
        // Antlion Charger: 80 HP, 10 DEF, 25 DMG, 0.50 resistance.
        mod.AddEntity("WalkingAntlion", Enemy("Antlion Charger", 80, 10, 25, 0.50f, false, 2.4f, 22f, 3, ["Desert"], 6, 400));
        // Antlion Swarmer: 60 HP, 8 DEF, 29 DMG, 0.50 resistance.
        mod.AddEntity("FlyingAntlion", Enemy("Antlion Swarmer", 60, 8, 29, 0.50f, true, 3.8f, 24f, 3, ["Desert"], 6, 400));
        // Antlion Larva: 30 HP, 2 DEF, 10 DMG, 0.25 resistance.
        mod.AddEntity("LarvaeAntlion", Enemy("Antlion Larva", 30, 2, 10, 0.25f, false, 2.2f, 18f, 4, ["Desert"], 6, 400));
        // Giant Antlion Charger: 110 HP, 16 DEF, 38 DMG, 0.60 resistance.
        mod.AddEntity("GiantWalkingAntlion", Enemy("Giant Antlion Charger", 110, 16, 38, 0.60f, false, 2.8f, 26f, 2, ["Desert"], 6, 400));
        // Giant Antlion Swarmer: 90 HP, 12 DEF, 34 DMG, 0.70 resistance.
        mod.AddEntity("GiantFlyingAntlion", Enemy("Giant Antlion Swarmer", 90, 12, 34, 0.70f, true, 4.2f, 26f, 2, ["Desert"], 6, 400));
        // Ghoul: 180 HP, 26 DEF, 50 DMG, 0.40 resistance.
        mod.AddEntity("DesertGhoul", Enemy("Ghoul", 180, 26, 50, 0.40f, false, 2.5f, 24f, 2, ["Desert"], 6, 400));
        // Vile Ghoul: 250 HP, 30 DEF, 60 DMG, 0.50 resistance.
        mod.AddEntity("DesertGhoulCorruption", Enemy("Vile Ghoul", 250, 30, 60, 0.50f, false, 2.6f, 25f, 2, ["Desert"], 6, 400));
        // Tainted Ghoul: 220 HP, 32 DEF, 64 DMG, 0.50 resistance.
        mod.AddEntity("DesertGhoulCrimson", Enemy("Tainted Ghoul", 220, 32, 64, 0.50f, false, 2.6f, 25f, 2, ["Desert"], 6, 400));
        // Dreamer Ghoul: 300 HP, 32 DEF, 54 DMG, 0.60 resistance.
        mod.AddEntity("DesertGhoulHallow", Enemy("Dreamer Ghoul", 300, 32, 54, 0.60f, false, 2.6f, 25f, 2, ["Desert"], 6, 400));
        // Lamia: 350 HP, 28 DEF, 52 DMG, 0.65 resistance.
        mod.AddEntity("DesertLamiaLight", Enemy("Lamia", 350, 28, 52, 0.65f, false, 2.8f, 26f, 2, ["Desert"], 6, 400));
        // Lamia: 350 HP, 28 DEF, 52 DMG, 0.65 resistance.
        mod.AddEntity("DesertLamiaDark", Enemy("Lamia", 350, 28, 52, 0.65f, false, 2.8f, 26f, 2, ["Desert"], 6, 400));
        // Sand Poacher: 320 HP, 24 DEF, 66 DMG, 0.50 resistance.
        mod.AddEntity("DesertScorpionWalk", Enemy("Sand Poacher", 320, 24, 66, 0.50f, false, 3.2f, 26f, 2, ["Desert"], 6, 400));
        // Sand Poacher: 320 HP, 24 DEF, 66 DMG, 0.50 resistance.
        mod.AddEntity("DesertScorpionWall", Enemy("Sand Poacher", 320, 24, 66, 0.50f, true, 3.2f, 26f, 2, ["Desert"], 6, 400));
        // Corrupt Mimic: 3500 HP, 34 DEF, 90 DMG, 0.90 resistance.
        mod.AddEntity("BigMimicCorruption", Enemy("Corrupt Mimic", 3500, 34, 90, 0.90f, false, 2.6f, 32f, 1, ["Corruption"], 6, 400));
        // Crimson Mimic: 3500 HP, 34 DEF, 90 DMG, 0.90 resistance.
        mod.AddEntity("BigMimicCrimson", Enemy("Crimson Mimic", 3500, 34, 90, 0.90f, false, 2.6f, 32f, 1, ["Crimson"], 6, 400));
        // Hallowed Mimic: 3500 HP, 34 DEF, 90 DMG, 0.90 resistance.
        mod.AddEntity("BigMimicHallow", Enemy("Hallowed Mimic", 3500, 34, 90, 0.90f, false, 2.6f, 32f, 1, ["Hallow"], 6, 400));
        // Jungle Mimic: 3500 HP, 34 DEF, 90 DMG, 0.90 resistance.
        mod.AddEntity("BigMimicJungle", Enemy("Jungle Mimic", 3500, 34, 90, 0.90f, false, 2.6f, 32f, 1, ["Jungle"], 6, 400));
        // Crawdad: 50 HP, 6 DEF, 28 DMG, 0.00 resistance.
        mod.AddEntity("Crawdad", Enemy("Crawdad", 50, 6, 28, 0.00f, false, 2.2f, 20f, 3, ["Desert"], 6, 400));
        // Crawdad: 50 HP, 6 DEF, 28 DMG, 0.00 resistance.
        mod.AddEntity("Crawdad2", Enemy("Crawdad", 50, 6, 28, 0.00f, false, 2.2f, 20f, 3, ["Desert"], 6, 400));
        // Giant Shelly: 50 HP, 12 DEF, 16 DMG, 0.25 resistance.
        mod.AddEntity("GiantShelly", Enemy("Giant Shelly", 50, 12, 16, 0.25f, false, 1.8f, 18f, 3, ["Desert"], 6, 400));
        // Giant Shelly: 50 HP, 12 DEF, 16 DMG, 0.25 resistance.
        mod.AddEntity("GiantShelly2", Enemy("Giant Shelly", 50, 12, 16, 0.25f, false, 1.8f, 18f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander2", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander3", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander4", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander5", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander6", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander7", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander8", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
        // Salamander: 65 HP, 10 DEF, 18 DMG, 0.55 resistance.
        mod.AddEntity("Salamander9", Enemy("Salamander", 65, 10, 18, 0.55f, false, 2.3f, 22f, 3, ["Desert"], 6, 400));
    }
}
