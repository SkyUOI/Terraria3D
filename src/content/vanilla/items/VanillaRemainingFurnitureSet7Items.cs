using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining placeable recipes parsed from vanilla Recipe.cs main recipe table: stained glass,
/// bookcases, pianos, Dynasty furniture and remaining material platforms. Block placeholders with
/// original Items.json names and Item_*.png icons until Player.cs/World placement supports them.
/// </summary>
internal static class VanillaRemainingFurnitureSet7Items
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("PurpleStainedGlass", new ItemType(DisplayName: "Purple Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowStainedGlass", new ItemType(DisplayName: "Yellow Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueStainedGlass", new ItemType(DisplayName: "Blue Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenStainedGlass", new ItemType(DisplayName: "Green Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedStainedGlass", new ItemType(DisplayName: "Red Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MulticoloredStainedGlass", new ItemType(DisplayName: "Multicolored Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyBookcase", new ItemType(DisplayName: "Spooky Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodBookcase", new ItemType(DisplayName: "Living Wood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodBookcase", new ItemType(DisplayName: "Shadewood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneBookcase", new ItemType(DisplayName: "Bone Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyChandelier", new ItemType(DisplayName: "Large Dynasty Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyLamp", new ItemType(DisplayName: "Dynasty Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyLantern", new ItemType(DisplayName: "Dynasty Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyCandelabra", new ItemType(DisplayName: "Large Dynasty Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyChair", new ItemType(DisplayName: "Dynasty Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyChest", new ItemType(DisplayName: "Dynasty Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyBed", new ItemType(DisplayName: "Dynasty Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyBathtub", new ItemType(DisplayName: "Dynasty Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyBookcase", new ItemType(DisplayName: "Dynasty Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyCup", new ItemType(DisplayName: "Dynasty Cup", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyBowl", new ItemType(DisplayName: "Dynasty Bowl", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyCandle", new ItemType(DisplayName: "Dynasty Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassPiano", new ItemType(DisplayName: "Glass Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyTable", new ItemType(DisplayName: "Dynasty Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WhiteDynastyWall", new ItemType(DisplayName: "White Dynasty Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDynastyWall", new ItemType(DisplayName: "Blue Dynasty Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyDoor", new ItemType(DisplayName: "Dynasty Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodPiano", new ItemType(DisplayName: "Palm Wood Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodBookcase", new ItemType(DisplayName: "Palm Wood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomBookcase", new ItemType(DisplayName: "Mushroom Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomPiano", new ItemType(DisplayName: "Mushroom Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodBookcase", new ItemType(DisplayName: "Boreal Wood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodPiano", new ItemType(DisplayName: "Boreal Wood Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeBookcase", new ItemType(DisplayName: "Slime Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimePiano", new ItemType(DisplayName: "Slime Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinBookcase", new ItemType(DisplayName: "Pumpkin Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinPiano", new ItemType(DisplayName: "Pumpkin Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianPiano", new ItemType(DisplayName: "Martian Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoritePiano", new ItemType(DisplayName: "Meteorite Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarblePiano", new ItemType(DisplayName: "Marble Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GranitePiano", new ItemType(DisplayName: "Granite Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteBookcase", new ItemType(DisplayName: "Meteorite Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleBookcase", new ItemType(DisplayName: "Marble Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteBookcase", new ItemType(DisplayName: "Granite Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyPlatform", new ItemType(DisplayName: "Dynasty Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyDresser", new ItemType(DisplayName: "Dynasty Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalPiano", new ItemType(DisplayName: "Crystal Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastyPiano", new ItemType(DisplayName: "Dynasty Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalBookCase", new ItemType(DisplayName: "Crystal Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DynastySofa", new ItemType(DisplayName: "Dynasty Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarPlatform", new ItemType(DisplayName: "Solar Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexPlatform", new ItemType(DisplayName: "Vortex Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaPlatform", new ItemType(DisplayName: "Nebula Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustPlatform", new ItemType(DisplayName: "Stardust Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OrangeStainedGlass", new ItemType(DisplayName: "Orange Stained Glass", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstonePlatform", new ItemType(DisplayName: "Sandstone Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooPlatform", new ItemType(DisplayName: "Bamboo Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CoralPlatform", new ItemType(DisplayName: "Reef Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BalloonPlatform", new ItemType(DisplayName: "Balloon Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumPlatform", new ItemType(DisplayName: "Aetherium Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarPlatform", new ItemType(DisplayName: "Fallen Star Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodPlatform", new ItemType(DisplayName: "Feywood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedPlatform", new ItemType(DisplayName: "Hallowed Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicPlatform", new ItemType(DisplayName: "Gothic Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtanePlatform", new ItemType(DisplayName: "Crimtane Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FlinxFurPlatform", new ItemType(DisplayName: "Flinx Fur Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EasterPlatform", new ItemType(DisplayName: "Easter Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JellyfishPlatform", new ItemType(DisplayName: "Jellyfish Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HarpyPlatform", new ItemType(DisplayName: "Harpy Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplatePlatform", new ItemType(DisplayName: "Duskware Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianPlatform", new ItemType(DisplayName: "Librarian Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikePlatform", new ItemType(DisplayName: "Spike Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficePlatform", new ItemType(DisplayName: "Office Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenPlatform", new ItemType(DisplayName: "Forbidden Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterPlatform", new ItemType(DisplayName: "Aquarium Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderPlatform", new ItemType(DisplayName: "Boulder Platform", Category: ItemCategory.Block, MaxStack: 999));
    }
}
