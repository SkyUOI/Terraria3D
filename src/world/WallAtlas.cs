using System.Collections.Generic;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Terraria 1.4.8.5 wall sheet layout and Framing.WallFrame rules. Every Wall_&lt;n&gt;.png
/// is a 468-pixel-wide grid of 36x36 frames with a 32x32 drawable region at the frame origin,
/// stacked vertically per animation frame (180 pixels each). The 20 lookup rows below are
/// copied from vanilla Framing.Initialize and select border, corner, interior and large-frame
/// pieces from the first 13x5 frames; tall sheets add the "large frame" bottom rows.
/// </summary>
public static class WallAtlas
{
    public const int FrameSize = 36;
    public const int DrawSize = 32;
    public const int SheetWidth = 468;
    public const int SheetHeight = 180;
    public const int AnimationStride = 180;

    private static readonly HashSet<int> LargeFrames1 = [179, 146, 147, 167, 354];
    private static readonly HashSet<int> LargeFrames2 =
        [185, 224, 274, 323, 324, 325, 326, 327, 328, 329, 330, 355, 358, 359, 362, 363, 366];

    // Vanilla Framing.AddWallFrameLookup: each row holds four (X, Y) frame coordinates.
    private static readonly int[,] WallFrameLookup =
    {
        { 9, 3, 10, 3, 11, 3, 6, 6 },
        { 6, 3, 7, 3, 8, 3, 4, 6 },
        { 12, 0, 12, 1, 12, 2, 12, 5 },
        { 1, 4, 3, 4, 5, 4, 3, 6 },
        { 9, 0, 9, 1, 9, 2, 9, 5 },
        { 0, 4, 2, 4, 4, 4, 2, 6 },
        { 6, 4, 7, 4, 8, 4, 5, 6 },
        { 1, 2, 2, 2, 3, 2, 3, 5 },
        { 6, 0, 7, 0, 8, 0, 6, 5 },
        { 5, 0, 5, 1, 5, 2, 5, 5 },
        { 1, 3, 3, 3, 5, 3, 1, 6 },
        { 4, 0, 4, 1, 4, 2, 4, 5 },
        { 0, 3, 2, 3, 4, 3, 0, 6 },
        { 0, 0, 0, 1, 0, 2, 0, 5 },
        { 1, 0, 2, 0, 3, 0, 1, 5 },
        { 1, 1, 2, 1, 3, 1, 2, 5 },
        { 6, 1, 7, 1, 8, 1, 7, 5 },
        { 6, 2, 7, 2, 8, 2, 8, 5 },
        { 10, 0, 10, 1, 10, 2, 10, 5 },
        { 11, 0, 11, 1, 11, 2, 11, 5 },
    };

    // Vanilla Framing.centerWallFrameLookup[i % 3, j % 3].
    private static readonly int[,] CenterLookup =
    {
        { 2, 0, 0 },
        { 0, 1, 4 },
        { 0, 3, 0 },
    };

    // Vanilla Framing.phlebasTileFrameNumberLookup[j % 4, i % 3].
    private static readonly int[,] PhlebasLookup =
    {
        { 2, 4, 2 },
        { 1, 3, 1 },
        { 2, 2, 4 },
        { 1, 1, 3 },
    };

    // Vanilla Framing.lazureTileFrameNumberLookup[i % 2, j % 2].
    private static readonly int[,] LazureLookup =
    {
        { 1, 3 },
        { 2, 4 },
    };

    private enum WallAnimation
    {
        None,
        Waterfall,
        Lavafall,
        ArcaneRune,
        Confetti,
        Honeyfall,
        Cog,
        Sandfall,
        Snowfall,
        StarryGlass,
        ShimmerFall,
        Jellyfish,
        WaterBlock,
    }

    public static bool IsAnimated(int wallType) => AnimationFor(wallType) != WallAnimation.None;

    /// <summary>Wall sheets with authored partial alpha (glass, cloud, confetti, echo walls).</summary>
    public static bool IsTranslucent(int wallType) =>
        wallType is 21 or 73 or 93 or 168 or 227 or 241 or 318;

    /// <summary>Vanilla Main.wallLargeFrames[wallType]: 0 none, 1 phlebas, 2 lazure.</summary>
    public static int LargeFrame(int wallType) =>
        LargeFrames1.Contains(wallType) ? 1 : LargeFrames2.Contains(wallType) ? 2 : 0;

    public static int PositiveMod(int value, int modulus)
    {
        int result = value % modulus;
        return result < 0 ? result + modulus : result;
    }

    public static int CenterVariant(int i, int j) =>
        CenterLookup[PositiveMod(i, 3), PositiveMod(j, 3)];

    /// <summary>
    /// Pick the 0..3 wall frame variant. Vanilla persists a random 0..2 variant per tile;
    /// this project derives it deterministically from the cell and only uses the phlebas /
    /// lazure formulas for walls flagged in Main.wallLargeFrames.
    /// </summary>
    public static int Variation(int wallType, int i, int j, int seed) => LargeFrame(wallType) switch
    {
        1 => PhlebasLookup[PositiveMod(j, 4), PositiveMod(i, 3)] - 1,
        2 => LazureLookup[PositiveMod(i, 2), PositiveMod(j, 2)] - 1,
        _ => PositiveMod(seed, 3),
    };

    /// <summary>
    /// Resolve the vanilla sheet cell for a wall face. <paramref name="mask"/> bits are
    /// Up=1, Left=2, Right=4, Down=8 matching Framing.WallFrame. When all four neighbors are
    /// present the center variation table adds a deterministic pattern (lookups 15..19).
    /// </summary>
    public static (int Column, int Row) FrameCell(int mask, int variant, int i, int j)
    {
        int lookup = mask & 15;
        if (lookup == 15)
            lookup += CenterVariant(i, j);
        int index = PositiveMod(variant, 4) * 2;
        return (WallFrameLookup[lookup, index], WallFrameLookup[lookup, index + 1]);
    }

    public static (int Column, int Row) FrameCellForMask(int mask, int variant) =>
        FrameCell(mask, variant, 0, 0);

    /// <summary>
    /// Closed-form equivalent of Main.DoUpdate_AnimateWalls. The game updates these counters
    /// once per 60 Hz tick; animated sheets stack 180-pixel frames vertically.
    /// </summary>
    public static int AnimationFrame(int wallType, long tick, int i, int j)
    {
        if (tick < 0) tick = 0;
        return AnimationFor(wallType) switch
        {
            WallAnimation.Waterfall or WallAnimation.Jellyfish or WallAnimation.Confetti or
                WallAnimation.Snowfall => (int)(tick / 5 % 8),
            WallAnimation.Lavafall or WallAnimation.Honeyfall or WallAnimation.ShimmerFall or
                WallAnimation.Sandfall => (int)(tick / 10 % 8),
            WallAnimation.Cog => (int)(tick / 5 % 2),
            WallAnimation.WaterBlock => (int)(tick / 8 % 8),
            WallAnimation.StarryGlass => StarryGlassFrame(tick, i, j),
            WallAnimation.ArcaneRune => ArcaneRuneFrame(tick),
            _ => 0,
        };
    }

    private static int StarryGlassFrame(long tick, int i, int j)
    {
        const int cycle = 160;
        int counter = (int)(tick % cycle);
        int offset = PositiveMod(j * 11, cycle) + PositiveMod(i * 27, cycle);
        return PositiveMod(counter + offset, cycle) / 20;
    }

    private static int ArcaneRuneFrame(long tick)
    {
        int counter = (int)(tick % 181);
        if (counter < 40) return counter / 5;
        if (counter < 90) return 8;
        if (counter < 125) return 7 - (counter - 90) / 5;
        return 0;
    }

    private static WallAnimation AnimationFor(int wallType) => wallType switch
    {
        136 => WallAnimation.Waterfall,
        137 => WallAnimation.Lavafall,
        144 => WallAnimation.ArcaneRune,
        168 or 169 => WallAnimation.Confetti,
        172 => WallAnimation.Honeyfall,
        225 => WallAnimation.Cog,
        226 => WallAnimation.Sandfall,
        227 => WallAnimation.Snowfall,
        242 or 243 => WallAnimation.StarryGlass,
        347 => WallAnimation.ShimmerFall,
        357 => WallAnimation.Jellyfish,
        365 => WallAnimation.WaterBlock,
        _ => WallAnimation.None,
    };
}
