using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-REMIX-MUSHROOM-PLANTS-TILE-71-AND-DROPS: verifies the TileID 71
/// MushroomPlants cutout plant block, vanilla Tiles_71 art, mining stats and
/// WorldGen.KillTile_GetItemDrops case 71/72 drops.
/// </summary>
[TestSuite]
public partial class MushroomPlantsSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void MushroomPlantsBlockAndDropRulesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(Blocks.Exists("MushroomPlants")).OverrideFailureMessage("MushroomPlants registered").IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("MushroomPlants")).OverrideFailureMessage("cutout plant flag").IsTrue();
        int model = Blocks.Model("MushroomPlants");
        AssertInt(model).OverrideFailureMessage("MushroomPlants voxel model").IsNotEqual(0);
        AssertBool(Blocks.IsCuttableModel(model)).OverrideFailureMessage("MushroomPlants cuttable").IsTrue();
        AssertString(Blocks.DropItemId("MushroomPlants")).IsEqual("GlowingMushroom");
        AssertInt(Blocks.TileId("MushroomPlants")).OverrideFailureMessage("MushroomPlants tile 71").IsEqual(71);
        // Tile 71 is in Main.tileCut (cut instantly by Player.ItemCheck_CutTiles/CutPlant), not tileNoFail.
        AssertBool(MiningSystem.IsNoFailTile(71)).OverrideFailureMessage("Tile 71 is tileCut, not tileNoFail").IsFalse();
        AssertInt(MiningSystem.GetPickaxeDamage(71, 35, default)).IsEqual(35);

        var tex = LocalAssets.Image("Tiles_71");
        AssertObject(tex).OverrideFailureMessage("Tiles_71 texture load").IsNotNull();
        AssertObject(tex?.GetImage()).OverrideFailureMessage("Tiles_71 image decode").IsNotNull();

        AssertBool(items.ContainsKey("GlowingMushroom")).IsTrue();
        AssertBool(items.ContainsKey("MushroomGrassSeeds")).IsTrue();
        AssertBool(PlantDropRules.IsSeedDroppingPlant("MushroomPlants")).IsFalse();
        AssertBool(PlantDropRules.IsHayDroppingPlant("MushroomPlants")).IsTrue();
        AssertInt(PlantDropRules.SickleHayDropCount("MushroomPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.SickleHayDropCount("MushroomPlants", 1)).IsEqual(2);

        // Vanilla case 71/72: Next(40)==0 -> MushroomGrassSeeds; else Next(2)==0 -> GlowingMushroom.
        var seeds = PlantDropRules.MushroomPlantDrops("MushroomPlants", 0, 1);
        AssertInt(seeds.Seeds).IsEqual(1);
        AssertInt(seeds.Mushrooms).IsEqual(0);
        var mushroom = PlantDropRules.MushroomPlantDrops("MushroomPlants", 1, 0);
        AssertInt(mushroom.Seeds).IsEqual(0);
        AssertInt(mushroom.Mushrooms).IsEqual(1);
        var nothing = PlantDropRules.MushroomPlantDrops("MushroomPlants", 5, 1);
        AssertInt(nothing.Seeds).IsEqual(0);
        AssertInt(nothing.Mushrooms).IsEqual(0);
        var other = PlantDropRules.MushroomPlantDrops("GlowingMushroomBlock", 0, 0);
        AssertInt(other.Seeds).IsEqual(0);
        AssertInt(other.Mushrooms).IsEqual(0);
    }
}
