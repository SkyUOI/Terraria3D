using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Special terrain blocks (Stucco, Living Fire family, active/inactive stone, corrupted sandstones,
/// Lesion/Team/Pine blocks) plus Silt Block, Green Thread and Ultrabright Torch support items.
/// Special block interactions (wiring state, living-fire animation, team/beam logic) remain unimplemented.
/// </summary>
internal static class VanillaSpecialTerrainItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("SiltBlock", new ItemType(DisplayName: "Silt Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlushBlock", new ItemType(DisplayName: "Slush Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenThread", new ItemType(DisplayName: "Green Thread", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("UltrabrightTorch", new ItemType(DisplayName: "Ultrabright Torch", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedStucco", new ItemType(DisplayName: "Red Stucco", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowStucco", new ItemType(DisplayName: "Yellow Stucco", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenStucco", new ItemType(DisplayName: "Green Stucco", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrayStucco", new ItemType(DisplayName: "Gray Stucco", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingFireBlock", new ItemType(DisplayName: "Living Fire Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingCursedFireBlock", new ItemType(DisplayName: "Living Cursed Fire Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingDemonFireBlock", new ItemType(DisplayName: "Living Demon Fire Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingFrostFireBlock", new ItemType(DisplayName: "Living Frost Fire Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingIchorBlock", new ItemType(DisplayName: "Living Ichor Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingUltrabrightFireBlock", new ItemType(DisplayName: "Living Ultrabright Fire Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ActiveStoneBlock", new ItemType(DisplayName: "Active Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("InactiveStoneBlock", new ItemType(DisplayName: "Inactive Stone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptSandstone", new ItemType(DisplayName: "Ebonsandstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonSandstone", new ItemType(DisplayName: "Crimsandstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowSandstone", new ItemType(DisplayName: "Pearlsandstone Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LesionBlock", new ItemType(DisplayName: "Lesion Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockRed", new ItemType(DisplayName: "Red Team Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockPink", new ItemType(DisplayName: "Pink Team Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockWhite", new ItemType(DisplayName: "White Team Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineTreeBlock", new ItemType(DisplayName: "Pine Tree Block", Category: ItemCategory.Block, MaxStack: 999));
    }
}
