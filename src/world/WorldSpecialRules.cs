using Godot;

namespace Terraria3D.world;

/// <summary>
/// ITEM-STUB-DEADMAN-CLOCK-DETONATOR-SOURCES: deterministic world source sites
/// derived from the existing structure anchors (no seed-specific hardcoded Y).
/// </summary>
public static class WorldSpecialRules
{
    public static Vector3I DeadMansChestSite => new(
        WorldFeatures.PyramidCenterX + 2,
        WorldFeatures.PyramidSurfaceY - 11,
        WorldFeatures.PyramidCenterZ + 3);

    public static Vector3I DetonatorSite => new(
        WorldFeatures.DungeonCenterX + 6,
        WorldFeatures.DungeonSurfaceY - 17,
        WorldFeatures.DungeonCenterZ - 1);
}
