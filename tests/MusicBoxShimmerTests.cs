using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// SHIMMER-MUSICBOX-TILE139-TRANSFORMS: vanilla ShimmerTransforms.GetTransformToItem
/// applies createTile == 139 (TileID.MusicBoxes) rules after the direct
/// ItemID.Sets.ShimmerTransformToItem table.
/// </summary>
[TestSuite]
public partial class MusicBoxShimmerTests
{
    private static void InitializeRegistries()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DirectMusicBoxTransformTakesPrecedence()
    {
        InitializeRegistries();
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBox", null)).IsEqual("MusicBoxSilence");
        AssertBool(ShimmerTransforms.CanShimmer("MusicBox", 1, null)).IsTrue();
        var resolved = ShimmerTransforms.Resolve("MusicBox", 1, null);
        AssertBool(resolved.Action == ShimmerAction.ChangeItem).IsTrue();
        AssertString(resolved.NewItemId).IsEqual("MusicBoxSilence");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RecordedMusicBoxesFollowVanillaTile139PlaceStyleRules()
    {
        InitializeRegistries();

        // Tile 139 placeStyle swaps: Queen Bee 89 <-> 90 and Torch God 96 <-> 97.
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBoxQueenBee", null))
            .IsEqual("MusicBoxQueenBeeAlt");
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBoxQueenBeeAlt", null))
            .IsEqual("MusicBoxQueenBee");
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBoxTorchGod", null))
            .IsEqual("MusicBoxTorchGodAlt");
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBoxTorchGodAlt", null))
            .IsEqual("MusicBoxTorchGod");
        // placeStyle 100 (MusicBoxSilence) and every other music box fall through to MusicBox.
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBoxSilence", null)).IsEqual("MusicBox");

        var specials = new HashSet<string>(StringComparer.Ordinal)
        {
            "MusicBoxQueenBee", "MusicBoxQueenBeeAlt", "MusicBoxTorchGod", "MusicBoxTorchGodAlt",
        };
        var recorded = MusicBoxRecording.CueItemMap.Values.Distinct(StringComparer.Ordinal).ToList();
        AssertInt(recorded.Count).IsEqual(100);
        foreach (string id in recorded)
        {
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing recorded box {id}").IsTrue();
            string expected = specials.Contains(id)
                ? id switch
                {
                    "MusicBoxQueenBee" => "MusicBoxQueenBeeAlt",
                    "MusicBoxQueenBeeAlt" => "MusicBoxQueenBee",
                    "MusicBoxTorchGod" => "MusicBoxTorchGodAlt",
                    _ => "MusicBoxTorchGod",
                }
                : "MusicBox";
            AssertString(ShimmerTransforms.GetDirectTarget(id, null))
                .OverrideFailureMessage($"{id} shimmer target").IsEqual(expected);
            AssertBool(ShimmerTransforms.CanShimmer(id, 1, null)).IsTrue();
            var resolved = ShimmerTransforms.Resolve(id, 1, null);
            AssertBool(resolved.Action == ShimmerAction.ChangeItem)
                .OverrideFailureMessage($"{id} action {resolved.Action} != ChangeItem").IsTrue();
            AssertString(resolved.NewItemId).IsEqual(expected);
        }

        // Non-music-box items keep their existing behavior.
        AssertString(ShimmerTransforms.GetDirectTarget("Torch", null)).IsEqual("ShimmerTorch");
        AssertString(ShimmerTransforms.GetDirectTarget("Gel", null)).IsEqual(string.Empty);
    }
}
