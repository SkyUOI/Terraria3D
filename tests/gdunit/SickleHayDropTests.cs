using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SICKLE-HAY-DROP: verifies vanilla 1.4.8.5 Player.ItemCheck_CutTiles
/// Sickle (1786) branch: cut grass/flower plants drop Hay (1727) x Next(1,3) (1..2);
/// CobwebBlock and non-plants yield no Hay.
/// </summary>
[TestSuite]
public partial class SickleHayDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SickleHayDropRulesAndItemRegistrationMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("Hay")).OverrideFailureMessage("Missing Hay item").IsTrue();
        AssertBool(items.ContainsKey("Sickle")).OverrideFailureMessage("Missing Sickle item").IsTrue();
        AssertInt(items["Hay"].MaxStack).OverrideFailureMessage("Hay maxStack 999").IsEqual(999);
        AssertBool(items["Hay"].Category == ItemCategory.Material).IsTrue();
        AssertInt(items["Sickle"].Damage).OverrideFailureMessage("Item.cs Sickle damage 9").IsEqual(9);
        AssertObject(ItemIcons.Icon("Hay")).OverrideFailureMessage("Hay icon missing (Item_1727)").IsNotNull();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_1727.png"))
            .OverrideFailureMessage("Missing vanilla Item_1727.png").IsTrue();
        AssertObject(ItemArt.Icon("Hay")).OverrideFailureMessage("ItemArt Hay icon missing").IsNotNull();
        string nameKey = "Items.ItemName.Hay";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                   !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized Hay name").IsTrue();

        foreach (string plant in new[] { "TallGrass", "YellowMarigold", "SkyBlueFlower" })
        {
            AssertBool(PlantDropRules.IsHayDroppingPlant(plant)).OverrideFailureMessage(
                $"{plant} should drop Hay with Sickle").IsTrue();
            AssertInt(PlantDropRules.SickleHayDropCount(plant, 0)).OverrideFailureMessage(
                $"{plant} Next(1,3) low roll 1").IsEqual(1);
            AssertInt(PlantDropRules.SickleHayDropCount(plant, 1)).OverrideFailureMessage(
                $"{plant} Next(1,3) high roll 2").IsEqual(2);
        }
        foreach (string other in new[] { "CobwebBlock", "Grass", "Vines", "AbigailsFlower", "", null })
        {
            AssertBool(PlantDropRules.IsHayDroppingPlant(other)).OverrideFailureMessage(
                $"{other ?? "null"} must not be a Sickle Hay plant").IsFalse();
            AssertInt(PlantDropRules.SickleHayDropCount(other, 0)).IsEqual(0);
            AssertInt(PlantDropRules.SickleHayDropCount(other, 1)).IsEqual(0);
        }
    }
}
