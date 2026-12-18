using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable background walls across brick, wood, stucco, dungeon, lunar, event and special-biome families
/// with exact Recipe.cs recipes and original icons. Block placeholders until WallSystem/Player.cs WIP supports general wall placement.
/// </summary>
internal static class VanillaCraftableWallItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("DirtWall", new ItemType(DisplayName: "Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrayBrickWall", new ItemType(DisplayName: "Gray Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedBrickWall", new ItemType(DisplayName: "Red Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueBrickWall", new ItemType(DisplayName: "Blue Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenBrickWall", new ItemType(DisplayName: "Green Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkBrickWall", new ItemType(DisplayName: "Pink Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldBrickWall", new ItemType(DisplayName: "Gold Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SilverBrickWall", new ItemType(DisplayName: "Silver Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperBrickWall", new ItemType(DisplayName: "Copper Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianBrickWall", new ItemType(DisplayName: "Obsidian Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassWall", new ItemType(DisplayName: "Glass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlstoneBrickWall", new ItemType(DisplayName: "Pearlstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IridescentBrickWall", new ItemType(DisplayName: "Iridescent Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MudstoneBrickWall", new ItemType(DisplayName: "Mudstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CobaltBrickWall", new ItemType(DisplayName: "Cobalt Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MythrilBrickWall", new ItemType(DisplayName: "Mythril Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlankedWall", new ItemType(DisplayName: "Planked Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CandyCaneWall", new ItemType(DisplayName: "Candy Cane Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenCandyCaneWall", new ItemType(DisplayName: "Green Candy Cane Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowBrickWall", new ItemType(DisplayName: "Snow Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AdamantiteBeamWall", new ItemType(DisplayName: "Adamantite Beam Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DemoniteBrickWall", new ItemType(DisplayName: "Demonite Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneBrickWall", new ItemType(DisplayName: "Sandstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonstoneBrickWall", new ItemType(DisplayName: "Ebonstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedStuccoWall", new ItemType(DisplayName: "Red Stucco Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowStuccoWall", new ItemType(DisplayName: "Yellow Stucco Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenStuccoWall", new ItemType(DisplayName: "Green Stucco Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrayStuccoWall", new ItemType(DisplayName: "Gray Stucco Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonwoodWall", new ItemType(DisplayName: "Ebonwood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyWall", new ItemType(DisplayName: "Rich Mahogany Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodWall", new ItemType(DisplayName: "Pearlwood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowBrickWall", new ItemType(DisplayName: "Rainbow Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinBrickWall", new ItemType(DisplayName: "Tin Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TungstenBrickWall", new ItemType(DisplayName: "Tungsten Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PlatinumBrickWall", new ItemType(DisplayName: "Platinum Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusWall", new ItemType(DisplayName: "Cactus Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CloudWall", new ItemType(DisplayName: "Cloud Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomWall", new ItemType(DisplayName: "Mushroom Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneBlockWall", new ItemType(DisplayName: "Bone Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeBlockWall", new ItemType(DisplayName: "Slime Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshBlockWall", new ItemType(DisplayName: "Flesh Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiscWall", new ItemType(DisplayName: "Disc Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IceBrickWall", new ItemType(DisplayName: "Ice Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodWall", new ItemType(DisplayName: "Shadewood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdBrickWall", new ItemType(DisplayName: "Lihzahrd Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HiveWall", new ItemType(DisplayName: "Hive Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueSlabWall", new ItemType(DisplayName: "Blue Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueTiledWall", new ItemType(DisplayName: "Blue Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkSlabWall", new ItemType(DisplayName: "Pink Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkTiledWall", new ItemType(DisplayName: "Pink Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenSlabWall", new ItemType(DisplayName: "Green Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenTiledWall", new ItemType(DisplayName: "Green Tiled Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalladiumColumnWall", new ItemType(DisplayName: "Palladium Column Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BubblegumBlockWall", new ItemType(DisplayName: "Bubblegum Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TitanstoneBlockWall", new ItemType(DisplayName: "Titanstone Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodWall", new ItemType(DisplayName: "Living Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinWall", new ItemType(DisplayName: "Pumpkin Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyWoodWall", new ItemType(DisplayName: "Spooky Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterfallWall", new ItemType(DisplayName: "Waterfall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavafallWall", new ItemType(DisplayName: "Lavafall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CopperPlatingWall", new ItemType(DisplayName: "Copper Plating Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StoneSlabWall", new ItemType(DisplayName: "Stone Slab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodWall", new ItemType(DisplayName: "Boreal Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodWall", new ItemType(DisplayName: "Palm Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinPlatingWall", new ItemType(DisplayName: "Tin Plating Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConfettiWall", new ItemType(DisplayName: "Confetti Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyfallWall", new ItemType(DisplayName: "Honeyfall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianConduitWall", new ItemType(DisplayName: "Martian Conduit Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HellstoneBrickWall", new ItemType(DisplayName: "Hellstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleWall", new ItemType(DisplayName: "Marble Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleBlockWall", new ItemType(DisplayName: "Smooth Marble Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteWall", new ItemType(DisplayName: "Granite Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteBlockWall", new ItemType(DisplayName: "Smooth Granite Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteBrickWall", new ItemType(DisplayName: "Meteorite Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalBlockWall", new ItemType(DisplayName: "Crystal Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandstoneWall", new ItemType(DisplayName: "Sandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HardenedSandWall", new ItemType(DisplayName: "Hardened Sand Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptHardenedSandWall", new ItemType(DisplayName: "Hardened Ebonsand Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonHardenedSandWall", new ItemType(DisplayName: "Hardened Crimsand Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowHardenedSandWall", new ItemType(DisplayName: "Hardened Pearlsand Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptSandstoneWall", new ItemType(DisplayName: "Ebonsandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonSandstoneWall", new ItemType(DisplayName: "Crimsandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowSandstoneWall", new ItemType(DisplayName: "Pearlsandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarBrickWall", new ItemType(DisplayName: "Luminite Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingLeafWall", new ItemType(DisplayName: "Living Leaf Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CogWall", new ItemType(DisplayName: "Cog Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SandFallWall", new ItemType(DisplayName: "Sandfall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowFallWall", new ItemType(DisplayName: "Snowfall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IronBrickWall", new ItemType(DisplayName: "Iron Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LeadBrickWall", new ItemType(DisplayName: "Lead Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LesionBlockWall", new ItemType(DisplayName: "Lesion Block Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderWall", new ItemType(DisplayName: "Spider Nest Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodWall", new ItemType(DisplayName: "Ash Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerWall", new ItemType(DisplayName: "Aetherium Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineTreeBlockWall", new ItemType(DisplayName: "Pine Tree Wall", Category: ItemCategory.Block, MaxStack: 999));
    }
}
