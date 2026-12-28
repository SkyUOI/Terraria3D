using Godot;
using Terraria3D.achievements;

namespace Terraria3D.ui.start_game;

public partial class StartGame : Control
{
    /// <summary>Vanilla Main.time day phase length (0..54000).</summary>
    public const double DayDurationTime = 54000.0;
    /// <summary>Vanilla Main.time night phase length (0..32400).</summary>
    public const double NightDurationTime = 32400.0;
    /// <summary>Vanilla title screen starts at Main.time = 13500 during day.</summary>
    public const double InitialMenuTime = 13500.0;
    /// <summary>Vanilla UpdateMenu title day/night time steps per 60Hz tick.</summary>
    public const double MenuDayTimeStep = 33.88235294117647;
    public const double MenuNightTimeStep = 30.857142857142858;

    [Export]
    public bool SunManual { get; set; } = false;
    [Export]
    public PlayerChoose PlayerChoose { get; set; }
    [Export]
    public UIManager UIManager { get; set; }

    public double Time { get; private set; } = InitialMenuTime;
    public bool IsDayTime { get; private set; } = true;
    public int MoonPhase { get; private set; }
    public int MoonType { get; private set; }

    private WorldChoose _worldChoose = null!;
    private bool _menuNightMoonChosen;
    private double _menuTickAccumulator;

    public override void _EnterTree()
    {
        // Child panels build localized labels during their own _Ready.
        TerrariaUiKit.GetFont();
        GameSettings.ApplyLanguage();
        // Menu panels such as Achievements read the mod content registry and
        // saved unlock state before Main._Ready has ever run in this process.
        Terraria3D.modding.ModLoader.Initialize();
        AchievementRegistry.SetRegistry(Terraria3D.modding.ModLoader.Content.Achievements);
        AchievementManager.Load();
    }

    public override void _Ready()
    {
        base._Ready();
        PlayerChoose.UIManager = UIManager;

        _worldChoose = new WorldChoose { UIManager = UIManager };
        AddChild(_worldChoose);
        UIManager.RegisterPanel(UIManager.MenuPanel.WorldChoose, _worldChoose);
        _worldChoose.WorldSelected += OnWorldSelected;

        // Apply saved settings on startup
        GameSettings.Apply();

        // Vanilla title footer: replace the legacy low version label with the
        // localized version + TitleLinkButtons social link row.
        string versionText = "v0.1.0";
        foreach (Node child in GetChildren())
        {
            if (child is Label legacyVersion && legacyVersion.Name == "Version")
            {
                versionText = legacyVersion.Text;
                legacyVersion.Visible = false;
            }
        }
        AddChild(new MenuFooter { Name = "MenuFooter", VersionText = versionText });
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (SunManual) return;
        _menuTickAccumulator += delta * 60.0;
        if (_menuTickAccumulator < 1.0) return;
        int ticks = (int)_menuTickAccumulator;
        _menuTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
            AdvanceMenuTick();
    }

    /// <summary>Vanilla Main.UpdateMenu title-screen time/phase transition.</summary>
    private void AdvanceMenuTick()
    {
        if (IsDayTime)
        {
            Time += MenuDayTimeStep;
            if (!_menuNightMoonChosen && Time >= 27000.0)
            {
                MoonType = (int)(GD.Randi() % 9);
                _menuNightMoonChosen = true;
            }
            if (Time > DayDurationTime)
            {
                Time = 0.0;
                IsDayTime = false;
            }
        }
        else
        {
            Time += MenuNightTimeStep;
            if (Time > NightDurationTime)
            {
                Time = 0.0;
                IsDayTime = true;
                MoonPhase = (MoonPhase + 1) % 8;
                _menuNightMoonChosen = false;
            }
        }
    }

    /// <summary>Test helper: advance vanilla 60Hz title-screen ticks.</summary>
    public void AdvanceMenuTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            AdvanceMenuTick();
    }

    /// <summary>Test helper: pin the vanilla title celestial phase without advancing real time.</summary>
    public void SetMenuCelestialForTest(double time, bool isDayTime, int moonPhase = 0, int moonType = 0)
    {
        SunManual = true;
        Time = time;
        IsDayTime = isDayTime;
        MoonPhase = moonPhase & 7;
        MoonType = moonType;
        _menuNightMoonChosen = !isDayTime || time >= 27000.0;
        _menuTickAccumulator = 0.0;
    }

    // ── Settings bridge for GDScript ────────────────────────

    public bool GetFullscreen() => GameSettings.Fullscreen;
    public void SetFullscreen(bool value) { GameSettings.Fullscreen = value; ApplyAndSave(); }

    public int GetResolutionX() => GameSettings.Resolution.X;
    public int GetResolutionY() => GameSettings.Resolution.Y;
    public void SetResolution(int x, int y) { GameSettings.Resolution = new Vector2I(x, y); ApplyAndSave(); }

    public int GetParallaxPercent() => GameSettings.ParallaxPercent;
    public void SetParallaxPercent(int value) { GameSettings.ParallaxPercent = value; ApplyAndSave(); }

    public float GetMusicVolume() => GameSettings.MusicVolume;
    public void SetMusicVolume(float value) { GameSettings.MusicVolume = value; ApplyAndSave(); }

    public float GetSoundVolume() => GameSettings.SoundVolume;
    public void SetSoundVolume(float value) { GameSettings.SoundVolume = value; ApplyAndSave(); }

    public string GetLanguage() => GameSettings.Language;
    public void SetLanguage(string value) { GameSettings.Language = value; ApplyAndSave(); }

    public void ApplyAndSave()
    {
        GameSettings.Apply();
        GameSettings.Save();
    }

    // ── Player selection ────────────────────────────────────

    public void OnPlayerSelected(string playerName)
    {
        Main.SelectedPlayerName = playerName;
        _worldChoose.LoadAndShow();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldChoose);
    }

    public void OnWorldSelected(string worldName)
    {
        Main.SelectedWorldName = worldName;
        GetTree().ChangeSceneToFile("res://src/main.tscn");
    }
}