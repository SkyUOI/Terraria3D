namespace Terraria3D.world;

/// <summary>
/// Mid-invasion Pirate Invasion save state stored in world_state.json (world_state
/// PirateInvasion). Persists the remaining invasion size and spawn pacing. Live
/// enemies/bosses are not persisted.
/// </summary>
public sealed class PirateInvasionSaveData
{
    public bool Active { get; set; }
    public int Size { get; set; }
    public int SizeStart { get; set; }
    public float SpawnTimer { get; set; }
}
