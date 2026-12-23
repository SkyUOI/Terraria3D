using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-JUNGLE-TREE-SHAKE-WANDS: vanilla WorldGen.ShakeTree Jungle tree drops
/// LivingMahoganyWand (3360) on the first Next(200)==0, otherwise LivingMahoganyLeafWand
/// (3361) on a second Next(200)==0; project maps MahoganyTrunk trees to Jungle trees.
/// </summary>
[TestSuite]
public partial class TreeShakeWandTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void JungleTreeShakeWandRulesAndItemsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (var (id, iconId) in new[]
                 {
                     ("LivingMahoganyWand", 3360), ("LivingMahoganyLeafWand", 3361),
                 })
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

        int mahogany = Blocks.Model("MahoganyTrunk");
        AssertInt(mahogany).OverrideFailureMessage("Missing MahoganyTrunk model").IsGreater(0);
        AssertString(Blocks.Id(mahogany)).IsEqual(TreeShakeRules.JungleTrunkBlockId);
        AssertBool(Blocks.IsTreeTrunk(TreeShakeRules.JungleTrunkBlockId)).IsTrue();
        AssertString(Blocks.DropItemId(TreeShakeRules.JungleTrunkBlockId)).IsEqual("RichMahogany");
        // Vanilla WorldGen.ShakeTree first checks 3360 (Next(200)==0); only on failure
        // does the second else-if roll Next(200)==0 for 3361.
        AssertString(TreeShakeRules.PickJungleTreeShakeDrop(0, 0)).IsEqual(TreeShakeRules.LivingMahoganyWandItemId);
        AssertString(TreeShakeRules.PickJungleTreeShakeDrop(0, 7)).IsEqual(TreeShakeRules.LivingMahoganyWandItemId);
        AssertString(TreeShakeRules.PickJungleTreeShakeDrop(1, 0)).IsEqual(TreeShakeRules.LivingMahoganyLeafWandItemId);
        AssertString(TreeShakeRules.PickJungleTreeShakeDrop(199, 0)).IsEqual(TreeShakeRules.LivingMahoganyLeafWandItemId);
        AssertObject(TreeShakeRules.PickJungleTreeShakeDrop(1, 1)).IsNull();
        AssertObject(TreeShakeRules.PickJungleTreeShakeDrop(199, 199)).IsNull();
        AssertInt(TreeShakeRules.WandDropDenominator).IsEqual(200);
    }
}
