using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Information accessory gadgets and mobile-info combinations: Metal Detector,
/// Lifeform Analyzer, DPS Meter, Stopwatch, Radar, Goblin Tech, R.E.K. 3000,
/// PDA and Cell Phone, plus Toolbelt/Mechanical Ruler/Mechanical Lens. Recipes
/// follow Recipe.cs Tinkerer's Workshop (mapped IronAnvil). Player.InfoAccessories
/// wires the vanilla inventory-carried info display row; Player.MechanicalUtility
/// implements Toolbelt/Toolbox ranges, Mechanical Ruler grid, Mechanical Lens wire
/// vision and Cell Phone/Shellphone teleport/cycling behavior.
/// </summary>
internal static class VanillaInfoGadgetItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("MetalDetector", new ItemType(DisplayName: "Metal Detector", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LifeformAnalyzer", new ItemType(DisplayName: "Lifeform Analyzer", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DPSMeter", new ItemType(DisplayName: "DPS Meter", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Stopwatch", new ItemType(DisplayName: "Stopwatch", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Radar", new ItemType(DisplayName: "Radar", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GoblinTech", new ItemType(DisplayName: "Goblin Tech", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("REK", new ItemType(DisplayName: "R.E.K. 3000", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PDA", new ItemType(DisplayName: "PDA", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CellPhone", new ItemType(DisplayName: "Cell Phone", Category: ItemCategory.Material, MaxStack: 1));
        mod.AddItem("Toolbelt", new ItemType(DisplayName: "Toolbelt", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LaserRuler", new ItemType(DisplayName: "Mechanical Ruler", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("MechanicalLens", new ItemType(DisplayName: "Mechanical Lens", Category: ItemCategory.Accessory, MaxStack: 1));
    }
}
