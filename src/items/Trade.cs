using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Base values in copper for registered items. Most goods sell for one fifth.</summary>
public static class Trade
{
    private static readonly Dictionary<string, int> Prices = new()
    {
        ["Ale"] = 100,
        ["DD2ElderCrystal"] = 2500,
        ["DD2ElderCrystalStand"] = 10000,
        ["Torch"] = 50,
        ["IronOre"] = 500,
        ["CopperOre"] = 250,
        ["GoldOre"] = 1500,
        ["SilverOre"] = 750,
        ["GoldBar"] = 6000,
        ["CopperBar"] = 750,
        ["SilverBar"] = 3000,
        ["IronBar"] = 1500,
        ["Gel"] = 5,
        ["WoodenSword"] = 100,
        ["WoodenDoor"] = 200,
        ["LesserHealingPotion"] = 300,
        ["LifeCrystal"] = 75000,
        ["WoodenTable"] = 300,
        ["Furnace"] = 300,
        ["WoodenChair"] = 150,
        ["IronAnvil"] = 5000,
        ["WorkBench"] = 150,
        ["WoodenArrow"] = 5,
        ["MusketBall"] = 7,
        ["RocketI"] = 50,
        ["Chest"] = 500,
        ["BandOfRegeneration"] = 50000,
        ["CloudInABottle"] = 50000,
        ["HermesBoots"] = 50000,
        ["FallenStar"] = 2500,
        ["ManaCrystal"] = 12500,
        ["LesserManaPotion"] = 100,
        ["MagicMirror"] = 50000,
        ["ClothierVoodooDoll"] = 1000,
        ["CopperHelmet"] = 750,
        ["CopperChainmail"] = 1250,
        ["CopperGreaves"] = 1000,
        ["IronHelmet"] = 3000,
        ["IronChainmail"] = 5000,
        ["IronGreaves"] = 4000,
        ["SilverHelmet"] = 7500,
        ["SilverChainmail"] = 12500,
        ["SilverGreaves"] = 10000,
        ["GoldHelmet"] = 15000,
        ["GoldChainmail"] = 25000,
        ["GoldGreaves"] = 20000,
        ["IronPickaxe"] = 2000,
        ["IronBroadsword"] = 1800,
        ["WoodenBow"] = 100,
        ["CopperBow"] = 350,
        ["IronBow"] = 1400,
        ["SilverBow"] = 3500,
        ["GoldBow"] = 7000,
        ["SilverPickaxe"] = 5000,
        ["CopperBroadsword"] = 450,
        ["SilverBroadsword"] = 4500,
        ["GoldBroadsword"] = 9000,
        ["GoldPickaxe"] = 10000,
        ["CopperAxe"] = 400,
        ["CopperShortsword"] = 350,
        ["CopperPickaxe"] = 500,
        ["Bomb"] = 300,
        ["Dynamite"] = 2000,
        ["PurificationPowder"] = 75,
        ["Daybloom"] = 100,
        ["RedDye"] = 10000,
        ["OrangeDye"] = 10000,
        ["YellowDye"] = 10000,
        ["LimeDye"] = 10000,
        ["GreenDye"] = 10000,
        ["TealDye"] = 10000,
        ["CyanDye"] = 10000,
        ["SkyBlueDye"] = 10000,
        ["BlueDye"] = 10000,
        ["PurpleDye"] = 10000,
        ["VioletDye"] = 10000,
        ["PinkDye"] = 10000,
        ["TeleportationPylonPurity"] = 100000,
        ["TeleportationPylonJungle"] = 100000,
        ["TeleportationPylonDesert"] = 100000,
        ["TeleportationPylonSnow"] = 100000,
        ["TeleportationPylonHallow"] = 100000,
        ["TeleportationPylonUnderground"] = 100000,
    };

    public static int BuyPrice(string id) => Prices.GetValueOrDefault(id);

    /// <summary>Buy price after the vanilla NPC happiness multiplier (rounded to nearest copper).</summary>
    public static long AdjustedBuyPrice(string id, float priceAdjustment)
    {
        int basePrice = BuyPrice(id);
        if (basePrice <= 0) return 0;
        long price = (long)Math.Round(basePrice * (double)priceAdjustment);
        return Math.Max(1, price);
    }

    /// <summary>
    /// Sell price for one or more items. Vanilla divides the item's store value by the
    /// shopping price adjustment before taking the 1/5 sellback fraction.
    /// </summary>
    public static long SellPrice(ItemStack stack, float priceAdjustment = 1f)
    {
        if (stack.IsEmpty) return 0;
        int basePrice = BuyPrice(stack.ItemId!);
        if (basePrice <= 0) return 0; // Vanilla value 0 items (e.g. Defender Medals, Etherian Mana) cannot be sold for coins.
        float valueMult = ItemPrefix.Get(stack.PrefixId)?.ValueMult ?? 1f;
        double adjustedValue = basePrice * valueMult / Math.Max(0.01, priceAdjustment);
        long unit = (long)Math.Floor(Math.Round(adjustedValue) / 5.0);
        if (unit < 1) unit = 1;
        return unit * stack.Amount;
    }
}
