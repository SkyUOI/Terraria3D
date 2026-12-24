using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic hanging-banner placement site (top air cell + support block).</summary>
public readonly record struct BannerWorldSite(string ItemId, int X, int Y, int Z, string SupportBlock);

/// <summary>
/// ITEM-STUB-BANNER-WORLD-SOURCES: 23 remaining decorative banner items generated
/// as hanging flags in the Jungle Temple, Underworld Ruined Fortress and Dungeon
/// vaults. Each site has one solid support block above and three clear air cells
/// below; mining the banner recovers the matching item.
/// </summary>
public static class BannerWorldRules
{
    public static readonly BannerWorldSite[] Sites =
    [
        // Jungle Temple Golem chamber: hanging from LihzahrdPlatform ceiling bands.
        new("BlueCultistFighterBanner", -94, -47, -72, "LihzahrdPlatform"),
        new("WhiteCultistCasterBanner", -92, -47, -72, "LihzahrdPlatform"),
        new("WhiteCultistFighterBanner", -90, -47, -72, "LihzahrdPlatform"),
        new("SeveredHandBanner", -88, -47, -72, "LihzahrdPlatform"),

        // Pink Dungeon vault connector: hanging beneath PinkDungeonBrick ceiling.
        new("AnkhBanner", 109, 28, -23, "PinkDungeonBrick"),
        new("SnakeBanner", 110, 28, -23, "PinkDungeonBrick"),
        new("OmegaBanner", 111, 28, -23, "PinkDungeonBrick"),
        new("WorldBanner", 109, 28, -22, "PinkDungeonBrick"),
        new("SunBanner", 110, 28, -22, "PinkDungeonBrick"),
        new("GravityBanner", 111, 28, -22, "PinkDungeonBrick"),

        // Green Dungeon vault connector: hanging beneath GreenDungeonBrick ceiling.
        new("MarchingBonesBanner", 125, 6, -30, "GreenDungeonBrick"),
        new("NecromanticSign", 126, 6, -30, "GreenDungeonBrick"),
        new("RustedCompanyStandard", 127, 6, -30, "GreenDungeonBrick"),
        new("RaggedBrotherhoodSigil", 125, 6, -29, "GreenDungeonBrick"),
        new("PoisonousSporeBanner", 126, 6, -29, "GreenDungeonBrick"),

        // Underworld Ruined Fortress upper level: hanging beneath ObsidianPlatform.
        new("HellboundBanner", 14, -394, -5, "ObsidianPlatform"),
        new("HellHammerBanner", 19, -394, -5, "ObsidianPlatform"),
        new("HelltowerBanner", 13, -394, -3, "ObsidianPlatform"),
        new("LostHopesofManBanner", 19, -394, -3, "ObsidianPlatform"),
        new("ObsidianWatcherBanner", 13, -394, -2, "ObsidianPlatform"),
        new("LavaEruptsBanner", 17, -394, -2, "ObsidianPlatform"),
        new("MoltenLegionFlag", 21, -394, -2, "ObsidianPlatform"),
        new("DiabolicSigil", 22, -394, -1, "ObsidianPlatform"),
    ];

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
