using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable lighting fixtures (chandeliers, candles, lanterns, lamps) with exact Recipe.cs recipes
/// and original icons. Block placeholders until Player.cs/PlacedHouseItem/WiringSystem lighting placement is available.
/// </summary>
internal static class VanillaCraftableLightingItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Candle", new ItemType(DisplayName: "Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperChandelier", new ItemType(DisplayName: "Copper Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SilverChandelier", new ItemType(DisplayName: "Silver Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldChandelier", new ItemType(DisplayName: "Gold Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterCandle", new ItemType(DisplayName: "Water Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TikiTorch", new ItemType(DisplayName: "Tiki Torch", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ChineseLantern", new ItemType(DisplayName: "Chinese Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkullLantern", new ItemType(DisplayName: "Skull Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinChandelier", new ItemType(DisplayName: "Tin Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TungstenChandelier", new ItemType(DisplayName: "Tungsten Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlatinumChandelier", new ItemType(DisplayName: "Platinum Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlatinumCandle", new ItemType(DisplayName: "Platinum Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HangingJackOLantern", new ItemType(DisplayName: "Hanging Jack 'O Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JackOLantern", new ItemType(DisplayName: "Jack 'O Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HeartLantern", new ItemType(DisplayName: "Heart Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyLantern", new ItemType(DisplayName: "Honey Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonwoodChandelier", new ItemType(DisplayName: "Ebonwood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshChandelier", new ItemType(DisplayName: "Flesh Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyChandelier", new ItemType(DisplayName: "Honey Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodChandelier", new ItemType(DisplayName: "Pearlwood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdChandelier", new ItemType(DisplayName: "Lihzahrd Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyChandelier", new ItemType(DisplayName: "Spooky Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassChandelier", new ItemType(DisplayName: "Glass Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshLamp", new ItemType(DisplayName: "Flesh Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyLamp", new ItemType(DisplayName: "Spooky Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodLamp", new ItemType(DisplayName: "Living Wood Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodCandle", new ItemType(DisplayName: "Palm Wood Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodChandelier", new ItemType(DisplayName: "Palm Wood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodLantern", new ItemType(DisplayName: "Palm Wood Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodLamp", new ItemType(DisplayName: "Palm Wood Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomCandle", new ItemType(DisplayName: "Mushroom Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomChandelier", new ItemType(DisplayName: "Mushroom Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomLantern", new ItemType(DisplayName: "Mushroom Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomLamp", new ItemType(DisplayName: "Mushroom Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodCandle", new ItemType(DisplayName: "Boreal Wood Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodChandelier", new ItemType(DisplayName: "Boreal Wood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodLamp", new ItemType(DisplayName: "Boreal Wood Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodLantern", new ItemType(DisplayName: "Boreal Wood Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeCandle", new ItemType(DisplayName: "Slime Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeChandelier", new ItemType(DisplayName: "Slime Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeLamp", new ItemType(DisplayName: "Slime Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeLantern", new ItemType(DisplayName: "Slime Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinLantern", new ItemType(DisplayName: "Pumpkin Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkChandelier", new ItemType(DisplayName: "Steampunk Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinCandelabra", new ItemType(DisplayName: "Pumpkin Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianChandelier", new ItemType(DisplayName: "Martian Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianHoverCandle", new ItemType(DisplayName: "Martian Hover Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianLantern", new ItemType(DisplayName: "Martian Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianTableLamp", new ItemType(DisplayName: "Martian Table Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PeaceCandle", new ItemType(DisplayName: "Peace Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteLamp", new ItemType(DisplayName: "Meteorite Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleLamp", new ItemType(DisplayName: "Marble Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteLamp", new ItemType(DisplayName: "Granite Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteLantern", new ItemType(DisplayName: "Meteorite Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleLantern", new ItemType(DisplayName: "Marble Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteLantern", new ItemType(DisplayName: "Granite Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteCandle", new ItemType(DisplayName: "Meteorite Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleCandle", new ItemType(DisplayName: "Marble Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteCandle", new ItemType(DisplayName: "Granite Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteChandelier", new ItemType(DisplayName: "Meteorite Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleChandelier", new ItemType(DisplayName: "Marble Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteChandelier", new ItemType(DisplayName: "Granite Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalCandle", new ItemType(DisplayName: "Crystal Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalLantern", new ItemType(DisplayName: "Crystal Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalLamp", new ItemType(DisplayName: "Crystal Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalChandelier", new ItemType(DisplayName: "Crystal Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderCandle", new ItemType(DisplayName: "Spider Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderChandelier", new ItemType(DisplayName: "Spider Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderLamp", new ItemType(DisplayName: "Spider Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderLantern", new ItemType(DisplayName: "Spider Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodCandle", new ItemType(DisplayName: "Ash Wood Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodChandelier", new ItemType(DisplayName: "Ash Wood Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodLamp", new ItemType(DisplayName: "Ash Wood Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodLantern", new ItemType(DisplayName: "Ash Wood Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadowCandle", new ItemType(DisplayName: "Shadow Candle", Category: ItemCategory.Block, MaxStack: 999));
    }
}
