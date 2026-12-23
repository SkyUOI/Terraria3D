using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Player.OpenPresent(int itemType = 1869) Christmas Present reward chain,
/// transcribed with an injectable Main.rand.Next source and hardmode flag.
/// </summary>
public static class PresentLoot
{
    private static readonly string[][] CostumeSets =
    [
        ["MrsClauseHat", "MrsClauseShirt", "MrsClauseHeels"], // 1932-1934
        ["ParkaHood", "ParkaCoat", "ParkaPants"],             // 1935-1937
        ["TreeMask", "TreeShirt", "TreeTrunks"],              // 1940-1942
        ["SnowHat"],                                          // 1938
        ["UglySweater"],                                      // 1939
    ];

    private static readonly string[] HolidayFoods = ["ChristmasPudding", "SugarCookie", "GingerbreadCookie"];

    public static IReadOnlyList<string[]> CostumeSetCatalog => CostumeSets;

    public static List<(string ItemId, int Amount)> Roll(Func<int, int> next, bool hardmode)
    {
        var drops = new List<(string, int)>();
        if (next(15) == 0 && hardmode)
        {
            drops.Add(("SnowGlobe", 1));
            return drops;
        }
        if (next(30) == 0)
        {
            drops.Add(("Coal", 1));
            return drops;
        }
        if (next(400) == 0)
        {
            drops.Add(("DogWhistle", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("RedRyder", 1));
            drops.Add(("MusketBall", 30 + next(31))); // Next(30, 61) = 30..60
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("CandyCaneSword", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("CnadyCanePickaxe", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("CandyCaneHook", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("FruitcakeChakram", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("HandWarmer", 1));
            return drops;
        }
        if (next(300) == 0)
        {
            drops.Add(("Toolbox", 1));
            return drops;
        }
        if (next(40) == 0)
        {
            drops.Add(("ReindeerAntlers", 1));
            return drops;
        }
        if (next(10) == 0)
        {
            drops.Add(("Holly", 1));
            return drops;
        }
        if (next(15) == 0)
        {
            int set = next(5);
            foreach (string id in CostumeSets[set])
                drops.Add((id, 1));
            return drops;
        }
        if (next(7) == 0)
        {
            drops.Add((HolidayFoods[next(3)], 1));
            return drops;
        }
        if (next(8) == 0)
        {
            drops.Add(("Eggnog", 1 + next(3))); // Next(1, 4) = 1..3
            return drops;
        }
        if (next(9) == 0)
        {
            drops.Add(("StarAnise", 20 + next(21))); // Next(20, 41) = 20..40
            return drops;
        }
        int block = next(3);
        string blockId = block == 0 ? "PineTreeBlock" : block == 1 ? "CandyCaneBlock" : "GreenCandyCaneBlock";
        drops.Add((blockId, 20 + next(30))); // Next(20, 50) = 20..49
        return drops;
    }
}
