namespace Terraria3D.world;

/// <summary>
/// Mid-invasion Martian Madness save state stored in world_state.json (world_state
/// MartianMadness). Persists the remaining invasion size and spawn pacing so the
/// invasion resumes after reload. Live enemies/bosses are not persisted.
/// </summary>
public sealed class MartianMadnessSaveData
{
    public bool Active { get; set; }
    public int Size { get; set; }
    public int SizeStart { get; set; }
    public float SpawnTimer { get; set; }
}
