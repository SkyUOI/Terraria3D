using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLD-INFECTED-SEED-MINING: vanilla SecretSeed.worldIsInfected ("purify this")
/// detection, .wld persistence, world-wide Corruption/Crimson conversion and the
/// InfectedSeed Ebonstone/Crimstone pick-power gate in MiningHitContext.
/// </summary>
[TestSuite]
public partial class InfectedSeedTests
{
    private static Dictionary<string, int> CountBlocks(Generator generator, Vector3I origin, Vector3I size)
    {
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    counts[id] = counts.GetValueOrDefault(id) + 1;
                }
        return counts;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void InfectedSeedFlagPersistenceConversionAndPickGateMatchVanilla()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(WorldPlan.DetectSpecialSeedFlags("purify this").Infected).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("Purify This!").Infected).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("no traps").Infected).IsFalse();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("get fixed boi").Infected).IsFalse();

        string worldName = "InfectedSeedProbe";
        try
        {
            WorldFile.CreateWorld(worldName, "purify this", "Medium", "Classic", "Crimson");
            var data = WorldFile.ReadWorldData(worldName);
            AssertBool(data != null).IsTrue();
            AssertBool(data!.InfectedWorld).IsTrue();
            AssertString(data.WorldEvil).IsEqual("Crimson");

            // Simulate WorldFile.ApplyData -> BiomeDetector.SeedAll load path.
            BiomeDetector.WorldEvil = "Crimson";
            BiomeDetector.SeedAll((int)data.Seed, data.DrunkWorld, data.GetGoodWorld, data.RemixWorld,
                data.NotTheBeesWorld, data.NoTrapsWorld, data.TenthAnniversaryWorld, data.WorldSize,
                data.InfectedWorld);
            AssertBool(WorldPlan.InfectedSeed).IsTrue();

            var ctx = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(0, 20, 0));
            AssertBool(ctx.InfectedSeed).IsTrue();
            AssertInt(MiningSystem.GetPickaxeDamage(25, 35, ctx)).IsEqual(17);
            AssertInt(MiningSystem.GetPickaxeDamage(203, 35, ctx)).IsEqual(17);
            AssertInt(MiningSystem.GetPickaxeDamage(25, 64, ctx)).IsEqual(32);
            var normal = new MiningSystem.MiningHitContext();
            AssertInt(MiningSystem.GetPickaxeDamage(25, 35, normal)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(203, 35, normal)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(25, 64, normal)).IsEqual(0);
        }
        finally
        {
            WorldFile.DeleteWorld(worldName);
            BiomeDetector.WorldEvil = "Corruption";
            BiomeDetector.SeedAll(2111255746);
        }
        AssertBool(WorldPlan.InfectedSeed).IsFalse();

        // Excluded tiles and wall conversion rules from WorldGen.DoWorldIsInfected.
        ushort stone = (ushort)Blocks.Model("Stone");
        ushort grass = (ushort)Blocks.Model("Grass");
        ushort jungleGrass = (ushort)Blocks.Model("JungleGrass");
        AssertBool(jungleGrass > 0 && stone > 0 && grass > 0).IsTrue();
        ushort[] sample = [jungleGrass, stone, grass];
        WorldConvertRules.ApplyInfectedWorld(sample.AsSpan(), Vector3I.Zero, new Vector3I(1, 3, 1),
            WorldConvertRules.Corruption);
        AssertString(Blocks.Id(sample[0])).IsEqual("JungleGrass");
        AssertString(Blocks.Id(sample[1])).IsEqual("Ebonstone");
        AssertString(Blocks.Id(sample[2])).IsEqual("CorruptGrass");

        AssertString(WorldConvertRules.ApplyInfectedWallId("GrassWallUnsafe", WorldConvertRules.Corruption))
            .IsEqual("CorruptGrassWallUnsafe");
        AssertString(WorldConvertRules.ApplyInfectedWallId("GrassWallUnsafe", WorldConvertRules.Crimson))
            .IsEqual("CrimsonGrassWallUnsafe");
        AssertString(WorldConvertRules.ApplyInfectedWallId("JungleWallUnsafe", WorldConvertRules.Corruption))
            .IsEqual("JungleWallUnsafe");

        // Generated LOD0 chunks convert every non-excluded block to the world evil.
        try
        {
            int surface = WorldFeatures.GetPlayableSurfaceY(0, 0);
            var origin = new Vector3I(-24, surface - 40, -24);
            var size = new Vector3I(48, 60, 48);
            var generator = new Generator();

            BiomeDetector.WorldEvil = "Corruption";
            BiomeDetector.SeedAll(12345, infectedWorld: true);
            AssertBool(WorldPlan.InfectedSeed).IsTrue();
            var corrupt = CountBlocks(generator, origin, size);
            AssertInt(corrupt.GetValueOrDefault("Ebonstone")).OverrideFailureMessage(
                "Infected Corruption chunk missing Ebonstone").IsGreater(0);
            AssertInt(corrupt.GetValueOrDefault("CorruptGrass")).OverrideFailureMessage(
                "Infected Corruption chunk missing CorruptGrass").IsGreater(0);
            AssertInt(corrupt.GetValueOrDefault("Stone")).OverrideFailureMessage(
                "Infected Corruption chunk still contains Stone").IsEqual(0);
            AssertInt(corrupt.GetValueOrDefault("Grass")).OverrideFailureMessage(
                "Infected Corruption chunk still contains Grass").IsEqual(0);

            BiomeDetector.WorldEvil = "Crimson";
            BiomeDetector.SeedAll(12345, infectedWorld: true);
            var crimson = CountBlocks(generator, origin, size);
            AssertInt(crimson.GetValueOrDefault("Crimstone")).OverrideFailureMessage(
                "Infected Crimson chunk missing Crimstone").IsGreater(0);
            AssertInt(crimson.GetValueOrDefault("CrimsonGrass")).OverrideFailureMessage(
                "Infected Crimson chunk missing CrimsonGrass").IsGreater(0);
            AssertInt(crimson.GetValueOrDefault("Stone")).OverrideFailureMessage(
                "Infected Crimson chunk still contains Stone").IsEqual(0);
            AssertInt(crimson.GetValueOrDefault("Grass")).OverrideFailureMessage(
                "Infected Crimson chunk still contains Grass").IsEqual(0);
        }
        finally
        {
            BiomeDetector.WorldEvil = "Corruption";
            BiomeDetector.SeedAll(2111255746);
        }
    }
}
