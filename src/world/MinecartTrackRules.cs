using System;
using System.Collections.Generic;

namespace Terraria3D.world;

/// <summary>3D track orientation: vanilla left/right maps to -X/+X or -Z/+Z.</summary>
public enum TrackAxis
{
    X = 0,
    Z = 1,
}

/// <summary>
/// Vanilla 1.4.6.2 Minecart 36-frame track state and FrameTrack algorithm.
/// Frame IDs, connection masks, track types (normal/pressure/booster) and
/// boost directions come from generated VanillaTrackFrames tables.
/// </summary>
public static class MinecartTrackRules
{
    public const int FrameCount = VanillaTrackFrames.FrameCount;
    public const int NormalTrackType = 0;
    public const int PressureTrackType = 1;
    public const int BoosterTrackType = 2;
    public const int FirstPressureFrame = 20;
    public const int FirstLeftBoostFrame = 31;
    public const int FirstRightBoostFrame = 30;
    public const int LegacyMaskCount = 16;

    public readonly record struct FrameTrackResult(int FrontFrame, int BackFrame, bool Changed);

    /// <summary>A reachable vanilla paired FrontTrack/BackTrack state for one rail family.</summary>
    public readonly record struct PairedBackFrame(int TrackType, int FrontFrame, int BackFrame);

    private static readonly int[][] SwitchOptions = BuildSwitchOptions();

    /// <summary>
    /// Sorted set of every paired (Front, Back) state reachable through vanilla FrameTrack
    /// placement, neighbor re-framing and hammer pound cycles. Used for append-only paired
    /// voxel models and deterministic model encoding.
    /// </summary>
    public static readonly PairedBackFrame[] PairedBackFrames = BuildReachableBackPairs();

    /// <summary>
    /// Legacy 4-bit connectivity masks that hold at least one X connection (bits 1/2)
    /// and one Z connection (bits 4/8). These are the 3D X/Z corner/junction masks.
    /// </summary>
    public static readonly int[] CornerMasks = BuildCornerMasks();

    private static int[] BuildCornerMasks()
    {
        var result = new List<int>(9);
        for (int mask = 1; mask < 16; mask++)
            if ((mask & 0x3) != 0 && (mask & 0xC) != 0)
                result.Add(mask);
        return result.ToArray();
    }

    private static readonly HashSet<long> PairedBackKeys = BuildPairedBackKeys(PairedBackFrames);

    public static bool IsPairedBackReachable(int trackType, int front, int back) =>
        back >= 0 && PairedBackKeys.Contains(PairedBackKey(trackType, front, back));

    private static long PairedBackKey(int trackType, int front, int back) =>
        ((long)trackType << 32) | ((long)(front & 0xFFFF) << 16) | (uint)(back & 0xFFFF);

    private static HashSet<long> BuildPairedBackKeys(PairedBackFrame[] frames)
    {
        var keys = new HashSet<long>();
        foreach (var frame in frames)
            keys.Add(PairedBackKey(frame.TrackType, frame.FrontFrame, frame.BackFrame));
        return keys;
    }

    private static PairedBackFrame[] BuildReachableBackPairs()
    {
        var pairs = new HashSet<(int Type, int Front, int Back)>();
        for (int trackType = 0; trackType <= BoosterTrackType; trackType++)
        {
            int initial = InitialFrameForTrackType(trackType);
            var seen = new HashSet<(int Mask, int Front, int Back)>();
            var queue = new Queue<(int Mask, int Front, int Back)>();
            for (int mask = 0; mask < 64; mask++)
            {
                FrameTrack(mask, initial, -1, trackType, pound: false, out var seed);
                if (seen.Add((mask, seed.FrontFrame, seed.BackFrame)))
                    queue.Enqueue((mask, seed.FrontFrame, seed.BackFrame));
            }
            while (queue.Count > 0)
            {
                var state = queue.Dequeue();
                if (state.Back >= 0)
                    pairs.Add((trackType, state.Front, state.Back));
                FrameTrack(state.Mask, state.Front, state.Back, trackType, pound: true, out var hammered);
                if (seen.Add((state.Mask, hammered.FrontFrame, hammered.BackFrame)))
                    queue.Enqueue((state.Mask, hammered.FrontFrame, hammered.BackFrame));
                for (int neighborMask = 0; neighborMask < 64; neighborMask++)
                {
                    FrameTrack(neighborMask, state.Front, state.Back, trackType, pound: false, out var reframed);
                    if (seen.Add((neighborMask, reframed.FrontFrame, reframed.BackFrame)))
                        queue.Enqueue((neighborMask, reframed.FrontFrame, reframed.BackFrame));
                }
            }
        }
        var ordered = new List<(int Type, int Front, int Back)>(pairs);
        ordered.Sort((a, b) =>
        {
            int c = a.Type.CompareTo(b.Type);
            if (c != 0) return c;
            c = a.Front.CompareTo(b.Front);
            return c != 0 ? c : a.Back.CompareTo(b.Back);
        });
        var result = new PairedBackFrame[ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
            result[i] = new PairedBackFrame(ordered[i].Type, ordered[i].Front, ordered[i].Back);
        return result;
    }

    public static int TrackTypeForBlockId(string? blockId) => blockId switch
    {
        "MinecartTrack" => NormalTrackType,
        "PressureTrack" => PressureTrackType,
        "BoosterTrack" => BoosterTrackType,
        _ => -1,
    };

    public static string? BlockIdForTrackType(int trackType) => trackType switch
    {
        NormalTrackType => "MinecartTrack",
        PressureTrackType => "PressureTrack",
        BoosterTrackType => "BoosterTrack",
        _ => null,
    };

    /// <summary>Vanilla Minecart.PlaceTrack initial FrontTrack value (before FrameTrack).</summary>
    public static int InitialFrameForTrackType(int trackType) => trackType switch
    {
        PressureTrackType => FirstPressureFrame,
        // 3D placement has no 2D left/right click side; default to the right-facing
        // booster frame (vanilla PlaceTrack style 3) so existing rightward cart movement
        // keeps its boost direction; hammering cycles to the left-facing frame.
        BoosterTrackType => FirstRightBoostFrame,
        _ => -1,
    };

    public static int LeftConnection(int frame) =>
        frame >= 0 && frame < FrameCount ? VanillaTrackFrames.LeftConnection[frame] : -1;

    public static int RightConnection(int frame) =>
        frame >= 0 && frame < FrameCount ? VanillaTrackFrames.RightConnection[frame] : -1;

    public static int TrackTypeOfFrame(int frame) =>
        frame >= 0 && frame < FrameCount ? VanillaTrackFrames.TrackType[frame] : 0;

    public static bool BoostLeftOfFrame(int frame) =>
        frame >= 0 && frame < FrameCount && VanillaTrackFrames.BoostLeft[frame];

    // Rail surface height mapping shared with BlockPalette.BuildTrackFrameMesh:
    // vanilla TileHeight pixel offsets are centered on the flat 6px value, with
    // 16px = one 3D voxel block (0.5 world units).
    public const float RailBaseY = 0.14f;
    public const int FlatRailPixels = 6;

    public static float RailHeightForPixels(int pixels) =>
        RailBaseY + (FlatRailPixels - pixels) / 16f;

    public static float BoundaryRailHeight(int connection) => RailHeightForPixels(connection switch
    {
        0 => 0,
        1 => FlatRailPixels,
        2 => 16,
        _ => FlatRailPixels,
    });

    /// <summary>
    /// Piecewise linear rail height within a cell along the track axis (s in 0..1)
    /// from vanilla Minecart._tileHeight and Left/RightConnection boundary values.
    /// Matches BlockPalette.BuildTrackFrameMesh geometry exactly.
    /// </summary>
    public static bool TryFrameRailHeightAt(int frame, float s, out float height)
    {
        height = 0f;
        if (frame < 0 || frame >= FrameCount) return false;
        var points = new List<(float S, float Y)>(10);
        int leftConn = LeftConnection(frame);
        int rightConn = RightConnection(frame);
        if (leftConn >= 0) points.Add((0f, BoundaryRailHeight(leftConn)));
        int[] pixels = VanillaTrackFrames.TileHeight[frame];
        for (int i = 0; i < 8; i++)
        {
            if (pixels[i] < 0) continue;
            points.Add(((i + 0.5f) / 8f, RailHeightForPixels(pixels[i])));
        }
        if (rightConn >= 0) points.Add((1f, BoundaryRailHeight(rightConn)));
        if (points.Count == 0) return false;
        s = Math.Clamp(s, 0f, 1f);
        if (s <= points[0].S)
        {
            height = points[0].Y;
            return true;
        }
        for (int i = 1; i < points.Count; i++)
        {
            if (s > points[i].S) continue;
            float span = points[i].S - points[i - 1].S;
            float t = span <= 0.0001f ? 0f : (s - points[i - 1].S) / span;
            height = points[i - 1].Y + (points[i].Y - points[i - 1].Y) * t;
            return true;
        }
        height = points[^1].Y;
        return true;
    }

    /// <summary>
    /// Vanilla negative TileHeight end markers at the boundary the cart is approaching.
    /// positiveDirection means +X/+Z (vanilla right). Returns the marker value
    /// (-1 bumper, -2 bouncy, -3 ramp, -4 open end) and the s threshold (0..1) where
    /// the marker run begins along the track axis.
    /// </summary>
    public static bool TryGetApproachEndMarker(int frame, bool positiveDirection,
        out int marker, out float thresholdS)
    {
        marker = 0;
        thresholdS = 0f;
        if (frame < 0 || frame >= FrameCount) return false;
        int[] heights = VanillaTrackFrames.TileHeight[frame];
        if (positiveDirection)
        {
            int end = heights[7];
            if (end >= 0) return false;
            int first = 7;
            while (first > 0 && heights[first - 1] == end) first--;
            marker = end;
            thresholdS = first / 8f;
            return marker is -1 or -2 or -3 or -4;
        }
        else
        {
            int end = heights[0];
            if (end >= 0) return false;
            int last = 0;
            while (last < 7 && heights[last + 1] == end) last++;
            marker = end;
            thresholdS = (last + 1) / 8f;
            return marker is -1 or -2 or -3 or -4;
        }
    }

    public static int[]? SwitchOptionsForMask(int mask) =>
        mask >= 0 && mask < 64 ? SwitchOptions[mask] : null;

    /// <summary>
    /// Vanilla GetNearbyTilesSetLookupIndex bit for a horizontal side and vertical offset:
    /// left/up=bit0, left/mid=bit1, left/down=bit2, right/up=bit3, right/mid=bit4,
    /// right/down=bit5. 3D Y-up maps vanilla screen-up (j-1) to +Y.
    /// </summary>
    public static int NeighborMaskBit(bool right, int deltaY)
    {
        int row = deltaY > 0 ? 0 : deltaY == 0 ? 1 : 2;
        return 1 << (row + (right ? 3 : 0));
    }

    private static int ConnectionBits(int frame)
    {
        int bits = 0;
        bits |= VanillaTrackFrames.LeftConnection[frame] switch
        {
            0 => 1,
            1 => 2,
            2 => 4,
            _ => 0,
        };
        bits |= VanillaTrackFrames.RightConnection[frame] switch
        {
            0 => 8,
            1 => 16,
            2 => 32,
            _ => 0,
        };
        return bits;
    }

    private static int[][] BuildSwitchOptions()
    {
        var result = new int[64][];
        for (int mask = 0; mask < 64; mask++)
        {
            int count = 0;
            for (int bit = 0; bit < 6; bit++)
                if ((mask & (1 << bit)) != 0) count++;
            var frames = new List<int>(36);
            for (int frame = 0; frame < FrameCount; frame++)
            {
                int bits = ConnectionBits(frame);
                bool allowed = count < 2
                    ? mask == bits
                    : bits != 0 && (mask & bits) == bits;
                if (allowed) frames.Add(frame);
            }
            result[mask] = frames.ToArray();
        }
        return result;
    }

    /// <summary>
    /// Exact port of vanilla Minecart.FrameTrack(neighborMask, currentFront, currentBack,
    /// trackType, pound). Returns the vanilla bool while always exposing the resulting
    /// frame pair in <paramref name="result"/> (for array == null non-pound vanilla still
    /// resets to FrontTrack(0)/BackTrack(-1) while returning false).
    /// </summary>
    public static bool FrameTrack(int neighborMask, int currentFront, int currentBack,
        int trackType, bool pound, out FrameTrackResult result)
    {
        result = new FrameTrackResult(currentFront, currentBack, false);
        if (neighborMask < 0 || neighborMask >= 64 || trackType < 0 || trackType > BoosterTrackType)
            return false;
        int[] array = SwitchOptions[neighborMask];
        if (array.Length == 0)
        {
            if (pound) return false;
            result = new FrameTrackResult(0, -1, currentFront != 0 || currentBack != -1);
            return false;
        }

        int num4 = -1;
        int num5 = -1;
        if (!pound)
        {
            int num6 = -1;
            int num7 = -1;
            bool flag = false;
            for (int k = 0; k < array.Length; k++)
            {
                int frame = array[k];
                if (currentBack == frame) num5 = k;
                if (VanillaTrackFrames.TrackType[frame] != trackType) continue;
                if (VanillaTrackFrames.LeftConnection[frame] == -1 ||
                    VanillaTrackFrames.RightConnection[frame] == -1)
                {
                    if (currentFront == frame)
                    {
                        num4 = k;
                        flag = true;
                    }
                    if (num6 == -1) num6 = k;
                }
                else
                {
                    if (currentFront == frame)
                    {
                        num4 = k;
                        flag = false;
                    }
                    if (num7 == -1) num7 = k;
                }
            }
            if (num7 != -1)
            {
                if (num4 == -1 || flag) num4 = num7;
            }
            else
            {
                if (num4 == -1)
                {
                    if (trackType is BoosterTrackType or PressureTrackType)
                        return false;
                    num4 = num6;
                }
                num5 = -1;
            }
        }
        else
        {
            for (int l = 0; l < array.Length; l++)
            {
                int frame = array[l];
                if (currentFront == frame) num4 = l;
                if (currentBack == frame) num5 = l;
            }
            int num9 = 0;
            int num10 = 0;
            for (int m = 0; m < array.Length; m++)
            {
                int frame = array[m];
                if (VanillaTrackFrames.TrackType[frame] != trackType) continue;
                if (VanillaTrackFrames.LeftConnection[frame] == -1 ||
                    VanillaTrackFrames.RightConnection[frame] == -1)
                    num10++;
                else
                    num9++;
            }
            if (num9 < 2 && num10 < 2)
                return false;
            if (num4 < 0)
                return false;
            bool flag2 = num9 == 0;
            bool flag3 = false;
            if (!flag2)
            {
                while (!flag3)
                {
                    num5++;
                    if (num5 >= array.Length)
                    {
                        num5 = -1;
                        break;
                    }
                    int frame5 = array[num5];
                    int frame4 = array[num4];
                    if ((VanillaTrackFrames.LeftConnection[frame5] != VanillaTrackFrames.LeftConnection[frame4] ||
                         VanillaTrackFrames.RightConnection[frame5] != VanillaTrackFrames.RightConnection[frame4]) &&
                        VanillaTrackFrames.TrackType[frame5] == trackType &&
                        VanillaTrackFrames.LeftConnection[frame5] != -1 &&
                        VanillaTrackFrames.RightConnection[frame5] != -1)
                        flag3 = true;
                }
            }
            if (!flag3)
            {
                do
                {
                    num4++;
                    if (num4 >= array.Length)
                    {
                        num4 = -1;
                        do
                        {
                            num4++;
                        } while (VanillaTrackFrames.TrackType[array[num4]] != trackType ||
                                 (VanillaTrackFrames.LeftConnection[array[num4]] == -1 ||
                                  VanillaTrackFrames.RightConnection[array[num4]] == -1) != flag2);
                        break;
                    }
                } while (VanillaTrackFrames.TrackType[array[num4]] != trackType ||
                         (VanillaTrackFrames.LeftConnection[array[num4]] == -1 ||
                          VanillaTrackFrames.RightConnection[array[num4]] == -1) != flag2);
            }
        }

        int front;
        if (num4 == -1) front = 0;
        else if (num4 == -2) front = FirstPressureFrame;
        else front = array[num4];
        int back = num5 == -1 ? -1 : array[num5];
        result = new FrameTrackResult(front, back, front != currentFront || back != currentBack);
        return true;
    }
}
