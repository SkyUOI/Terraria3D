using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Player.OpenHerbBag / OpenCanofWorms / OpenOyster reward rolls with an
/// injectable Main.rand.Next source to preserve call order and boundary values.
/// </summary>
public static class ContainerLoot
{
    public static readonly string[] HerbBagItems =
    [
        "Daybloom", "Moonglow", "Blinkroot", "Waterleaf", "Deathweed", "Fireblossom", "Shiverthorn",
        "DaybloomSeeds", "MoonglowSeeds", "BlinkrootSeeds", "WaterleafSeeds", "DeathweedSeeds",
        "FireblossomSeeds", "ShiverthornSeeds",
    ];

    public static List<(string ItemId, int Amount)> RollHerbBag(Func<int, int> next)
    {
        var drops = new List<(string, int)>();
        int count = 2 + next(3); // Next(2, 5) => 2..4
        if (next(3) == 0)
            count++;
        for (int i = 0; i < count; i++)
        {
            string item = HerbBagItems[next(HerbBagItems.Length)];
            int amount = 2 + next(3); // Next(2, 5) => 2..4
            if (next(3) == 0)
                amount += 1 + next(4); // Next(1, 5) => +1..4
            drops.Add((item, amount));
        }
        return drops;
    }

    public static List<(string ItemId, int Amount)> RollCanOfWorms(Func<int, int> next)
    {
        var drops = new List<(string, int)>();
        drops.Add(("Worm", 5 + next(4))); // Next(5, 9) => 5..8
        if (next(10) < 3)
            drops.Add(("EnchantedNightcrawler", 1 + next(2))); // Next(1, 3) => 1..2
        if (next(20) == 0)
            drops.Add(("GoldWorm", 1));
        return drops;
    }

    public static List<(string ItemId, int Amount)> RollOyster(Func<int, int> next)
    {
        var drops = new List<(string, int)>();
        if (next(4) == 0)
        {
            if (next(10) == 0)
                drops.Add(("PinkPearl", 1));
            else if (next(3) == 0)
                drops.Add(("BlackPearl", 1));
            else
                drops.Add(("WhitePearl", 1));
        }
        drops.Add(("ShuckedOyster", 1));
        return drops;
    }
}
