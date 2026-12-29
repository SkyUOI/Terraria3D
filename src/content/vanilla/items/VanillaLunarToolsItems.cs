using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Lunar pillar pickaxes, Spectre Pickaxe, Fossil Pickaxe and Pickaxe Axe.
/// Damage follows Item.cs SetDefaults; mining powers live in MiningSystem.
/// Vanilla 1.4.8.5 ItemID.Sets.Deprecated removes the old pillar axes/hammers
/// (2772/2775/2777/2780/2782/2785/3462/3465); they stay intentionally unregistered.</summary>
internal static class VanillaLunarToolsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("VortexPickaxe", new ItemType(DisplayName: "Vortex Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("NebulaPickaxe", new ItemType(DisplayName: "Nebula Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("SolarFlarePickaxe", new ItemType(DisplayName: "Solar Flare Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("StardustPickaxe", new ItemType(DisplayName: "Stardust Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("SpectrePickaxe", new ItemType(DisplayName: "Spectre Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 32));
        mod.AddItem("FossilPickaxe", new ItemType(DisplayName: "Fossil Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 8));
        mod.AddItem("PickaxeAxe", new ItemType(DisplayName: "Pickaxe Axe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 35));
    }
}
