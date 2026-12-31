using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-MINECART-TRACK-FRAMES: vanilla 1.4.6.2 Minecart 36-frame tables and
/// exact FrameTrack placement/hammer cycling, plus appended voxel model IDs.
/// </summary>
[TestSuite]
public partial class MinecartTrackFrameTests
{
    private static MinecartTrackRules.FrameTrackResult Place(int mask, int type, int initial)
    {
        MinecartTrackRules.FrameTrack(mask, initial, -1, type, pound: false, out var result);
        return result;
    }

    [TestCase]
    public void VanillaTrackTablesAndSwitchOptionsMatchMinecartInitialize()
    {
        AssertInt(MinecartTrackRules.FrameCount).IsEqual(36);
        AssertInt(MinecartTrackRules.LeftConnection(0)).IsEqual(-1);
        AssertInt(MinecartTrackRules.RightConnection(0)).IsEqual(-1);
        AssertInt(MinecartTrackRules.LeftConnection(1)).IsEqual(1);
        AssertInt(MinecartTrackRules.RightConnection(1)).IsEqual(1);
        AssertInt(MinecartTrackRules.TrackTypeOfFrame(21)).IsEqual(1);
        AssertInt(MinecartTrackRules.TrackTypeOfFrame(31)).IsEqual(2);
        AssertBool(MinecartTrackRules.BoostLeftOfFrame(31)).IsTrue();
        AssertBool(MinecartTrackRules.BoostLeftOfFrame(30)).IsFalse();
        AssertInt(VanillaTrackFrames.TileHeight[0][0]).IsEqual(-4);
        AssertInt(VanillaTrackFrames.TileHeight[0][1]).IsEqual(6);
        AssertInt(VanillaTrackFrames.TileHeight[10][0]).IsEqual(14);
        AssertInt(VanillaTrackFrames.TileHeight[35][7]).IsEqual(0);

        AssertInt(MinecartTrackRules.NeighborMaskBit(false, 1)).IsEqual(1);
        AssertInt(MinecartTrackRules.NeighborMaskBit(false, 0)).IsEqual(2);
        AssertInt(MinecartTrackRules.NeighborMaskBit(false, -1)).IsEqual(4);
        AssertInt(MinecartTrackRules.NeighborMaskBit(true, 1)).IsEqual(8);
        AssertInt(MinecartTrackRules.NeighborMaskBit(true, 0)).IsEqual(16);
        AssertInt(MinecartTrackRules.NeighborMaskBit(true, -1)).IsEqual(32);

        AssertBool(MinecartTrackRules.SwitchOptionsForMask(0)!.SequenceEqual(new[] { 0, 20 })).IsTrue();
        AssertBool(MinecartTrackRules.SwitchOptionsForMask(2)!.SequenceEqual(new[] { 3, 15, 23, 25 })).IsTrue();
        AssertBool(MinecartTrackRules.SwitchOptionsForMask(16)!.SequenceEqual(new[] { 2, 14, 22, 24 })).IsTrue();
        AssertBool(MinecartTrackRules.SwitchOptionsForMask(18)!.SequenceEqual(
            new[] { 1, 2, 3, 14, 15, 21, 22, 23, 24, 25, 30, 31 })).IsTrue();
        AssertInt(MinecartTrackRules.InitialFrameForTrackType(0)).IsEqual(-1);
        AssertInt(MinecartTrackRules.InitialFrameForTrackType(1)).IsEqual(20);
        AssertInt(MinecartTrackRules.InitialFrameForTrackType(2)).IsEqual(30);
    }

    [TestCase]
    public void FrameTrackPlacementMatchesVanillaConnectionMasks()
    {
        AssertInt(Place(0, 0, -1).FrontFrame).IsEqual(0);
        AssertInt(Place(2, 0, -1).FrontFrame).IsEqual(3);
        AssertInt(Place(16, 0, -1).FrontFrame).IsEqual(2);
        AssertInt(Place(18, 0, -1).FrontFrame).IsEqual(1);
        AssertInt(Place(8, 0, -1).FrontFrame).IsEqual(13);
        AssertInt(Place(10, 0, -1).FrontFrame).IsEqual(6);
        AssertInt(Place(24, 0, -1).FrontFrame).IsEqual(2);

        AssertInt(Place(0, 1, 20).FrontFrame).IsEqual(20);
        AssertInt(Place(18, 1, 20).FrontFrame).IsEqual(21);
        AssertInt(Place(2, 1, 20).FrontFrame).IsEqual(20);
        AssertInt(Place(0, 2, 30).FrontFrame).IsEqual(30);
        AssertInt(Place(18, 2, 30).FrontFrame).IsEqual(30);
        AssertInt(Place(18, 2, 31).FrontFrame).IsEqual(31);
        AssertInt(Place(2, 2, 30).FrontFrame).IsEqual(30);
    }

    [TestCase]
    public void HammerPoundCyclesMatchVanillaFrameTrackSequences()
    {
        // Left-middle-only end mask: 3 -> 15 -> 25 -> 3.
        int front = 3;
        foreach (int expected in new[] { 15, 25, 3 })
        {
            AssertBool(MinecartTrackRules.FrameTrack(2, front, -1, 0, pound: true, out var result)).IsTrue();
            AssertInt(result.FrontFrame).OverrideFailureMessage("mask 2 hammer cycle").IsEqual(expected);
            AssertInt(result.BackFrame).IsEqual(-1);
            AssertBool(result.Changed).IsTrue();
            front = result.FrontFrame;
        }
        // Right-middle-only end mask: 2 -> 14 -> 24 -> 2.
        front = 2;
        foreach (int expected in new[] { 14, 24, 2 })
        {
            AssertBool(MinecartTrackRules.FrameTrack(16, front, -1, 0, pound: true, out var result)).IsTrue();
            AssertInt(result.FrontFrame).OverrideFailureMessage("mask 16 hammer cycle").IsEqual(expected);
            front = result.FrontFrame;
        }
        // Right-up-only mask: 13 -> 19 -> 29 -> 13.
        front = 13;
        foreach (int expected in new[] { 19, 29, 13 })
        {
            AssertBool(MinecartTrackRules.FrameTrack(8, front, -1, 0, pound: true, out var result)).IsTrue();
            AssertInt(result.FrontFrame).OverrideFailureMessage("mask 8 hammer cycle").IsEqual(expected);
            front = result.FrontFrame;
        }
        // Straight middle track has only one eligible normal frame; vanilla returns success unchanged.
        AssertBool(MinecartTrackRules.FrameTrack(18, 1, -1, 0, pound: true, out var straight)).IsTrue();
        AssertInt(straight.FrontFrame).IsEqual(1);
        AssertBool(straight.Changed).IsFalse();
        // Isolated track has no alternate frame; vanilla pounding returns false unchanged.
        AssertBool(MinecartTrackRules.FrameTrack(0, 0, -1, 0, pound: true, out var isolated)).IsFalse();
        AssertInt(isolated.FrontFrame).IsEqual(0);
        AssertBool(isolated.Changed).IsFalse();
        // Booster straight toggles its right/left boost direction frames 30 <-> 31.
        AssertBool(MinecartTrackRules.FrameTrack(18, 30, -1, 2, pound: true, out var boost)).IsTrue();
        AssertInt(boost.FrontFrame).IsEqual(31);
        AssertBool(MinecartTrackRules.BoostLeftOfFrame(boost.FrontFrame)).IsTrue();
        AssertBool(MinecartTrackRules.FrameTrack(18, 31, -1, 2, pound: true, out boost)).IsTrue();
        AssertInt(boost.FrontFrame).IsEqual(30);
        AssertBool(MinecartTrackRules.BoostLeftOfFrame(boost.FrontFrame)).IsFalse();
    }

    [TestCase]
    public void TrackHeightEndMarkersMatchVanillaBoundaryRuns()
    {
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(0, true, out int marker, out float at)).IsTrue();
        AssertInt(marker).IsEqual(-4);
        AssertFloat(at).IsEqualApprox(0.875f, 1e-4f);
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(0, false, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-4);
        AssertFloat(at).IsEqualApprox(0.125f, 1e-4f);

        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(10, true, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-1);
        AssertFloat(at).IsEqualApprox(0.25f, 1e-4f);
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(10, false, out _, out _)).IsFalse();

        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(24, false, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-2);
        AssertFloat(at).IsEqualApprox(0.75f, 1e-4f);
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(25, true, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-2);
        AssertFloat(at).IsEqualApprox(0.25f, 1e-4f);

        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(16, true, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-3);
        AssertFloat(at).IsEqualApprox(0.75f, 1e-4f);
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(17, false, out marker, out at)).IsTrue();
        AssertInt(marker).IsEqual(-3);
        AssertFloat(at).IsEqualApprox(0.25f, 1e-4f);
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(1, true, out _, out _)).IsFalse();
        AssertBool(MinecartTrackRules.TryGetApproachEndMarker(1, false, out _, out _)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AppendedTrackFrameModelsResolveBackToBlocksAndFrames()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        var ids = new System.Collections.Generic.HashSet<int>();
        foreach (string trackId in new[] { "MinecartTrack", "PressureTrack", "BoosterTrack" })
        {
            AssertInt(Blocks.TileId(trackId)).IsEqual(314);
            AssertString(Blocks.DropItemId(trackId)).IsEqual(trackId);
            AssertInt(Blocks.TrackModel(trackId, 0)).IsGreater(0);
            AssertInt(Blocks.TrackModel(trackId, 15)).IsGreater(0);
            AssertBool(Blocks.TryGetTrackFrameInfo(Blocks.Model(trackId), out _, out _, out _)).IsFalse();
            for (int frame = 0; frame < 36; frame++)
            {
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    int model = Blocks.TrackFrameModel(trackId, alongZ, frame);
                    AssertInt(model).OverrideFailureMessage($"{trackId} {axis} f{frame} model").IsGreater(0);
                    AssertBool(ids.Add(model)).OverrideFailureMessage($"duplicate track frame model {model}").IsTrue();
                    AssertString(Blocks.Id(model)).IsEqual(trackId);
                    AssertBool(Blocks.IsTrackModel(model)).IsTrue();
                    AssertBool(Blocks.TryGetTrackFrameInfo(model, out string decodedId, out bool decodedZ,
                        out int decodedFrame)).IsTrue();
                    AssertString(decodedId).IsEqual(trackId);
                    AssertBool(decodedZ).IsEqual(alongZ);
                    AssertInt(decodedFrame).IsEqual(frame);
                }
            }
        }
        AssertInt(ids.Count).IsEqual(3 * 2 * 36);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PairedBackTrackStatesHaveAppendedModelsAndEchoVariants()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        AssertInt(MinecartTrackRules.PairedBackFrames.Length).IsEqual(79);
        AssertBool(MinecartTrackRules.IsPairedBackReachable(0, 1, 4)).IsTrue();
        AssertBool(MinecartTrackRules.IsPairedBackReachable(0, 4, 1)).IsTrue();
        AssertBool(MinecartTrackRules.IsPairedBackReachable(2, 33, 30)).IsTrue();
        AssertBool(MinecartTrackRules.IsPairedBackReachable(1, 21, 21)).IsFalse();

        var ids = new System.Collections.Generic.HashSet<int>();
        foreach (var pair in MinecartTrackRules.PairedBackFrames)
        {
            string trackId = MinecartTrackRules.BlockIdForTrackType(pair.TrackType)!;
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                int model = Blocks.TrackPairedFrameModel(trackId, alongZ, pair.FrontFrame, pair.BackFrame);
                AssertInt(model).OverrideFailureMessage(
                    $"{trackId} {axis} paired {pair.FrontFrame}/{pair.BackFrame}").IsGreater(0);
                AssertBool(ids.Add(model)).OverrideFailureMessage($"duplicate paired model {model}").IsTrue();
                AssertString(Blocks.Id(model)).IsEqual(trackId);
                AssertBool(Blocks.IsTrackModel(model)).IsTrue();
                AssertBool(Blocks.TryGetTrackFrameInfo(model, out string decodedId, out bool decodedZ,
                    out int decodedFront, out int decodedBack)).IsTrue();
                AssertString(decodedId).IsEqual(trackId);
                AssertBool(decodedZ).IsEqual(alongZ);
                AssertInt(decodedFront).IsEqual(pair.FrontFrame);
                AssertInt(decodedBack).IsEqual(pair.BackFrame);
                AssertInt(Blocks.TrackFrameOf(model)).IsEqual(pair.FrontFrame);
                AssertInt(Blocks.TrackBackFrameOf(model)).IsEqual(pair.BackFrame);

                int coated = Blocks.CoatedModel(model);
                AssertInt(coated).IsGreater(model);
                AssertBool(Blocks.IsCoatedModel(coated)).IsTrue();
                AssertInt(Blocks.BaseModel(coated)).IsEqual(model);
                AssertBool(Blocks.TryGetTrackFrameInfo(coated, out _, out _, out int coatedFront,
                    out int coatedBack)).IsTrue();
                AssertInt(coatedFront).IsEqual(pair.FrontFrame);
                AssertInt(coatedBack).IsEqual(pair.BackFrame);
            }
        }
        AssertInt(ids.Count).IsEqual(79 * 2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CornerPairedTrackModelsPreserveMaskAxisAndFrontBack()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        AssertInt(MinecartTrackRules.CornerMasks.Length).IsEqual(9);
        int count = 0;
        var ids = new System.Collections.Generic.HashSet<int>();
        foreach (var pair in MinecartTrackRules.PairedBackFrames)
        {
            string trackId = MinecartTrackRules.BlockIdForTrackType(pair.TrackType)!;
            foreach (int mask in MinecartTrackRules.CornerMasks)
            {
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    int model = Blocks.TrackCornerPairedModel(trackId, alongZ, mask,
                        pair.FrontFrame, pair.BackFrame);
                    AssertInt(model).OverrideFailureMessage(
                        $"{trackId} corner m{mask} axis{axis} p{pair.FrontFrame}/{pair.BackFrame}").IsGreater(0);
                    AssertBool(ids.Add(model)).OverrideFailureMessage($"duplicate corner model {model}").IsTrue();
                    AssertString(Blocks.Id(model)).IsEqual(trackId);
                    AssertBool(Blocks.IsTrackModel(model)).IsTrue();
                    AssertBool(Blocks.IsTrackCornerPairedModel(model)).IsTrue();
                    AssertBool(Blocks.TryGetTrackFrameInfo(model, out _, out _, out _)).IsFalse();
                    AssertBool(Blocks.TryGetTrackCornerInfo(model, out string decodedId, out bool decodedZ,
                        out int decodedMask, out int decodedFront, out int decodedBack)).IsTrue();
                    AssertString(decodedId).IsEqual(trackId);
                    AssertBool(decodedZ).IsEqual(alongZ);
                    AssertInt(decodedMask).IsEqual(mask);
                    AssertInt(decodedFront).IsEqual(pair.FrontFrame);
                    AssertInt(decodedBack).IsEqual(pair.BackFrame);
                    AssertInt(Blocks.TrackCornerMaskOf(model)).IsEqual(mask);
                    AssertInt(Blocks.TrackFrameOf(model)).IsEqual(pair.FrontFrame);
                    AssertInt(Blocks.TrackBackFrameOf(model)).IsEqual(pair.BackFrame);
                    count++;
                }
            }
        }
        AssertInt(count).IsEqual(79 * 9 * 2);
    }
}
