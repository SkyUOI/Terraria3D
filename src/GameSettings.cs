using Godot;

namespace Terraria3D;

/// <summary>
/// Persistent game settings stored in user://settings.cfg via Godot's ConfigFile.
/// Covers video, audio, and language preferences.
/// </summary>
public static class GameSettings
{
    private const string ConfigPath = "user://settings.cfg";

    // ── Video ──────────────────────────────────────────────
    public static bool Fullscreen { get; set; } = false;
    public static Vector2I Resolution { get; set; } = new(1920, 1080);
    public static bool ParallaxEnabled { get; set; } = true;
    public static int ParallaxPercent { get; set; } = 100;

    // ── Audio ──────────────────────────────────────────────
    public static float MusicVolume { get; set; } = 1.0f;
    public static float SoundVolume { get; set; } = 1.0f;

    public static float UiScale { get; set; } = 1.0f;
    public static float CameraZoom { get; set; } = 1.0f;
    public static float Sensitivity { get; set; } = 1.0f;
    public static Color CursorColor { get; set; } = new("c3335b");
    public static bool BossNumbers { get; set; } = true;
    public static bool ShowTips { get; set; } = true;
    public static bool ShowCrosshair { get; set; } = true;
    public static bool ShowDamage { get; set; } = true;
    public static bool VSync { get; set; } = true;
    public static bool AutoSave { get; set; } = true;

    // ── Smart Cursor (vanilla Main.cSmartCursorModeIsToggleAndNotHold & Player.SmartCursorSettings) ──
    public static bool SmartCursorModeIsToggle { get; set; } = true;
    public static bool SmartAxeAfterPickaxe { get; set; } = false;
    public static bool SmartBlocksEnabled { get; set; } = false;
    public static bool SmartCursorHoldCanReleaseMidUse { get; set; } = false;
    public static bool BlockCrosshair { get; set; } = false;

    // ── General ────────────────────────────────────────────
    public static string Language { get; set; } = "en-US";

    // ── Persistent load / save ─────────────────────────────

    public static readonly (string Code, string Name)[] Languages =
    [
        ("en-US", "English"), ("zh-Hans", "简体中文"), ("de-DE", "Deutsch"),
        ("it-IT", "Italiano"), ("fr-FR", "Français"), ("es-ES", "Español"),
        ("ru-RU", "Русский"), ("pt-BR", "Português (Brasil)"), ("pl-PL", "Polski"),
        ("ja-JP", "日本語"), ("ko-KR", "한국어"), ("zh-Hant", "繁體中文")
    ];

    private static string LocalePath(string code) => $"res://resources/locales/{code}.translation";
    public static bool Available(string code) => ResourceLoader.Exists(LocalePath(code));
    private static Translation? _activePack;

    private static bool IsPreloaded(string path)
    {
        var preloaded = ProjectSettings.GetSetting("internationalization/locale/translations").AsStringArray();
        return System.Array.Exists(preloaded, p => p == path);
    }

    public static void ApplyLanguage()
    {
        if (!System.Array.Exists(Languages, item => item.Code == Language) || !Available(Language))
            Language = "en-US";
        var path = LocalePath(Language);
        if (_activePack != null && _activePack.ResourcePath != path)
        {
            TranslationServer.RemoveTranslation(_activePack);
            _activePack = null;
        }
        if (!IsPreloaded(path) && _activePack == null)
        {
            _activePack = GD.Load<Translation>(path);
            if (_activePack != null) TranslationServer.AddTranslation(_activePack);
            else Language = "en-US";
        }
        TranslationServer.SetLocale(Language);
    }

    static GameSettings()
    {
        Load();
    }

    public static void Load()
    {
        var config = new ConfigFile();
        Error err = config.Load(ConfigPath);
        if (err != Error.Ok)
        {
            DetectSystemLanguage();
            return;
        }

        Fullscreen = (bool)config.GetValue("video", "fullscreen", false);
        ParallaxEnabled = (bool)config.GetValue("video", "parallax_enabled", true);
        ParallaxPercent = (int)config.GetValue("video", "parallax_percent", 100);
        var resX = (int)config.GetValue("video", "resolution_x", 1920);
        var resY = (int)config.GetValue("video", "resolution_y", 1080);
        Resolution = new Vector2I(resX, resY);

        MusicVolume = (float)config.GetValue("audio", "music_volume", 1.0f);
        SoundVolume = (float)config.GetValue("audio", "sound_volume", 1.0f);

        UiScale = Mathf.Clamp((float)config.GetValue("interface", "scale", 1f), 0.7f, 1.4f);
        CameraZoom = Mathf.Clamp((float)config.GetValue("video", "zoom", 1f), 0.8f, 1.5f);
        Sensitivity = Mathf.Clamp((float)config.GetValue("controls", "sensitivity", 1f), 0.2f, 3f);
        CursorColor = (Color)config.GetValue("interface", "cursor_color", CursorColor);
        BossNumbers = (bool)config.GetValue("interface", "boss_numbers", true);
        ShowTips = (bool)config.GetValue("interface", "show_tips", true);
        ShowCrosshair = (bool)config.GetValue("interface", "crosshair", true);
        ShowDamage = (bool)config.GetValue("interface", "damage", true);
        VSync = (bool)config.GetValue("video", "vsync", true);
        AutoSave = (bool)config.GetValue("general", "auto_save", true);
        SmartCursorModeIsToggle = (bool)config.GetValue("controls", "smart_cursor_toggle", true);
        SmartAxeAfterPickaxe = (bool)config.GetValue("controls", "smart_axe_after_pickaxe", false);
        SmartBlocksEnabled = (bool)config.GetValue("controls", "smart_blocks_enabled", false);
        SmartCursorHoldCanReleaseMidUse = (bool)config.GetValue("controls", "smart_cursor_hold_release_mid_use", false);
        BlockCrosshair = (bool)config.GetValue("interface", "block_crosshair", false);

        Language = (string)config.GetValue("general", "language", "");
        if (string.IsNullOrEmpty(Language))
            DetectSystemLanguage();
    }

    public static void Save()
    {
        var config = new ConfigFile();
        config.SetValue("video", "fullscreen", Fullscreen);
        config.SetValue("video", "parallax_enabled", ParallaxEnabled);
        config.SetValue("video", "parallax_percent", ParallaxPercent);
        config.SetValue("video", "resolution_x", Resolution.X);
        config.SetValue("video", "resolution_y", Resolution.Y);

        config.SetValue("audio", "music_volume", MusicVolume);
        config.SetValue("audio", "sound_volume", SoundVolume);

        config.SetValue("interface", "scale", UiScale);
        config.SetValue("interface", "cursor_color", CursorColor);
        config.SetValue("interface", "boss_numbers", BossNumbers);
        config.SetValue("interface", "show_tips", ShowTips);
        config.SetValue("interface", "crosshair", ShowCrosshair);
        config.SetValue("interface", "damage", ShowDamage);
        config.SetValue("controls", "sensitivity", Sensitivity);
        config.SetValue("controls", "smart_cursor_toggle", SmartCursorModeIsToggle);
        config.SetValue("controls", "smart_axe_after_pickaxe", SmartAxeAfterPickaxe);
        config.SetValue("controls", "smart_blocks_enabled", SmartBlocksEnabled);
        config.SetValue("controls", "smart_cursor_hold_release_mid_use", SmartCursorHoldCanReleaseMidUse);
        config.SetValue("interface", "block_crosshair", BlockCrosshair);
        config.SetValue("video", "zoom", CameraZoom);
        config.SetValue("video", "vsync", VSync);
        config.SetValue("general", "auto_save", AutoSave);
        config.SetValue("general", "language", Language);
        config.Save(ConfigPath);
    }

    // ── Apply settings to the engine ───────────────────────

    public static void Apply()
    {
        // Video
        if (Fullscreen)
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        else
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetSize(Resolution);
        }

        ApplyVSync();
        ApplyCursor();
        EnsureMusicBus();

        // Language
        ApplyLanguage();
    }

    public static void EnsureMusicBus()
    {
        if (AudioServer.GetBusIndex("Music") < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, "Music");
        }
        if (AudioServer.GetBusIndex("Effects") < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, "Effects");
        }
        ApplyBusVolume("Music", MusicVolume);
        ApplyBusVolume("Effects", SoundVolume);
    }

    private static void ApplyBusVolume(string busName, float linearVolume)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx < 0)
        {
            // Fallback: use bus 0 ("Master") when named buses don't exist
            idx = AudioServer.GetBusIndex("Master");
            if (idx < 0)
                return;
        }
        // linear 0..1 → dB  (-80 .. 0)
        float db = linearVolume <= 0.0001f ? -80f : Mathf.LinearToDb(linearVolume);
        AudioServer.SetBusVolumeDb(idx, db);
    }

    public static void ApplyVSync()
    {
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    public static void ApplyCursor()
    {
        if (DisplayServer.GetName() == "headless") return;
        var shape = LocalAssets.RawImage("UI/Cursor_0");
        var outline = LocalAssets.RawImage("UI/Cursor_11");
        if (shape == null || outline == null) return;
        using var cursor = (Image)outline.Duplicate();
        using var fill = (Image)shape.Duplicate();
        for (int y = 0; y < fill.GetHeight(); y++)
            for (int x = 0; x < fill.GetWidth(); x++)
                fill.SetPixel(x, y, fill.GetPixel(x, y) * CursorColor);
        cursor.BlendRect(fill, new Rect2I(Vector2I.Zero, fill.GetSize()), new Vector2I(2, 2));
        var texture = ImageTexture.CreateFromImage(cursor);
        Input.SetCustomMouseCursor(texture, Input.CursorShape.Arrow, new Vector2(2, 2));
        Input.SetCustomMouseCursor(texture, Input.CursorShape.PointingHand, new Vector2(2, 2));
    }

    private static void DetectSystemLanguage()
    {
        var locale = OS.GetLocale().Replace('-', '_');
        var lang = OS.GetLocaleLanguage();
        Language = "en-US";
        if (lang == "zh")
        {
            Language = locale.Contains("Hant") || locale.EndsWith("_TW") || locale.EndsWith("_HK") || locale.EndsWith("_MO")
                ? "zh-Hant" : "zh-Hans";
            return;
        }
        foreach (var (code, _) in Languages)
            if (code.StartsWith(lang + "-")) Language = code;
    }
}
