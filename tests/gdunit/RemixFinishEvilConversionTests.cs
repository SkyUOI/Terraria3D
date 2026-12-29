using GdUnit4;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-REMIX-FINISHREMIX-EVIL-SURFACE-AND-OUTER-STRIPS: verifies the vanilla
/// FinishRemixWorld / SpreadingGrass surface + outer 1/7 strip evil conversion sets
/// (WorldGen.Convert type 1 Corruption / type 4 Crimson) and the compressed 3D mapping:
/// horizontal worldSurface line Y=6, outer strips |x| >= 129, Drunk+Remix X-half split.
/// </summary>
[TestSuite]
public partial class RemixFinishEvilConversionTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void RemixFinishEvilSurfaceAndOuterStripConversionMatchesVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        ushort Model(string id)
        {
            int model = Blocks.Model(id);
            AssertInt(model).OverrideFailureMessage($"Missing block model {id}").IsNotEqual(0);
            return (ushort)model;
        }

        ushort Convert(string sourceId, int worldX, int worldY) =>
            WorldFeatures.RemixFinishConvertBlock(Model(sourceId), worldX, worldY);

        void Expect(string sourceId, int worldX, int worldY, string expectedId) =>
            AssertString(Blocks.Id(Convert(sourceId, worldX, worldY)))
                .OverrideFailureMessage($"{sourceId} at ({worldX},{worldY}) -> {expectedId}")
                .IsEqual(expectedId);

        // Compressed mapping thresholds.
        AssertInt(WorldPlan.RemixWorldSurfaceBuffer).IsEqual(14);
        AssertInt(WorldPlan.RemixFinishWorldSurfaceLineY).IsEqual(6);
        AssertInt(WorldPlan.RemixOuterEvilStripMinAbsX).IsEqual(129);
        AssertBool(WorldPlan.IsInRemixOuterEvilStrip(128)).IsFalse();
        AssertBool(WorldPlan.IsInRemixOuterEvilStrip(129)).IsTrue();
        AssertBool(WorldPlan.IsInRemixOuterEvilStrip(-129)).IsTrue();
        AssertBool(WorldPlan.IsInRemixOuterEvilStrip(-128)).IsFalse();

        // Corruption Remix world (seed 2026).
        BiomeDetector.WorldEvil = "Corruption";
        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: true);
        AssertBool(WorldPlan.RemixTerrainActive).OverrideFailureMessage("Remix flags active").IsTrue();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(0, 7)).OverrideFailureMessage("Above line converts").IsTrue();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(0, 6)).OverrideFailureMessage("At line stays normal").IsFalse();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(0, -400)).IsFalse();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(129, -400)).OverrideFailureMessage("Outer strip all depths").IsTrue();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(-129, -400)).IsTrue();
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(-128, -400)).IsFalse();

        // TileID.Sets.Conversion sets for type 1 (Corruption).
        Expect("Grass", 129, -400, "CorruptGrass");
        Expect("CorruptGrass", 129, -400, "CorruptGrass");
        Expect("CrimsonGrass", 129, -400, "CorruptGrass");
        Expect("HallowedGrass", 129, -400, "CorruptGrass");
        // Vanilla TileID.Sets.Conversion maps JungleGrass to the evil jungle variants (661/662).
        Expect("JungleGrass", 129, -400, "CorruptJungleGrass");
        Expect("CorruptJungleGrass", 129, -400, "CorruptJungleGrass");
        Expect("CrimsonJungleGrass", 129, -400, "CorruptJungleGrass");
        foreach (string stoneId in new[] { "Stone", "Ebonstone", "Crimstone", "Pearlstone" })
            Expect(stoneId, 129, -400, "Ebonstone");
        foreach (string iceId in new[] { "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock" })
            Expect(iceId, 129, -400, "PurpleIceBlock");
        foreach (string sandId in new[] { "Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand" })
            Expect(sandId, 129, -400, "EbonsandBlock");
        foreach (string hardenedId in new[]
                 { "HardenedSand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand" })
            Expect(hardenedId, 129, -400, "CorruptHardenedSand");
        foreach (string sandstoneId in new[]
                 { "Sandstone", "CorruptSandstone", "CrimsonSandstone", "HallowSandstone" })
            Expect(sandstoneId, 129, -400, "CorruptSandstone");
        // Not in TileID.Sets.Conversion stone/grass/etc groups.
        foreach (string unchanged in new[] { "Dirt", "Mud", "Snow", "ClayBlock", "AshBlock", "FleshBlock", "HellstoneOre" })
            Expect(unchanged, 129, -400, unchanged);

        // Top surface conversion boundary and center outer-strip boundary.
        Expect("Stone", 0, 50, "Ebonstone");
        Expect("Stone", 0, 7, "Ebonstone");
        Expect("Stone", 0, 6, "Stone");
        Expect("Grass", 0, 7, "CorruptGrass");
        Expect("Grass", 0, 6, "Grass");
        Expect("Stone", 128, -400, "Stone");
        Expect("Stone", -128, -400, "Stone");
        Expect("Stone", 129, -400, "Ebonstone");
        Expect("Stone", -129, -400, "Ebonstone");

        // Crimson Remix world (TileID.Sets.Conversion type 4 targets).
        BiomeDetector.WorldEvil = "Crimson";
        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: true);
        Expect("Grass", 0, 7, "CrimsonGrass");
        Expect("CorruptGrass", 129, -400, "CrimsonGrass");
        Expect("CrimsonGrass", 129, -400, "CrimsonGrass");
        Expect("HallowedGrass", 129, -400, "CrimsonGrass");
        Expect("JungleGrass", 129, -400, "CrimsonJungleGrass");
        Expect("CorruptJungleGrass", 129, -400, "CrimsonJungleGrass");
        Expect("CrimsonJungleGrass", 129, -400, "CrimsonJungleGrass");
        foreach (string stoneId in new[] { "Stone", "Ebonstone", "Crimstone", "Pearlstone" })
            Expect(stoneId, 129, -400, "Crimstone");
        foreach (string iceId in new[] { "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock" })
            Expect(iceId, 129, -400, "RedIceBlock");
        foreach (string sandId in new[] { "Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand" })
            Expect(sandId, 129, -400, "CrimsandBlock");
        foreach (string hardenedId in new[]
                 { "HardenedSand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand" })
            Expect(hardenedId, 129, -400, "CrimsonHardenedSand");
        foreach (string sandstoneId in new[]
                 { "Sandstone", "CorruptSandstone", "CrimsonSandstone", "HallowSandstone" })
            Expect(sandstoneId, 129, -400, "CrimsonSandstone");
        foreach (string unchanged in new[] { "Dirt", "Mud", "Snow", "ClayBlock", "AshBlock", "FleshBlock", "HellstoneOre" })
            Expect(unchanged, 129, -400, unchanged);

        // Drunk+Remix splits the target evil by world X half using GenVars.crimsonLeft.
        BiomeDetector.WorldEvil = "Corruption";
        BiomeDetector.SeedAll(2026, drunkWorld: true, getGoodWorld: false, remixWorld: true);
        AssertBool(WorldPlan.RemixCrimsonLeftFor(2026)).IsFalse();
        Expect("Stone", -5, 7, "Ebonstone");
        Expect("Stone", 5, 7, "Crimstone");
        Expect("Stone", 0, 7, "Ebonstone");
        Expect("Grass", -129, -400, "CorruptGrass");
        Expect("Grass", 129, -400, "CrimsonGrass");
        Expect("Sand", -129, -400, "EbonsandBlock");
        Expect("Sand", 129, -400, "CrimsandBlock");

        BiomeDetector.SeedAll(5162020, drunkWorld: true, getGoodWorld: false, remixWorld: true);
        AssertBool(WorldPlan.RemixCrimsonLeftFor(5162020)).IsTrue();
        Expect("Stone", -5, 7, "Crimstone");
        Expect("Stone", 5, 7, "Ebonstone");
        Expect("Stone", 0, 7, "Ebonstone"); // strict < left check leaves x=0 Corruption.
        Expect("Grass", -129, -400, "CrimsonGrass");
        Expect("Grass", 129, -400, "CorruptGrass");

        // Non-Remix worlds never run FinishRemixWorld conversion.
        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: false);
        AssertBool(WorldFeatures.IsRemixFinishEvilCell(0, 1000)).IsFalse();
        Expect("Stone", 0, 1000, "Stone");
        Expect("Grass", 129, -400, "Grass");
        Expect("Sand", -190, -400, "Sand");
        BiomeDetector.WorldEvil = "Corruption";
    }
}
