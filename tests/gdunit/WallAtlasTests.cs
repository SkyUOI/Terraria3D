using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WALL-ATLAS-FRAMING: verifies the vanilla Framing.WallFrame lookup tables, large-frame
/// variants and animation frame clocks replicated by WallAtlas, plus the sheet sizes of the
/// imported vanilla wall textures that those rules index into.
/// </summary>
[TestSuite]
public partial class WallAtlasTests
{
    private static void AssertCell((int Column, int Row) actual, int column, int row) =>
        AssertBool(actual.Column == column && actual.Row == row)
            .OverrideFailureMessage($"Expected frame ({column},{row}), got ({actual.Column},{actual.Row})")
            .IsTrue();

    [TestCase]
    public void WallAtlasFramingTablesMatchVanilla()
    {
        // Masks are Up=1, Left=2, Right=4, Down=8; each row has four variants.
        AssertCell(WallAtlas.FrameCellForMask(0, 0), 9, 3);
        AssertCell(WallAtlas.FrameCellForMask(1, 0), 6, 3);
        AssertCell(WallAtlas.FrameCellForMask(2, 0), 12, 0);
        AssertCell(WallAtlas.FrameCellForMask(13, 0), 0, 0);
        AssertCell(WallAtlas.FrameCellForMask(14, 0), 1, 0);
        AssertCell(WallAtlas.FrameCellForMask(0, 3), 6, 6);
        AssertCell(WallAtlas.FrameCellForMask(2, 3), 12, 5);

        // All-neighbor masks 15..19 pick the vanilla center variation pattern.
        AssertInt(WallAtlas.CenterVariant(0, 0)).IsEqual(2);
        AssertInt(WallAtlas.CenterVariant(1, 1)).IsEqual(1);
        AssertInt(WallAtlas.CenterVariant(2, 2)).IsEqual(0);
        AssertCell(WallAtlas.FrameCell(15, 0, 0, 0), 6, 2);
        AssertCell(WallAtlas.FrameCell(15, 0, 1, 1), 6, 1);
        AssertCell(WallAtlas.FrameCell(15, 0, 2, 2), 1, 1);
        AssertCell(WallAtlas.FrameCell(15, 2, 0, 0), 8, 2);

        // Large-frame walls use the phlebas / lazure variation tables instead of a seed.
        AssertInt(WallAtlas.LargeFrame(1)).IsEqual(0);
        AssertInt(WallAtlas.LargeFrame(179)).IsEqual(1);
        AssertInt(WallAtlas.LargeFrame(146)).IsEqual(1);
        AssertInt(WallAtlas.LargeFrame(354)).IsEqual(1);
        AssertInt(WallAtlas.LargeFrame(185)).IsEqual(2);
        AssertInt(WallAtlas.LargeFrame(224)).IsEqual(2);
        AssertInt(WallAtlas.LargeFrame(323)).IsEqual(2);
        AssertInt(WallAtlas.LargeFrame(366)).IsEqual(2);
        AssertInt(WallAtlas.Variation(146, 0, 0, 99)).IsEqual(1);
        AssertInt(WallAtlas.Variation(146, 1, 0, 99)).IsEqual(3);
        AssertInt(WallAtlas.Variation(146, 0, 1, 99)).IsEqual(0);
        AssertInt(WallAtlas.Variation(224, 0, 0, 99)).IsEqual(0);
        AssertInt(WallAtlas.Variation(224, 0, 1, 99)).IsEqual(2);
        AssertInt(WallAtlas.Variation(224, 1, 0, 99)).IsEqual(1);
        AssertInt(WallAtlas.Variation(224, 1, 1, 99)).IsEqual(3);
        for (int seed = 0; seed < 9; seed++)
            AssertInt(WallAtlas.Variation(1, 0, 0, seed)).IsEqual(seed % 3);

        // Every lookup cell resolves inside the 13-column sheet and the tallest 7-row sheet.
        for (int mask = 0; mask < 16; mask++)
            for (int variant = 0; variant < 4; variant++)
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        var (column, row) = WallAtlas.FrameCell(mask, variant, i, j);
                        AssertBool(column >= 0 && column <= 12)
                            .OverrideFailureMessage($"Column {column} out of range for mask {mask} variant {variant}").IsTrue();
                        AssertBool(row >= 0 && row <= 6)
                            .OverrideFailureMessage($"Row {row} out of range for mask {mask} variant {variant}").IsTrue();
                    }

        // Vanilla 60 Hz animation clocks and frame counts.
        AssertBool(WallAtlas.IsAnimated(136)).IsTrue();
        AssertBool(WallAtlas.IsAnimated(242)).IsTrue();
        AssertBool(WallAtlas.IsAnimated(144)).IsTrue();
        AssertBool(WallAtlas.IsAnimated(321)).IsFalse();
        AssertBool(WallAtlas.IsTranslucent(21)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(73)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(93)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(168)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(227)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(241)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(318)).IsTrue();
        AssertBool(WallAtlas.IsTranslucent(1)).IsFalse();
        AssertBool(WallAtlas.IsTranslucent(144)).IsFalse();
        AssertInt(WallAtlas.AnimationFrame(136, 0, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(136, 4, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(136, 5, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(136, 35, 0, 0)).IsEqual(7);
        AssertInt(WallAtlas.AnimationFrame(136, 40, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(137, 9, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(137, 10, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(137, 80, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(225, 0, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(225, 5, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(225, 10, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(365, 7, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(365, 8, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(365, 64, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(144, 4, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(144, 5, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(144, 35, 0, 0)).IsEqual(7);
        AssertInt(WallAtlas.AnimationFrame(144, 40, 0, 0)).IsEqual(8);
        AssertInt(WallAtlas.AnimationFrame(144, 89, 0, 0)).IsEqual(8);
        AssertInt(WallAtlas.AnimationFrame(144, 90, 0, 0)).IsEqual(7);
        AssertInt(WallAtlas.AnimationFrame(144, 124, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(144, 125, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(144, 180, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(242, 0, 0, 0)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(242, 20, 0, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(242, 0, 1, 0)).IsEqual(1);
        AssertInt(WallAtlas.AnimationFrame(242, 0, 0, 1)).IsEqual(0);
        AssertInt(WallAtlas.AnimationFrame(242, 0, 2, 0)).IsEqual(2);
        AssertInt(WallAtlas.AnimationFrame(243, 100, 0, 1)).IsEqual(5);
        AssertInt(WallAtlas.AnimationFrame(321, 999, 0, 0)).IsEqual(0);

        // Vanilla WallID.Sets.BlendType (Main.wallBlend) groups for WallOutline seams.
        AssertInt(WallAtlas.BlendGroup(16)).IsEqual(2);
        AssertInt(WallAtlas.BlendGroup(1)).IsEqual(1);
        AssertInt(WallAtlas.BlendGroup(4)).IsEqual(4);
        AssertInt(WallAtlas.BlendGroup(66)).IsEqual(63);
        AssertInt(WallAtlas.BlendGroup(68)).IsEqual(63);
        AssertInt(WallAtlas.BlendGroup(7)).IsEqual(17);
        AssertInt(WallAtlas.BlendGroup(94)).IsEqual(17);
        AssertInt(WallAtlas.BlendGroup(95)).IsEqual(17);
        AssertInt(WallAtlas.BlendGroup(8)).IsEqual(18);
        AssertInt(WallAtlas.BlendGroup(9)).IsEqual(19);
        AssertInt(WallAtlas.BlendGroup(20)).IsEqual(14);
        AssertInt(WallAtlas.BlendGroup(244)).IsEqual(78);
        AssertInt(WallAtlas.BlendGroup(349)).IsEqual(1);
        AssertInt(WallAtlas.BlendGroup(999)).IsEqual(999);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WallAtlasTexturesMatchFrameGeometry()
    {
        Texture2D Load(int wallId)
        {
            string path = $"res://resources/images/Wall_{wallId}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            return GD.Load<Texture2D>(path);
        }

        foreach (int wallId in WallCatalog.WallIds.Values.Distinct())
            AssertBool(ResourceLoader.Exists($"res://resources/images/Wall_{wallId}.png")).IsTrue();

        AssertInt(Load(1).GetWidth()).IsEqual(468);
        AssertInt(Load(1).GetHeight()).IsEqual(180);
        AssertInt(Load(16).GetWidth()).IsEqual(468);
        AssertInt(Load(16).GetHeight()).IsEqual(180);
        AssertInt(Load(179).GetWidth()).IsEqual(468);
        AssertInt(Load(179).GetHeight()).IsEqual(252);
        AssertInt(Load(146).GetWidth()).IsEqual(468);
        AssertInt(Load(146).GetHeight()).IsEqual(360);
        AssertInt(Load(225).GetHeight()).IsEqual(360);

        var animated = new Dictionary<int, int>
        {
            [136] = 8,
            [137] = 8,
            [168] = 8,
            [169] = 8,
            [172] = 8,
            [226] = 8,
            [227] = 8,
            [242] = 8,
            [243] = 8,
            [347] = 8,
            [357] = 8,
            [365] = 8,
            [225] = 2,
            [144] = 9,
        };
        var mappedWallIds = WallCatalog.WallIds.Values.ToHashSet();
        foreach (var (wallId, frameCount) in animated)
        {
            AssertBool(mappedWallIds.Contains(wallId)).OverrideFailureMessage($"Wall {wallId} not in WallCatalog").IsTrue();
            Texture2D texture = Load(wallId);
            AssertInt(texture.GetWidth()).IsEqual(468);
            AssertInt(texture.GetHeight()).IsEqual(frameCount * 180);
            AssertBool(WallAtlas.IsAnimated(wallId)).IsTrue();
        }

        foreach (int largeWallId in new[] { 179, 146, 147, 167, 354, 185, 224, 274, 323, 324, 325, 326, 327, 328, 329, 330, 355, 358, 359, 362, 363, 366 })
        {
            if (!mappedWallIds.Contains(largeWallId)) continue;
            AssertInt(WallAtlas.LargeFrame(largeWallId)).IsNotEqual(0);
            AssertBool(Load(largeWallId).GetHeight() >= 252).OverrideFailureMessage($"Large-frame wall {largeWallId} needs 7 rows").IsTrue();
        }
    }
}
