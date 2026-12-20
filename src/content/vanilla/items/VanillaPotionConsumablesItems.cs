using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining potion, flask, bottled-water and crafting-mushroom items with exact vanilla names and icons.
/// Healing consumables (BottledWater/Mushroom/RestorationPotion) use exact Item.cs heal values and
/// Potion Sickness delays; MagicPower/Mining/Summoning/AmmoReservation/Lifeforce/Endurance/Rage/Wrath,
/// ObsidianSkin/Gills/Battle/Archery/Heartreach/Calming/Flipper/Fishing/Sonar/Crate and
/// Featherfall/Invisibility/Shine/NightOwl/WaterWalking/Gravitation/Spelunker/Hunter/Dangersense/BiomeSight/Torch God's Flavor/Warmth/Thorns/Titan/Inferno/Builder, 8 weapon-imbue flasks,
/// Love/Stink thrown potions (plus StrangeBrew random heal) are modeled;
/// TeleportationPotion and legacy LesserRestorationPotion (item 226 aliases to 227 in vanilla Item.cs)
/// are modeled; other buff potions, flasks and utility potions remain Material placeholders until modeled.
/// </summary>
internal static class VanillaPotionConsumablesItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("BottledWater", new ItemType(DisplayName: "Bottled Water", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 45f, HealAmount: 30)); // ItemID 126 healLife 30, restorationDelay 2700 ticks
        mod.AddItem("Mushroom", new ItemType(DisplayName: "Mushroom", Category: ItemCategory.Consumable, MaxStack: 999, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 30f, HealAmount: 15)); // ItemID 5 healLife 15, mushroomDelay 1800 ticks
        mod.AddItem("LesserRestorationPotion", new ItemType(DisplayName: "Lesser Restoration Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 45f, HealAmount: 90)); // legacy ItemID 226 aliases to 227 in vanilla Item.cs (heal 90, restorationDelay 2700 ticks)
        mod.AddItem("RestorationPotion", new ItemType(DisplayName: "Restoration Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "PotionSickness", BuffDuration: 45f, HealAmount: 90)); // ItemID 227 healLife 90, restorationDelay 2700 ticks
        mod.AddItem("ObsidianSkinPotion", new ItemType(DisplayName: "Obsidian Skin Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "ObsidianSkin", BuffDuration: 360f)); // ItemID 288 buff 1, 21600 ticks
        mod.AddItem("GillsPotion", new ItemType(DisplayName: "Gills Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Gills", BuffDuration: 240f)); // ItemID 291 buff 4, 14400 ticks
        mod.AddItem("MagicPowerPotion", new ItemType(DisplayName: "Magic Power Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "MagicPower", BuffDuration: 240f)); // ItemID 294 buff 7, 14400 ticks
        mod.AddItem("FeatherfallPotion", new ItemType(DisplayName: "Featherfall Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Featherfall", BuffDuration: 600f)); // ItemID 295 buff 8, 36000 ticks
        mod.AddItem("SpelunkerPotion", new ItemType(DisplayName: "Spelunker Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Spelunker", BuffDuration: 300f)); // ItemID 296 buff 9, 18000 ticks
        mod.AddItem("InvisibilityPotion", new ItemType(DisplayName: "Invisibility Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Invisibility", BuffDuration: 180f)); // ItemID 297 buff 10, 10800 ticks
        mod.AddItem("ShinePotion", new ItemType(DisplayName: "Shine Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Shine", BuffDuration: 600f)); // ItemID 298 buff 11, 36000 ticks
        mod.AddItem("NightOwlPotion", new ItemType(DisplayName: "Night Owl Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "NightOwl", BuffDuration: 600f)); // ItemID 299 buff 12, 36000 ticks
        mod.AddItem("BattlePotion", new ItemType(DisplayName: "Battle Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Battle", BuffDuration: 420f)); // ItemID 300 buff 13, 25200 ticks
        mod.AddItem("ThornsPotion", new ItemType(DisplayName: "Thorns Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Thorns", BuffDuration: 480f)); // ItemID 301 buff 14 Thorns, 28800 ticks
        mod.AddItem("WaterWalkingPotion", new ItemType(DisplayName: "Water Walking Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WaterWalking", BuffDuration: 600f)); // ItemID 302 buff 15, 36000 ticks
        mod.AddItem("ArcheryPotion", new ItemType(DisplayName: "Archery Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Archery", BuffDuration: 480f)); // ItemID 303 buff 16, 28800 ticks
        mod.AddItem("HunterPotion", new ItemType(DisplayName: "Hunter Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Hunter", BuffDuration: 480f)); // ItemID 304 buff 17, 28800 ticks
        mod.AddItem("GravitationPotion", new ItemType(DisplayName: "Gravitation Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Gravitation", BuffDuration: 180f)); // ItemID 305 buff 18, 10800 ticks
        mod.AddItem("FlaskofVenom", new ItemType(DisplayName: "Flask of Venom", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueVenom", BuffDuration: 1200f)); // ItemID 1340 buff 71, 72000 ticks
        mod.AddItem("FlaskofCursedFlames", new ItemType(DisplayName: "Flask of Cursed Flames", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueCursedFlames", BuffDuration: 1200f)); // ItemID 1353 buff 73, 72000 ticks
        mod.AddItem("FlaskofFire", new ItemType(DisplayName: "Flask of Fire", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueFire", BuffDuration: 1200f)); // ItemID 1354 buff 74, 72000 ticks
        mod.AddItem("FlaskofGold", new ItemType(DisplayName: "Flask of Gold", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueGold", BuffDuration: 1200f)); // ItemID 1355 buff 75, 72000 ticks
        mod.AddItem("FlaskofIchor", new ItemType(DisplayName: "Flask of Ichor", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueIchor", BuffDuration: 1200f)); // ItemID 1356 buff 76, 72000 ticks
        mod.AddItem("FlaskofNanites", new ItemType(DisplayName: "Flask of Nanites", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueNanites", BuffDuration: 1200f)); // ItemID 1357 buff 77, 72000 ticks
        mod.AddItem("FlaskofParty", new ItemType(DisplayName: "Flask of Party", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbueConfetti", BuffDuration: 1200f)); // ItemID 1358 buff 78, 72000 ticks
        mod.AddItem("FlaskofPoison", new ItemType(DisplayName: "Flask of Poison", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "WeaponImbuePoison", BuffDuration: 1200f)); // ItemID 1359 buff 79, 72000 ticks
        mod.AddItem("MiningPotion", new ItemType(DisplayName: "Mining Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Mining", BuffDuration: 600f)); // ItemID 2322 buff 104, 36000 ticks
        mod.AddItem("HeartreachPotion", new ItemType(DisplayName: "Heartreach Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Heartreach", BuffDuration: 480f)); // ItemID 2323 buff 105, 28800 ticks
        mod.AddItem("CalmingPotion", new ItemType(DisplayName: "Calming Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Calm", BuffDuration: 720f)); // ItemID 2324 buff 106 (Calm), 43200 ticks
        mod.AddItem("BuilderPotion", new ItemType(DisplayName: "Builder Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Builder", BuffDuration: 2700f)); // ItemID 2325 buff 107 Builder, 162000 ticks
        mod.AddItem("TitanPotion", new ItemType(DisplayName: "Titan Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Titan", BuffDuration: 480f)); // ItemID 2326 buff 108 Titan, 28800 ticks
        mod.AddItem("FlipperPotion", new ItemType(DisplayName: "Flipper Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Flipper", BuffDuration: 480f)); // ItemID 2327 buff 109, 28800 ticks
        mod.AddItem("SummoningPotion", new ItemType(DisplayName: "Summoning Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Summoning", BuffDuration: 480f)); // ItemID 2328 buff 110, 28800 ticks
        mod.AddItem("TrapsightPotion", new ItemType(DisplayName: "Dangersense Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Dangersense", BuffDuration: 600f)); // ItemID 2329 buff 111, 36000 ticks
        mod.AddItem("AmmoReservationPotion", new ItemType(DisplayName: "Ammo Reservation Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "AmmoReservation", BuffDuration: 480f)); // ItemID 2344 buff 112, 28800 ticks
        mod.AddItem("LifeforcePotion", new ItemType(DisplayName: "Lifeforce Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Lifeforce", BuffDuration: 480f)); // ItemID 2345 buff 113, 28800 ticks
        mod.AddItem("EndurancePotion", new ItemType(DisplayName: "Endurance Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Endurance", BuffDuration: 240f)); // ItemID 2346 buff 114, 14400 ticks
        mod.AddItem("RagePotion", new ItemType(DisplayName: "Rage Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Rage", BuffDuration: 240f)); // ItemID 2347 buff 115, 14400 ticks
        mod.AddItem("InfernoPotion", new ItemType(DisplayName: "Inferno Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Inferno", BuffDuration: 240f)); // ItemID 2348 buff 116 Inferno, 14400 ticks
        mod.AddItem("WrathPotion", new ItemType(DisplayName: "Wrath Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Wrath", BuffDuration: 240f)); // ItemID 2349 buff 117, 14400 ticks
        mod.AddItem("TeleportationPotion", new ItemType(DisplayName: "Teleportation Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2351 random-location teleport, no buff
        mod.AddItem("LovePotion", new ItemType(DisplayName: "Love Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true)); // ItemID 2352 thrown projectile 370 -> Lovestruck 1800 ticks
        mod.AddItem("FishingPotion", new ItemType(DisplayName: "Fishing Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Fishing", BuffDuration: 480f)); // ItemID 2354 buff 121, 28800 ticks
        mod.AddItem("SonarPotion", new ItemType(DisplayName: "Sonar Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Sonar", BuffDuration: 480f)); // ItemID 2355 buff 122, 28800 ticks
        mod.AddItem("CratePotion", new ItemType(DisplayName: "Crate Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Crate", BuffDuration: 240f)); // ItemID 2356 buff 123, 14400 ticks
        mod.AddItem("WarmthPotion", new ItemType(DisplayName: "Warmth Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "Warmth", BuffDuration: 900f)); // ItemID 2359 buff 124 Warmth, 54000 ticks
        mod.AddItem("StrangeBrew", new ItemType(DisplayName: "Strange Brew", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, HealAmount: 70)); // ItemID 3001 healLife 70 -> random 70-120, 40-70s Potion Sickness, 60/120/240t invulnerability
        mod.AddItem("BiomeSightPotion", new ItemType(DisplayName: "Biome Sight Potion", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "BiomeSight", BuffDuration: 300f)); // ItemID 5211 buff 343, 18000 ticks
        mod.AddItem("TorchGodPotion", new ItemType(DisplayName: "Torch God's Flavor", Category: ItemCategory.Consumable, MaxStack: 30, IsConsumable: true, BuffOnUse: "TorchGodPotion", BuffDuration: 480f)); // ItemID 5573 buff 376 Torch Blessing, 28800 ticks
    }
}
