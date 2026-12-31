using System.Collections.Generic;
using GdUnit4;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-TRACK-ECHO-COATING-VARIANTS: appended echo-coated aliases for all 3 track
/// types x 2 axes x 36 frames resolve back to the track block/frame and keep model
/// append-only ordering.
/// </summary>
[TestSuite]
public partial class TrackEchoCoatingTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TrackFrameModelsHaveEchoCoatedVariantsResolvingToSameTrackState()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        var coatedIds = new HashSet<int>();
        int count = 0;
        foreach (string trackId in new[] { "MinecartTrack", "PressureTrack", "BoosterTrack" })
        {
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                for (int frame = 0; frame < 36; frame++)
                {
                    int baseModel = Blocks.TrackFrameModel(trackId, alongZ, frame);
                    AssertInt(baseModel).OverrideFailureMessage($"{trackId} {axis} f{frame} base").IsGreater(0);
                    int coated = Blocks.CoatedModel(baseModel);
                    AssertInt(coated).OverrideFailureMessage($"{trackId} {axis} f{frame} coated").IsGreater(0);
                    AssertInt(coated).IsGreater(baseModel);
                    AssertBool(coatedIds.Add(coated)).OverrideFailureMessage(
                        $"duplicate coated model {coated} for {trackId} {axis} f{frame}").IsTrue();
                    AssertBool(Blocks.IsCoatedModel(coated)).IsTrue();
                    AssertInt(Blocks.BaseModel(coated)).IsEqual(baseModel);
                    AssertString(Blocks.Id(coated)).IsEqual(trackId);
                    AssertBool(Blocks.IsTrackModel(coated)).IsTrue();
                    AssertBool(Blocks.TryGetTrackFrameInfo(coated, out string decodedId,
                        out bool decodedZ, out int decodedFrame)).IsTrue();
                    AssertString(decodedId).IsEqual(trackId);
                    AssertBool(decodedZ).IsEqual(alongZ);
                    AssertInt(decodedFrame).IsEqual(frame);
                    AssertInt(Blocks.TrackFrameOf(coated)).IsEqual(frame);
                    count++;
                }
            }
        }
        AssertInt(count).IsEqual(3 * 2 * 36);
        AssertInt(coatedIds.Count).IsEqual(3 * 2 * 36);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PairedTrackFrameModelsHaveEchoCoatedVariantsResolvingToBothLayers()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        int count = 0;
        foreach (var pair in MinecartTrackRules.PairedBackFrames)
        {
            string trackId = MinecartTrackRules.BlockIdForTrackType(pair.TrackType)!;
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                int baseModel = Blocks.TrackPairedFrameModel(trackId, alongZ, pair.FrontFrame, pair.BackFrame);
                AssertInt(baseModel).IsGreater(0);
                int coated = Blocks.CoatedModel(baseModel);
                AssertInt(coated).IsGreater(baseModel);
                AssertBool(Blocks.IsCoatedModel(coated)).IsTrue();
                AssertInt(Blocks.BaseModel(coated)).IsEqual(baseModel);
                AssertString(Blocks.Id(coated)).IsEqual(trackId);
                AssertBool(Blocks.TryGetTrackFrameInfo(coated, out string decodedId, out bool decodedZ,
                    out int decodedFront, out int decodedBack)).IsTrue();
                AssertString(decodedId).IsEqual(trackId);
                AssertBool(decodedZ).IsEqual(alongZ);
                AssertInt(decodedFront).IsEqual(pair.FrontFrame);
                AssertInt(decodedBack).IsEqual(pair.BackFrame);
                count++;
            }
        }
        AssertInt(count).IsEqual(79 * 2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CornerPairedTrackModelsHaveEchoCoatedVariantsResolvingToCornerState()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        int count = 0;
        var coatedIds = new HashSet<int>();
        foreach (var pair in MinecartTrackRules.PairedBackFrames)
        {
            string trackId = MinecartTrackRules.BlockIdForTrackType(pair.TrackType)!;
            foreach (int mask in MinecartTrackRules.CornerMasks)
            {
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    int baseModel = Blocks.TrackCornerPairedModel(trackId, alongZ, mask,
                        pair.FrontFrame, pair.BackFrame);
                    AssertInt(baseModel).IsGreater(0);
                    int coated = Blocks.CoatedModel(baseModel);
                    AssertInt(coated).IsGreater(baseModel);
                    AssertBool(coatedIds.Add(coated)).IsTrue();
                    AssertBool(Blocks.IsCoatedModel(coated)).IsTrue();
                    AssertInt(Blocks.BaseModel(coated)).IsEqual(baseModel);
                    AssertString(Blocks.Id(coated)).IsEqual(trackId);
                    AssertBool(Blocks.TryGetTrackCornerInfo(coated, out string decodedId,
                        out bool decodedZ, out int decodedMask, out int decodedFront,
                        out int decodedBack)).IsTrue();
                    AssertString(decodedId).IsEqual(trackId);
                    AssertBool(decodedZ).IsEqual(alongZ);
                    AssertInt(decodedMask).IsEqual(mask);
                    AssertInt(decodedFront).IsEqual(pair.FrontFrame);
                    AssertInt(decodedBack).IsEqual(pair.BackFrame);
                    count++;
                }
            }
        }
        AssertInt(count).IsEqual(79 * 9 * 2);
    }
}
