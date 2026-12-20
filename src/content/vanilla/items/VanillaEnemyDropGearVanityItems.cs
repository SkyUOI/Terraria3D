using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Existing-enemy drop accessories, vanity outfits, weapons and crafting
/// materials with exact Item.cs stats and Recipe.cs Copper Watch recipe.
/// Vanilla drop percentages live in VanillaLootTables; special equipment,
/// vanity slots, thrown weapons and placeable/utility effects remain data-only
/// until Player.cs work lands.
/// </summary>
internal static class VanillaEnemyDropGearVanityItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("CopperWatch", new ItemType(DisplayName: "Copper Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DepthMeter", new ItemType(DisplayName: "Depth Meter", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TallyCounter", new ItemType(DisplayName: "Tally Counter", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WormHook", new ItemType(DisplayName: "Worm Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TendonHook", new ItemType(DisplayName: "Tendon Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("IlluminantHook", new ItemType(DisplayName: "Illuminant Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AmmoCycler4", new ItemType(DisplayName: "Chaos Cylinder", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.08f));
        mod.AddItem("BunnyHood", new ItemType(DisplayName: "Bunny Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ArchaeologistsHat", new ItemType(DisplayName: "Archaeologist's Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RobotHat", new ItemType(DisplayName: "Robot Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RuneHat", new ItemType(DisplayName: "Rune Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RuneRobe", new ItemType(DisplayName: "Rune Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MummyMask", new ItemType(DisplayName: "Mummy Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MummyShirt", new ItemType(DisplayName: "Mummy Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MummyPants", new ItemType(DisplayName: "Mummy Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MoonMask", new ItemType(DisplayName: "Moon Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("SunMask", new ItemType(DisplayName: "Sun Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LamiaHat", new ItemType(DisplayName: "Lamia Mask", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LamiaShirt", new ItemType(DisplayName: "Lamia Wraps", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LamiaPants", new ItemType(DisplayName: "Lamia Tail", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("UnicornonaStick", new ItemType(DisplayName: "Unicorn on a Stick", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PedguinHat", new ItemType(DisplayName: "Pedguin's Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PedguinShirt", new ItemType(DisplayName: "Pedguin's Jacket", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PedguinPants", new ItemType(DisplayName: "Pedguin's Trousers", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CarbonGuitar", new ItemType(DisplayName: "Rain Song", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Harpoon", new ItemType(DisplayName: "Harpoon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("SpikyBall", new ItemType(DisplayName: "Spiky Ball", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 16));
        mod.AddItem("Shroomerang", new ItemType(DisplayName: "Shroomerang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 23));
        mod.AddItem("DaedalusStormbow", new ItemType(DisplayName: "Daedalus Stormbow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 38));
        mod.AddItem("ZombieArm", new ItemType(DisplayName: "Zombie Arm", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        mod.AddItem("Rally", new ItemType(DisplayName: "Rally", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("Hook", new ItemType(DisplayName: "Hook", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldenKey", new ItemType(DisplayName: "Golden Key", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BoneWand", new ItemType(DisplayName: "Bone Wand", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("BoneFeather", new ItemType(DisplayName: "Bone Feather", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FireFeather", new ItemType(DisplayName: "Fire Feather", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("IceFeather", new ItemType(DisplayName: "Ice Feather", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BrokenBatWing", new ItemType(DisplayName: "Broken Bat Wing", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedHusk", new ItemType(DisplayName: "Red Husk", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CyanHusk", new ItemType(DisplayName: "Cyan Husk", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VioletHusk", new ItemType(DisplayName: "Violet Husk", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PurpleMucos", new ItemType(DisplayName: "Purple Mucus", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlackInk", new ItemType(DisplayName: "Black Ink", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("AncientCloth", new ItemType(DisplayName: "Ancient Cloth", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Coal", new ItemType(DisplayName: "Coal", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("StinkPotion", new ItemType(DisplayName: "Stink Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2353 thrown projectile 371 -> Stinky 1800 ticks
        mod.AddItem("RedPotion", new ItemType(DisplayName: "Red Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 678: normal world applies 11 debuffs for 216000 ticks=1h
        mod.AddItem("Extractinator", new ItemType(DisplayName: "Extractinator", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RodofDiscord", new ItemType(DisplayName: "Rod of Discord", Category: ItemCategory.Material, MaxStack: 1));
    }
}
