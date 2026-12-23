namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.8.5 WorldGen.ShakeTree Jungle (TreeTypes.Jungle) wand drops:
/// <code>
/// else if (genRand.Next(200) == 0 &amp;&amp; treeType == TreeTypes.Jungle) drop 3360;
/// else if (genRand.Next(200) == 0 &amp;&amp; treeType == TreeTypes.Jungle) drop 3361;
/// </code>
/// The second roll only happens when the first 1/200 Living Mahogany Wand roll fails.
/// Project maps generated/placed MahoganyTrunk trees to vanilla Jungle trees and performs
/// one shake roll when a leafy tree is chopped. Deterministic tests pass rolls in 0..199.
/// </summary>
public static class TreeShakeRules
{
    public const int WandDropDenominator = 200;
    public const string LivingMahoganyWandItemId = "LivingMahoganyWand";
    public const string LivingMahoganyLeafWandItemId = "LivingMahoganyLeafWand";
    public const string JungleTrunkBlockId = "MahoganyTrunk";

    public static string? PickJungleTreeShakeDrop(int firstRoll, int secondRoll)
    {
        if (firstRoll == 0) return LivingMahoganyWandItemId;
        if (secondRoll == 0) return LivingMahoganyLeafWandItemId;
        return null;
    }
}
