namespace Terraria3D.content.vanilla.world;

/// <summary>Biome generation metadata (Forest, Desert, Snow, Jungle, Corruption, Crimson, Hallow, Aether).</summary>
internal static class VanillaBiomes
{
    public static void SetupContent(TerrariaMod mod)
    {
        mod.AddBiome("Forest", new BiomeInfo(
            Name: "Forest",
            SurfaceBlock: "Grass",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Stone",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 0));

        mod.AddBiome("Desert", new BiomeInfo(
            Name: "Desert",
            SurfaceBlock: "Sand",
            SubsurfaceBlock: "Sand",
            UndergroundBlock: "Sandstone",
            HeightMultiplier: 0.75f,
            BaseHeightOffset: -2f,
            TempThreshold: 0.35f,
            HumidThreshold: -0.1f,
            BlockThreshold: 100));

        mod.AddBiome("Snow", new BiomeInfo(
            Name: "Snow",
            SurfaceBlock: "Snow",
            SubsurfaceBlock: "Snow",
            UndergroundBlock: "Ice",
            HeightMultiplier: 1.15f,
            BaseHeightOffset: 6f,
            TempThreshold: -0.35f,
            HumidThreshold: 0f,
            BlockThreshold: 150));

        mod.AddBiome("Jungle", new BiomeInfo(
            Name: "Jungle",
            SurfaceBlock: "JungleGrass",
            SubsurfaceBlock: "Mud",
            UndergroundBlock: "Mud",
            HeightMultiplier: 1.05f,
            BaseHeightOffset: 2f,
            TempThreshold: 0.1f,
            HumidThreshold: 0.3f,
            BlockThreshold: 80));

        mod.AddBiome("Mushroom", new BiomeInfo(
            Name: "Mushroom",
            SurfaceBlock: "MushroomGrass",
            SubsurfaceBlock: "Mud",
            UndergroundBlock: "Mud",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 80));

        mod.AddBiome("Corruption", new BiomeInfo(
            Name: "Corruption",
            SurfaceBlock: "CorruptGrass",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Ebonstone",
            HeightMultiplier: 1.1f,
            BaseHeightOffset: -2f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 200));

        mod.AddBiome("Crimson", new BiomeInfo(
            Name: "Crimson",
            SurfaceBlock: "CrimsonGrass",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Crimstone",
            HeightMultiplier: 1.08f,
            BaseHeightOffset: -1f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 200));

        mod.AddBiome("Hallow", new BiomeInfo(
            Name: "Hallow",
            SurfaceBlock: "HallowedGrass",
            SubsurfaceBlock: "Pearlstone",
            UndergroundBlock: "Pearlstone",
            HeightMultiplier: 1.1f,
            BaseHeightOffset: -1f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 90));

        mod.AddBiome("Aether", new BiomeInfo(
            Name: "Aether",
            SurfaceBlock: "Pearlstone",
            SubsurfaceBlock: "ShimmerBlock",
            UndergroundBlock: "Pearlstone",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 80));

        // Structure biomes detected from placed/generated Dungeon and Temple bricks.
        mod.AddBiome("Dungeon", new BiomeInfo(
            Name: "Dungeon",
            SurfaceBlock: "BlueDungeonBrick",
            SubsurfaceBlock: "BlueDungeonBrick",
            UndergroundBlock: "BlueDungeonBrick",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 24));

        mod.AddBiome("Temple", new BiomeInfo(
            Name: "Temple",
            SurfaceBlock: "LihzahrdBrick",
            SubsurfaceBlock: "LihzahrdBrick",
            UndergroundBlock: "LihzahrdBrick",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 16));
    }
}
