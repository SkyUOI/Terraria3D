using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-DISPLAY-FURNITURE-CONTENT: pure vanilla fit predicate audit for TEItemFrame,
/// TEDeadCellsDisplayJar, TEWeaponsRack and TEFoodPlatter.
/// </summary>
[TestSuite]
public partial class DisplayFurnitureRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DisplayFurnitureIdsAndItemFrameJarPredicatesMatchVanilla()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);

        foreach (string id in new[] { "ItemFrame", "WeaponRack", "FoodPlatter", "DeadCellsDisplayJar" })
            AssertBool(DisplayFurnitureRules.IsSingleSlotDisplay(id)).OverrideFailureMessage(id).IsTrue();
        foreach (string id in new[] { "Mannequin", "Womannquin", "HatRack", "WoodenTable", "", null })
            AssertBool(DisplayFurnitureRules.IsSingleSlotDisplay(id))
                .OverrideFailureMessage($"unexpected single-slot display '{id ?? "null"}'").IsFalse();

        foreach (string id in new[] { "WoodenSword", "Apple", "DirtBlock", "WoodFishingPole" })
        {
            AssertBool(DisplayFurnitureRules.Fits("ItemFrame", new ItemStack(id, 1)))
                .OverrideFailureMessage($"ItemFrame should fit {id}").IsTrue();
            AssertBool(DisplayFurnitureRules.Fits("DeadCellsDisplayJar", new ItemStack(id, 1)))
                .OverrideFailureMessage($"DisplayJar should fit {id}").IsTrue();
        }
        AssertBool(DisplayFurnitureRules.Fits("ItemFrame", ItemStack.Empty)).IsFalse();
        AssertBool(DisplayFurnitureRules.Fits("DeadCellsDisplayJar", new ItemStack("UnregisteredFakeItem", 1)))
            .IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WeaponRackAndFoodPlatterFitTablesMatchVanillaSets()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);

        // TEWeaponsRack: damage>0 + useStyle!=0 (weapons/tools), fishingPole>0, or vanilla
        // ItemID.Sets.CanBePlacedOnWeaponRacks (Bomb 166 should pass even without damage).
        foreach (string id in new[] { "WoodenSword", "CopperPickaxe", "WoodFishingPole", "Bomb" })
            AssertBool(DisplayFurnitureRules.FitsWeaponRack(new ItemStack(id, 1)))
                .OverrideFailureMessage($"WeaponRack should fit {id}").IsTrue();
        foreach (string id in new[] { "Apple", "DirtBlock", "Gel", "Shackle" })
            AssertBool(DisplayFurnitureRules.FitsWeaponRack(new ItemStack(id, 1)))
                .OverrideFailureMessage($"WeaponRack should reject {id}").IsFalse();
        AssertBool(DisplayFurnitureRules.FitsWeaponRack(new ItemStack("WoodenSword", 0))).IsFalse();

        // TEFoodPlatter: vanilla ItemID.Sets.IsFood exact IDs + 3D food fallback.
        foreach (string id in new[] { "Apple", "BowlofSoup", "Sake", "Eggnog", "ChocolateChipCookie" })
            AssertBool(DisplayFurnitureRules.FitsFoodPlatter(new ItemStack(id, 1)))
                .OverrideFailureMessage($"FoodPlatter should fit {id}").IsTrue();
        foreach (string id in new[] { "WoodenSword", "DirtBlock", "BottledWater", "LesserHealingPotion", "SakeDummy" })
            AssertBool(DisplayFurnitureRules.FitsFoodPlatter(new ItemStack(id, 1)))
                .OverrideFailureMessage($"FoodPlatter should reject {id}").IsFalse();
        AssertBool(DisplayFurnitureRules.IsFoodItem(null)).IsFalse();
        AssertBool(DisplayFurnitureRules.IsFoodItem("")).IsFalse();
    }
}
