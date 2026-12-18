using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining furniture set recipes (Solar, Vortex, Nebula, Stardust, Sandstone, Bamboo) parsed from
/// vanilla Recipe.cs helper methods, plus Book (149) the required Bookcase material. Block placeholders
/// with original Items.json names and Item_*.png icons until Player.cs/World placement supports them.
/// </summary>
internal static class VanillaRemainingFurnitureSetItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Book", new ItemType(DisplayName: "Book", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarBathtub", new ItemType(DisplayName: "Solar Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarBed", new ItemType(DisplayName: "Solar Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarBookcase", new ItemType(DisplayName: "Solar Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarDresser", new ItemType(DisplayName: "Solar Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarCandelabra", new ItemType(DisplayName: "Solar Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarCandle", new ItemType(DisplayName: "Solar Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarChair", new ItemType(DisplayName: "Solar Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarChandelier", new ItemType(DisplayName: "Solar Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarChest", new ItemType(DisplayName: "Solar Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarClock", new ItemType(DisplayName: "Solar Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarDoor", new ItemType(DisplayName: "Solar Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarLamp", new ItemType(DisplayName: "Solar Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarLantern", new ItemType(DisplayName: "Solar Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarPiano", new ItemType(DisplayName: "Solar Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarSink", new ItemType(DisplayName: "Solar Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarSofa", new ItemType(DisplayName: "Solar Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarTable", new ItemType(DisplayName: "Solar Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexBathtub", new ItemType(DisplayName: "Vortex Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexBed", new ItemType(DisplayName: "Vortex Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexBookcase", new ItemType(DisplayName: "Vortex Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexDresser", new ItemType(DisplayName: "Vortex Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexCandelabra", new ItemType(DisplayName: "Vortex Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexCandle", new ItemType(DisplayName: "Vortex Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexChair", new ItemType(DisplayName: "Vortex Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexChandelier", new ItemType(DisplayName: "Vortex Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexChest", new ItemType(DisplayName: "Vortex Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexClock", new ItemType(DisplayName: "Vortex Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexDoor", new ItemType(DisplayName: "Vortex Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexLamp", new ItemType(DisplayName: "Vortex Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexLantern", new ItemType(DisplayName: "Vortex Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexPiano", new ItemType(DisplayName: "Vortex Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexSink", new ItemType(DisplayName: "Vortex Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexSofa", new ItemType(DisplayName: "Vortex Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexTable", new ItemType(DisplayName: "Vortex Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaBathtub", new ItemType(DisplayName: "Nebula Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaBed", new ItemType(DisplayName: "Nebula Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaBookcase", new ItemType(DisplayName: "Nebula Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaDresser", new ItemType(DisplayName: "Nebula Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaCandelabra", new ItemType(DisplayName: "Nebula Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaCandle", new ItemType(DisplayName: "Nebula Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaChair", new ItemType(DisplayName: "Nebula Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaChandelier", new ItemType(DisplayName: "Nebula Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaChest", new ItemType(DisplayName: "Nebula Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaClock", new ItemType(DisplayName: "Nebula Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaDoor", new ItemType(DisplayName: "Nebula Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaLamp", new ItemType(DisplayName: "Nebula Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaLantern", new ItemType(DisplayName: "Nebula Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaPiano", new ItemType(DisplayName: "Nebula Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaSink", new ItemType(DisplayName: "Nebula Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaSofa", new ItemType(DisplayName: "Nebula Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaTable", new ItemType(DisplayName: "Nebula Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustBathtub", new ItemType(DisplayName: "Stardust Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustBed", new ItemType(DisplayName: "Stardust Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustBookcase", new ItemType(DisplayName: "Stardust Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustDresser", new ItemType(DisplayName: "Stardust Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustCandelabra", new ItemType(DisplayName: "Stardust Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustCandle", new ItemType(DisplayName: "Stardust Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustChair", new ItemType(DisplayName: "Stardust Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustChandelier", new ItemType(DisplayName: "Stardust Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustChest", new ItemType(DisplayName: "Stardust Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustClock", new ItemType(DisplayName: "Stardust Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustDoor", new ItemType(DisplayName: "Stardust Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustLamp", new ItemType(DisplayName: "Stardust Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustLantern", new ItemType(DisplayName: "Stardust Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustPiano", new ItemType(DisplayName: "Stardust Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustSink", new ItemType(DisplayName: "Stardust Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustSofa", new ItemType(DisplayName: "Stardust Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustTable", new ItemType(DisplayName: "Stardust Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarBrickWall", new ItemType(DisplayName: "Solar Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VortexBrickWall", new ItemType(DisplayName: "Vortex Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaBrickWall", new ItemType(DisplayName: "Nebula Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustBrickWall", new ItemType(DisplayName: "Stardust Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DesertChest", new ItemType(DisplayName: "Sandstone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneBathtub", new ItemType(DisplayName: "Sandstone Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneBed", new ItemType(DisplayName: "Sandstone Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneBookcase", new ItemType(DisplayName: "Sandstone Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneDresser", new ItemType(DisplayName: "Sandstone Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneCandelabra", new ItemType(DisplayName: "Sandstone Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneCandle", new ItemType(DisplayName: "Sandstone Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneChair", new ItemType(DisplayName: "Sandstone Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneChandelier", new ItemType(DisplayName: "Sandstone Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneClock", new ItemType(DisplayName: "Sandstone Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneDoor", new ItemType(DisplayName: "Sandstone Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneLamp", new ItemType(DisplayName: "Sandstone Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneLantern", new ItemType(DisplayName: "Sandstone Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstonePiano", new ItemType(DisplayName: "Sandstone Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneSink", new ItemType(DisplayName: "Sandstone Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneSofa", new ItemType(DisplayName: "Sandstone Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneTable", new ItemType(DisplayName: "Sandstone Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooBathtub", new ItemType(DisplayName: "Bamboo Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooBed", new ItemType(DisplayName: "Bamboo Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooBookcase", new ItemType(DisplayName: "Bamboo Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooDresser", new ItemType(DisplayName: "Bamboo Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooCandelabra", new ItemType(DisplayName: "Bamboo Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooCandle", new ItemType(DisplayName: "Bamboo Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooChair", new ItemType(DisplayName: "Bamboo Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooChandelier", new ItemType(DisplayName: "Bamboo Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooChest", new ItemType(DisplayName: "Bamboo Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooClock", new ItemType(DisplayName: "Bamboo Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooDoor", new ItemType(DisplayName: "Bamboo Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooLamp", new ItemType(DisplayName: "Bamboo Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooLantern", new ItemType(DisplayName: "Bamboo Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooPiano", new ItemType(DisplayName: "Bamboo Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooSink", new ItemType(DisplayName: "Bamboo Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooSofa", new ItemType(DisplayName: "Bamboo Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooTable", new ItemType(DisplayName: "Bamboo Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneColumn", new ItemType(DisplayName: "Sandstone Column", Category: ItemCategory.Block, MaxStack: 999));
    }
}
