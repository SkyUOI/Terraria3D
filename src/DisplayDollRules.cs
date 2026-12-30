using System;
using System.Collections.Generic;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.5.8 TEDisplayDoll (tile 470, Mannequin/Womannquin) and TEHatRack
/// (tile 475) slot fit rules. DisplayDoll stores 9 equip, 9 dye and 1 misc slot;
/// HatRack stores 2 head-item and 2 dye slots. Both are unbreakable while any
/// slot is occupied (TEDisplayDoll/TEHatRack.IsBreakable).
/// </summary>
public static class DisplayDollRules
{
    public const string MannequinId = "Mannequin";
    public const string WomannquinId = "Womannquin";
    public const string HatRackId = "HatRack";

    public const int DollEquipCount = 9;
    public const int DollDyeOffset = 9;
    public const int DollDyeCount = 9;
    public const int DollMiscSlot = 18;
    public const int DollSlotCount = 19;

    public const int HatRackItemCount = 2;
    public const int HatRackDyeOffset = 2;
    public const int HatRackDyeCount = 2;
    public const int HatRackSlotCount = 4;

    public static bool IsDisplayDoll(string? furnitureId) =>
        furnitureId is MannequinId or WomannquinId;

    public static bool IsHatRack(string? furnitureId) => furnitureId == HatRackId;

    public static bool IsMultiSlotDisplay(string? furnitureId) =>
        IsDisplayDoll(furnitureId) || IsHatRack(furnitureId);

    public static bool FitsDollEquip(int slot, string? itemId)
    {
        if (slot < 0 || slot >= DollEquipCount || string.IsNullOrEmpty(itemId) ||
            !ItemRegistry.Exists(itemId)) return false;
        return slot switch
        {
            0 => IsArmorRow(itemId, 0),
            1 => IsArmorRow(itemId, 1),
            2 => IsArmorRow(itemId, 2),
            >= 3 and <= 7 => IsAccessoryItem(itemId),
            8 => IsMountItem(itemId),
            _ => false,
        };
    }

    /// <summary>Vanilla Item.accessory, patched from the coarse ItemType.Category.</summary>
    private static bool IsAccessoryItem(string itemId)
    {
        if (DisplayDollItemData.AccessoryOverrides.Contains(itemId)) return true;
        if (DisplayDollItemData.NonAccessoryOverrides.Contains(itemId)) return false;
        return ItemRegistry.Get(itemId).Category == ItemCategory.Accessory && !IsMountItem(itemId);
    }

    private static bool IsArmorRow(string itemId, int row)
    {
        var type = ItemRegistry.Get(itemId);
        return type.Category is ItemCategory.Armor or ItemCategory.Vanity &&
            Equipment.ArmorRow(itemId) == row;
    }

    public static bool FitsDollDye(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && ItemRegistry.Exists(itemId) &&
        PlayerAppearance.IsDyeItem(itemId);

    // Vanilla AcceptedInWeaponSlot: standards useStyle != 0 or holdStyle != 0, routed to
    // misc after armor/accessory/mount slots. ItemType has no useStyle/holdStyle fields,
    // so the coarse category default is patched by the vanilla exception sets.
    public static bool FitsDollMisc(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return false;
        if (PlayerAppearance.IsDyeItem(itemId) || IsMountItem(itemId)) return false;
        if (DisplayDollItemData.MiscAcceptedOverrides.Contains(itemId)) return true;
        if (DisplayDollItemData.MiscRejected.Contains(itemId)) return false;
        var category = ItemRegistry.Get(itemId).Category;
        return category is ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Block or
            ItemCategory.Consumable or ItemCategory.Material;
    }

    public static bool FitsDollSlot(int slot, string? itemId) => slot switch
    {
        >= 0 and < DollEquipCount => FitsDollEquip(slot, itemId),
        >= DollDyeOffset and < DollDyeOffset + DollDyeCount => FitsDollDye(itemId),
        DollMiscSlot => FitsDollMisc(itemId),
        _ => false,
    };

    public static bool FitsHatRackItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && ItemRegistry.Exists(itemId) &&
        (ItemRegistry.Get(itemId).Category is ItemCategory.Armor or ItemCategory.Vanity) &&
        Equipment.ArmorRow(itemId) == 0;

    public static bool FitsHatRackDye(string? itemId) => FitsDollDye(itemId);

    public static bool FitsHatRackSlot(int slot, string? itemId) => slot switch
    {
        >= 0 and < HatRackItemCount => FitsHatRackItem(itemId),
        >= HatRackDyeOffset and < HatRackDyeOffset + HatRackDyeCount => FitsHatRackDye(itemId),
        _ => false,
    };

    /// <summary>
    /// Choose the auto-fit target slot for right-click interaction. Accessories follow
    /// vanilla TryFitting/GetAccessoryTargetSlot: collisions (same item, incompatible group,
    /// or non-vanity wings) target that slot; otherwise the first empty accessory slot.
    /// </summary>
    public static int ChooseDollSlot(ItemStack?[] equip, ItemStack?[] dyes, string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return -1;
        if (FitsDollDye(itemId))
            return DollDyeOffset + FirstEmptyOrZero(dyes);
        if (FitsDollMisc(itemId))
            return DollMiscSlot;
        for (int slot = 0; slot < DollEquipCount; slot++)
        {
            if (!FitsDollEquip(slot, itemId)) continue;
            if (slot >= 3 && slot <= 7)
            {
                if (HasIncompatibleAccessory(equip, itemId, out int collision))
                    return collision;
                for (int i = 3; i <= 7; i++)
                    if (equip == null || i >= equip.Length || equip[i].IsEmpty) return i;
                return 3;
            }
            return slot;
        }
        return -1;
    }

    public static int ChooseHatRackSlot(ItemStack?[] items, ItemStack?[] dyes, string? itemId, int nextHatSlot)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return -1;
        if (FitsHatRackDye(itemId))
            return HatRackDyeOffset + FirstEmptyOrZero(dyes);
        if (!FitsHatRackItem(itemId)) return -1;
        for (int i = 0; i < HatRackItemCount; i++)
            if (items == null || i >= items.Length || items[i].IsEmpty) return i;
        return Math.Clamp(nextHatSlot, 0, HatRackItemCount - 1);
    }

    private static int FirstEmptyOrZero(ItemStack?[] slots)
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].IsEmpty) return i;
        return 0;
    }

    public static bool IsMountItem(string? itemId) =>
        itemId != null && DisplayDollItemData.MountItems.Contains(itemId);

    public static bool IsWingItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && PlayerAppearance.GetWearSlots(itemId).Wing >= 0;

    /// <summary>Vanilla ItemID.Sets.AccessoryIncompatibilityType (only the four Chaos Cylinder items).</summary>
    public static int AccessoryIncompatibilityGroup(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return -1;
        return AmmoCyclerItems.Contains(itemId) ? 6168 : -1;
    }

    /// <summary>Vanilla ItemSlot.CanEquipBothAccessories: same type, wings (vanity Yoraiz0r exception) and incompatibility groups.</summary>
    public static bool CanEquipBothAccessories(string? acc1, string? acc2, bool vanity = true)
    {
        if (string.IsNullOrEmpty(acc1) || string.IsNullOrEmpty(acc2)) return true;
        if (acc1 == acc2) return false;
        if (IsWingItem(acc1) && IsWingItem(acc2))
        {
            if (vanity && (acc1 == "Yoraiz0rWings" || acc2 == "Yoraiz0rWings")) return true;
            return false;
        }
        int g1 = AccessoryIncompatibilityGroup(acc1);
        int g2 = AccessoryIncompatibilityGroup(acc2);
        if (g1 != -1 && g1 == g2) return false;
        return true;
    }

    public static bool HasIncompatibleAccessory(ItemStack?[] equip, string? newAccId, out int collisionSlot,
        bool vanity = true)
    {
        collisionSlot = -1;
        for (int slot = 3; slot <= 7; slot++)
        {
            if (equip == null || slot >= equip.Length || equip[slot].IsEmpty) continue;
            if (!CanEquipBothAccessories(equip[slot].ItemId, newAccId, vanity))
            {
                collisionSlot = slot;
                return true;
            }
        }
        return false;
    }

    /// <summary>Vanilla ItemSlot.CanEquipAccessoryInSlot for vanity accessory slots 3..7.</summary>
    public static bool CanEquipAccessoryInSlot(ItemStack?[] equip, int slot, string? itemId, bool vanity = true)
    {
        if (slot < 3 || slot > 7 || !FitsDollEquip(slot, itemId)) return false;
        if (HasIncompatibleAccessory(equip, itemId, out int collisionSlot, vanity))
            return slot == collisionSlot;
        return true;
    }

    public const int DisplayDollPoseCount = 9;

    /// <summary>
    /// SupportedUseStylePoses bitmask for DisplayDollPoseID.Use1..Use5 (poses 4..8).
    /// Vanilla useStyles 1/5/13 allow all five, 12 allows Use1..3, and
    /// 2/3/4/6/7/8/9/11/14/15 allow only Use1.
    /// </summary>
    public static int DisplayDollUsePoseMask(string? miscItemId)
    {
        if (string.IsNullOrEmpty(miscItemId) || !ItemRegistry.Exists(miscItemId)) return 0;
        if (!FitsDollMisc(miscItemId)) return 0;
        if (DisplayDollItemData.PoseNone.Contains(miscItemId)) return 0;
        if (DisplayDollItemData.PoseUse1To3.Contains(miscItemId)) return 0b111;
        if (DisplayDollItemData.PoseUse1Only.Contains(miscItemId)) return 0b1;
        return 0b11111;
    }

    /// <summary>Vanilla TEDisplayDoll.IsValidPose: Standing/Sitting/Jumping/Walking always valid;
    /// Use1..5 only while the misc item's useStyle supplies the pose in SupportedUseStylePoses.</summary>
    public static bool IsValidDisplayDollPose(int pose, string? miscItemId)
    {
        if (pose >= 0 && pose <= 3) return true;
        if (pose < 4 || pose > 8) return false;
        return (DisplayDollUsePoseMask(miscItemId) & (1 << (pose - 4))) != 0;
    }

    public static int NextDisplayDollPose(int current, string? miscItemId)
    {
        int next = current + 1;
        return IsValidDisplayDollPose(next, miscItemId) ? next : 0;
    }

    private static readonly HashSet<string> AmmoCyclerItems = new(StringComparer.Ordinal)
    {
        "AmmoCycler4", "AmmoCyclerFullInv", "AmmoCyclerRandom", "AmmoCyclerNoCycle",
    };
}
