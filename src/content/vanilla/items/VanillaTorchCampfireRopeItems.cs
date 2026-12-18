using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining color/biome torches, campfires, ropes/coils and Black Thread with exact Recipe.cs recipes.
/// Torches follow VanillaBiomeTorchItems Block placeholders; campfires/ropes/thread are safe Material placeholders
/// because Player.cs WIP only places the base Torch node and cannot place rope/campfire entities yet.
/// </summary>
internal static class VanillaTorchCampfireRopeItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("BlueTorch", new ItemType(DisplayName: "Blue Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("RedTorch", new ItemType(DisplayName: "Red Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("GreenTorch", new ItemType(DisplayName: "Green Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("PurpleTorch", new ItemType(DisplayName: "Purple Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("WhiteTorch", new ItemType(DisplayName: "White Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("YellowTorch", new ItemType(DisplayName: "Yellow Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("CursedTorch", new ItemType(DisplayName: "Cursed Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("OrangeTorch", new ItemType(DisplayName: "Orange Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("IchorTorch", new ItemType(DisplayName: "Ichor Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("RainbowTorch", new ItemType(DisplayName: "Rainbow Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("PinkTorch", new ItemType(DisplayName: "Pink Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("CoralTorch", new ItemType(DisplayName: "Coral Torch", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Provides light when placed or held"));
        mod.AddItem("Campfire", new ItemType(DisplayName: "Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("CursedCampfire", new ItemType(DisplayName: "Cursed Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DemonCampfire", new ItemType(DisplayName: "Demon Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("FrozenCampfire", new ItemType(DisplayName: "Frozen Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("IchorCampfire", new ItemType(DisplayName: "Ichor Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RainbowCampfire", new ItemType(DisplayName: "Rainbow Campfire", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Rope", new ItemType(DisplayName: "Rope", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RopeCoil", new ItemType(DisplayName: "Rope Coil", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VineRope", new ItemType(DisplayName: "Vine Rope", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VineRopeCoil", new ItemType(DisplayName: "Vine Rope Coil", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SilkRope", new ItemType(DisplayName: "Silk Rope", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("WebRope", new ItemType(DisplayName: "Web Rope", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SilkRopeCoil", new ItemType(DisplayName: "Silk Rope Coil", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("WebRopeCoil", new ItemType(DisplayName: "Web Rope Coil", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BlackThread", new ItemType(DisplayName: "Black Thread", Category: ItemCategory.Material, MaxStack: 999));
    }
}
