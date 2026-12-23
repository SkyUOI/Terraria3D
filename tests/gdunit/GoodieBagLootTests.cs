using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-GOODIE-BAG-SOURCES: vanilla Player.OpenGoodieBag (item 1774) roll order and
/// reward tables: UnluckyYarn 1/150, BatHook 1/150, RottenEgg 1/4 x10..40, 5 paintings
/// 1/10, then 19 costume sets equally likely.
/// </summary>
[TestSuite]
public partial class GoodieBagLootTests
{
    private static Func<int, int> Script(params int[] rolls)
    {
        int index = 0;
        return _ => rolls[index++];
    }

    private static string[] Ids(IReadOnlyList<(string ItemId, int Amount)> drops) =>
        drops.Select(d => d.ItemId).ToArray();

    [TestCase]
    [RequireGodotRuntime]
    public void GoodieBagEarlyBranchesMatchVanilla()
    {
        var yarn = GoodieBagLoot.Roll(Script(0));
        AssertString(Ids(yarn).Single()).IsEqual("UnluckyYarn");
        AssertInt(yarn[0].Amount).IsEqual(1);

        var hook = GoodieBagLoot.Roll(Script(1, 0));
        AssertString(Ids(hook).Single()).IsEqual("BatHook");

        var eggMin = GoodieBagLoot.Roll(Script(1, 1, 0, 0));
        AssertString(Ids(eggMin).Single()).IsEqual("RottenEgg");
        AssertInt(eggMin[0].Amount).IsEqual(10);
        var eggMax = GoodieBagLoot.Roll(Script(1, 1, 0, 30));
        AssertInt(eggMax[0].Amount).IsEqual(40);

        string[] paintings =
        [
            "JackingSkeletron", "BitterHarvest", "BloodMoonCountess", "HallowsEve", "MorbidCuriosity",
        ];
        for (int i = 0; i < paintings.Length; i++)
        {
            var painting = GoodieBagLoot.Roll(Script(1, 1, 1, 0, i));
            AssertString(Ids(painting).Single()).OverrideFailureMessage($"painting {i}").IsEqual(paintings[i]);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoodieBagAllNineteenCostumeSetsAndItemRegistryMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        AssertBool(items.ContainsKey("GoodieBag")).IsTrue();
        AssertInt(GoodieBagLoot.CostumeSetCatalog.Count).IsEqual(19);
        for (int set = 0; set < GoodieBagLoot.CostumeSetCatalog.Count; set++)
        {
            var drops = GoodieBagLoot.Roll(Script(1, 1, 1, 1, set));
            string[] expected = GoodieBagLoot.CostumeSetCatalog[set];
            AssertInt(Ids(drops).Length).OverrideFailureMessage($"set {set} count").IsEqual(expected.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                AssertString(Ids(drops)[i]).OverrideFailureMessage($"set {set} item {i}").IsEqual(expected[i]);
                AssertInt(drops[i].Amount).IsEqual(1);
                AssertBool(items.ContainsKey(expected[i]))
                    .OverrideFailureMessage($"set {set} item {expected[i]} not registered").IsTrue();
            }
        }
        foreach (string extra in new[] { "UnluckyYarn", "BatHook", "RottenEgg" })
            AssertBool(items.ContainsKey(extra)).OverrideFailureMessage($"missing {extra}").IsTrue();
    }
}
