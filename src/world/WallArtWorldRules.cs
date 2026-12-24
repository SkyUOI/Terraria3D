using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic wall-art site: anchor air cell, wall normal and wall texture.</summary>
public readonly record struct WallArtWorldSite(string ItemId, int X, int Y, int Z,
    int Nx, int Ny, int Nz, string WallId);

/// <summary>
/// ITEM-STUB-WALL-ART-WORLD-SOURCES: 39 remaining vanilla paintings and wall
/// decorations mounted on generated structure walls (Dungeon wings, Underworld
/// Ruined Fortress, Desert Pyramid). The matching wall faces are generated behind
/// every footprint so detaching the art with a pickaxe recovers its item.
/// </summary>
public static class WallArtWorldRules
{
    public static readonly WallArtWorldSite[] Sites =
    [
        // Blue Dungeon vault walls.
        new("Catacomb", 117, 47, -31, 0, 0, 1, "BlueBrickWall"),
        new("Sunflowers", 112, 47, -29, 1, 0, 0, "BlueBrickWall"),
        new("TerrarianGothic", 124, 47, -29, -1, 0, 0, "BlueBrickWall"),
        new("GuidePicasso", 118, 47, -27, 0, 0, 1, "BlueBrickWall"),
        new("FatherofSomeone", 112, 47, -25, 1, 0, 0, "BlueBrickWall"),
        new("NurseLisa", 124, 47, -25, -1, 0, 0, "BlueBrickWall"),
        new("Discover", 117, 47, -23, 0, 0, 1, "BlueBrickWall"),
        new("OldMiner", 113, 47, -21, 0, 0, -1, "BlueBrickWall"),
        new("TheMerchant", 121, 47, -21, 0, 0, -1, "BlueBrickWall"),

        // Pink Dungeon vault walls.
        new("CrownoDevoursHisLunch", 118, 26, -16, 1, 0, 0, "PinkBrickWall"),
        new("RareEnchantment", 110, 27, -27, 0, 0, 1, "PinkBrickWall"),
        new("Outcast", 114, 27, -27, 0, 0, 1, "PinkBrickWall"),
        new("FairyGuides", 118, 27, -27, 0, 0, 1, "PinkBrickWall"),
        new("AHorribleNightforAlchemy", 104, 27, -24, 1, 0, 0, "PinkBrickWall"),
        new("MorningHunt", 114, 27, -23, 0, 0, 1, "PinkBrickWall"),
        new("CatSword", 104, 27, -20, 1, 0, 0, "PinkBrickWall"),
        new("LizardKing", 109, 27, -20, 1, 0, 0, "PinkBrickWall"),
        new("BannerOfTheBeast", 104, 27, -16, 1, 0, 0, "PinkBrickWall"),
        new("PaintingBouldChoices", 108, 27, -15, 0, 0, -1, "PinkBrickWall"),
        new("PaintingRemix", 112, 27, -15, 0, 0, -1, "PinkBrickWall"),

        // Green Dungeon vault walls.
        new("WallSkeleton", 132, 5, -36, -1, 0, 0, "GreenBrickWall"),
        new("HangingSkeleton", 120, 5, -35, 1, 0, 0, "GreenBrickWall"),
        new("Waldo", 125, 5, -35, 0, 0, -1, "GreenBrickWall"),
        new("Land", 132, 5, -32, -1, 0, 0, "GreenBrickWall"),
        new("AmericanExplosive", 120, 5, -31, 1, 0, 0, "GreenBrickWall"),
        new("GloriousNight", 132, 5, -28, -1, 0, 0, "GreenBrickWall"),
        new("SufficientlyAdvanced", 118, 5, -27, 0, 0, 1, "GreenBrickWall"),
        new("StrangeGrowth", 122, 5, -27, 0, 0, 1, "GreenBrickWall"),
        new("HappyLittleTree", 127, 5, -26, -1, 0, 0, "GreenBrickWall"),

        // Underworld Ruined Fortress interior walls.
        new("StrangeDeadFellows", 23, -401, -4, -1, 0, 0, "ObsidianBrickWall"),
        new("Secrets", 13, -401, 3, 1, 0, 0, "ObsidianBrickWall"),
        new("FindingGold", 23, -401, 3, -1, 0, 0, "ObsidianBrickWall"),
        new("Bioluminescence", 22, -396, -5, 0, 0, 1, "ObsidianBrickWall"),
        new("Wildflowers", 13, -396, 4, 1, 0, 0, "ObsidianBrickWall"),
        new("VikingVoyage", 23, -396, 4, -1, 0, 0, "ObsidianBrickWall"),
        new("Bifrost", 14, -391, -5, 0, 0, 1, "ObsidianBrickWall"),
        new("Heartlands", 18, -391, -5, 0, 0, 1, "ObsidianBrickWall"),

        // Desert Pyramid Pharaoh chamber walls.
        new("ForestTroll", -78, 38, 78, 0, 0, 1, "SandstoneBrickWall"),
        new("AuroraBorealis", -74, 38, 78, 0, 0, 1, "SandstoneBrickWall"),
    ];

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
