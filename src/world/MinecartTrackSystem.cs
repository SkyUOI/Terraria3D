using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// World-facing bridge between voxel minecart track models and the vanilla 36-frame
/// Minecart.FrameTrack state. A track's frame/axis is encoded in the appended
/// per-type frame voxel model, so existing voxel-edit persistence and network sync
/// remain the single source of truth without changing save fields.
/// </summary>
public static class MinecartTrackSystem
{
    public static int BuildMaskAlongAxis(VoxelTool tool, Vector3I cell, TrackAxis axis)
    {
        Vector3I left = axis == TrackAxis.X ? Vector3I.Left : Vector3I.Forward;
        Vector3I right = axis == TrackAxis.X ? Vector3I.Right : Vector3I.Back;
        int mask = 0;
        for (int dy = 1; dy >= -1; dy--)
        {
            var vertical = new Vector3I(0, dy, 0);
            if (IsTrackCell(tool, cell + left + vertical))
                mask |= MinecartTrackRules.NeighborMaskBit(false, dy);
            if (IsTrackCell(tool, cell + right + vertical))
                mask |= MinecartTrackRules.NeighborMaskBit(true, dy);
        }
        return mask;
    }

    public static bool IsTrackCell(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        return model > 0 && BlockPalette.IsTrackBlock(Blocks.Id(model));
    }

    private static bool HasTrackNeighborAt(VoxelTool tool, Vector3I cell, Vector3I dir)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            int model = (int)tool.GetVoxel(cell + dir + new Vector3I(0, dy, 0));
            if (model > 0 && BlockPalette.IsTrackBlock(Blocks.Id(model)))
                return true;
        }
        return false;
    }

    private static int LegacyConnectivityMask(VoxelTool tool, Vector3I cell)
    {
        int mask = 0;
        if (HasTrackNeighborAt(tool, cell, Vector3I.Right)) mask |= BlockPalette.TrackConnectPosX;
        if (HasTrackNeighborAt(tool, cell, Vector3I.Left)) mask |= BlockPalette.TrackConnectNegX;
        if (HasTrackNeighborAt(tool, cell, Vector3I.Back)) mask |= BlockPalette.TrackConnectPosZ;
        if (HasTrackNeighborAt(tool, cell, Vector3I.Forward)) mask |= BlockPalette.TrackConnectNegZ;
        return mask;
    }

    private static int PreserveEchoCoating(int currentModel, int nextBaseModel)
    {
        if (nextBaseModel <= 0) return 0;
        if (!Blocks.IsCoatedModel(currentModel)) return nextBaseModel;
        int coated = Blocks.CoatedModel(nextBaseModel);
        return coated > 0 ? coated : nextBaseModel;
    }

    private static int ModelForFrameState(string blockId, bool alongZ, int frontFrame, int backFrame)
    {
        if (backFrame >= 0)
        {
            int paired = Blocks.TrackPairedFrameModel(blockId, alongZ, frontFrame, backFrame);
            if (paired > 0) return paired;
        }
        return Blocks.TrackFrameModel(blockId, alongZ, frontFrame);
    }

    private static void SetTrackModel(Main? main, VoxelTool tool, Vector3I cell, int nextModel,
        bool recordEdits, bool notifyNetwork = true)
    {
        tool.SetVoxel(cell, (ulong)nextModel);
        main?.MossSystem?.NotifyBlockChanged(cell, nextModel);
        main?.Trees?.NotifyBlockChanged(cell, nextModel);
        if (!recordEdits || main == null) return;
        main.Persistence?.RecordVoxelEdit(cell, nextModel);
        if (notifyNetwork)
            main.Network?.NotifyLocalVoxelEdit(cell, nextModel);
    }

    private static bool ResolveCell(Main? main, VoxelTool tool, Vector3I cell, bool recordEdits,
        bool notifyNetwork = true)
    {
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int trackType = MinecartTrackRules.TrackTypeForBlockId(blockId);
        if (trackType < 0) return false;
        int maskX = BuildMaskAlongAxis(tool, cell, TrackAxis.X);
        int maskZ = BuildMaskAlongAxis(tool, cell, TrackAxis.Z);
        bool hasCorner = Blocks.TryGetTrackCornerInfo(model, out _, out bool cornerAlongZ,
            out int oldCornerMask, out int cornerFront, out int cornerBack);
        bool hasFrame = false;
        bool alongZ = false;
        int frame = -1;
        int backFrame = -1;
        if (!hasCorner)
            hasFrame = Blocks.TryGetTrackFrameInfo(model, out _, out alongZ, out frame, out backFrame);

        // A cell connected on both horizontal axes is a 3D corner/junction that has no
        // equivalent in vanilla's 2D 36-frame set. Keep legacy connectivity masks for plain
        // corners, and a corner-paired model when the cell already carries paired Front/Back
        // state so hammer/wire/switch state is not discarded on conversion.
        if (maskX != 0 && maskZ != 0)
        {
            int cornerMask = LegacyConnectivityMask(tool, cell);
            int nextBaseModel = 0;
            if (hasCorner)
            {
                nextBaseModel = Blocks.TrackCornerPairedModel(blockId, cornerAlongZ,
                    cornerMask, cornerFront, cornerBack);
            }
            else if (hasFrame && backFrame >= 0)
            {
                nextBaseModel = Blocks.TrackCornerPairedModel(blockId, alongZ,
                    cornerMask, frame, backFrame);
            }
            if (nextBaseModel <= 0)
                nextBaseModel = Blocks.TrackModel(blockId, cornerMask);
            int cornerModel = PreserveEchoCoating(model, nextBaseModel);
            if (cornerModel <= 0 || cornerModel == model) return false;
            SetTrackModel(main, tool, cell, cornerModel, recordEdits, notifyNetwork);
            return true;
        }

        bool hasPairedState = hasCorner || hasFrame;
        TrackAxis storedAxis = hasCorner
            ? (cornerAlongZ ? TrackAxis.Z : TrackAxis.X)
            : (alongZ ? TrackAxis.Z : TrackAxis.X);
        int storedFront = hasCorner ? cornerFront : frame;
        int storedBack = hasCorner ? cornerBack : backFrame;
        TrackAxis axis;
        if (hasPairedState)
        {
            if (maskX == 0 && maskZ == 0) axis = storedAxis;
            else if (maskX != 0) axis = TrackAxis.X;
            else axis = TrackAxis.Z;
        }
        else
        {
            axis = maskZ != 0 && maskX == 0 ? TrackAxis.Z : TrackAxis.X;
        }
        int mask = axis == TrackAxis.X ? maskX : maskZ;
        int currentFront;
        int currentBack;
        if (hasPairedState && storedAxis == axis)
        {
            currentFront = storedFront;
            currentBack = storedBack;
        }
        else
        {
            currentFront = MinecartTrackRules.InitialFrameForTrackType(trackType);
            currentBack = -1;
        }
        MinecartTrackRules.FrameTrack(mask, currentFront, currentBack, trackType, pound: false,
            out var result);
        int nextBaseModel2 = ModelForFrameState(blockId, axis == TrackAxis.Z,
            result.FrontFrame, result.BackFrame);
        int nextModel = PreserveEchoCoating(model, nextBaseModel2);
        if (nextModel <= 0 || nextModel == model) return false;
        SetTrackModel(main, tool, cell, nextModel, recordEdits, notifyNetwork);
        return true;
    }

    /// <summary>
    /// Re-frame the modified cell and all track neighbors whose connection mask can
    /// depend on it (horizontal neighbors at Y-1..Y+1, mirroring 2D diagonal neighbors).
    /// </summary>
    public static int RefreshAround(Main? main, VoxelTool tool, Vector3I origin,
        bool recordEdits = true, bool notifyNetwork = true)
    {
        if (tool == null) return 0;
        var cells = new HashSet<Vector3I> { origin };
        Vector3I[] horizontal = [Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];
        foreach (var dir in horizontal)
            for (int dy = -1; dy <= 1; dy++)
                cells.Add(origin + dir + new Vector3I(0, dy, 0));
        int changed = 0;
        foreach (var cell in cells)
            if (ResolveCell(main, tool, cell, recordEdits, notifyNetwork))
                changed++;
        return changed;
    }

    /// <summary>
    /// Vanilla Player.TryPoundingTile tile 314 branch: Minecart.FrameTrack(x, y, pound:true).
    /// Returns true when the cell is a track handled by the hammer path (even when the
    /// current frame has no alternate candidate, matching vanilla's consumed action).
    /// </summary>
    public static bool TryHammerFrameTrack(Main? main, VoxelTool tool, Vector3I cell,
        out bool changed)
    {
        changed = false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int trackType = MinecartTrackRules.TrackTypeForBlockId(blockId);
        if (trackType < 0) return false;
        int maskX = BuildMaskAlongAxis(tool, cell, TrackAxis.X);
        int maskZ = BuildMaskAlongAxis(tool, cell, TrackAxis.Z);
        if (maskX != 0 && maskZ != 0)
            return false; // legacy 3D corner/junction has no vanilla 36-frame equivalent

        bool hasFrame = Blocks.TryGetTrackFrameInfo(model, out _, out bool alongZ, out int frame, out int backFrame);
        TrackAxis axis;
        if (maskX != 0 && maskZ == 0) axis = TrackAxis.X;
        else if (maskZ != 0 && maskX == 0) axis = TrackAxis.Z;
        else if (hasFrame) axis = alongZ ? TrackAxis.Z : TrackAxis.X;
        else axis = TrackAxis.X;
        int mask = axis == TrackAxis.X ? maskX : maskZ;

        int currentFront;
        int currentBack;
        if (hasFrame && ((alongZ ? TrackAxis.Z : TrackAxis.X) == axis))
        {
            currentFront = frame;
            currentBack = backFrame;
        }
        else
        {
            MinecartTrackRules.FrameTrack(mask,
                MinecartTrackRules.InitialFrameForTrackType(trackType), -1,
                trackType, pound: false, out var normalized);
            currentFront = normalized.FrontFrame;
            currentBack = normalized.BackFrame;
        }
        bool success = MinecartTrackRules.FrameTrack(mask, currentFront, currentBack, trackType,
            pound: true, out var result);
        int targetFront = success ? result.FrontFrame : currentFront;
        int targetBack = success ? result.BackFrame : currentBack;
        int nextBaseModel = ModelForFrameState(blockId, axis == TrackAxis.Z, targetFront, targetBack);
        int nextModel = PreserveEchoCoating(model, nextBaseModel);
        if (nextModel <= 0) return false;
        if (nextModel != model)
        {
            SetTrackModel(main, tool, cell, nextModel, recordEdits: true);
            changed = true;
        }
        return true;
    }

    /// <summary>
    /// Vanilla Minecart.FlipSwitchTrack for a wire pulse:
    /// normal paired tracks swap Front/Back; booster tracks pound-cycle their direction.
    /// </summary>
    public static bool TryFlipSwitchTrack(Main? main, VoxelTool tool, Vector3I cell, out bool changed)
    {
        changed = false;
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int trackType = MinecartTrackRules.TrackTypeForBlockId(blockId);
        if (trackType < 0) return false;
        bool isCorner = Blocks.TryGetTrackCornerInfo(model, out _, out bool alongZ,
            out int cornerMask, out int front, out int back);
        if (!isCorner && !Blocks.TryGetTrackFrameInfo(model, out _, out alongZ, out front, out back))
            return false;

        int targetFront = front;
        int targetBack = back;
        if (trackType == MinecartTrackRules.NormalTrackType)
        {
            if (back < 0) return false;
            targetFront = back;
            targetBack = front;
        }
        else if (trackType == MinecartTrackRules.BoosterTrackType)
        {
            TrackAxis axis = alongZ ? TrackAxis.Z : TrackAxis.X;
            int mask = BuildMaskAlongAxis(tool, cell, axis);
            if (!MinecartTrackRules.FrameTrack(mask, front, back, trackType, pound: true, out var result))
                return false;
            targetFront = result.FrontFrame;
            targetBack = result.BackFrame;
        }
        else
        {
            return false;
        }

        int nextBaseModel = isCorner
            ? Blocks.TrackCornerPairedModel(blockId, alongZ, cornerMask, targetFront, targetBack)
            : ModelForFrameState(blockId, alongZ, targetFront, targetBack);
        if (nextBaseModel <= 0) return false;
        int nextModel = PreserveEchoCoating(model, nextBaseModel);
        if (nextModel <= 0) return false;
        if (nextModel != model)
        {
            SetTrackModel(main, tool, cell, nextModel, recordEdits: true);
            changed = true;
        }
        return true;
    }
}
