using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining furniture set recipes (Moonplate, Librarian, Spike, Boulder, Crimtane, Snow) parsed from
/// vanilla Recipe.cs helper methods and standard furniture set calls. Block placeholders with original
/// Items.json names and Item_*.png icons until Player.cs/World placement supports them.
/// </summary>
internal static class VanillaRemainingFurnitureSet5Items
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("CrimtaneBathtub", new ItemType(DisplayName: "Crimtane Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneBed", new ItemType(DisplayName: "Crimtane Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneBookcase", new ItemType(DisplayName: "Crimtane Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneCandelabra", new ItemType(DisplayName: "Crimtane Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneCandle", new ItemType(DisplayName: "Crimtane Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneChair", new ItemType(DisplayName: "Crimtane Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneChandelier", new ItemType(DisplayName: "Crimtane Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneChest", new ItemType(DisplayName: "Crimtane Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneClock", new ItemType(DisplayName: "Crimtane Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneDoor", new ItemType(DisplayName: "Crimtane Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneDresser", new ItemType(DisplayName: "Crimtane Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneLamp", new ItemType(DisplayName: "Crimtane Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneLantern", new ItemType(DisplayName: "Crimtane Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtanePiano", new ItemType(DisplayName: "Crimtane Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneSink", new ItemType(DisplayName: "Crimtane Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneSofa", new ItemType(DisplayName: "Crimtane Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneTable", new ItemType(DisplayName: "Crimtane Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowBathtub", new ItemType(DisplayName: "Snow Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowBed", new ItemType(DisplayName: "Snow Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowBookcase", new ItemType(DisplayName: "Snow Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowCandelabra", new ItemType(DisplayName: "Snow Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowCandle", new ItemType(DisplayName: "Snow Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowChair", new ItemType(DisplayName: "Snow Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowChandelier", new ItemType(DisplayName: "Snow Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowChest", new ItemType(DisplayName: "Snow Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowClock", new ItemType(DisplayName: "Snow Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowDoor", new ItemType(DisplayName: "Snow Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowDresser", new ItemType(DisplayName: "Snow Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowLamp", new ItemType(DisplayName: "Snow Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowLantern", new ItemType(DisplayName: "Snow Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowPiano", new ItemType(DisplayName: "Snow Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowSink", new ItemType(DisplayName: "Snow Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowSofa", new ItemType(DisplayName: "Snow Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowTable", new ItemType(DisplayName: "Snow Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateBathtub", new ItemType(DisplayName: "Duskware Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateBed", new ItemType(DisplayName: "Duskware Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateBookcase", new ItemType(DisplayName: "Duskware Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateCandelabra", new ItemType(DisplayName: "Duskware Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateCandle", new ItemType(DisplayName: "Duskware Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateChair", new ItemType(DisplayName: "Duskware Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateChandelier", new ItemType(DisplayName: "Duskware Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateChest", new ItemType(DisplayName: "Duskware Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateClock", new ItemType(DisplayName: "Duskware Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateDoor", new ItemType(DisplayName: "Duskware Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateDresser", new ItemType(DisplayName: "Duskware Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateLamp", new ItemType(DisplayName: "Duskware Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateLantern", new ItemType(DisplayName: "Duskware Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplatePiano", new ItemType(DisplayName: "Duskware Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateSink", new ItemType(DisplayName: "Duskware Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateSofa", new ItemType(DisplayName: "Duskware Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateTable", new ItemType(DisplayName: "Duskware Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateToilet", new ItemType(DisplayName: "Duskware Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateWorkbench", new ItemType(DisplayName: "Duskware Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateBlock", new ItemType(DisplayName: "Moonplate Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianBathtub", new ItemType(DisplayName: "Librarian Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianBed", new ItemType(DisplayName: "Librarian Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianBookcase", new ItemType(DisplayName: "Librarian Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianCandelabra", new ItemType(DisplayName: "Librarian Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianCandle", new ItemType(DisplayName: "Librarian Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianChair", new ItemType(DisplayName: "Librarian Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianChandelier", new ItemType(DisplayName: "Librarian Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianChest", new ItemType(DisplayName: "Librarian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianClock", new ItemType(DisplayName: "Librarian Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianDoor", new ItemType(DisplayName: "Librarian Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianDresser", new ItemType(DisplayName: "Librarian Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianLamp", new ItemType(DisplayName: "Librarian Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianLantern", new ItemType(DisplayName: "Librarian Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianPiano", new ItemType(DisplayName: "Librarian Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianSink", new ItemType(DisplayName: "Librarian Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianSofa", new ItemType(DisplayName: "Librarian Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianTable", new ItemType(DisplayName: "Librarian Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianToilet", new ItemType(DisplayName: "Librarian Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianWorkbench", new ItemType(DisplayName: "Librarian Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianBlock", new ItemType(DisplayName: "Librarian Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeBathtub", new ItemType(DisplayName: "Spike Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeBed", new ItemType(DisplayName: "Spike Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeBookcase", new ItemType(DisplayName: "Spike Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeCandelabra", new ItemType(DisplayName: "Spike Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeCandle", new ItemType(DisplayName: "Spike Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeChair", new ItemType(DisplayName: "Spike Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeChandelier", new ItemType(DisplayName: "Spike Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeChest", new ItemType(DisplayName: "Spike Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeClock", new ItemType(DisplayName: "Spike Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeDoor", new ItemType(DisplayName: "Spike Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeDresser", new ItemType(DisplayName: "Spike Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeLamp", new ItemType(DisplayName: "Spike Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeLantern", new ItemType(DisplayName: "Spike Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikePiano", new ItemType(DisplayName: "Spike Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeSink", new ItemType(DisplayName: "Spike Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeSofa", new ItemType(DisplayName: "Spike Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeTable", new ItemType(DisplayName: "Spike Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeToilet", new ItemType(DisplayName: "Spike Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeWorkbench", new ItemType(DisplayName: "Spike Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeBlock", new ItemType(DisplayName: "Spike Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderBathtub", new ItemType(DisplayName: "Boulder Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderBed", new ItemType(DisplayName: "Boulder Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderBookcase", new ItemType(DisplayName: "Boulder Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderCandelabra", new ItemType(DisplayName: "Boulder Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderCandle", new ItemType(DisplayName: "Boulder Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderChair", new ItemType(DisplayName: "Boulder Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderChandelier", new ItemType(DisplayName: "Boulder Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderChest", new ItemType(DisplayName: "Boulder Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderClock", new ItemType(DisplayName: "Boulder Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderDoor", new ItemType(DisplayName: "Boulder Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderDresser", new ItemType(DisplayName: "Boulder Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderLamp", new ItemType(DisplayName: "Boulder Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderLantern", new ItemType(DisplayName: "Boulder Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderPiano", new ItemType(DisplayName: "Boulder Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderSink", new ItemType(DisplayName: "Boulder Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderSofa", new ItemType(DisplayName: "Boulder Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderTable", new ItemType(DisplayName: "Boulder Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderToilet", new ItemType(DisplayName: "Boulder Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderWorkbench", new ItemType(DisplayName: "Boulder Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderBlock", new ItemType(DisplayName: "Boulder Block", Category: ItemCategory.Block, MaxStack: 999));
    }
}
