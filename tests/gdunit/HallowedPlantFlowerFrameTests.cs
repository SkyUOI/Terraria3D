using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-HALLOWED-FLOWER-FRAME: vanilla tile 73 Plants2 frameX>=108 flower frames
/// map to an independent HallowedPlants cutout model; only frameX<108 rolls Lucky Clover,
/// while FlowerBoots applies the 10000x DropBait boost only to flower frames.
/// </summary>
[TestSuite]
public partial class HallowedPlantFlowerFrameTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FlowerFrameModelAliasAndTile73RulesMatchVanilla()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        int baseModel = Blocks.Model("HallowedPlants");
        int flowerModel = Blocks.Model(BlockPalette.HallowedPlantFlowerAlias);
        AssertInt(baseModel).OverrideFailureMessage("missing base HallowedPlants model").IsGreater(0);
        AssertInt(flowerModel).OverrideFailureMessage("missing HallowedPlants flower model alias").IsGreater(0);
        AssertInt(flowerModel).OverrideFailureMessage(
            "flower model must be appended after legacy base model IDs").IsGreater(baseModel);
        AssertString(Blocks.Id(flowerModel)).IsEqual("HallowedPlants");
        AssertInt(Blocks.HallowedPlantsFlowerModel).IsEqual(flowerModel);
        AssertBool(Blocks.IsHallowedPlantsFlowerModel(flowerModel)).IsTrue();
        AssertBool(Blocks.IsHallowedPlantsFlowerModel(baseModel)).IsFalse();
        AssertBool(Blocks.IsHallowedPlantsFlowerModel(0)).IsFalse();
        AssertBool(Blocks.IsCuttableModel(flowerModel)).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "HallowedGrass", Blocks.Model("HallowedGrass"))).IsTrue();
        AssertBool(Blocks.Library.GetModel((uint)flowerModel) is VoxelBlockyModelMesh)
            .OverrideFailureMessage("flower frame must use a cutout mesh model").IsTrue();

        // Lucky Clover is tile 73 frameX<108 only (DropBait num3 = 1000).
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 0, flowerFrame: false)).IsEqual(1);
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 1, flowerFrame: false)).IsEqual(0);
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 0, flowerFrame: true)).IsEqual(0);

        var baseChances = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: false, flowerBoots: false);
        AssertInt(baseChances.WormDenominator).IsEqual(200);
        AssertInt(baseChances.GrasshopperDenominator).IsEqual(50);
        AssertInt(baseChances.LuckyCloverDenominator).IsEqual(1000);

        var flowerChances = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: true, flowerBoots: false);
        AssertInt(flowerChances.WormDenominator).IsEqual(200);
        AssertInt(flowerChances.GrasshopperDenominator).IsEqual(50);
        AssertInt(flowerChances.LuckyCloverDenominator).IsEqual(0);

        var flowerBoots = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: true, flowerBoots: true);
        AssertInt(flowerBoots.WormDenominator).IsEqual(2_000_000);
        AssertInt(flowerBoots.GrasshopperDenominator).IsEqual(500_000);
        AssertInt(flowerBoots.LuckyCloverDenominator).IsEqual(0);

        var baseBoots = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: false, flowerBoots: true);
        AssertInt(baseBoots.WormDenominator).IsEqual(200);
        AssertInt(baseBoots.GrasshopperDenominator).IsEqual(50);
        AssertInt(baseBoots.LuckyCloverDenominator).IsEqual(1000);
    }
}
