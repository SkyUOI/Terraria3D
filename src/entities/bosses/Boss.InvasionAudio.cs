using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Invasion boss combat feedback for Martian Saucer (NPC 395/392) and Flying Dutchman
/// (NPC 491): authentic NPC_Hit_4 / NPC_Killed_14 / NPC_Hit_19 / NPC_Killed_22 cues,
/// Item_12/Item_39 attack cues where the vanilla AI plays weapon sounds, faction-colored
/// dust bursts and test/showcase counters.
/// </summary>
public partial class Boss
{
    public int MartianSaucerHurtSoundCount { get; private set; }
    public int MartianSaucerDeathSoundCount { get; private set; }
    public int MartianSaucerAttackSoundCount { get; private set; }
    public int MartianSaucerDustBurstsSpawned { get; private set; }
    public bool HasMartianSaucerAudio =>
        MartianSaucerHurtSoundCount > 0 || MartianSaucerDeathSoundCount > 0 ||
        MartianSaucerAttackSoundCount > 0;

    public int PirateShipHurtSoundCount { get; private set; }
    public int PirateShipDeathSoundCount { get; private set; }
    public int PirateShipAttackSoundCount { get; private set; }
    public int PirateShipDustBurstsSpawned { get; private set; }
    public bool HasPirateShipAudio =>
        PirateShipHurtSoundCount > 0 || PirateShipDeathSoundCount > 0 ||
        PirateShipAttackSoundCount > 0;

    private static readonly Color MartianBossDustColor = new(0.48f, 0.86f, 1f);
    private static readonly Color PirateShipDustColor = new(0.84f, 0.66f, 0.40f);

    private void ResetMartianSaucerAudioCounters()
    {
        MartianSaucerHurtSoundCount = 0;
        MartianSaucerDeathSoundCount = 0;
        MartianSaucerAttackSoundCount = 0;
        MartianSaucerDustBurstsSpawned = 0;
    }

    private void ResetPirateShipAudioCounters()
    {
        PirateShipHurtSoundCount = 0;
        PirateShipDeathSoundCount = 0;
        PirateShipAttackSoundCount = 0;
        PirateShipDustBurstsSpawned = 0;
    }

    private void PlayInvasionBossSound(string soundName, float volumeDb)
    {
        if (!string.IsNullOrEmpty(soundName))
            SoundManager.Play(soundName, volumeDb, 0.04f);
    }

    private void SpawnInvasionBossDust(Vector3 worldPos, int count, Color color, float speed, bool martian)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        DeerclopsDustBurst.Spawn(main, worldPos, count, color, speed, 0.85f, 0.48f, 0.13f,
            martian ? "martian_boss_dust" : "pirate_boss_dust");
        if (martian)
            MartianSaucerDustBurstsSpawned++;
        else
            PirateShipDustBurstsSpawned++;
    }

    private void PlayMartianSaucerDamageSfx()
    {
        if (IsDead) return;
        PlayInvasionBossSound("NPC_Hit_4", -8f);
        MartianSaucerHurtSoundCount++;
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.3f, 3, MartianBossDustColor, 1.3f, true);
    }

    private void PlayMartianSaucerDeathSfx()
    {
        PlayInvasionBossSound("NPC_Killed_14", -3f);
        MartianSaucerDeathSoundCount++;
        SpawnInvasionBossDust(GlobalPosition, 14, MartianBossDustColor, 2.8f, true);
    }

    private void PlayMartianSaucerAttackCue(string kind)
    {
        string sound = kind is "Cannon" or "Scrap" ? "Item_39" : "Item_12";
        PlayInvasionBossSound(sound, -6f);
        MartianSaucerAttackSoundCount++;
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.35f, 2, MartianBossDustColor, 1.6f, true);
    }

    private void PlayPirateShipDamageSfx()
    {
        if (IsDead) return;
        PlayInvasionBossSound("NPC_Hit_19", -8f);
        PirateShipHurtSoundCount++;
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.4f, 3, PirateShipDustColor, 1.3f, false);
    }

    private void PlayPirateShipDeathSfx()
    {
        PlayInvasionBossSound("NPC_Killed_22", -3f);
        PirateShipDeathSoundCount++;
        SpawnInvasionBossDust(GlobalPosition, 14, PirateShipDustColor, 2.8f, false);
    }

    private void PlayPirateShipAttackCue()
    {
        PlayInvasionBossSound("Item_39", -7f);
        PirateShipAttackSoundCount++;
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.45f, 2, PirateShipDustColor, 1.5f, false);
    }
}
