using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining existing-enemy drops: 7 accessories (Shackle, Jellyfish Necklace,
/// Ancient Horn, Amulet of the Night, Snake Band, Wicked Armlet, Snapping Stone),
/// 5 vanity pieces, Mandible Blade, and 8 material/safe placeholder items with
/// exact Item.cs data; drops are wired into VanillaLootTables.
/// </summary>
internal static class VanillaRemainingEnemyDropItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Shackle", new ItemType(DisplayName: "Shackle", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 1));
        mod.AddItem("JellyfishNecklace", new ItemType(DisplayName: "Jellyfish Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AncientHorn", new ItemType(DisplayName: "Ancient Horn", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BatMountItem", new ItemType(DisplayName: "Amulet of the Night", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SnakeBand", new ItemType(DisplayName: "Snake Band", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WickedArmlet", new ItemType(DisplayName: "Wicked Armlet", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SnappingStone", new ItemType(DisplayName: "Snapping Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("UmbrellaHat", new ItemType(DisplayName: "Umbrella Hat", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("Skull", new ItemType(DisplayName: "Skull", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GiantBow", new ItemType(DisplayName: "Giant Bow", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DjinnsCurse", new ItemType(DisplayName: "Djinn's Curse", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RockGolemHead", new ItemType(DisplayName: "Rock Golem Head", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AntlionClaw", new ItemType(DisplayName: "Mandible Blade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 16, CritBonus: 7));
        mod.AddItem("Glowstick", new ItemType(DisplayName: "Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GreaterHealingPotion", new ItemType(DisplayName: "Greater Healing Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 60f, HealAmount: 150));
        mod.AddItem("GreaterManaPotion", new ItemType(DisplayName: "Greater Mana Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "ManaSickness", BuffDuration: 5f, ManaAmount: 200));
        mod.AddItem("LunarTabletFragment", new ItemType(DisplayName: "Solar Tablet Fragment", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SolarTablet", new ItemType(DisplayName: "Solar Tablet", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Geode", new ItemType(DisplayName: "Geode", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SpiffoPlush", new ItemType(DisplayName: "Spiffo Plush", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LizardEgg", new ItemType(DisplayName: "Lizard Egg", Category: ItemCategory.Material, MaxStack: 999));
    }
}
