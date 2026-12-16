using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Town NPC goods, dyes and teleportation pylons.</summary>
internal static class VanillaTownItems
{
    public static void Register(TerrariaMod mod)
    {
        // Expanded town NPC goods (Demolitionist, Dryad, Dye Trader, Pylons)
        mod.AddItem("Bomb", new ItemType(
            DisplayName: "Bomb",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "A small explosion that will destroy most tiles"));
        mod.AddItem("Dynamite", new ItemType(
            DisplayName: "Dynamite",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "A large explosion that will destroy most tiles"));
        mod.AddItem("PurificationPowder", new ItemType(
            DisplayName: "Purification Powder",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Cleanses the evil"));
        mod.AddItem("Daybloom", new ItemType(
            DisplayName: "Daybloom",
            Category: ItemCategory.Material,
            MaxStack: 999));
        string[] dyeIds =
        [
            "RedDye", "OrangeDye", "YellowDye", "LimeDye", "GreenDye", "TealDye",
            "CyanDye", "SkyBlueDye", "BlueDye", "PurpleDye", "VioletDye", "PinkDye",
        ];
        foreach (string dyeId in dyeIds)
        {
            mod.AddItem(dyeId, new ItemType(
                DisplayName: dyeId,
                Category: ItemCategory.Consumable,
                MaxStack: 99,
                IsConsumable: true,
                Tooltip: "Applies a dye tint to equipped armor"));
        }
        // Tavernkeep goods (Old One's Army entry).
        mod.AddItem("Ale", new ItemType(
            DisplayName: "Ale",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true));
        mod.AddItem("DD2ElderCrystalStand", new ItemType(
            DisplayName: "DD2ElderCrystalStand",
            Category: ItemCategory.Block,
            MaxStack: 99));
        foreach (string pylonType in PylonTypes.All)
        {
            string pylonId = PylonTypes.ItemIdFor(pylonType);
            mod.AddItem(pylonId, new ItemType(
                DisplayName: pylonId,
                Category: ItemCategory.Block,
                MaxStack: 99,
                Tooltip: "Teleport to another pylon when 2 villagers are nearby"));
        }
    }
}
