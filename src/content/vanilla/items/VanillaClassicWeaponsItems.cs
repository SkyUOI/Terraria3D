using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Classic missing weapons, thrown consumables, glowstick variants and Illegal
/// Gun Parts with exact Item.cs damage/crit values and Recipe.cs recipes.
/// Player.cs WIP blocks unique weapon behavior and thrown consumption, so
/// consumables use Weapon/Material safe placeholders.
/// </summary>
internal static class VanillaClassicWeaponsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Shuriken", new ItemType(DisplayName: "Shuriken", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 10));
        mod.AddItem("Vilethorn", new ItemType(DisplayName: "Vilethorn", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("Musket", new ItemType(DisplayName: "Musket", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 31, CritBonus: 8));
        mod.AddItem("BallOHurt", new ItemType(DisplayName: "Ball O' Hurt", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        mod.AddItem("BlueMoon", new ItemType(DisplayName: "Blue Moon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 27));
        mod.AddItem("TheRottedFork", new ItemType(DisplayName: "The Rotted Fork", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("Grenade", new ItemType(DisplayName: "Grenade", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 60));
        mod.AddItem("StickyGrenade", new ItemType(DisplayName: "Sticky Grenade", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 60));
        mod.AddItem("BouncyGrenade", new ItemType(DisplayName: "Bouncy Grenade", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 65));
        mod.AddItem("PartyGirlGrenade", new ItemType(DisplayName: "Happy Grenade", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 30));
        mod.AddItem("Sandgun", new ItemType(DisplayName: "Sandgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("Blowpipe", new ItemType(DisplayName: "Blowpipe", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("Blowgun", new ItemType(DisplayName: "Blowgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 27));
        mod.AddItem("BreathingReed", new ItemType(DisplayName: "Breathing Reed", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("Flamethrower", new ItemType(DisplayName: "Flamethrower", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("Megashark", new ItemType(DisplayName: "Megashark", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("Frostbrand", new ItemType(DisplayName: "Frostbrand", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 49));
        mod.AddItem("Boomstick", new ItemType(DisplayName: "Boomstick", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("CrimsonRod", new ItemType(DisplayName: "Crimson Rod", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("BloodyMachete", new ItemType(DisplayName: "Bloody Machete", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("BladedGlove", new ItemType(DisplayName: "Bladed Glove", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("RedRyder", new ItemType(DisplayName: "Red Ryder", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("Revolver", new ItemType(DisplayName: "Revolver", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("Gatligator", new ItemType(DisplayName: "Gatligator", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 21));
        mod.AddItem("WandofFrosting", new ItemType(DisplayName: "Wand of Frosting", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15, CritBonus: 10));
        mod.AddItem("StickyGlowstick", new ItemType(DisplayName: "Sticky Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BouncyGlowstick", new ItemType(DisplayName: "Bouncy Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SpelunkerGlowstick", new ItemType(DisplayName: "Spelunker Glowstick", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("IllegalGunParts", new ItemType(DisplayName: "Illegal Gun Parts", Category: ItemCategory.Material, MaxStack: 999));
    }
}
