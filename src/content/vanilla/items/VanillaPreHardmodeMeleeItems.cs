using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Hellstone-era tools/melee weapons and classic pre-Hardmode melee/bow drops.
/// Damage values follow Item.cs SetDefaults for 1.4.8.5; tool powers live in
/// MiningSystem. Localized display names match vanilla Items.ItemName.
/// </summary>
internal static class VanillaPreHardmodeMeleeItems
{
    public static void Register(TerrariaMod mod)
    {
        // Hellstone material and Hellstone-tier weapons/tools.
        mod.AddItem("Hellstone", new ItemType(DisplayName: "Hellstone", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HellstoneBar", new ItemType(DisplayName: "Hellstone Bar", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FieryGreatsword", new ItemType(DisplayName: "Volcano", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("MoltenHamaxe", new ItemType(DisplayName: "Molten Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 20));

        // Crafted melee progression and other pre-Hardmode swords/spears/boomerangs.
        mod.AddItem("BladeofGrass", new ItemType(DisplayName: "Blade of Grass", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("Muramasa", new ItemType(DisplayName: "Muramasa", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24));
        mod.AddItem("IceBlade", new ItemType(DisplayName: "Ice Blade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("EnchantedSword", new ItemType(DisplayName: "Enchanted Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 23));
        mod.AddItem("TrueNightsEdge", new ItemType(DisplayName: "True Night's Edge", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("TrueExcalibur", new ItemType(DisplayName: "True Excalibur", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 72));
        mod.AddItem("Gungnir", new ItemType(DisplayName: "Gungnir", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 61));
        mod.AddItem("BloodLustCluster", new ItemType(DisplayName: "Blood Lust Cluster", Category: ItemCategory.Tool, MaxStack: 1, Damage: 22));
        mod.AddItem("CandyCaneSword", new ItemType(DisplayName: "Candy Cane Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("Katana", new ItemType(DisplayName: "Katana", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("FalconBlade", new ItemType(DisplayName: "Falcon Blade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("FetidBaghnakhs", new ItemType(DisplayName: "Fetid Baghnakhs", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("WoodenBoomerang", new ItemType(DisplayName: "Wooden Boomerang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("EnchantedBoomerang", new ItemType(DisplayName: "Enchanted Boomerang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));

        // Pre-Hardmode bows (bow firing consumes WoodenArrow in the current system).
        mod.AddItem("IceBow", new ItemType(DisplayName: "Ice Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 39, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("HellwingBow", new ItemType(DisplayName: "Hellwing Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 22, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("ShadowFlameBow", new ItemType(DisplayName: "Shadowflame Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 47, Tooltip: "Uses arrows as ammo", CritBonus: 3));

        // Ocean biome tools.
        mod.AddItem("ReaverShark", new ItemType(DisplayName: "Reaver Shark", Category: ItemCategory.Tool, MaxStack: 1, Damage: 16));
        mod.AddItem("SawtoothShark", new ItemType(DisplayName: "Sawtooth Shark", Category: ItemCategory.Tool, MaxStack: 1, Damage: 13));
    }
}
