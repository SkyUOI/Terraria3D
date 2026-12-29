using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Ocean, Dungeon, Mummy, Cavern/Underworld and evil-biome critter enemies.
/// Health, defense, contact damage and knockback follow vanilla NPC.SetDefaults
/// for 1.4.8.5; movement speed and aggro range are 3D adaptations.
/// </summary>
internal static class VanillaOceanDungeonEnemies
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
        // Pink Jellyfish: 70 HP, 6 DEF, 30 DMG, 0.00 resistance.
        mod.AddEntity("PinkJellyfish", Enemy("Pink Jellyfish", 70, 6, 30, 0.00f, true, 2.0f, 22f, 3, ["Ocean"], 0, 200));
        // Angler Fish: 90 HP, 22 DEF, 80 DMG, 0.00 resistance.
        mod.AddEntity("AnglerFish", Enemy("Angler Fish", 90, 22, 80, 0.00f, true, 2.4f, 26f, 2, ["Ocean"], 0, 200));
        // Green Jellyfish: 120 HP, 30 DEF, 80 DMG, 0.00 resistance.
        mod.AddEntity("GreenJellyfish", Enemy("Green Jellyfish", 120, 30, 80, 0.00f, true, 2.0f, 22f, 2, ["Ocean"], 0, 200));
        // Sea Snail: 40 HP, 10 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("SeaSnail", Enemy("Sea Snail", 40, 10, 20, 0.00f, false, 1.2f, 16f, 3, ["Ocean"], 0, 200));
        // Squid: 30 HP, 2 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("Squid", Enemy("Squid", 30, 2, 20, 0.00f, true, 2.8f, 20f, 3, ["Ocean"], 0, 200));
        // Flying Fish: 20 HP, 4 DEF, 9 DMG, 0.20 resistance.
        mod.AddEntity("FlyingFish", Enemy("Flying Fish", 20, 4, 9, 0.20f, true, 3.2f, 18f, 4, ["Ocean"], 0, 200));
        // Dungeon Slime: 150 HP, 7 DEF, 30 DMG, 0.40 resistance.
        mod.AddEntity("DungeonSlime", Enemy("Dungeon Slime", 150, 7, 30, 0.40f, false, 1.8f, 18f, 2, ["Dungeon"], 6, 400));
        // Rusty Armored Bones: 550 HP, 34 DEF, 70 DMG, 0.70 resistance.
        mod.AddEntity("RustyArmoredBonesAxe", Enemy("Rusty Armored Bones", 550, 34, 70, 0.70f, false, 2.2f, 26f, 2, ["Dungeon"], 6, 400));
        // Rusty Armored Bones: 400 HP, 50 DEF, 55 DMG, 0.80 resistance.
        mod.AddEntity("RustyArmoredBonesFlail", Enemy("Rusty Armored Bones", 400, 50, 55, 0.80f, false, 2.2f, 26f, 2, ["Dungeon"], 6, 400));
        // Rusty Armored Bones: 450 HP, 40 DEF, 70 DMG, 0.75 resistance.
        mod.AddEntity("RustyArmoredBonesSword", Enemy("Rusty Armored Bones", 450, 40, 70, 0.75f, false, 2.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Rusty Armored Bones: 400 HP, 28 DEF, 75 DMG, 0.65 resistance.
        mod.AddEntity("RustyArmoredBonesSwordNoArmor", Enemy("Rusty Armored Bones", 400, 28, 75, 0.65f, false, 2.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Blue Armored Bones: 500 HP, 50 DEF, 45 DMG, 0.85 resistance.
        mod.AddEntity("BlueArmoredBones", Enemy("Blue Armored Bones", 500, 50, 45, 0.85f, false, 2.0f, 26f, 2, ["Dungeon"], 6, 400));
        // Blue Armored Bones: 350 HP, 34 DEF, 65 DMG, 0.60 resistance.
        mod.AddEntity("BlueArmoredBonesMace", Enemy("Blue Armored Bones", 350, 34, 65, 0.60f, false, 2.2f, 26f, 2, ["Dungeon"], 6, 400));
        // Hell Armored Bones: 400 HP, 32 DEF, 70 DMG, 0.60 resistance.
        mod.AddEntity("HellArmoredBones", Enemy("Hell Armored Bones", 400, 32, 70, 0.60f, false, 2.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Hell Armored Bones: 450 HP, 48 DEF, 65 DMG, 0.70 resistance.
        mod.AddEntity("HellArmoredBonesSpikeShield", Enemy("Hell Armored Bones", 450, 48, 65, 0.70f, false, 2.1f, 26f, 2, ["Dungeon"], 6, 400));
        // Diabolist: 200 HP, 12 DEF, 50 DMG, 0.30 resistance.
        mod.AddEntity("DiabolistRed", Enemy("Diabolist", 200, 12, 50, 0.30f, false, 2.0f, 28f, 2, ["Dungeon"], 6, 400));
        // Diabolist: 250 HP, 10 DEF, 60 DMG, 0.35 resistance.
        mod.AddEntity("DiabolistWhite", Enemy("Diabolist", 250, 10, 60, 0.35f, false, 2.2f, 28f, 2, ["Dungeon"], 6, 400));
        // Bone Lee: 1000 HP, 42 DEF, 90 DMG, 0.70 resistance.
        mod.AddEntity("BoneLee", Enemy("Bone Lee", 1000, 42, 90, 0.70f, false, 3.4f, 28f, 1, ["Dungeon"], 6, 400));
        // Dungeon Spirit: 200 HP, 30 DEF, 70 DMG, 0.80 resistance.
        mod.AddEntity("DungeonSpirit", Enemy("Dungeon Spirit", 200, 30, 70, 0.80f, true, 3.6f, 28f, 2, ["Dungeon"], 6, 400));
        // Angry Bones: 70 HP, 6 DEF, 34 DMG, 0.10 resistance.
        mod.AddEntity("AngryBonesBig", Enemy("Angry Bones", 70, 6, 34, 0.10f, false, 2.4f, 22f, 3, ["Dungeon"], 6, 400));
        // Angry Bones: 70 HP, 12 DEF, 28 DMG, 0.30 resistance.
        mod.AddEntity("AngryBonesBigMuscle", Enemy("Angry Bones", 70, 12, 28, 0.30f, false, 2.4f, 22f, 3, ["Dungeon"], 6, 400));
        // Angry Bones: 120 HP, 14 DEF, 24 DMG, 0.40 resistance.
        mod.AddEntity("AngryBonesBigHelmet", Enemy("Angry Bones", 120, 14, 24, 0.40f, false, 2.2f, 22f, 3, ["Dungeon"], 6, 400));
        // Mummy: 130 HP, 16 DEF, 50 DMG, 0.40 resistance.
        mod.AddEntity("Mummy", Enemy("Mummy", 130, 16, 50, 0.40f, false, 2.0f, 24f, 2, ["Desert"], 6, 400));
        // Dark Mummy: 180 HP, 18 DEF, 60 DMG, 0.50 resistance.
        mod.AddEntity("DarkMummy", Enemy("Dark Mummy", 180, 18, 60, 0.50f, false, 2.2f, 24f, 2, ["Corruption"], 6, 400));
        // Light Mummy: 200 HP, 18 DEF, 55 DMG, 0.45 resistance.
        mod.AddEntity("LightMummy", Enemy("Light Mummy", 200, 18, 55, 0.45f, false, 2.2f, 24f, 2, ["Hallow"], 6, 400));
        // Undead Miner: 70 HP, 9 DEF, 22 DMG, 0.50 resistance.
        mod.AddEntity("UndeadMiner", Enemy("Undead Miner", 70, 9, 22, 0.50f, false, 2.2f, 22f, 2, CavernBiomes, 6, 400));
        // Doctor Bones: 500 HP, 10 DEF, 20 DMG, 0.50 resistance.
        mod.AddEntity("DoctorBones", Enemy("Doctor Bones", 500, 10, 20, 0.50f, false, 1.8f, 20f, 1, ["Jungle"], 0, 200));
        // Giant Bat: 100 HP, 16 DEF, 45 DMG, 0.25 resistance.
        mod.AddEntity("GiantBat", Enemy("Giant Bat", 100, 16, 45, 0.25f, true, 3.4f, 22f, 3, CavernBiomes, 6, 400));
        // Lava Bat: 160 HP, 16 DEF, 50 DMG, 0.40 resistance.
        mod.AddEntity("Lavabat", Enemy("Lava Bat", 160, 16, 50, 0.40f, true, 3.6f, 24f, 3, ["Underworld"], 400, 8400));
        // Red Devil: 600 HP, 40 DEF, 50 DMG, 0.50 resistance.
        mod.AddEntity("RedDevil", Enemy("Red Devil", 600, 40, 50, 0.50f, true, 2.8f, 30f, 1, ["Underworld"], 400, 8400));
        // Vampire: 750 HP, 32 DEF, 60 DMG, 0.25 resistance.
        mod.AddEntity("VampireBat", Enemy("Vampire", 750, 32, 60, 0.25f, true, 4.0f, 26f, 2, CavernBiomes, 6, 400));
        // Angry Trapper: 300 HP, 30 DEF, 100 DMG, 0.75 resistance.
        mod.AddEntity("AngryTrapper", Enemy("Angry Trapper", 300, 30, 100, 0.75f, false, 2.4f, 22f, 2, ["Jungle"], 6, 400));
        // Black Recluse: 350 HP, 40 DEF, 90 DMG, 0.75 resistance.
        mod.AddEntity("BlackRecluse", Enemy("Black Recluse", 350, 40, 90, 0.75f, false, 3.2f, 26f, 2, CavernBiomes, 6, 400));
        // Possessed Armor: 260 HP, 28 DEF, 55 DMG, 0.60 resistance.
        mod.AddEntity("PossessedArmor", Enemy("Possessed Armor", 260, 28, 55, 0.60f, false, 2.6f, 26f, 2, CavernBiomes, 6, 400));
        // Raincoat Zombie: 50 HP, 8 DEF, 16 DMG, 0.55 resistance.
        mod.AddEntity("ZombieRaincoat", Enemy("Raincoat Zombie", 50, 8, 16, 0.55f, false, 2.2f, 18f, 2, ["Forest"], 0, 200));
        // Corrupt Bunny: 70 HP, 4 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("CorruptBunny", Enemy("Corrupt Bunny", 70, 4, 20, 0.00f, false, 2.4f, 18f, 2, ["Corruption"], 0, 200));
        // Corrupt Goldfish: 100 HP, 6 DEF, 30 DMG, 0.00 resistance.
        mod.AddEntity("CorruptGoldfish", Enemy("Corrupt Goldfish", 100, 6, 30, 0.00f, false, 2.4f, 18f, 2, ["Corruption"], 0, 200));
        // Corrupt Penguin: 70 HP, 4 DEF, 20 DMG, 0.00 resistance.
        mod.AddEntity("CorruptPenguin", Enemy("Corrupt Penguin", 70, 4, 20, 0.00f, false, 1.8f, 18f, 2, ["Corruption"], 0, 200));
        // Vicious Bunny: 75 HP, 5 DEF, 21 DMG, 0.00 resistance.
        mod.AddEntity("CrimsonBunny", Enemy("Vicious Bunny", 75, 5, 21, 0.00f, false, 2.4f, 18f, 2, ["Crimson"], 0, 200));
        // Vicious Goldfish: 110 HP, 7 DEF, 31 DMG, 0.00 resistance.
        mod.AddEntity("CrimsonGoldfish", Enemy("Vicious Goldfish", 110, 7, 31, 0.00f, false, 2.4f, 18f, 2, ["Crimson"], 0, 200));
        // Vicious Penguin: 75 HP, 5 DEF, 21 DMG, 0.00 resistance.
        mod.AddEntity("CrimsonPenguin", Enemy("Vicious Penguin", 75, 5, 21, 0.00f, false, 1.8f, 18f, 2, ["Crimson"], 0, 200));

        // Previously unregistered vanilla cavern/underworld enemies (referenced by loot
        // tables, banners and 3D models but missing from EntityRegistry/spawn pools).
        // Cave Bat: 16 HP, 2 DEF, 13 DMG, knockBackResist 0.8 -> 0.2 resistance, aiStyle 14.
        mod.AddEntity("CaveBat", Enemy("Cave Bat", 16, 2, 13, 0.2f, true, 3.4f, 20f, 4, CavernBiomes, 6, 400));
        // Fire Imp: 70 HP, 16 DEF, 30 DMG, knockBackResist 0.5 -> 0.5 resistance, aiStyle 8.
        // Vanilla Fire Imp teleports/casts Burning Sphere; 3D adaptation uses generic AI for now.
        mod.AddEntity("FireImp", Enemy("Fire Imp", 70, 16, 30, 0.5f, false, 2.0f, 28f, 1, ["Underworld"], 400, 8400));
        // Mimic: Hardmode 500 HP, 30 DEF, 80 DMG, knockBackResist 0.3 -> 0.7 resistance.
        // Classic-mode variant (300/12/30) is not selected dynamically (Mimic pool is Hardmode).
        mod.AddEntity("Mimic", Enemy("Mimic", 500, 30, 80, 0.7f, false, 2.8f, 26f, 1, CavernBiomes, 6, 400));
        // Medusa / Hoplite / Granite Golem are Marble/Granite mini-biome enemies in vanilla;
        // Terraria3D has no such biome detection, so they are adapted into Cavern pools.
        // Medusa: 400 HP, 20 DEF, 30 DMG, knockBackResist 0.15 -> 0.85 resistance, aiStyle 3.
        mod.AddEntity("Medusa", Enemy("Medusa", 400, 20, 30, 0.85f, false, 2.0f, 24f, 1, CavernBiomes, 6, 400));
        // Hoplite (GreekSkeleton): 70 HP, 10 DEF, 22 DMG, knockBackResist 0.4 -> 0.6 resistance.
        mod.AddEntity("GreekSkeleton", Enemy("Hoplite", 70, 10, 22, 0.6f, false, 2.4f, 24f, 2, CavernBiomes, 6, 400));
        // Granite Golem: 110 HP, 18 DEF, 30 DMG, knockBackResist 0.35 -> 0.65 resistance.
        mod.AddEntity("GraniteGolem", Enemy("Granite Golem", 110, 18, 30, 0.65f, false, 2.0f, 24f, 2, CavernBiomes, 6, 400));

        // Remaining statue/classic enemies previously missing from EntityRegistry and pools.
        // Skeleton: 60 HP, 8 DEF, 20 DMG, knockBackResist 0.5 -> 0.5 resistance.
        mod.AddEntity("Skeleton", Enemy("Skeleton", 60, 8, 20, 0.5f, false, 2.2f, 22f, 3, CavernBiomes, 6, 400));
        // Hornet: 48 HP, 12 DEF, 26 DMG, knockBackResist 0.5 -> 0.5 resistance, noGravity flying.
        mod.AddEntity("Hornet", Enemy("Hornet", 48, 12, 26, 0.5f, true, 2.8f, 24f, 2, ["Jungle"], 6, 400));
        // Piranha: 30 HP, 2 DEF, 25 DMG, default knockBackResist 0 -> 1.0 resistance, noGravity.
        mod.AddEntity("Piranha", Enemy("Piranha", 30, 2, 25, 1.0f, true, 2.4f, 20f, 2, CavernBiomes, 6, 400));
        // Blue Jellyfish: 34 HP, 4 DEF, 25 DMG, default knockBackResist 0 -> 1.0 resistance, noGravity.
        mod.AddEntity("BlueJellyfish", Enemy("Blue Jellyfish", 34, 4, 25, 1.0f, true, 2.0f, 20f, 3, ["Ocean"], 0, 200));
        // Shark: 300 HP, 2 DEF, 40 DMG, knockBackResist 0.7 -> 0.3 resistance, noGravity.
        mod.AddEntity("Shark", Enemy("Shark", 300, 2, 40, 0.3f, true, 3.2f, 26f, 1, ["Ocean"], 0, 200));
        // Crab: 40 HP, 10 DEF, 20 DMG, default knockBackResist 0 -> 1.0 resistance.
        mod.AddEntity("Crab", Enemy("Crab", 40, 10, 20, 1.0f, false, 1.6f, 18f, 2, ["Ocean"], 0, 200));
        // Wall Creeper (ground form) and Wall Creeper (wall form): both 80/10/30, kb 0.25 -> 0.75.
        mod.AddEntity("WallCreeper", Enemy("Wall Creeper", 80, 10, 30, 0.75f, false, 2.0f, 22f, 1, CavernBiomes, 6, 400));
        mod.AddEntity("WallCreeperWall", Enemy("Wall Creeper", 80, 10, 30, 0.75f, true, 2.0f, 22f, 1, CavernBiomes, 6, 400));
        // Undead Viking: 70 HP, 10 DEF, 24 DMG, knockBackResist 0.5 -> 0.5 resistance.
        mod.AddEntity("UndeadViking", Enemy("Undead Viking", 70, 10, 24, 0.5f, false, 2.2f, 22f, 2, CavernBiomes, 6, 400));
        // Bone Throwing Skeleton: 60 HP, 8 DEF, 20 DMG, knockBackResist 0.5 -> 0.5 resistance.
        mod.AddEntity("BoneThrowingSkeleton", Enemy("Skeleton", 60, 8, 20, 0.5f, false, 2.2f, 22f, 2, CavernBiomes, 6, 400));
        // Blood Zombie and Drippler are Blood Moon surface enemies (50 HP etc); registered
        // here, but their Blood Moon-only spawn pool substitution is not wired yet.
        // Blood Zombie: 75 HP, 8 DEF, 20 DMG, knockBackResist 0.4 -> 0.6 resistance.
        mod.AddEntity("BloodZombie", Enemy("Blood Zombie", 75, 8, 20, 0.6f, false, 2.2f, 20f, 2, ["Forest"], 0, 200));
        // Drippler: 50 HP, 14 DEF, 28 DMG, knockBackResist 0.6 -> 0.4 resistance, noGravity flying.
        mod.AddEntity("Drippler", Enemy("Drippler", 50, 14, 28, 0.4f, true, 3.0f, 24f, 2, ["Forest"], 0, 200));
    }
}
