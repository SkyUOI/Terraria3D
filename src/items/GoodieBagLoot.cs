using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Player.OpenGoodieBag(int itemType = 1774) reward rules, transcribed with an
/// injectable Main.rand.Next source so every branch can be verified deterministically.
/// </summary>
public static class GoodieBagLoot
{
    private static readonly string[] Paintings =
    [
        "JackingSkeletron",   // 1846
        "BitterHarvest",      // 1847
        "BloodMoonCountess",  // 1848
        "HallowsEve",         // 1849
        "MorbidCuriosity",    // 1850
    ];

    private static readonly string[][] CostumeSets =
    [
        ["CatMask", "CatShirt", "CatPants"],                                  // 1749-1751
        ["CreeperMask", "CreeperShirt", "CreeperPants"],                      // 1746-1748
        ["GhostMask", "GhostShirt"],                                          // 1752-1753
        ["LeprechaunHat", "LeprechaunShirt", "LeprechaunPants"],              // 1767-1769
        ["PixieShirt", "PixiePants"],                                         // 1770-1771
        ["PrincessHat", "PrincessDressNew"],                                  // 1772-1773
        ["PumpkinMask", "PumpkinShirt", "PumpkinPants"],                      // 1754-1756
        ["RobotMask", "RobotShirt", "RobotPants"],                            // 1757-1759
        ["UnicornMask", "UnicornShirt", "UnicornPants"],                      // 1760-1762
        ["VampireMask", "VampireShirt", "VampirePants"],                      // 1763-1765
        ["WitchHat", "WitchDress", "WitchBoots"],                             // 1766, 1775, 1776
        ["BrideofFrankensteinMask", "BrideofFrankensteinDress"],              // 1777-1778
        ["KarateTortoiseMask", "KarateTortoiseShirt", "KarateTortoisePants"], // 1779-1781
        ["ReaperHood", "ReaperRobe"],                                         // 1819-1820
        ["FoxMask", "FoxShirt", "FoxPants"],                                  // 1821-1823
        ["CatEars"],                                                          // 1824
        ["SpaceCreatureMask", "SpaceCreatureShirt", "SpaceCreaturePants"],    // 1838-1840
        ["WolfMask", "WolfShirt", "WolfPants"],                               // 1841-1843
        ["TreasureHunterShirt", "TreasureHunterPants"],                       // 1851-1852
    ];

    public static IReadOnlyList<string[]> CostumeSetCatalog => CostumeSets;

    public static List<(string ItemId, int Amount)> Roll(Func<int, int> next)
    {
        var drops = new List<(string, int)>();
        if (next(150) == 0)
        {
            drops.Add(("UnluckyYarn", 1));
            return drops;
        }
        if (next(150) == 0)
        {
            drops.Add(("BatHook", 1));
            return drops;
        }
        if (next(4) == 0)
        {
            drops.Add(("RottenEgg", 10 + next(31))); // Main.rand.Next(10, 41) inclusive 10..40
            return drops;
        }
        if (next(10) == 0)
        {
            int painting = next(Paintings.Length);
            drops.Add((Paintings[painting], 1));
            return drops;
        }
        int set = next(CostumeSets.Length);
        foreach (string id in CostumeSets[set])
            drops.Add((id, 1));
        return drops;
    }
}
