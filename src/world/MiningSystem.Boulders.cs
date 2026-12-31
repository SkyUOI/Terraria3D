using System.Collections.Generic;

namespace Terraria3D.world;

/// <summary>
/// Vanilla TileID.Sets.Boulders parity for the 3D 2x2 placed boulder floor models.
/// Vanilla Main.tileSolid[138/484/664/711/712/713/714/715/716] = true (Main.cs 6086-6097),
/// so placed boulders are solid blocks with collision. WorldGen.Check2x2 lines 41424-41458
/// turns a broken/unsupported 2x2 boulder into its rolling projectile (no tile drop:
/// KillTile_GetItemDrops case 138/484/664/665/711-716 falls through with dropItem 0).
/// </summary>
public partial class MiningSystem
{
    /// <summary>Vanilla TileID.Sets.Boulders → WorldGen.Check2x2 projectile IDs.</summary>
    private static readonly Dictionary<int, int> BoulderProjectileByTile = new()
    {
        [138] = 99,   // Boulder
        [484] = 727,  // Rolling Cactus
        [664] = 1013, // Bouncy Boulder
        [665] = 1014, // Life Crystal Boulder
        [711] = 1047, // Rainbow Boulder
        [712] = 1048, // Poulder
        [713] = 1053, // Lava Boulder
        [714] = 1054, // Spider Boulder
        [715] = 1055, // Ghoulder
        [716] = 1057, // Boulder That Spawns Pet
    };

    public static bool IsBoulderFurnitureId(string? furnitureId) =>
        !string.IsNullOrEmpty(furnitureId) && BoulderTileTypes.ContainsKey(furnitureId);

    public static bool TryGetBoulderTileId(string? furnitureId, out int tileId)
    {
        tileId = 0;
        return !string.IsNullOrEmpty(furnitureId) &&
            BoulderTileTypes.TryGetValue(furnitureId, out tileId);
    }

    public static int BoulderProjectileIdForFurniture(string? furnitureId) =>
        TryGetBoulderTileId(furnitureId, out int tileId) &&
        BoulderProjectileByTile.TryGetValue(tileId, out int projectileId)
            ? projectileId
            : 0;

    public static int BoulderProjectileIdForTile(int tileId) =>
        BoulderProjectileByTile.TryGetValue(tileId, out int projectileId) ? projectileId : 0;
}
