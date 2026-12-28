using System;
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
    public int TitleForestStyle { get; set; } = 13;
    [Export]
    public int TitleCorruptStyle { get; set; } = 0;
    [Export]
    public PlayerChoose PlayerChoose { get; set; }
    [Export]
    public UIManager UIManager { get; set; }

    public double Time { get; private set; } = InitialMenuTime;
    public bool IsDayTime { get; private set; } = true;
    public int MoonPhase { get; private set; }
    public int MoonType { get; private set; }
    public bool GrabbingCelestial { get; set; }

    public Vector2 ViewportSize => GetViewportRect().Size;
    public float BackgroundZoom => ComputeBackgroundZoom(ViewportSize);
    public float UiScale => ComputeUiScale(ViewportSize);
    public Vector2 BackgroundLogicalSize => ViewportSize / BackgroundZoom;
    public Color SkyTint { get; private set; } = Colors.White;
    public Color SunColor { get; private set; } = Colors.White;
    public Color MoonColor { get; private set; } = Colors.White;
    public Color MenuColor { get; private set; } = Colors.White;

    /// <summary>Vanilla Main.BackgroundViewMatrix zoom: max(1, W/1920, H/1200).</summary>
    public static float ComputeBackgroundZoom(Vector2 viewport) =>
        Mathf.Max(1f, Mathf.Max(viewport.X / 1920f, viewport.Y / 1200f));

    /// <summary>Vanilla Main.PreDrawMenu UIScale = max(1, H/900) capped by UIScaleMax.</summary>
    public static float ComputeUiScale(Vector2 viewport)
    {
        float scale = Mathf.Max(1f, viewport.Y / 900f);
        float max = Mathf.Max(1f, Mathf.Min(viewport.X / 800f, viewport.Y / 600f));
        return Mathf.Min(scale, max);
    }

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
        RefreshMenuColors();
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
        if (!SunManual)
        {
            _menuTickAccumulator += delta * 60.0;
            if (_menuTickAccumulator >= 1.0)
            {
                int ticks = (int)_menuTickAccumulator;
                _menuTickAccumulator -= ticks;
                for (int i = 0; i < ticks; i++)
                    AdvanceMenuTick();
            }
        }
        RefreshMenuColors();
    }

    /// <summary>Vanilla Main.SetBackColor for the title screen (gameMenu=true, no biome/event).</summary>
    public static Color ComputeSkyColor(bool dayTime, double time)
    {
        double num2;
        int r = 255, g = 255, b = 255;
        if (dayTime)
        {
            if (time < 13500.0)
            {
                num2 = time / 13500.0;
                r = (int)(num2 * 230.0 + 25.0);
                g = (int)(num2 * 220.0 + 35.0);
                b = (int)(num2 * 220.0 + 35.0);
            }
            if (time > 45900.0)
            {
                num2 = 1.0 - (time / 54000.0 - 0.85) * 6.666666666666667;
                r = (int)(num2 * 200.0 + 35.0);
                g = (int)(num2 * 85.0 + 35.0);
                b = (int)(num2 * 135.0 + 35.0);
            }
            else if (time > 37800.0)
            {
                num2 = 1.0 - (time / 54000.0 - 0.7) * 6.666666666666667;
                r = (int)(num2 * 20.0 + 235.0);
                g = (int)(num2 * 135.0 + 120.0);
                b = (int)(num2 * 85.0 + 170.0);
            }
        }
        else
        {
            // Main.SetBackColor: isInGameMenuOrIsServer && !dayTime => RGB(35,35,35)
            r = 35;
            g = 35;
            b = 35;
        }
        r = Math.Clamp(r, 0, 255);
        g = Math.Clamp(g, 0, 255);
        b = Math.Clamp(b, 0, 255);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    public static Color ComputeSunColor(bool dayTime, double time)
    {
        int r = 255, g = 255, b = 255;
        if (dayTime)
        {
            if (time < 13500.0)
            {
                float num2 = (float)(time / 13500.0);
                r = (byte)(num2 * 200f + 55f);
                g = (byte)(num2 * 180f + 75f);
                b = (byte)(num2 * 250f + 5f);
            }
            if (time > 45900.0)
            {
                float num2 = (float)(1.0 - (time / 54000.0 - 0.85) * 6.666666666666667);
                r = (byte)(num2 * 120f + 55f);
                g = (byte)(num2 * 100f + 25f);
                b = (byte)(num2 * 120f + 55f);
            }
            else if (time > 37800.0)
            {
                float num2 = (float)(1.0 - (time / 54000.0 - 0.7) * 6.666666666666667);
                r = (byte)(num2 * 80f + 175f);
                g = (byte)(num2 * 130f + 125f);
                b = (byte)(num2 * 100f + 155f);
            }
        }
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    /// <summary>Main.SetBackColor resets moonColor to white on the title screen (no Blood Moon).</summary>
    public static Color ComputeMoonColor(bool dayTime, double time) => Colors.White;

    public static Color ComputeMenuColor(Color skyTint)
    {
        int r = (int)MathF.Round(skyTint.R * 255f);
        int g = (int)MathF.Round(skyTint.G * 255f);
        int b = (int)MathF.Round(skyTint.B * 255f);
        // Main.ApplyColorOfTheSkiesToTiles
        int tr = (r + g + b + r * 7) / 10;
        int menu = (255 + tr * 2) / 3;
        return new Color(menu / 255f, menu / 255f, menu / 255f, 1f);
    }

    public void RefreshMenuColors()
    {
        SkyTint = ComputeSkyColor(IsDayTime, Time);
        SunColor = ComputeSunColor(IsDayTime, Time);
        MoonColor = ComputeMoonColor(IsDayTime, Time);
        MenuColor = ComputeMenuColor(SkyTint);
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

    /// <summary>Main.DrawSunAndMoon mouse drag writes Main.time directly.</summary>
    public void SetTitleTimeFromGrab(double time)
    {
        Time = time;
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
        RefreshMenuColors();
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