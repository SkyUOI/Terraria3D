using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-LUCKY-CLOVER-HALLOWED-PLANTS: vanilla WorldGen.KillTile_DropBait tile 73
/// (frameX &lt; 108) Lucky Clover 5574 at Next(1000)==0, tile 73 seed drop 1/2 with
/// Blowpipe/Blowgun, Sickle Hay Next(2,5) 2..4, and Shimmer LuckyClover -> WiltedClover 5575.
/// </summary>
[TestSuite]
public partial class HallowedPlantLuckyCloverTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HallowedPlantsAndLuckyCloverRulesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId) in new[] { ("LuckyClover", 5574), ("WiltedClover", 5575) })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }
        AssertInt(Trade.BuyPrice("LuckyClover")).IsEqual(25000);
        AssertString(ShimmerTransforms.GetDirectTarget("LuckyClover", null)).IsEqual("WiltedClover");
        var resolved = ShimmerTransforms.Resolve("LuckyClover", 1, null);
        AssertString(resolved.NewItemId).IsEqual("WiltedClover");

        AssertBool(Blocks.Exists("HallowedPlants")).OverrideFailureMessage("Missing HallowedPlants block").IsTrue();
        int model = Blocks.Model("HallowedPlants");
        AssertInt(model).OverrideFailureMessage("Missing HallowedPlants voxel model").IsGreater(0);
        AssertBool(BlockPalette.IsCutoutPlant("HallowedPlants")).IsTrue();
        AssertBool(Blocks.IsCuttableModel(model)).IsTrue();
        AssertBool(Blocks.Info("HallowedPlants").IsSolid).IsFalse();
        AssertBool(ResourceLoader.Exists("res://resources/images/Tiles_73.png"))
            .OverrideFailureMessage("Missing Tiles_73.png source for HallowedPlants atlas").IsTrue();

        // KillTile_ShouldDropSeeds + KillTile_GetItemDrops case 73.
        AssertBool(PlantDropRules.IsSeedDroppingPlant("HallowedPlants")).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("HallowedPlants", 0, true, false)).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("HallowedPlants", 0, false, true)).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("HallowedPlants", 0, false, false)).IsFalse();
        AssertBool(PlantDropRules.ShouldDropSeeds("HallowedPlants", 1, true, true)).IsFalse();

        // KillTile_DropBait tile 73 Next(1000) == 0 -> Lucky Clover 5574.
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 1)).IsEqual(0);
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 999)).IsEqual(0);
        foreach (string other in new[] { "TallGrass", "JungleRose", "Vines", "Grass", "" })
            AssertInt(PlantDropRules.LuckyCloverDropCount(other, 0)).IsEqual(0);

        // Player.ItemCheck_CutTiles Sickle case 73: Next(2,5) -> 2..4 Hay.
        AssertBool(PlantDropRules.IsHayDroppingPlant("HallowedPlants")).IsTrue();
        AssertInt(PlantDropRules.SickleHayDropCount("HallowedPlants", 0)).IsEqual(2);
        AssertInt(PlantDropRules.SickleHayDropCount("HallowedPlants", 1)).IsEqual(3);
        AssertInt(PlantDropRules.SickleHayDropCount("HallowedPlants", 2)).IsEqual(4);
        AssertInt(PlantDropRules.SickleHayDropCount("TallGrass", 0)).IsEqual(1);
        AssertInt(PlantDropRules.SickleHayDropCount("TallGrass", 1)).IsEqual(2);
    }
}
