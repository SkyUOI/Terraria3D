using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining placeable craftable decor, furniture, lighting, fences, walls, containers and replicas
/// with exact Recipe.cs recipes and original Item_*.png icons. Block placeholders until Player.cs/World
/// placement systems support general placeables; the three cracked bricks/Feywood remain for model integration.
/// </summary>
internal static class VanillaRemainingPlaceableItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("FishBowl", new ItemType(DisplayName: "Fish Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LampPost", new ItemType(DisplayName: "Lamp Post", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Barrel", new ItemType(DisplayName: "Barrel", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TrashCan", new ItemType(DisplayName: "Trash Can", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkVase", new ItemType(DisplayName: "Pink Vase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Mug", new ItemType(DisplayName: "Mug", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Keg", new ItemType(DisplayName: "Keg", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Throne", new ItemType(DisplayName: "Throne", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Bowl", new ItemType(DisplayName: "Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WoodenBeam", new ItemType(DisplayName: "Wooden Beam", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Mannequin", new ItemType(DisplayName: "Mannequin", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Boulder", new ItemType(DisplayName: "Boulder", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlatinumCandelabra", new ItemType(DisplayName: "Platinum Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LeadAnvil", new ItemType(DisplayName: "Lead Anvil", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarinaBottle", new ItemType(DisplayName: "Star in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WoodenFence", new ItemType(DisplayName: "Wooden Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LeadFence", new ItemType(DisplayName: "Lead Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BarStool", new ItemType(DisplayName: "Bar Stool", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Bar", new ItemType(DisplayName: "Bar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Jackelier", new ItemType(DisplayName: "Jackelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Womannquin", new ItemType(DisplayName: "Womannequin", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FireflyinaBottle", new ItemType(DisplayName: "Firefly in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LightningBuginaBottle", new ItemType(DisplayName: "Lightning Bug in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassKiln", new ItemType(DisplayName: "Glass Kiln", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Terrarium", new ItemType(DisplayName: "Terrarium", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonwoodFence", new ItemType(DisplayName: "Ebonwood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyFence", new ItemType(DisplayName: "Rich Mahogany Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodFence", new ItemType(DisplayName: "Pearlwood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodFence", new ItemType(DisplayName: "Shadewood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassBowl", new ItemType(DisplayName: "Glass Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WineGlass", new ItemType(DisplayName: "Wine Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyCup", new ItemType(DisplayName: "Honey Cup", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IronFence", new ItemType(DisplayName: "Iron Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueJellyfishJar", new ItemType(DisplayName: "Blue Jellyfish Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenJellyfishJar", new ItemType(DisplayName: "Green Jellyfish Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkJellyfishJar", new ItemType(DisplayName: "Pink Jellyfish Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodFence", new ItemType(DisplayName: "Boreal Wood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodFence", new ItemType(DisplayName: "Palm Wood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodBench", new ItemType(DisplayName: "Palm Wood Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodCandelabra", new ItemType(DisplayName: "Palm Wood Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomBench", new ItemType(DisplayName: "Mushroom Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomCandelabra", new ItemType(DisplayName: "Mushroom Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodCandelabra", new ItemType(DisplayName: "Boreal Wood Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeCandelabra", new ItemType(DisplayName: "Slime Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeaponRack", new ItemType(DisplayName: "Weapon Rack", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianLamppost", new ItemType(DisplayName: "Martian Lamppost", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteClock", new ItemType(DisplayName: "Meteorite Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleClock", new ItemType(DisplayName: "Marble Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteSink", new ItemType(DisplayName: "Meteorite Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleSink", new ItemType(DisplayName: "Marble Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteCandelabra", new ItemType(DisplayName: "Meteorite Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleCandelabra", new ItemType(DisplayName: "Marble Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteCandelabra", new ItemType(DisplayName: "Granite Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ItemFrame", new ItemType(DisplayName: "Item Frame", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fireplace", new ItemType(DisplayName: "Fireplace", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Chimney", new ItemType(DisplayName: "Chimney", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Sun", new ItemType(DisplayName: "Logic Sensor (Day)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Moon", new ItemType(DisplayName: "Logic Sensor (Night)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LogicSensor_Above", new ItemType(DisplayName: "Logic Sensor (Player Above)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AnnouncementBox", new ItemType(DisplayName: "Announcement Box", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeightedPressurePlatePink", new ItemType(DisplayName: "Pink Weighted Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeightedPressurePlateOrange", new ItemType(DisplayName: "Orange Weighted Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeightedPressurePlatePurple", new ItemType(DisplayName: "Purple Weighted Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeightedPressurePlateCyan", new ItemType(DisplayName: "Cyan Weighted Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("UltraBrightCampfire", new ItemType(DisplayName: "Ultrabright Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneCampfire", new ItemType(DisplayName: "Bone Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalCandelabra", new ItemType(DisplayName: "Crystal Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalSink", new ItemType(DisplayName: "Crystal Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalClock", new ItemType(DisplayName: "Crystal Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkywareClock2", new ItemType(DisplayName: "Sunplate Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalSofaHowDoesThatEvenWork", new ItemType(DisplayName: "Crystal Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderCandelabra", new ItemType(DisplayName: "Spider Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderClock", new ItemType(DisplayName: "Spider Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderSinkSpiderSinkDoesWhateverASpiderSinkDoes", new ItemType(DisplayName: "Spider Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HatRack", new ItemType(DisplayName: "Hat Rack", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PicnicTableWithCloth", new ItemType(DisplayName: "Fancy Picnic Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WeatherVane", new ItemType(DisplayName: "Weather Vane", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VoidVault", new ItemType(DisplayName: "Void Vault", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrackedBlueBrick", new ItemType(DisplayName: "Cracked Blue Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrackedGreenBrick", new ItemType(DisplayName: "Cracked Green Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrackedPinkBrick", new ItemType(DisplayName: "Cracked Pink Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FoodPlatter", new ItemType(DisplayName: "Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldDragonflyJar", new ItemType(DisplayName: "Gold Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RollingCactus", new ItemType(DisplayName: "Rolling Cactus", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ThinIce", new ItemType(DisplayName: "Thin Ice", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Grate", new ItemType(DisplayName: "Grate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WroughtIronFence", new ItemType(DisplayName: "Wrought Iron Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleColumn", new ItemType(DisplayName: "Marble Column", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DesertCampfire", new ItemType(DisplayName: "Desert Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CoralCampfire", new ItemType(DisplayName: "Coral Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptCampfire", new ItemType(DisplayName: "Corrupt Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonCampfire", new ItemType(DisplayName: "Crimson Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedCampfire", new ItemType(DisplayName: "Hallowed Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JungleCampfire", new ItemType(DisplayName: "Jungle Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleLight", new ItemType(DisplayName: "Soul of Light in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleNight", new ItemType(DisplayName: "Soul of Night in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleFlight", new ItemType(DisplayName: "Soul of Flight in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleSight", new ItemType(DisplayName: "Soul of Sight in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleMight", new ItemType(DisplayName: "Soul of Might in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SoulBottleFright", new ItemType(DisplayName: "Soul of Fright in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TatteredWoodSign", new ItemType(DisplayName: "Tattered Wood Sign", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealBeam", new ItemType(DisplayName: "Boreal Beam", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyBeam", new ItemType(DisplayName: "Rich Mahogany Beam", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteColumn", new ItemType(DisplayName: "Granite Column", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomBeam", new ItemType(DisplayName: "Mushroom Beam", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AccentSlab", new ItemType(DisplayName: "Stone Accent Slab", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmpressButterflyJar", new ItemType(DisplayName: "Prismatic Lacewing Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeaKettle", new ItemType(DisplayName: "Teapot", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BeeHive", new ItemType(DisplayName: "Bee Hive", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AntlionEggs", new ItemType(DisplayName: "Antlion Eggs", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodCandelabra", new ItemType(DisplayName: "Ash Wood Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodClock", new ItemType(DisplayName: "Ash Wood Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodSink", new ItemType(DisplayName: "Ash Wood Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodFence", new ItemType(DisplayName: "Ash Wood Fence", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RepairedLifeCrystal", new ItemType(DisplayName: "Repaired Life Crystal", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RepairedManaCrystal", new ItemType(DisplayName: "Repaired Mana Crystal", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ChlorophyteExtractinator", new ItemType(DisplayName: "Chlorophyte Extractinator", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomCampfire", new ItemType(DisplayName: "Mushroom Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlaceableHealingPotion", new ItemType(DisplayName: "Decorative Healing Potion", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlaceableManaPotion", new ItemType(DisplayName: "Decorative Mana Potion", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerCampfire", new ItemType(DisplayName: "Aether Campfire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemonAltarReplica", new ItemType(DisplayName: "Replica Demon Altar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonAltarReplica", new ItemType(DisplayName: "Replica Crimson Altar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadowOrbReplica", new ItemType(DisplayName: "Replica Shadow Orb", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonHeartReplica", new ItemType(DisplayName: "Replica Crimson Heart", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CobwebReplica", new ItemType(DisplayName: "Decorative Cobweb", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DeadCellsDisplayJar", new ItemType(DisplayName: "Item Flask", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkBanner", new ItemType(DisplayName: "Pink Banner", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WhiteBanner", new ItemType(DisplayName: "White Banner", Category: ItemCategory.Block, MaxStack: 999));
        // Vanilla ItemID 3391-3393 subterranean cavern critter banners, craftable at
        // Loom (tile 86, mapped to WorkBench) with Ecto Mist (needGraveyardBiome).
        mod.AddItem("SalamanderBanner", new ItemType(DisplayName: "Salamander Banner", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GiantShellyBanner", new ItemType(DisplayName: "Giant Shelly Banner", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrawdadBanner", new ItemType(DisplayName: "Crawdad Banner", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Feywood", new ItemType(DisplayName: "Feywood", Category: ItemCategory.Block, MaxStack: 999));
    }
}
