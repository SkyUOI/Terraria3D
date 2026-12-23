using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-PRESENT-OPEN-SOURCES: vanilla Player.OpenPresent (Present 1869) chain,
/// call order and reward amounts/boundaries verified with scripted Main.rand.Next values.
/// </summary>
[TestSuite]
public partial class PresentLootTests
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
            AssertInt(max).OverrideFailureMessage($"next call #{index} max").IsEqual(calls[index].Max);
            return calls[index++].Value;
        };
    }

    private static (int Max, int Value)[] Fail(params int[] maxes) =>
        maxes.Select(m => (m, 1)).ToArray();

    private static void AssertSingle(IReadOnlyList<(string ItemId, int Amount)> drops, string id, int amount)
    {
        AssertInt(drops.Count).OverrideFailureMessage($"expected single {id}, got {drops.Count}").IsEqual(1);
        AssertString(drops[0].ItemId).IsEqual(id);
        AssertInt(drops[0].Amount).IsEqual(amount);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PresentEarlyBranchesAndBoundariesMatchVanilla()
    {
        AssertSingle(PresentLoot.Roll(Script((15, 0)), hardmode: true), "SnowGlobe", 1);
        // Non-hardmode: Next(15)==0 fails the && condition and falls through to Next(30).
        AssertSingle(PresentLoot.Roll(Script((15, 0), (30, 0)), hardmode: false), "Coal", 1);
        AssertSingle(PresentLoot.Roll(Script(Fail(15).Append((30, 0)).ToArray()), false), "Coal", 1);
        AssertSingle(PresentLoot.Roll(Script(Fail(15, 30).Append((400, 0)).ToArray()), false), "DogWhistle", 1);

        string[] expected150 =
        [
            "RedRyder", "CandyCaneSword", "CnadyCanePickaxe", "CandyCaneHook", "FruitcakeChakram", "HandWarmer",
        ];
        for (int branch = 0; branch < expected150.Length; branch++)
        {
            var seq = Fail(15, 30, 400).Concat(Enumerable.Repeat((150, 1), branch)).Append((150, 0)).ToList();
            if (branch == 0) seq.Add((31, 30));
            var drops = PresentLoot.Roll(Script(seq.ToArray()), false);
            if (branch == 0)
            {
                AssertInt(drops.Count).IsEqual(2);
                AssertString(drops[0].ItemId).IsEqual("RedRyder");
                AssertInt(drops[0].Amount).IsEqual(1);
                AssertString(drops[1].ItemId).IsEqual("MusketBall");
                AssertInt(drops[1].Amount).IsEqual(60);
            }
            else
            {
                AssertSingle(drops, expected150[branch], 1);
            }
        }
        var redRyderMin = PresentLoot.Roll(Script(ScriptPrefixWith150().Append((31, 0)).ToArray()), false);
        AssertInt(redRyderMin.Count).IsEqual(2);
        AssertString(redRyderMin[0].ItemId).IsEqual("RedRyder");
        AssertString(redRyderMin[1].ItemId).IsEqual("MusketBall");
        AssertInt(redRyderMin[1].Amount).IsEqual(30);

        var toolbox = new List<(int Max, int Value)>(Fail(15, 30, 400, 150, 150, 150, 150, 150, 150));
        toolbox.Add((300, 0));
        AssertSingle(PresentLoot.Roll(Script(toolbox.ToArray()), false), "Toolbox", 1);
        var antlers = new List<(int Max, int Value)>(toolbox);
        antlers[^1] = (300, 1);
        antlers.Add((40, 0));
        AssertSingle(PresentLoot.Roll(Script(antlers.ToArray()), false), "ReindeerAntlers", 1);
        var holly = new List<(int Max, int Value)>(Fail(15, 30, 400, 150, 150, 150, 150, 150, 150, 300, 40));
        holly.Add((10, 0));
        AssertSingle(PresentLoot.Roll(Script(holly.ToArray()), false), "Holly", 1);
    }

    private static (int Max, int Value)[] ScriptPrefixWith150()
    {
        var seq = Fail(15, 30, 400).Append((150, 0)).ToList();
        return seq.ToArray();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PresentCostumesFoodsStarAniseAndBlocksMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        AssertBool(items.ContainsKey("Present")).IsTrue();
        AssertInt(PresentLoot.CostumeSetCatalog.Count).IsEqual(5);
        var deepFail = Fail(15, 30, 400, 150, 150, 150, 150, 150, 150, 300, 40, 10);

        for (int set = 0; set < PresentLoot.CostumeSetCatalog.Count; set++)
        {
            var seq = deepFail.Append((15, 0)).Append((5, set));
            var drops = PresentLoot.Roll(Script(seq.ToArray()), false);
            string[] expected = PresentLoot.CostumeSetCatalog[set];
            AssertInt(drops.Count).OverrideFailureMessage($"costume set {set} count").IsEqual(expected.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                AssertString(drops[i].ItemId).IsEqual(expected[i]);
                AssertInt(drops[i].Amount).IsEqual(1);
                AssertBool(items.ContainsKey(expected[i])).OverrideFailureMessage($"missing {expected[i]}").IsTrue();
            }
        }

        string[] foods = ["ChristmasPudding", "SugarCookie", "GingerbreadCookie"];
        for (int i = 0; i < 3; i++)
        {
            var seq = deepFail.Append((15, 1)).Append((7, 0)).Append((3, i));
            AssertSingle(PresentLoot.Roll(Script(seq.ToArray()), false), foods[i], 1);
        }
        AssertSingle(PresentLoot.Roll(Script(deepFail.Append((15, 1)).Append((7, 1)).Append((8, 0)).Append((3, 0)).ToArray()), false), "Eggnog", 1);
        AssertSingle(PresentLoot.Roll(Script(deepFail.Append((15, 1)).Append((7, 1)).Append((8, 0)).Append((3, 2)).ToArray()), false), "Eggnog", 3);
        AssertSingle(PresentLoot.Roll(Script(deepFail.Append((15, 1)).Append((7, 1)).Append((8, 1)).Append((9, 0)).Append((21, 20)).ToArray()), false), "StarAnise", 40);
        AssertSingle(PresentLoot.Roll(Script(deepFail.Append((15, 1)).Append((7, 1)).Append((8, 1)).Append((9, 0)).Append((21, 0)).ToArray()), false), "StarAnise", 20);

        string[] blocks = ["PineTreeBlock", "CandyCaneBlock", "GreenCandyCaneBlock"];
        for (int b = 0; b < 3; b++)
        {
            var seq = deepFail.Append((15, 1)).Append((7, 1)).Append((8, 1)).Append((9, 1)).Append((3, b)).Append((30, 0));
            var drops = PresentLoot.Roll(Script(seq.ToArray()), false);
            AssertSingle(drops, blocks[b], 20);
            AssertBool(items.ContainsKey(blocks[b])).OverrideFailureMessage($"missing {blocks[b]}").IsTrue();
            var seqMax = deepFail.Append((15, 1)).Append((7, 1)).Append((8, 1)).Append((9, 1)).Append((3, b)).Append((30, 29));
            AssertInt(PresentLoot.Roll(Script(seqMax.ToArray()), false)[0].Amount).IsEqual(49);
        }
    }
}
