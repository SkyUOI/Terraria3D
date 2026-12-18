using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Biome wood and alternate metal weapon/tool progression: Ebonwood/Rich Mahogany/
/// Pearlwood/Shadewood/Palm/Boreal wood swords, hammers and bows plus Tin/Lead/
/// Tungsten/Platinum bows, hammers, axes, shortswords, broadswords and pickaxes.
/// Damage follows Item.cs SetDefaults; tool powers live in MiningSystem.
/// </summary>
internal static class VanillaWoodAltOreGearItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("EbonwoodSword", new ItemType(DisplayName: "Ebonwood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 11));
        mod.AddItem("EbonwoodHammer", new ItemType(DisplayName: "Ebonwood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("EbonwoodBow", new ItemType(DisplayName: "Ebonwood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("RichMahoganySword", new ItemType(DisplayName: "Rich Mahogany Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("RichMahoganyHammer", new ItemType(DisplayName: "Rich Mahogany Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("RichMahoganyBow", new ItemType(DisplayName: "Rich Mahogany Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("PearlwoodSword", new ItemType(DisplayName: "Pearlwood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("PearlwoodHammer", new ItemType(DisplayName: "Pearlwood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 10));
        mod.AddItem("PearlwoodBow", new ItemType(DisplayName: "Pearlwood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("ShadewoodSword", new ItemType(DisplayName: "Shadewood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 11));
        mod.AddItem("ShadewoodHammer", new ItemType(DisplayName: "Shadewood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("ShadewoodBow", new ItemType(DisplayName: "Shadewood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("PalmWoodSword", new ItemType(DisplayName: "Palm Wood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("PalmWoodHammer", new ItemType(DisplayName: "Palm Wood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("PalmWoodBow", new ItemType(DisplayName: "Palm Wood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("BorealWoodSword", new ItemType(DisplayName: "Boreal Wood Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("BorealWoodHammer", new ItemType(DisplayName: "Boreal Wood Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("BorealWoodBow", new ItemType(DisplayName: "Boreal Wood Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("PlatinumBow", new ItemType(DisplayName: "Platinum Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 13, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("PlatinumHammer", new ItemType(DisplayName: "Platinum Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 10));
        mod.AddItem("PlatinumAxe", new ItemType(DisplayName: "Platinum Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 8));
        mod.AddItem("PlatinumShortsword", new ItemType(DisplayName: "Platinum Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 13));
        mod.AddItem("PlatinumBroadsword", new ItemType(DisplayName: "Platinum Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 16));
        mod.AddItem("PlatinumPickaxe", new ItemType(DisplayName: "Platinum Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("TungstenBow", new ItemType(DisplayName: "Tungsten Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("TungstenHammer", new ItemType(DisplayName: "Tungsten Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 9));
        mod.AddItem("TungstenAxe", new ItemType(DisplayName: "Tungsten Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("TungstenShortsword", new ItemType(DisplayName: "Tungsten Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("TungstenBroadsword", new ItemType(DisplayName: "Tungsten Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("TungstenPickaxe", new ItemType(DisplayName: "Tungsten Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("LeadBow", new ItemType(DisplayName: "Lead Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("LeadHammer", new ItemType(DisplayName: "Lead Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 8));
        mod.AddItem("LeadAxe", new ItemType(DisplayName: "Lead Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("LeadShortsword", new ItemType(DisplayName: "Lead Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("LeadBroadsword", new ItemType(DisplayName: "Lead Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 13));
        mod.AddItem("LeadPickaxe", new ItemType(DisplayName: "Lead Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("TinBow", new ItemType(DisplayName: "Tin Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 7, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("TinHammer", new ItemType(DisplayName: "Tin Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("TinAxe", new ItemType(DisplayName: "Tin Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("TinShortsword", new ItemType(DisplayName: "Tin Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 7));
        mod.AddItem("TinBroadsword", new ItemType(DisplayName: "Tin Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("TinPickaxe", new ItemType(DisplayName: "Tin Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 5));
    }
}
