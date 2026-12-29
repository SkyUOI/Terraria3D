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
    public static BannerWorldSite[] Sites => BuildSites();

    private static BannerWorldSite[] BuildSites()
    {
        int tcx = WorldFeatures.TempleCenterX;
        int tcz = WorldFeatures.TempleCenterZ;
        int ty = WorldFeatures.TempleTopY - 26;

        int dcx = WorldFeatures.DungeonCenterX;
        int dcz = WorldFeatures.DungeonCenterZ;
        int pinkY = WorldFeatures.DungeonTopY - 35;
        int greenY = WorldFeatures.DungeonTopY - 57;

        int hfx = WorldFeatures.HellFortCenterX;
        int hfz = WorldFeatures.HellFortCenterZ;
        int hfY = WorldFeatures.HellFortFloorY + 9;

        return
        [
            // Jungle Temple Golem chamber: hanging from LihzahrdPlatform ceiling bands.
            new("BlueCultistFighterBanner", tcx - 4, ty, tcz - 2, "LihzahrdPlatform"),
            new("WhiteCultistCasterBanner", tcx - 2, ty, tcz - 2, "LihzahrdPlatform"),
            new("WhiteCultistFighterBanner", tcx, ty, tcz - 2, "LihzahrdPlatform"),
            new("SeveredHandBanner", tcx + 2, ty, tcz - 2, "LihzahrdPlatform"),

            // Pink Dungeon vault connector: hanging beneath PinkDungeonBrick ceiling.
            new("AnkhBanner", dcx - 9, pinkY, dcz + 3, "PinkDungeonBrick"),
            new("SnakeBanner", dcx - 8, pinkY, dcz + 3, "PinkDungeonBrick"),
            new("OmegaBanner", dcx - 7, pinkY, dcz + 3, "PinkDungeonBrick"),
            new("WorldBanner", dcx - 9, pinkY, dcz + 4, "PinkDungeonBrick"),
            new("SunBanner", dcx - 8, pinkY, dcz + 4, "PinkDungeonBrick"),
            new("GravityBanner", dcx - 7, pinkY, dcz + 4, "PinkDungeonBrick"),

            // Green Dungeon vault connector: hanging beneath GreenDungeonBrick ceiling.
            new("MarchingBonesBanner", dcx + 7, greenY, dcz - 4, "GreenDungeonBrick"),
            new("NecromanticSign", dcx + 8, greenY, dcz - 4, "GreenDungeonBrick"),
            new("RustedCompanyStandard", dcx + 9, greenY, dcz - 4, "GreenDungeonBrick"),
            new("RaggedBrotherhoodSigil", dcx + 7, greenY, dcz - 3, "GreenDungeonBrick"),
            new("PoisonousSporeBanner", dcx + 8, greenY, dcz - 3, "GreenDungeonBrick"),

            // Underworld Ruined Fortress upper level: hanging beneath ObsidianPlatform.
            new("HellboundBanner", hfx - 4, hfY, hfz - 1, "ObsidianPlatform"),
            new("HellHammerBanner", hfx + 1, hfY, hfz - 1, "ObsidianPlatform"),
            new("HelltowerBanner", hfx - 5, hfY, hfz + 1, "ObsidianPlatform"),
            new("LostHopesofManBanner", hfx + 1, hfY, hfz + 1, "ObsidianPlatform"),
            new("ObsidianWatcherBanner", hfx - 5, hfY, hfz + 2, "ObsidianPlatform"),
            new("LavaEruptsBanner", hfx - 1, hfY, hfz + 2, "ObsidianPlatform"),
            new("MoltenLegionFlag", hfx + 3, hfY, hfz + 2, "ObsidianPlatform"),
            new("DiabolicSigil", hfx + 4, hfY, hfz + 3, "ObsidianPlatform"),
        ];
    }

    public static readonly string[] AllItemIds =
    [
        "BlueCultistFighterBanner", "WhiteCultistCasterBanner", "WhiteCultistFighterBanner", "SeveredHandBanner",
        "AnkhBanner", "SnakeBanner", "OmegaBanner", "WorldBanner", "SunBanner", "GravityBanner",
        "MarchingBonesBanner", "NecromanticSign", "RustedCompanyStandard", "RaggedBrotherhoodSigil", "PoisonousSporeBanner",
        "HellboundBanner", "HellHammerBanner", "HelltowerBanner", "LostHopesofManBanner",
        "ObsidianWatcherBanner", "LavaEruptsBanner", "MoltenLegionFlag", "DiabolicSigil",
    ];
}
