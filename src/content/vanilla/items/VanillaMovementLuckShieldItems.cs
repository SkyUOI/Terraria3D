using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Vanilla movement, luck, diving, lava and shield accessories with exact
/// Item.cs defense/mana/lifeRegen fields and Recipe.cs Tinkerer's Workshop
/// recipes mapped to IronAnvil. Luck and shield hooks already exist in PlayerLuck
/// and Equipment; special movement/immunity effects are data-only for now.
/// </summary>
internal static class VanillaMovementLuckShieldItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("LuckyHorseshoe", new ItemType(DisplayName: "Lucky Horseshoe", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LuckyClover", new ItemType(DisplayName: "Lucky Clover", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WiltedClover", new ItemType(DisplayName: "Wilted Clover", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RavenFeather", new ItemType(DisplayName: "Raven Feather", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BandofStarpower", new ItemType(DisplayName: "Band of Starpower", Category: ItemCategory.Accessory, MaxStack: 1, ManaBonus: 40));
        mod.AddItem("ManaRegenerationBand", new ItemType(DisplayName: "Mana Regeneration Band", Category: ItemCategory.Accessory, MaxStack: 1, ManaBonus: 40, LifeRegenBonus: 2f));
        mod.AddItem("SilverBracer", new ItemType(DisplayName: "Silver Bracer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SilverShield", new ItemType(DisplayName: "Silver Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
        mod.AddItem("RestorationShield", new ItemType(DisplayName: "Restoration Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 1, LifeRegenBonus: 2f, ManaBonus: 40));
        mod.AddItem("EoCShield", new ItemType(DisplayName: "Shield of Cthulhu", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
        mod.AddItem("ObsidianHorseshoe", new ItemType(DisplayName: "Obsidian Horseshoe", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Flipper", new ItemType(DisplayName: "Flipper", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TigerClimbingGear", new ItemType(DisplayName: "Tiger Climbing Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ShoeSpikes", new ItemType(DisplayName: "Shoe Spikes", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ClimbingClaws", new ItemType(DisplayName: "Climbing Claws", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DivingGear", new ItemType(DisplayName: "Diving Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LavaCharm", new ItemType(DisplayName: "Lava Charm", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ObsidianRose", new ItemType(DisplayName: "Obsidian Rose", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LavaWaders", new ItemType(DisplayName: "Lava Waders", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CelestialShell", new ItemType(DisplayName: "Celestial Shell", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MoonShell", new ItemType(DisplayName: "Moon Shell", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MoonCharm", new ItemType(DisplayName: "Moon Charm", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("NeptunesShell", new ItemType(DisplayName: "Neptune's Shell", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WaterWalkingBoots", new ItemType(DisplayName: "Water Walking Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ObsidianWaterWalkingBoots", new ItemType(DisplayName: "Obsidian Water Walking Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HellfireTreads", new ItemType(DisplayName: "Hellfire Treads", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TerrasparkBoots", new ItemType(DisplayName: "Terraspark Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AmphibianBoots", new ItemType(DisplayName: "Amphibian Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FairyBoots", new ItemType(DisplayName: "Fairy Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlowerBoots", new ItemType(DisplayName: "Flower Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SailfishBoots", new ItemType(DisplayName: "Sailfish Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlurryBoots", new ItemType(DisplayName: "Flurry Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ShinyRedBalloon", new ItemType(DisplayName: "Shiny Red Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CloudinaBalloon", new ItemType(DisplayName: "Cloud in a Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlizzardinaBalloon", new ItemType(DisplayName: "Blizzard in a Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SandstorminaBalloon", new ItemType(DisplayName: "Sandstorm in a Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BundleofBalloons", new ItemType(DisplayName: "Bundle of Balloons", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlizzardinaBottle", new ItemType(DisplayName: "Blizzard in a Bottle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SandstorminaBottle", new ItemType(DisplayName: "Sandstorm in a Bottle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FartinaJar", new ItemType(DisplayName: "Fart in a Jar", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HoneyBalloon", new ItemType(DisplayName: "Honey Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FrogFlipper", new ItemType(DisplayName: "Frog Flipper", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FrogGear", new ItemType(DisplayName: "Frog Gear", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FrogWebbing", new ItemType(DisplayName: "Frog Webbing", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LavaSkull", new ItemType(DisplayName: "Magma Skull", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MoltenSkullRose", new ItemType(DisplayName: "Molten Skull Rose", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ObsidianSkullRose", new ItemType(DisplayName: "Obsidian Skull Rose", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlameWakerBoots", new ItemType(DisplayName: "Flame Waker Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("WhoopieCushion", new ItemType(DisplayName: "Whoopie Cushion", Category: ItemCategory.Accessory, MaxStack: 1));
    }
}
