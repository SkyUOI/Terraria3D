using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Ash Wood set/weapons, Mining/Angler armor and Night Vision/Ultrabright helmets.
/// Stats follow Item.cs SetDefaults; Ash Wood recipes use WorkBench.</summary>
internal static class VanillaAshwoodMiningAnglerItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("AshWood", new ItemType(DisplayName: "Ash Wood", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AshWoodHelmet", new ItemType(DisplayName: "Ash Wood Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("AshWoodBreastplate", new ItemType(DisplayName: "Ash Wood Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        mod.AddItem("AshWoodGreaves", new ItemType(DisplayName: "Ash Wood Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("AshWoodBow", new ItemType(DisplayName: "Ash Wood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("AshWoodHammer", new ItemType(DisplayName: "Ash Wood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 9));
        mod.AddItem("AshWoodSword", new ItemType(DisplayName: "Ash Wood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 13));
        mod.AddItem("MiningHelmet", new ItemType(DisplayName: "Mining Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("MiningShirt", new ItemType(DisplayName: "Mining Shirt", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("MiningPants", new ItemType(DisplayName: "Mining Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("AnglerHat", new ItemType(DisplayName: "Angler Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("AnglerVest", new ItemType(DisplayName: "Angler Vest", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("AnglerPants", new ItemType(DisplayName: "Angler Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("NightVisionHelmet", new ItemType(DisplayName: "Night Vision Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("UltrabrightHelmet", new ItemType(DisplayName: "Ultrabright Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
    }
}
