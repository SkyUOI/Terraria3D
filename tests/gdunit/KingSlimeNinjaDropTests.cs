using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.bosses;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-NINJA-SET-KINGSLIME-DROPS:
/// Vanilla ItemDropDatabase.RegisterBoss_KingSlime NotExpert drops one of
/// 256 NinjaHood / 257 NinjaShirt / 258 NinjaPants; OpenBossBag case 3318 grants
/// two distinct pieces among the same three items.
/// </summary>
[TestSuite]
public partial class KingSlimeNinjaDropTests
{
    private static readonly string[] Pieces = ["NinjaHood", "NinjaShirt", "NinjaPants"];

    [TestCase]
    [RequireGodotRuntime]
    public void KingSlimeNinjaMappingAndDistinctBagPairsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        for (int i = 0; i < 3; i++)
        {
            AssertString(BossCatalog.KingSlimeNinjaPiece(i)).IsEqual(Pieces[i]);
            AssertBool(items.ContainsKey(Pieces[i])).OverrideFailureMessage($"Missing item {Pieces[i]}").IsTrue();
        }
        AssertString(BossCatalog.KingSlimeNinjaPiece(3)).IsEqual("NinjaHood");
        AssertString(BossCatalog.KingSlimeNinjaPiece(-1)).IsEqual("NinjaPants");

        var seenPairs = new HashSet<(string, string)>();
        for (int first = 0; first < 3; first++)
        {
            for (int offset = 1; offset <= 2; offset++)
            {
                int second = BossCatalog.KingSlimeSecondNinjaIndex(first, offset);
                AssertBool(second != first).OverrideFailureMessage($"first {first} offset {offset} gave duplicate").IsTrue();
                string a = BossCatalog.KingSlimeNinjaPiece(first);
                string b = BossCatalog.KingSlimeNinjaPiece(second);
                AssertBool(a != b).IsTrue();
                seenPairs.Add((a, b));
            }
        }
        AssertInt(seenPairs.Count).OverrideFailureMessage("Expected all 6 ordered distinct pairs").IsEqual(6);
    }
}
