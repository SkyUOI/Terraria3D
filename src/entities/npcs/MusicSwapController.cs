using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Runtime controller for the Party Girl "Music" swap (vanilla Main.swapMusic): while active
/// and no music box is playing, pauses DayCycle's regular AudioStreamPlayers and plays the
/// matching Terraria: Otherworld cue (Music_62..Music_88) selected by OtherworldMusicSelector
/// from the vanilla UpdateAudio_DecideOnTOWMusic scene metrics. Music box ActiveMusicBox keeps
/// the box track playing. Vanilla swapMusic is client-local session state reset on gameMenu;
/// this controller lives under DayCycle and is recreated with the world (no save/network sync).
/// </summary>
public partial class MusicSwapController : Node
{
    public const string DayTrackName = "Music_63";
    public const string NightTrackName = "Music_64";

    public bool SwapActive { get; private set; }
    public string SelectedSwapTrack { get; private set; } = string.Empty;
    public int SelectedSwapCue { get; private set; }
    public OtherworldMusicContext LastContext { get; private set; } =
        new(IsNight: false, Depth: DepthLayer.Surface);
    public bool RegularTracksPaused { get; private set; }
    public int RegularPlayerCount { get; private set; }
    /// <summary>Main.UpdateAudio Moon Lord impending-doom countdown gain applied to swap tracks.</summary>
    public float MoonLordDuckGain { get; private set; } = 1f;

    private AudioStreamPlayer? _swapDay;
    private AudioStreamPlayer? _swapNight;
    private readonly Dictionary<int, AudioStreamPlayer?> _otherTracks = new();
    private readonly Dictionary<int, float> _otherFades = new();
    private float _dayFade;
    private float _nightFade;
    private bool _audioEnabled;

    private string _cachedBiome = "Forest";
    private Vector3I _cachedBiomeVoxel;
    private float _biomeRefreshTimer;
    private bool _hasBiomeCache;

    public override void _Ready()
    {
        _audioEnabled = DisplayServer.GetName() != "headless";
        _swapDay = Track(DayTrackName, "SwapDay");
        _swapNight = Track(NightTrackName, "SwapNight");
    }

    private AudioStreamPlayer? Track(string title, string name)
    {
        string path = $"res://resources/music/{title}.ogg";
        if (!ResourceLoader.Exists(path)) return null;
        var stream = GD.Load<AudioStreamOggVorbis>(path);
        if (stream == null) return null;
        stream.Loop = true;
        var player = new AudioStreamPlayer { Name = name, Stream = stream, VolumeLinear = 0, Bus = "Music" };
        AddChild(player);
        return player;
    }

    public override void _ExitTree()
    {
        StopTrack(_swapDay);
        StopTrack(_swapNight);
        foreach (var kv in _otherTracks) StopTrack(kv.Value);
        _otherTracks.Clear();
        _otherFades.Clear();
        base._ExitTree();
    }

    private static void StopTrack(AudioStreamPlayer? player)
    {
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        player.Stop();
        player.Stream = null;
    }

    public void Toggle() => SetActive(!SwapActive);

    public void SetActive(bool active)
    {
        SwapActive = active;
        if (!active)
        {
            RegularTracksPaused = false;
            SelectedSwapTrack = string.Empty;
            SelectedSwapCue = 0;
            _hasBiomeCache = false;
            SetRegularPaused(GetParent<DayCycle>(), false);
        }
        else
        {
            _hasBiomeCache = false;
        }
    }

    private void SetRegularPaused(DayCycle? cycle, bool paused)
    {
        if (cycle == null) return;
        int count = 0;
        foreach (Node child in cycle.GetChildren())
        {
            if (child == this || child is not AudioStreamPlayer player) continue;
            player.StreamPaused = paused;
            if (paused) player.VolumeLinear = 0f;
            count++;
        }
        RegularPlayerCount = count;
    }

    private AudioStreamPlayer? EnsureOtherTrack(int cue)
    {
        if (_otherTracks.TryGetValue(cue, out var existing)) return existing;
        var player = Track($"Music_{cue}", $"Swap_{cue}");
        _otherTracks[cue] = player;
        _otherFades[cue] = 0f;
        return player;
    }

    public override void _Process(double delta)
    {
        var cycle = GetParent<DayCycle>();
        if (cycle == null) return;
        var main = cycle.GetParent() as Main;
        // Vanilla Main.UpdateAudio multiplies every music track (including swapMusic)
        // by the Moon Lord impending-doom countdown gain.
        MoonLordDuckGain = SoundManager.ComputeMoonLordCountdownGain(main);
        float gain = cycle.MusicGain * MoonLordDuckGain;
        bool boxActive = cycle.ActiveBoxCue >= 0;
        bool pauseRegular = SwapActive && !boxActive;
        SetRegularPaused(cycle, pauseRegular);
        RegularTracksPaused = pauseRegular;

        if (!SwapActive || boxActive)
        {
            SelectedSwapTrack = string.Empty;
            SelectedSwapCue = 0;
            UpdatePlayer(_swapDay, ref _dayFade, false, gain, delta, 63);
            UpdatePlayer(_swapNight, ref _nightFade, false, gain, delta, 64);
            UpdateOtherTracks(0, gain, delta);
            return;
        }

        var context = BuildContext(main, cycle, (float)delta);
        LastContext = context;
        int cue = OtherworldMusicSelector.SelectCue(context);
        SelectedSwapCue = cue;
        SelectedSwapTrack = $"Music_{cue}.ogg";
        UpdatePlayer(_swapDay, ref _dayFade, cue == 63, gain, delta, 63);
        UpdatePlayer(_swapNight, ref _nightFade, cue == 64, gain, delta, 64);
        if (cue is not (63 or 64)) EnsureOtherTrack(cue);
        UpdateOtherTracks(cue, gain, delta);
    }

    private readonly List<int> _otherTrackKeysScratch = new();

    private void UpdateOtherTracks(int activeCue, float gain, double delta)
    {
        if (_otherTracks.Count == 0) return;
        _otherTrackKeysScratch.Clear();
        foreach (int key in _otherTracks.Keys)
            _otherTrackKeysScratch.Add(key);
        for (int i = 0; i < _otherTrackKeysScratch.Count; i++)
        {
            int cue = _otherTrackKeysScratch[i];
            float fade = _otherFades.TryGetValue(cue, out float current) ? current : 0f;
            UpdatePlayer(_otherTracks[cue], ref fade, cue == activeCue, gain, delta, cue);
            _otherFades[cue] = fade;
        }
    }

    private OtherworldMusicContext BuildContext(Main? main, DayCycle cycle, float dt)
    {
        var events = main?.WorldEvents;
        bool bloodMoon = cycle.BloodMoonActive || events?.IsBloodMoon == true;
        bool rain = cycle.RainActive || events?.IsRaining == true;
        bool eclipse = events?.IsSolarEclipse == true;
        bool torchGod = main?.TorchGod?.IsEventActive == true;
        bool moonEvent = events?.MoonEventActive == true;
        bool invasion = !string.IsNullOrEmpty(events?.ActiveInvasion);
        bool lunarPillars = false;
        bool moonLord = false;
        bool plantera = false;
        bool wallOfFlesh = false;
        bool boss2 = false;
        bool boss1 = false;

        if (main != null)
        {
            main.SpatialIndex.PruneBosses();
            var bosses = main.SpatialIndex.ActiveBosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                var boss = bosses[i];
                if (boss.IsDead || boss.IsQueuedForDeletion()) continue;
                switch (boss.TypeId)
                {
                    case "MoonLord":
                        moonLord = true;
                        break;
                    case "Plantera":
                        plantera = true;
                        break;
                    case "WallOfFlesh":
                        wallOfFlesh = true;
                        break;
                    case "SolarPillar":
                    case "VortexPillar":
                    case "NebulaPillar":
                    case "StardustPillar":
                        lunarPillars = true;
                        break;
                    case "Betsy":
                    case "DarkMage":
                    case "DarkMageT3":
                    case "Ogre":
                    case "OgreT3":
                    case "MartianSaucer":
                    case "PirateShip":
                        invasion = true;
                        break;
                    case "Retinazer":
                    case "Spazmatism":
                    case "TheDestroyer":
                    case "SkeletronPrime":
                    case "Golem":
                    case "LunaticCultist":
                    case "DukeFishron":
                    case "EmpressOfLight":
                    case "QueenSlime":
                    case "Deerclops":
                        boss2 = true;
                        break;
                    default:
                        if (boss.IsCelestialPillar) lunarPillars = true;
                        else boss1 = true;
                        break;
                }
            }
        }
        if (cycle.BossActive && !moonLord && !plantera && !wallOfFlesh && !lunarPillars && !boss1 && !boss2)
            boss1 = true;

        string biome = ResolveBiome(main, dt);
        return new OtherworldMusicContext(
            IsNight: cycle.IsNight,
            Depth: cycle.CurrentDepth,
            Biome: biome,
            Rain: rain,
            BloodMoon: bloodMoon,
            Eclipse: eclipse,
            TorchGodActive: torchGod,
            MoonEventActive: moonEvent,
            InvasionActive: invasion,
            LunarPillarsActive: lunarPillars,
            MoonLordActive: moonLord,
            PlanteraActive: plantera,
            WallOfFleshActive: wallOfFlesh,
            Boss2Active: boss2,
            Boss1Active: boss1);
    }

    private string ResolveBiome(Main? main, float dt)
    {
        _biomeRefreshTimer -= dt;
        if (main?.Terrain == null || main.Player == null) return "Forest";
        try
        {
            var voxel = (Vector3I)main.Terrain.ToLocal(main.Player.GlobalPosition).Floor();
            if (!_hasBiomeCache || voxel != _cachedBiomeVoxel || _biomeRefreshTimer <= 0f)
            {
                using var tool = main.Terrain.GetVoxelTool();
                _cachedBiome = main.Graveyard?.ZoneActive == true
                    ? "Graveyard"
                    : (tool == null ? "Forest" : BiomeDetector.GetBiome(voxel, tool));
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

    private void UpdatePlayer(AudioStreamPlayer? player, ref float fade, bool active, float gain, double delta, int cue)
    {
        if (player == null) return;
        float speed = (float)delta * 60f * 0.005f;
        fade = Mathf.MoveToward(fade, active ? 1f : 0f, (active ? 1f : 4f) * speed);
        float correction = cue switch { >= 62 and <= 88 => 0.9f, _ => 1f };
        player.VolumeLinear = 0.45f * gain * fade * correction;
        if (!_audioEnabled) return;
        if (fade > 0f && !player.Playing) player.Play();
        if (fade <= 0f && player.Playing) player.Stop();
    }
}

/// <summary>Session toggle for Party Girl's vanilla swapMusic state (resets on world reload/menu).</summary>
public static class PartyGirlMusicSwap
{
    public static MusicSwapController? Find(Main? main) =>
        main?.DayCycleNode?.GetNodeOrNull<MusicSwapController>("MusicSwapController");

    private static MusicSwapController? GetOrCreate(Main? main)
    {
        if (main == null) return null;
        var controller = Find(main);
        if (controller != null) return controller;
        var cycle = main.DayCycleNode;
        if (cycle == null) return null;
        controller = new MusicSwapController { Name = "MusicSwapController" };
        cycle.AddChild(controller);
        return controller;
    }

    public static bool IsActive(Main? main) => Find(main)?.SwapActive == true;

    public static bool Toggle(Main? main)
    {
        var controller = GetOrCreate(main);
        if (controller == null) return false;
        controller.Toggle();
        return controller.SwapActive;
    }
}
