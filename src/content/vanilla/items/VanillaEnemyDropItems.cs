using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Vanilla materials and informational accessories dropped by classic Overworld enemies.</summary>
internal static class VanillaEnemyDropItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("AntlionMandible", new ItemType(
            DisplayName: "Antlion Mandible",
            Category: ItemCategory.Material,
            MaxStack: 999));

        mod.AddItem("FlinxFur", new ItemType(
            DisplayName: "Flinx Fur",
            Category: ItemCategory.Material,
            MaxStack: 999));

        mod.AddItem("TatteredCloth", new ItemType(
            DisplayName: "Tattered Cloth",
            Category: ItemCategory.Material,
            MaxStack: 999));

        mod.AddItem("CursedFlame", new ItemType(
            DisplayName: "Cursed Flame",
            Category: ItemCategory.Material,
            MaxStack: 999));

        // Vanilla informational accessory: displays horizontal position (no combat stat bonuses).
        mod.AddItem("Compass", new ItemType(
            DisplayName: "Compass",
            Category: ItemCategory.Accessory,
            MaxStack: 1));
    }
}
