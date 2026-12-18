using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Craftable gem staves, summon staves and Lunar pillar weapons.
/// Damage values follow Item.cs SetDefaults for 1.4.8.5; display names match
/// vanilla Items.ItemName. Casting/summon/projectile behaviors are tracked
/// separately where Player.cs support is still pending.
/// </summary>
internal static class VanillaMagicSummonCraftingItems
{
    public static void Register(TerrariaMod mod)
    {
        // Gem staves and early magic weapons.
        mod.AddItem("TopazStaff", new ItemType(DisplayName: "Topaz Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 16));
        mod.AddItem("SapphireStaff", new ItemType(DisplayName: "Sapphire Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("EmeraldStaff", new ItemType(DisplayName: "Emerald Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("RubyStaff", new ItemType(DisplayName: "Ruby Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("AmberStaff", new ItemType(DisplayName: "Amber Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 21));
        mod.AddItem("SpaceGun", new ItemType(DisplayName: "Space Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("MeteorStaff", new ItemType(DisplayName: "Meteor Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));

        // Summon staves.
        mod.AddItem("HornetStaff", new ItemType(DisplayName: "Hornet Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("SpiderStaff", new ItemType(DisplayName: "Spider Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("QueenSpiderStaff", new ItemType(DisplayName: "Queen Spider Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("FlinxStaff", new ItemType(DisplayName: "Flinx Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("StardustCellStaff", new ItemType(DisplayName: "Stardust Cell Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("StardustDragonStaff", new ItemType(DisplayName: "Stardust Dragon Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));

        // Nebula and Solar pillar weapons.
        mod.AddItem("NebulaArcanum", new ItemType(DisplayName: "Nebula Arcanum", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("NebulaBlaze", new ItemType(DisplayName: "Nebula Blaze", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 130));
        mod.AddItem("SolarEruption", new ItemType(DisplayName: "Solar Eruption", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 105));
        mod.AddItem("DayBreak", new ItemType(DisplayName: "Daybreak", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 150));

        // Vortex pillar weapons.
        mod.AddItem("VortexBeater", new ItemType(DisplayName: "Vortex Beater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("Phantasm", new ItemType(DisplayName: "Phantasm", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
    }
}
