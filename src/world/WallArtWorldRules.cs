using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic wall-art site: anchor air cell, wall normal and wall texture.</summary>
public readonly record struct WallArtWorldSite(string ItemId, int X, int Y, int Z,
    int Nx, int Ny, int Nz, string WallId);

/// <summary>
/// ITEM-STUB-WALL-ART-WORLD-SOURCES: 39 remaining vanilla paintings and wall
/// decorations mounted on generated structure walls (Dungeon wings, Underworld
/// Ruined Fortress, Desert Pyramid). The matching wall faces are generated behind
/// every footprint so detaching the art with a pickaxe recovers its item. Sites are
/// derived from the seed-driven WorldFeatures structure centers so the mounts follow
/// the generated rooms for every world seed.
/// </summary>
public static class WallArtWorldRules
{
    public static WallArtWorldSite[] Sites => BuildSites();

    private static WallArtWorldSite[] BuildSites()
    {
        int dcx = WorldFeatures.DungeonCenterX;
        int dcz = WorldFeatures.DungeonCenterZ;
        int dTop = WorldFeatures.DungeonTopY;
        int pvx = dcx - 8, pvz = dcz + 6;
        int gvx = dcx + 8, gvz = dcz - 6;
        int hfx = WorldFeatures.HellFortCenterX;
        int hfz = WorldFeatures.HellFortCenterZ;
        int hellY = WorldFeatures.HellFortFloorY;
        int px = WorldFeatures.PyramidCenterX;
        int pz = WorldFeatures.PyramidCenterZ;
        int pyramidY = WorldFeatures.PyramidSurfaceY - 10;

        int blueY = dTop - 16;
        int pinkY = dTop - 36;
        int greenY = dTop - 58;

        return
        [
            // Blue Dungeon vault walls.
            new("Catacomb", dcx - 1, blueY, dcz - 5, 0, 0, 1, "BlueBrickWall"),
            new("Sunflowers", dcx - 6, blueY, dcz - 3, 1, 0, 0, "BlueBrickWall"),
            new("TerrarianGothic", dcx + 6, blueY, dcz - 3, -1, 0, 0, "BlueBrickWall"),
            new("GuidePicasso", dcx, blueY, dcz - 1, 0, 0, 1, "BlueBrickWall"),
            new("FatherofSomeone", dcx - 6, blueY, dcz + 1, 1, 0, 0, "BlueBrickWall"),
            new("NurseLisa", dcx + 6, blueY, dcz + 1, -1, 0, 0, "BlueBrickWall"),
            new("Discover", dcx - 1, blueY, dcz + 3, 0, 0, 1, "BlueBrickWall"),
            new("OldMiner", dcx - 5, blueY, dcz + 5, 0, 0, -1, "BlueBrickWall"),
            new("TheMerchant", dcx + 3, blueY, dcz + 5, 0, 0, -1, "BlueBrickWall"),

            // Pink Dungeon vault walls.
            new("CrownoDevoursHisLunch", pvx + 6, pinkY, pvz + 4, -1, 0, 0, "PinkBrickWall"),
            new("RareEnchantment", pvx, pinkY, pvz - 7, 0, 0, 1, "PinkBrickWall"),
            new("Outcast", pvx + 4, pinkY, pvz - 7, 0, 0, 1, "PinkBrickWall"),
            new("FairyGuides", pvx + 8, pinkY, pvz - 7, 0, 0, 1, "PinkBrickWall"),
            new("AHorribleNightforAlchemy", pvx - 6, pinkY, pvz - 4, 1, 0, 0, "PinkBrickWall"),
            new("MorningHunt", pvx + 4, pinkY, pvz - 3, 0, 0, 1, "PinkBrickWall"),
            new("CatSword", pvx - 6, pinkY, pvz, 1, 0, 0, "PinkBrickWall"),
            new("LizardKing", pvx - 1, pinkY, pvz, 1, 0, 0, "PinkBrickWall"),
            new("BannerOfTheBeast", pvx - 6, pinkY, pvz + 4, 1, 0, 0, "PinkBrickWall"),
            new("PaintingBouldChoices", pvx - 2, pinkY, pvz + 5, 0, 0, -1, "PinkBrickWall"),
            new("PaintingRemix", pvx + 2, pinkY, pvz + 5, 0, 0, -1, "PinkBrickWall"),

            // Green Dungeon vault walls.
            new("WallSkeleton", gvx + 6, greenY, gvz - 4, -1, 0, 0, "GreenBrickWall"),
            new("HangingSkeleton", gvx - 6, greenY, gvz - 3, 1, 0, 0, "GreenBrickWall"),
            new("Waldo", gvx - 1, greenY, gvz - 3, 0, 0, -1, "GreenBrickWall"),
            new("Land", gvx + 6, greenY, gvz, -1, 0, 0, "GreenBrickWall"),
            new("AmericanExplosive", gvx - 6, greenY, gvz + 1, 1, 0, 0, "GreenBrickWall"),
            new("GloriousNight", gvx + 6, greenY, gvz + 4, -1, 0, 0, "GreenBrickWall"),
            new("SufficientlyAdvanced", gvx - 8, greenY, gvz + 5, 0, 0, 1, "GreenBrickWall"),
            new("StrangeGrowth", gvx - 4, greenY, gvz + 5, 0, 0, 1, "GreenBrickWall"),
            new("HappyLittleTree", gvx + 1, greenY, gvz + 6, -1, 0, 0, "GreenBrickWall"),

            // Underworld Ruined Fortress interior walls.
            new("StrangeDeadFellows", hfx + 5, hellY + 2, hfz - 4, -1, 0, 0, "ObsidianBrickWall"),
            new("Secrets", hfx - 5, hellY + 2, hfz + 3, 1, 0, 0, "ObsidianBrickWall"),
            new("FindingGold", hfx + 5, hellY + 2, hfz + 3, -1, 0, 0, "ObsidianBrickWall"),
            new("Bioluminescence", hfx + 4, hellY + 7, hfz - 5, 0, 0, 1, "ObsidianBrickWall"),
            new("Wildflowers", hfx - 5, hellY + 7, hfz + 4, 1, 0, 0, "ObsidianBrickWall"),
            new("VikingVoyage", hfx + 5, hellY + 7, hfz + 4, -1, 0, 0, "ObsidianBrickWall"),
            new("Bifrost", hfx - 4, hellY + 12, hfz - 5, 0, 0, 1, "ObsidianBrickWall"),
            new("Heartlands", hfx, hellY + 12, hfz - 5, 0, 0, 1, "ObsidianBrickWall"),

            // Desert Pyramid Pharaoh chamber walls.
            new("ForestTroll", px - 4, pyramidY, pz - 4, 0, 0, 1, "SandstoneBrickWall"),
            new("AuroraBorealis", px, pyramidY, pz - 4, 0, 0, 1, "SandstoneBrickWall"),
        ];
    }

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
