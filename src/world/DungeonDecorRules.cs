using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic world placement site for small dungeon/Underworld decor.</summary>
public readonly record struct DungeonDecorSite(string ItemId, int X, int Y, int Z, string SupportBlock, bool Ceiling);

/// <summary>
/// ITEM-STUB-DUNGEON-HELL-DECOR-SOURCES: remaining dungeon/Underworld vases,
/// lamps, chandeliers and candelabras generated on verified floors or ceiling
/// supports. Mining the placed decor recovers the matching item.
/// </summary>
public static class DungeonDecorRules
{
    public static readonly DungeonDecorSite[] Sites =
    [
        // Blue Dungeon vault floor (BlueDungeonBrick support below).
        new("BlueDungeonVase", 112, 46, -31, "BlueDungeonBrick", false),
        new("BlueDungeonLamp", 124, 46, -31, "BlueDungeonBrick", false),

        // Pink Dungeon vault floor / connector ceiling.
        new("PinkDungeonVase", 115, 26, -25, "PinkDungeonBrick", false),
        new("PinkDungeonCandelabra", 110, 26, -17, "PinkDungeonBrick", false),
        new("PinkDungeonChandelier", 117, 24, -27, "PinkDungeonBrick", true),

        // Green Dungeon vault floor / connector ceiling.
        new("GreenDungeonVase", 120, 4, -37, "GreenDungeonBrick", false),
        new("GreenDungeonCandelabra", 124, 4, -37, "GreenDungeonBrick", false),
        new("GreenDungeonChandelier", 126, 1, -36, "Stone", true),

        // Underworld Ruined Fortress floor / platform ceiling.
        new("ObsidianVase", 20, -402, 0, "ObsidianBrick", false),
        new("ObsidianChandelier", 17, -399, -5, "ObsidianPlatform", true),
    ];

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
