using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Lunar pillar tools, Spectre Pickaxe, Fossil Pickaxe and Pickaxe Axe.
/// Damage follows Item.cs SetDefaults; mining/axe/hammer powers live in MiningSystem.</summary>
internal static class VanillaLunarToolsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("VortexAxe", new ItemType(DisplayName: "Vortex Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 100));
        mod.AddItem("VortexHammer", new ItemType(DisplayName: "Vortex Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 110));
        mod.AddItem("VortexPickaxe", new ItemType(DisplayName: "Vortex Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("NebulaAxe", new ItemType(DisplayName: "Nebula Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 100));
        mod.AddItem("NebulaHammer", new ItemType(DisplayName: "Nebula Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 110));
        mod.AddItem("NebulaPickaxe", new ItemType(DisplayName: "Nebula Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("SolarFlareAxe", new ItemType(DisplayName: "Solar Flare Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 100));
        mod.AddItem("SolarFlareHammer", new ItemType(DisplayName: "Solar Flare Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 110));
        mod.AddItem("SolarFlarePickaxe", new ItemType(DisplayName: "Solar Flare Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("StardustAxe", new ItemType(DisplayName: "Stardust Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 100));
        mod.AddItem("StardustHammer", new ItemType(DisplayName: "Stardust Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 110));
        mod.AddItem("StardustPickaxe", new ItemType(DisplayName: "Stardust Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("SpectrePickaxe", new ItemType(DisplayName: "Spectre Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 32));
        mod.AddItem("FossilPickaxe", new ItemType(DisplayName: "Fossil Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 8));
        mod.AddItem("PickaxeAxe", new ItemType(DisplayName: "Pickaxe Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 35));
    }
}
