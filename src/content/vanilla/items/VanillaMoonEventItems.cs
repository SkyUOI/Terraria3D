using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Pumpkin Moon / Frost Moon summon items, materials, boss drops, vanity sets and weapons
/// (vanilla item IDs 225/547/1225/1508/1725/1729/1782-1857/1871-1962/4444/4680/4793-4814/4941-4945).
/// </summary>
internal static class VanillaMoonEventItems
{
    public static void Register(TerrariaMod mod)
    {
        // Event summon items (vanilla 1844 Pumpkin Moon Medallion, 1958 Naughty Present).
        mod.AddItem("PumpkinMoonMedallion", new ItemType(
            DisplayName: "PumpkinMoonMedallion",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true));
        mod.AddItem("NaughtyPresent", new ItemType(
            DisplayName: "NaughtyPresent",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true));

        // Crafting ingredients used by the two event summon recipes.
        foreach (string materialId in new[] { "Pumpkin", "Ectoplasm", "Silk", "SpookyWood" })
            mod.AddItem(materialId, new ItemType(materialId, ItemCategory.Material, 999));

        // Ammunition.
        mod.AddItem("CandyCorn", new ItemType("CandyCorn", ItemCategory.Ammo, 999, Damage: 9));
        mod.AddItem("ExplosiveJackOLantern", new ItemType("ExplosiveJackOLantern", ItemCategory.Ammo, 999, Damage: 60));
        mod.AddItem("Stake", new ItemType("Stake", ItemCategory.Ammo, 999, Damage: 25));

        // Crafting / accessory-drop materials.
        foreach (string materialId in new[] { "BlackFairyDust", "SpookyTwig" })
            mod.AddItem(materialId, new ItemType(materialId, ItemCategory.Material, 999));

        // Event boss weapons (authentic vanilla damage values from Item.cs SetDefaults).
        foreach (var (weaponId, damage, critBonus) in new[]
        {
            ("CandyCornRifle", 60, 6), ("JackOLanternLauncher", 85, 6), ("StakeLauncher", 75, 10),
            ("TheHorsemansBlade", 150, 0), ("BatScepter", 45, 0), ("RavenStaff", 55, 0),
            ("ScytheWhip", 110, 0), ("ChristmasTreeSword", 86, 0), ("Razorpine", 48, 0),
            ("BlizzardStaff", 58, 0), ("SnowmanCannon", 67, 0), ("NorthPole", 80, 0),
            ("ElfMelter", 57, 0), ("ChainGun", 38, 0),
        })
        {
            mod.AddItem(weaponId, new ItemType(weaponId, ItemCategory.Weapon, 1, Damage: damage,
                CritBonus: critBonus));
        }

        // Accessories / wings / hooks / mounts.
        foreach (string accessoryId in new[]
        {
            "SpookyHook", "NecromanticScroll", "FestiveWings", "ChristmasHook",
            "WitchBroom", "ReindeerBells", "SpookyWoodMountItem", "SantankMountItem",
        })
        {
            mod.AddItem(accessoryId, new ItemType(accessoryId, ItemCategory.Accessory, 1));
        }

        // Trophies, masks, master relics, pets and cosmetic drops.
        foreach (string collectible in new[]
        {
            "MourningWoodTrophy", "PumpkingTrophy", "MourningWoodMasterTrophy",
            "PumpkingMasterTrophy", "PumpkingPetItem", "CursedSapling", "SpiderEgg",
            "EverscreamTrophy", "IceQueenTrophy", "SantaNK1Trophy", "EverscreamMasterTrophy",
            "IceQueenMasterTrophy", "SantankMasterTrophy", "EverscreamPetItem", "IceQueenPetItem",
            "BabyGrinchMischiefWhistle",
        })
        {
            mod.AddItem(collectible, new ItemType(collectible, ItemCategory.Material, 999));
        }

        // Vanity armor / masks (0 defense, equippable in the matching armor slot).
        foreach (string vanityId in new[]
        {
            "ScarecrowHat", "ScarecrowShirt", "ScarecrowPants",
            "ElfHat", "ElfShirt", "ElfPants", "JackOLanternMask",
        })
        {
            mod.AddItem(vanityId, new ItemType(vanityId, ItemCategory.Armor, 1, Defense: 0));
        }
    }
}
