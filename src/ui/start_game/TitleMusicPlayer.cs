using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla Main.UpdateAudio_DecideOnNewMusic gameMenu title-screen music:
/// - Current (default): Music_50 "Journey's Beginning (With Intro)" plays once,
///   then switches immediately at full fade to looping Music_51
///   (Main.lastMusicPlayed==50 sets musicNoCrossFade[51]=true);
/// - Old: loops Music_6 (Title Classic);
/// - Console: loops Music_60 (Title Alt);
/// - Random: resolves once to one of Current/Old/Console.
/// Non-51 tracks fade in at 0.005/tick (0.3/s), matching UpdateCommonTrack.
/// </summary>
public partial class TitleMusicPlayer : Node
{
    public const int StyleCurrent = 0;
    public const int StyleOld = 1;
    public const int StyleConsole = 2;
    public const int StyleRandom = 3;
    public const int IntroCue = 50;
    public const int CurrentLoopCue = 51;
    public const int OldLoopCue = 6;
    public const int ConsoleLoopCue = 60;
    public const float BaseVolumeLinear = 0.45f;
    public const float FadeInPerSecond = 0.3f;

    private static bool s_titleIntroPlayed;

    /// <summary>
    /// 0=Current, 1=Old, 2=Console, 3=Random (vanilla Main.TitleMusicStyle);
    /// negative reads the persisted GameSettings.TitleMusicStyle.
    /// </summary>
    public int TitleMusicStyleId { get; set; } = -1;
    /// <summary>Deterministic 0..2 roll for StyleRandom; negative uses GD.RandRange.</summary>
    public int RandomStyleRollForTest { get; set; } = -1;
    /// <summary>Vanilla _isAsyncLoadComplete-style gate: Music_50 intro only on first menu.</summary>
    public bool PlayIntroOncePerProcess { get; set; } = true;
    public bool TitleIntroPlayedInProcess => s_titleIntroPlayed;

    public int ResolvedStyleId { get; private set; }
    public int ActiveCue { get; private set; }
    public string ActiveTrackPath { get; private set; } = string.Empty;
    public float Fade { get; private set; }
    public float ActiveVolumeLinear { get; private set; }
    public bool IntroPhase { get; private set; }
    public bool LoopPhase { get; private set; }
    public bool IntroFinished { get; private set; }
    public int TransitionCount { get; private set; }

    private AudioStreamPlayer? _introVoice;
    private AudioStreamPlayer? _loopVoice;
    private bool _audioEnabled;
    private bool _started;
    private double _introElapsed;
    private double _introDuration;

    public override void _Ready()
    {
        _audioEnabled = DisplayServer.GetName() != "headless";
        GameSettings.EnsureMusicBus();
        EnsureVoices();
        StartTitleMusic();
    }

    public override void _Process(double delta) => UpdateTitleMusic((float)delta);

    public override void _ExitTree()
    {
        StopVoice(_introVoice);
        StopVoice(_loopVoice);
        base._ExitTree();
    }

    private static string ResolveMusicBus() =>
        AudioServer.GetBusIndex("Music") >= 0 ? "Music" : "Master";

    private void EnsureVoices()
    {
        GameSettings.EnsureMusicBus();
        if (_introVoice == null || !GodotObject.IsInstanceValid(_introVoice))
        {
            _introVoice = new AudioStreamPlayer
            {
                Name = "TitleIntroVoice",
                Bus = ResolveMusicBus(),
                VolumeLinear = 0f,
            };
            AddChild(_introVoice);
        }
        if (_loopVoice == null || !GodotObject.IsInstanceValid(_loopVoice))
        {
            _loopVoice = new AudioStreamPlayer
            {
                Name = "TitleLoopVoice",
                Bus = ResolveMusicBus(),
                VolumeLinear = 0f,
            };
            AddChild(_loopVoice);
        }
    }

    private static AudioStreamOggVorbis? LoadTrack(int cue, bool loop)
    {
        string path = $"res://resources/music/Music_{cue}.ogg";
        if (!ResourceLoader.Exists(path)) return null;
        var stream = GD.Load<AudioStreamOggVorbis>(path);
        if (stream == null) return null;
        stream.Loop = loop;
        return stream;
    }

    private static void StopVoice(AudioStreamPlayer? voice)
    {
        if (voice == null || !GodotObject.IsInstanceValid(voice)) return;
        if (voice.Playing) voice.Stop();
        voice.Stream = null;
        voice.VolumeLinear = 0f;
    }

    private static void PlayVoice(AudioStreamPlayer? voice, bool audioEnabled)
    {
        if (!audioEnabled || voice == null || !GodotObject.IsInstanceValid(voice) ||
            voice.Stream == null) return;
        voice.Play();
    }

    private int ResolveTitleStyle()
    {
        int configured = TitleMusicStyleId >= 0 ? TitleMusicStyleId : GameSettings.TitleMusicStyle;
        if (configured != StyleRandom)
            return Mathf.Clamp(configured, StyleCurrent, StyleConsole);
        int roll = RandomStyleRollForTest >= 0
            ? RandomStyleRollForTest % 3
            : GD.RandRange(0, 2);
        return Mathf.Clamp(roll, StyleCurrent, StyleConsole);
    }

    private void StartTitleMusic()
    {
        EnsureVoices();
        StopVoice(_introVoice);
        StopVoice(_loopVoice);
        ActiveCue = 0;
        ActiveTrackPath = string.Empty;
        Fade = 0f;
        ActiveVolumeLinear = 0f;
        IntroPhase = false;
        LoopPhase = false;
        IntroFinished = false;
        TransitionCount = 0;
        _introElapsed = 0;
        _introDuration = 0;
        ResolvedStyleId = ResolveTitleStyle();
        _started = true;
        if (ResolvedStyleId == StyleCurrent)
        {
            if (PlayIntroOncePerProcess && s_titleIntroPlayed)
            {
                // The async-load phase has already completed in this process:
                // vanilla falls through to Journey's Beginning (51) without replaying 50.
                StartLoopTrack(CurrentLoopCue, fadeStart: 1f);
            }
            else
            {
                s_titleIntroPlayed = true;
                StartIntro();
            }
        }
        else
        {
            StartLoopTrack(ResolvedStyleId == StyleOld ? OldLoopCue : ConsoleLoopCue, fadeStart: 0f);
        }
    }

    private void StartIntro()
    {
        var stream = LoadTrack(IntroCue, loop: false);
        if (stream == null)
        {
            // Same fallback as vanilla once the intro track is unavailable/stopped.
            StartLoopTrack(CurrentLoopCue, fadeStart: 1f);
            return;
        }
        _introVoice!.Stream = stream;
        _introVoice.VolumeLinear = 0f;
        // Preload the Journey's Beginning loop on the second voice so the
        // musicNoCrossFade[51] handoff starts without a resource-load gap.
        _loopVoice!.Stream = LoadTrack(CurrentLoopCue, loop: true);
        _loopVoice.VolumeLinear = 0f;
        _introElapsed = 0;
        _introDuration = stream.GetLength();
        IntroPhase = true;
        LoopPhase = false;
        IntroFinished = false;
        Fade = 0f;
        ActiveVolumeLinear = 0f;
        ActiveCue = IntroCue;
        ActiveTrackPath = "res://resources/music/Music_50.ogg";
        TransitionCount++;
        PlayVoice(_introVoice, _audioEnabled);
    }

    private void StartLoopTrack(int cue, float fadeStart)
    {
        var stream = LoadTrack(cue, loop: true);
        _loopVoice!.Stream = stream;
        _loopVoice.VolumeLinear = BaseVolumeLinear * fadeStart;
        IntroPhase = false;
        LoopPhase = true;
        Fade = Mathf.Clamp(fadeStart, 0f, 1f);
        ActiveVolumeLinear = BaseVolumeLinear * Fade;
        ActiveCue = stream != null ? cue : 0;
        ActiveTrackPath = stream != null ? $"res://resources/music/Music_{cue}.ogg" : string.Empty;
        TransitionCount++;
        PlayVoice(_loopVoice, _audioEnabled);
    }

    private void UpdateTitleMusic(float delta)
    {
        if (!_started) return;
        float step = Mathf.Max(0f, delta);
        if (IntroPhase)
        {
            _introElapsed += step;
            Fade = Mathf.MoveToward(Fade, 1f, step * FadeInPerSecond);
            ApplyVolume();
            // In audio-enabled runs the wall-clock timer matches the stream length;
            // headless runs still advance the intro deterministically.
            if (_introElapsed >= _introDuration || _introDuration <= 0.0)
                CompleteIntro();
        }
        else if (LoopPhase && Fade < 1f)
        {
            Fade = Mathf.MoveToward(Fade, 1f, step * FadeInPerSecond);
            ApplyVolume();
        }
    }

    private void ApplyVolume()
    {
        ActiveVolumeLinear = BaseVolumeLinear * Fade;
        if (IntroPhase && _introVoice != null && GodotObject.IsInstanceValid(_introVoice))
            _introVoice.VolumeLinear = ActiveVolumeLinear;
        if (LoopPhase && _loopVoice != null && GodotObject.IsInstanceValid(_loopVoice))
            _loopVoice.VolumeLinear = ActiveVolumeLinear;
    }

    private void CompleteIntro()
    {
        if (!IntroPhase) return;
        IntroFinished = true;
        IntroPhase = false;
        StopVoice(_introVoice);
        // Main.UpdateAudio sets musicNoCrossFade[51] once track 50 was last played:
        // the Journey's Beginning loop enters immediately at full fade.
        StartLoopTrack(CurrentLoopCue, fadeStart: 1f);
    }

    /// <summary>Deterministic test hook: configure title style/roll and restart playback state.</summary>
    public void ConfigureForTest(int styleId, int randomRoll)
    {
        TitleMusicStyleId = Mathf.Clamp(styleId, StyleCurrent, StyleRandom);
        RandomStyleRollForTest = randomRoll;
        PlayIntroOncePerProcess = false;
        StartTitleMusic();
    }

    /// <summary>Deterministic re-entry simulation using the configured style and intro gate.</summary>
    public void RestartForTest() => StartTitleMusic();

    public void ResetIntroLifetimeForTest() => s_titleIntroPlayed = false;

    public void TickForTest(float delta) => UpdateTitleMusic(delta);

    public void SimulateIntroFinishedForTest() => CompleteIntro();

    public void StopForTest()
    {
        StopVoice(_introVoice);
        StopVoice(_loopVoice);
        IntroPhase = false;
        LoopPhase = false;
        ActiveCue = 0;
        ActiveVolumeLinear = 0f;
        _started = false;
    }
}
