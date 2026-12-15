using Godot;
using Terraria3D;

namespace Terraria3D.modding.hooks;

/// <summary>
/// Mods create an instance of this class in Mod.Load() to receive
/// world-generation and block-interaction events.
/// </summary>
public class GlobalWorld
{
    /// <summary>
    /// Called after terrain generation for a chunk. The mod can modify
    /// the voxel buffer directly to add structures, ores, etc.
    /// </summary>
    public virtual void ModifyChunk(
        VoxelBuffer buffer, Vector3I originInVoxels, int lod)
    { }

    /// <summary>Called when a block is placed by a player.</summary>
    public virtual void OnBlockPlaced(
        string blockId, Vector3I voxelPos, Player player)
    { }

    /// <summary>Called when a block is broken by a player.</summary>
    public virtual void OnBlockBroken(
        string blockId, Vector3I voxelPos, Player player)
    { }

    /// <summary>
    /// Called to determine if a block can be placed at a position.
    /// Return false to prevent placement.
    /// </summary>
    public virtual bool CanPlaceBlock(
        string blockId, Vector3I voxelPos, Player player) => true;
}
