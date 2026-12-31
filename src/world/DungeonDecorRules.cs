using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic world placement site for small dungeon/Underworld decor.</summary>
public readonly record struct DungeonDecorSite(string ItemId, int X, int Y, int Z, string SupportBlock, bool Ceiling);

/// <summary>
/// ITEM-STUB-DUNGEON-HELL-DECOR-SOURCES: remaining dungeon/Underworld vases,
/// lamps, chandeliers and candelabras generated on verified floors or ceiling
/// supports. Mining the placed decor recovers the matching item. Sites are derived
/// from the seed-driven WorldFeatures structure centers so the placements follow the
/// generated rooms for every world seed.
/// </summary>
public static class DungeonDecorRules
{
    public static DungeonDecorSite[] Sites => BuildSites();

    private static DungeonDecorSite[] BuildSites()
    {
        int dcx = WorldFeatures.DungeonCenterX;
        int dcz = WorldFeatures.DungeonCenterZ;
        int dTop = WorldFeatures.DungeonTopY;
        int pvx = dcx - 8, pvz = dcz + 6;
        int gvx = dcx + 8, gvz = dcz - 6;
        int hfx = WorldFeatures.HellFortCenterX;
        int hfz = WorldFeatures.HellFortCenterZ;
        int hellY = WorldFeatures.HellFortFloorY;

        return
        [
            // Blue Dungeon vault floor (BlueDungeonBrick support below).
            new("BlueDungeonVase", dcx - 6, dTop - 17, dcz - 5, "BlueDungeonBrick", false),
            new("BlueDungeonLamp", dcx + 6, dTop - 17, dcz - 5, "BlueDungeonBrick", false),

            // Pink Dungeon vault floor / roof (PinkDungeonBrick support).
            new("PinkDungeonVase", pvx + 5, dTop - 37, pvz - 5, "PinkDungeonBrick", false),
            new("PinkDungeonCandelabra", pvx, dTop - 37, pvz + 3, "PinkDungeonBrick", false),
            new("PinkDungeonChandelier", pvx - 4, dTop - 33, pvz - 1, "PinkDungeonBrick", true),

            // Green Dungeon vault floor / roof (GreenDungeonBrick support).
            new("GreenDungeonVase", gvx - 6, dTop - 59, gvz - 5, "GreenDungeonBrick", false),
            new("GreenDungeonCandelabra", gvx - 2, dTop - 59, gvz - 5, "GreenDungeonBrick", false),
            new("GreenDungeonChandelier", gvx - 4, dTop - 55, gvz + 1, "GreenDungeonBrick", true),

            // Underworld Ruined Fortress floor / platform ceiling.
            new("ObsidianVase", hfx + 2, hellY + 1, hfz, "ObsidianBrick", false),
            new("ObsidianChandelier", hfx - 1, hellY + 4, hfz - 5, "ObsidianPlatform", true),
        ];
    }

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
