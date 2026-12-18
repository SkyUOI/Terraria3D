using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Classic melee weapons, Phaseblades, Zenith and endgame Hamaxes/excavation tools.
/// Damage and crit values follow Item.cs SetDefaults for 1.4.8.5; tool powers live in
/// MiningSystem. Localized names match vanilla Items.ItemName.
/// </summary>
internal static class VanillaEndgameMeleeToolsItems
{
    public static void Register(TerrariaMod mod)
    {
        // Classic Corruption tools/weapons and boomerangs.
        mod.AddItem("WarAxeoftheNight", new ItemType(DisplayName: "War Axe of the Night", Category: ItemCategory.Tool, MaxStack: 1, Damage: 20));
        mod.AddItem("TheBreaker", new ItemType(DisplayName: "The Breaker", Category: ItemCategory.Tool, MaxStack: 1, Damage: 24));
        mod.AddItem("Flamarang", new ItemType(DisplayName: "Flamarang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 49));
        mod.AddItem("ThornChakram", new ItemType(DisplayName: "Thorn Chakram", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));

        // Phaseblades (all 7 gem colors).
        mod.AddItem("BluePhaseblade", new ItemType(DisplayName: "Blue Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("RedPhaseblade", new ItemType(DisplayName: "Red Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("GreenPhaseblade", new ItemType(DisplayName: "Green Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("PurplePhaseblade", new ItemType(DisplayName: "Purple Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("WhitePhaseblade", new ItemType(DisplayName: "White Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("YellowPhaseblade", new ItemType(DisplayName: "Yellow Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("OrangePhaseblade", new ItemType(DisplayName: "Orange Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));

        // Hallowed jousting lance and Zenith.
        mod.AddItem("HallowJoustingLance", new ItemType(DisplayName: "Hallowed Jousting Lance", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 90));
        mod.AddItem("Zenith", new ItemType(DisplayName: "Zenith", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 190, CritBonus: 10));

        // Hardmode/Lunar excavation and hamaxe tools.
        mod.AddItem("Drax", new ItemType(DisplayName: "Drax", Category: ItemCategory.Tool, MaxStack: 1, Damage: 35));
        mod.AddItem("ShroomiteDiggingClaw", new ItemType(DisplayName: "Shroomite Digging Claw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 45));
        mod.AddItem("SpectreHamaxe", new ItemType(DisplayName: "Spectre Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 60));
        mod.AddItem("LunarHamaxeSolar", new ItemType(DisplayName: "Solar Flare Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 60));
        mod.AddItem("LunarHamaxeVortex", new ItemType(DisplayName: "Vortex Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 60));
        mod.AddItem("LunarHamaxeNebula", new ItemType(DisplayName: "Nebula Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 60));
        mod.AddItem("LunarHamaxeStardust", new ItemType(DisplayName: "Stardust Hamaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 60));
    }
}
