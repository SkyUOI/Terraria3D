using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining furniture set recipes (Aetherium, Fallen Star, Feywood, Hallowed, Gothic, Demonite) parsed from
/// vanilla Recipe.cs helper methods and standard furniture set calls. Block placeholders with original
/// Items.json names and Item_*.png icons until Player.cs/World placement supports them.
/// </summary>
internal static class VanillaRemainingFurnitureSet2Items
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("GothicChair", new ItemType(DisplayName: "Gothic Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicTable", new ItemType(DisplayName: "Gothic Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumBathtub", new ItemType(DisplayName: "Aetherium Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumBed", new ItemType(DisplayName: "Aetherium Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumBookcase", new ItemType(DisplayName: "Aetherium Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumDresser", new ItemType(DisplayName: "Aetherium Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumCandelabra", new ItemType(DisplayName: "Aetherium Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumCandle", new ItemType(DisplayName: "Aetherium Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumChair", new ItemType(DisplayName: "Aetherium Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumChandelier", new ItemType(DisplayName: "Aetherium Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumChest", new ItemType(DisplayName: "Aetherium Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumClock", new ItemType(DisplayName: "Aetherium Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumDoor", new ItemType(DisplayName: "Aetherium Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumLamp", new ItemType(DisplayName: "Aetherium Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumLantern", new ItemType(DisplayName: "Aetherium Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumPiano", new ItemType(DisplayName: "Aetherium Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumSink", new ItemType(DisplayName: "Aetherium Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumSofa", new ItemType(DisplayName: "Aetherium Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AetheriumTable", new ItemType(DisplayName: "Aetherium Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarBathtub", new ItemType(DisplayName: "Fallen Star Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarBed", new ItemType(DisplayName: "Fallen Star Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarBookcase", new ItemType(DisplayName: "Fallen Star Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarDresser", new ItemType(DisplayName: "Fallen Star Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarCandelabra", new ItemType(DisplayName: "Fallen Star Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarCandle", new ItemType(DisplayName: "Fallen Star Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarChair", new ItemType(DisplayName: "Fallen Star Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarChandelier", new ItemType(DisplayName: "Fallen Star Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarChest", new ItemType(DisplayName: "Fallen Star Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarClock", new ItemType(DisplayName: "Fallen Star Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarDoor", new ItemType(DisplayName: "Fallen Star Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarLamp", new ItemType(DisplayName: "Fallen Star Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarLantern", new ItemType(DisplayName: "Fallen Star Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarPiano", new ItemType(DisplayName: "Fallen Star Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarSink", new ItemType(DisplayName: "Fallen Star Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarSofa", new ItemType(DisplayName: "Fallen Star Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarTable", new ItemType(DisplayName: "Fallen Star Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodBathtub", new ItemType(DisplayName: "Feywood Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodBed", new ItemType(DisplayName: "Feywood Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodBookcase", new ItemType(DisplayName: "Feywood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodDresser", new ItemType(DisplayName: "Feywood Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodCandelabra", new ItemType(DisplayName: "Feywood Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodCandle", new ItemType(DisplayName: "Feywood Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodChair", new ItemType(DisplayName: "Feywood Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodChandelier", new ItemType(DisplayName: "Feywood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodChest", new ItemType(DisplayName: "Feywood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodClock", new ItemType(DisplayName: "Feywood Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodDoor", new ItemType(DisplayName: "Feywood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodLamp", new ItemType(DisplayName: "Feywood Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodLantern", new ItemType(DisplayName: "Feywood Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodPiano", new ItemType(DisplayName: "Feywood Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodSink", new ItemType(DisplayName: "Feywood Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodSofa", new ItemType(DisplayName: "Feywood Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodTable", new ItemType(DisplayName: "Feywood Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedBathtub", new ItemType(DisplayName: "Hallowed Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedBed", new ItemType(DisplayName: "Hallowed Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedBookcase", new ItemType(DisplayName: "Hallowed Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedDresser", new ItemType(DisplayName: "Hallowed Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedCandelabra", new ItemType(DisplayName: "Hallowed Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedCandle", new ItemType(DisplayName: "Hallowed Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedChair", new ItemType(DisplayName: "Hallowed Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedChandelier", new ItemType(DisplayName: "Hallowed Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedFurnitureChest", new ItemType(DisplayName: "Fancy Hallowed Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedClock", new ItemType(DisplayName: "Hallowed Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedDoor", new ItemType(DisplayName: "Hallowed Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedLamp", new ItemType(DisplayName: "Hallowed Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedLantern", new ItemType(DisplayName: "Hallowed Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedPiano", new ItemType(DisplayName: "Hallowed Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedSink", new ItemType(DisplayName: "Hallowed Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedSofa", new ItemType(DisplayName: "Hallowed Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedTable", new ItemType(DisplayName: "Hallowed Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicBathtub", new ItemType(DisplayName: "Gothic Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicBed", new ItemType(DisplayName: "Gothic Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicDresser", new ItemType(DisplayName: "Gothic Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicCandelabra", new ItemType(DisplayName: "Gothic Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicCandle", new ItemType(DisplayName: "Gothic Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicChandelier", new ItemType(DisplayName: "Gothic Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicChest", new ItemType(DisplayName: "Gothic Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicClock", new ItemType(DisplayName: "Gothic Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicDoor", new ItemType(DisplayName: "Gothic Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicLamp", new ItemType(DisplayName: "Gothic Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicLantern", new ItemType(DisplayName: "Gothic Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicPiano", new ItemType(DisplayName: "Gothic Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicSink", new ItemType(DisplayName: "Gothic Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicSofa", new ItemType(DisplayName: "Gothic Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteBathtub", new ItemType(DisplayName: "Demonite Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteBed", new ItemType(DisplayName: "Demonite Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteBookcase", new ItemType(DisplayName: "Demonite Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteCandelabra", new ItemType(DisplayName: "Demonite Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteCandle", new ItemType(DisplayName: "Demonite Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteChair", new ItemType(DisplayName: "Demonite Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteChandelier", new ItemType(DisplayName: "Demonite Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteChest", new ItemType(DisplayName: "Demonite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteClock", new ItemType(DisplayName: "Demonite Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteDoor", new ItemType(DisplayName: "Demonite Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteDresser", new ItemType(DisplayName: "Demonite Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteLamp", new ItemType(DisplayName: "Demonite Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteLantern", new ItemType(DisplayName: "Demonite Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemonitePiano", new ItemType(DisplayName: "Demonite Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteSink", new ItemType(DisplayName: "Demonite Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteSofa", new ItemType(DisplayName: "Demonite Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteTable", new ItemType(DisplayName: "Demonite Table", Category: ItemCategory.Block, MaxStack: 999));
    }
}
