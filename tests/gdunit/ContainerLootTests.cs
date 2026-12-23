using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-HERBBAG-WORMS-OYSTER-CONTAINERS: deterministic Main.rand.Next scripts for
/// Player.OpenHerbBag(3093), OpenCanofWorms(4345), OpenOyster(4410).
/// </summary>
[TestSuite]
public partial class ContainerLootTests
{
    private static Func<int, int> Script(params (int Max, int Value)[] calls)
    {
        int index = 0;
        return max =>
        {
            if (index >= calls.Length)
            {
                AssertBool(false).OverrideFailureMessage($"unexpected next({max}) call").IsTrue();
                return 0;
            }
            AssertInt(max).OverrideFailureMessage($"next call #{index} max {max} != {calls[index].Max}").IsEqual(calls[index].Max);
            return calls[index++].Value;
        };
    }

    private static (int Max, int Value)[] Calls(params (int Max, int Value)[] calls) => calls;

    [TestCase]
    [RequireGodotRuntime]
    public void HerbBagCountsItemsAndAmountsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        AssertInt(ContainerLoot.HerbBagItems.Length).IsEqual(14);
        for (int pair = 0; pair < 7; pair++)
        {
            int first = pair * 2;
            int second = pair * 2 + 1;
            var seq = new List<(int Max, int Value)>
            {
                (3, 0), (3, 1),
                (14, first), (3, 0), (3, 1),
                (14, second), (3, 0), (3, 1),
            };
            var drops = ContainerLoot.RollHerbBag(Script(seq.ToArray()));
            AssertInt(drops.Count).IsEqual(2);
            AssertString(drops[0].ItemId).OverrideFailureMessage($"index {first}").IsEqual(ContainerLoot.HerbBagItems[first]);
            AssertString(drops[1].ItemId).OverrideFailureMessage($"index {second}").IsEqual(ContainerLoot.HerbBagItems[second]);
            AssertInt(drops[0].Amount).IsEqual(2);
            AssertInt(drops[1].Amount).IsEqual(2);
        }
        foreach (string id in ContainerLoot.HerbBagItems)
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"herb item {id} not registered").IsTrue();

        // Next(3)=2 -> 4 items; Next(3)==0 -> +1 item = 5; first amount bonus Next(4)=3 -> +4.
        var maxSeq = new List<(int Max, int Value)> { (3, 2), (3, 0) };
        for (int i = 0; i < 5; i++)
        {
            maxSeq.Add((14, 0));
            maxSeq.Add((3, i == 0 ? 0 : 2));
            maxSeq.Add((3, i == 0 ? 0 : 1));
            if (i == 0) maxSeq.Add((4, 3));
        }
        var maxDrops = ContainerLoot.RollHerbBag(Script(maxSeq.ToArray()));
        AssertInt(maxDrops.Count).OverrideFailureMessage("max herbs count").IsEqual(5);
        AssertInt(maxDrops[0].Amount).OverrideFailureMessage("bonus amount 2+1+3").IsEqual(6);
        AssertInt(maxDrops[1].Amount).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CanofWormsAndOysterBranchesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;

        // CanOfWorms: Worm 5..8 always; Next(10)<3 adds EnchantedNightcrawler 1..2; Next(20)==0 adds GoldWorm.
        var baseWorms = ContainerLoot.RollCanOfWorms(Script((4, 0), (10, 3), (20, 1)));
        AssertInt(baseWorms.Count).IsEqual(1);
        AssertString(baseWorms[0].ItemId).IsEqual("Worm");
        AssertInt(baseWorms[0].Amount).IsEqual(5);
        var allWorms = ContainerLoot.RollCanOfWorms(Script((4, 3), (10, 2), (2, 1), (20, 0)));
        AssertInt(allWorms.Count).IsEqual(3);
        AssertString(allWorms[0].ItemId).IsEqual("Worm");
        AssertInt(allWorms[0].Amount).IsEqual(8);
        AssertString(allWorms[1].ItemId).IsEqual("EnchantedNightcrawler");
        AssertInt(allWorms[1].Amount).IsEqual(2);
        AssertString(allWorms[2].ItemId).IsEqual("GoldWorm");
        AssertInt(allWorms[2].Amount).IsEqual(1);
        foreach (string id in new[] { "Worm", "EnchantedNightcrawler", "GoldWorm" })
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"missing {id}").IsTrue();

        // Oyster: always ShuckedOyster; 1/4 pearl branch: 1/10 Pink, 3/10 Black, else White.
        var noPearl = ContainerLoot.RollOyster(Script((4, 1)));
        AssertInt(noPearl.Count).IsEqual(1);
        AssertString(noPearl[0].ItemId).IsEqual("ShuckedOyster");
        AssertInt(noPearl[0].Amount).IsEqual(1);

        var pink = ContainerLoot.RollOyster(Script((4, 0), (10, 0)));
        AssertInt(pink.Count).IsEqual(2);
        AssertString(pink[0].ItemId).IsEqual("PinkPearl");
        var black = ContainerLoot.RollOyster(Script((4, 0), (10, 1), (3, 0)));
        AssertInt(black.Count).IsEqual(2);
        AssertString(black[0].ItemId).IsEqual("BlackPearl");
        var white = ContainerLoot.RollOyster(Script((4, 0), (10, 1), (3, 2)));
        AssertInt(white.Count).IsEqual(2);
        AssertString(white[0].ItemId).IsEqual("WhitePearl");
        AssertString(pink[1].ItemId).IsEqual("ShuckedOyster");
        AssertString(black[1].ItemId).IsEqual("ShuckedOyster");
        AssertString(white[1].ItemId).IsEqual("ShuckedOyster");
        foreach (string id in new[] { "PinkPearl", "BlackPearl", "WhitePearl", "ShuckedOyster" })
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"missing {id}").IsTrue();
    }
}
