using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining furniture set recipes (Pine, Stone, Cloud, Office, Forbidden, Water) parsed from
/// vanilla Recipe.cs helper methods and standard furniture set calls. Block placeholders with original
/// Items.json names and Item_*.png icons until Player.cs/World placement supports them.
/// </summary>
internal static class VanillaRemainingFurnitureSet3Items
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("WaterChest", new ItemType(DisplayName: "Water Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineDoor", new ItemType(DisplayName: "Pine Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineChair", new ItemType(DisplayName: "Pine Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineTable", new ItemType(DisplayName: "Pine Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneDoor", new ItemType(DisplayName: "Stone Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineBathtub", new ItemType(DisplayName: "Pine Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineBed", new ItemType(DisplayName: "Pine Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineBookcase", new ItemType(DisplayName: "Pine Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineCandelabra", new ItemType(DisplayName: "Pine Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineCandle", new ItemType(DisplayName: "Pine Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineChandelier", new ItemType(DisplayName: "Pine Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineChest", new ItemType(DisplayName: "Pine Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineClock", new ItemType(DisplayName: "Pine Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineDresser", new ItemType(DisplayName: "Pine Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineLamp", new ItemType(DisplayName: "Pine Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineLantern", new ItemType(DisplayName: "Pine Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinePiano", new ItemType(DisplayName: "Pine Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineSink", new ItemType(DisplayName: "Pine Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineSofa", new ItemType(DisplayName: "Pine Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineToilet", new ItemType(DisplayName: "Pine Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineWorkbench", new ItemType(DisplayName: "Pine Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneBathtub", new ItemType(DisplayName: "Stone Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneBed", new ItemType(DisplayName: "Stone Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneBookcase", new ItemType(DisplayName: "Stone Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneCandelabra", new ItemType(DisplayName: "Stone Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneCandle", new ItemType(DisplayName: "Stone Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneChair", new ItemType(DisplayName: "Stone Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneChandelier", new ItemType(DisplayName: "Stone Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneChest", new ItemType(DisplayName: "Stone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneClock", new ItemType(DisplayName: "Stone Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneDresser", new ItemType(DisplayName: "Stone Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneLamp", new ItemType(DisplayName: "Stone Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneLantern", new ItemType(DisplayName: "Stone Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StonePiano", new ItemType(DisplayName: "Stone Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneSink", new ItemType(DisplayName: "Stone Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneSofa", new ItemType(DisplayName: "Stone Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneTable", new ItemType(DisplayName: "Stone Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneToilet", new ItemType(DisplayName: "Stone Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneWorkbench", new ItemType(DisplayName: "Stone Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudBathtub", new ItemType(DisplayName: "Cloud Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudBed", new ItemType(DisplayName: "Cloud Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudBookcase", new ItemType(DisplayName: "Cloud Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudCandelabra", new ItemType(DisplayName: "Cloud Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudCandle", new ItemType(DisplayName: "Cloud Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudChair", new ItemType(DisplayName: "Cloud Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudChandelier", new ItemType(DisplayName: "Cloud Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudChest", new ItemType(DisplayName: "Cloud Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudClock", new ItemType(DisplayName: "Cloud Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudDoor", new ItemType(DisplayName: "Cloud Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudDresser", new ItemType(DisplayName: "Cloud Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudLamp", new ItemType(DisplayName: "Cloud Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudLantern", new ItemType(DisplayName: "Cloud Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudPiano", new ItemType(DisplayName: "Cloud Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudSink", new ItemType(DisplayName: "Cloud Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudSofa", new ItemType(DisplayName: "Cloud Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudTable", new ItemType(DisplayName: "Cloud Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudToilet", new ItemType(DisplayName: "Cloud Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudWorkbench", new ItemType(DisplayName: "Cloud Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeBathtub", new ItemType(DisplayName: "Office Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeBed", new ItemType(DisplayName: "Office Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeBookcase", new ItemType(DisplayName: "Office Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeCandelabra", new ItemType(DisplayName: "Office Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeCandle", new ItemType(DisplayName: "Office Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeChair", new ItemType(DisplayName: "Office Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeChandelier", new ItemType(DisplayName: "Office Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeChest", new ItemType(DisplayName: "Office Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeClock", new ItemType(DisplayName: "Office Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeDoor", new ItemType(DisplayName: "Office Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeDresser", new ItemType(DisplayName: "Office Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeLamp", new ItemType(DisplayName: "Office Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeLantern", new ItemType(DisplayName: "Office Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficePiano", new ItemType(DisplayName: "Office Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeSink", new ItemType(DisplayName: "Office Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeSofa", new ItemType(DisplayName: "Office Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeTable", new ItemType(DisplayName: "Office Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeToilet", new ItemType(DisplayName: "Office Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeWorkbench", new ItemType(DisplayName: "Office Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenBathtub", new ItemType(DisplayName: "Forbidden Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenBed", new ItemType(DisplayName: "Forbidden Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenBookcase", new ItemType(DisplayName: "Forbidden Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenCandelabra", new ItemType(DisplayName: "Forbidden Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenCandle", new ItemType(DisplayName: "Forbidden Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenChair", new ItemType(DisplayName: "Forbidden Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenChandelier", new ItemType(DisplayName: "Forbidden Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenChest", new ItemType(DisplayName: "Forbidden Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenClock", new ItemType(DisplayName: "Forbidden Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenDoor", new ItemType(DisplayName: "Forbidden Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenDresser", new ItemType(DisplayName: "Forbidden Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenLamp", new ItemType(DisplayName: "Forbidden Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenLantern", new ItemType(DisplayName: "Forbidden Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenPiano", new ItemType(DisplayName: "Forbidden Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenSink", new ItemType(DisplayName: "Forbidden Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenSofa", new ItemType(DisplayName: "Forbidden Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenTable", new ItemType(DisplayName: "Forbidden Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenToilet", new ItemType(DisplayName: "Forbidden Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenWorkbench", new ItemType(DisplayName: "Forbidden Work Bench", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterBathtub", new ItemType(DisplayName: "Aquarium Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterBed", new ItemType(DisplayName: "Aquarium Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterBookcase", new ItemType(DisplayName: "Aquarium Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterCandelabra", new ItemType(DisplayName: "Aquarium Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterFurnitureCandle", new ItemType(DisplayName: "Aquarium Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterChair", new ItemType(DisplayName: "Aquarium Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterChandelier", new ItemType(DisplayName: "Aquarium Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterClock", new ItemType(DisplayName: "Aquarium Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterDoor", new ItemType(DisplayName: "Aquarium Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterDresser", new ItemType(DisplayName: "Aquarium Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterLamp", new ItemType(DisplayName: "Aquarium Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterLantern", new ItemType(DisplayName: "Aquarium Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterPiano", new ItemType(DisplayName: "Aquarium Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterSink", new ItemType(DisplayName: "Aquarium Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterSofa", new ItemType(DisplayName: "Aquarium Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterTable", new ItemType(DisplayName: "Aquarium Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterToilet", new ItemType(DisplayName: "Aquarium Toilet", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterWorkbench", new ItemType(DisplayName: "Aquarium Work Bench", Category: ItemCategory.Block, MaxStack: 999));
    }
}
