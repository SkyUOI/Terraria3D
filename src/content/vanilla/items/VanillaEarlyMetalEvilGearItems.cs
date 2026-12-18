using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Early metal hammers/axes, Cactus sword/pickaxe and Corruption/Crimson swords,
/// pickaxes and bows (Lights Bane, Blood Butcherer, Demon Bow, Tendon Bow,
/// Nightmare/Deathbringer Pickaxe) plus Bone Sword and Bone Pickaxe. Damage
/// follows Item.cs SetDefaults; tool powers live in MiningSystem.
/// </summary>
internal static class VanillaEarlyMetalEvilGearItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("IronHammer", new ItemType(DisplayName: "Iron Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("IronAxe", new ItemType(DisplayName: "Iron Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 5));
        mod.AddItem("CopperHammer", new ItemType(DisplayName: "Copper Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("SilverHammer", new ItemType(DisplayName: "Silver Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 9));
        mod.AddItem("SilverAxe", new ItemType(DisplayName: "Silver Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("GoldHammer", new ItemType(DisplayName: "Gold Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 9));
        mod.AddItem("GoldAxe", new ItemType(DisplayName: "Gold Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
        mod.AddItem("CactusSword", new ItemType(DisplayName: "Cactus Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("CactusPickaxe", new ItemType(DisplayName: "Cactus Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 4));
        mod.AddItem("LightsBane", new ItemType(DisplayName: "Light's Bane", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 16));
        mod.AddItem("BloodButcherer", new ItemType(DisplayName: "Blood Butcherer", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 22));
        mod.AddItem("NightmarePickaxe", new ItemType(DisplayName: "Nightmare Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 9));
        mod.AddItem("DeathbringerPickaxe", new ItemType(DisplayName: "Deathbringer Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 12));
        mod.AddItem("DemonBow", new ItemType(DisplayName: "Demon Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("TendonBow", new ItemType(DisplayName: "Tendon Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("BoneSword", new ItemType(DisplayName: "Bone Sword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("BonePickaxe", new ItemType(DisplayName: "Bone Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 8));
    }
}
