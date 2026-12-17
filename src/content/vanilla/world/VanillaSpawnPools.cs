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

        // Default fallback
        mod.AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
