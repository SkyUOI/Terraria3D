using System;
using System.Collections.Generic;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.5.8 single-slot display furniture fit rules:
/// TEItemFrame/TEDeadCellsDisplayJar (any stack), TEWeaponsRack (fishingPole ||
/// ItemID.Sets.CanBePlacedOnWeaponRacks || damage + non-zero useStyle), TEFoodPlatter
/// (ItemID.Sets.IsFood).
/// </summary>
public static class DisplayFurnitureRules
{
    public const string ItemFrameId = "ItemFrame";
    public const string WeaponRackId = "WeaponRack";
    public const string FoodPlatterId = "FoodPlatter";
    public const string DeadCellsDisplayJarId = "DeadCellsDisplayJar";

    public static bool IsSingleSlotDisplay(string? furnitureId) => furnitureId is
        ItemFrameId or WeaponRackId or FoodPlatterId or DeadCellsDisplayJarId;

    public static bool Fits(string? furnitureId, ItemStack? stack) => furnitureId switch
    {
        ItemFrameId or DeadCellsDisplayJarId => FitsAnyDisplayItem(stack),
        WeaponRackId => FitsWeaponRack(stack),
        FoodPlatterId => FitsFoodPlatter(stack),
        _ => false,
    };

    public static bool FitsAnyDisplayItem(ItemStack? stack) =>
        stack != null && !stack.IsEmpty && stack.Amount > 0 && ItemRegistry.Exists(stack.ItemId!);

    public static bool FitsFoodPlatter(ItemStack? stack) =>
        FitsAnyDisplayItem(stack) && IsFoodItem(stack!.ItemId);

    public static bool FitsWeaponRack(ItemStack? stack)
    {
        if (!FitsAnyDisplayItem(stack)) return false;
        string itemId = stack!.ItemId!;
        if (itemId.Equals("FishingPole", StringComparison.Ordinal) ||
            itemId.EndsWith("FishingPole", StringComparison.Ordinal))
            return true;
        if (ItemArt.TryGetNumericId(itemId, out int numericId) &&
            WeaponRackVanillaIds.Contains(numericId))
            return true;
        var type = ItemRegistry.Get(itemId);
        // 3D ItemType has no useStyle field; weapons/tools with positive damage map the
        // vanilla damage > 0 && useStyle != 0 branch (ammo/material/accessory excluded).
        return type.Damage > 0 &&
            type.Category is ItemCategory.Weapon or ItemCategory.Tool;
    }

    public static bool IsFoodItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (ItemArt.TryGetNumericId(itemId, out int numericId) &&
            FoodVanillaIds.Contains(numericId))
            return true;
        if (!ItemRegistry.Exists(itemId)) return false;
        var type = ItemRegistry.Get(itemId);
        return type.Category == ItemCategory.Consumable &&
            ((type.BuffOnUse?.StartsWith("WellFed", StringComparison.Ordinal) ?? false) ||
             itemId is "Sake" or "Eggnog");
    }

    // Vanilla ItemID.Sets.CanBePlacedOnWeaponRacks (1.4.5.8, ItemID.cs:988).
    private static readonly HashSet<int> WeaponRackVanillaIds =
    [
        3196, 166, 235, 3115, 167, 2896, 3547, 580, 937, 4423, 4824, 4825, 4826, 4827,
        4908, 4909, 5594, 5595, 5542, 4094, 4039, 4092, 4093, 4587, 4588, 4589, 4590,
        4591, 4592, 4593, 4594, 4595, 4596, 4597, 4598, 905, 1326, 5335, 2272, 2610,
        5495, 3384, 3225, 2303, 2299, 2290, 2317, 2305, 2304, 2313, 2318, 2312, 2306,
        2308, 2319, 2314, 2302, 2315, 2307, 2310, 2301, 2298, 2316, 2309, 2321, 2297,
        2300, 2311, 2420, 2438, 2437, 2436, 4401, 4402, 2475, 2476, 2450, 2477, 2478,
        2451, 2479, 2480, 2452, 2453, 2481, 2454, 2482, 2483, 2455, 2456, 2457, 2458,
        2459, 2460, 2484, 2472, 2461, 2462, 2463, 2485, 2464, 2465, 2486, 2466, 2467,
        2468, 2487, 2469, 2488, 2470, 2471, 2473, 2474, 4393, 4394,
    ];

    // Vanilla ItemID.Sets.IsFood (1.4.5.8, ItemID.cs:334).
    private static readonly HashSet<int> FoodVanillaIds =
    [
        353, 357, 1787, 1911, 1912, 1919, 1920, 2266, 2267, 2268, 2425, 2426, 2427,
        3195, 3532, 4009, 4010, 4011, 4012, 4013, 4014, 4015, 4016, 4017, 4018, 4019,
        4020, 4021, 4022, 4023, 4024, 4025, 4026, 4027, 4028, 4029, 4030, 4031, 4032,
        4033, 4034, 4035, 4036, 4037, 967, 969, 4282, 4283, 4284, 4285, 4286, 4287,
        4288, 4289, 4290, 4291, 4292, 4293, 4294, 4295, 4296, 4297, 4403, 4411, 4614,
        4615, 4616, 4617, 4618, 4619, 4620, 4621, 4622, 4623, 4624, 4625, 5009, 5042,
        5041, 5092, 5093, 5275, 5277, 5278, 5537, 5645,
    ];
}
