using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining explosive throwables and utility potions as safe Material placeholders.
/// Recipe.cs bomb variants use Material maxStack 99 like Sticky Bomb/Bouncy Bomb because Player.cs
/// WIP only handles legacy Consumable Bomb/Dynamite; potions use maxStack 30 like other potion placeholders.
/// </summary>
internal static class VanillaRemainingExplosivesPotionsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("SmokeBomb", new ItemType(DisplayName: "Smoke Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("StickyDynamite", new ItemType(DisplayName: "Sticky Dynamite", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("BouncyDynamite", new ItemType(DisplayName: "Bouncy Dynamite", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("ScarabBomb", new ItemType(DisplayName: "Scarab Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("WetBomb", new ItemType(DisplayName: "Wet Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("LavaBomb", new ItemType(DisplayName: "Lava Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("HoneyBomb", new ItemType(DisplayName: "Honey Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("DryBomb", new ItemType(DisplayName: "Dry Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("DirtBomb", new ItemType(DisplayName: "Dirt Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("DirtStickyBomb", new ItemType(DisplayName: "Sticky Dirt Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("FreezeBomb", new ItemType(DisplayName: "Freeze Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("SuperBomb", new ItemType(DisplayName: "Power Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("SuperStickyBomb", new ItemType(DisplayName: "Sticky Power Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("RecallPotion", new ItemType(DisplayName: "Recall Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("GenderChangePotion", new ItemType(DisplayName: "Gender Change Potion", Category: ItemCategory.Material, MaxStack: 30));
        mod.AddItem("WormholePotion", new ItemType(DisplayName: "Wormhole Potion", Category: ItemCategory.Material, MaxStack: 30));
    }
}
