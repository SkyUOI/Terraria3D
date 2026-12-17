using Terraria3D.entities.spawning;

namespace Terraria3D.content.vanilla.world;

/// <summary>Biome, day/night and depth-layer spawn pools.</summary>
internal static class VanillaSpawnPools
{
    public static void SetupContent(TerrariaMod mod)
    {
        // ---- Surface: Forest ---------------------------------------------
        mod.AddSpawnPool("ForestDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f),
            ("GoblinScout", 0.05f)));

        mod.AddSpawnPool("ForestNight", new SpawnPool(
            ("Zombie", 0.45f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.1f),
            ("BlueSlime", 0.1f)));

        // ---- Surface: Desert (Antlion / Vulture) -------------------------
        mod.AddSpawnPool("DesertDay", new SpawnPool(
            ("Antlion", 0.35f),
            ("Vulture", 0.15f),
            ("GreenSlime", 0.25f),
            ("BlueSlime", 0.15f)));

        mod.AddSpawnPool("DesertNight", new SpawnPool(
            ("Vulture", 0.25f),
            ("Antlion", 0.20f),
            ("Zombie", 0.25f),
            ("DemonEye", 0.20f),
            ("GreenSlime", 0.10f)));

        // ---- Surface: Snow (Ice Slime / Snow Flinx / Wolf / Ice Bat) -----
        mod.AddSpawnPool("SnowDay", new SpawnPool(
            ("IceSlime", 0.35f),
            ("SnowFlinx", 0.20f),
            ("SpikedIceSlime", 0.10f),
            ("BlueSlime", 0.25f),
            ("GreenSlime", 0.10f)));

        mod.AddSpawnPool("SnowNight", new SpawnPool(
            ("IceBat", 0.25f),
            ("Wolf", 0.20f),
            ("SpikedIceSlime", 0.15f),
            ("IceSlime", 0.15f),
            ("Zombie", 0.15f),
            ("DemonEye", 0.10f)));

        // ---- Surface: Jungle (Man Eater / Snatcher / Jungle Bat) ---------
        mod.AddSpawnPool("JungleDay", new SpawnPool(
            ("ManEater", 0.25f),
            ("Snatcher", 0.20f),
            ("JungleBat", 0.15f),
            ("GreenSlime", 0.25f),
            ("BlueSlime", 0.15f)));

        mod.AddSpawnPool("JungleNight", new SpawnPool(
            ("JungleBat", 0.30f),
            ("ManEater", 0.20f),
            ("Snatcher", 0.15f),
            ("Zombie", 0.20f),
            ("DemonEye", 0.15f)));

        // ---- Surface: Corruption / Crimson -------------------------------
        mod.AddSpawnPool("CorruptionDay", new SpawnPool(
            ("EaterOfSouls", 0.40f), ("Corruptor", 0.20f), ("Clinger", 0.15f),
            ("DemonEye", 0.10f), ("GreenSlime", 0.15f)));
        mod.AddSpawnPool("CorruptionNight", new SpawnPool(
            ("EaterOfSouls", 0.35f), ("Corruptor", 0.25f), ("Clinger", 0.15f),
            ("DemonEye", 0.20f), ("Zombie", 0.05f)));
        mod.AddSpawnPool("CrimsonDay", new SpawnPool(
            ("Crimera", 0.30f), ("Herpling", 0.15f), ("Crimslime", 0.15f),
            ("FaceMonster", 0.15f), ("BloodCrawler", 0.10f), ("DemonEye", 0.15f)));
        mod.AddSpawnPool("CrimsonNight", new SpawnPool(
            ("Crimera", 0.25f), ("Herpling", 0.15f), ("FloatyGross", 0.15f),
            ("BloodCrawler", 0.15f), ("FaceMonster", 0.10f), ("Crimslime", 0.10f),
            ("DemonEye", 0.10f)));

        // ---- Surface: Hallow (Rainbow Slime) -----------------------------
        mod.AddSpawnPool("HallowDay", new SpawnPool(
            ("RainbowSlime", 0.40f),
            ("BlueSlime", 0.30f),
            ("GreenSlime", 0.30f)));
        mod.AddSpawnPool("HallowNight", new SpawnPool(
            ("RainbowSlime", 0.20f),
            ("Zombie", 0.25f),
            ("DemonEye", 0.25f),
            ("BlueSlime", 0.15f),
            ("GreenSlime", 0.15f)));

        // ---- Underground / Cavern ----------------------------------------
        mod.AddSpawnPool("UndergroundDay", new SpawnPool(
            ("AngryBones", 0.25f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.15f),
            ("CursedSkull", 0.15f), ("BlueSlime", 0.15f), ("MotherSlime", 0.10f), ("GreenSlime", 0.05f)));
        mod.AddSpawnPool("UndergroundNight", new SpawnPool(
            ("AngryBones", 0.25f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.20f),
            ("CursedSkull", 0.20f), ("BlueSlime", 0.10f), ("MotherSlime", 0.10f)));
        mod.AddSpawnPool("CavernDay", new SpawnPool(
            ("AngryBones", 0.25f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.15f),
            ("CursedSkull", 0.15f), ("LavaSlime", 0.10f), ("MotherSlime", 0.10f), ("BlueSlime", 0.10f)));
        mod.AddSpawnPool("CavernNight", new SpawnPool(
            ("AngryBones", 0.20f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.20f),
            ("CursedSkull", 0.20f), ("LavaSlime", 0.10f), ("MotherSlime", 0.15f)));

        // ---- Biome caverns ------------------------------------------------
        mod.AddSpawnPool("SnowCavernDay", new SpawnPool(
            ("IceSlime", 0.20f), ("SpikedIceSlime", 0.20f), ("IceBat", 0.20f),
            ("SnowFlinx", 0.10f), ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f)));
        mod.AddSpawnPool("SnowCavernNight", new SpawnPool(
            ("IceBat", 0.25f), ("SpikedIceSlime", 0.20f), ("ArmoredViking", 0.20f),
            ("IcyMerman", 0.20f), ("SnowFlinx", 0.15f)));
        mod.AddSpawnPool("JungleCavernDay", new SpawnPool(
            ("ToxicSludge", 0.25f), ("SpikedJungleSlime", 0.25f), ("ManEater", 0.20f),
            ("Snatcher", 0.15f), ("JungleBat", 0.15f)));
        mod.AddSpawnPool("JungleCavernNight", new SpawnPool(
            ("ToxicSludge", 0.25f), ("SpikedJungleSlime", 0.20f), ("ManEater", 0.15f),
            ("Snatcher", 0.15f), ("JungleBat", 0.25f)));

        // ---- Underworld ---------------------------------------------------
        mod.AddSpawnPool("UnderworldDay", new SpawnPool(
            ("Hellbat", 0.30f), ("Demon", 0.25f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.40f)));
        mod.AddSpawnPool("UnderworldNight", new SpawnPool(
            ("Hellbat", 0.30f), ("Demon", 0.30f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.35f)));

        // ---- Hardmode surface / cavern / structure pools -----------------
        // SpawnTables only selects *Hardmode* pools when Main.IsHardmode is true.
        mod.AddSpawnPool("ForestHardmodeNight", new SpawnPool(
            ("Werewolf", 0.20f), ("WanderingEye", 0.15f), ("GiantFlyingFox", 0.15f),
            ("Zombie", 0.20f), ("DemonEye", 0.20f), ("GreenSlime", 0.05f), ("BlueSlime", 0.05f)));

        mod.AddSpawnPool("SnowHardmodeDay", new SpawnPool(
            ("SnowFlinx", 0.25f), ("IceSlime", 0.20f), ("IceTortoise", 0.20f),
            ("IceElemental", 0.15f), ("SpikedIceSlime", 0.10f), ("BlueSlime", 0.10f)));
        mod.AddSpawnPool("SnowHardmodeNight", new SpawnPool(
            ("IceBat", 0.20f), ("Werewolf", 0.20f), ("IceTortoise", 0.15f),
            ("IceElemental", 0.15f), ("Wolf", 0.10f), ("SpikedIceSlime", 0.10f), ("DemonEye", 0.10f)));

        mod.AddSpawnPool("JungleHardmodeDay", new SpawnPool(
            ("MossHornet", 0.20f), ("Moth", 0.10f), ("Bee", 0.10f), ("Derpling", 0.20f),
            ("ManEater", 0.15f), ("Snatcher", 0.10f), ("JungleBat", 0.15f)));
        mod.AddSpawnPool("JungleHardmodeNight", new SpawnPool(
            ("Moth", 0.20f), ("MossHornet", 0.20f), ("Derpling", 0.15f), ("Bee", 0.10f),
            ("JungleBat", 0.20f), ("Zombie", 0.15f)));

        mod.AddSpawnPool("CorruptionHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.35f), ("Corruptor", 0.20f), ("Clinger", 0.15f),
            ("CursedHammer", 0.15f), ("DemonEye", 0.10f), ("GreenSlime", 0.05f)));
        mod.AddSpawnPool("CorruptionHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.30f), ("Corruptor", 0.20f), ("Clinger", 0.10f),
            ("CursedHammer", 0.20f), ("DemonEye", 0.15f), ("Zombie", 0.05f)));

        mod.AddSpawnPool("CrimsonHardmodeDay", new SpawnPool(
            ("Crimera", 0.30f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FaceMonster", 0.10f),
            ("BloodCrawler", 0.10f), ("CrimsonAxe", 0.15f), ("DemonEye", 0.10f)));
        mod.AddSpawnPool("CrimsonHardmodeNight", new SpawnPool(
            ("Crimera", 0.25f), ("Herpling", 0.15f), ("FloatyGross", 0.10f), ("IchorSticker", 0.15f),
            ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.10f), ("FaceMonster", 0.10f)));
        mod.AddSpawnPool("CorruptionCavernHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.20f), ("Corruptor", 0.15f), ("Clinger", 0.15f), ("CursedHammer", 0.15f),
            ("ArmoredSkeleton", 0.10f), ("DarkCaster", 0.10f), ("CursedSkull", 0.10f), ("MotherSlime", 0.05f)));
        mod.AddSpawnPool("CorruptionCavernHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.20f), ("Corruptor", 0.15f), ("Clinger", 0.10f), ("CursedHammer", 0.20f),
            ("ArmoredSkeleton", 0.10f), ("DarkCaster", 0.10f), ("CursedSkull", 0.10f), ("MotherSlime", 0.05f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeDay", new SpawnPool(
            ("Crimera", 0.20f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FloatyGross", 0.10f),
            ("IchorSticker", 0.20f), ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.05f), ("FaceMonster", 0.05f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeNight", new SpawnPool(
            ("Crimera", 0.20f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FloatyGross", 0.10f),
            ("IchorSticker", 0.20f), ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.05f), ("FaceMonster", 0.05f)));

        mod.AddSpawnPool("HallowHardmodeDay", new SpawnPool(
            ("Pixie", 0.45f), ("RainbowSlime", 0.25f), ("BlueSlime", 0.15f), ("GreenSlime", 0.15f)));
        mod.AddSpawnPool("HallowHardmodeNight", new SpawnPool(
            ("Pixie", 0.35f), ("RainbowSlime", 0.20f), ("WanderingEye", 0.15f),
            ("Zombie", 0.15f), ("DemonEye", 0.15f)));
        mod.AddSpawnPool("HallowCavernHardmodeDay", new SpawnPool(
            ("ChaosElemental", 0.20f), ("EnchantedSword", 0.20f), ("IlluminantBat", 0.15f),
            ("IlluminantSlime", 0.15f), ("Gastropod", 0.15f), ("Pixie", 0.15f)));
        mod.AddSpawnPool("HallowCavernHardmodeNight", new SpawnPool(
            ("ChaosElemental", 0.20f), ("EnchantedSword", 0.20f), ("IlluminantBat", 0.20f),
            ("IlluminantSlime", 0.15f), ("Gastropod", 0.15f), ("Pixie", 0.10f)));

        mod.AddSpawnPool("SnowCavernHardmodeDay", new SpawnPool(
            ("IceTortoise", 0.20f), ("IceElemental", 0.15f), ("IceGolem", 0.05f), ("IceMimic", 0.03f),
            ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f), ("SpikedIceSlime", 0.12f), ("IceBat", 0.15f)));
        mod.AddSpawnPool("SnowCavernHardmodeNight", new SpawnPool(
            ("IceBat", 0.20f), ("IceTortoise", 0.15f), ("IceElemental", 0.15f), ("IceGolem", 0.05f),
            ("IceMimic", 0.05f), ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f), ("SpikedIceSlime", 0.10f)));

        mod.AddSpawnPool("JungleCavernHardmodeDay", new SpawnPool(
            ("GiantTortoise", 0.15f), ("JungleCreeper", 0.15f), ("MossHornet", 0.15f), ("Moth", 0.10f),
            ("Derpling", 0.10f), ("ToxicSludge", 0.15f), ("SpikedJungleSlime", 0.10f),
            ("ManEater", 0.05f), ("Snatcher", 0.05f)));
        mod.AddSpawnPool("JungleCavernHardmodeNight", new SpawnPool(
            ("GiantTortoise", 0.15f), ("JungleCreeper", 0.15f), ("MossHornet", 0.15f), ("Moth", 0.15f),
            ("Derpling", 0.10f), ("ToxicSludge", 0.10f), ("SpikedJungleSlime", 0.05f),
            ("JungleBat", 0.10f), ("Snatcher", 0.05f)));

        // Glowing Mushroom enemies are mixed into the generic Hardmode cavern pool
        // until Glowing Mushroom biome detection exists.
        mod.AddSpawnPool("CavernHardmodeDay", new SpawnPool(
            ("ArmoredSkeleton", 0.20f), ("RuneWizard", 0.10f), ("GiantCursedSkull", 0.10f),
            ("SporeBat", 0.08f), ("SporeSkeleton", 0.07f), ("MushiLadybug", 0.07f),
            ("AnomuraFungus", 0.06f), ("FungiBulb", 0.06f), ("FungoFish", 0.06f),
            ("AngryBones", 0.10f), ("SkeletonArcher", 0.05f), ("MotherSlime", 0.05f)));
        mod.AddSpawnPool("CavernHardmodeNight", new SpawnPool(
            ("ArmoredSkeleton", 0.20f), ("RuneWizard", 0.12f), ("GiantCursedSkull", 0.12f),
            ("SporeBat", 0.08f), ("SporeSkeleton", 0.08f), ("MushiLadybug", 0.07f),
            ("AnomuraFungus", 0.06f), ("FungiBulb", 0.06f), ("FungoFish", 0.06f),
            ("DarkCaster", 0.05f), ("CursedSkull", 0.05f), ("AngryBones", 0.05f)));

        mod.AddSpawnPool("DungeonCavernHardmodeDay", new SpawnPool(
            ("ArmoredSkeleton", 0.12f), ("Paladin", 0.03f), ("SkeletonCommando", 0.15f),
            ("TacticalSkeleton", 0.15f), ("SkeletonSniper", 0.15f), ("Necromancer", 0.12f),
            ("RaggedCaster", 0.12f), ("GiantCursedSkull", 0.10f), ("ShadowFlameApparition", 0.06f)));
        mod.AddSpawnPool("DungeonCavernHardmodeNight", new SpawnPool(
            ("ArmoredSkeleton", 0.12f), ("Paladin", 0.05f), ("SkeletonCommando", 0.15f),
            ("TacticalSkeleton", 0.15f), ("SkeletonSniper", 0.15f), ("Necromancer", 0.10f),
            ("RaggedCaster", 0.12f), ("GiantCursedSkull", 0.10f), ("ShadowFlameApparition", 0.06f)));

        mod.AddSpawnPool("TempleCavernHardmodeDay", new SpawnPool(
            ("Lihzahrd", 0.65f), ("FlyingSnake", 0.35f)));
        mod.AddSpawnPool("TempleCavernHardmodeNight", new SpawnPool(
            ("Lihzahrd", 0.60f), ("FlyingSnake", 0.40f)));

        // Default fallback
        mod.AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
