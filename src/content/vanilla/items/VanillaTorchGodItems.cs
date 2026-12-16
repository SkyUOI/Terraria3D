using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Torch God rewards (vanilla Item ID 5043 Torch God's Favor).</summary>
internal static class VanillaTorchGodItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("TorchGodsFavor", new ItemType(
            "TorchGodsFavor",
            ItemCategory.Consumable,
            1,
            IsConsumable: true,
            Tooltip: "Unlocks biome torch swapping"));
    }
}
