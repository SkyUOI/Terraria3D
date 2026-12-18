using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Classic/hardmode magic and ranged weapons plus Spell Tome/Harp/Desert Spirit
/// Lamp ingredients with exact Item.cs damage/crit values and Recipe.cs recipes.
/// Special magic projectiles/flails are blocked by Player.cs WIP; drops are wired
/// in VanillaLootTables.
/// </summary>
internal static class VanillaMagicWeaponsDropsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("FlowerofFire", new ItemType(DisplayName: "Flower of Fire", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 85));
        mod.AddItem("MagicMissile", new ItemType(DisplayName: "Magic Missile", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("AquaScepter", new ItemType(DisplayName: "Aqua Scepter", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 90));
        mod.AddItem("Flamelash", new ItemType(DisplayName: "Flamelash", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 32));
        mod.AddItem("Sunfury", new ItemType(DisplayName: "Sunfury", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 32, CritBonus: 7));
        mod.AddItem("DarkLance", new ItemType(DisplayName: "Dark Lance", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 34));
        mod.AddItem("Trident", new ItemType(DisplayName: "Trident", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("StaffofRegrowth", new ItemType(DisplayName: "Staff of Regrowth", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 7));
        mod.AddItem("IceRod", new ItemType(DisplayName: "Ice Rod", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 28));
        mod.AddItem("MagicalHarp", new ItemType(DisplayName: "Magical Harp", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 42));
        mod.AddItem("CrystalStorm", new ItemType(DisplayName: "Crystal Storm", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("CursedFlames", new ItemType(DisplayName: "Cursed Flames", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("GoldenShower", new ItemType(DisplayName: "Golden Shower", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("NimbusRod", new ItemType(DisplayName: "Nimbus Rod", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("FlowerofFrost", new ItemType(DisplayName: "Flower of Frost", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("Uzi", new ItemType(DisplayName: "Uzi", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("MagnetSphere", new ItemType(DisplayName: "Magnet Sphere", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 48));
        mod.AddItem("Bananarang", new ItemType(DisplayName: "Bananarang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 45));
        mod.AddItem("Keybrand", new ItemType(DisplayName: "Keybrand", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 105, CritBonus: 16));
        mod.AddItem("Marrow", new ItemType(DisplayName: "Marrow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40, CritBonus: 5));
        mod.AddItem("UnholyTrident", new ItemType(DisplayName: "Unholy Trident", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 77));
        mod.AddItem("InfernoFork", new ItemType(DisplayName: "Inferno Fork", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("CrystalVileShard", new ItemType(DisplayName: "Crystal Vile Shard", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("ShadowFlameHexDoll", new ItemType(DisplayName: "Shadowflame Hex Doll", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 32, CritBonus: 3));
        mod.AddItem("SoulDrain", new ItemType(DisplayName: "Life Drain", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 35));
        mod.AddItem("SpiritFlame", new ItemType(DisplayName: "Spirit Flame", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 85));
        mod.AddItem("SkyFracture", new ItemType(DisplayName: "Sky Fracture", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 38, CritBonus: 20));
        mod.AddItem("SpellTome", new ItemType(DisplayName: "Spell Tome", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Harp", new ItemType(DisplayName: "Harp", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DjinnLamp", new ItemType(DisplayName: "Desert Spirit Lamp", Category: ItemCategory.Material, MaxStack: 999));
    }
}
