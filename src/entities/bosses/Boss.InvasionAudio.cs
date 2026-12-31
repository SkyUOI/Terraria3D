using System;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Invasion boss combat feedback for Martian Saucer (NPC 395/392) and Flying Dutchman
/// (NPC 491): authentic NPC_Hit_4 / NPC_Killed_14 / NPC_Hit_19 / NPC_Killed_22 cues,
/// Saucer Item_12/Item_39 weapon cues, Projectile 240 Item_14 cannon fire cues and
/// vanilla Dust.png hit/death/attack dust from NPC.cs HitEffect and Projectile.cs.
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

    private void PlayInvasionBossSound(string soundName)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(soundName, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(soundName, GlobalPosition)) return;
        SoundManager.Play(soundName, 0f, 0.04f);
    }

    private void SpawnInvasionBossDust(Vector3 worldPos, int dustId, int count, float speed,
        float scale, bool martian, bool noGravity = false)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, worldPos, dustId, count, speed, 0.9f, 0.65f, scale,
                martian ? "martian_boss_dust" : "pirate_boss_dust", noGravity) == null) return;
        if (martian)
            MartianSaucerDustBurstsSpawned++;
        else
            PirateShipDustBurstsSpawned++;
    }

    private void PlayMartianSaucerDamageSfx(int amount)
    {
        if (IsDead) return;
        PlayInvasionBossSound("NPC_Hit_4");
        MartianSaucerHurtSoundCount++;
        // Vanilla HitEffect: 392/393/394/395 dust 228 scale 0.5, count = dmg/lifeMax*20.
        int hp = Math.Max(1, Health?.MaxHealth ?? 10000);
        int count = Math.Max(1, (int)Math.Ceiling(amount / (double)hp * 20.0));
        SpawnInvasionBossDust(GlobalPosition, 228, count, 1.5f, 0.5f, true);
    }

    private void PlayMartianSaucerDeathSfx()
    {
        PlayInvasionBossSound("NPC_Killed_14");
        MartianSaucerDeathSoundCount++;
        // Vanilla HitEffect: 30x dust 228 scale 0.5.
        SpawnInvasionBossDust(GlobalPosition, 228, 30, 2.2f, 0.5f, true);
    }

    private void PlayMartianSaucerAttackCue(string kind)
    {
        string sound = kind is "Cannon" or "Scrap" ? "Item_39" : "Item_12";
        PlayInvasionBossSound(sound);
        MartianSaucerAttackSoundCount++;
        // Vanilla AI_097 turret/cannon ports shed dust 31/228 (mostly 31) around the hull.
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.35f, 31, 2, 1.5f, 1f, true);
    }

    private void PlayPirateShipDamageSfx()
    {
        if (IsDead) return;
        PlayInvasionBossSound("NPC_Hit_19");
        PirateShipHurtSoundCount++;
        // NPC 491 is invulnerable with no living HitEffect dust; only the hit sound applies.
    }

    private void PlayPirateShipDeathSfx()
    {
        PlayInvasionBossSound("NPC_Killed_22");
        PirateShipDeathSoundCount++;
        // Vanilla NPC 491 death HitEffect: 120 iterations x 2 dust 6 (scale 2.5 & 1.5, noGravity).
        SpawnInvasionBossDust(GlobalPosition, 6, 120, 2.2f, 2.5f, false, true);
        SpawnInvasionBossDust(GlobalPosition, 6, 120, 1.8f, 1.5f, false, true);
    }

    private void PlayPirateShipAttackCue()
    {
        // Projectile 240 (CannonballHostile) plays Item_14 on its first AI update and on
        // Kill_Inner via BossHazardProjectile; this cue spawns its 7x dust 31 scale 1.5
        // plus 3x dust 6 scale 2 (noGravity) and 3x dust 6 scale 1.
        PirateShipAttackSoundCount++;
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.45f, 31, 7, 1.5f, 1.5f, false);
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.45f, 6, 3, 2.5f, 2f, false, true);
        SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.45f, 6, 3, 1.8f, 1f, false);
    }
}
