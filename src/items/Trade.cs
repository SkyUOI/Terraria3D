using System;
using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>Base values in copper for registered items. Most goods sell for one fifth.</summary>
public static class Trade
{
    /// <summary>Number of registered item IDs with a non-zero value.</summary>
    public static int KnownPriceCount => DataPackLoader.ActiveContent.ItemPrices.Count;

    public static int BuyPrice(string id) =>
        string.IsNullOrEmpty(id) ? 0 : DataPackLoader.ActiveContent.ItemPrices.GetValueOrDefault(id);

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
