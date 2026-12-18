using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Watch/GPS info accessories, endgame lunar wings, Tinkerer's Workshop
/// combination accessories and the new 1.4.8.5 accessory upgrades. Recipes live
/// in VanillaRecipes; equipment stat fields follow Item.cs defense/lifeRegen.
/// Special movement, dodge, stealth, mana, luck and on-hit effects remain
/// data-only until Player.cs work lands.
/// </summary>
internal static class VanillaAccessoryComboItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("SilverWatch", new ItemType(DisplayName: "Silver Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GoldWatch", new ItemType(DisplayName: "Gold Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TinWatch", new ItemType(DisplayName: "Tin Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TungstenWatch", new ItemType(DisplayName: "Tungsten Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PlatinumWatch", new ItemType(DisplayName: "Platinum Watch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GPS", new ItemType(DisplayName: "GPS", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WingsSolar", new ItemType(DisplayName: "Solar Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WingsVortex", new ItemType(DisplayName: "Vortex Booster", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WingsNebula", new ItemType(DisplayName: "Nebula Mantle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WingsStardust", new ItemType(DisplayName: "Stardust Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Magiluminescence", new ItemType(DisplayName: "Magiluminescence", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("JellyfishDivingGear", new ItemType(DisplayName: "Jellyfish Diving Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ArcticDivingGear", new ItemType(DisplayName: "Arctic Diving Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FartInABalloon", new ItemType(DisplayName: "Fart in a Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlueHorseshoeBalloon", new ItemType(DisplayName: "Blue Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WhiteHorseshoeBalloon", new ItemType(DisplayName: "White Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("YellowHorseshoeBalloon", new ItemType(DisplayName: "Yellow Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HorseshoeBundle", new ItemType(DisplayName: "Bundle of Horseshoe Balloons", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MagicCuffs", new ItemType(DisplayName: "Magic Cuffs", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
        mod.AddItem("CoinRing", new ItemType(DisplayName: "Coin Ring", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GreedyRing", new ItemType(DisplayName: "Greedy Ring", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("StarCloak", new ItemType(DisplayName: "Star Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CrossNecklace", new ItemType(DisplayName: "Cross Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PhilosophersStone", new ItemType(DisplayName: "Philosopher's Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CharmofMyths", new ItemType(DisplayName: "Charm of Myths", Category: ItemCategory.Accessory, MaxStack: 1, LifeRegenBonus: 2f));
        mod.AddItem("StarVeil", new ItemType(DisplayName: "Star Veil", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BeeCloak", new ItemType(DisplayName: "Bee Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PanicNecklace", new ItemType(DisplayName: "Panic Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SweetheartNecklace", new ItemType(DisplayName: "Sweetheart Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HarpyCharm", new ItemType(DisplayName: "Harpy Charm", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Pyroclast", new ItemType(DisplayName: "Pyroclastic Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ArmletOfRuin", new ItemType(DisplayName: "Armlet Of Ruin", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WickedClaws", new ItemType(DisplayName: "Wicked Claws", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TwilightGrasp", new ItemType(DisplayName: "Twilight Grasp", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CrossedHeartNecklace", new ItemType(DisplayName: "Crossed Heart Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DruidicSerpentCloak", new ItemType(DisplayName: "Druidic Serpent Cloak", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SeraphNecklace", new ItemType(DisplayName: "Seraph Necklace", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PhoenixQuiver", new ItemType(DisplayName: "Phoenix Quiver", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ArcaneFlower", new ItemType(DisplayName: "Arcane Flower", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MoltenCharm", new ItemType(DisplayName: "Molten Charm", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CelestialMagnet", new ItemType(DisplayName: "Celestial Magnet", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CelestialEmblem", new ItemType(DisplayName: "Celestial Emblem", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CelestialCuffs", new ItemType(DisplayName: "Celestial Cuffs", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
    }
}
