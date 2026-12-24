using System.Collections.Generic;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Dungeon/Ruined-House furniture sets (Blue/Pink/Green Dungeon wings and
/// Underworld Obsidian ruined houses). Items are generated as placed furniture and
/// recovered by mining; order places larger footprints first for deterministic fitting.
/// </summary>
public static class DungeonFurnitureRules
{
    public static readonly string[] BlueDungeonSet =
    [
        "BlueDungeonBookcase", "BlueDungeonBed", "BlueDungeonPiano", "BlueDungeonDresser",
        "BlueDungeonSofa", "BlueDungeonTable", "BlueDungeonWorkBench", "BlueDungeonChair",
    ];

    public static readonly string[] PinkDungeonSet =
    [
        "PinkDungeonBookcase", "PinkDungeonBed", "PinkDungeonPiano", "PinkDungeonDresser",
        "PinkDungeonSofa", "PinkDungeonTable", "PinkDungeonWorkBench", "PinkDungeonChair",
    ];

    public static readonly string[] GreenDungeonSet =
    [
        "GreenDungeonBookcase", "GreenDungeonBed", "GreenDungeonPiano", "GreenDungeonDresser",
        "GreenDungeonSofa", "GreenDungeonTable", "GreenDungeonWorkBench", "GreenDungeonChair",
    ];

    public static readonly string[] ObsidianSet =
    [
        "ObsidianBookcase", "ObsidianBed", "ObsidianPiano", "ObsidianDresser",
        "ObsidianSofa", "ObsidianTable", "ObsidianWorkBench", "ObsidianChair",
    ];

    public static readonly IReadOnlyList<string[]> AllSets =
        [BlueDungeonSet, PinkDungeonSet, GreenDungeonSet, ObsidianSet];
}
