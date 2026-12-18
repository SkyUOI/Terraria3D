using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining magic/melee/summon weapons, throwing weapons and Broken Hero Sword.
/// Damage/crit values follow Item.cs SetDefaults for 1.4.8.5; display names match
/// vanilla Items.ItemName. Casting/summon/hook projectile behavior depends on
/// Player.cs systems still tracked as pending.
/// </summary>
internal static class VanillaRemainingMagicMeleeItems
{
    public static void Register(TerrariaMod mod)
    {
        // Magic weapons/staves.
        mod.AddItem("DemonScythe", new ItemType(DisplayName: "Demon Scythe", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("MagicDagger", new ItemType(DisplayName: "Magic Dagger", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("FrostStaff", new ItemType(DisplayName: "Frost Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 46));
        mod.AddItem("PiranhaGun", new ItemType(DisplayName: "Piranha Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("RainbowGun", new ItemType(DisplayName: "Rainbow Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 45));
        mod.AddItem("ShadowbeamStaff", new ItemType(DisplayName: "Shadowbeam Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 80));
        mod.AddItem("SpectreStaff", new ItemType(DisplayName: "Spectre Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 65));
        mod.AddItem("ThunderStaff", new ItemType(DisplayName: "Thunder Zapper", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24));
        mod.AddItem("DaybloomStaff", new ItemType(DisplayName: "Daybloom Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("BejeweledStaff", new ItemType(DisplayName: "Bejeweled Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 27));

        // Melee/throwing weapons and flails.
        mod.AddItem("Spear", new ItemType(DisplayName: "Spear", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("IceBoomerang", new ItemType(DisplayName: "Ice Boomerang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 21, CritBonus: 2));
        mod.AddItem("ChainKnife", new ItemType(DisplayName: "Chain Knife", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("Sickle", new ItemType(DisplayName: "Sickle", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("FruitcakeChakram", new ItemType(DisplayName: "Fruitcake Chakram", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("BoneDagger", new ItemType(DisplayName: "Bone Throwing Knife", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 14));
        mod.AddItem("ThunderSpear", new ItemType(DisplayName: "Storm Spear", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("Mace", new ItemType(DisplayName: "Mace", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("FlamingMace", new ItemType(DisplayName: "Flaming Mace", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("SlimeSpear", new ItemType(DisplayName: "Slime Spear", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));

        // Summon staves.
        mod.AddItem("DeadlySphereStaff", new ItemType(DisplayName: "Deadly Sphere Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("BabyBirdStaff", new ItemType(DisplayName: "Finch Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 7));
        mod.AddItem("StormTigerStaff", new ItemType(DisplayName: "Desert Tiger Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 41));

        // Ranged bow that uses the generic bow path, hook accessory, and Broken Hero Sword material.
        mod.AddItem("PulseBow", new ItemType(DisplayName: "Pulse Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 80, CritBonus: 7, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("IvyWhip", new ItemType(DisplayName: "Ivy Whip", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BrokenHeroSword", new ItemType(DisplayName: "Broken Hero Sword", Category: ItemCategory.Material, MaxStack: 999));
    }
}
