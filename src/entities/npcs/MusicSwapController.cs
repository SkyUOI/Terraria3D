using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Runtime controller for the Party Girl "Music" swap: while active and no music box is
/// playing, pauses DayCycle's own AudioStreamPlayers and plays the Terraria: Otherworld
/// day/night tracks (MusicID 63/64) on the Music bus. When a music box is active the
/// box track keeps playing (vanilla ActiveMusicBox overrides the music decision).
/// Lives as a child of DayCycle so no edits to the WIP DayCycle.cs are required.
/// </summary>
public partial class MusicSwapController : Node
{
    public const string DayTrackName = "Music_63";
    public const string NightTrackName = "Music_64";

    public bool SwapActive { get; private set; }
    public string SelectedSwapTrack { get; private set; } = string.Empty;
    public bool RegularTracksPaused { get; private set; }
    public int RegularPlayerCount { get; private set; }

    private AudioStreamPlayer? _swapDay;
    private AudioStreamPlayer? _swapNight;
    private float _dayFade;
    private float _nightFade;
    private bool _audioEnabled;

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
            SetRegularPaused(GetParent<DayCycle>(), false);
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

    public override void _Process(double delta)
    {
        var cycle = GetParent<DayCycle>();
        if (cycle == null) return;
        bool boxActive = cycle.ActiveBoxCue >= 0;
        bool pauseRegular = SwapActive && !boxActive;
        SetRegularPaused(cycle, pauseRegular);
        RegularTracksPaused = pauseRegular;

        if (!SwapActive || boxActive)
        {
            SelectedSwapTrack = string.Empty;
            UpdatePlayer(_swapDay, ref _dayFade, false, cycle.MusicGain, delta, 1);
            UpdatePlayer(_swapNight, ref _nightFade, false, cycle.MusicGain, delta, 3);
            return;
        }

        bool night = cycle.IsNight || cycle.BossActive || cycle.CurrentDepth >= DepthLayer.Underground;
        SelectedSwapTrack = (night ? NightTrackName : DayTrackName) + ".ogg";
        UpdatePlayer(_swapDay, ref _dayFade, !night, cycle.MusicGain, delta, 1);
        UpdatePlayer(_swapNight, ref _nightFade, night, cycle.MusicGain, delta, 3);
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
