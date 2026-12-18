using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// 15 craftable craftable hardmode wings (Item.cs wingSlot accessories, no stat
/// bonuses) plus Soul of Flight / Giant Harpy Feather / Tattered Bee Wing
/// materials. Recipe.cs Mythril Anvil recipes live in VanillaRecipes; flight
/// physics is data-only until Player.cs movement hooks can be extended.
/// </summary>
internal static class VanillaWingsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("DemonWings", new ItemType(DisplayName: "Demon Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AngelWings", new ItemType(DisplayName: "Angel Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("ButterflyWings", new ItemType(DisplayName: "Butterfly Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FairyWings", new ItemType(DisplayName: "Fairy Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("HarpyWings", new ItemType(DisplayName: "Harpy Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BoneWings", new ItemType(DisplayName: "Bone Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FlameWings", new ItemType(DisplayName: "Flame Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FrozenWings", new ItemType(DisplayName: "Frozen Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GhostWings", new ItemType(DisplayName: "Spectre Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BatWings", new ItemType(DisplayName: "Bat Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BeeWings", new ItemType(DisplayName: "Bee Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TatteredFairyWings", new ItemType(DisplayName: "Tattered Fairy Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SpookyWings", new ItemType(DisplayName: "Spooky Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("Hoverboard", new ItemType(DisplayName: "Hoverboard", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BeetleWings", new ItemType(DisplayName: "Beetle Wings", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SoulofFlight", new ItemType(DisplayName: "Soul of Flight", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GiantHarpyFeather", new ItemType(DisplayName: "Giant Harpy Feather", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TatteredBeeWing", new ItemType(DisplayName: "Tattered Bee Wing", Category: ItemCategory.Material, MaxStack: 999));
    }
}
