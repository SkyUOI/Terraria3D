using Godot;
using Terraria3D.entities;

namespace Terraria3D.entities.spawning;

public partial class SpawnManager
{
    /// <summary>
    /// Spawn a vanilla KillTile_DropBait critter with its initial hop velocity.
    /// Uses the shared AmbientCritter lifecycle so bug nets, 3D models and network
    /// tracking match naturally spawned critters.
    /// </summary>
    internal AmbientCritter? SpawnTileBreakBaitCritter(string typeId, Vector3 worldPosition,
        Vector3 initialVelocity)
    {
        var critter = SpawnAmbientCritter(typeId, worldPosition);
        if (critter == null) return null;
        if (!critter.IsFlying) critter.Velocity = initialVelocity;
        return critter;
    }
}
