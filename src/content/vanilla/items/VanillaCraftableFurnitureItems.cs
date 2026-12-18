using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable furniture sets (tables, chairs, beds, sofas, dressers, bathtubs, sinks, clocks,
/// banquet/picnic tables, heavy work bench) with exact Recipe.cs recipes and original icons.
/// Block placeholders until PlacedHouseItem 3D models/placement/sitting/storage are integrated.
/// </summary>
internal static class VanillaCraftableFurnitureItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("BorealWoodTable", new ItemType(DisplayName: "Boreal Wood Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneChair", new ItemType(DisplayName: "Bone Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodTable", new ItemType(DisplayName: "Living Wood Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodSofa", new ItemType(DisplayName: "Boreal Wood Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassChair", new ItemType(DisplayName: "Glass Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyChair", new ItemType(DisplayName: "Honey Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkChair", new ItemType(DisplayName: "Steampunk Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassTable", new ItemType(DisplayName: "Glass Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BanquetTable", new ItemType(DisplayName: "Banquet Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyTable", new ItemType(DisplayName: "Honey Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkTable", new ItemType(DisplayName: "Steampunk Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassBed", new ItemType(DisplayName: "Glass Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyBed", new ItemType(DisplayName: "Honey Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkBed", new ItemType(DisplayName: "Steampunk Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinChair", new ItemType(DisplayName: "Pumpkin Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinTable", new ItemType(DisplayName: "Pumpkin Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyChair", new ItemType(DisplayName: "Spooky Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyTable", new ItemType(DisplayName: "Spooky Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusBed", new ItemType(DisplayName: "Cactus Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshBed", new ItemType(DisplayName: "Flesh Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenBed", new ItemType(DisplayName: "Frozen Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdBed", new ItemType(DisplayName: "Lihzahrd Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkywareBed", new ItemType(DisplayName: "Skyware Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyBed", new ItemType(DisplayName: "Spooky Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassBathtub", new ItemType(DisplayName: "Glass Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodBathtub", new ItemType(DisplayName: "Living Wood Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneBathtub", new ItemType(DisplayName: "Bone Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodBed", new ItemType(DisplayName: "Living Wood Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneBed", new ItemType(DisplayName: "Bone Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HeavyWorkBench", new ItemType(DisplayName: "Heavy Assembler", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassClock", new ItemType(DisplayName: "Glass Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenTable", new ItemType(DisplayName: "Frozen Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenChair", new ItemType(DisplayName: "Frozen Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodBathtub", new ItemType(DisplayName: "Palm Wood Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodBed", new ItemType(DisplayName: "Palm Wood Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodChair", new ItemType(DisplayName: "Palm Wood Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodSofa", new ItemType(DisplayName: "Palm Wood Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodDresser", new ItemType(DisplayName: "Palm Wood Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodTable", new ItemType(DisplayName: "Palm Wood Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomBathtub", new ItemType(DisplayName: "Mushroom Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomBed", new ItemType(DisplayName: "Mushroom Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomDresser", new ItemType(DisplayName: "Mushroom Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomTable", new ItemType(DisplayName: "Mushroom Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodBathtub", new ItemType(DisplayName: "Boreal Wood Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodBed", new ItemType(DisplayName: "Boreal Wood Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodChair", new ItemType(DisplayName: "Boreal Wood Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodDresser", new ItemType(DisplayName: "Boreal Wood Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeBathtub", new ItemType(DisplayName: "Slime Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeBed", new ItemType(DisplayName: "Slime Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeChair", new ItemType(DisplayName: "Slime Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeDresser", new ItemType(DisplayName: "Slime Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeSofa", new ItemType(DisplayName: "Slime Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeTable", new ItemType(DisplayName: "Slime Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonwoodClock", new ItemType(DisplayName: "Ebonwood Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshSofa", new ItemType(DisplayName: "Flesh Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenSofa", new ItemType(DisplayName: "Frozen Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodSofa", new ItemType(DisplayName: "Living Wood Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinDresser", new ItemType(DisplayName: "Pumpkin Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkDresser", new ItemType(DisplayName: "Steampunk Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassDresser", new ItemType(DisplayName: "Glass Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshDresser", new ItemType(DisplayName: "Flesh Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinBathtub", new ItemType(DisplayName: "Pumpkin Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinBed", new ItemType(DisplayName: "Pumpkin Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusTable", new ItemType(DisplayName: "Cactus Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianBathtub", new ItemType(DisplayName: "Martian Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianBed", new ItemType(DisplayName: "Martian Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianHoverChair", new ItemType(DisplayName: "Martian Hover Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianDresser", new ItemType(DisplayName: "Martian Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianSofa", new ItemType(DisplayName: "Martian Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianTable", new ItemType(DisplayName: "Martian Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassSink", new ItemType(DisplayName: "Glass Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkSink", new ItemType(DisplayName: "Steampunk Sink", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteClock", new ItemType(DisplayName: "Granite Clock", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteDresser", new ItemType(DisplayName: "Meteorite Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleDresser", new ItemType(DisplayName: "Marble Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteDresser", new ItemType(DisplayName: "Granite Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteSofa", new ItemType(DisplayName: "Meteorite Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleSofa", new ItemType(DisplayName: "Marble Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteSofa", new ItemType(DisplayName: "Granite Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteTable", new ItemType(DisplayName: "Meteorite Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleTable", new ItemType(DisplayName: "Marble Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteTable", new ItemType(DisplayName: "Granite Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteBathtub", new ItemType(DisplayName: "Meteorite Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleBathtub", new ItemType(DisplayName: "Marble Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteBathtub", new ItemType(DisplayName: "Granite Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteBed", new ItemType(DisplayName: "Meteorite Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleBed", new ItemType(DisplayName: "Marble Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteBed", new ItemType(DisplayName: "Granite Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteChair", new ItemType(DisplayName: "Meteorite Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleChair", new ItemType(DisplayName: "Marble Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteChair", new ItemType(DisplayName: "Granite Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalBed", new ItemType(DisplayName: "Crystal Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenDresser", new ItemType(DisplayName: "Frozen Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodDresser", new ItemType(DisplayName: "Living Wood Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderBathtub", new ItemType(DisplayName: "Spider Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderBed", new ItemType(DisplayName: "Spider Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderDresser", new ItemType(DisplayName: "Spider Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderChair", new ItemType(DisplayName: "Spider Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderSofa", new ItemType(DisplayName: "Spider Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderTable", new ItemType(DisplayName: "Spider Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PicnicTable", new ItemType(DisplayName: "Picnic Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodBathtub", new ItemType(DisplayName: "Ash Wood Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodBed", new ItemType(DisplayName: "Ash Wood Bed", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodDresser", new ItemType(DisplayName: "Ash Wood Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodChair", new ItemType(DisplayName: "Ash Wood Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodSofa", new ItemType(DisplayName: "Ash Wood Sofa", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodTable", new ItemType(DisplayName: "Ash Wood Table", Category: ItemCategory.Block, MaxStack: 999));
    }
}
