using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Vanilla 1.4.8.5 developer vanity sets (21 sets, 89 items) from Player.TryGettingDevArmor.</summary>
internal static class VanillaDeveloperItems
{
    public static void Register(TerrariaMod mod)
    {
        foreach (var def in DeveloperArmorCatalog.UniqueItems)
        {
            ItemType type = def.Kind switch
            {
                DeveloperItemKind.Head or DeveloperItemKind.Body or DeveloperItemKind.Legs =>
                    new ItemType(def.DisplayName, ItemCategory.Armor, 1),
                DeveloperItemKind.Accessory =>
                    new ItemType(def.DisplayName, ItemCategory.Accessory, 1),
                DeveloperItemKind.Dye =>
                    new ItemType(def.DisplayName, ItemCategory.Consumable, 99, IsConsumable: true),
                DeveloperItemKind.Weapon =>
                    new ItemType(def.DisplayName, ItemCategory.Weapon, 1, Damage: def.Damage),
                _ => new ItemType(def.DisplayName, ItemCategory.Material, 1),
            };
            mod.AddItem(def.ItemId, type);
        }
    }
}
