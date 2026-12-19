using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining wall recipes parsed from vanilla Recipe.cs main recipe table plus supporting primary material
/// blocks. Block placeholders with original Items.json names and Item_*.png icons until Player.cs/World
/// wall/placement systems support them.
/// </summary>
internal static class VanillaRemainingFurnitureSet8Items
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("HayWall", new ItemType(DisplayName: "Hay Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ChlorophyteBrickWall", new ItemType(DisplayName: "Chlorophyte Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimtaneBrickWall", new ItemType(DisplayName: "Crimtane Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShroomitePlatingWall", new ItemType(DisplayName: "Shroomite Plating Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DesertFossil", new ItemType(DisplayName: "Desert Fossil", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DesertFossilWall", new ItemType(DisplayName: "Desert Fossil Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonPink", new ItemType(DisplayName: "Silly Pink Balloon", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonPurple", new ItemType(DisplayName: "Silly Purple Balloon", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonPinkWall", new ItemType(DisplayName: "Silly Pink Balloon Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonPurpleWall", new ItemType(DisplayName: "Silly Purple Balloon Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SillyBalloonGreenWall", new ItemType(DisplayName: "Silly Green Balloon Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimstoneBrickWall", new ItemType(DisplayName: "Crimstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SmoothSandstoneWall", new ItemType(DisplayName: "Smooth Sandstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GoldStarryGlassWall", new ItemType(DisplayName: "Gold Starry Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueStarryGlassWall", new ItemType(DisplayName: "Blue Starry Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EchoBlock", new ItemType(DisplayName: "Echo Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LargeBambooBlock", new ItemType(DisplayName: "Large Bamboo", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LargeBambooBlockWall", new ItemType(DisplayName: "Large Bamboo Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BambooBlockWall", new ItemType(DisplayName: "Bamboo Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EchoWall", new ItemType(DisplayName: "Echo Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ReefWall", new ItemType(DisplayName: "Reef Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PoopBlock", new ItemType(DisplayName: "Poo", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PoopWall", new ItemType(DisplayName: "Poo Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerBrickWall", new ItemType(DisplayName: "Aetherium Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarRustBrick", new ItemType(DisplayName: "Lunar Rust Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DarkCelestialBrick", new ItemType(DisplayName: "Dark Celestial Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AstraBrick", new ItemType(DisplayName: "Astra Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CosmicEmberBrick", new ItemType(DisplayName: "Cosmic Ember Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CryocoreBrick", new ItemType(DisplayName: "Cryocore Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MercuryBrick", new ItemType(DisplayName: "Mercury Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarRoyaleBrick", new ItemType(DisplayName: "Star Royale Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HeavenforgeBrick", new ItemType(DisplayName: "Heavenforge Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LunarRustBrickWall", new ItemType(DisplayName: "Lunar Rust Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("DarkCelestialBrickWall", new ItemType(DisplayName: "Dark Celestial Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AstraBrickWall", new ItemType(DisplayName: "Astra Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CosmicEmberBrickWall", new ItemType(DisplayName: "Cosmic Ember Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CryocoreBrickWall", new ItemType(DisplayName: "Cryocore Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MercuryBrickWall", new ItemType(DisplayName: "Mercury Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StarRoyaleBrickWall", new ItemType(DisplayName: "Star Royale Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HeavenforgeBrickWall", new ItemType(DisplayName: "Heavenforge Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientBlueDungeonBrick", new ItemType(DisplayName: "Ancient Blue Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientBlueDungeonBrickWall", new ItemType(DisplayName: "Ancient Blue Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientGreenDungeonBrick", new ItemType(DisplayName: "Ancient Green Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientGreenDungeonBrickWall", new ItemType(DisplayName: "Ancient Green Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientPinkDungeonBrick", new ItemType(DisplayName: "Ancient Pink Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientPinkDungeonBrickWall", new ItemType(DisplayName: "Ancient Pink Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientGoldBrick", new ItemType(DisplayName: "Ancient Gold Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientGoldBrickWall", new ItemType(DisplayName: "Ancient Gold Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientSilverBrick", new ItemType(DisplayName: "Ancient Silver Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientSilverBrickWall", new ItemType(DisplayName: "Ancient Silver Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientCopperBrick", new ItemType(DisplayName: "Ancient Copper Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientCopperBrickWall", new ItemType(DisplayName: "Ancient Copper Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientCobaltBrick", new ItemType(DisplayName: "Ancient Cobalt Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientCobaltBrickWall", new ItemType(DisplayName: "Ancient Cobalt Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientMythrilBrick", new ItemType(DisplayName: "Ancient Mythril Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientMythrilBrickWall", new ItemType(DisplayName: "Ancient Mythril Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientObsidianBrick", new ItemType(DisplayName: "Ancient Obsidian Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientObsidianBrickWall", new ItemType(DisplayName: "Ancient Obsidian Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientHellstoneBrick", new ItemType(DisplayName: "Ancient Hellstone Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AncientHellstoneBrickWall", new ItemType(DisplayName: "Ancient Hellstone Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaMossBlock", new ItemType(DisplayName: "Lava Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ArgonMossBlock", new ItemType(DisplayName: "Argon Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("KryptonMossBlock", new ItemType(DisplayName: "Krypton Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("XenonMossBlock", new ItemType(DisplayName: "Xenon Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VioletMossBlock", new ItemType(DisplayName: "Neon Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowMossBlock", new ItemType(DisplayName: "Helium Moss Brick", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LavaMossBlockWall", new ItemType(DisplayName: "Lava Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ArgonMossBlockWall", new ItemType(DisplayName: "Argon Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("KryptonMossBlockWall", new ItemType(DisplayName: "Krypton Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("XenonMossBlockWall", new ItemType(DisplayName: "Xenon Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VioletMossBlockWall", new ItemType(DisplayName: "Neon Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RainbowMossBlockWall", new ItemType(DisplayName: "Helium Moss Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerFallBlock", new ItemType(DisplayName: "Shimmerfall Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShimmerFallWall", new ItemType(DisplayName: "Shimmerfall Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FallenStarWall", new ItemType(DisplayName: "Fallen Star Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FeywoodWall", new ItemType(DisplayName: "Feywood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HallowedBrickWall", new ItemType(DisplayName: "Hallowed Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EasterBlockWall", new ItemType(DisplayName: "Easter Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GothicBrickWall", new ItemType(DisplayName: "Gothic Brick Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FlinxFurBlockWall", new ItemType(DisplayName: "Flinx Fur Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("JellyfishBlockWall", new ItemType(DisplayName: "Jellyfish Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineWoodBlock", new ItemType(DisplayName: "Pine Wood", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PineWoodBlockWall", new ItemType(DisplayName: "Pine Wood Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HarpyBlockWall", new ItemType(DisplayName: "Harpy Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MoonplateBlockWall", new ItemType(DisplayName: "Crescent Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LibrarianBlockWall", new ItemType(DisplayName: "Librarian Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikeBlockWall", new ItemType(DisplayName: "Spike Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OfficeBlockWall", new ItemType(DisplayName: "Office Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ForbiddenBlockWall", new ItemType(DisplayName: "Forbidden Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WaterBlockWall", new ItemType(DisplayName: "Aquarium Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoulderBlockWall", new ItemType(DisplayName: "Boulder Wall", Category: ItemCategory.Block, MaxStack: 999));
    }
}
