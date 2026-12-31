namespace Terraria3D.items;

/// <summary>Vanilla WorldGen.TreeTypes for tree-shake/drop rules.</summary>
public enum TreeKind
{
    None,
    Forest,
    Corrupt,
    Mushroom,
    Crimson,
    Jungle,
    Snow,
    Hallowed,
    Palm,
    PalmCrimson,
    PalmCorrupt,
    PalmHallowed,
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

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.KillTile_GetItemDrops / KillTile_GetTreeDrops tree chop rules:
/// per-cell bonus wood roll, bottom-root acorn roll, palm ground-based wood override and
/// SpecialSeedFeatures.ShouldDropExtraWood multiplier.
/// </summary>
public static class TreeDropRules
{
    public const string AcornItemId = "Acorn";

    /// <summary>Vanilla WorldGen.GetTreeType(int tileType) ground-tile mapping.</summary>
    public static TreeKind KindForGroundTile(int groundTileId) => groundTileId switch
    {
        2 or 477 => TreeKind.Forest,
        23 or 661 => TreeKind.Corrupt,
        70 => TreeKind.Mushroom,
        199 or 662 => TreeKind.Crimson,
        60 => TreeKind.Jungle,
        147 => TreeKind.Snow,
        109 or 492 => TreeKind.Hallowed,
        53 => TreeKind.Palm,
        112 => TreeKind.PalmCorrupt,
        234 => TreeKind.PalmCrimson,
        116 => TreeKind.PalmHallowed,
        633 => TreeKind.Ash,
        _ => TreeKind.None,
    };

    /// <summary>3D fallback when the base support tile is not a vanilla tree ground.</summary>
    public static TreeKind KindForTrunkBlock(string? trunkBlockId) => trunkBlockId switch
    {
        "Trunk" => TreeKind.Forest,
        "BorealTrunk" => TreeKind.Snow,
        "MahoganyTrunk" => TreeKind.Jungle,
        "PalmTrunk" => TreeKind.Palm,
        "EbonwoodTrunk" => TreeKind.Corrupt,
        "ShadewoodTrunk" => TreeKind.Crimson,
        "AshTrunk" => TreeKind.Ash,
        "PearlwoodTrunk" => TreeKind.Hallowed,
        "TopazGemTreeTrunk" => TreeKind.GemTopaz,
        "AmethystGemTreeTrunk" => TreeKind.GemAmethyst,
        "SapphireGemTreeTrunk" => TreeKind.GemSapphire,
        "EmeraldGemTreeTrunk" => TreeKind.GemEmerald,
        "RubyGemTreeTrunk" => TreeKind.GemRuby,
        "DiamondGemTreeTrunk" => TreeKind.GemDiamond,
        "AmberGemTreeTrunk" => TreeKind.GemAmber,
        "SakuraTrunk" => TreeKind.Sakura,
        "WillowTrunk" => TreeKind.Willow,
        _ => TreeKind.None,
    };

    public static bool IsGemTreeKind(TreeKind kind) => kind is
        TreeKind.GemTopaz or TreeKind.GemAmethyst or TreeKind.GemSapphire or
        TreeKind.GemEmerald or TreeKind.GemRuby or TreeKind.GemDiamond or TreeKind.GemAmber;

    public static TreeKind ResolveTreeKind(string? trunkBlockId, int groundTileId)
    {
        TreeKind trunkKind = KindForTrunkBlock(trunkBlockId);
        if (trunkKind is TreeKind.Sakura or TreeKind.Willow || IsGemTreeKind(trunkKind))
            return trunkKind;
        TreeKind kind = KindForGroundTile(groundTileId);
        return kind != TreeKind.None ? kind : trunkKind;
    }

    /// <summary>Vanilla WorldGen.TreeTypeDropsAcorns.</summary>
    public static bool TreeTypeDropsAcorns(TreeKind kind) =>
        kind is not (TreeKind.None or TreeKind.Mushroom or TreeKind.Jungle or
            TreeKind.GemTopaz or TreeKind.GemAmethyst or TreeKind.GemSapphire or
            TreeKind.GemEmerald or TreeKind.GemRuby or TreeKind.GemDiamond or
            TreeKind.GemAmber or TreeKind.Sakura or TreeKind.Willow);

    /// <summary>Vanilla KillTile_GetTreeDrops wood item per tree type (gem trees drop Stone Blocks).</summary>
    public static string? WoodItemId(TreeKind kind) => kind switch
    {
        TreeKind.Forest => "Wood",
        TreeKind.Corrupt or TreeKind.PalmCorrupt => "Ebonwood",
        TreeKind.Crimson or TreeKind.PalmCrimson => "Shadewood",
        TreeKind.Jungle => "RichMahogany",
        TreeKind.Snow => "BorealWood",
        TreeKind.Hallowed or TreeKind.PalmHallowed => "Pearlwood",
        TreeKind.Palm => "PalmWood",
        TreeKind.Ash => "AshWood",
        TreeKind.Mushroom => "GlowingMushroom",
        TreeKind.GemTopaz or TreeKind.GemAmethyst or TreeKind.GemSapphire or
            TreeKind.GemEmerald or TreeKind.GemRuby or TreeKind.GemDiamond or
            TreeKind.GemAmber => "StoneBlock",
        TreeKind.Sakura or TreeKind.Willow => "Wood",
        _ => null,
    };

    public static string? GemItemId(TreeKind kind) => kind switch
    {
        TreeKind.GemTopaz => "Topaz",
        TreeKind.GemAmethyst => "Amethyst",
        TreeKind.GemSapphire => "Sapphire",
        TreeKind.GemEmerald => "Emerald",
        TreeKind.GemRuby => "Ruby",
        TreeKind.GemDiamond => "Diamond",
        TreeKind.GemAmber => "Amber",
        _ => null,
    };

    public static string? GemSeedItemId(TreeKind kind) => kind switch
    {
        TreeKind.GemTopaz => "GemTreeTopazSeed",
        TreeKind.GemAmethyst => "GemTreeAmethystSeed",
        TreeKind.GemSapphire => "GemTreeSapphireSeed",
        TreeKind.GemEmerald => "GemTreeEmeraldSeed",
        TreeKind.GemRuby => "GemTreeRubySeed",
        TreeKind.GemDiamond => "GemTreeDiamondSeed",
        TreeKind.GemAmber => "GemTreeAmberSeed",
        _ => null,
    };

    public readonly record struct GemTreeCellDrop(string ItemId, int Stack);

    /// <summary>
    /// Vanilla WorldGen.SetGemTreeDrops for trunk tiles 583..589: Next(10)==0 drops the
    /// gem item (stack 1); otherwise drops StoneBlock with Next(1,3) stack (1 or 2).
    /// No axe bonus wood or SpecialSeedFeatures extra-wood multiplier applies to gem trunks.
    /// </summary>
    public static GemTreeCellDrop RollGemTreeCellDrop(TreeKind kind, int gemRoll0To9, int stoneStackRoll1To2)
    {
        if (!IsGemTreeKind(kind)) return new(string.Empty, 0);
        int roll = ((gemRoll0To9 % 10) + 10) % 10;
        if (roll == 0) return new(GemItemId(kind)!, 1);
        return new("StoneBlock", stoneStackRoll1To2 <= 1 ? 1 : 2);
    }

    /// <summary>
    /// Vanilla SetGemTreeDrops secondary seed: only the bottom-root trunk frame
    /// (frameX >= 22 and frameY >= 198 in 2D, mapped to the 3D bottom root cell) rolls
    /// Next(2)==0 for one gem seed item.
    /// </summary>
    public static bool ShouldDropGemTreeSeed(bool bottomRootCell, int roll2) =>
        bottomRootCell && roll2 == 0;

    /// <summary>Palm case 323 ground override: Ebonsand/Crimsand/Pearlsand select evil wood.</summary>
    public static string? ResolveWoodItemId(string? trunkBlockId, int groundTileId) =>
        WoodItemId(ResolveTreeKind(trunkBlockId, groundTileId));

    /// <summary>
    /// Vanilla KillTile_GetTreeDrops bonus wood: genRand.Next(35) &lt;= selected axe
    /// power OR Main.rand.Next(3) == 0 adds one extra wood to that trunk cell.
    /// </summary>
    public static bool BonusWood(int axePower, int roll35, int roll3) =>
        roll35 <= axePower || roll3 == 0;

    /// <summary>Vanilla SpecialSeedFeatures.ShouldDropExtraWood.</summary>
    public static bool ShouldDropExtraWood(bool tenthAnniversary, bool drunk,
        bool remix, bool notTheBees) =>
        tenthAnniversary && drunk && !remix && !notTheBees;

    /// <summary>Vanilla bottom-root 1/2 acorn roll for acorn-dropping tree types.</summary>
    public static bool ShouldDropAcorn(TreeKind kind, int roll2) =>
        TreeTypeDropsAcorns(kind) && roll2 == 0;

    /// <summary>Vanilla KillTile_GetItemDrops case 323: TenthAnniversary adds Next(2,5).</summary>
    public static int PalmTenthAnniversaryExtra(int roll0To2) => 2 + roll0To2 % 3;
}
