namespace Terraria3D.world;

/// <summary>
/// Mid-event Old One's Army save state stored in world_state.json (world_state OldOnesArmy).
/// Persists the active crystal/stand, wave counters, between-wave timer, Etherian Mana drop
/// pacing and which event bosses were alive so the encounter can resume after reload.
/// </summary>
public sealed class OldOnesArmySaveData
{
    public bool Active { get; set; }
    public int Tier { get; set; }
    public int Wave { get; set; }
    public int WaveKills { get; set; }
    public int RequiredKills { get; set; }
    public int TotalKills { get; set; }
    public bool BetweenWaves { get; set; }
    public float WaveDelayLeft { get; set; }
    public bool BossSpawned { get; set; }
    public bool DarkMageT3Spawned { get; set; }
    public bool OgreT3Spawned { get; set; }
    public int ManaLastWave { get; set; }
    public int ManaToDrop { get; set; }
    public int ManaDropped { get; set; }

    public bool HasCrystal { get; set; }
    public float CrystalX { get; set; }
    public float CrystalY { get; set; }
    public float CrystalZ { get; set; }
    public int CrystalHealth { get; set; }
    public int StandVx { get; set; }
    public int StandVy { get; set; }
    public int StandVz { get; set; }

    public bool ResumeDarkMage { get; set; }
    public bool ResumeDarkMageT3 { get; set; }
    public bool ResumeOgre { get; set; }
    public bool ResumeOgreT3 { get; set; }
    public bool ResumeBetsy { get; set; }
}
