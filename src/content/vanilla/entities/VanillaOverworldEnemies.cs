using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Classic Overworld, Desert, Snow, Jungle, Corruption, Crimson, Hallow,
/// Underground/Cavern and Underworld enemy roster. Health, defense, contact
/// damage and knockback follow vanilla NPC.SetDefaults for 1.4.8.5; movement
/// speed and aggro range are 3D adaptations.
/// </summary>
internal static class VanillaOverworldEnemies
{
    private static EntityType Enemy(
        string name,
        int health,
        int defense,
        int damage,
        float knockbackResistance,
        bool flying,
        float speed,
        float aggro,
        int maxCount,
        string[] biomes,
        int minDepth = 0,
        int maxDepth = 200) => new(
        DisplayName: name,
        Category: EntityCategory.Enemy,
        BaseHealth: health,
        Defense: defense,
        MoveSpeed: speed,
        KnockbackResistance: knockbackResistance,
        IsFlying: flying,
        ContactDamage: damage,
        AggroRange: aggro,
        SpawnBiomes: biomes,
        MinSpawnDepth: minDepth,
        MaxSpawnDepth: maxDepth,
        MaxSpawnCount: maxCount);

    private static readonly string[] UndergroundBiomes = ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"];

    public static void Register(TerrariaMod mod)
    {
        // ---- Surface / biome enemies -------------------------------------
        // NPC 73 Goblin Scout: 80 HP, 6 DEF, 20 DMG, knockBackResist 0.7.
        // Rare Forest surface scout; drops Tattered Cloth (TatteredCloth).
        mod.AddEntity("GoblinScout", Enemy("Goblin Scout", 80, 6, 20, 0.3f, false, 2.8f, 24f, 2, ["Forest"]));
        // NPC 69 Antlion: 45 HP, 6 DEF, 10 DMG, knockBackResist 0 -> 1.0 resistance.
        mod.AddEntity("Antlion", Enemy("Antlion", 45, 6, 10, 1.0f, false, 1.4f, 18f, 3, ["Desert"]));
        // NPC 48 Harpy: 100 HP, 8 DEF, 25 DMG, knockBackResist 0.6 -> 0.4 resistance.
        // Vanilla Harpy spawns in the Sky layer; Terraria3D has no Sky spawn layer, so it
        // is adapted into the Desert surface pools (see VanillaSpawnPools).
        mod.AddEntity("Harpy", Enemy("Harpy", 100, 8, 25, 0.4f, true, 3.0f, 24f, 2, ["Desert"]));
        // NPC 61 Vulture: 40 HP, 4 DEF, 15 DMG, knockBackResist 0.8.
        mod.AddEntity("Vulture", Enemy("Vulture", 40, 4, 15, 0.2f, true, 3.0f, 22f, 2, ["Desert"]));
        // NPC 43 Man Eater: 110 HP, 10 DEF, 34 DMG, knockBackResist 0.
        mod.AddEntity("ManEater", Enemy("Man Eater", 110, 10, 34, 1.0f, false, 2.2f, 16f, 3, ["Jungle"]));
        // NPC 56 Snatcher: 60 HP, 10 DEF, 25 DMG, knockBackResist 0.
        mod.AddEntity("Snatcher", Enemy("Snatcher", 60, 10, 25, 1.0f, false, 2.0f, 16f, 3, ["Jungle"]));
        // NPC 51 Jungle Bat: 34 HP, 4 DEF, 20 DMG, knockBackResist 0.8.
        mod.AddEntity("JungleBat", Enemy("Jungle Bat", 34, 4, 20, 0.2f, true, 3.4f, 22f, 4, ["Jungle"]));
        // NPC 204 Spiked Jungle Slime: 65 HP, 8 DEF, 28 DMG, default knockBackResist 1.
        mod.AddEntity("SpikedJungleSlime", Enemy("Spiked Jungle Slime", 65, 8, 28, 0.0f, false, 1.8f, 18f, 2, ["Jungle"], 6, 400));
        // NPC 141 Toxic Sludge: 150 HP, 18 DEF, 50 DMG, default knockBackResist 1.
        mod.AddEntity("ToxicSludge", Enemy("Toxic Sludge", 150, 18, 50, 0.0f, false, 1.8f, 18f, 2, ["Jungle"], 6, 400));
        // NPC 147 Ice Slime: 30 HP, 4 DEF, 8 DMG, default knockBackResist 1.
        mod.AddEntity("IceSlime", Enemy("Ice Slime", 30, 4, 8, 0.0f, false, 1.8f, 16f, 4, ["Snow"]));
        // NPC 184 Spiked Ice Slime: 60 HP, 8 DEF, 12 DMG, default knockBackResist 1.
        mod.AddEntity("SpikedIceSlime", Enemy("Spiked Ice Slime", 60, 8, 12, 0.0f, false, 1.8f, 18f, 2, ["Snow"], 6, 400));
        // NPC 150 Ice Bat: 30 HP, 6 DEF, 18 DMG, knockBackResist 0.8.
        mod.AddEntity("IceBat", Enemy("Ice Bat", 30, 6, 18, 0.2f, true, 3.6f, 22f, 4, ["Snow"]));
        // NPC 185 Snow Flinx: 70 HP, 12 DEF, 26 DMG, knockBackResist 1.1 (full knockback in 3D).
        mod.AddEntity("SnowFlinx", Enemy("Snow Flinx", 70, 12, 26, 0.0f, false, 2.8f, 22f, 3, ["Snow"]));
        // NPC 155 Wolf: 300 HP, 30 DEF, 65 DMG, knockBackResist 0.3.
        mod.AddEntity("Wolf", Enemy("Wolf", 300, 30, 65, 0.7f, false, 3.8f, 26f, 2, ["Snow"], 6, 400));
        // NPC 197 Armored Viking: 280 HP, 28 DEF, 50 DMG, knockBackResist 0.45.
        mod.AddEntity("ArmoredViking", Enemy("Armored Viking", 280, 28, 50, 0.55f, false, 2.3f, 24f, 2, ["Snow"], 6, 400));
        // NPC 206 Icy Merman: 280 HP, 30 DEF, 60 DMG, knockBackResist 0.5.
        mod.AddEntity("IcyMerman", Enemy("Icy Merman", 280, 30, 60, 0.5f, false, 2.4f, 26f, 2, ["Snow"], 6, 400));

        // ---- Evil biome enemies ------------------------------------------
        // NPC 94 Corruptor: 230 HP, 32 DEF, 60 DMG, knockBackResist 0.55.
        mod.AddEntity("Corruptor", Enemy("Corruptor", 230, 32, 60, 0.45f, true, 3.2f, 28f, 2, ["Corruption"]));
        // NPC 101 Clinger: 320 HP, 30 DEF, 70 DMG, knockBackResist 0.2.
        mod.AddEntity("Clinger", Enemy("Clinger", 320, 30, 70, 0.8f, true, 2.6f, 26f, 2, ["Corruption"]));
        // NPC 174 Herpling: 220 HP, 26 DEF, 65 DMG, knockBackResist 0.3.
        mod.AddEntity("Herpling", Enemy("Herpling", 220, 26, 65, 0.7f, false, 3.2f, 24f, 2, ["Crimson"]));
        // NPC 181 Face Monster: 70 HP, 10 DEF, 25 DMG, knockBackResist 0.4.
        mod.AddEntity("FaceMonster", Enemy("Face Monster", 70, 10, 25, 0.6f, false, 2.6f, 22f, 3, ["Crimson"]));
        // NPC 182 Floaty Gross: 240 HP, 18 DEF, 65 DMG, knockBackResist 0.7.
        mod.AddEntity("FloatyGross", Enemy("Floaty Gross", 240, 18, 65, 0.3f, true, 2.4f, 24f, 2, ["Crimson"]));
        // NPC 183 Crimslime: 200 HP, 26 DEF, 60 DMG, default knockBackResist 1.
        mod.AddEntity("Crimslime", Enemy("Crimslime", 200, 26, 60, 0.0f, false, 1.8f, 18f, 2, ["Crimson"]));
        // NPC 239 Blood Crawler: 60 HP, 8 DEF, 30 DMG, knockBackResist 0.5.
        mod.AddEntity("BloodCrawler", Enemy("Blood Crawler", 60, 8, 30, 0.5f, false, 3.4f, 22f, 4, ["Crimson"]));
        // NPC 244 Rainbow Slime: 400 HP, 26 DEF, 85 DMG, knockBackResist 0.3.
        mod.AddEntity("RainbowSlime", Enemy("Rainbow Slime", 400, 26, 85, 0.7f, false, 2.2f, 20f, 1, ["Hallow"]));

        // ---- Underground / Cavern / Underworld ---------------------------
        // NPC 16 Mother Slime: 90 HP, 7 DEF, 20 DMG, knockBackResist 0.6.
        mod.AddEntity("MotherSlime", Enemy("Mother Slime", 90, 7, 20, 0.4f, false, 1.8f, 18f, 1, UndergroundBiomes, 6, 400));
        // NPC 31 Angry Bones: 80 HP, 8 DEF, 26 DMG, knockBackResist 0.8.
        mod.AddEntity("AngryBones", Enemy("Angry Bones", 80, 8, 26, 0.2f, false, 2.2f, 22f, 4, UndergroundBiomes, 6, 400));
        // NPC 32 Dark Caster: 50 HP, 2 DEF, 20 DMG, knockBackResist 0.6.
        mod.AddEntity("DarkCaster", Enemy("Dark Caster", 50, 2, 20, 0.4f, false, 2.0f, 26f, 3, UndergroundBiomes, 6, 400));
        // NPC 34 Cursed Skull: 40 HP, 6 DEF, 35 DMG, knockBackResist 0.2.
        mod.AddEntity("CursedSkull", Enemy("Cursed Skull", 40, 6, 35, 0.8f, true, 3.2f, 24f, 3, UndergroundBiomes, 6, 400));
        // NPC 110 Skeleton Archer: 210 HP, 14 DEF, 45 DMG, knockBackResist 0.55.
        mod.AddEntity("SkeletonArcher", Enemy("Skeleton Archer", 210, 14, 45, 0.45f, false, 2.0f, 28f, 2, UndergroundBiomes, 6, 400));
        // NPC 430 Armed Zombie: 45 HP, 6 DEF, 14 DMG, knockBackResist 0.5 -> 0.5 resistance.
        mod.AddEntity("ArmedZombie", Enemy("Armed Zombie", 45, 6, 14, 0.5f, false, 2.2f, 18f, 2, ["Forest"], 0, 200));
        // NPC 59 Lava Slime: 50 HP, 10 DEF, 15 DMG, default knockBackResist 1.
        mod.AddEntity("LavaSlime", Enemy("Lava Slime", 50, 10, 15, 0.0f, false, 1.8f, 18f, 3, ["Underworld"], 400, 8400));
        // NPC 60 Hellbat: 46 HP, 8 DEF, 35 DMG, knockBackResist 0.8.
        mod.AddEntity("Hellbat", Enemy("Hellbat", 46, 8, 35, 0.2f, true, 4.0f, 24f, 4, ["Underworld"], 400, 8400));
        // NPC 62 Demon: 120 HP, 8 DEF, 32 DMG, knockBackResist 0.8.
        mod.AddEntity("Demon", Enemy("Demon", 120, 8, 32, 0.2f, true, 3.2f, 26f, 3, ["Underworld"], 400, 8400));
        // NPC 66 Voodoo Demon: 140 HP, 8 DEF, 32 DMG, knockBackResist 0.8.
        mod.AddEntity("VoodooDemon", Enemy("Voodoo Demon", 140, 8, 32, 0.2f, true, 3.2f, 26f, 1, ["Underworld"], 400, 8400));
    }
}
