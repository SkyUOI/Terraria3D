using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Pirate Invasion trigger, drops and vanity items (vanilla Item IDs 672/854/855/905/
/// 1277-1280/1315/1704-2155/2584/3033/3263-3265/3359/3904/4471/4792/4940/5460).
/// </summary>
internal static class VanillaPirateItems
{
    public static void Register(TerrariaMod mod)
    {
        // Pirate Map (item 1315): consumes to start the Pirate Invasion.
        mod.AddItem("PirateMap", new ItemType("PirateMap", ItemCategory.Consumable, 20, IsConsumable: true));

        // Vanilla Item.cs combat values: Coin Gun 0 (coin ammo), Pirate Staff 40 summon,
        // Cutlass 53 melee, Dead Cells Barrel Launcher 100 ranged.
        mod.AddItem("CoinGun", new ItemType("CoinGun", ItemCategory.Weapon, 1, Damage: 0));
        mod.AddItem("PirateStaff", new ItemType("PirateStaff", ItemCategory.Weapon, 1, Damage: 40));
        mod.AddItem("Cutlass", new ItemType("Cutlass", ItemCategory.Weapon, 1, Damage: 53));
        mod.AddItem("DeadCellsBarrelLauncher", new ItemType("DeadCellsBarrelLauncher", ItemCategory.Weapon, 1, Damage: 100));

        // Accessories / mount items.
        foreach (string accessoryId in new[]
        {
            "LuckyCoin", "DiscountCard", "GoldRing", "PirateMinecart", "PirateShipMountItem",
        })
        {
            mod.AddItem(accessoryId, new ItemType(accessoryId, ItemCategory.Accessory, 1));
        }

        // Vanity armor (0 defense; head/body/legs mapped in Equipment.ArmorRow).
        foreach (string vanityId in new[]
        {
            "SailorHat", "EyePatch", "SailorShirt", "SailorPants",
            "BuccaneerBandana", "BuccaneerShirt", "BuccaneerPants",
        })
        {
            mod.AddItem(vanityId, new ItemType(vanityId, ItemCategory.Armor, 1, Defense: 0));
        }

        // Golden furniture drops and golden platform.
        foreach (string furnitureId in new[]
        {
            "GoldenChair", "GoldenToilet", "GoldenDoor", "GoldenTable", "GoldenBed",
            "GoldenPiano", "GoldenDresser", "GoldenSofa", "GoldenSink", "GoldenChest",
            "GoldenBathtub", "GoldenWorkbench", "GoldenClock", "GoldenLamp", "GoldenBookcase",
            "GoldenChandelier", "GoldenLantern", "GoldenCandelabra", "GoldenCandle",
        })
        {
            mod.AddItem(furnitureId, new ItemType(furnitureId, ItemCategory.Material, 999));
        }
        mod.AddItem("GoldenPlatform", new ItemType("GoldenPlatform", ItemCategory.Block, 999));

        // Boss trophy and Master relic.
        mod.AddItem("FlyingDutchmanTrophy", new ItemType("FlyingDutchmanTrophy", ItemCategory.Material, 999));
        mod.AddItem("FlyingDutchmanMasterTrophy", new ItemType("FlyingDutchmanMasterTrophy", ItemCategory.Material, 999));
    }
}
