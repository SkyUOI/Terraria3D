using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining fake chests, crystal/spider/ashwood furniture, butterfly/dragonfly jars and gemspark walls
/// plus supporting real chests/critters with original Items.json names and icons (fake chest icons
/// copied from their TextureCopyLoad target chest sprite). Placeholders until Player.cs integration.
/// </summary>
internal static class VanillaRemainingFakeChestDecorItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("GoldChest", new ItemType(DisplayName: "Gold Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadowChest", new ItemType(DisplayName: "Shadow Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IvyChest", new ItemType(DisplayName: "Ivy Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WebCoveredChest", new ItemType(DisplayName: "Web Covered Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JungleChest", new ItemType(DisplayName: "Jungle Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CorruptionChest", new ItemType(DisplayName: "Corruption Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimsonChest", new ItemType(DisplayName: "Crimson Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedChest", new ItemType(DisplayName: "Hallowed Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenChest", new ItemType(DisplayName: "Ice Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MonarchButterfly", new ItemType(DisplayName: "Monarch Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("PurpleEmperorButterfly", new ItemType(DisplayName: "Purple Emperor Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("RedAdmiralButterfly", new ItemType(DisplayName: "Red Admiral Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("UlyssesButterfly", new ItemType(DisplayName: "Ulysses Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("SulphurButterfly", new ItemType(DisplayName: "Sulphur Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("TreeNymphButterfly", new ItemType(DisplayName: "Tree Nymph Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ZebraSwallowtailButterfly", new ItemType(DisplayName: "Zebra Swallowtail Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("JuliaButterfly", new ItemType(DisplayName: "Julia Butterfly", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MonarchButterflyJar", new ItemType(DisplayName: "Monarch Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PurpleEmperorButterflyJar", new ItemType(DisplayName: "Purple Emperor Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedAdmiralButterflyJar", new ItemType(DisplayName: "Red Admiral Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("UlyssesButterflyJar", new ItemType(DisplayName: "Ulysses Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SulphurButterflyJar", new ItemType(DisplayName: "Sulphur Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TreeNymphButterflyJar", new ItemType(DisplayName: "Tree Nymph Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ZebraSwallowtailButterflyJar", new ItemType(DisplayName: "Zebra Swallowtail Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JuliaButterflyJar", new ItemType(DisplayName: "Julia Butterfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmberGemsparkWall", new ItemType(DisplayName: "Amber Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmberGemsparkWallOff", new ItemType(DisplayName: "Offline Amber Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmethystGemsparkWall", new ItemType(DisplayName: "Amethyst Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AmethystGemsparkWallOff", new ItemType(DisplayName: "Offline Amethyst Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiamondGemsparkWall", new ItemType(DisplayName: "Diamond Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DiamondGemsparkWallOff", new ItemType(DisplayName: "Offline Diamond Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmeraldGemsparkWall", new ItemType(DisplayName: "Emerald Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmeraldGemsparkWallOff", new ItemType(DisplayName: "Offline Emerald Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RubyGemsparkWall", new ItemType(DisplayName: "Ruby Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RubyGemsparkWallOff", new ItemType(DisplayName: "Offline Ruby Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SapphireGemsparkWall", new ItemType(DisplayName: "Sapphire Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SapphireGemsparkWallOff", new ItemType(DisplayName: "Offline Sapphire Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TopazGemsparkWall", new ItemType(DisplayName: "Topaz Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TopazGemsparkWallOff", new ItemType(DisplayName: "Offline Topaz Gemspark Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_Chest", new ItemType(DisplayName: "Trapped Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GoldChest", new ItemType(DisplayName: "Trapped Gold Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_ShadowChest", new ItemType(DisplayName: "Trapped Shadow Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_EbonwoodChest", new ItemType(DisplayName: "Trapped Ebonwood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_RichMahoganyChest", new ItemType(DisplayName: "Trapped Rich Mahogany Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_PearlwoodChest", new ItemType(DisplayName: "Trapped Pearlwood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_IvyChest", new ItemType(DisplayName: "Trapped Ivy Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_IceChest", new ItemType(DisplayName: "Trapped Frozen Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_LivingWoodChest", new ItemType(DisplayName: "Trapped Living Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SkywareChest", new ItemType(DisplayName: "Trapped Skyware Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_ShadewoodChest", new ItemType(DisplayName: "Trapped Shadewood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_WebCoveredChest", new ItemType(DisplayName: "Trapped Web Covered Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_LihzahrdChest", new ItemType(DisplayName: "Trapped Lihzahrd Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_WaterChest", new ItemType(DisplayName: "Trapped Water Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_JungleChest", new ItemType(DisplayName: "Trapped Jungle Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CorruptionChest", new ItemType(DisplayName: "Trapped Corruption Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CrimsonChest", new ItemType(DisplayName: "Trapped Crimson Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_HallowedChest", new ItemType(DisplayName: "Trapped Hallowed Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_FrozenChest", new ItemType(DisplayName: "Trapped Ice Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_DynastyChest", new ItemType(DisplayName: "Trapped Dynasty Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_HoneyChest", new ItemType(DisplayName: "Trapped Honey Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SteampunkChest", new ItemType(DisplayName: "Trapped Steampunk Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_PalmWoodChest", new ItemType(DisplayName: "Trapped Palm Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_MushroomChest", new ItemType(DisplayName: "Trapped Mushroom Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BorealWoodChest", new ItemType(DisplayName: "Trapped Boreal Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SlimeChest", new ItemType(DisplayName: "Trapped Slime Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GreenDungeonChest", new ItemType(DisplayName: "Trapped Green Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_PinkDungeonChest", new ItemType(DisplayName: "Trapped Pink Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BlueDungeonChest", new ItemType(DisplayName: "Trapped Blue Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BoneChest", new ItemType(DisplayName: "Trapped Bone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CactusChest", new ItemType(DisplayName: "Trapped Cactus Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_FleshChest", new ItemType(DisplayName: "Trapped Flesh Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_ObsidianChest", new ItemType(DisplayName: "Trapped Obsidian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_PumpkinChest", new ItemType(DisplayName: "Trapped Pumpkin Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SpookyChest", new ItemType(DisplayName: "Trapped Spooky Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GlassChest", new ItemType(DisplayName: "Trapped Glass Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_MartianChest", new ItemType(DisplayName: "Trapped Martian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_MeteoriteChest", new ItemType(DisplayName: "Trapped Meteorite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GraniteChest", new ItemType(DisplayName: "Trapped Granite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_MarbleChest", new ItemType(DisplayName: "Trapped Marble Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CrystalChest", new ItemType(DisplayName: "Trapped Crystal Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GoldenChest", new ItemType(DisplayName: "Trapped Golden Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalDoor", new ItemType(DisplayName: "Crystal Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalChair", new ItemType(DisplayName: "Crystal Chair", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalBathtub", new ItemType(DisplayName: "Crystal Bathtub", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalDresser", new ItemType(DisplayName: "Crystal Dresser", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalTable", new ItemType(DisplayName: "Crystal Table", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderBookcase", new ItemType(DisplayName: "Spider Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderPiano", new ItemType(DisplayName: "Spider Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SpiderChest", new ItemType(DisplayName: "Trapped Spider Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_LesionChest", new ItemType(DisplayName: "Trapped Lesion Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SolarChest", new ItemType(DisplayName: "Trapped Solar Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_VortexChest", new ItemType(DisplayName: "Trapped Vortex Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_NebulaChest", new ItemType(DisplayName: "Trapped Nebula Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_StardustChest", new ItemType(DisplayName: "Trapped Stardust Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GolfChest", new ItemType(DisplayName: "Golf Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GolfChest", new ItemType(DisplayName: "Trapped Golf Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_DesertChest", new ItemType(DisplayName: "Trapped Sandstone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlackDragonflyJar", new ItemType(DisplayName: "Black Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDragonflyJar", new ItemType(DisplayName: "Blue Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDragonflyJar", new ItemType(DisplayName: "Green Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OrangeDragonflyJar", new ItemType(DisplayName: "Orange Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedDragonflyJar", new ItemType(DisplayName: "Red Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowDragonflyJar", new ItemType(DisplayName: "Yellow Dragonfly Jar", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BambooChest", new ItemType(DisplayName: "Trapped Bamboo Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DungeonDesertChest", new ItemType(DisplayName: "Desert Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_DungeonDesertChest", new ItemType(DisplayName: "Trapped Desert Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CoralChest", new ItemType(DisplayName: "Trapped Reef Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BalloonChest", new ItemType(DisplayName: "Trapped Balloon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodBookcase", new ItemType(DisplayName: "Ash Wood Bookcase", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodPiano", new ItemType(DisplayName: "Ash Wood Piano", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_AshWoodChest", new ItemType(DisplayName: "Trapped Ash Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_AetheriumChest", new ItemType(DisplayName: "Trapped Aetherium Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_FallenStarChest", new ItemType(DisplayName: "Trapped Fallen Star Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_FeywoodChest", new ItemType(DisplayName: "Trapped Feywood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_HallowedFurnitureChest", new ItemType(DisplayName: "Trapped Fancy Hallowed Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_GothicChest", new ItemType(DisplayName: "Trapped Gothic Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_DemoniteChest", new ItemType(DisplayName: "Trapped Demonite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CrimtaneChest", new ItemType(DisplayName: "Trapped Crimtane Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SnowChest", new ItemType(DisplayName: "Trapped Snow Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_FlinxFurChest", new ItemType(DisplayName: "Trapped Flinx Fur Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_PineChest", new ItemType(DisplayName: "Trapped Pine Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_EasterChest", new ItemType(DisplayName: "Trapped Easter Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_StoneChest", new ItemType(DisplayName: "Trapped Stone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_JellyfishChest", new ItemType(DisplayName: "Trapped Jellyfish Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_HarpyChest", new ItemType(DisplayName: "Trapped Harpy Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_CloudChest", new ItemType(DisplayName: "Trapped Cloud Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_MoonplateChest", new ItemType(DisplayName: "Trapped Duskware Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_LibrarianChest", new ItemType(DisplayName: "Trapped Librarian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_SpikeChest", new ItemType(DisplayName: "Trapped Spike Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_OfficeChest", new ItemType(DisplayName: "Trapped Office Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_ForbiddenChest", new ItemType(DisplayName: "Trapped Forbidden Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_BoulderChest", new ItemType(DisplayName: "Trapped Boulder Chest", Category: ItemCategory.Block, MaxStack: 999));
        // Hidden 1.4.8.5 duplicate trap items (ItemID 3705/3706): TextureCopyLoad points
        // both at Item_3665 and the unused placeStyles 52/53 have no WorldGen drop/localization.
        mod.AddItem("Fake_newchest1", new ItemType(DisplayName: "Trapped Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Fake_newchest2", new ItemType(DisplayName: "Trapped Chest", Category: ItemCategory.Block, MaxStack: 999));
    }
}
