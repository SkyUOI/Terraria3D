using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Early-game consumables, currency, starter gear, potions and ammo.</summary>
internal static class VanillaStarterItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Torch", new ItemType(
            DisplayName: "Torch",
            Category: ItemCategory.Block,
            MaxStack: 99,
            Tooltip: "Provides light when placed or held"));

        mod.AddItem("SuspiciousLookingEye", new ItemType(
            DisplayName: "Suspicious Looking Eye",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Eye of Cthulhu"));

        mod.AddItem("SlimeCrown", new ItemType(
            DisplayName: "Slime Crown",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons King Slime"));

        mod.AddItem("ClothierVoodooDoll", new ItemType(
            DisplayName: "Clothier Voodoo Doll",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons Skeletron"));

        mod.AddItem("GuideVoodooDoll", new ItemType(
            DisplayName: "Guide Voodoo Doll",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Wall of Flesh — defeating it unlocks Hardmode"));

        mod.AddItem("CelestialSigil", new ItemType(
            DisplayName: "Celestial Sigil",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Moon Lord, final boss of Terraria"));

        // Vanilla Currency Coins (routed automatically to the 4 Coin slots)
        mod.AddItem("CopperCoin", new ItemType(DisplayName: "Copper Coin", Category: ItemCategory.Material, MaxStack: 100));
        mod.AddItem("SilverCoin", new ItemType(DisplayName: "Silver Coin", Category: ItemCategory.Material, MaxStack: 100));
        mod.AddItem("GoldCoin", new ItemType(DisplayName: "Gold Coin", Category: ItemCategory.Material, MaxStack: 100));
        mod.AddItem("PlatinumCoin", new ItemType(DisplayName: "Platinum Coin", Category: ItemCategory.Material, MaxStack: 999));

        mod.AddItem("LifeCrystal", new ItemType(
            DisplayName: "Life Crystal",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Permanently increases maximum life by 20"));

        mod.AddItem("ManaCrystal", new ItemType(
            DisplayName: "Mana Crystal",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Permanently increases maximum mana by 20"));

        mod.AddItem("MagicMirror", new ItemType(
            DisplayName: "Magic Mirror",
            Category: ItemCategory.Consumable,
            MaxStack: 1,
            IsConsumable: false,
            Tooltip: "Gaze in the mirror to return home"));

        // Armor — Wood set
        mod.AddItem("WoodHelmet", new ItemType(
            DisplayName: "Wood Helmet",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            Tooltip: "Part of the Wood armor set"));

        mod.AddItem("WoodBreastplate", new ItemType(
            DisplayName: "Wood Breastplate",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            Tooltip: "Part of the Wood armor set"));

        mod.AddItem("WoodGreaves", new ItemType(
            DisplayName: "Wood Greaves",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 0,
            Tooltip: "Part of the Wood armor set"));

        // Weapons
        mod.AddItem("WoodenSword", new ItemType(
            DisplayName: "Wooden Sword",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 12,
            Tooltip: "A simple wooden blade"));

        mod.AddItem("CopperShortsword", new ItemType(
            DisplayName: "Copper Shortsword",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 14,
            Tooltip: "A basic copper sword"));

        // Tools
        mod.AddItem("CopperPickaxe", new ItemType(
            DisplayName: "Copper Pickaxe",
            Category: ItemCategory.Tool,
            MaxStack: 1,
            Damage: 5,
            Tooltip: "Can mine stone and basic ores"));

        mod.AddItem("CopperAxe", new ItemType(
            DisplayName: "Copper Axe",
            Category: ItemCategory.Tool,
            MaxStack: 1,
            Damage: 7,
            Tooltip: "Can chop down trees"));

        // Accessories
        mod.AddItem("HermesBoots", new ItemType(
            DisplayName: "Hermes Boots",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            SpeedBonus: 0.3f,
            Tooltip: "The wearer can run super fast"));

        mod.AddItem("BandOfRegeneration", new ItemType(
            DisplayName: "Band of Regeneration",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            Tooltip: "Slowly regenerates life"));

        mod.AddItem("CloudInABottle", new ItemType(
            DisplayName: "Cloud in a Bottle",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            Tooltip: "Allows the holder to double jump"));

        // Consumables
        mod.AddItem("LesserHealingPotion", new ItemType(
            DisplayName: "Lesser Healing Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Restores 50 health",
            BuffOnUse: "PotionSickness",
            BuffDuration: 60f,
            HealAmount: 50));

        mod.AddItem("LesserManaPotion", new ItemType(
            DisplayName: "Lesser Mana Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Restores 50 mana",
            BuffOnUse: "ManaSickness",
            BuffDuration: 5f,
            ManaAmount: 50));

        mod.AddItem("RegenerationPotion", new ItemType(
            DisplayName: "Regeneration Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Provides life regeneration",
            BuffOnUse: "Regeneration"));

        mod.AddItem("SwiftnessPotion", new ItemType(
            DisplayName: "Swiftness Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases movement speed",
            BuffOnUse: "Swiftness"));

        mod.AddItem("IronskinPotion", new ItemType(
            DisplayName: "Ironskin Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases defense",
            BuffOnUse: "Ironskin"));

        mod.AddItem("ManaRegenerationPotion", new ItemType(
            DisplayName: "Mana Regeneration Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases mana regeneration",
            BuffOnUse: "ManaRegeneration"));

        // Ammo
        mod.AddItem("WoodenArrow", new ItemType(
            DisplayName: "Wooden Arrow",
            Category: ItemCategory.Ammo,
            MaxStack: 999,
            Tooltip: "Basic ammunition for bows"));
        mod.AddItem("MusketBall", new ItemType(
            DisplayName: "Musket Ball",
            Category: ItemCategory.Ammo,
            MaxStack: 999,
            Damage: 7,
            Tooltip: "Basic ammunition for guns"));
    }
}
