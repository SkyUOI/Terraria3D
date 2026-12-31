using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-BEENADE-TYPO-SOURCE: fixes the legacy "Beeenade" typo to the vanilla
/// Beenade (ItemID 1130, Item.cs damage 12 / consumable ranged), Iron Anvil recipe
/// Grenade + Bee Wax (Recipe.cs line 913), and Queen Bee 3/4 10-30 drop / bag loot.
/// </summary>
[TestSuite]
public partial class BeenadeSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BeenadeRegistrationRecipeAndDropSourcesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertBool(items.ContainsKey("Beenade")).OverrideFailureMessage("Missing Beenade item").IsTrue();
        AssertBool(!items.ContainsKey("Beeenade")).OverrideFailureMessage("Legacy Beeenade typo item must be removed").IsTrue();
        var info = items["Beenade"];
        AssertBool(info.Category == ItemCategory.Weapon).OverrideFailureMessage("Beenade should be Weapon like Grenade").IsTrue();
        AssertInt(info.MaxStack).OverrideFailureMessage("Beenade maxStack 999").IsEqual(999);
        AssertInt(info.Damage).OverrideFailureMessage("Item.cs Beenade damage 12").IsEqual(12);
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_1130.png"))
            .OverrideFailureMessage("Missing vanilla Item_1130.png").IsTrue();
        AssertObject(ItemIcons.Icon("Beenade")).OverrideFailureMessage("ItemIcons Beenade missing").IsNotNull();
        AssertObject(ItemArt.Icon("Beenade")).OverrideFailureMessage("ItemArt Beenade missing").IsNotNull();
        string key = "Items.ItemName.Beenade";
        string translated = TranslationServer.Translate(key).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != key && !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized Beenade name").IsTrue();
        AssertBool(items.ContainsKey("Grenade") && items.ContainsKey("BeeWax"))
            .OverrideFailureMessage("Beenade recipe ingredients must be registered").IsTrue();

        var recipes = CraftingSystem.AllRecipes().ToList();
        AssertBool(recipes.All(r => r.ResultItemId != "Beeenade"))
            .OverrideFailureMessage("Typo Beeenade recipe result must be removed").IsTrue();
        var recipe = recipes.FirstOrDefault(r => r.ResultItemId == "Beenade");
        AssertObject(recipe).OverrideFailureMessage("Missing Beenade recipe").IsNotNull();
        if (recipe != null)
        {
            AssertInt(recipe.ResultAmount).OverrideFailureMessage("Beenade recipe count 1").IsEqual(1);
            AssertString(recipe.RequiredStation).OverrideFailureMessage("Beenade station IronAnvil").IsEqual("IronAnvil");
            AssertInt(recipe.Ingredients.Length).OverrideFailureMessage("Beenade ingredients count").IsEqual(2);
            AssertBool(recipe.Ingredients.Contains(("Grenade", 1)))
                .OverrideFailureMessage("Beenade recipe needs Grenade x1").IsTrue();
            AssertBool(recipe.Ingredients.Contains(("BeeWax", 1)))
                .OverrideFailureMessage("Beenade recipe needs BeeWax x1").IsTrue();
        }

        AssertBool(ModLoader.Content.LootTables.TryGetValue("QueenBee", out var queenLoot))
            .OverrideFailureMessage("Missing QueenBee loot table").IsTrue();
        if (queenLoot != null)
        {
            AssertBool(queenLoot.Any(e => e.ItemId == "Beeenade"))
                .OverrideFailureMessage("QueenBee table must not use Beeenade typo").IsFalse();
            var beenade = queenLoot.FirstOrDefault(e => e.ItemId == "Beenade");
            AssertObject(beenade).OverrideFailureMessage("QueenBee table missing Beenade 75% 10-30").IsNotNull();
            if (beenade != null)
            {
                AssertFloat(beenade.DropChance).OverrideFailureMessage("QueenBee Beenade 3/4 chance from ItemDropDatabase ByCondition(1130, 4, 10, 30, 3)").IsEqualApprox(0.75f, 0.0001f);
                AssertInt(beenade.MinAmount).OverrideFailureMessage("QueenBee Beenade min 10").IsEqual(10);
                AssertInt(beenade.MaxAmount).OverrideFailureMessage("QueenBee Beenade max 30").IsEqual(30);
            }
        }
    }
}
