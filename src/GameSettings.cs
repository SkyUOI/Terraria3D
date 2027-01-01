using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Persistent game settings stored in user://settings.cfg via Godot's ConfigFile.
/// Covers video, audio, and language preferences.
/// </summary>
public static class GameSettings
{
    private const string ConfigPath = "user://settings.cfg";

    // ── Video (vanilla Main.* defaults from 1.4.6.2) ──────
    public static bool Fullscreen { get; set; } = false;
    public static Vector2I Resolution { get; set; } = new(1920, 1080);
    public static bool ParallaxEnabled { get; set; } = true;
    public static int ParallaxPercent { get; set; } = 100;
    public static int FrameSkipMode { get; set; } = 2; // FrameSkipMode.Subtle
    public static int LightingMode { get; set; } = 3; // LightMode.Color
    public static int GraphicsQuality { get; set; } = 0; // qaStyle Auto
    public static bool BackgroundEnabled { get; set; } = true;
    public static bool GoreVisualsAllowed { get; set; } = true; // ChildSafety.Disabled (true = Blood and Gore On)
    public static bool ForegroundSunlightEffects { get; set; } = true;
    public static bool HeatDistortion { get; set; } = true;
    public static bool StormEffects { get; set; } = true;
    public static int WaveQuality { get; set; } = 3;
    public static float WaveQualityScale => WaveQuality switch { 0 => 0f, 1 => 0.35f, 2 => 0.65f, _ => 1f };
    public static bool TilesSwayInWind { get; set; } = true;
    public static bool ScreenShake { get; set; } = true;
    public static bool FlashyEffectsWorld { get; set; } = true;

    // ── Audio ──────────────────────────────────────────────
    public static float MusicVolume { get; set; } = 1.0f;
    public static float SoundVolume { get; set; } = 1.0f;
    public static float AmbientVolume { get; set; } = 1.0f;
    /// <summary>Vanilla Main.TitleMusicStyle: 0 Current, 1 Old, 2 Console, 3 Random.</summary>
    public static int TitleMusicStyle { get; set; } = 0;

    // ── Interface / Gameplay ───────────────────────────────
    public static float UiScale { get; set; } = 1.0f; // vanilla UIScale range 0.5..2
    public static float CameraZoom { get; set; } = 1.0f; // vanilla GameZoomTarget range 1..2
    public static float Sensitivity { get; set; } = 1.0f;
    public static Color CursorColor { get; set; } = new("c3335b");
    public static Color CursorBorderColor { get; set; } = new(64f / 255f, 64f / 255f, 64f / 255f, 64f / 255f);
    public static bool BossNumbers { get; set; } = true;
    public static bool ShowTips { get; set; } = true;
    public static bool ShowCrosshair { get; set; } = true;
    public static bool ShowDamage { get; set; } = true;
    public static bool VSync { get; set; } = true;
    public static bool AutoSave { get; set; } = true;
    public static bool AutoPause { get; set; } = false;
    public static bool PlayWhenUnfocused { get; set; } = false;
    public static bool ShowItemText { get; set; } = true;
    public static int InvasionProgressMode { get; set; } = 2; // Off/Timed/On
    public static bool PlacementPreview { get; set; } = true;
    public static bool HighlightNewItems { get; set; } = true;
    public static bool MouseShowBuildingGrid { get; set; } = false;
    public static bool GamepadDisableInstructionsDisplay { get; set; } = false;
    public static string MinimapFrame { get; set; } = "Default";
    public static float MapScale { get; set; } = 1.0f;
    public static string ResourceSet { get; set; } = "New";
    public static int DialoguePortraitPreference { get; set; } = 0; // Detailed
    public static bool HoverTextBoxes { get; set; } = true;
    public static bool DisableLeftShiftTrashCan { get; set; } = true;
    public static bool DisableQuickTrash { get; set; } = false;
    public static bool FlashyEffectsInterface { get; set; } = true;
    public static int SmartDoors { get; set; } = 2; // 0 Disabled, 1 GamepadOnly, 2 EnabledForEverything
    public static bool ReversedUpDownArmorSetBonuses { get; set; } = false;
    public static bool HoverControlClick { get; set; } = false; // false Hold, true Click
    public static int LockOnPriority { get; set; } = 2; // ThreeDS (vanilla default)

    public static readonly string[] MinimapFrameKeys =
        ["Default", "Golden", "Remix", "Sticks", "StoneGold", "TwigLeaf", "Leaf", "Retro", "Valkyrie"];
    public static readonly string[] ResourceSetKeys =
        ["New", "Default", "HorizontalBarsWithFullText", "HorizontalBarsWithText", "HorizontalBars", "NewWithText"];

    // ── Smart Cursor (vanilla Main.cSmartCursorModeIsToggleAndNotHold & Player.SmartCursorSettings) ──
    public static bool SmartCursorModeIsToggle { get; set; } = true;
    public static bool SmartAxeAfterPickaxe { get; set; } = false;
    public static bool SmartBlocksEnabled { get; set; } = false;
    public static bool SmartCursorHoldCanReleaseMidUse { get; set; } = false;
    public static bool BlockCrosshair { get; set; } = false;

    // ── Gameplay (vanilla Main.SettingsEnabled_AutoReuseAllItems, default false) ──
    public static bool AutoReuseAllItems { get; set; } = false;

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
        ParallaxPercent = Mathf.Clamp((int)config.GetValue("video", "parallax_percent", 100), 0, 100);
        var resX = (int)config.GetValue("video", "resolution_x", 1920);
        var resY = (int)config.GetValue("video", "resolution_y", 1080);
        Resolution = new Vector2I(resX, resY);
        FrameSkipMode = Mathf.Clamp((int)config.GetValue("video", "frame_skip_mode", 2), 0, 2);
        LightingMode = Mathf.Clamp((int)config.GetValue("video", "lighting_mode", 3), 0, 3);
        GraphicsQuality = Mathf.Clamp((int)config.GetValue("video", "graphics_quality", 0), 0, 3);
        BackgroundEnabled = (bool)config.GetValue("video", "background_enabled", true);
        GoreVisualsAllowed = (bool)config.GetValue("video", "gore_visuals_allowed", true);
        ForegroundSunlightEffects = (bool)config.GetValue("video", "foreground_sunlight_effects", true);
        HeatDistortion = (bool)config.GetValue("video", "heat_distortion", true);
        StormEffects = (bool)config.GetValue("video", "storm_effects", true);
        WaveQuality = Mathf.Clamp((int)config.GetValue("video", "wave_quality", 3), 0, 3);
        TilesSwayInWind = (bool)config.GetValue("video", "tiles_sway_in_wind", true);
        ScreenShake = (bool)config.GetValue("video", "screen_shake", true);
        FlashyEffectsWorld = (bool)config.GetValue("video", "flashy_effects_world", true);

        MusicVolume = Mathf.Clamp((float)config.GetValue("audio", "music_volume", 1.0f), 0f, 1f);
        SoundVolume = Mathf.Clamp((float)config.GetValue("audio", "sound_volume", 1.0f), 0f, 1f);
        AmbientVolume = Mathf.Clamp((float)config.GetValue("audio", "ambient_volume", 1.0f), 0f, 1f);
        TitleMusicStyle = Mathf.Clamp((int)config.GetValue("audio", "title_music_style", 0), 0, 3);

        UiScale = Mathf.Clamp((float)config.GetValue("interface", "scale", 1f), 0.5f, 2.0f);
        CameraZoom = Mathf.Clamp((float)config.GetValue("video", "zoom", 1f), 1.0f, 2.0f);
        Sensitivity = Mathf.Clamp((float)config.GetValue("controls", "sensitivity", 1f), 0.2f, 3f);
        var loadedCursor = (Color)config.GetValue("interface", "cursor_color", CursorColor);
        loadedCursor.A = 1f;
        CursorColor = loadedCursor;
        CursorBorderColor = (Color)config.GetValue("interface", "cursor_border_color", CursorBorderColor);
        BossNumbers = (bool)config.GetValue("interface", "boss_numbers", true);
        ShowTips = (bool)config.GetValue("interface", "show_tips", true);
        ShowCrosshair = (bool)config.GetValue("interface", "crosshair", true);
        ShowDamage = (bool)config.GetValue("interface", "damage", true);
        VSync = (bool)config.GetValue("video", "vsync", true);
        AutoSave = (bool)config.GetValue("general", "auto_save", true);
        AutoPause = (bool)config.GetValue("general", "auto_pause", false);
        PlayWhenUnfocused = (bool)config.GetValue("general", "play_when_unfocused", false);
        ShowItemText = (bool)config.GetValue("interface", "show_item_text", true);
        InvasionProgressMode = Mathf.Clamp((int)config.GetValue("interface", "invasion_progress_mode", 2), 0, 2);
        PlacementPreview = (bool)config.GetValue("interface", "placement_preview", true);
        HighlightNewItems = (bool)config.GetValue("interface", "highlight_new_items", true);
        MouseShowBuildingGrid = (bool)config.GetValue("interface", "building_grid", false);
        GamepadDisableInstructionsDisplay = (bool)config.GetValue("interface", "gamepad_disable_instructions", false);
        MinimapFrame = (string)config.GetValue("interface", "minimap_frame", "Default");
        if (System.Array.IndexOf(MinimapFrameKeys, MinimapFrame) < 0) MinimapFrame = "Default";
        MapScale = Mathf.Clamp((float)config.GetValue("interface", "map_scale", 1f), 0.5f, 1f);
        ResourceSet = (string)config.GetValue("interface", "resource_set", "New");
        if (System.Array.IndexOf(ResourceSetKeys, ResourceSet) < 0) ResourceSet = "New";
        DialoguePortraitPreference = Mathf.Clamp((int)config.GetValue("interface", "portrait_preference", 0), 0, 3);
        HoverTextBoxes = (bool)config.GetValue("interface", "hover_text_boxes", true);
        DisableLeftShiftTrashCan = (bool)config.GetValue("interface", "disable_left_shift_trash_can", true);
        DisableQuickTrash = (bool)config.GetValue("interface", "disable_quick_trash", false);
        FlashyEffectsInterface = (bool)config.GetValue("interface", "flashy_effects_interface", true);
        SmartDoors = Mathf.Clamp((int)config.GetValue("controls", "smart_doors", 2), 0, 2);
        ReversedUpDownArmorSetBonuses = (bool)config.GetValue("controls", "reverse_up_down_armor_set_bonuses", false);
        HoverControlClick = (bool)config.GetValue("controls", "hover_control_click", false);
        LockOnPriority = Mathf.Clamp((int)config.GetValue("controls", "lock_on_priority", 2), 0, 2);
        SmartCursorModeIsToggle = (bool)config.GetValue("controls", "smart_cursor_toggle", true);
        SmartAxeAfterPickaxe = (bool)config.GetValue("controls", "smart_axe_after_pickaxe", false);
        SmartBlocksEnabled = (bool)config.GetValue("controls", "smart_blocks_enabled", false);
        SmartCursorHoldCanReleaseMidUse = (bool)config.GetValue("controls", "smart_cursor_hold_release_mid_use", false);
        BlockCrosshair = (bool)config.GetValue("interface", "block_crosshair", false);
        AutoReuseAllItems = (bool)config.GetValue("controls", "auto_reuse_all_items", false);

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
        config.SetValue("video", "frame_skip_mode", FrameSkipMode);
        config.SetValue("video", "lighting_mode", LightingMode);
        config.SetValue("video", "graphics_quality", GraphicsQuality);
        config.SetValue("video", "background_enabled", BackgroundEnabled);
        config.SetValue("video", "gore_visuals_allowed", GoreVisualsAllowed);
        config.SetValue("video", "foreground_sunlight_effects", ForegroundSunlightEffects);
        config.SetValue("video", "heat_distortion", HeatDistortion);
        config.SetValue("video", "storm_effects", StormEffects);
        config.SetValue("video", "wave_quality", WaveQuality);
        config.SetValue("video", "tiles_sway_in_wind", TilesSwayInWind);
        config.SetValue("video", "screen_shake", ScreenShake);
        config.SetValue("video", "flashy_effects_world", FlashyEffectsWorld);

        config.SetValue("audio", "music_volume", MusicVolume);
        config.SetValue("audio", "sound_volume", SoundVolume);
        config.SetValue("audio", "ambient_volume", AmbientVolume);
        config.SetValue("audio", "title_music_style", TitleMusicStyle);

        config.SetValue("interface", "scale", UiScale);
        config.SetValue("interface", "cursor_color", CursorColor);
        config.SetValue("interface", "cursor_border_color", CursorBorderColor);
        config.SetValue("interface", "boss_numbers", BossNumbers);
        config.SetValue("interface", "show_tips", ShowTips);
        config.SetValue("interface", "crosshair", ShowCrosshair);
        config.SetValue("interface", "damage", ShowDamage);
        config.SetValue("interface", "show_item_text", ShowItemText);
        config.SetValue("interface", "invasion_progress_mode", InvasionProgressMode);
        config.SetValue("interface", "placement_preview", PlacementPreview);
        config.SetValue("interface", "highlight_new_items", HighlightNewItems);
        config.SetValue("interface", "building_grid", MouseShowBuildingGrid);
        config.SetValue("interface", "gamepad_disable_instructions", GamepadDisableInstructionsDisplay);
        config.SetValue("interface", "minimap_frame", MinimapFrame);
        config.SetValue("interface", "map_scale", MapScale);
        config.SetValue("interface", "resource_set", ResourceSet);
        config.SetValue("interface", "portrait_preference", DialoguePortraitPreference);
        config.SetValue("interface", "hover_text_boxes", HoverTextBoxes);
        config.SetValue("interface", "disable_left_shift_trash_can", DisableLeftShiftTrashCan);
        config.SetValue("interface", "disable_quick_trash", DisableQuickTrash);
        config.SetValue("interface", "flashy_effects_interface", FlashyEffectsInterface);
        config.SetValue("controls", "sensitivity", Sensitivity);
        config.SetValue("controls", "smart_doors", SmartDoors);
        config.SetValue("controls", "reverse_up_down_armor_set_bonuses", ReversedUpDownArmorSetBonuses);
        config.SetValue("controls", "hover_control_click", HoverControlClick);
        config.SetValue("controls", "lock_on_priority", LockOnPriority);
        config.SetValue("controls", "smart_cursor_toggle", SmartCursorModeIsToggle);
        config.SetValue("controls", "smart_axe_after_pickaxe", SmartAxeAfterPickaxe);
        config.SetValue("controls", "smart_blocks_enabled", SmartBlocksEnabled);
        config.SetValue("controls", "smart_cursor_hold_release_mid_use", SmartCursorHoldCanReleaseMidUse);
        config.SetValue("interface", "block_crosshair", BlockCrosshair);
        config.SetValue("controls", "auto_reuse_all_items", AutoReuseAllItems);
        config.SetValue("video", "zoom", CameraZoom);
        config.SetValue("video", "vsync", VSync);
        config.SetValue("general", "auto_save", AutoSave);
        config.SetValue("general", "auto_pause", AutoPause);
        config.SetValue("general", "play_when_unfocused", PlayWhenUnfocused);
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
        if (AudioServer.GetBusIndex("Ambient") < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, "Ambient");
        }
        ApplyBusVolume("Music", MusicVolume);
        // Vanilla scales non-ambient SFX by Main.soundVolume per LegacySoundPlayer
        // resolution/play; keep Effects as a unity routing bus (no double scaling).
        ApplyBusVolume("Effects", 1f);
        // Vanilla scales ambient sounds by Main.ambientVolume per play/voice
        // (LegacySoundPlayer.PlaySound / SceneState ambient cues); the Ambient bus
        // is a routing group only and must not attenuate a second time.
        ApplyBusVolume("Ambient", 1f);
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

    private static Image? _cursorShapeImage;
    private static Image? _cursorOutlineImage;
    private static Color _lastAppliedCursorColor = new(-1f, -1f, -1f, -1f);
    public static Color LastAppliedCursorColorForTest => _lastAppliedCursorColor;

    public static void ApplyCursor() => ApplyCursor(CursorColor);

    /// <summary>Apply the vanilla composed cursor with an explicit fill color (Rainbow Cursor
    /// override uses HSL(hue=GlobalTimeWrappedHourly * 0.25 % 1, s=1, l=0.5)).</summary>
    public static void ApplyCursor(Color fillColor)
    {
        _lastAppliedCursorColor = fillColor;
        if (DisplayServer.GetName() == "headless") return;
        var shape = _cursorShapeImage ??= LocalAssets.RawImage("UI/Cursor_0");
        var outline = _cursorOutlineImage ??= LocalAssets.RawImage("UI/Cursor_11");
        if (shape == null || outline == null) return;
        using var cursor = (Image)outline.Duplicate();
        using var fill = (Image)shape.Duplicate();
        for (int y = 0; y < cursor.GetHeight(); y++)
            for (int x = 0; x < cursor.GetWidth(); x++)
            {
                var border = cursor.GetPixel(x, y);
                cursor.SetPixel(x, y, border * CursorBorderColor);
            }
        for (int y = 0; y < fill.GetHeight(); y++)
            for (int x = 0; x < fill.GetWidth(); x++)
                fill.SetPixel(x, y, fill.GetPixel(x, y) * fillColor);
        cursor.BlendRect(fill, new Rect2I(Vector2I.Zero, fill.GetSize()), new Vector2I(2, 2));
        var texture = ImageTexture.CreateFromImage(cursor);
        Input.SetCustomMouseCursor(texture, Input.CursorShape.Arrow, new Vector2(2, 2));
        Input.SetCustomMouseCursor(texture, Input.CursorShape.PointingHand, new Vector2(2, 2));
    }

    public static Color RainbowCursorColor(float globalTimeWrappedHourly)
    {
        float hue = globalTimeWrappedHourly * 0.25f % 1f;
        if (hue < 0f) hue += 1f;
        return HslToRgb(hue, 1f, 0.5f);
    }

    private static Color HslToRgb(float hue, float saturation, float luminosity)
    {
        byte r, g, b;
        if (saturation == 0f)
        {
            byte v = (byte)Math.Round((double)luminosity * 255.0);
            r = g = b = v;
        }
        else
        {
            double t2 = luminosity < 0.5f
                ? luminosity * (1.0 + saturation)
                : luminosity + saturation - luminosity * saturation;
            double t1 = 2.0 * luminosity - t2;
            r = (byte)Math.Round(Hue2Rgb(hue + 1.0 / 3.0, t1, t2) * 255.0);
            g = (byte)Math.Round(Hue2Rgb(hue, t1, t2) * 255.0);
            b = (byte)Math.Round(Hue2Rgb(hue - 1.0 / 3.0, t1, t2) * 255.0);
        }
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    private static double Hue2Rgb(double c, double t1, double t2)
    {
        if (c < 0.0) c += 1.0;
        if (c > 1.0) c -= 1.0;
        if (6.0 * c < 1.0) return t1 + (t2 - t1) * 6.0 * c;
        if (2.0 * c < 1.0) return t2;
        if (3.0 * c < 2.0) return t1 + (t2 - t1) * (2.0 / 3.0 - c) * 6.0;
        return t1;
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
