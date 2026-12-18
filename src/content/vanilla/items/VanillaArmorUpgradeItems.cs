using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining claimable armor pieces and upgrade sets: Goggles, Green Cap,
/// Viking Helmet, Gi, Moon Lord Legs, Dead Man's Sweater, Flinx Fur Coat and
/// Prospector/Captain Mythril armor upgrades with exact Item.cs defense values.
/// Equipment.ArmorRow mappings live in src/items/Equipment.cs.
/// </summary>
internal static class VanillaArmorUpgradeItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Goggles", new ItemType(DisplayName: "Goggles", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("GreenCap", new ItemType(DisplayName: "Green Cap", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("VikingHelmet", new ItemType(DisplayName: "Viking Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("Gi", new ItemType(DisplayName: "Gi", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("MoonLordLegs", new ItemType(DisplayName: "Moon Lord Legs", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        mod.AddItem("DeadMansSweater", new ItemType(DisplayName: "Dead Man's Sweater", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("FlinxFurCoat", new ItemType(DisplayName: "Flinx Fur Coat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("UpgradedMiningHead", new ItemType(DisplayName: "Prospector Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10));
        mod.AddItem("UpgradedMiningBody", new ItemType(DisplayName: "Prospector Shirt", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12));
        mod.AddItem("UpgradedMiningLegs", new ItemType(DisplayName: "Prospector Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11));
        mod.AddItem("UpgradedFishingHead", new ItemType(DisplayName: "Captain Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10));
        mod.AddItem("UpgradedFishingBody", new ItemType(DisplayName: "Captain Vest", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12));
        mod.AddItem("UpgradedFishingLegs", new ItemType(DisplayName: "Captain Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11));
    }
}
