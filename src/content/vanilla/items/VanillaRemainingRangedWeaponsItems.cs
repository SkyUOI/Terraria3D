using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining ranged weapons, guns, throwing knives and Dark Shard material.
/// Damage/crit values follow Item.cs SetDefaults for 1.4.8.5; display names match
/// vanilla Items.ItemName. Ranged firing depends on Player.cs weapon handlers.
/// </summary>
internal static class VanillaRemainingRangedWeaponsItems
{
    public static void Register(TerrariaMod mod)
    {
        // Guns and launchers.
        mod.AddItem("FlintlockPistol", new ItemType(DisplayName: "Flintlock Pistol", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 13, CritBonus: 6));
        mod.AddItem("Minishark", new ItemType(DisplayName: "Minishark", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6));
        mod.AddItem("Handgun", new ItemType(DisplayName: "Handgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26));
        mod.AddItem("StarCannon", new ItemType(DisplayName: "Star Cannon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("PhoenixBlaster", new ItemType(DisplayName: "Phoenix Blaster", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 30));
        mod.AddItem("Shotgun", new ItemType(DisplayName: "Shotgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24));
        mod.AddItem("TacticalShotgun", new ItemType(DisplayName: "Tactical Shotgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 36));
        mod.AddItem("RocketLauncher", new ItemType(DisplayName: "Rocket Launcher", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("ProximityMineLauncher", new ItemType(DisplayName: "Proximity Mine Launcher", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 80));
        mod.AddItem("FlareGun", new ItemType(DisplayName: "Flare Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 2));
        mod.AddItem("SniperRifle", new ItemType(DisplayName: "Sniper Rifle", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 200, CritBonus: 25));
        mod.AddItem("SnowballCannon", new ItemType(DisplayName: "Snowball Cannon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("DartPistol", new ItemType(DisplayName: "Dart Pistol", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 28));
        mod.AddItem("DartRifle", new ItemType(DisplayName: "Dart Rifle", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 52));
        mod.AddItem("NailGun", new ItemType(DisplayName: "Nail Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 85));
        mod.AddItem("SuperStarCannon", new ItemType(DisplayName: "Super Star Shooter", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("QuadBarrelShotgun", new ItemType(DisplayName: "Quad-Barrel Shotgun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("FireworksLauncher", new ItemType(DisplayName: "Celebration", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("OnyxBlaster", new ItemType(DisplayName: "Onyx Blaster", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24));
        mod.AddItem("PainterPaintballGun", new ItemType(DisplayName: "Paintball Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12, CritBonus: 7));
        mod.AddItem("ConfettiGun", new ItemType(DisplayName: "Confetti Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 0));
        mod.AddItem("WaterGun", new ItemType(DisplayName: "Water Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 0));
        mod.AddItem("ShimmerGun", new ItemType(DisplayName: "Shimmer Gun", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 0));

        // Throwing knives and the Skull Bow.
        mod.AddItem("ThrowingKnife", new ItemType(DisplayName: "Throwing Knife", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 12));
        mod.AddItem("PoisonedKnife", new ItemType(DisplayName: "Poisoned Knife", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 14, CritBonus: 4));
        mod.AddItem("SkeletonBow", new ItemType(DisplayName: "Skull Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8, Tooltip: "Uses arrows as ammo"));

        // Onyx Blaster crafting material.
        mod.AddItem("DarkShard", new ItemType(DisplayName: "Dark Shard", Category: ItemCategory.Material, MaxStack: 999));
    }
}
