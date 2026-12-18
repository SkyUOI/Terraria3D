using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining vanity robes/capes, functional accessories, tile wands, Actuation Rod and Axe of Regrowth.
/// Special vanity rendering, pet/balloon/boot/wand/wiring effects and hook firing remain unimplemented.
/// </summary>
internal static class VanillaRobeAccessoryItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("ReaperRobe", new ItemType(DisplayName: "Reaper Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MysteriousCape", new ItemType(DisplayName: "Mysterious Cape", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RedCape", new ItemType(DisplayName: "Red Cape", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WinterCape", new ItemType(DisplayName: "Winter Cape", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DiamondRing", new ItemType(DisplayName: "Diamond Ring", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WhiteLunaticRobe", new ItemType(DisplayName: "Solar Cultist Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BlueLunaticRobe", new ItemType(DisplayName: "Lunar Cultist Robe", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PrinceCape", new ItemType(DisplayName: "Prince Cape", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CelestialWand", new ItemType(DisplayName: "Celestial Wand", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("LivingWoodWand", new ItemType(DisplayName: "Living Wood Wand", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("LeafWand", new ItemType(DisplayName: "Leaf Wand", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("LivingMahoganyWand", new ItemType(DisplayName: "Living Mahogany Wand", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("LivingMahoganyLeafWand", new ItemType(DisplayName: "Rich Mahogany Leaf Wand", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("ActuationRod", new ItemType(DisplayName: "Actuation Rod", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("AcornAxe", new ItemType(DisplayName: "Axe of Regrowth", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("SandBoots", new ItemType(DisplayName: "Dunerider Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ActuationAccessory", new ItemType(DisplayName: "Presserator", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PartyBundleOfBalloonsAccessory", new ItemType(DisplayName: "Bundled Party Balloons", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FishHook", new ItemType(DisplayName: "Fish Hook", Category: ItemCategory.Accessory, MaxStack: 1));
    }
}
