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
        _ => TreeKind.None,
    };

    public static TreeKind ResolveTreeKind(string? trunkBlockId, int groundTileId)
    {
        TreeKind kind = KindForGroundTile(groundTileId);
        return kind != TreeKind.None ? kind : KindForTrunkBlock(trunkBlockId);
    }

    /// <summary>Vanilla WorldGen.TreeTypeDropsAcorns.</summary>
    public static bool TreeTypeDropsAcorns(TreeKind kind) =>
        kind is not (TreeKind.None or TreeKind.Mushroom or TreeKind.Jungle);

    /// <summary>Vanilla KillTile_GetTreeDrops wood item per tree type (palms use ground type).</summary>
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
        _ => null,
    };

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
