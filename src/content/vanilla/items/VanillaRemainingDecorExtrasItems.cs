using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining vanilla decoration/furniture placeable items (fountains, dungeon/obsidian furniture,
/// lanterns/lamps/candles, wallpapers, unsafe/cursed walls, monoliths, team platforms, signs, chests).
/// Block placeholders with original Items.json names and Item_*.png icons until Player.cs integration.
/// </summary>
internal static class VanillaRemainingDecorExtrasItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("ChainLantern", new ItemType(DisplayName: "Chain Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomStatue", new ItemType(DisplayName: "Mushroom Statue", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrassWall", new ItemType(DisplayName: "Grass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JungleWall", new ItemType(DisplayName: "Jungle Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FlowerWall", new ItemType(DisplayName: "Flower Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PureWaterFountain", new ItemType(DisplayName: "Pure Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DesertWaterFountain", new ItemType(DisplayName: "Desert Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JungleWaterFountain", new ItemType(DisplayName: "Jungle Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IcyWaterFountain", new ItemType(DisplayName: "Icy Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptWaterFountain", new ItemType(DisplayName: "Corrupt Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonWaterFountain", new ItemType(DisplayName: "Crimson Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedWaterFountain", new ItemType(DisplayName: "Hallowed Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BloodWaterFountain", new ItemType(DisplayName: "Blood Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DungeonDoor", new ItemType(DisplayName: "Dungeon Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BrassLantern", new ItemType(DisplayName: "Brass Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CagedLantern", new ItemType(DisplayName: "Caged Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CarriageLantern", new ItemType(DisplayName: "Carriage Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AlchemyLantern", new ItemType(DisplayName: "Alchemy Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiablostLamp", new ItemType(DisplayName: "Diabolist Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonCandle", new ItemType(DisplayName: "Blue Dungeon Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonCandle", new ItemType(DisplayName: "Green Dungeon Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkDungeonCandle", new ItemType(DisplayName: "Pink Dungeon Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonDoor", new ItemType(DisplayName: "Blue Dungeon Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonDoor", new ItemType(DisplayName: "Green Dungeon Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkDungeonDoor", new ItemType(DisplayName: "Pink Dungeon Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonBookcase", new ItemType(DisplayName: "Green Dungeon Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianDoor", new ItemType(DisplayName: "Obsidian Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianBookcase", new ItemType(DisplayName: "Obsidian Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ChristmasTreeWallpaper", new ItemType(DisplayName: "Christmas Tree Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OrnamentWallpaper", new ItemType(DisplayName: "Ornament Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CandyCaneWallpaper", new ItemType(DisplayName: "Candy Cane Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FestiveWallpaper", new ItemType(DisplayName: "Festive Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarsWallpaper", new ItemType(DisplayName: "Stars Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SquigglesWallpaper", new ItemType(DisplayName: "Squiggles Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowflakeWallpaper", new ItemType(DisplayName: "Snowflake Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("KrampusHornWallpaper", new ItemType(DisplayName: "Krampus Horn Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BluegreenWallpaper", new ItemType(DisplayName: "Bluegreen Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrinchFingerWallpaper", new ItemType(DisplayName: "Grinch Finger Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FancyGreyWallpaper", new ItemType(DisplayName: "Fancy Gray Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IceFloeWallpaper", new ItemType(DisplayName: "Ice Floe Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MusicWallpaper", new ItemType(DisplayName: "Music Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PurpleRainWallpaper", new ItemType(DisplayName: "Purple Rain Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowWallpaper", new ItemType(DisplayName: "Rainbow Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SparkleStoneWallpaper", new ItemType(DisplayName: "Sparkle Stone Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarlitHeavenWallpaper", new ItemType(DisplayName: "Starlit Heaven Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BubbleWallpaper", new ItemType(DisplayName: "Bubble Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperPipeWallpaper", new ItemType(DisplayName: "Copper Pipe Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DuckyWallpaper", new ItemType(DisplayName: "Ducky Wallpaper", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ArcaneRuneWall", new ItemType(DisplayName: "Arcane Rune Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShipInABottle", new ItemType(DisplayName: "Ship in a Bottle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianLantern", new ItemType(DisplayName: "Obsidian Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianLamp", new ItemType(DisplayName: "Obsidian Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonLamp", new ItemType(DisplayName: "Green Dungeon Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkDungeonLamp", new ItemType(DisplayName: "Pink Dungeon Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianCandle", new ItemType(DisplayName: "Obsidian Candle", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonChandelier", new ItemType(DisplayName: "Blue Dungeon Chandelier", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonBathtub", new ItemType(DisplayName: "Blue Dungeon Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonBathtub", new ItemType(DisplayName: "Green Dungeon Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkDungeonBathtub", new ItemType(DisplayName: "Pink Dungeon Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianBathtub", new ItemType(DisplayName: "Obsidian Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonCandelabra", new ItemType(DisplayName: "Blue Dungeon Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianCandelabra", new ItemType(DisplayName: "Obsidian Candelabra", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FireworkFountain", new ItemType(DisplayName: "Firework Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MagicLantern", new ItemType(DisplayName: "Magic Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaLamp", new ItemType(DisplayName: "Lava Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockRedPlatform", new ItemType(DisplayName: "Red Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockGreenPlatform", new ItemType(DisplayName: "Green Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockBluePlatform", new ItemType(DisplayName: "Blue Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockYellowPlatform", new ItemType(DisplayName: "Yellow Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockPinkPlatform", new ItemType(DisplayName: "Pink Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TeamBlockWhitePlatform", new ItemType(DisplayName: "White Team Platform", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PartyMonolith", new ItemType(DisplayName: "Party Center", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DeadMansChest", new ItemType(DisplayName: "Dead Man's Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ArrowSign", new ItemType(DisplayName: "Arrow Sign", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PaintedArrowSign", new ItemType(DisplayName: "Painted Arrow Sign", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OasisFountain", new ItemType(DisplayName: "Oasis Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptGrassEcho", new ItemType(DisplayName: "Corrupt Grass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedGrassEcho", new ItemType(DisplayName: "Hallowed Grass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonGrassEcho", new ItemType(DisplayName: "Crimson Grass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlasmaLamp", new ItemType(DisplayName: "Plasma Lamp", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ReleaseLantern", new ItemType(DisplayName: "Release Lantern", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CavernFountain", new ItemType(DisplayName: "Cavern Water Fountain", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerMonolith", new ItemType(DisplayName: "Aether Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderWallUnsafe", new ItemType(DisplayName: "Infested Spider Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueBrickWallUnsafe", new ItemType(DisplayName: "Cursed Blue Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueSlabWallUnsafe", new ItemType(DisplayName: "Cursed Blue Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueTiledWallUnsafe", new ItemType(DisplayName: "Cursed Blue Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkBrickWallUnsafe", new ItemType(DisplayName: "Cursed Pink Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkSlabWallUnsafe", new ItemType(DisplayName: "Cursed Pink Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkTiledWallUnsafe", new ItemType(DisplayName: "Cursed Pink Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenBrickWallUnsafe", new ItemType(DisplayName: "Cursed Green Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenSlabWallUnsafe", new ItemType(DisplayName: "Cursed Green Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenTiledWallUnsafe", new ItemType(DisplayName: "Cursed Green Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneWallUnsafe", new ItemType(DisplayName: "Treacherous Sandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HardenedSandWallUnsafe", new ItemType(DisplayName: "Treacherous Hardened Sand Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdWallUnsafe", new ItemType(DisplayName: "Forbidden Lihzahrd Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodWallUnsafe", new ItemType(DisplayName: "Overgrown Living Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DirtWallUnsafe", new ItemType(DisplayName: "Natural Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CRTMonolith", new ItemType(DisplayName: "CRT Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RetroMonolith", new ItemType(DisplayName: "Retro Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NoirMonolith", new ItemType(DisplayName: "Film Projector", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RemoteControlCar", new ItemType(DisplayName: "Wall Racer Car", Category: ItemCategory.Block, MaxStack: 999));
    }
}
