using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Additional vanilla Teleportation Pylon families beyond the six already wired through
/// VanillaTownItems / PylonTypes.All. These five families are registered with original
/// names and icons for inventory/Journey completeness; placement models and PylonTypes
/// support for them are tracked as follow-up work.
/// </summary>
internal static class VanillaPylonItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("TeleportationPylonOcean", new ItemType(DisplayName: "Ocean Pylon", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("TeleportationPylonMushroom", new ItemType(DisplayName: "Mushroom Pylon", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("TeleportationPylonVictory", new ItemType(DisplayName: "Universal Pylon", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("TeleportationPylonUnderworld", new ItemType(DisplayName: "Underworld Pylon", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("TeleportationPylonShimmer", new ItemType(DisplayName: "Aether Pylon", Category: ItemCategory.Block, MaxStack: 99));
    }
}
