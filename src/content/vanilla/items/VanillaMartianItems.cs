using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Martian Madness drops and vanity items (vanilla Item IDs 2749/2769/2771/2795-2808/2860/
/// 2880/2882/3358/4815/4939/6173).
/// </summary>
internal static class VanillaMartianItems
{
    public static void Register(TerrariaMod mod)
    {
        // Boss weapons / tools / mounts (vanilla Item.cs damage values).
        foreach (var (itemId, damage, category) in new[]
        {
            ("XenoStaff", 36, ItemCategory.Weapon),
            ("CosmicCarKey", 0, ItemCategory.Accessory),
            ("BrainScrambler", 0, ItemCategory.Accessory),
            ("LaserMachinegun", 60, ItemCategory.Weapon),
            ("ElectrosphereLauncher", 40, ItemCategory.Weapon),
            ("Xenopopper", 45, ItemCategory.Weapon),
            ("LaserDrill", 35, ItemCategory.Tool),
            ("AntiGravityHook", 0, ItemCategory.Accessory),
            ("ChargedBlasterCannon", 100, ItemCategory.Weapon),
            ("InfluxWaver", 100, ItemCategory.Weapon),
            ("ArcSurge", 180, ItemCategory.Weapon),
        })
        {
            mod.AddItem(itemId, new ItemType(itemId, category, 1, Damage: damage));
        }

        // Enemy material drop.
        mod.AddItem("MartianConduitPlating", new ItemType("MartianConduitPlating", ItemCategory.Material, 999));

        // Boss trophy, master relic and pet collectible.
        foreach (string collectible in new[]
        {
            "MartianSaucerTrophy", "UFOMasterTrophy", "MartianPetItem",
        })
        {
            mod.AddItem(collectible, new ItemType(collectible, ItemCategory.Material, 999));
        }

        // Vanity armor (0 defense; equippable in matching head/body/legs slots).
        foreach (string vanityId in new[]
        {
            "MartianCostumeMask", "MartianCostumeShirt", "MartianCostumePants",
            "MartianUniformHelmet", "MartianUniformTorso", "MartianUniformPants",
        })
        {
            mod.AddItem(vanityId, new ItemType(vanityId, ItemCategory.Armor, 1, Defense: 0));
        }
    }
}
