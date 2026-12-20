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
            MaxStack: 999,
            IsConsumable: true,
            BuffOnUse: "Tipsy",
            BuffDuration: 120f)); // ItemID 353, SetFoodDefaults buff 25, 7200 ticks
        mod.AddItem("DD2ElderCrystalStand", new ItemType(
            DisplayName: "DD2ElderCrystalStand",
            Category: ItemCategory.Block,
            MaxStack: 99));
        mod.AddItem("DefendersForge", new ItemType(
            DisplayName: "DefendersForge",
            Category: ItemCategory.Block,
            MaxStack: 99));
        mod.AddItem("WarTable", new ItemType(
            DisplayName: "WarTable",
            Category: ItemCategory.Block,
            MaxStack: 99));
        mod.AddItem("WarTableBanner", new ItemType(
            DisplayName: "WarTableBanner",
            Category: ItemCategory.Block,
            MaxStack: 99));
        // Old One's Army currency dropped by DD2 enemies during the event.
        mod.AddItem("DD2EnergyCrystal", new ItemType(
            DisplayName: "DD2EnergyCrystal",
            Category: ItemCategory.Material,
            MaxStack: 999));
        // Tavernkeep Defender Medal shop sentry towers (vanilla item damage values).
        foreach (var (towerId, towerDamage) in new[]
        {
            ("DD2FlameburstTowerT1Popper", 17), ("DD2FlameburstTowerT2Popper", 42), ("DD2FlameburstTowerT3Popper", 88),
            ("DD2BallistraTowerT1Popper", 30), ("DD2BallistraTowerT2Popper", 74), ("DD2BallistraTowerT3Popper", 156),
            ("DD2LightningAuraT1Popper", 4), ("DD2LightningAuraT2Popper", 11), ("DD2LightningAuraT3Popper", 34),
            ("DD2ExplosiveTrapT1Popper", 24), ("DD2ExplosiveTrapT2Popper", 59), ("DD2ExplosiveTrapT3Popper", 126),
        })
        {
            mod.AddItem(towerId, new ItemType(towerId, ItemCategory.Weapon, 1, Damage: towerDamage));
        }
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
