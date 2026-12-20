using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining explosive throwables as safe Material placeholders and Recall Potion as a
/// Consumable teleport-home item (ItemID 2350, no Potion Sickness) and Gender Change Potion
/// Consumable (ItemID 2756, toggles persisted profile gender with sparkle VFX). Recipe.cs bomb
/// variants use Material maxStack 99 like Sticky Bomb/Bouncy Bomb because Player.cs WIP only
/// handles legacy Consumable Bomb/Dynamite; WormholePotion is a Consumable that teleports to a connected
/// multiplayer teammate and is left unconsumed in single-player when no teammate exists.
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
        mod.AddItem("RecallPotion", new ItemType(DisplayName: "Recall Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2350 teleports home, no Potion Sickness
        mod.AddItem("GenderChangePotion", new ItemType(DisplayName: "Gender Change Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2756 toggles Player.IsMale
        mod.AddItem("WormholePotion", new ItemType(DisplayName: "Wormhole Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2997 teleports to multiplayer teammate
    }
}
