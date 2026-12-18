using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable weapons, mounts, potions, keys and utility items with
/// exact Item.cs values and Recipe.cs recipes. Special weapon behavior, mount
/// summoning and potion healing are blocked by Player.cs WIP; consumables use
/// Material safe placeholders to avoid accidental deletion.
/// </summary>
internal static class VanillaEndgameUpgradeItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Trimarang", new ItemType(DisplayName: "Trimarang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 21));
        mod.AddItem("Chik", new ItemType(DisplayName: "Chik", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 34));
        mod.AddItem("LightningStrike", new ItemType(DisplayName: "Lightning Strike", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 150, CritBonus: 10));
        mod.AddItem("VelociraptorMountItem", new ItemType(DisplayName: "Slasher's Mysterious Skull", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DrillContainmentUnit", new ItemType(DisplayName: "Drill Containment Unit", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HealingPotion", new ItemType(DisplayName: "Healing Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("ManaPotion", new ItemType(DisplayName: "Mana Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("SuperHealingPotion", new ItemType(DisplayName: "Super Healing Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("SuperManaPotion", new ItemType(DisplayName: "Super Mana Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("LightKey", new ItemType(DisplayName: "Key of Light", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("NightKey", new ItemType(DisplayName: "Key of Night", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MinecartPowerup", new ItemType(DisplayName: "Minecart Upgrade Kit", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ChestLock", new ItemType(DisplayName: "Chest Lock", Category: ItemCategory.Material, MaxStack: 999));
    }
}
