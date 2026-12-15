using Terraria3D.entities.spawning;

namespace Terraria3D.content.vanilla.world;

/// <summary>Biome and day/night spawn pools.</summary>
internal static class VanillaSpawnPools
{
    public static void SetupContent(TerrariaMod mod)
    {
        mod.AddSpawnPool("ForestDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        mod.AddSpawnPool("ForestNight", new SpawnPool(
            ("Zombie", 0.45f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.1f),
            ("BlueSlime", 0.1f)));

        mod.AddSpawnPool("DesertDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        mod.AddSpawnPool("DesertNight", new SpawnPool(
            ("Zombie", 0.4f),
            ("DemonEye", 0.4f),
            ("GreenSlime", 0.2f)));

        mod.AddSpawnPool("SnowDay", new SpawnPool(
            ("BlueSlime", 0.5f),
            ("GreenSlime", 0.3f)));

        mod.AddSpawnPool("SnowNight", new SpawnPool(
            ("Zombie", 0.4f),
            ("DemonEye", 0.4f),
            ("BlueSlime", 0.2f)));

        mod.AddSpawnPool("JungleDay", new SpawnPool(
            ("GreenSlime", 0.6f),
            ("BlueSlime", 0.2f)));

        mod.AddSpawnPool("JungleNight", new SpawnPool(
            ("Zombie", 0.35f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.3f)));

        mod.AddSpawnPool("CorruptionDay", new SpawnPool(
            ("EaterOfSouls", 0.65f), ("DemonEye", 0.20f), ("GreenSlime", 0.15f)));
        mod.AddSpawnPool("CorruptionNight", new SpawnPool(
            ("EaterOfSouls", 0.55f), ("DemonEye", 0.35f), ("Zombie", 0.10f)));
        mod.AddSpawnPool("CrimsonDay", new SpawnPool(
            ("Crimera", 0.65f), ("DemonEye", 0.20f), ("GreenSlime", 0.15f)));
        mod.AddSpawnPool("CrimsonNight", new SpawnPool(
            ("Crimera", 0.55f), ("DemonEye", 0.35f), ("Zombie", 0.10f)));

        // Default fallback
        mod.AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
