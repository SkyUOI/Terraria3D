using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-ASHPLANTS-TILE-637-AND-DROPS: verifies the TileID 637 AshPlants cutout
/// Underworld flora block, vanilla Tiles_637 art, mining stats and
/// WorldGen.KillTile_GetItemDrops case 637 drops plus Sickle Hay parity.
/// </summary>
[TestSuite]
public partial class AshPlantsSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AshPlantsBlockAndDropRulesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(Blocks.Exists("AshPlants")).OverrideFailureMessage("AshPlants registered").IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("AshPlants")).OverrideFailureMessage("cutout plant flag").IsTrue();
        AssertBool(BlockPalette.SupportsShaping("AshPlants")).OverrideFailureMessage("cutout plants are unshaped").IsFalse();
        int model = Blocks.Model("AshPlants");
        AssertInt(model).OverrideFailureMessage("AshPlants voxel model").IsNotEqual(0);
        AssertBool(Blocks.IsCuttableModel(model)).OverrideFailureMessage("AshPlants cuttable").IsTrue();
        AssertString(Blocks.DropItemId("AshPlants") ?? string.Empty)
            .OverrideFailureMessage("case 637 has no guaranteed drop item").IsEqual(string.Empty);
        AssertInt(Blocks.TileId("AshPlants")).OverrideFailureMessage("AshPlants tile 637").IsEqual(637);
        AssertBool(MiningSystem.IsNoFailTile(637)).OverrideFailureMessage("Tile 637 is tileNoFail").IsTrue();
        AssertInt(MiningSystem.GetPickaxeDamage(637, 35, default)).IsEqual(135);

        var tex = LocalAssets.Image("Tiles_637");
        AssertObject(tex).OverrideFailureMessage("Tiles_637 texture load").IsNotNull();
        var image = tex?.GetImage();
        AssertObject(image).OverrideFailureMessage("Tiles_637 image decode").IsNotNull();
        AssertInt(image?.GetWidth() ?? 0).IsEqual(198);
        AssertInt(image?.GetHeight() ?? 0).IsEqual(22);

        // All 11 Tiles_637 frames are appended as plant model variants aliased to AshPlants.
        AssertInt(BlockPalette.AshPlantFrameCount).IsEqual(11);
        var variantModels = new HashSet<int>();
        for (int frame = 0; frame < BlockPalette.AshPlantFrameCount; frame++)
        {
            int frameModel = frame == 0 ? model : Blocks.Model($"ashplants_f{frame}");
            AssertInt(frameModel).OverrideFailureMessage($"AshPlants frame {frame} model").IsNotEqual(0);
            AssertBool(variantModels.Add(frameModel)).OverrideFailureMessage($"AshPlants frame {frame} unique model").IsTrue();
            AssertString(Blocks.Id(frameModel)).OverrideFailureMessage($"frame {frame} maps back to AshPlants").IsEqual("AshPlants");
            AssertBool(Blocks.IsCuttableModel(frameModel)).IsTrue();
        }
        AssertInt(variantModels.Count).IsEqual(11);

        AssertBool(items.ContainsKey("AshGrassSeeds")).IsTrue();
        AssertBool(PlantDropRules.IsSeedDroppingPlant("AshPlants")).IsFalse();
        AssertBool(PlantDropRules.IsHayDroppingPlant("AshPlants")).IsTrue();
        AssertInt(PlantDropRules.SickleHayDropCount("AshPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.SickleHayDropCount("AshPlants", 1)).IsEqual(2);

        // Vanilla case 637: Main.rand.Next(100) == 0 -> AshGrassSeeds 5214, else nothing.
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshPlants", 1)).IsEqual(0);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshPlants", 42)).IsEqual(0);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshPlants", 99)).IsEqual(0);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("MushroomPlants", 0)).IsEqual(0);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshGrass", 0)).IsEqual(0);
    }
}
