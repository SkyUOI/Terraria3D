using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Base values in copper for registered items. Most goods sell for one fifth.</summary>
public static class Trade
{
    private static readonly Dictionary<string, int> Prices = new()
    {
        ["Torch"] = 50, ["IronOre"] = 500, ["CopperOre"] = 250, ["GoldOre"] = 1500, ["SilverOre"] = 750,
        ["GoldBar"] = 6000, ["CopperBar"] = 750, ["SilverBar"] = 3000, ["IronBar"] = 1500, ["Gel"] = 5,
        ["WoodenSword"] = 100, ["WoodenDoor"] = 200, ["LesserHealingPotion"] = 300, ["LifeCrystal"] = 75000,
        ["WoodenTable"] = 300, ["Furnace"] = 300, ["WoodenChair"] = 150, ["IronAnvil"] = 5000,
        ["WorkBench"] = 150, ["WoodenArrow"] = 5, ["Chest"] = 500, ["BandOfRegeneration"] = 50000,
        ["CloudInABottle"] = 50000, ["HermesBoots"] = 50000, ["FallenStar"] = 2500, ["ManaCrystal"] = 12500,
        ["LesserManaPotion"] = 100, ["MagicMirror"] = 50000, ["ClothierVoodooDoll"] = 1000,
        ["CopperHelmet"] = 750, ["CopperChainmail"] = 1250, ["CopperGreaves"] = 1000,
        ["IronHelmet"] = 3000, ["IronChainmail"] = 5000, ["IronGreaves"] = 4000,
        ["SilverHelmet"] = 7500, ["SilverChainmail"] = 12500, ["SilverGreaves"] = 10000,
        ["GoldHelmet"] = 15000, ["GoldChainmail"] = 25000, ["GoldGreaves"] = 20000,
        ["IronPickaxe"] = 2000, ["IronBroadsword"] = 1800, ["WoodenBow"] = 100,
        ["CopperBow"] = 350, ["IronBow"] = 1400, ["SilverBow"] = 3500, ["GoldBow"] = 7000,
        ["SilverPickaxe"] = 5000, ["CopperBroadsword"] = 450, ["SilverBroadsword"] = 4500,
        ["GoldBroadsword"] = 9000, ["GoldPickaxe"] = 10000,
        ["CopperAxe"] = 400, ["CopperShortsword"] = 350, ["CopperPickaxe"] = 500,
    };

    public static int BuyPrice(string id) => Prices.GetValueOrDefault(id);
    public static long SellPrice(ItemStack stack)
    {
        if (stack.IsEmpty) return 0;
        float valueMult = ItemPrefix.Get(stack.PrefixId)?.ValueMult ?? 1f;
        return (long)Math.Round(BuyPrice(stack.ItemId!) / 5.0 * valueMult) * stack.Amount;
    }
}
