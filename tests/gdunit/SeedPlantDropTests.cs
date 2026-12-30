using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SEED-GRASS-DROP: verifies vanilla 1.4.6.2
/// WorldGen.KillTile_ShouldDropSeeds and KillTile_GetItemDrops case 3/73:
/// breaking wild grass/flower tiles drops 1 Seed (283) at 1/2 chance when the
/// player carries Blowpipe (281) or Blowgun (986).
/// </summary>
[TestSuite]
public partial class SeedPlantDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SeedItemAndGrassPlantDropRulesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("Seed")).OverrideFailureMessage("Missing Seed item").IsTrue();
        AssertObject(ItemIcons.Icon("Seed")).OverrideFailureMessage("Missing Seed icon").IsNotNull();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_283.png"))
            .OverrideFailureMessage("Missing vanilla icon Item_283.png").IsTrue();
        string nameKey = "Items.ItemName.Seed";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                   !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized Seed name").IsTrue();
        AssertBool(items["Seed"].Category == ItemCategory.Ammo).OverrideFailureMessage("Seed category").IsTrue();
        AssertInt(items["Seed"].MaxStack).OverrideFailureMessage("Seed max stack").IsEqual(999);
        AssertInt(items["Seed"].Damage).OverrideFailureMessage("Item.cs Seed damage 4").IsEqual(4);
        AssertBool(items.ContainsKey("Blowpipe")).OverrideFailureMessage("Missing Blowpipe").IsTrue();
        AssertBool(items.ContainsKey("Blowgun")).OverrideFailureMessage("Missing Blowgun").IsTrue();

        foreach (string plant in new[] { "TallGrass", "YellowMarigold", "SkyBlueFlower" })
            AssertBool(PlantDropRules.IsSeedDroppingPlant(plant)).OverrideFailureMessage(
                $"{plant} is a tile 3/73 seed-dropping plant").IsTrue();
        foreach (string other in new[] { "CobwebBlock", "Grass", "Vines", "" })
            AssertBool(PlantDropRules.IsSeedDroppingPlant(other)).OverrideFailureMessage(
                $"{other} must not use seed drops").IsFalse();

        // Next(2) == 0 and HasItem(Blowpipe) || HasItem(Blowgun).
        AssertBool(PlantDropRules.ShouldDropSeeds("TallGrass", 0, true, false)).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("YellowMarigold", 0, false, true)).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("SkyBlueFlower", 0, true, true)).IsTrue();
        AssertBool(PlantDropRules.ShouldDropSeeds("TallGrass", 0, false, false)).IsFalse();
        AssertBool(PlantDropRules.ShouldDropSeeds("TallGrass", 1, true, true)).IsFalse();
        AssertBool(PlantDropRules.ShouldDropSeeds("CobwebBlock", 0, true, true)).IsFalse();
        AssertBool(PlantDropRules.ShouldDropSeeds("Grass", 0, true, true)).IsFalse();
        AssertBool(PlantDropRules.ShouldDropSeeds((string?)null, 0, true, true)).IsFalse();
    }
}
