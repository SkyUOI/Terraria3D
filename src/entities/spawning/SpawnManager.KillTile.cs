using Godot;
using Terraria3D.entities.enemies;

namespace Terraria3D.entities.spawning;

public partial class SpawnManager
{
    /// <summary>
    /// Spawn a KillTile hive-break enemy (Bee 210 / BeeSmall 211) with its initial
    /// 2D-mapped velocity. Vanilla NPC.NewNPC bypasses the ambient spawn cap.
    /// </summary>
    public Enemy? SpawnTileBreakEnemy(string typeId, Vector3 worldPosition, Vector3 velocity)
    {
        if (Main?.Network?.IsClient == true || !EntityRegistry.Exists(typeId)) return null;
        int before = _activeEntities.Count;
        SpawnEntity(typeId, worldPosition);
        for (int i = _activeEntities.Count - 1; i >= before; i--)
        {
            if (_activeEntities[i] is Enemy enemy && GodotObject.IsInstanceValid(enemy) &&
                enemy.TypeId == typeId)
            {
                enemy.Velocity = velocity;
                return enemy;
            }
        }
        return null;
    }
}
