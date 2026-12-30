using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>Vanilla common sapling/tree profile kinds for TileIDs 20/590/595/615.</summary>
public enum SaplingKind
{
    Forest,
    Snow,
    Jungle,
    Corrupt,
    Crimson,
    Hallowed,
    Palm,
    PalmHallowed,
    PalmCrimson,
    PalmCorrupt,
    Ash,
    GemTopaz,
    GemAmethyst,
    GemSapphire,
    GemEmerald,
    GemRuby,
    GemDiamond,
    GemAmber,
    Sakura,
    Willow,
}

/// <summary>One vanilla GrowTreeSettings profile mapped to 3D sapling and tree blocks.</summary>
public sealed record SaplingProfile(
    SaplingKind Kind,
    string BlockId,
    int TileId,
    int Style,
    string TrunkBlockId,
    string LeavesBlockId,
    int TreeHeightMin,
    int TreeHeightMax,
    int TopPadding,
    bool GemTree,
    bool PalmTree,
    bool AshTree);

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.GrowTreeSettings / AttemptToGrowTreeFromSapling rules for
/// Acorn (TileID 20), GemCorn (590), Sakura (595) and Yellow Willow (615), adapted to the
/// 3D voxel terrain. 2D ground/left/right columns map to the 3D cell below and the four
/// horizontal neighbours; sapling 1x2 sprites render as a tall cutout anchored in one cell.
/// </summary>
public static class SaplingRules
{
    public const int SaplingsTileId = 20;
    public const int GemSaplingsTileId = 590;
    public const int SakuraSaplingsTileId = 595;
    public const int WillowSaplingsTileId = 615;
    public const int SaplingTopPadding = 4;
    public const int ClearanceDefault = 4;

    public static readonly SaplingProfile Forest = new(
        SaplingKind.Forest, "ForestSapling", 20, 0, "Trunk", "Leaves", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Snow = new(
        SaplingKind.Snow, "SnowSapling", 20, 1, "BorealTrunk", "PineTreeBlock", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Jungle = new(
        SaplingKind.Jungle, "JungleSapling", 20, 2, "MahoganyTrunk", "Leaves", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Corrupt = new(
        SaplingKind.Corrupt, "CorruptSapling", 20, 3, "EbonwoodTrunk", "Leaves", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Crimson = new(
        SaplingKind.Crimson, "CrimsonSapling", 20, 4, "ShadewoodTrunk", "Leaves", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Hallowed = new(
        SaplingKind.Hallowed, "HallowedSapling", 20, 5, "PearlwoodTrunk", "Leaves", 5, 16, 4, false, false, false);
    public static readonly SaplingProfile Palm = new(
        SaplingKind.Palm, "PalmSapling", 20, 6, "PalmTrunk", "Leaves", 10, 20, 2, false, true, false);
    public static readonly SaplingProfile PalmHallowed = new(
        SaplingKind.PalmHallowed, "PalmHallowedSapling", 20, 7, "PalmTrunk", "Leaves", 10, 20, 2, false, true, false);
    public static readonly SaplingProfile PalmCrimson = new(
        SaplingKind.PalmCrimson, "PalmCrimsonSapling", 20, 8, "PalmTrunk", "Leaves", 10, 20, 2, false, true, false);
    public static readonly SaplingProfile PalmCorrupt = new(
        SaplingKind.PalmCorrupt, "PalmCorruptSapling", 20, 9, "PalmTrunk", "Leaves", 10, 20, 2, false, true, false);
    public static readonly SaplingProfile Ash = new(
        SaplingKind.Ash, "AshSapling", 20, 10, "AshTrunk", "AshGrass", 7, 12, 4, false, false, true);

    public static readonly SaplingProfile GemTopaz = new(
        SaplingKind.GemTopaz, "TopazGemSapling", 590, 0, "TopazGemTreeTrunk", "TopazGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemAmethyst = new(
        SaplingKind.GemAmethyst, "AmethystGemSapling", 590, 1, "AmethystGemTreeTrunk", "AmethystGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemSapphire = new(
        SaplingKind.GemSapphire, "SapphireGemSapling", 590, 2, "SapphireGemTreeTrunk", "SapphireGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemEmerald = new(
        SaplingKind.GemEmerald, "EmeraldGemSapling", 590, 3, "EmeraldGemTreeTrunk", "EmeraldGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemRuby = new(
        SaplingKind.GemRuby, "RubyGemSapling", 590, 4, "RubyGemTreeTrunk", "RubyGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemDiamond = new(
        SaplingKind.GemDiamond, "DiamondGemSapling", 590, 5, "DiamondGemTreeTrunk", "DiamondGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile GemAmber = new(
        SaplingKind.GemAmber, "AmberGemSapling", 590, 6, "AmberGemTreeTrunk", "AmberGemTreeLeaves", 7, 12, 4, true, false, false);
    public static readonly SaplingProfile Sakura = new(
        SaplingKind.Sakura, "SakuraSapling", 595, 0, "SakuraTrunk", "SakuraLeaves", 7, 12, 4, false, false, false);
    public static readonly SaplingProfile Willow = new(
        SaplingKind.Willow, "WillowSapling", 615, 0, "WillowTrunk", "WillowLeaves", 7, 12, 4, false, false, false);

    public static readonly SaplingProfile[] Profiles =
    [
        Forest, Snow, Jungle, Corrupt, Crimson, Hallowed, Palm, PalmHallowed,
        PalmCrimson, PalmCorrupt, Ash, GemTopaz, GemAmethyst, GemSapphire,
        GemEmerald, GemRuby, GemDiamond, GemAmber, Sakura, Willow,
    ];

    private static readonly Dictionary<SaplingKind, SaplingProfile> ByKind = BuildByKind();
    private static readonly Dictionary<string, SaplingProfile> ByBlockId = BuildByBlockId();

    private static Dictionary<SaplingKind, SaplingProfile> BuildByKind()
    {
        var map = new Dictionary<SaplingKind, SaplingProfile>();
        foreach (var profile in Profiles) map[profile.Kind] = profile;
        return map;
    }

    private static Dictionary<string, SaplingProfile> BuildByBlockId()
    {
        var map = new Dictionary<string, SaplingProfile>(StringComparer.Ordinal);
        foreach (var profile in Profiles) map[profile.BlockId] = profile;
        return map;
    }

    public static bool TryGetProfile(SaplingKind kind, out SaplingProfile profile) =>
        ByKind.TryGetValue(kind, out profile!);

    public static bool TryGetProfileForBlockId(string? blockId, out SaplingProfile profile)
    {
        if (string.IsNullOrEmpty(blockId))
        {
            profile = null!;
            return false;
        }
        return ByBlockId.TryGetValue(blockId, out profile!);
    }

    public static bool IsSaplingBlockId(string? blockId) =>
        !string.IsNullOrEmpty(blockId) && ByBlockId.ContainsKey(blockId);

    public static bool TryGetProfileForModel(int model, out SaplingProfile profile)
    {
        string id = Terraria3D.Blocks.Id(model);
        return TryGetProfileForBlockId(id, out profile);
    }

    public static string BlockIdForKind(SaplingKind kind) =>
        ByKind.TryGetValue(kind, out var profile) ? profile.BlockId : string.Empty;

    public static string? SeedItemForGemKind(SaplingKind kind) => kind switch
    {
        SaplingKind.GemTopaz => "GemTreeTopazSeed",
        SaplingKind.GemAmethyst => "GemTreeAmethystSeed",
        SaplingKind.GemSapphire => "GemTreeSapphireSeed",
        SaplingKind.GemEmerald => "GemTreeEmeraldSeed",
        SaplingKind.GemRuby => "GemTreeRubySeed",
        SaplingKind.GemDiamond => "GemTreeDiamondSeed",
        SaplingKind.GemAmber => "GemTreeAmberSeed",
        _ => null,
    };

    /// <summary>Vanilla Item.SetDefaults createTile/placeStyle for sapling seed items.</summary>
    public static bool TryGetSeedProfile(string? itemId, out SaplingProfile profile)
    {
        profile = null!;
        return itemId switch
        {
            "GemTreeTopazSeed" => TryGetProfile(SaplingKind.GemTopaz, out profile),
            "GemTreeAmethystSeed" => TryGetProfile(SaplingKind.GemAmethyst, out profile),
            "GemTreeSapphireSeed" => TryGetProfile(SaplingKind.GemSapphire, out profile),
            "GemTreeEmeraldSeed" => TryGetProfile(SaplingKind.GemEmerald, out profile),
            "GemTreeRubySeed" => TryGetProfile(SaplingKind.GemRuby, out profile),
            "GemTreeDiamondSeed" => TryGetProfile(SaplingKind.GemDiamond, out profile),
            "GemTreeAmberSeed" => TryGetProfile(SaplingKind.GemAmber, out profile),
            "VanityTreeSakuraSeed" => TryGetProfile(SaplingKind.Sakura, out profile),
            "VanityTreeYellowWillowSeed" => TryGetProfile(SaplingKind.Willow, out profile),
            _ => false,
        };
    }

    /// <summary>Vanilla Check1x2 frameX/54 style from the support ground tile for Acorns.</summary>
    public static bool TryAcornProfileForGroundTile(int groundTileId, out SaplingProfile profile)
    {
        SaplingKind kind = groundTileId switch
        {
            2 or 477 => SaplingKind.Forest,
            147 => SaplingKind.Snow,
            60 => SaplingKind.Jungle,
            23 or 661 => SaplingKind.Corrupt,
            199 or 662 => SaplingKind.Crimson,
            109 or 492 => SaplingKind.Hallowed,
            53 => SaplingKind.Palm,
            116 => SaplingKind.PalmHallowed,
            234 => SaplingKind.PalmCrimson,
            112 => SaplingKind.PalmCorrupt,
            633 => SaplingKind.Ash,
            _ => SaplingKind.Forest,
        };
        if (groundTileId is not (2 or 477 or 147 or 60 or 23 or 661 or 199 or 662 or 109 or 492 or 53 or 116 or 234 or 112 or 633))
        {
            profile = null!;
            return false;
        }
        return TryGetProfile(kind, out profile);
    }

    public static bool IsOrdinaryTreeGroundTile(int tileId) =>
        tileId is 2 or 23 or 60 or 70 or 109 or 147 or 199 or 477 or 492 or 633 or 661 or 662;

    public static bool IsGemTreeGroundTile(int tileId) =>
        tileId is 1 or 25 or 117 or 203 or
            179 or 180 or 181 or 182 or 183 or 381 or 534 or 536 or 539 or 625 or 627;

    /// <summary>Vanilla VanityTreeGroundTest: grass conversion excluding Corrupt/Crimson.</summary>
    public static bool IsVanityTreeGroundTile(int tileId) => tileId is 2 or 109 or 477 or 492;

    public static bool IsPalmGroundTile(int tileId) => tileId is 53 or 112 or 116 or 234;

    public static bool IsAshGroundTile(int tileId) => tileId == 633;

    public static bool GroundMatches(SaplingProfile profile, int groundTileId)
    {
        if (profile.GemTree) return IsGemTreeGroundTile(groundTileId);
        if (profile.Kind is SaplingKind.Sakura or SaplingKind.Willow) return IsVanityTreeGroundTile(groundTileId);
        if (profile.PalmTree) return IsPalmGroundTile(groundTileId);
        if (profile.AshTree) return IsAshGroundTile(groundTileId);
        return IsOrdinaryTreeGroundTile(groundTileId);
    }

    public static bool SideGroundMatches(SaplingProfile profile, int tileId) => GroundMatches(profile, tileId);

    public static bool RequiresUnderground(SaplingProfile profile) => profile.GemTree;

    public static int ClearanceHeight(SaplingProfile profile) => profile.TreeHeightMax + profile.TopPadding;

    // Vanilla WorldGen.DefaultTreeWallTest / GemTreeWallTest wall ID sets.
    private static readonly HashSet<int> DefaultAllowedWalls =
    [
        0, 150, 138, 145, 107, 152, 140, 139, 141, 106, 245, 315, 317,
        63, 64, 65, 66, 67, 68, 69, 81, 70, 264, 268, 265, 74, 80,
    ];

    private static readonly HashSet<int> GemExtraWalls =
    [
        2, 54, 55, 56, 57, 58, 59, 61, 185, 196, 197, 198, 199, 208, 209, 210, 211, 212, 213, 214, 215,
    ];

    public static bool DefaultTreeWallTest(int wallId) => DefaultAllowedWalls.Contains(wallId);

    public static bool GemTreeWallTest(int wallId) =>
        DefaultTreeWallTest(wallId) || GemExtraWalls.Contains(wallId);

    public static bool WallMatches(SaplingProfile profile, int wallId) =>
        profile.GemTree ? GemTreeWallTest(wallId) : DefaultTreeWallTest(wallId);

    private static uint Mix(uint h)
    {
        h ^= h >> 16;
        h *= 0x7FEB352Du;
        h ^= h >> 15;
        h *= 0x846CA68Bu;
        h ^= h >> 16;
        return h;
    }

    public static uint HashCell(Vector3I cell, int worldSeed, uint salt = 0)
    {
        uint h = unchecked((uint)worldSeed * 0x9E3779B1u + salt * 0x85EBCA6Bu);
        h = Mix(h ^ unchecked((uint)cell.X * 0xC2B2AE35u));
        h = Mix(h ^ unchecked((uint)cell.Y * 0x27D4EB2Fu));
        h = Mix(h ^ unchecked((uint)cell.Z * 0x165667B1u));
        return h;
    }

    public static int DeterministicTreeHeight(SaplingProfile profile, Vector3I cell, int worldSeed, int heightAddon = 0)
    {
        int span = Math.Max(1, profile.TreeHeightMax - profile.TreeHeightMin + 1);
        int height = profile.TreeHeightMin + (int)(HashCell(cell, worldSeed, 0xA11CEu) % (uint)span);
        return Math.Max(1, height + Math.Max(0, heightAddon));
    }

    /// <summary>
    /// Deterministic replacement for vanilla's per-update 1/20 (tile 20 surface / 5 underground)
    /// and 1/5 (gem/vanity) genRand.Next checks. Returns 1..denominator 0.5s world ticks.
    /// </summary>
    public static int GrowthDelayTicks(SaplingProfile profile, Vector3I cell, int worldSeed, bool underground)
    {
        int denom;
        if (profile.TileId == SaplingsTileId)
            denom = underground ? 5 : 20;
        else
            denom = 5;
        return 1 + (int)(HashCell(cell, worldSeed, 0x5A9u) % (uint)denom);
    }
}
