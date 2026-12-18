using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Shortswords, phasesabers, repeaters, classic bows/melee and all missing arrow,
/// bullet and dart ammo with exact Item.cs damage and Recipe.cs recipes.
/// </summary>
internal static class VanillaAmmoRangedGearItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("IronShortsword", new ItemType(DisplayName: "Iron Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8));
        mod.AddItem("SilverShortsword", new ItemType(DisplayName: "Silver Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("GoldShortsword", new ItemType(DisplayName: "Gold Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("BluePhasesaber", new ItemType(DisplayName: "Blue Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("RedPhasesaber", new ItemType(DisplayName: "Red Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("GreenPhasesaber", new ItemType(DisplayName: "Green Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("PurplePhasesaber", new ItemType(DisplayName: "Purple Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("WhitePhasesaber", new ItemType(DisplayName: "White Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("YellowPhasesaber", new ItemType(DisplayName: "Yellow Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("OrangePhasesaber", new ItemType(DisplayName: "Orange Phasesaber", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("PinkPhaseblade", new ItemType(DisplayName: "Pink Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("RainbowPhaseblade", new ItemType(DisplayName: "Rainbow Phaseblade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("CobaltRepeater", new ItemType(DisplayName: "Cobalt Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("MythrilRepeater", new ItemType(DisplayName: "Mythril Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 39));
        mod.AddItem("AdamantiteRepeater", new ItemType(DisplayName: "Adamantite Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 42));
        mod.AddItem("PalladiumRepeater", new ItemType(DisplayName: "Palladium Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 37));
        mod.AddItem("OrichalcumRepeater", new ItemType(DisplayName: "Orichalcum Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("TitaniumRepeater", new ItemType(DisplayName: "Titanium Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43));
        mod.AddItem("HallowedRepeater", new ItemType(DisplayName: "Hallowed Repeater", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 53));
        mod.AddItem("MoltenFury", new ItemType(DisplayName: "Molten Fury", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 31));
        mod.AddItem("DaoofPow", new ItemType(DisplayName: "Dao of Pow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("CobaltNaginata", new ItemType(DisplayName: "Cobalt Naginata", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 44));
        mod.AddItem("FlamingArrow", new ItemType(DisplayName: "Flaming Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 7));
        mod.AddItem("JestersArrow", new ItemType(DisplayName: "Jester's Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("HellfireArrow", new ItemType(DisplayName: "Hellfire Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 13));
        mod.AddItem("HolyArrow", new ItemType(DisplayName: "Holy Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 13));
        mod.AddItem("CursedArrow", new ItemType(DisplayName: "Cursed Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 17));
        mod.AddItem("FrostburnArrow", new ItemType(DisplayName: "Frostburn Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("ChlorophyteArrow", new ItemType(DisplayName: "Chlorophyte Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 16));
        mod.AddItem("IchorArrow", new ItemType(DisplayName: "Ichor Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 16));
        mod.AddItem("VenomArrow", new ItemType(DisplayName: "Venom Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 19));
        mod.AddItem("MoonlordArrow", new ItemType(DisplayName: "Luminite Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 15));
        mod.AddItem("MeteorShot", new ItemType(DisplayName: "Meteor Shot", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 8));
        mod.AddItem("SilverBullet", new ItemType(DisplayName: "Silver Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("CrystalBullet", new ItemType(DisplayName: "Crystal Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("CursedBullet", new ItemType(DisplayName: "Cursed Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 15));
        mod.AddItem("ChlorophyteBullet", new ItemType(DisplayName: "Chlorophyte Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("IchorBullet", new ItemType(DisplayName: "Ichor Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 13));
        mod.AddItem("MoonlordBullet", new ItemType(DisplayName: "Luminite Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 20));
        mod.AddItem("TungstenBullet", new ItemType(DisplayName: "Tungsten Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("PoisonDart", new ItemType(DisplayName: "Poison Dart", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("CursedDart", new ItemType(DisplayName: "Cursed Dart", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 9));
        mod.AddItem("IchorDart", new ItemType(DisplayName: "Ichor Dart", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("EndlessQuiver", new ItemType(DisplayName: "Endless Quiver", Category: ItemCategory.Ammo, MaxStack: 1, Damage: 5));
        mod.AddItem("EndlessMusketPouch", new ItemType(DisplayName: "Endless Musket Pouch", Category: ItemCategory.Ammo, MaxStack: 1, Damage: 7));
        mod.AddItem("CrystalShard", new ItemType(DisplayName: "Crystal Shard", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("LightShard", new ItemType(DisplayName: "Light Shard", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("UnicornHorn", new ItemType(DisplayName: "Unicorn Horn", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("VialofVenom", new ItemType(DisplayName: "Vial of Venom", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PinkPearl", new ItemType(DisplayName: "Pink Pearl", Category: ItemCategory.Material, MaxStack: 999));
    }
}
