namespace Terraria3D.world;

/// <summary>
/// Mid-event Pumpkin Moon / Frost Moon save state stored in world_state.json (world_state
/// MoonEvent). Persists active event type, wave counters, total points and spawn pacing so
/// the night event resumes after reload. Transient enemies/bosses are not persisted.
/// </summary>
public sealed class MoonEventSaveData
{
    public bool Active { get; set; }
    public string EventId { get; set; } = string.Empty;
    public int Wave { get; set; }
    public int WaveKills { get; set; }
    public int TotalPoints { get; set; }
    public float PointCarry { get; set; }
    public float SpawnTimer { get; set; }
    public int WaveAnnounced { get; set; }
    /// <summary>Saved clock minutes (night timestamp of the active moon event).</summary>
    public double CycleMinutes { get; set; } = -1.0;
}
