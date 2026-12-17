using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Vanilla drops from Hardmode biome, Dungeon and Temple enemies.</summary>
internal static class VanillaHardmodeDropItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Ichor", new ItemType(
            DisplayName: "Ichor",
            Category: ItemCategory.Material,
            MaxStack: 999));

        mod.AddItem("PixieDust", new ItemType(
            DisplayName: "Pixie Dust",
            Category: ItemCategory.Material,
            MaxStack: 999));

        mod.AddItem("ButterflyDust", new ItemType(
            DisplayName: "Butterfly Dust",
            Category: ItemCategory.Material,
            MaxStack: 999));

        // Vanilla accessory: damage-reducing shell below 50% life (effect not yet wired).
        mod.AddItem("FrozenTurtleShell", new ItemType(
            DisplayName: "Frozen Turtle Shell",
            Category: ItemCategory.Accessory,
            MaxStack: 1));

        mod.AddItem("PaladinsHammer", new ItemType(
            DisplayName: "Paladin's Hammer",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 100,
            Tooltip: "A powerful returning hammer"));

        mod.AddItem("BeamSword", new ItemType(
            DisplayName: "Beam Sword",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 52,
            Tooltip: "Shoots a beam of light"));
    }
}
