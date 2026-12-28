using Godot;
using Terraria3D.achievements;

namespace Terraria3D.ui.start_game;

public partial class StartGame : Control
{
    [Export]
    public bool SunManual { get; set; } = false;
    [Export]
    public double DayTime { get; set; } = 0;
    [Export]
    public PlayerChoose PlayerChoose { get; set; }
    [Export]
    public UIManager UIManager { get; set; }


    private WorldChoose _worldChoose = null!;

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
        if (!SunManual)
        {
            DayTime += delta * (1.0 / 15) * Constants.DayTime;
        }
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