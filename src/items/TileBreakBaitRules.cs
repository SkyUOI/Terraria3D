using System;

namespace Terraria3D.items;

/// <summary>Vanilla WorldGen.KillTile_DropBait roll denominators for one broken plant tile.</summary>
public readonly record struct TileBreakBaitChances(
    int WormDenominator,
    int GrasshopperDenominator,
    int LuckyCloverDenominator,
    int CrawlerDenominator,
    int AshCritterDenominator)
{
    public bool HasAnyCritter =>
        WormDenominator > 0 || GrasshopperDenominator > 0 ||
        CrawlerDenominator > 0 || AshCritterDenominator > 0;
}

/// <summary>
/// Vanilla 1.4.8.5 WorldGen.KillTile_DropBait rules mapped onto 3D plant block models.
/// Tile 3/73/637/61/62 denominators and FlowerBoots frameX &gt;= 108 10000x boost.
/// </summary>
public static class TileBreakBaitRules
{
    public const int FlowerBootsMultiplier = 10000;

    public static TileBreakBaitChances ChancesFor(string? blockId, bool flowerFrame, bool flowerBoots)
    {
        bool bloom = flowerBoots && flowerFrame;
        int worm = 0, grasshopper = 0, luckyClover = 0, crawler = 0, ashCritter = 0;
        switch (blockId)
        {
            case "TallGrass":
            case "YellowMarigold":
            case "SkyBlueFlower":
                // Vanilla tile 3 Plants: Worm 1/400, Grasshopper 1/100.
                worm = 400;
                grasshopper = 100;
                if (bloom)
                {
                    worm *= FlowerBootsMultiplier;
                    grasshopper *= FlowerBootsMultiplier;
                }
                break;
            case "HallowedPlants":
                // Vanilla tile 73 Plants2: frameX < 108 rolls Lucky Clover 1/1000;
                // Worm 1/200 and Grasshopper 1/50 apply to every frame.
                if (!flowerFrame) luckyClover = 1000;
                worm = 200;
                grasshopper = 50;
                if (bloom)
                {
                    worm *= FlowerBootsMultiplier;
                    grasshopper *= FlowerBootsMultiplier;
                }
                break;
            case "AshPlants":
                // Vanilla tile 637 AshPlants: HellButterfly/Lavafly 1/100.
                ashCritter = 100;
                if (bloom) ashCritter *= FlowerBootsMultiplier;
                break;
            case "JungleRose":
                // Vanilla tile 61 JunglePlants: Grubby/Sluggy/Buggy 1/80.
                crawler = 80;
                if (bloom) crawler *= FlowerBootsMultiplier;
                break;
            case "JungleVines":
                // Vanilla tile 62 JungleVines: Grubby/Sluggy/Buggy 1/250.
                crawler = 250;
                break;
        }
        return new TileBreakBaitChances(worm, grasshopper, luckyClover, crawler, ashCritter);
    }

    /// <summary>Vanilla DropBait crawler roll uses genRand.Next((int)(num4 * 1.25)).</summary>
    public static int ScaledCrawlerDenominator(int crawlerDenominator) =>
        crawlerDenominator <= 0 ? 0 : Math.Max(1, (int)(crawlerDenominator * 1.25));

    /// <summary>Grubby 485, Sluggy 486 when Next(4)==0, then Buggy 487 when Next(12)==0.</summary>
    public static string PickCrawlerType(int sluggyRoll, int buggyRoll)
    {
        string type = "Grubby";
        if (sluggyRoll == 0) type = "Sluggy";
        if (buggyRoll == 0) type = "Buggy";
        return type;
    }

    /// <summary>HellButterfly 653, replaced by Lavafly 654 when Next(2)==0.</summary>
    public static string PickAshCritterType(int lavaflyRoll) =>
        lavaflyRoll == 0 ? "Lavafly" : "HellButterfly";
}
