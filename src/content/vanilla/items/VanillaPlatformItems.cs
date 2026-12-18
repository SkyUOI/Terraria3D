using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// All remaining vanilla platform styles (including shelves) plus Smooth Marble/Granite and Spider Nest blocks.
/// Platform voxel meshes use Tiles_19.png style rows and preserve legacy numeric voxel indices;
/// hammer half/slope shapes and placement/mining drops are wired through BlockPalette/Blocks.
/// </summary>
internal static class VanillaPlatformItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("EbonwoodPlatform", new ItemType(DisplayName: "Ebonwood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyPlatform", new ItemType(DisplayName: "Rich Mahogany Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodPlatform", new ItemType(DisplayName: "Pearlwood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BonePlatform", new ItemType(DisplayName: "Bone Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodPlatform", new ItemType(DisplayName: "Shadewood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueBrickPlatform", new ItemType(DisplayName: "Blue Brick Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkBrickPlatform", new ItemType(DisplayName: "Pink Brick Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenBrickPlatform", new ItemType(DisplayName: "Green Brick Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MetalShelf", new ItemType(DisplayName: "Metal Shelf", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BrassShelf", new ItemType(DisplayName: "Brass Shelf", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WoodShelf", new ItemType(DisplayName: "Wood Shelf", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DungeonShelf", new ItemType(DisplayName: "Dungeon Shelf", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianPlatform", new ItemType(DisplayName: "Obsidian Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassPlatform", new ItemType(DisplayName: "Glass Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinPlatform", new ItemType(DisplayName: "Pumpkin Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyPlatform", new ItemType(DisplayName: "Spooky Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodPlatform", new ItemType(DisplayName: "Palm Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomPlatform", new ItemType(DisplayName: "Mushroom Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodPlatform", new ItemType(DisplayName: "Boreal Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimePlatform", new ItemType(DisplayName: "Slime Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkPlatform", new ItemType(DisplayName: "Steampunk Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkywarePlatform", new ItemType(DisplayName: "Skyware Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodPlatform", new ItemType(DisplayName: "Living Wood Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyPlatform", new ItemType(DisplayName: "Honey Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusPlatform", new ItemType(DisplayName: "Cactus Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianPlatform", new ItemType(DisplayName: "Martian Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoritePlatform", new ItemType(DisplayName: "Meteorite Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GranitePlatform", new ItemType(DisplayName: "Granite Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarblePlatform", new ItemType(DisplayName: "Marble Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderPlatform", new ItemType(DisplayName: "Spider Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LesionPlatform", new ItemType(DisplayName: "Lesion Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleBlock", new ItemType(DisplayName: "Smooth Marble Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteBlock", new ItemType(DisplayName: "Smooth Granite Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderBlock", new ItemType(DisplayName: "Spider Nest Block", Category: ItemCategory.Block, MaxStack: 999));
    }
}
