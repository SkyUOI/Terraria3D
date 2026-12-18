using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable weapons, gem hooks, thrown consumables and bombs from
/// Recipe.cs and Item.cs. Gem/Lunar hook firing and special weapon projectiles are
/// not wired by Player.cs yet; recipes and inventory data are complete.
/// </summary>
internal static class VanillaCraftableGearItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("AmethystHook", new ItemType(DisplayName: "Amethyst Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TopazHook", new ItemType(DisplayName: "Topaz Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SapphireHook", new ItemType(DisplayName: "Sapphire Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("EmeraldHook", new ItemType(DisplayName: "Emerald Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RubyHook", new ItemType(DisplayName: "Ruby Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("DiamondHook", new ItemType(DisplayName: "Diamond Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AmberHook", new ItemType(DisplayName: "Amber Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LunarHook", new ItemType(DisplayName: "Lunar Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RainbowRod", new ItemType(DisplayName: "Rainbow Rod", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("FormatC", new ItemType(DisplayName: "Format:C", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40, CritBonus: 20));
        mod.AddItem("GravediggerShovel", new ItemType(DisplayName: "Gravedigger's Shovel", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("HiveFive", new ItemType(DisplayName: "Hive-Five", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24));
        mod.AddItem("DeadCellsMushroomBoiSummonItem", new ItemType(DisplayName: "Mushroom Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("DeadCellsFlint", new ItemType(DisplayName: "Flint", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("PinkPhasesaber", new ItemType(DisplayName: "Pink Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("RainbowPhasesaber", new ItemType(DisplayName: "Rainbow Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("Petalstorm", new ItemType(DisplayName: "Mystic Bloom", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("ClayPotMinion", new ItemType(DisplayName: "Clay Bud Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 5));
        mod.AddItem("ForbiddenMinion", new ItemType(DisplayName: "Ruinous Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("MolotovCocktail", new ItemType(DisplayName: "Molotov Cocktail", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 23));
        mod.AddItem("BoneJavelin", new ItemType(DisplayName: "Bone Javelin", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 20));
        mod.AddItem("MudBallPlayer", new ItemType(DisplayName: "Mud Ball", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 8));
        mod.AddItem("Snowball", new ItemType(DisplayName: "Snowball", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 8));
        mod.AddItem("CrystalDart", new ItemType(DisplayName: "Crystal Dart", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 14));
        mod.AddItem("StickyBomb", new ItemType(DisplayName: "Sticky Bomb", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("BouncyBomb", new ItemType(DisplayName: "Bouncy Bomb", Category: ItemCategory.Material, MaxStack: 99));
    }
}
