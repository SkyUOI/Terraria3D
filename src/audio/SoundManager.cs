using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;

namespace Terraria3D.audio;

/// <summary>
/// Immutable-ish snapshot of world state used by <see cref="SoundManager.SelectMusicCue"/>.
/// Mirrors the relevant Inputs of vanilla <c>Main.UpdateAudio_DecideOnNewMusic</c>.
/// </summary>
public sealed class MusicRouteContext
{
    public bool IsNight { get; set; }
    public DepthLayer Depth { get; set; } = DepthLayer.Surface;
    public string Biome { get; set; } = "Forest";
    public bool Rain { get; set; }
    public bool Storm { get; set; }
    public bool WindyDay { get; set; }
    public bool Sandstorm { get; set; }
    public bool BloodMoon { get; set; }
    public bool SolarEclipse { get; set; }
    public bool SlimeRain { get; set; }
    public bool TorchGod { get; set; }
    public bool Graveyard { get; set; }
    public bool Town { get; set; }
    public bool Space { get; set; }
    /// <summary>Main.ShouldPlayRainbowBoulderMusic (frame counter > 0).</summary>
    public bool RainbowBoulderActive { get; set; }
    /// <summary>Main._finishedRainbowBoulderStart: first Music_102 play finished, switch to 103.</summary>
    public bool RainbowBoulderStartFinished { get; set; }
    /// <summary>World clock in minutes since midnight (dawn 270, 7:30 AM = 450).</summary>
    public double Minutes { get; set; } = 600;
    public string ActiveInvasion { get; set; } = string.Empty;
    public string MoonEvent { get; set; } = string.Empty;
    public string[] Bosses { get; set; } = Array.Empty<string>();
    public bool Credits { get; set; }
    public bool Silence { get; set; }
    /// <summary>Current vanilla dayMusic selection (1 or 18).</summary>
    public int DayMusicCue { get; set; } = 1;
    /// <summary>Current vanilla ugMusic selection (4 or 31).</summary>
    public int UndergroundMusicCue { get; set; } = 4;
}

/// <summary>
/// Audio director for Terraria3D:
/// - pooled 2D UI/system SFX (<c>resources/sounds/*.wav</c>)
/// - pooled 3D positional SFX (<see cref="AudioStreamPlayer3D"/>) with automatic player/boss origins
/// - priority-selected dynamic music (<c>resources/music/*.ogg</c>) with crossfading:
///   events/bosses &gt; weather/biome/depth &gt; day/night. Music boxes (DayCycle) and the
///   Party Girl Otherworld swap keep ownership while active, so the two systems never double-play.
/// - legacy DayCycle regular tracks are silenced while SoundManager owns the music output; switching
///   to a music box or Otherworld swap restores legacy control without muting its tracks.
/// </summary>
public partial class SoundManager : Node
{
    private const int PoolSize = 12;
    private const int Pool3DSize = 24;
    private const float DefaultSpatialMaxDistance = 42f;
    // LegacyAudioSystem.UpdateCommonTrack(+TowardStopping): 0.005 per 60 Hz tick.
    public const float MusicFadeInRate = 0.3f;
    public const float MusicFadeOutRate = 0.3f;
    public const float MusicAudibleThreshold = 0.25f;
    /// <summary>Vanilla Player.defaultWidth/defaultHeight hitbox for type 41 top-left distance.</summary>
    public const float VanillaPlayerWidthPixels = 20f;
    public const float VanillaPlayerHeightPixels = 42f;

    private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[PoolSize];
    private int _cursor;
    private bool _audioEnabled;

    private Node3D _spatialRoot = null!;
    private readonly AudioStreamPlayer3D[] _pool3D = new AudioStreamPlayer3D[Pool3DSize];
    private int _cursor3D;
    // Vanilla LegacySoundPlayer.SoundInstanceLiquid[0..1]: two persistent liquid
    // ambience instances that update in place and stop on zero volume instead of
    // consuming the pooled one-shot voices.
    private readonly AudioStreamPlayer3D[] _liquidChannels = new AudioStreamPlayer3D[2];
    private readonly bool[] _liquidActive = new bool[2];
    private readonly float[] _liquidRemaining = new float[2];
    private readonly float[] _liquidVolumeScale = new float[2];
    private readonly float[] _liquidPitchOffset = new float[2];
    private readonly Vector3[] _liquidPosition = new Vector3[2];
    private readonly string[] _liquidSound = new string[2];

    private sealed class TrackedSoundLifetime
    {
        public int Handle;
        public int ChannelIndex = -1;
        public int Generation;
        public string Field = string.Empty;
        public string Sound = string.Empty;
        public float Remaining;
        public float StyleVolume = 1f;
        public float VolumeOverride = 1f;
        public string SoundType = "Sound";
        public float EffectiveVolume = 1f;
        public Vector3 Position;
    }

    private sealed class TrackedLoopedSound
    {
        public int Handle;
        public string Field = string.Empty;
        public string Sound = string.Empty;
        public AudioStreamPlayer3D? Voice;
        public Callable Condition;
        public bool HasCondition;
        public Node3D? Follow;
        public float StyleVolume = 1f;
        public float BaseVolume;
        public string SoundType = "Sound";
        public float EffectiveVolume;
        public Vector3 Position;
    }

    // Vanilla SoundEngine.PlayTrackedSound/SoundPlayer tracked ActiveSound
    // lifetimes used for maxInstances suppression and active-count telemetry.
    private readonly List<TrackedSoundLifetime> _trackedSoundLifetimes = new();
    private readonly List<TrackedLoopedSound> _trackedLoopedSounds = new();
    private readonly int[] _pool3DGenerations = new int[Pool3DSize];
    private int _nextTrackedSoundHandle = 1;

    private AudioStreamPlayer[] _musicVoices = Array.Empty<AudioStreamPlayer>();
    private VanillaAmbientAudio? _ambientAudio;
    private VanillaLiquidAmbience? _liquidAmbience;
    private VanillaCritterAmbience? _critterAmbience;
    private int _musicActiveIndex;
    private int _musicOutgoingIndex = -1;
    private int _activeMusicCue;
    private string _activeMusicTrack = string.Empty;
    private string _activeMusicPath = string.Empty;
    private float _activeMusicFade;
    private int _outgoingMusicCue;
    private string _outgoingMusicTrack = string.Empty;
    private float _outgoingMusicFade;
    private float _currentMusicGain = 1f;
    private bool _legacyMusicSuppressed;
    private bool _musicRoutingDeferred;
    private string _musicDeferReason = string.Empty;
    private bool _rainbowBoulderActive;
    private bool _rainbowBoulderStartFinished;
    private bool _rainbowBoulderStateChanged;
    private float _activeCueElapsed;

    private bool _hasBiomeCache;
    private string _cachedBiome = "Forest";
    private Vector3I _cachedBiomeVoxel;
    private float _biomeRefreshTimer;

    private static string[]? _soundCatalogCache;
    private static string[]? _musicCatalogCache;
    private readonly Dictionary<string, float> _singleInstanceRemaining = new();
    private readonly Dictionary<string, float> _restartRemaining = new();
    private readonly Dictionary<string, int> _restartVoiceIndex = new();
    private readonly string[] _spatialChannelKeys = new string[Pool3DSize];
    private readonly List<string> _singleInstanceKeysScratch = new(8);

    public static SoundManager? Instance { get; private set; }
    /// <summary>Vanilla Main.ambientVolume as a linear 0..1 scale.</summary>
    public static float AmbientVolumeScale => Mathf.Clamp(GameSettings.AmbientVolume, 0f, 1f);
    public static float ApplyAmbientVolume(float volumeScale) =>
        Mathf.Min(1f, Mathf.Max(0f, volumeScale) * AmbientVolumeScale);
    /// <summary>Vanilla Main.soundVolume as a linear 0..1 scale.</summary>
    public static float SoundVolumeScale => Mathf.Clamp(GameSettings.SoundVolume, 0f, 1f);
    public static float ApplySoundVolume(float volumeScale) =>
        Mathf.Min(1f, Mathf.Max(0f, volumeScale) * SoundVolumeScale);
    public static float MusicVolumeScale => Mathf.Clamp(GameSettings.MusicVolume, 0f, 1f);
    public void SetSoundVolumeForTest(float volume)
    {
        GameSettings.SoundVolume = Mathf.Clamp(volume, 0f, 1f);
        GameSettings.EnsureMusicBus();
    }
    public void SetAmbientVolumeForTest(float volume)
    {
        GameSettings.AmbientVolume = Mathf.Clamp(volume, 0f, 1f);
        GameSettings.EnsureMusicBus();
    }
    /// <summary>Vanilla Main.musicPitch: instrument pitch used by legacy item styles 26/35/47.</summary>
    public float MusicPitch { get; set; }
    /// <summary>Vanilla Projectile.kiteSoundPitch: kite tension pitch used by legacy item style 192.</summary>
    public float KiteSoundPitch { get; set; }
    /// <summary>Vanilla Main.starGame: affects legacy type 37/38 item/coin volume branches.</summary>
    public bool StarGame { get; set; }
    /// <summary>Vanilla FocusHelper.AllowInputProcessing: gates legacy Menu_Tick (type 12).</summary>
    public bool AllowInputProcessing { get; set; } = true;
    public int PlayedCount { get; private set; }
    public int SingleInstanceSuppressedCount { get; private set; }
    public int RestartPreviousCount { get; private set; }
    public int LiquidLoopStartCount { get; private set; }
    public int LiquidLoopUpdateCount { get; private set; }
    public int LiquidLoopStopCount { get; private set; }
    public int TrackedSoundStartCount { get; private set; }
    public int TrackedSoundSuppressedCount { get; private set; }
    public int TrackedLoopStopCount { get; private set; }
    public int TrackedLoopActiveCount => _trackedLoopedSounds.Count;
    public int TrackedSoundActiveCount =>
        _trackedSoundLifetimes.Count + _trackedLoopedSounds.Count;
    public int GetActiveTrackedSoundCount(string fieldName)
    {
        int count = 0;
        for (int i = 0; i < _trackedSoundLifetimes.Count; i++)
            if (string.Equals(_trackedSoundLifetimes[i].Field, fieldName, StringComparison.Ordinal))
                count++;
        for (int i = 0; i < _trackedLoopedSounds.Count; i++)
            if (string.Equals(_trackedLoopedSounds[i].Field, fieldName, StringComparison.Ordinal))
                count++;
        return count;
    }
    public bool IsTrackedLoopedSoundActive(int handle) => FindTrackedLoopIndex(handle) >= 0;
    public bool IsTrackedLoopedSoundPlaying(int handle)
    {
        int index = FindTrackedLoopIndex(handle);
        if (index < 0) return false;
        var voice = _trackedLoopedSounds[index].Voice;
        return voice != null && GodotObject.IsInstanceValid(voice) && voice.Playing;
    }
    public float GetTrackedLoopedSoundVolumeScale(int handle)
    {
        int index = FindTrackedLoopIndex(handle);
        return index >= 0 ? _trackedLoopedSounds[index].EffectiveVolume : 0f;
    }
    public Vector3 GetTrackedLoopedSoundPosition(int handle)
    {
        int index = FindTrackedLoopIndex(handle);
        return index >= 0 ? _trackedLoopedSounds[index].Position : Vector3.Zero;
    }
    public static bool IsTrackedLoopedSoundActiveStatic(int handle) =>
        Instance != null && GodotObject.IsInstanceValid(Instance) &&
        Instance.IsTrackedLoopedSoundActive(handle);
    public static bool IsTrackedLoopedSoundPlayingStatic(int handle) =>
        Instance != null && GodotObject.IsInstanceValid(Instance) &&
        Instance.IsTrackedLoopedSoundPlaying(handle);
    public bool IsLiquidLoopActive(int channel) =>
        channel is >= 0 and < 2 && _liquidActive[channel];
    public float GetLiquidLoopVolumeScale(int channel) =>
        channel is >= 0 and < 2 ? _liquidVolumeScale[channel] : 0f;
    public float GetLiquidLoopPitchOffset(int channel) =>
        channel is >= 0 and < 2 ? _liquidPitchOffset[channel] : 0f;
    public Vector3 GetLiquidLoopPosition(int channel) =>
        channel is >= 0 and < 2 ? _liquidPosition[channel] : Vector3.Zero;
    public string GetLiquidLoopSound(int channel) =>
        channel is >= 0 and < 2 ? _liquidSound[channel] : string.Empty;
    public float GetLiquidLoopRemaining(int channel) =>
        channel is >= 0 and < 2 ? _liquidRemaining[channel] : 0f;

    /// <summary>Advance logical single-instance lifetimes for deterministic tests.</summary>
    public void AdvanceSingleInstanceTimersForTest(float delta) => AdvanceSingleInstanceTimers(delta);
    public void AdvanceSfxTimersForTest(float delta) => AdvanceSingleInstanceTimers(delta);
    public void TickTrackedLoopedSoundsForTest() => UpdateTrackedLoopedSounds();

    private void AdvanceSingleInstanceTimers(float delta)
    {
        AdvanceTimerMap(_singleInstanceRemaining, delta);
        AdvanceTimerMap(_restartRemaining, delta);
        AdvanceTrackedSoundTimers(delta);
        UpdateTrackedLoopedSounds();
        if (delta <= 0f) return;
        for (int i = 0; i < _liquidActive.Length; i++)
        {
            if (!_liquidActive[i]) continue;
            _liquidRemaining[i] -= delta;
            if (_liquidRemaining[i] > 0f) continue;
            _liquidRemaining[i] = 0f;
            _liquidActive[i] = false;
        }
    }

    private void AdvanceTrackedSoundTimers(float delta)
    {
        if (delta <= 0f || _trackedSoundLifetimes.Count == 0) return;
        for (int i = _trackedSoundLifetimes.Count - 1; i >= 0; i--)
        {
            var entry = _trackedSoundLifetimes[i];
            entry.Remaining -= delta;
            if (entry.Remaining <= 0f) _trackedSoundLifetimes.RemoveAt(i);
        }
    }

    private int FindTrackedOneShotIndex(int handle)
    {
        if (handle <= 0) return -1;
        for (int i = 0; i < _trackedSoundLifetimes.Count; i++)
            if (_trackedSoundLifetimes[i].Handle == handle) return i;
        return -1;
    }

    private int FindTrackedLoopIndex(int handle)
    {
        if (handle <= 0) return -1;
        for (int i = 0; i < _trackedLoopedSounds.Count; i++)
            if (_trackedLoopedSounds[i].Handle == handle) return i;
        return -1;
    }

    private void UpdateTrackedLoopedSounds()
    {
        if (_trackedLoopedSounds.Count == 0) return;
        for (int i = _trackedLoopedSounds.Count - 1; i >= 0; i--)
        {
            var entry = _trackedLoopedSounds[i];
            bool alive = true;
            if (entry.HasCondition)
            {
                try
                {
                    Variant result = entry.Condition.Call();
                    alive = result.VariantType == Variant.Type.Bool && result.AsBool();
                }
                catch
                {
                    alive = false;
                }
            }
            if (alive && entry.Follow != null)
            {
                if (GodotObject.IsInstanceValid(entry.Follow) && entry.Follow.IsInsideTree())
                    entry.Position = entry.Follow.GlobalPosition;
                else
                    alive = false;
            }
            if (!alive)
            {
                StopTrackedLoopedSoundAt(i);
                continue;
            }
            entry.EffectiveVolume = ComputeTrackedTypeVolume(entry.BaseVolume, entry.SoundType);
            var voice = entry.Voice;
            if (voice != null && GodotObject.IsInstanceValid(voice))
            {
                voice.GlobalPosition = entry.Position;
                voice.VolumeDb = Mathf.LinearToDb(Mathf.Max(entry.EffectiveVolume, 0.0001f));
            }
        }
    }

    private void StopTrackedLoopedSoundAt(int index)
    {
        if (index < 0 || index >= _trackedLoopedSounds.Count) return;
        var entry = _trackedLoopedSounds[index];
        _trackedLoopedSounds.RemoveAt(index);
        var voice = entry.Voice;
        if (voice != null && GodotObject.IsInstanceValid(voice))
        {
            voice.Stop();
            voice.Stream = null;
            voice.QueueFree();
        }
        TrackedLoopStopCount++;
    }

    private void ApplyTrackedOneShotVoice(TrackedSoundLifetime entry,
        bool updatePosition, bool updateVolume)
    {
        if (!_audioEnabled) return;
        if (entry.ChannelIndex < 0 || entry.ChannelIndex >= Pool3DSize) return;
        if (_pool3DGenerations[entry.ChannelIndex] != entry.Generation) return;
        var voice = _pool3D[entry.ChannelIndex];
        if (voice == null || !GodotObject.IsInstanceValid(voice)) return;
        if (updatePosition) voice.GlobalPosition = entry.Position;
        if (updateVolume)
            voice.VolumeDb = Mathf.LinearToDb(Mathf.Max(entry.EffectiveVolume, 0.0001f));
    }

    private void StopTrackedOneShotAt(int index, bool stopVoice)
    {
        if (index < 0 || index >= _trackedSoundLifetimes.Count) return;
        var entry = _trackedSoundLifetimes[index];
        _trackedSoundLifetimes.RemoveAt(index);
        if (!stopVoice || !_audioEnabled) return;
        if (entry.ChannelIndex < 0 || entry.ChannelIndex >= Pool3DSize) return;
        if (_pool3DGenerations[entry.ChannelIndex] != entry.Generation) return;
        var voice = _pool3D[entry.ChannelIndex];
        if (voice != null && GodotObject.IsInstanceValid(voice)) voice.Stop();
    }

    public bool IsTrackedSoundActive(int handle) =>
        FindTrackedOneShotIndex(handle) >= 0 || FindTrackedLoopIndex(handle) >= 0;
    public static bool IsTrackedSoundActiveStatic(int handle) =>
        Instance != null && GodotObject.IsInstanceValid(Instance) &&
        Instance.IsTrackedSoundActive(handle);
    public bool IsTrackedSoundPlaying(int handle)
    {
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0)
        {
            var entry = _trackedSoundLifetimes[oneShot];
            if (entry.ChannelIndex < 0 || entry.ChannelIndex >= Pool3DSize) return false;
            if (_pool3DGenerations[entry.ChannelIndex] != entry.Generation) return false;
            var voice = _pool3D[entry.ChannelIndex];
            return voice != null && GodotObject.IsInstanceValid(voice) && voice.Playing;
        }
        return IsTrackedLoopedSoundPlaying(handle);
    }
    public static bool IsTrackedSoundPlayingStatic(int handle) =>
        Instance != null && GodotObject.IsInstanceValid(Instance) &&
        Instance.IsTrackedSoundPlaying(handle);
    public float GetTrackedSoundVolumeScale(int handle)
    {
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0) return _trackedSoundLifetimes[oneShot].EffectiveVolume;
        return GetTrackedLoopedSoundVolumeScale(handle);
    }
    public Vector3 GetTrackedSoundPosition(int handle)
    {
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0) return _trackedSoundLifetimes[oneShot].Position;
        return GetTrackedLoopedSoundPosition(handle);
    }
    public bool SetTrackedSoundPosition(int handle, Vector3 position)
    {
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0)
        {
            var entry = _trackedSoundLifetimes[oneShot];
            entry.Position = position;
            ApplyTrackedOneShotVoice(entry, updatePosition: true, updateVolume: false);
            return true;
        }
        int loop = FindTrackedLoopIndex(handle);
        if (loop < 0) return false;
        var loopEntry = _trackedLoopedSounds[loop];
        loopEntry.Position = position;
        var loopVoice = loopEntry.Voice;
        if (loopVoice != null && GodotObject.IsInstanceValid(loopVoice))
            loopVoice.GlobalPosition = position;
        return true;
    }
    /// <summary>Vanilla ActiveSound.Volume override (multiplies Style.Volume).</summary>
    public bool SetTrackedSoundVolumeScale(int handle, float volumeOverride)
    {
        float clamped = Mathf.Max(0f, volumeOverride);
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0)
        {
            var entry = _trackedSoundLifetimes[oneShot];
            entry.VolumeOverride = clamped;
            entry.EffectiveVolume = ComputeTrackedTypeVolume(
                entry.StyleVolume * entry.VolumeOverride, entry.SoundType);
            ApplyTrackedOneShotVoice(entry, updatePosition: false, updateVolume: true);
            return true;
        }
        int loop = FindTrackedLoopIndex(handle);
        if (loop < 0) return false;
        var loopEntry = _trackedLoopedSounds[loop];
        loopEntry.BaseVolume = loopEntry.StyleVolume * clamped;
        loopEntry.EffectiveVolume = ComputeTrackedTypeVolume(loopEntry.BaseVolume, loopEntry.SoundType);
        var loopVoice = loopEntry.Voice;
        if (loopVoice != null && GodotObject.IsInstanceValid(loopVoice))
            loopVoice.VolumeDb = Mathf.LinearToDb(Mathf.Max(loopEntry.EffectiveVolume, 0.0001f));
        return true;
    }
    public bool StopTrackedSound(int handle)
    {
        int oneShot = FindTrackedOneShotIndex(handle);
        if (oneShot >= 0)
        {
            StopTrackedOneShotAt(oneShot, stopVoice: true);
            return true;
        }
        int index = FindTrackedLoopIndex(handle);
        if (index < 0) return false;
        StopTrackedLoopedSoundAt(index);
        return true;
    }

    /// <summary>Vanilla SoundEngine.StopTrackedSounds: stops and clears every tracked ActiveSound.</summary>
    public void StopTrackedSounds()
    {
        for (int i = _trackedSoundLifetimes.Count - 1; i >= 0; i--)
            StopTrackedOneShotAt(i, stopVoice: true);
        for (int i = _trackedLoopedSounds.Count - 1; i >= 0; i--)
            StopTrackedLoopedSoundAt(i);
    }

    private void AdvanceTimerMap(Dictionary<string, float> map, float delta)
    {
        if (delta <= 0f || map.Count == 0) return;
        _singleInstanceKeysScratch.Clear();
        foreach (string key in map.Keys)
            _singleInstanceKeysScratch.Add(key);
        for (int i = 0; i < _singleInstanceKeysScratch.Count; i++)
        {
            string key = _singleInstanceKeysScratch[i];
            float remaining = map[key] - delta;
            if (remaining <= 0f) map.Remove(key);
            else map[key] = remaining;
        }
    }
    public string LastPlayedSound { get; private set; } = string.Empty;
    public float LastPlayedVolumeScale { get; private set; } = 1f;
    /// <summary>Final Godot volume dB written for the most recent sound (unity 0 dB at vanilla volume 1).</summary>
    public float LastPlayedVolumeDb { get; private set; }
    public float LastPlayedPitchOffset { get; private set; }
    public float LastPlayedPitchJitter { get; private set; }
    /// <summary>Bus used by the most recent 2D sound (Effects or Ambient).</summary>
    public string LastSoundBus { get; private set; } = "Effects";

    /// <summary>
    /// Named ambient assets whose vanilla SoundID style uses SoundType.Ambient
    /// (Thunder type 43 plus trackable blizzard/liquid loops).
    /// </summary>
    public static bool IsAmbientSoundName(string soundName)
    {
        if (string.IsNullOrEmpty(soundName)) return false;
        if (soundName.StartsWith("Thunder_", StringComparison.Ordinal)) return true;
        if (soundName.StartsWith("liquids_honey_water_", StringComparison.Ordinal) ||
            soundName.StartsWith("liquids_honey_lava_", StringComparison.Ordinal) ||
            soundName.StartsWith("liquids_water_lava_", StringComparison.Ordinal))
            return true;
        return soundName is "blizzard_inside_building_loop" or "blizzard_strong_loop";
    }

    // ── 3D spatial SFX telemetry ───────────────────────────────────────
    public int SpatialPlayedCount { get; private set; }
    public int SpatialMissingCount { get; private set; }
    public string LastSpatialSound { get; private set; } = string.Empty;
    public Vector3 LastSpatialPosition { get; private set; }
    public string PreviousSpatialSound { get; private set; } = string.Empty;
    public Vector3 PreviousSpatialPosition { get; private set; }
    public float LastSpatialMaxDistance { get; private set; }
    /// <summary>Final Godot volume dB written for the most recent spatial SFX.</summary>
    public float LastSpatialVolumeDb { get; private set; }
    /// <summary>Bus used by the most recent spatial SFX (Effects or Ambient).</summary>
    public string LastSpatialBus { get; private set; } = "Effects";
    public int SpatialPoolSize => Pool3DSize;
    public int SpatialVoiceCursor => _cursor3D;
    public float DefaultSpatialDistance => DefaultSpatialMaxDistance;

    // ── Dynamic music routing telemetry (read by regression tests/UI) ──
    public bool AutoMusicRouting { get; set; } = true;
    public bool RandomizeAlternateMusic { get; set; } = true;
    public int AlternateMusicRollForTest { get; set; } = -1;
    public int DayMusicCue => _dayMusicCue;
    public int UndergroundMusicCue => _undergroundMusicCue;
    public int ActiveMusicCue => _activeMusicCue;

    /// <summary>
    /// Vanilla Main.curMusic equivalent for music-box recording: the audible music box cue
    /// takes ownership, then Party Girl's Otherworld swap cue, then SoundManager's route cue.
    /// </summary>
    public static int CurrentMusicCue(Main? main)
    {
        if (main == null) return 0;
        var cycle = main.DayCycleNode;
        if (cycle != null && cycle.ActiveBoxCue >= 0) return cycle.ActiveBoxCue;
        var swap = PartyGirlMusicSwap.Find(main);
        if (swap?.SwapActive == true && swap.SelectedSwapCue > 0) return swap.SelectedSwapCue;
        return main.SoundManagerNode != null ? main.SoundManagerNode.ActiveMusicCue : 0;
    }
    public string ActiveMusicTrack => _activeMusicTrack;
    public string ActiveMusicStreamPath => _activeMusicPath;
    public float ActiveMusicFade => _activeMusicFade;
    public int OutgoingMusicCue => _outgoingMusicCue;
    public string OutgoingMusicTrack => _outgoingMusicTrack;
    public float OutgoingMusicFade => _outgoingMusicFade;
    public float ActiveMusicVolumeLinear { get; private set; }
    public float OutgoingMusicVolumeLinear { get; private set; }
    public float CurrentMusicGain => _currentMusicGain;
    public bool LegacyMusicSuppressed => _legacyMusicSuppressed;
    public bool MusicRoutingDeferred => _musicRoutingDeferred;
    public string MusicDeferReason => _musicDeferReason;
    public int MusicTransitionCount { get; private set; }
    public MusicRouteContext LastMusicContext { get; private set; } = new();
    public bool RainbowBoulderMusicActive => _rainbowBoulderActive;
    public bool RainbowBoulderStartFinished => _rainbowBoulderStartFinished;
    /// <summary>Vanilla NPC.MaxMoonLordCountdown default (3600 ticks = 60 s).</summary>
    public const int MoonLordCountdownMaxTicks = 3600;
    public int MoonLordCountdownTicks { get; private set; }
    /// <summary>Main.UpdateAudio Moon Lord doom countdown music gain (0 during the final 20%).</summary>
    public float MoonLordCountdownGain { get; private set; } = 1f;

    /// <summary>
    /// Vanilla Main.UpdateAudio lines 9944-9957: while Moon Lord countdown is active,
    /// music volume scales by (countdown/max)^2 while above 20% remaining,
    /// then drops to 0 and curMusic becomes 0 for the final 20%.
    /// </summary>
    public static float ComputeMoonLordCountdownGain(int countdownTicks, int maxTicks = MoonLordCountdownMaxTicks)
    {
        if (countdownTicks <= 0 || maxTicks <= 0) return 1f;
        float ratio = Mathf.Clamp((float)countdownTicks / maxTicks, 0f, 1f);
        if (countdownTicks <= maxTicks * 0.2f) return 0f;
        return ratio * ratio;
    }

    /// <summary>Moon Lord countdown music gain derived from Main.SpawnManager state.</summary>
    public static float ComputeMoonLordCountdownGain(Main? main) =>
        ComputeMoonLordCountdownGain(ResolveMoonLordCountdownTicks(main));
    /// <summary>SoundManager-owned vanilla Music_28/45 rain/wind ambient layers.</summary>
    public VanillaAmbientAudio? AmbientAudio => _ambientAudio;
    public VanillaAmbientAudio? AmbientAudioForTest => _ambientAudio;
    /// <summary>Runtime waterfall/lavafall caller feeding legacy types 34/35.</summary>
    public VanillaLiquidAmbience? LiquidAmbience => _liquidAmbience;
    public VanillaLiquidAmbience? LiquidAmbienceForTest => _liquidAmbience;
    /// <summary>Runtime critter ambient sound caller (NPC.UpdateNPC_CritterSounds).</summary>
    public VanillaCritterAmbience? CritterAmbience => _critterAmbience;
    public VanillaCritterAmbience? CritterAmbienceForTest => _critterAmbience;

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationApplicationFocusIn)
            AllowInputProcessing = true;
        else if (what == NotificationApplicationFocusOut)
        {
            AllowInputProcessing = false;
            // Vanilla Main.UpdateAudio calls SoundEngine.StopAmbientSounds when
            // music/focus processing is disallowed, stopping SoundInstanceLiquid.
            StopLegacyLiquidLoops();
        }
    }

    public override void _Ready()
    {
        base._Ready();
        Instance = this;
        _audioEnabled = DisplayServer.GetName() != "headless";
        if (_audioEnabled)
            AllowInputProcessing = GetWindow()?.HasFocus() ?? true;
        string bus = AudioServer.GetBusIndex("Effects") >= 0 ? "Effects" : "Master";
        for (int i = 0; i < PoolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"SfxChannel_{i}", Bus = bus };
            AddChild(p);
            _pool[i] = p;
        }

        _spatialRoot = new Node3D { Name = "SpatialSfxRoot" };
        AddChild(_spatialRoot);
        for (int i = 0; i < Pool3DSize; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Name = $"Sfx3DChannel_{i}",
                Bus = bus,
                UnitSize = 4f,
                MaxDistance = DefaultSpatialMaxDistance,
                MaxDb = 3f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                PanningStrength = 1f,
            };
            _spatialRoot.AddChild(p);
            _pool3D[i] = p;
        }
        string ambientBus = AudioServer.GetBusIndex("Ambient") >= 0 ? "Ambient" : bus;
        for (int i = 0; i < _liquidChannels.Length; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Name = $"LiquidLoopChannel_{i}",
                Bus = ambientBus,
                UnitSize = 4f,
                MaxDistance = DefaultSpatialMaxDistance,
                MaxDb = 3f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                PanningStrength = 1f,
            };
            _spatialRoot.AddChild(p);
            _liquidChannels[i] = p;
        }

        _musicVoices = new AudioStreamPlayer[2];
        for (int i = 0; i < _musicVoices.Length; i++)
        {
            var p = new AudioStreamPlayer
            {
                Name = $"MusicVoice_{i}",
                Bus = AudioServer.GetBusIndex("Music") >= 0 ? "Music" : "Master",
                VolumeLinear = 0f,
            };
            AddChild(p);
            _musicVoices[i] = p;
        }

        // Unified ambient ownership: SoundManager hosts the independent
        // Music_28 (Rain Ambience) and Music_45 (Wind Ambience) layers.
        _ambientAudio = new VanillaAmbientAudio { Name = "VanillaAmbientAudio" };
        AddChild(_ambientAudio);
        _liquidAmbience = new VanillaLiquidAmbience { Name = "VanillaLiquidAmbience" };
        AddChild(_liquidAmbience);
        _critterAmbience = new VanillaCritterAmbience { Name = "VanillaCritterAmbience" };
        AddChild(_critterAmbience);
    }

    public override void _ExitTree()
    {
        foreach (var p in _pool)
        {
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.Stop();
            p.Stream = null;
        }
        foreach (var p in _pool3D)
        {
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.Stop();
            p.Stream = null;
        }
        foreach (var p in _liquidChannels)
        {
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.Stop();
            p.Stream = null;
        }
        Array.Clear(_liquidActive, 0, _liquidActive.Length);
        Array.Clear(_liquidRemaining, 0, _liquidRemaining.Length);
        foreach (var p in _musicVoices)
        {
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.Stop();
            p.Stream = null;
        }
        if (_ambientAudio != null && GodotObject.IsInstanceValid(_ambientAudio))
            _ambientAudio.StopAllVoices();
        _singleInstanceRemaining.Clear();
        _restartRemaining.Clear();
        _restartVoiceIndex.Clear();
        _trackedSoundLifetimes.Clear();
        for (int i = 0; i < _trackedLoopedSounds.Count; i++)
        {
            var voice = _trackedLoopedSounds[i].Voice;
            if (voice == null || !GodotObject.IsInstanceValid(voice)) continue;
            voice.Stop();
            voice.Stream = null;
        }
        _trackedLoopedSounds.Clear();
        Array.Fill(_spatialChannelKeys, string.Empty);
        if (Instance == this) Instance = null;
        base._ExitTree();
    }

    // ── Catalog / cast ────────────────────────────────────────────────

    private static string[] BuildSoundCatalog()
    {
        if (_soundCatalogCache != null) return _soundCatalogCache;
        var names = new List<string>();
        foreach (string file in DirAccess.GetFilesAt("res://resources/sounds"))
        {
            if (!file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) continue;
            names.Add(file[..^4]);
        }
        names.Sort(StringComparer.Ordinal);
        _soundCatalogCache = names.ToArray();
        return _soundCatalogCache;
    }

    private static string[] BuildMusicCatalog()
    {
        if (_musicCatalogCache != null) return _musicCatalogCache;
        var files = new List<string>();
        foreach (string file in DirAccess.GetFilesAt("res://resources/music"))
        {
            if (!file.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) continue;
            files.Add(file);
        }
        files.Sort(StringComparer.Ordinal);
        _musicCatalogCache = files.ToArray();
        return _musicCatalogCache;
    }

    /// <summary>All sound names under <c>res://resources/sounds</c> without extension.</summary>
    public string[] GetSoundCatalog() => (string[])BuildSoundCatalog().Clone();

    /// <summary>All music filenames under <c>res://resources/music</c> with extension.</summary>
    public string[] GetMusicCatalog() => (string[])BuildMusicCatalog().Clone();

    public int SoundCatalogCount => BuildSoundCatalog().Length;
    public int MusicCatalogCount => BuildMusicCatalog().Length;

    public bool ContainsSound(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return ResourceLoader.Exists($"res://resources/sounds/{name}.wav");
    }

    public bool ContainsMusicFile(string file)
    {
        if (string.IsNullOrWhiteSpace(file)) return false;
        if (file.StartsWith("res://", StringComparison.Ordinal))
            return ResourceLoader.Exists(file);
        string normalized = file.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? file : $"{file}.ogg";
        return ResourceLoader.Exists($"res://resources/music/{normalized}");
    }

    /// <summary>
    /// Resolve a vanilla MusicID cue to its file. Cues 1/3 use the two special overworld files;
    /// every other available cue uses <c>Music_{cue}.ogg</c>. Missing cues return empty.
    /// </summary>
    public static string ResolveMusicFileForCue(int cue)
    {
        if (cue == 1) return "03 Overworld Day.ogg";
        if (cue == 3) return "01 Overworld Night.ogg";
        if (cue <= 0 || cue >= 105) return string.Empty;
        string file = $"Music_{cue}.ogg";
        return ResourceLoader.Exists($"res://resources/music/{file}") ? file : string.Empty;
    }

    public string ResolveMusicCueFile(int cue) => ResolveMusicFileForCue(cue);

    private static AudioStreamOggVorbis? LoadMusicStream(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string path = file.StartsWith("res://", StringComparison.Ordinal)
            ? file : $"res://resources/music/{file}";
        if (!ResourceLoader.Exists(path)) return null;
        var stream = ResourceLoader.Load(path) as AudioStreamOggVorbis;
        if (stream == null) return null;
        stream.Loop = true;
        return stream;
    }

    // ── 2D pooled SFX ────────────────────────────────────────────────

    public void PlaySound(string soundName, float volumeDb = 0f, float pitchJitter = 0.08f) =>
        PlaySoundInternal(soundName, volumeDb, pitchJitter, 0f, 1f);

    private void PlaySoundInternal(string soundName, float volumeDb, float pitchJitter,
        float pitchOffset, float volumeScale)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        bool ambient = IsAmbientSoundName(soundName);
        float effectiveScale = ambient ? ApplyAmbientVolume(volumeScale) : ApplySoundVolume(volumeScale);
        float effectiveDb = volumeDb + Mathf.LinearToDb(Mathf.Max(effectiveScale, 0.0001f));
        PlayedCount++;
        LastPlayedSound = soundName;
        LastPlayedVolumeScale = effectiveScale;
        LastPlayedVolumeDb = effectiveDb;
        LastPlayedPitchOffset = pitchOffset;
        LastPlayedPitchJitter = pitchJitter;
        LastSoundBus = ResolveSfxBus(ambient);
        // Headless test/server runs keep the pool silent: there is no listener, and
        // skipping playback avoids audio-thread teardown races at process exit.
        if (!_audioEnabled) return;
        var stream = LocalAssets.Sound(soundName);
        if (stream == null) return;

        var ch = _pool[_cursor];
        _cursor = (_cursor + 1) % PoolSize;
        if (!GodotObject.IsInstanceValid(ch)) return;

        ch.Bus = LastSoundBus;
        ch.Stream = stream;
        ch.VolumeDb = effectiveDb;
        ch.PitchScale = 1f + pitchOffset + (float)GD.RandRange(-pitchJitter, pitchJitter);
        ch.Play();
    }

    public static void Play(string soundName, float volumeDb = 0f, float pitchJitter = 0.08f) =>
        Instance?.PlaySound(soundName, volumeDb, pitchJitter);

    // ── 3D pooled SFX ────────────────────────────────────────────────

    /// <summary>
    /// Positional pooled SFX. Works in headless tests for routing telemetry; playback is skipped
    /// without an audio display. Reuses the 24-voice ring buffer to avoid node churn during combat.
    /// </summary>
    public void PlaySound3D(string soundName, Vector3 worldPosition, float volumeDb = 0f,
        float pitchJitter = 0.08f, float maxDistance = 0f)
    {
        bool ambient = IsAmbientSoundName(soundName);
        float effectiveScale = ambient ? ApplyAmbientVolume(1f) : ApplySoundVolume(1f);
        float effectiveDb = volumeDb + Mathf.LinearToDb(Mathf.Max(effectiveScale, 0.0001f));
        PlaySound3DInternal(soundName, worldPosition, effectiveDb, pitchJitter, maxDistance, 0f,
            effectiveScale, ambient);
    }

    private static string ResolveSfxBus(bool ambient)
    {
        if (ambient && AudioServer.GetBusIndex("Ambient") >= 0) return "Ambient";
        return AudioServer.GetBusIndex("Effects") >= 0 ? "Effects" : "Master";
    }

    private void RecordSpatialPlayTelemetry(string soundName, Vector3 worldPosition,
        float volumeScale, float pitchOffset, float pitchJitter, float maxDistance,
        bool ambient, float volumeDb)
    {
        PlayedCount++;
        SpatialPlayedCount++;
        LastPlayedSound = soundName;
        LastPlayedVolumeScale = volumeScale;
        LastPlayedVolumeDb = volumeDb;
        LastPlayedPitchOffset = pitchOffset;
        LastPlayedPitchJitter = pitchJitter;
        PreviousSpatialSound = LastSpatialSound;
        PreviousSpatialPosition = LastSpatialPosition;
        LastSpatialSound = soundName;
        LastSpatialPosition = worldPosition;
        LastSpatialMaxDistance = maxDistance > 0f ? maxDistance : DefaultSpatialMaxDistance;
        LastSpatialVolumeDb = volumeDb;
        LastSpatialBus = ResolveSfxBus(ambient || IsAmbientSoundName(soundName));
    }

    private int PlaySound3DInternal(string soundName, Vector3 worldPosition, float volumeDb,
        float pitchJitter, float maxDistance, float pitchOffset, float volumeScale,
        bool ambient = false, string? restartKey = null)
    {
        if (string.IsNullOrEmpty(soundName)) return -1;
        RecordSpatialPlayTelemetry(soundName, worldPosition, volumeScale, pitchOffset,
            pitchJitter, maxDistance, ambient, volumeDb);
        var stream = LocalAssets.Sound(soundName);
        if (stream == null)
        {
            SpatialMissingCount++;
            return -1;
        }
        int channelIndex = _cursor3D;
        var ch = _pool3D[channelIndex];
        _cursor3D = (_cursor3D + 1) % Pool3DSize;
        _pool3DGenerations[channelIndex]++;
        _spatialChannelKeys[channelIndex] = restartKey ?? string.Empty;
        if (restartKey != null)
            _restartVoiceIndex[restartKey] = channelIndex;
        if (!_audioEnabled) return channelIndex;
        if (!GodotObject.IsInstanceValid(ch)) return channelIndex;

        ch.Bus = LastSpatialBus;
        ch.Stream = stream;
        ch.VolumeDb = volumeDb;
        ch.PitchScale = 1f + pitchOffset + (float)GD.RandRange(-pitchJitter, pitchJitter);
        ch.MaxDistance = LastSpatialMaxDistance;
        ch.GlobalPosition = worldPosition;
        ch.Play();
        return channelIndex;
    }

    public static void PlayAt(string soundName, Vector3 worldPosition, float volumeDb = 0f,
        float pitchJitter = 0.08f, float maxDistance = 0f) =>
        Instance?.PlaySound3D(soundName, worldPosition, volumeDb, pitchJitter, maxDistance);

    private Vector3 DefaultSpatialOrigin(bool preferBoss)
    {
        var main = GetParent() as Main ?? GetTree()?.CurrentScene as Main;
        if (preferBoss && GetTree() != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead)
                    return boss.GlobalPosition;
            }
        }
        if (main?.Player != null && GodotObject.IsInstanceValid(main.Player))
            return main.Player.GlobalPosition;
        return Vector3.Zero;
    }

    private static void PlaySpatial(string soundName, Vector3? position, float volumeDb,
        float pitchJitter, bool preferBoss = false)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return;
        Vector3 origin = position ?? inst.DefaultSpatialOrigin(preferBoss);
        inst.PlaySound3D(soundName, origin, volumeDb, pitchJitter);
    }

    /// <summary>
    /// Play a vanilla LegacySoundPlayer <c>(type, style)</c> effect through the
    /// pooled spatial bus, applying its source volume/pitch rules.
    /// </summary>
    public void PlayLegacy(int type, int style, Vector3 position) =>
        PlayLegacyWithRoll(type, style, position, 1f, 0f, 0f, null);

    public void PlayLegacy(int type, int style, Vector3 position, float volumeScale, float pitchOffset, float volumeDb) =>
        PlayLegacyWithRoll(type, style, position, volumeScale, pitchOffset, volumeDb, null);

    /// <summary>C# helper with optional position and deterministic roll hook.</summary>
    internal LegacySoundResolution? PlayLegacyWithRoll(
        int type,
        int style,
        Vector3? position,
        float volumeScale,
        float pitchOffset,
        float volumeDb,
        Func<int, int, int>? nextInt)
    {
        if (type == 12 && !AllowInputProcessing) return null;
        // Vanilla LegacySoundPlayer.PlaySound early gate: Main.soundVolume == 0
        // drops every type except liquid/duck ambience 30..35.
        if (GameSettings.SoundVolume <= 0f && !(type is >= 30 and <= 35))
            return null;
        bool ambientScaled = VanillaLegacySoundCatalog.DoesSoundScaleWithAmbientVolume(type);
        if (!AllowInputProcessing && ambientScaled &&
            !(type is >= 30 and <= 35 || type == 39))
            return null;
        var resolved = VanillaLegacySoundCatalog.Resolve(
            type, style, nextInt, MusicPitch, KiteSoundPitch, StarGame);
        if (resolved == null) return null;
        var resolution = resolved.Value;
        if (ambientScaled)
        {
            // Vanilla LegacySoundPlayer multiplies ambient-scaled legacy volume by
            // Main.ambientVolume * (QuietAmbientSounds ? 0 : 1), clamps to 1, and
            // drops zero volume unless the type is 30..35/39.
            float effective = Mathf.Min(1f,
                resolution.VolumeScale * AmbientVolumeScale *
                (AllowInputProcessing ? 1f : 0f));
            if (effective <= 0f && !(type is >= 30 and <= 35) && type != 39)
                return null;
            resolution = resolution with { VolumeScale = effective };
        }
        else
        {
            // Non-ambient legacy sounds multiply by Main.soundVolume before the
            // per-style/clamp checks; Effects bus is routing-only unity now.
            float effective = ApplySoundVolume(resolution.VolumeScale);
            if (effective <= 0f)
                return null;
            resolution = resolution with { VolumeScale = effective };
        }
        if (type is 34 or 35)
        {
            // LegacySoundPlayer cases 34/35 (Liquid_0/Liquid_1) multiply the
            // resolved volume by 1 - Main.shimmerAlpha and treat <= 0 as stopped.
            var main = GetParent() as Main ?? GetTree()?.CurrentScene as Main;
            float shimmerAlpha = Mathf.Clamp(main?.WorldEvents?.ShimmerAlpha ?? 0f, 0f, 1f);
            float effective = resolution.VolumeScale * (1f - shimmerAlpha);
            if (effective <= 0f)
            {
                StopLiquidLoop(type - 34);
                return null;
            }
            resolution = resolution with { VolumeScale = effective };
        }
        if (type == 41)
        {
            // LegacySoundPlayer case 41 overwrites Volume with 1/(1+distancePixels)
            // measured from the local player position, then applies volumeScale.
            float distancePx = ResolveVanillaPlayerDistancePixels(position);
            resolution = resolution with
            {
                VolumeScale = VanillaLegacySoundCatalog.MoonLordCryVolumeScale(distancePx),
            };
        }
        bool played = PlayResolution(
            resolution,
            position,
            volumeScale,
            pitchOffset,
            volumeDb,
            ambient: VanillaLegacySoundCatalog.DoesSoundScaleWithAmbientVolume(type));
        return played ? resolution : null;
    }

    /// <summary>
    /// LegacySoundPlayer case 41: Vector2(x,y) - Main.player[myPlayer].position in
    /// vanilla 2D pixels. Player.position is the 20x42 hitbox top-left; 3D mapping uses
    /// world X/Y only (depth Z ignored) with the player capsule center as hitbox center.
    /// </summary>
    public static Vector3 ComputeVanillaPlayerTopLeftWorld(Vector3 playerCenterWorld)
    {
        float px = VanillaLegacySoundCatalog.VanillaPixelsPerWorldUnit;
        return playerCenterWorld + new Vector3(
            -VanillaPlayerWidthPixels * 0.5f / px,
            VanillaPlayerHeightPixels * 0.5f / px,
            0f);
    }

    public static float ComputeVanilla2DTopLeftDistancePixels(Vector3 sourceWorld, Vector3 playerCenterWorld)
    {
        Vector3 topLeft = ComputeVanillaPlayerTopLeftWorld(playerCenterWorld);
        float px = VanillaLegacySoundCatalog.VanillaPixelsPerWorldUnit;
        float dx = (sourceWorld.X - topLeft.X) * px;
        float dy = (sourceWorld.Y - topLeft.Y) * px;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private float ResolveVanillaPlayerDistancePixels(Vector3? position)
    {
        var main = GetParent() as Main ?? GetTree()?.CurrentScene as Main;
        if (main?.Player == null || !GodotObject.IsInstanceValid(main.Player))
            return 0f;
        Vector3 playerCenter = main.Player.GlobalPosition;
        Vector3 topLeft = ComputeVanillaPlayerTopLeftWorld(playerCenter);
        Vector3 source = position ?? topLeft;
        return ComputeVanilla2DTopLeftDistancePixels(source, playerCenter);
    }

    /// <summary>
    /// Vanilla LegacySoundPlayer cases 34/35: dedicated Liquid_0/Liquid_1 loops.
    /// Existing Playing instances receive in-place Volume/Pitch/Pan updates (no new
    /// Play, no pooled voice); zero volume or missing coordinates stop the channel.
    /// </summary>
    private bool PlayLiquidLoop(
        LegacySoundResolution resolution,
        int channel,
        Vector3? position,
        float volumeScale,
        float pitchOffset,
        float volumeDb,
        bool ambient)
    {
        if (channel < 0 || channel >= _liquidChannels.Length) return false;
        if (position == null)
        {
            StopLiquidLoop(channel);
            return false;
        }
        float totalScale = resolution.VolumeScale * volumeScale;
        if (totalScale <= 0f)
        {
            StopLiquidLoop(channel);
            return false;
        }
        float finalPitch = pitchOffset + resolution.PitchOffset;
        Vector3 worldPos = position.Value;
        var channelPlayer = _liquidChannels[channel];
        bool aliveVoice = _audioEnabled && channelPlayer != null &&
            GodotObject.IsInstanceValid(channelPlayer) && channelPlayer.Playing;
        bool alreadyPlaying = _liquidActive[channel] && _liquidRemaining[channel] > 0f &&
            (!_audioEnabled || aliveVoice);
        if (alreadyPlaying)
        {
            ApplyLiquidLoopVoice(
                channel,
                channelPlayer,
                resolution.Sound,
                worldPos,
                totalScale,
                finalPitch,
                resolution.PitchJitter,
                volumeDb,
                ambient,
                restartStream: false);
            _liquidVolumeScale[channel] = totalScale;
            _liquidPitchOffset[channel] = finalPitch;
            _liquidPosition[channel] = worldPos;
            RecordSpatialLoopUpdate(resolution.Sound, worldPos, totalScale, finalPitch,
                resolution.PitchJitter, ambient,
                volumeDb + Mathf.LinearToDb(Mathf.Max(totalScale, 0.0001f)));
            LiquidLoopUpdateCount++;
            return true;
        }

        var stream = LocalAssets.Sound(resolution.Sound);
        float length = stream != null && stream.GetLength() > 0.0
            ? (float)stream.GetLength() : 0f;
        RecordSpatialPlayTelemetry(resolution.Sound, worldPos, totalScale, finalPitch,
            resolution.PitchJitter, 0f, ambient,
            volumeDb + Mathf.LinearToDb(Mathf.Max(totalScale, 0.0001f)));
        if (stream == null)
            SpatialMissingCount++;
        ApplyLiquidLoopVoice(
            channel,
            channelPlayer,
            resolution.Sound,
            worldPos,
            totalScale,
            finalPitch,
            resolution.PitchJitter,
            volumeDb,
            ambient,
            restartStream: true);
        _liquidActive[channel] = length > 0f;
        _liquidRemaining[channel] = length;
        _liquidVolumeScale[channel] = totalScale;
        _liquidPitchOffset[channel] = finalPitch;
        _liquidPosition[channel] = worldPos;
        _liquidSound[channel] = resolution.Sound;
        LiquidLoopStartCount++;
        return true;
    }

    private void ApplyLiquidLoopVoice(
        int channel,
        AudioStreamPlayer3D channelPlayer,
        string soundName,
        Vector3 worldPos,
        float totalScale,
        float finalPitch,
        float pitchJitter,
        float volumeDb,
        bool ambient,
        bool restartStream)
    {
        _liquidSound[channel] = soundName;
        if (!_audioEnabled || channelPlayer == null ||
            !GodotObject.IsInstanceValid(channelPlayer)) return;
        var stream = LocalAssets.Sound(soundName);
        if (stream == null) return;
        channelPlayer.Bus = ResolveSfxBus(ambient || IsAmbientSoundName(soundName));
        if (restartStream)
        {
            channelPlayer.Stream = stream;
            channelPlayer.PitchScale = 1f + finalPitch +
                (float)GD.RandRange(-pitchJitter, pitchJitter);
        }
        else
        {
            channelPlayer.PitchScale = 1f + finalPitch;
        }
        channelPlayer.VolumeDb = volumeDb +
            Mathf.LinearToDb(Mathf.Max(totalScale, 0.0001f));
        channelPlayer.MaxDistance = DefaultSpatialMaxDistance;
        channelPlayer.GlobalPosition = worldPos;
        if (restartStream)
            channelPlayer.Play();
    }

    private void RecordSpatialLoopUpdate(
        string soundName, Vector3 worldPos, float volumeScale, float pitchOffset,
        float pitchJitter, bool ambient, float volumeDb)
    {
        LastPlayedSound = soundName;
        LastPlayedVolumeScale = volumeScale;
        LastPlayedVolumeDb = volumeDb;
        LastPlayedPitchOffset = pitchOffset;
        LastPlayedPitchJitter = pitchJitter;
        LastSpatialSound = soundName;
        LastSpatialPosition = worldPos;
        LastSpatialMaxDistance = DefaultSpatialMaxDistance;
        LastSpatialVolumeDb = volumeDb;
        LastSpatialBus = ResolveSfxBus(ambient || IsAmbientSoundName(soundName));
    }

    private void StopLiquidLoop(int channel)
    {
        if (channel < 0 || channel >= _liquidChannels.Length) return;
        var channelPlayer = _liquidChannels[channel];
        bool wasPlaying = _liquidActive[channel] ||
            (channelPlayer != null && GodotObject.IsInstanceValid(channelPlayer) && channelPlayer.Playing);
        _liquidActive[channel] = false;
        _liquidRemaining[channel] = 0f;
        if (channelPlayer != null && GodotObject.IsInstanceValid(channelPlayer))
        {
            channelPlayer.Stop();
            channelPlayer.Stream = null;
        }
        if (wasPlaying)
            LiquidLoopStopCount++;
    }

    /// <summary>Vanilla LegacySoundPlayer.StopAmbientSounds: stop Liquid_0/Liquid_1.</summary>
    public void StopLegacyLiquidLoops()
    {
        for (int i = 0; i < _liquidChannels.Length; i++)
            StopLiquidLoop(i);
    }

    private bool PlayResolution(
        LegacySoundResolution resolution,
        Vector3? position,
        float volumeScale,
        float pitchOffset,
        float volumeDb,
        bool ambient = false) =>
        PlayResolution(resolution, position, volumeScale, pitchOffset, volumeDb, ambient, out _);

    private bool PlayResolution(
        LegacySoundResolution resolution,
        Vector3? position,
        float volumeScale,
        float pitchOffset,
        float volumeDb,
        bool ambient,
        out int spatialChannel)
    {
        spatialChannel = -1;
        if (resolution.LiquidChannel >= 0)
        {
            return PlayLiquidLoop(
                resolution,
                resolution.LiquidChannel,
                position,
                volumeScale,
                pitchOffset,
                volumeDb,
                ambient);
        }
        string? restartKey = null;
        if (!string.IsNullOrEmpty(resolution.BlockedBySingleInstanceGroup) &&
            _singleInstanceRemaining.TryGetValue(
                resolution.BlockedBySingleInstanceGroup, out float blockedRemaining) &&
            blockedRemaining > 0f)
        {
            SingleInstanceSuppressedCount++;
            return false;
        }
        if (resolution.SingleInstance)
        {
            string key = resolution.SingleInstanceGroup ?? resolution.Sound;
            if (_singleInstanceRemaining.TryGetValue(key, out float activeRemaining) && activeRemaining > 0f)
            {
                SingleInstanceSuppressedCount++;
                return false;
            }
            var stream = LocalAssets.Sound(resolution.Sound);
            if (stream != null && stream.GetLength() > 0.0)
                _singleInstanceRemaining[key] = (float)stream.GetLength();
        }
        else if (resolution.RestartPrevious)
        {
            restartKey = resolution.RestartGroup ?? resolution.Sound;
            bool hadLiveVoice = false;
            if (_restartVoiceIndex.TryGetValue(restartKey, out int oldIndex) &&
                oldIndex >= 0 && oldIndex < Pool3DSize &&
                _spatialChannelKeys[oldIndex] == restartKey)
            {
                var oldVoice = _pool3D[oldIndex];
                if (GodotObject.IsInstanceValid(oldVoice))
                {
                    hadLiveVoice = oldVoice.Playing;
                    oldVoice.Stop();
                }
                _spatialChannelKeys[oldIndex] = string.Empty;
            }
            bool hadLogicalVoice = _restartRemaining.TryGetValue(restartKey, out float oldRemaining) && oldRemaining > 0f;
            if (hadLiveVoice || hadLogicalVoice)
                RestartPreviousCount++;
            var stream = LocalAssets.Sound(resolution.Sound);
            if (stream != null && stream.GetLength() > 0.0)
                _restartRemaining[restartKey] = (float)stream.GetLength();
        }
        float totalScale = resolution.VolumeScale * volumeScale;
        float scaledDb = volumeDb + Mathf.LinearToDb(Mathf.Max(totalScale, 0.0001f));
        Vector3 origin = position ?? DefaultSpatialOrigin(preferBoss: false);
        spatialChannel = PlaySound3DInternal(
            resolution.Sound,
            origin,
            scaledDb,
            resolution.PitchJitter,
            0f,
            pitchOffset + resolution.PitchOffset,
            totalScale,
            ambient,
            restartKey);
        return true;
    }

    /// <summary>
    /// Play an item's vanilla <c>Item.UseSound</c> resolved from data-pack
    /// metadata (Item style variations and trackable variation pools included).
    /// </summary>
    public static bool PlayItemUse(string itemId) =>
        PlayItemUseWithRoll(itemId, null, 1f, 0f, 0f, null);

    public static bool PlayItemUse(string itemId, Vector3 position) =>
        PlayItemUseWithRoll(itemId, position, 1f, 0f, 0f, null);

    public static bool PlayItemUse(string itemId, Vector3 position, float volumeScale, float pitchOffset, float volumeDb) =>
        PlayItemUseWithRoll(itemId, position, volumeScale, pitchOffset, volumeDb, null);

    internal static bool PlayItemUseWithRoll(
        string? itemId,
        Vector3? position,
        float volumeScale,
        float pitchOffset,
        float volumeDb,
        Func<int, int, int>? nextInt)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return false;
        var resolution = VanillaItemUseSounds.Resolve(
            itemId, nextInt, inst.MusicPitch, inst.KiteSoundPitch, inst.StarGame);
        if (resolution == null) return false;
        // Item.UseSound uses LegacySoundPlayer type 2: apply Main.soundVolume in
        // the resolution layer; at soundVolume 0 it resolves silently and still
        // suppresses fallback swing/magic sounds.
        float effective = ApplySoundVolume(resolution.Value.VolumeScale);
        if (effective <= 0f) return true;
        // A single-instance suppression still resolves the item's UseSound; return true
        // so callers do not fall back to a different legacy swing/magic sound.
        inst.PlayResolution(resolution.Value with { VolumeScale = effective },
            position, volumeScale, pitchOffset, volumeDb);
        return true;
    }

    private static LegacyImpactCue ResolveDigCue(string blockId) => blockId switch
    {
        "Stone" or "CopperOre" or "IronOre" or "SilverOre" or "GoldOre" or "CobaltOre" or "PalladiumOre" or "MythrilOre" or "OrichalcumOre" or "AdamantiteOre" or "TitaniumOre" or "Meteorite" or "MeteoriteBrick" or "Hellstone" or "Obsidian" => new(21, 1),
        "Grass" or "Leaves" => new(6, 1),
        _ => new(0, 1),
    };

    private static void PlayDigAt(string blockId, Vector3? position)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return;
        Vector3 origin = position ?? inst.DefaultSpatialOrigin(preferBoss: false);
        PlayLegacyImpactCue(ResolveDigCue(blockId), null, origin);
    }

    public static void PlayDig(string blockId) => PlayDigAt(blockId, null);
    public static void PlayDig(string blockId, Vector3 position) => PlayDigAt(blockId, position);

    /// <summary>
    /// Vanilla <c>SoundEngine.PlaySound(LegacySoundStyle type, ...)</c>: looks up the
    /// SoundID field metadata, rolls a variation in [BaseStyle, BaseStyle+Variations),
    /// applies the style's volume multiplier and GetRandomPitch range
    /// [-PitchVariance/2, +PitchVariance/2].
    /// </summary>
    public static bool PlaySoundIdStyle(string fieldName) =>
        PlaySoundIdStyleCore(fieldName, null, 1f, 0f);

    public static bool PlaySoundIdStyle(string fieldName, Vector3 position) =>
        PlaySoundIdStyleCore(fieldName, position, 1f, 0f);

    public static bool PlaySoundIdStyle(string fieldName, Vector3 position,
        float volumeScale, float pitchOffset) =>
        PlaySoundIdStyleCore(fieldName, position, volumeScale, pitchOffset);

    private static bool PlaySoundIdStyleCore(string fieldName, Vector3? position,
        float volumeScale, float pitchOffset)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return false;
        if (!VanillaSoundIdStyles.TryGet(fieldName, out var style)) return false;
        int styleIndex = style.BaseStyle;
        if (style.Variations > 1)
            styleIndex += GD.RandRange(0, style.Variations - 1);
        float variance = Mathf.Max(0f, style.PitchVariance);
        float randomPitch = variance > 0f
            ? (float)GD.RandRange(-variance * 0.5f, variance * 0.5f)
            : 0f;
        var played = inst.PlayLegacyWithRoll(
            style.SoundId,
            styleIndex,
            position,
            style.Volume * volumeScale,
            pitchOffset + randomPitch,
            0f,
            null);
        return played != null;
    }

    /// <summary>
    /// Vanilla <c>SoundEngine.PlayTrackedSound(Style)</c> (no position, no maxInstances
    /// gate) for a generated SoundID field. Trackable ActiveSound styles only.
    /// </summary>
    public static bool PlayTrackedSoundIdStyle(string fieldName) =>
        PlayTrackedSoundIdStyleHandleCore(fieldName, null, checkMaxInstances: false, 1f) >= 0;

    /// <summary>
    /// Vanilla <c>SoundEngine.PlayTrackedSound(Style, position)</c>: enforces
    /// <c>MaxTrackedInstances</c> against currently playing instances of the same
    /// SoundID field, applies the style's SoundType volume (Sound/Ambient/Music),
    /// style volume, and half-range PitchVariance.
    /// </summary>
    public static bool PlayTrackedSoundIdStyle(string fieldName, Vector3 position) =>
        PlayTrackedSoundIdStyleHandleCore(fieldName, position, checkMaxInstances: true, 1f) >= 0;

    public static bool PlayTrackedSoundIdStyle(string fieldName, Vector3 position,
        float volumeScale) =>
        PlayTrackedSoundIdStyleHandleCore(fieldName, position, checkMaxInstances: true, volumeScale) >= 0;

    public static int PlayTrackedSoundIdStyleHandle(string fieldName, Vector3 position) =>
        PlayTrackedSoundIdStyleHandleCore(fieldName, position, checkMaxInstances: true, 1f);

    public static int PlayTrackedSoundIdStyleHandle(string fieldName) =>
        PlayTrackedSoundIdStyleHandleCore(fieldName, null, checkMaxInstances: false, 1f);

    /// <summary>
    /// Convenience lookup by unique trackable base asset name (for example
    /// <c>dd2_goblin_hurt</c>). Ambiguous base names are intentionally rejected.
    /// </summary>
    public static bool PlayTrackedSoundBySoundName(string soundName, Vector3 position)
    {
        if (!VanillaSoundIdStyles.TryFindTrackableBySoundName(soundName, out var style))
            return false;
        return PlayTrackedSoundIdStyleHandleCore(style.Field, position, checkMaxInstances: true, 1f) >= 0;
    }

    public static bool PlayTrackedSoundBySoundName(string soundName)
    {
        if (!VanillaSoundIdStyles.TryFindTrackableBySoundName(soundName, out var style))
            return false;
        return PlayTrackedSoundIdStyleHandleCore(style.Field, null, checkMaxInstances: false, 1f) >= 0;
    }

    /// <summary>
    /// Returns true when <paramref name="soundName"/> resolves to a unique trackable
    /// style and was handled (even if maxInstances suppressed playback); false lets
    /// legacy callers fall back to their one-shot resolution.
    /// </summary>
    public static bool TryPlayTrackedSoundBySoundName(string soundName, Vector3 position)
    {
        if (!VanillaSoundIdStyles.TryFindTrackableBySoundName(soundName, out var style))
            return false;
        PlayTrackedSoundIdStyleHandleCore(style.Field, position, checkMaxInstances: true, 1f);
        return true;
    }

    private static int PlayTrackedSoundIdStyleHandleCore(string fieldName, Vector3? position,
        bool checkMaxInstances, float volumeScale)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return -1;
        if (!VanillaSoundIdStyles.TryGet(fieldName, out var style) || style.SoundId != 42)
            return -1;
        if (checkMaxInstances && style.MaxInstances > 0 &&
            inst.GetActiveTrackedSoundCount(fieldName) >= style.MaxInstances)
        {
            inst.TrackedSoundSuppressedCount++;
            return -1;
        }
        int styleIndex = style.BaseStyle;
        if (style.Variations > 1)
            styleIndex += GD.RandRange(0, style.Variations - 1);
        string sound = VanillaLegacySoundCatalog.TrackableSoundName(styleIndex);
        if (string.IsNullOrEmpty(sound)) return -1;
        float variance = Mathf.Max(0f, style.PitchVariance);
        float randomPitch = variance > 0f
            ? (float)GD.RandRange(-variance * 0.5f, variance * 0.5f)
            : 0f;
        float volumeOverride = Mathf.Max(0f, volumeScale);
        float effectiveVolume = ComputeTrackedTypeVolume(
            style.Volume * volumeOverride, style.SoundType);
        var resolution = new LegacySoundResolution(sound, effectiveVolume);
        bool played = inst.PlayResolution(
            resolution,
            position,
            1f,
            randomPitch,
            0f,
            style.SoundType == "Ambient",
            out int spatialChannel);
        if (!played) return -1;
        var stream = LocalAssets.Sound(sound);
        float length = stream != null && stream.GetLength() > 0.0
            ? (float)stream.GetLength()
            : 0.01f;
        int handle = inst._nextTrackedSoundHandle++;
        int generation = spatialChannel >= 0 && spatialChannel < Pool3DSize
            ? inst._pool3DGenerations[spatialChannel] : 0;
        inst._trackedSoundLifetimes.Add(new TrackedSoundLifetime
        {
            Handle = handle,
            ChannelIndex = spatialChannel,
            Generation = generation,
            Field = fieldName,
            Sound = sound,
            Remaining = Mathf.Max(0.01f, length),
            StyleVolume = style.Volume,
            VolumeOverride = volumeOverride,
            SoundType = style.SoundType,
            EffectiveVolume = effectiveVolume,
            Position = position ?? inst.DefaultSpatialOrigin(preferBoss: false),
        });
        inst.TrackedSoundStartCount++;
        return handle;
    }

    private static float ComputeTrackedTypeVolume(float baseVolume, string soundType)
    {
        float typeScale = soundType switch
        {
            "Ambient" => AmbientVolumeScale,
            "Music" => MusicVolumeScale,
            _ => SoundVolumeScale,
        };
        return Mathf.Clamp(baseVolume * typeScale, 0f, 1f);
    }

    /// <summary>
    /// Vanilla <c>SoundEngine.PlayTrackedLoopedSound(Style, position)</c> without a
    /// condition: loops until StopTrackedSound(handle)/StopTrackedSounds().
    /// </summary>
    public static int PlayTrackedLoopedSoundIdStyle(string fieldName, Vector3 position) =>
        PlayTrackedLoopedSoundIdStyleCore(fieldName, position, default, false, 1f, null);

    public static int PlayTrackedLoopedSoundIdStyle(string fieldName, Vector3 position,
        Callable condition) =>
        PlayTrackedLoopedSoundIdStyleCore(fieldName, position, condition, true, 1f, null);

    public static int PlayTrackedLoopedSoundIdStyle(string fieldName, Vector3 position,
        Callable condition, float volumeScale, Node3D? follow) =>
        PlayTrackedLoopedSoundIdStyleCore(fieldName, position, condition, true, volumeScale, follow);

    private static int PlayTrackedLoopedSoundIdStyleCore(string fieldName, Vector3 position,
        Callable condition, bool hasCondition, float volumeScale, Node3D? follow)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return -1;
        if (!VanillaSoundIdStyles.TryGet(fieldName, out var style) || style.SoundId != 42)
            return -1;
        int styleIndex = style.BaseStyle;
        if (style.Variations > 1)
            styleIndex += GD.RandRange(0, style.Variations - 1);
        string sound = VanillaLegacySoundCatalog.TrackableSoundName(styleIndex);
        if (string.IsNullOrEmpty(sound)) return -1;
        var sourceStream = LocalAssets.Sound(sound);
        if (sourceStream == null) return -1;
        AudioStream? loopStream = sourceStream.Duplicate() as AudioStream;
        if (loopStream is AudioStreamWav wav)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = Mathf.RoundToInt(wav.GetLength() * wav.MixRate);
        }
        float variance = Mathf.Max(0f, style.PitchVariance);
        float randomPitch = variance > 0f
            ? (float)GD.RandRange(-variance * 0.5f, variance * 0.5f)
            : 0f;
        int handle = inst._nextTrackedSoundHandle++;
        bool ambient = style.SoundType == "Ambient";
        var entry = new TrackedLoopedSound
        {
            Handle = handle,
            Field = fieldName,
            Sound = sound,
            Condition = condition,
            HasCondition = hasCondition,
            Follow = follow,
            StyleVolume = style.Volume,
            BaseVolume = style.Volume * Mathf.Max(0f, volumeScale),
            SoundType = style.SoundType,
            Position = position,
        };
        entry.EffectiveVolume = ComputeTrackedTypeVolume(entry.BaseVolume, entry.SoundType);
        var voice = new AudioStreamPlayer3D
        {
            Name = $"TrackedLoop_{handle}",
            Stream = loopStream,
            Bus = ResolveSfxBus(ambient || IsAmbientSoundName(sound)),
            UnitSize = 4f,
            MaxDistance = DefaultSpatialMaxDistance,
            MaxDb = 3f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            PanningStrength = 1f,
            VolumeDb = Mathf.LinearToDb(Mathf.Max(entry.EffectiveVolume, 0.0001f)),
            PitchScale = 1f + randomPitch,
        };
        entry.Voice = voice;
        inst._spatialRoot.AddChild(voice);
        voice.GlobalPosition = position;
        if (inst._audioEnabled) voice.Play();
        inst._trackedLoopedSounds.Add(entry);
        inst.RecordSpatialPlayTelemetry(sound, position, entry.EffectiveVolume, randomPitch,
            0f, 0f, ambient, Mathf.LinearToDb(Mathf.Max(entry.EffectiveVolume, 0.0001f)));
        inst.TrackedSoundStartCount++;
        return handle;
    }

    // Vanilla WorldGen.KillTile_PlaySounds tile classification (1.4.6.2).
    private static readonly HashSet<int> TinkTiles =
    [
        1, 6, 7, 8, 9, 22, 140, 25, 37, 38, 39, 41, 43, 44, 45, 46, 47, 48, 56, 58,
        63, 64, 65, 66, 67, 68, 75, 76, 107, 108, 111, 117, 118, 119, 120, 121, 122,
        150, 151, 152, 153, 154, 155, 156, 160, 161, 166, 167, 168, 169, 175, 176, 177,
        203, 202, 204, 206, 211, 221, 222, 223, 226, 248, 249, 250, 272, 273, 274, 478,
        284, 325, 346, 347, 348, 350, 367, 357, 368, 369, 370, 407, 472, 473, 500, 501,
        502, 503, 546, 557, 566, 618, 408, 409, 669, 670, 671, 672, 673, 674, 675, 676,
        677, 678, 679, 680, 681, 682, 683, 684, 685, 686, 687, 689, 688, 690, 691, 692,
        726, 749, 747, 743, 735, 737, 745, 750, 733, 472, 473,
    ];

    private static readonly HashSet<int> GrassSoundTiles =
    [
        518, 519, 528, 529, 549, 637, 638, 636, 705, 3, 110, 24, 254, 82, 83, 84,
        384, 227, 32, 51, 697, 52, 61, 703, 62, 69, 655, 71, 73, 74, 113, 115, 184, 192,
        205, 233, 352, 382, 624, 656, 700, 701, 201,
    ];

    private static readonly HashSet<int> LiquidShatterTiles =
        [13, 54, 326, 327, 328, 329, 345, 458, 459, 507, 508, 708, 748];

    private static readonly HashSet<int> CoinSoundTiles = [330, 331, 332, 333];

    private readonly record struct LegacyImpactCue(
        int Type, int Style, int VariantCount = 0, bool PickStyle = false);

    private static int NormalizeRoll(int count, int? roll) =>
        ((roll ?? GD.RandRange(0, count - 1)) % count + count) % count;

    private static Func<int, int, int>? RollNextInt(int? roll)
    {
        if (roll == null) return null;
        int rollValue = roll.Value;
        return (min, max) =>
        {
            int count = max - min;
            if (count <= 0) return min;
            return min + ((rollValue % count) + count) % count;
        };
    }

    private static LegacySoundResolution? ResolveImpactLegacy(LegacyImpactCue cue, int? roll)
    {
        int style = cue.PickStyle
            ? cue.Style + NormalizeRoll(cue.VariantCount, roll)
            : cue.Style;
        return VanillaLegacySoundCatalog.Resolve(cue.Type, style, RollNextInt(roll));
    }

    private static bool TryResolveTileImpactCue(int tileId, bool broke, int frameX,
        out LegacyImpactCue cue)
    {
        if (tileId == 138)
        {
            cue = default;
            return false;
        }
        if (tileId is 127 or 623)
            cue = new(2, 27);
        else if (tileId is 147 or 224)
            cue = new(2, 48, VariantCount: 2, PickStyle: true);
        else if (tileId is 161 or 163 or 164 or 200 or 541 or 736)
            cue = new(2, 50);
        else if (tileId == 530)
            cue = frameX < 270 ? new(6, 1) : new(0, 1);
        else if (GrassSoundTiles.Contains(tileId))
            cue = new(6, 1);
        else if (tileId is 481 or 482 or 483)
            cue = new(2, 127);
        else if (tileId == 485)
            cue = new(4, 11);
        else if (TinkTiles.Contains(tileId))
            cue = new(21, 1);
        else if (tileId == 666)
            cue = new(2, 177);
        else if (tileId == 739)
            cue = new(3, 25);
        else if (tileId is 231 or 195 or 474)
            cue = new(4, 1);
        else if (tileId is 26 or 695)
            cue = frameX >= 54 ? new(4, 1) : new(0, 1);
        else if (tileId == 314)
            cue = new(2, 52);
        else if (CoinSoundTiles.Contains(tileId))
            cue = new(18, 1);
        else if (tileId is 162 or 385 or 129)
            cue = broke ? new(2, 27) : new(0, 1);
        else if (tileId == 165)
            cue = broke && frameX < 54 ? new(2, 27) : new(0, 1);
        else
            cue = new(0, 1);
        return true;
    }

    private static bool TryResolveTileImpactExtraCue(int tileId, bool broke, out LegacyImpactCue cue)
    {
        if (tileId == 231)
        {
            cue = new(2, 173);
            return true;
        }
        if (broke && LiquidShatterTiles.Contains(tileId))
        {
            cue = new(13, 1);
            return true;
        }
        cue = default;
        return false;
    }

    private static void PlayLegacyImpactCue(LegacyImpactCue cue, int? roll, Vector3 position)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return;
        int style = cue.PickStyle
            ? cue.Style + NormalizeRoll(cue.VariantCount, roll)
            : cue.Style;
        inst.PlayLegacyWithRoll(cue.Type, style, position, 1f, 0f, 0f, RollNextInt(roll));
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_PlaySounds primary sound for a tile ID, hit/break state and
    /// Tile.frameX. <paramref name="roll"/> makes random variant selection deterministic in tests.
    /// </summary>
    public static string ResolveTileImpactSound(int tileId, bool broke, int? roll = null,
        int frameX = 0)
    {
        if (!TryResolveTileImpactCue(tileId, broke, frameX, out LegacyImpactCue cue))
            return string.Empty;
        return ResolveImpactLegacy(cue, roll)?.Sound ?? string.Empty;
    }

    /// <summary>Vanilla extra break-only sound(s) played after the primary tile sound.</summary>
    public static string ResolveTileImpactExtraSound(int tileId, bool broke)
    {
        if (!TryResolveTileImpactExtraCue(tileId, broke, out LegacyImpactCue cue))
            return string.Empty;
        return ResolveImpactLegacy(cue, null)?.Sound ?? string.Empty;
    }

    /// <summary>
    /// 3D positional mining impact using vanilla KillTile_PlaySounds tile mapping for both
    /// failed/cracking hits and the final break. Played through the LegacySoundPlayer
    /// resolver so source volume multipliers, pitch jitter, random rolls and restart
    /// semantics match 1.4.6.2 (unity 0 dB input; no arbitrary attenuation).
    /// </summary>
    public static void PlayTileImpact(int tileId, bool broke, Vector3 position) =>
        PlayTileImpactCore(tileId, broke, position, null, ResolveTileFrameX(position));

    public static void PlayTileImpact(int tileId, bool broke, Vector3 position, int roll) =>
        PlayTileImpactCore(tileId, broke, position, roll, ResolveTileFrameX(position));

    public static void PlayTileImpact(int tileId, bool broke, Vector3 position, int roll,
        int frameX) =>
        PlayTileImpactCore(tileId, broke, position, roll, frameX);

    private static int ResolveTileFrameX(Vector3 position)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return 0;
        var main = inst.GetParent() as Main ?? inst.GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null || main.Persistence == null) return 0;
        Vector3I cell = (Vector3I)main.Terrain.ToLocal(position).Floor();
        return main.Persistence.TryGetVoxelFrame(cell, out int frameX, out _) ? frameX : 0;
    }

    private static void PlayTileImpactCore(int tileId, bool broke, Vector3 position, int? roll,
        int frameX)
    {
        if (TryResolveTileImpactCue(tileId, broke, frameX, out LegacyImpactCue primary))
            PlayLegacyImpactCue(primary, roll, position);
        if (TryResolveTileImpactExtraCue(tileId, broke, out LegacyImpactCue extra))
            PlayLegacyImpactCue(extra, null, position);
    }

    // Vanilla WorldGen.KillWall_PlaySounds wall classification (1.4.6.2).
    private static readonly HashSet<int> WallShatterTypes =
    [
        241, 88, 89, 90, 91, 92, 93, 21, 186, 136, 137, 168, 169, 172, 226, 227,
        242, 243, 347, 365,
    ];

    private static LegacyImpactCue ResolveWallImpactCue(int wallType)
    {
        if (WallShatterTypes.Contains(wallType)) return new(13, 1);
        if (wallType is >= 63 and <= 70 or 264 or 265 or 268) return new(6, 1);
        if (wallType == 357) return new(3, 25);
        return new(0, 1);
    }

    /// <summary>Vanilla KillWall_PlaySounds sound name for a WallID.</summary>
    public static string ResolveWallImpactSound(int wallType, int? roll = null) =>
        ResolveImpactLegacy(ResolveWallImpactCue(wallType), roll)?.Sound ?? string.Empty;

    /// <summary>3D positional wall hammer impact (KillWall_PlaySounds) through the legacy resolver.</summary>
    public static void PlayWallImpact(int wallType, bool broke, Vector3 position) =>
        PlayWallImpactCore(wallType, broke, position, null);

    public static void PlayWallImpact(int wallType, bool broke, Vector3 position, int roll) =>
        PlayWallImpactCore(wallType, broke, position, roll);

    private static void PlayWallImpactCore(int wallType, bool broke, Vector3 position, int? roll) =>
        PlayLegacyImpactCue(ResolveWallImpactCue(wallType), roll, position);

    private static void PlayLegacySpatial(int type, int style, Vector3? position)
    {
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return;
        inst.PlayLegacyWithRoll(type, style, position, 1f, 0f, 0f, null);
    }

    public static void PlaySwing() => PlayLegacySpatial(2, 1, null);
    public static void PlaySwing(Vector3 position) => PlayLegacySpatial(2, 1, position);
    public static void PlayBow() => PlayLegacySpatial(2, 5, null);
    public static void PlayBow(Vector3 position) => PlayLegacySpatial(2, 5, position);
    public static void PlayMagic() => PlayMagicAt(null);
    public static void PlayMagic(Vector3 position) => PlayMagicAt(position);

    private static void PlayMagicAt(Vector3? position)
    {
        // Vanilla Projectile AI style 21 (Magical Harp) plays Item26 with
        // Main.musicPitch = ai[0] instead of the generic Item_8 cast sound. The
        // player sets MusicPitch while spawning the note; PlayItemUseOrMagic then
        // falls back here because Item 494 has no UseSound metadata.
        var inst = Instance;
        if (inst != null && GodotObject.IsInstanceValid(inst))
        {
            var main = inst.GetParent() as Main ?? inst.GetTree()?.CurrentScene as Main;
            var player = main?.Player;
            if (player != null && GodotObject.IsInstanceValid(player))
            {
                string? selectedId = player.Inventory.SelectedItem?.ItemId;
                if (selectedId == "MagicalHarp")
                {
                    inst.PlayLegacyWithRoll(2, 26, position ?? player.GlobalPosition, 1f, 0f, 0f, null);
                    return;
                }
                // SparkleGuitar plays its PlayGuitarChord sound in Player.Instruments.
                if (selectedId == "SparkleGuitar") return;
            }
        }
        PlayLegacySpatial(2, 8, position);
    }
    private static void PlayLegacyNamedResolution(int type, int style, Vector3? position) =>
        Instance?.PlayLegacyWithRoll(type, style, position, 1f, 0f, 0f, null);

    /// <summary>
    /// Resolve a canonical vanilla legacy asset name (Item_N, Dig_N, Tink_N, Menu_Tick,
    /// Mech_0, Double_Jump, Menu_Close, Splash_N, NPC_Hit_N/NPC_Killed_N, ...) through
    /// LegacySoundPlayer type/style rules. Returns false for non-legacy named assets.
    /// </summary>
    public static bool TryPlayLegacyNamedCue(string soundName) =>
        TryPlayLegacyNamedCueCore(soundName, null);

    public static bool TryPlayLegacyNamedCue(string soundName, Vector3 position) =>
        TryPlayLegacyNamedCueCore(soundName, position);

    private static bool TryPlayLegacyNamedCueCore(string soundName, Vector3? position)
    {
        if (string.IsNullOrEmpty(soundName)) return false;
        if (soundName.StartsWith("NPC_Hit_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(8), out int hitStyle))
        {
            PlayLegacyNamedResolution(3, hitStyle, position);
            return true;
        }
        if (soundName.StartsWith("NPC_Killed_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(11), out int killStyle))
        {
            PlayLegacyNamedResolution(4, killStyle, position);
            return true;
        }
        if (soundName.StartsWith("Item_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(5), out int itemStyle) &&
            itemStyle > 0 && itemStyle < VanillaLegacySoundCatalog.ItemSoundCount)
        {
            PlayLegacyNamedResolution(2, itemStyle, position);
            return true;
        }
        if (soundName.StartsWith("Zombie_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(7), out int zombieStyle) &&
            zombieStyle >= 0 && zombieStyle <= 130)
        {
            PlayLegacyNamedResolution(29, zombieStyle, position);
            return true;
        }
        if (soundName.StartsWith("Dig_", StringComparison.Ordinal))
        {
            PlayLegacyNamedResolution(0, 1, position);
            return true;
        }
        if (soundName.StartsWith("Tink_", StringComparison.Ordinal))
        {
            PlayLegacyNamedResolution(21, 1, position);
            return true;
        }
        if (soundName.StartsWith("Splash_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(7), out int splashStyle) &&
            splashStyle >= 0 && splashStyle <= 5)
        {
            PlayLegacyNamedResolution(19, splashStyle, position);
            return true;
        }
        if (soundName.StartsWith("Coin_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(5), out int coinStyle) &&
            coinStyle >= 0 && coinStyle <= 4)
        {
            PlayLegacyNamedResolution(38, 1, position);
            return true;
        }
        if (soundName.StartsWith("Drip_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(5), out int dripStyle) &&
            dripStyle >= 0 && dripStyle <= 2)
        {
            PlayLegacyNamedResolution(39, dripStyle, position);
            return true;
        }
        if (soundName.StartsWith("Roar_", StringComparison.Ordinal) &&
            int.TryParse(soundName.AsSpan(5), out int roarStyle) &&
            roarStyle >= 0 && roarStyle <= 2)
        {
            PlayLegacyNamedResolution(15, roarStyle, position);
            return true;
        }
        switch (soundName)
        {
            case "Unlock": PlayLegacyNamedResolution(22, 1, position); return true;
            case "Menu_Open": PlayLegacyNamedResolution(10, 1, position); return true;
            case "Menu_Close": PlayLegacyNamedResolution(11, 1, position); return true;
            case "Menu_Tick": PlayLegacyNamedResolution(12, 1, position); return true;
            case "Double_Jump": PlayLegacyNamedResolution(16, 1, position); return true;
            case "Mech_0": PlayLegacyNamedResolution(28, 0, position); return true;
            case "Grass": PlayLegacyNamedResolution(6, 1, position); return true;
            case "Grab": PlayLegacyNamedResolution(7, 1, position); return true;
            case "Shatter": PlayLegacyNamedResolution(13, 1, position); return true;
            case "Run": PlayLegacyNamedResolution(17, 1, position); return true;
            case "Coins": PlayLegacyNamedResolution(18, 1, position); return true;
            case "rainbow_boulder": PlayLegacyNamedResolution(42, 274, position); return true;
            default: return false;
        }
    }

    /// <summary>Play a canonical named legacy cue; unknown names are ignored.</summary>
    public static void PlayLegacyNamedCue(string soundName) =>
        _ = TryPlayLegacyNamedCueCore(soundName, null);

    public static void PlayLegacyNamedCue(string soundName, Vector3 position) =>
        _ = TryPlayLegacyNamedCueCore(soundName, position);

    public static void PlayNpcHit() => PlayLegacySpatial(3, 1, null);
    public static void PlayNpcHit(Vector3 position) => PlayLegacySpatial(3, 1, position);
    /// <summary>Vanilla <c>SoundEngine.PlaySound(SoundID.NPCHitX, position)</c>.</summary>
    public static void PlayNpcHit(int style, Vector3 position) => Instance?.PlayLegacy(3, style, position);
    public static void PlayNpcKill() => PlayLegacySpatial(4, 1, null);
    public static void PlayNpcKill(Vector3 position) => PlayLegacySpatial(4, 1, position);
    /// <summary>Vanilla <c>SoundEngine.PlaySound(SoundID.NPCDeathX, position)</c>.</summary>
    public static void PlayNpcKill(int style, Vector3 position) => Instance?.PlayLegacy(4, style, position);

    /// <summary>
    /// Resolve a SoundID table field name (<c>NPC_Hit_N</c> / <c>NPC_Killed_N</c>)
    /// through LegacySoundPlayer types 3/4 so source volume multipliers, pitch jitter
    /// and restart/single-instance rules match vanilla. Returns false for non-NPC names.
    /// </summary>
    public static bool TryPlayNpcLegacySoundName(string sound, Vector3 position)
    {
        if (string.IsNullOrEmpty(sound)) return false;
        if (sound.StartsWith("NPC_Hit_", StringComparison.Ordinal) &&
            int.TryParse(sound.AsSpan(8), out int hitStyle))
        {
            Instance?.PlayLegacy(3, hitStyle, position);
            return true;
        }
        if (sound.StartsWith("NPC_Killed_", StringComparison.Ordinal) &&
            int.TryParse(sound.AsSpan(11), out int killStyle))
        {
            Instance?.PlayLegacy(4, killStyle, position);
            return true;
        }
        return false;
    }
    public static void PlayPlayerHit() => PlayLegacySpatial(1, 1, null);
    public static void PlayPlayerHit(Vector3 position) => PlayLegacySpatial(1, 1, position);
    public static void PlayBossRoar() => PlayBossRoarAt(null);
    public static void PlayBossRoar(Vector3 position) => PlayBossRoarAt(position);

    private static void PlayBossRoarAt(Vector3? position)
    {
        // Vanilla bosses use legacy type 15 style 0 (single-instance Roar_0 at
        // unity volume, no pitch jitter); prefer the active boss origin.
        var inst = Instance;
        if (inst == null || !GodotObject.IsInstanceValid(inst)) return;
        Vector3 origin = position ?? inst.DefaultSpatialOrigin(preferBoss: true);
        inst.PlayLegacyWithRoll(15, 0, origin, 1f, 0f, 0f, null);
    }
    public static void PlayGrab() => PlayLegacySpatial(7, 1, null);
    public static void PlayGrab(Vector3 position) => PlayLegacySpatial(7, 1, position);
    public static void PlayCoins() => PlayLegacySpatial(18, 1, null);
    public static void PlayCoins(Vector3 position) => PlayLegacySpatial(18, 1, position);
    public static void PlayDoubleJump() => PlayLegacySpatial(16, 1, null);
    public static void PlayDoubleJump(Vector3 position) => PlayLegacySpatial(16, 1, position);
    public static void PlaySplash() => PlayLegacySpatial(19, 1, null);
    public static void PlaySplash(Vector3 position) => PlayLegacySpatial(19, 1, position);
    /// <summary>Vanilla <c>SoundEngine.PlaySound(19, x, y, style)</c> splash style (0..5).</summary>
    public static void PlaySplash(int style, Vector3 position) =>
        Instance?.PlayLegacy(19, style, position);
    public static void PlayDoor(bool open) =>
        PlayLegacySpatial(open ? 8 : 9, 1, null);
    public static void PlayDoor(bool open, Vector3 position) =>
        PlayLegacySpatial(open ? 8 : 9, 1, position);

    // ── Vanilla music priority selection ─────────────────────────────

    private static bool BossHas(MusicRouteContext c, params ReadOnlySpan<string> ids)
    {
        if (c.Bosses == null || c.Bosses.Length == 0 || ids.Length == 0) return false;
        foreach (string boss in c.Bosses)
        {
            if (string.IsNullOrWhiteSpace(boss)) continue;
            foreach (string id in ids)
                if (string.Equals(boss, id, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla Main.UpdateAudio_DecideOnNewMusic priority (semantic TypeIds, deterministic day/night
    /// tracks). Surface Pumpkin/Frost Moon overrides apply last, matching the vanilla trailing checks.
    /// </summary>
    public static int SelectMusicCue(MusicRouteContext c)
    {
        if (c == null || c.Silence) return 0;
        int cue = SelectBaseCue(c);
        if (c.Depth == DepthLayer.Surface)
        {
            if (string.Equals(c.MoonEvent, "PumpkinMoon", StringComparison.OrdinalIgnoreCase))
                cue = 30;
            else if (string.Equals(c.MoonEvent, "FrostMoon", StringComparison.OrdinalIgnoreCase))
                cue = 32;
        }
        return cue;
    }

    private static int SelectBaseCue(MusicRouteContext c)
    {
        if (c.Credits) return 89;
        if (c.TorchGod) return 101;

        string invasion = c.ActiveInvasion ?? string.Empty;
        string biome = string.IsNullOrWhiteSpace(c.Biome) ? "Forest" : c.Biome;

        // 1. Boss / invasion priority order from vanilla UpdateAudio_DecideOnNewMusic.
        bool hasBosses = c.Bosses != null && c.Bosses.Length > 0;
        if (hasBosses || invasion.Length > 0)
        {
            if (hasBosses && BossHas(c, "MoonLord")) return 38;
            if (invasion == "MartianMadness" || (hasBosses && BossHas(c, "MartianSaucer"))) return 37;
            if (hasBosses)
            {
                if (BossHas(c, "SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar")) return 34;
                if (BossHas(c, "Plantera")) return 24;
                if (BossHas(c, "EmpressOfLight")) return 57;
                if (BossHas(c, "DukeFishron")) return 58;
                if (BossHas(c, "TheDestroyer")) return 92;
                if (BossHas(c, "Retinazer", "Spazmatism", "TheTwins")) return 97;
                if (BossHas(c, "SkeletronPrime")) return 98;
                if (BossHas(c, "KingSlime")) return 93;
                if (BossHas(c, "LunaticCultist")) return 94;
                if (BossHas(c, "WallOfFlesh")) return 12;
                if (BossHas(c, "EyeOfCthulhu")) return 5;
                // Vanilla flag4 (Brain of Cthulhu / Frost Legion) precedes Golem (flag5).
                if (BossHas(c, "BrainOfCthulhu") || invasion == "FrostLegion") return 13;
                if (BossHas(c, "Golem")) return 17;
                if (BossHas(c, "DungeonGuardian")) return 5;
                if (BossHas(c, "Skeletron")) return 104;
                if (BossHas(c, "QueenBee")) return 96;
                if (BossHas(c, "QueenSlime")) return 56;
                if (BossHas(c, "EaterOfWorlds")) return 99;
                if (BossHas(c, "Deerclops")) return 90;
                if (BossHas(c, "MourningWood", "Pumpking")) return 30;
                if (BossHas(c, "Everscream", "IceQueen", "SantaNK1")) return 32;
            }
            if (invasion == "FrostLegion") return 13;
            // Main.UpdateAudio: ShouldPlayRainbowBoulderMusic plays Music_102 first,
            // then Music_103 after the start track has completed (before Pirate/Goblin/Old Ones).
            if (c.RainbowBoulderActive) return c.RainbowBoulderStartFinished ? 103 : 102;
            if (invasion == "PirateInvasion" || (hasBosses && BossHas(c, "PirateShip"))) return 35;
            if (invasion == "GoblinArmy") return 39;
            if (invasion == "OldOnesArmy" || (hasBosses && BossHas(c, "Betsy", "DarkMage", "DarkMageT3", "Ogre", "OgreT3")))
                return 41;
        }

        if (c.RainbowBoulderActive)
            return c.RainbowBoulderStartFinished ? 103 : 102;

        // 2. Solar Eclipse (surface only in vanilla), then Slime Rain (not graveyard/blood moon).
        if (c.SolarEclipse && c.Depth == DepthLayer.Surface) return 27;
        if (c.SlimeRain && c.Depth == DepthLayer.Surface && !c.Graveyard &&
            !(c.BloodMoon && c.IsNight)) return 48;

        // 3. Zone atmosphere cues.
        if (BiomeIs(biome, "Aether", "Shimmer")) return 91;
        // Vanilla Main.UpdateAudio_DecideOnNewMusic flag23: town music applies on the
        // surface only in clear (non-windy day / non-rain, non-blood-moon night) weather,
        // but below the surface the weather/blood-moon alternatives are bypassed entirely
        // (graveyard still wins and is handled later).
        bool graveyard = c.Graveyard || biome == "Graveyard";
        bool belowSurface = c.Depth != DepthLayer.Surface;
        if (c.Town && !graveyard)
        {
            if (!c.IsNight && (belowSurface || (!c.Rain && !c.Storm && !c.WindyDay)))
                return 46;
            if (c.IsNight && (belowSurface || (!c.BloodMoon && !c.Rain && !c.Storm)))
                return 47;
        }
        if (c.Sandstorm && c.Depth == DepthLayer.Surface) return 40;
        if (c.Depth == DepthLayer.Underworld) return 36;
        if (c.Space) return c.IsNight ? 15 : 42;
        if (biome == "Temple") return 26;
        if (biome == "Dungeon") return 23;
        if (biome == "Mushroom") return 29;
        if (biome == "Corruption")
            return c.Depth >= DepthLayer.Underground ? 10 : 8;
        if (biome == "Crimson")
            return c.Depth >= DepthLayer.Underground ? 33 : 16;
        if (biome == "Meteor") return 2;
        if (c.Graveyard || biome == "Graveyard") return 53;
        if (biome == "Desert")
            return c.Depth >= DepthLayer.Underground ? 61 : 21;
        if (biome == "Jungle")
        {
            if (c.Depth >= DepthLayer.Cavern) return 54;
            if (c.Storm && c.Depth == DepthLayer.Surface) return 52;
            if (c.Depth >= DepthLayer.Underground) return c.IsNight ? 55 : 7;
            return c.IsNight ? 55 : 7;
        }
        if (biome == "Snow")
            return c.Depth >= DepthLayer.Underground ? 20 : 14;

        if (biome == "Hallow")
        {
            if (c.Depth >= DepthLayer.Underground) return 11;
            if (!c.IsNight)
            {
                if (c.Storm) return 52;
                if (c.Rain) return 19;
                if (c.WindyDay) return 44;
                return 9;
            }
            // Night Hallow does not have its own branch in vanilla: it falls through to
            // shared storm (52, unless blood moon 2), Ocean, then night fallbacks.
        }

        // 4. Underground default before shared surface fallbacks (vanilla 4/31 rotation).
        if (c.Depth >= DepthLayer.Underground)
            return c.UndergroundMusicCue == 31 ? 31 : 4;

        // 5. Shared storm, Ocean, and day/night surface fallbacks.
        // Vanilla Main.UpdateAudio_DecideOnNewMusic: _shouldUseStormMusic precedes the
        // Ocean/day/night branches (blood moon still wins inside the storm branch).
        if (c.Storm) return c.BloodMoon ? 2 : 52;
        if (biome == "Ocean")
        {
            if (c.BloodMoon) return 2;
            return c.IsNight ? 43 : 22;
        }
        if (c.IsNight)
        {
            if (c.BloodMoon) return 2;
            if (c.Rain) return 19;
            return 3;
        }
        // Main.UpdateAudio_DecideOnNewMusic: daytime surface rain before 7:30 AM
        // (time < 10800 ticks, dawn at 04:30 = minute 270) uses MorningRain (59).
        if (c.Rain) return c.Minutes < 450.0 ? 59 : 19;
        if (c.WindyDay) return 44;
        // Vanilla Main dayMusic rotation between OverworldDay (1) and AltOverworldDay (18).
        return c.DayMusicCue == 18 ? 18 : 1;
    }

    public static int ResolveMoonLordCountdownTicks(Main? main)
    {
        var spawn = main?.SpawnManager;
        if (spawn == null || !spawn.HasPendingBossSpawn ||
            !string.Equals(spawn.PendingBossType, "MoonLord", StringComparison.Ordinal))
            return 0;
        return Mathf.Clamp(Mathf.RoundToInt(spawn.PendingBossDelay * 60f), 0, MoonLordCountdownMaxTicks);
    }

    private static bool BiomeIs(string biome, params ReadOnlySpan<string> values)
    {
        foreach (string value in values)
            if (string.Equals(biome, value, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // ── Scene context builder ────────────────────────────────────────

    private readonly List<string> _bossIdsScratch = new(8);
    private float _routeEvalTimer;
    private int _dayMusicCue = 1;
    private int _undergroundMusicCue = 4;
    private bool _moonLordSilenced;

    private int NextAlternateMusicRoll() =>
        AlternateMusicRollForTest >= 0 ? AlternateMusicRollForTest & 1 : GD.RandRange(0, 1);

    private string ResolveBiome(Main main, float dt, bool forceRefresh)
    {
        _biomeRefreshTimer -= dt;
        if (main.Terrain == null || main.Player == null) return "Forest";
        try
        {
            if (main.Graveyard?.ZoneActive == true) return "Graveyard";
            var voxel = (Vector3I)main.Terrain.ToLocal(main.Player.GlobalPosition).Floor();
            bool movedFar = _hasBiomeCache && voxel.DistanceSquaredTo(_cachedBiomeVoxel) >= 16;
            bool timerDue = _biomeRefreshTimer <= 0f;
            if (!_hasBiomeCache || forceRefresh || movedFar || (timerDue && voxel != _cachedBiomeVoxel))
            {
                using var tool = main.Terrain.GetVoxelTool();
                _cachedBiome = tool == null ? "Forest" : BiomeDetector.GetBiome(voxel, tool);
                _cachedBiomeVoxel = voxel;
                _hasBiomeCache = true;
                _biomeRefreshTimer = 0.5f;
            }
            return _cachedBiome;
        }
        catch
        {
            return "Forest";
        }
    }

    private MusicRouteContext BuildSceneContext(Main main, float dt, bool forceBiomeRefresh)
    {
        var cycle = main.DayCycleNode;
        var events = main.WorldEvents;
        var player = main.Player;
        var context = new MusicRouteContext
        {
            IsNight = cycle != null && cycle.IsNight,
            Depth = cycle?.CurrentDepth ?? DepthLayer.Surface,
            Minutes = cycle?.Minutes ?? 600,
            DayMusicCue = _dayMusicCue,
            UndergroundMusicCue = _undergroundMusicCue,
            Biome = ResolveBiome(main, dt, forceBiomeRefresh),
            Rain = events?.IsItRaining == true || cycle?.RainActive == true,
            Storm = events?.IsThunderstorm == true,
            WindyDay = events?.IsWindyDay == true,
            Sandstorm = events != null && events.SandstormHappening &&
                events.SandstormSeverity > 0.01f && events.SandstormZoneVisible,
            BloodMoon = events?.IsBloodMoon == true || cycle?.BloodMoonActive == true,
            SolarEclipse = events?.IsSolarEclipse == true,
            SlimeRain = events?.IsSlimeRain == true,
            TorchGod = main.TorchGod?.IsEventActive == true,
            Graveyard = main.Graveyard?.ZoneActive == true,
            Town = events?.PartyTownNpcCount >= 3,
            ActiveInvasion = events?.ActiveInvasion ?? string.Empty,
            MoonEvent = events?.ActiveMoonEvent ?? string.Empty,
            RainbowBoulderActive = _rainbowBoulderActive,
            RainbowBoulderStartFinished = _rainbowBoulderStartFinished,
        };

        if (main.Terrain != null && player != null)
        {
            try
            {
                var voxel = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
                int surf = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
                context.Space = voxel.Y - surf > 140;
            }
            catch
            {
                context.Space = false;
            }
        }

        _bossIdsScratch.Clear();
        if (GetTree() != null && GetTree().HasGroup("boss"))
        {
            foreach (Node node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is not Boss boss || !GodotObject.IsInstanceValid(boss) ||
                    boss.IsDead || boss.IsQueuedForDeletion()) continue;
                if (!string.IsNullOrEmpty(boss.TypeId) && !_bossIdsScratch.Contains(boss.TypeId))
                    _bossIdsScratch.Add(boss.TypeId);
            }
        }
        context.Bosses = _bossIdsScratch.Count == 0 ? Array.Empty<string>() : _bossIdsScratch.ToArray();
        return context;
    }

    // ── GDScript-friendly test wrappers ──────────────────────────────

    public void TickMusicForTest(float delta) => UpdateAutomaticMusic(delta, forceRouteEval: true);

    public void ResetMusicRouteCache()
    {
        _hasBiomeCache = false;
        _biomeRefreshTimer = 0f;
        _routeEvalTimer = 0f;
    }

    public void ResetAlternateMusicStateForTest(int dayCue, int undergroundCue)
    {
        _dayMusicCue = dayCue == 18 ? 18 : 1;
        _undergroundMusicCue = undergroundCue == 31 ? 31 : 4;
    }

    public int SelectMusicCueForTest(bool isNight, string biome, int depth, string flags,
        string invasion, string moonEvent, string bosses) =>
        SelectMusicCueForTestAtTime(isNight, biome, depth, flags, invasion, moonEvent, bosses, 600.0);

    public int SelectMusicCueForTestAtTime(bool isNight, string biome, int depth, string flags,
        string invasion, string moonEvent, string bosses, double minutes)
    {
        var context = new MusicRouteContext
        {
            IsNight = isNight,
            Biome = string.IsNullOrWhiteSpace(biome) ? "Forest" : biome,
            Depth = (DepthLayer)Mathf.Clamp(depth, 0, 3),
            Minutes = minutes,
            ActiveInvasion = invasion ?? string.Empty,
            MoonEvent = moonEvent ?? string.Empty,
        };
        if (!string.IsNullOrWhiteSpace(bosses))
            context.Bosses = bosses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] tokens = (flags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string raw in tokens)
        {
            switch (raw.ToLowerInvariant())
            {
                case "rain": context.Rain = true; break;
                case "storm": context.Storm = true; break;
                case "windy": context.WindyDay = true; break;
                case "sandstorm": context.Sandstorm = true; break;
                case "blood":
                case "bloodmoon": context.BloodMoon = true; break;
                case "eclipse": context.SolarEclipse = true; break;
                case "slime":
                case "slimerain": context.SlimeRain = true; break;
                case "torch":
                case "torchgod": context.TorchGod = true; break;
                case "graveyard": context.Graveyard = true; break;
                case "town": context.Town = true; break;
                case "space": context.Space = true; break;
                case "credits": context.Credits = true; break;
                case "silence": context.Silence = true; break;
                case "rainbow":
                case "rainbowboulder": context.RainbowBoulderActive = true; break;
                case "rainbowfinished":
                case "rainbowboulderstartfinished": context.RainbowBoulderStartFinished = true; break;
            }
        }
        return SelectMusicCue(context);
    }

    // ── Automatic music director ─────────────────────────────────────

    public override void _Process(double delta)
    {
        AdvanceSingleInstanceTimers((float)delta);
        if (!AutoMusicRouting) return;
        UpdateAutomaticMusic((float)delta, forceRouteEval: false);
    }

    private void UpdateAutomaticMusic(float delta, bool forceRouteEval)
    {
        var main = GetParent() as Main ?? GetTree()?.CurrentScene as Main;
        if (main?.DayCycleNode == null) return;
        var cycle = main.DayCycleNode;
        MoonLordCountdownTicks = ResolveMoonLordCountdownTicks(main);
        MoonLordCountdownGain = ComputeMoonLordCountdownGain(MoonLordCountdownTicks);
        bool moonLordSilenced = MoonLordCountdownTicks > 0 && MoonLordCountdownGain <= 0f;
        bool moonLordStateChanged = moonLordSilenced != _moonLordSilenced;
        _moonLordSilenced = moonLordSilenced;

        // Vanilla Main.ShouldPlayRainbowBoulderMusic: active while Projectile 1047 exists.
        bool rainbowActive = GetTree() != null &&
            GetTree().HasGroup(items.RainbowBoulderProjectile.GroupName);
        bool rainbowActiveChanged = rainbowActive != _rainbowBoulderActive;
        _rainbowBoulderActive = rainbowActive;
        if (!rainbowActive) _rainbowBoulderStartFinished = false;

        bool boxActive = cycle.ActiveBoxCue >= 0;
        var swap = PartyGirlMusicSwap.Find(main);
        bool swapActive = swap?.SwapActive == true;
        if (boxActive || swapActive)
        {
            _musicRoutingDeferred = true;
            _musicDeferReason = boxActive ? "box" : "swap";
            if (_activeMusicCue != 0) StartMusicSwitch(0);
            _currentMusicGain = cycle.MusicGain * MoonLordCountdownGain;
            AdvanceMusicFades(delta, _currentMusicGain);
            _legacyMusicSuppressed = false;
            return;
        }

        _musicRoutingDeferred = false;
        _musicDeferReason = string.Empty;
        _routeEvalTimer -= delta;
        bool rainbowNeedsEval = rainbowActiveChanged || _rainbowBoulderStateChanged;
        _rainbowBoulderStateChanged = false;
        if (forceRouteEval || moonLordStateChanged || rainbowNeedsEval ||
            !_hasBiomeCache || _routeEvalTimer <= 0f)
        {
            _routeEvalTimer = 0.2f;
            var context = BuildSceneContext(main, forceRouteEval ? delta : 0.2f, forceBiomeRefresh: forceRouteEval);
            LastMusicContext = context;
            int cue = SelectMusicCue(context);
            if (cue is 1 or 18)
            {
                // Main.UpdateAudio_DecideOnNewMusic: dayMusic initializes to 1, then
                // rerolls 1/18 whenever neither day track is currently playing.
                if (RandomizeAlternateMusic && _activeMusicCue is not (1 or 18))
                    _dayMusicCue = NextAlternateMusicRoll() == 0 ? 1 : 18;
                cue = _dayMusicCue;
            }
            else if (cue is 4 or 31)
            {
                // Vanilla ugMusic picks 4/31 the same way while neither underground track plays.
                if (RandomizeAlternateMusic && _activeMusicCue is not (4 or 31))
                    _undergroundMusicCue = NextAlternateMusicRoll() == 0 ? 4 : 31;
                cue = _undergroundMusicCue;
            }
            // Vanilla Main.UpdateAudio sets curMusic = 0 during the final 20% of the
            // Moon Lord impending-doom countdown (music gain is already 0 there).
            if (moonLordSilenced)
                cue = 0;
            if (cue != _activeMusicCue)
                StartMusicSwitch(cue);
        }
        // Vanilla RainbowBoulderMusicPlayCallback: Music_102 plays once; once its
        // first full play completes, _finishedRainbowBoulderStart routes to Music_103.
        if (_activeMusicCue == 102)
        {
            _activeCueElapsed += Mathf.Max(0f, delta);
            var activeStream = _musicVoices[_musicActiveIndex].Stream;
            float trackLength = activeStream != null ? (float)activeStream.GetLength() : 0f;
            if (!_rainbowBoulderStartFinished && trackLength > 0f &&
                _activeCueElapsed >= trackLength)
            {
                _rainbowBoulderStartFinished = true;
                _rainbowBoulderStateChanged = true;
            }
        }
        _currentMusicGain = cycle.MusicGain * MoonLordCountdownGain;
        AdvanceMusicFades(delta, _currentMusicGain);
        if (!_legacyMusicSuppressed)
            SuppressLegacyMusic(cycle);
        _legacyMusicSuppressed = true;
    }

    private void StartMusicSwitch(int newCue)
    {
        if (newCue == _activeMusicCue) return;

        // Retire the previous outgoing voice before rotating voices.
        if (_musicOutgoingIndex >= 0)
        {
            StopMusicVoice(_musicVoices[_musicOutgoingIndex]);
            _musicOutgoingIndex = -1;
        }
        _outgoingMusicCue = 0;
        _outgoingMusicTrack = string.Empty;
        _outgoingMusicFade = 0f;
        OutgoingMusicVolumeLinear = 0f;

        int oldIndex = _musicActiveIndex;
        int oldCue = _activeMusicCue;
        string oldTrack = _activeMusicTrack;
        float oldFade = _activeMusicFade;
        bool keepOutgoing = oldCue > 0 && oldFade > 0.0001f;

        int newIndex = 1 - oldIndex;
        StopMusicVoice(_musicVoices[newIndex]);

        if (keepOutgoing)
        {
            _musicOutgoingIndex = oldIndex;
            _outgoingMusicCue = oldCue;
            _outgoingMusicTrack = oldTrack;
            _outgoingMusicFade = oldFade;
        }
        else
        {
            StopMusicVoice(_musicVoices[oldIndex]);
        }
        _musicActiveIndex = newIndex;
        _activeMusicCue = newCue;
        _activeMusicFade = 0f;
        _activeCueElapsed = 0f;
        string file = ResolveMusicFileForCue(newCue);
        var stream = LoadMusicStream(file);
        if (stream == null)
        {
            _activeMusicCue = 0;
            _activeMusicTrack = string.Empty;
            _activeMusicPath = string.Empty;
        }
        else
        {
            _activeMusicTrack = file;
            _activeMusicPath = $"res://resources/music/{file}";
        }
        var player = _musicVoices[_musicActiveIndex];
        player.Stream = stream;
        player.VolumeLinear = 0f;
        ActiveMusicVolumeLinear = 0f;
        MusicTransitionCount++;
    }

    private static void StopMusicVoice(AudioStreamPlayer? player)
    {
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        if (player.Playing) player.Stop();
        player.Stream = null;
        player.VolumeLinear = 0f;
    }

    private static float MusicCueCorrection(int cue) =>
        cue is >= 62 and <= 88 ? 0.9f : cue == 52 ? 1.15f : 1f;

    private void ApplyMusicVoice(AudioStreamPlayer player, float fade, float gain, int cue, bool outgoing)
    {
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        if (player.Stream == null)
        {
            if (player.Playing) player.Stop();
            player.VolumeLinear = 0f;
            if (outgoing) OutgoingMusicVolumeLinear = 0f;
            else ActiveMusicVolumeLinear = 0f;
            return;
        }
        float clampedFade = Mathf.Clamp(fade, 0f, 1f);
        float volume = 0.45f * Mathf.Clamp(gain, 0f, 1f) * clampedFade * MusicCueCorrection(cue);
        player.VolumeLinear = volume;
        if (outgoing) OutgoingMusicVolumeLinear = volume;
        else ActiveMusicVolumeLinear = volume;
        if (!_audioEnabled) return;
        if (clampedFade > 0f && volume > 0.0001f)
        {
            if (!player.Playing) player.Play();
        }
        else if (player.Playing)
        {
            player.Stop();
        }
    }

    private void AdvanceMusicFades(float delta, float gain)
    {
        float step = Mathf.Max(0f, delta);
        float target = _activeMusicCue > 0 && _activeMusicTrack.Length > 0 ? 1f : 0f;
        float activeRate = target > _activeMusicFade ? MusicFadeInRate : MusicFadeOutRate;
        _activeMusicFade = Mathf.MoveToward(_activeMusicFade, target, step * activeRate);
        // LegacyAudioSystem.UpdateCommonTrackTowardStopping holds the old track
        // until the incoming track exceeds Main's 0.25 audible threshold, then
        // fades it at the same 0.005/tick rate. Selecting None fades instantly.
        if (_activeMusicCue == 0)
            _outgoingMusicFade = 0f;
        else if (_activeMusicFade > MusicAudibleThreshold)
            _outgoingMusicFade = Mathf.MoveToward(_outgoingMusicFade, 0f, step * MusicFadeOutRate);

        ApplyMusicVoice(_musicVoices[_musicActiveIndex], _activeMusicFade, gain, _activeMusicCue, outgoing: false);

        if (_musicOutgoingIndex >= 0)
        {
            var outgoingPlayer = _musicVoices[_musicOutgoingIndex];
            if (_outgoingMusicCue <= 0 || _outgoingMusicFade <= 0.0001f)
            {
                StopMusicVoice(outgoingPlayer);
                _musicOutgoingIndex = -1;
                _outgoingMusicCue = 0;
                _outgoingMusicTrack = string.Empty;
                _outgoingMusicFade = 0f;
                OutgoingMusicVolumeLinear = 0f;
            }
            else
            {
                ApplyMusicVoice(outgoingPlayer, _outgoingMusicFade, gain, _outgoingMusicCue, outgoing: true);
            }
        }
        else
        {
            OutgoingMusicVolumeLinear = 0f;
        }
    }

    private static void SuppressLegacyMusic(DayCycle cycle)
    {
        cycle.MuteLegacyTracks();
    }
}
