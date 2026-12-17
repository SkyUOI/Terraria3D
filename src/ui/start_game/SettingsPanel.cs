using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Settings panel controller. Bridges directly to StartGame (C#) instead of via Call().
/// </summary>
public partial class SettingsPanel : Control
{
    [Export]
    public UIManager UIManager { get; set; }
    [Export]
    public StartGame StartGame { get; set; }

    public override void _Ready()
    {
        Hide();
        UIManager.RegisterPanel(UIManager.MenuPanel.Settings, this);
        LoadSettings();
        ConnectSignals();
        PopulateKeybindings();
        ApplyVanillaTheme();
        ApplyResponsiveScale();
        if (GetViewport() != null)
            GetViewport().SizeChanged += ApplyResponsiveScale;
    }

    public override void _ExitTree()
    {
        if (GetViewport() != null)
            GetViewport().SizeChanged -= ApplyResponsiveScale;
        base._ExitTree();
    }

    private void LoadSettings()
    {
        var fullscreenCheck = Find<CheckButton>("FullscreenCheck");
        if (fullscreenCheck != null)
            fullscreenCheck.ButtonPressed = StartGame.GetFullscreen();

        var resOption = Find<OptionButton>("ResolutionOption");
        if (resOption != null)
        {
            PopulateResolutions(resOption);
            var rx = StartGame.GetResolutionX();
            var ry = StartGame.GetResolutionY();
            for (int i = 0; i < resOption.ItemCount; i++)
            {
                if (resOption.GetItemText(i) == $"{rx}x{ry}")
                {
                    resOption.Select(i);
                    break;
                }
            }
        }

        var parallaxSlider = Find<HSlider>("ParallaxSlider");
        if (parallaxSlider != null)
            parallaxSlider.Value = StartGame.GetParallaxPercent();

        var musicSlider = Find<HSlider>("MusicSlider");
        if (musicSlider != null)
            musicSlider.Value = StartGame.GetMusicVolume() * 100.0;

        var soundSlider = Find<HSlider>("SoundSlider");
        if (soundSlider != null)
            soundSlider.Value = StartGame.GetSoundVolume() * 100.0;

        if (Find<TabContainer>("TabContainer") is { } tabs)
        {
            // Give translated tab titles and language names the full panel width.
            var content = tabs.GetParent<VBoxContainer>();
            content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 18);
            tabs.SizeFlagsVertical = SizeFlags.ExpandFill;
            tabs.SetTabTitle(0, Tr("Legacy.LegacyMenu.63"));
            tabs.SetTabTitle(1, Tr("Legacy.LegacyMenu.65"));
            tabs.SetTabTitle(2, Tr("Legacy.LegacyMenu.66"));
            tabs.SetTabTitle(3, Tr("Legacy.LegacyMenu.103"));
        }
        if (Find<Label>("LanguageLabel") is { } label) label.Text = "Legacy.LegacyMenu.103";
        var langOption = Find<OptionButton>("LanguageOption");
        if (langOption != null)
        {
            langOption.Clear();
            foreach (var (code, name) in GameSettings.Languages)
            {
                if (!GameSettings.Available(code)) continue;
                langOption.AddItem(name);
                langOption.SetItemMetadata(langOption.ItemCount - 1, code);
            }
            var currentLang = StartGame.GetLanguage();
            for (int i = 0; i < langOption.ItemCount; i++)
            {
                if ((string)langOption.GetItemMetadata(i) == currentLang)
                {
                    langOption.Select(i);
                    break;
                }
            }
        }

        var backBtn = Find<Button>("BackButton");
        if (backBtn != null)
        {
            backBtn.Text = Tr("Legacy.LegacyMenu.5");
            backBtn.Pressed += OnBackPressed;
        }
    }

    private void ConnectSignals()
    {
        var fc = Find<CheckButton>("FullscreenCheck");
        if (fc != null) fc.Toggled += OnFullscreenChanged;
        var ro = Find<OptionButton>("ResolutionOption");
        if (ro != null) ro.ItemSelected += OnResolutionChanged;
        var ps = Find<HSlider>("ParallaxSlider");
        if (ps != null) ps.ValueChanged += OnParallaxChanged;
        var ms = Find<HSlider>("MusicSlider");
        if (ms != null) ms.ValueChanged += OnMusicChanged;
        var ss = Find<HSlider>("SoundSlider");
        if (ss != null) ss.ValueChanged += OnSoundChanged;
        var lo = Find<OptionButton>("LanguageOption");
        if (lo != null) lo.ItemSelected += OnLanguageChanged;
    }

    private void PopulateResolutions(OptionButton option)
    {
        option.Clear();
        var resos = new Vector2I[]
        {
            new(1280, 720), new(1600, 900),
            new(1920, 1080), new(2560, 1440),
        };
        for (int i = 0; i < resos.Length; i++)
        {
            var r = resos[i];
            option.AddItem($"{r.X}x{r.Y}", i);
        }
    }

    private void PopulateKeybindings()
    {
        var kbList = Find<VBoxContainer>("KeybindingsList");
        if (kbList == null) return;

        foreach (var child in kbList.GetChildren())
            child.QueueFree();

        var actions = InputMap.GetActions();
        actions.Sort();
        foreach (var actionName in actions)
        {
            var nameStr = actionName.ToString();
            if (nameStr!.StartsWith("ui_") || nameStr == "escape")
                continue;

            var events = InputMap.ActionGetEvents(actionName);
            if (events.Count == 0) continue;

            var label = new Label();
            string keyStr = "";
            foreach (var ev in events)
            {
                if (ev is InputEventKey keyEvent)
                {
                    keyStr = keyEvent.AsText();
                    break;
                }
            }
            if (string.IsNullOrEmpty(keyStr))
                keyStr = "(gamepad)";

            label.Text = $"{nameStr.Capitalize()}: {keyStr}";
            label.AddThemeFontSizeOverride("font_size", 18);
            kbList.AddChild(label);
        }
    }

    private Label? _fullscreenToggleLabel;
    private CheckButton? _fullscreenCheck;

    private static StyleBoxFlat BlueBox(string bg, string border, int borderWidth = 2, int margin = 8) => new()
    {
        BgColor = new Color(bg),
        BorderColor = new Color(border),
        BorderWidthLeft = borderWidth,
        BorderWidthRight = borderWidth,
        BorderWidthTop = borderWidth,
        BorderWidthBottom = borderWidth,
        ContentMarginLeft = margin,
        ContentMarginRight = margin,
        ContentMarginTop = margin,
        ContentMarginBottom = margin,
    };

    private static StyleBoxTexture PanelTextureStyle(string textureName, Color tint,
        int textureMargin, int contentMargin)
    {
        var texture = LocalAssets.Image("UI/" + textureName);
        var box = new StyleBoxTexture
        {
            ModulateColor = tint,
            TextureMarginLeft = textureMargin,
            TextureMarginTop = textureMargin,
            TextureMarginRight = textureMargin,
            TextureMarginBottom = textureMargin,
            ContentMarginLeft = contentMargin,
            ContentMarginTop = contentMargin,
            ContentMarginRight = contentMargin,
            ContentMarginBottom = contentMargin,
        };
        if (texture != null) box.Texture = texture;
        return box;
    }

    private void ApplyResponsiveScale()
    {
        var panel = GetNodeOrNull<Control>("PanelContainer");
        if (panel == null) return;
        var viewport = GetViewportRect().Size;
        float scale = Math.Max(0.7f, Math.Min(viewport.Y / 982f, viewport.X / 780f));
        panel.Scale = Vector2.One * scale;
    }

    private void ApplyVanillaTheme()
    {
        var panelContainer = GetNodeOrNull<PanelContainer>("PanelContainer");
        var panel = panelContainer?.GetNodeOrNull<Panel>("Panel");
        var vbox = panel?.GetNodeOrNull<VBoxContainer>("VBoxContainer");
        if (panelContainer == null || panel == null || vbox == null) return;

        panelContainer.AnchorLeft = panelContainer.AnchorRight = 0.5f;
        panelContainer.AnchorTop = panelContainer.AnchorBottom = 0.5f;
        panelContainer.OffsetLeft = -320f;
        panelContainer.OffsetTop = -240f;
        panelContainer.OffsetRight = 320f;
        panelContainer.OffsetBottom = 240f;
        panelContainer.GrowHorizontal = GrowDirection.Both;
        panelContainer.GrowVertical = GrowDirection.Both;
        panelContainer.PivotOffset = new Vector2(320f, 240f);
        // Outer black border + vanilla textured blue UIPanel background.
        panelContainer.AddThemeStyleboxOverride("panel",
            PanelTextureStyle("PanelBorder", Colors.Black, 12, 12));
        panel.AddThemeStyleboxOverride("panel",
            PanelTextureStyle("PanelBackground", new Color("180f4dcd"), 12, 0));
        vbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 22);
        vbox.AddThemeConstantOverride("separation", 8);

        var title = Find<Label>("TitleLabel");
        if (title != null)
            TerrariaUiKit.StyleLabel(title, 24, Colors.White, 4);

        var tabs = Find<TabContainer>("TabContainer");
        if (tabs != null)
        {
            tabs.AddThemeStyleboxOverride("panel",
                BlueBox("424599d9", "0d1438", 2, 14));
            // TabContainer propagates these overrides to its internal TabBar.
            tabs.AddThemeStyleboxOverride("tab_selected",
                BlueBox("495eab", "000000", 2, 7));
            tabs.AddThemeStyleboxOverride("tab_unselected",
                BlueBox("253463cc", "182647", 2, 7));
            tabs.AddThemeStyleboxOverride("tab_hovered",
                BlueBox("5a74d5", "182647", 2, 7));
            tabs.AddThemeStyleboxOverride("tab_focus", new StyleBoxEmpty());
            tabs.AddThemeStyleboxOverride("tab_disabled", new StyleBoxEmpty());
            tabs.AddThemeColorOverride("font_selected_color", new Color("ffd86b"));
            tabs.AddThemeColorOverride("font_unselected_color", new Color("b6c5ef"));
            tabs.AddThemeColorOverride("font_hovered_color", Colors.White);
            tabs.AddThemeColorOverride("font_outline_color", Colors.Black);
            tabs.AddThemeConstantOverride("outline_size", 2);
            tabs.AddThemeFontSizeOverride("font_size", 18);
            tabs.AddThemeConstantOverride("side_margin", 0);
            tabs.FocusMode = FocusModeEnum.None;
            foreach (Node node in tabs.FindChildren("*", "Label", true, false))
                if (node is Label label)
                    TerrariaUiKit.StyleLabel(label, 18, Colors.White, 2);
        }

        StyleSlider(Find<HSlider>("ParallaxSlider"));
        StyleSlider(Find<HSlider>("MusicSlider"));
        StyleSlider(Find<HSlider>("SoundSlider"));
        StyleOption(Find<OptionButton>("ResolutionOption"));
        StyleOption(Find<OptionButton>("LanguageOption"));

        _fullscreenCheck = Find<CheckButton>("FullscreenCheck");
        if (_fullscreenCheck != null)
        {
            var video = _fullscreenCheck.GetParent();
            _fullscreenCheck.Visible = false;
            var toggle = TerrariaUiKit.CreateBigPanelButton("FullscreenToggle", "", 20);
            toggle.CustomMinimumSize = new Vector2(0, 40);
            toggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            video.AddChild(toggle);
            video.MoveChild(toggle, _fullscreenCheck.GetIndex());
            _fullscreenToggleLabel = toggle.GetNodeOrNull<Label>("Visual/Content/TextLabel");
            toggle.Pressed += () =>
            {
                if (_fullscreenCheck == null) return;
                _fullscreenCheck.SetPressedNoSignal(!_fullscreenCheck.ButtonPressed);
                OnFullscreenChanged(_fullscreenCheck.ButtonPressed);
                UpdateFullscreenToggleLabel();
            };
            _fullscreenCheck.Toggled += _ => UpdateFullscreenToggleLabel();
            UpdateFullscreenToggleLabel();
        }

        var controls = Find<ScrollContainer>("ScrollContainer");
        if (controls != null)
        {
            controls.SizeFlagsVertical = SizeFlags.ExpandFill;
            controls.CustomMinimumSize = new Vector2(0, 210);
        }

        var back = Find<Button>("BackButton");
        if (back != null)
        {
            back.Flat = false;
            back.FocusMode = FocusModeEnum.None;
            back.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            back.CustomMinimumSize = new Vector2(200, 42);
            back.AddThemeFontOverride("font", TerrariaUiKit.GetFont());
            back.AddThemeFontSizeOverride("font_size", 23);
            back.AddThemeConstantOverride("outline_size", 3);
            back.AddThemeColorOverride("font_outline_color", Colors.Black);
            back.AddThemeColorOverride("font_color", Colors.White);
            back.AddThemeColorOverride("font_hover_color", new Color("ffd86b"));
            back.AddThemeColorOverride("font_pressed_color", new Color("ffd86b"));
            back.AddThemeStyleboxOverride("normal", BlueBox("3f5297cc", "000000", 2, 6));
            back.AddThemeStyleboxOverride("hover", BlueBox("495eab", "ffd86b", 2, 6));
            back.AddThemeStyleboxOverride("pressed", BlueBox("495eab", "ffffff", 2, 6));
            back.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        }

        UpdateSettingLabels();
    }

    private static void StyleSlider(HSlider? slider)
    {
        if (slider == null) return;
        slider.FocusMode = FocusModeEnum.None;
        var grabber = LocalAssets.Image("ColorSlider");
        slider.AddThemeIconOverride("grabber", grabber);
        slider.AddThemeIconOverride("grabber_highlight", grabber);
        slider.AddThemeIconOverride("grabber_disabled", grabber);
        var track = new StyleBoxFlat
        {
            BgColor = new Color("16172c"),
            BorderColor = Colors.Black,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        var fill = (StyleBoxFlat)track.Duplicate();
        fill.BgColor = new Color("c8cbe0");
        slider.AddThemeStyleboxOverride("slider", track);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        slider.CustomMinimumSize = new Vector2(0, 26);
    }

    private static void StyleOption(OptionButton? option)
    {
        if (option == null) return;
        option.FocusMode = FocusModeEnum.None;
        option.AddThemeFontOverride("font", TerrariaUiKit.GetFont());
        option.AddThemeFontSizeOverride("font_size", 17);
        option.AddThemeConstantOverride("outline_size", 2);
        option.AddThemeColorOverride("font_outline_color", Colors.Black);
        option.AddThemeColorOverride("font_color", Colors.White);
        option.AddThemeColorOverride("font_hover_color", new Color("ffd86b"));
        option.AddThemeColorOverride("font_pressed_color", Colors.White);
        option.AddThemeColorOverride("font_focus_color", Colors.White);
        option.AddThemeStyleboxOverride("normal", BlueBox("182647", "5a74d5", 2, 7));
        option.AddThemeStyleboxOverride("hover", BlueBox("24345f", "ffd86b", 2, 7));
        option.AddThemeStyleboxOverride("pressed", BlueBox("182647", "ffd86b", 2, 7));
        option.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        option.CustomMinimumSize = new Vector2(0, 34);
        var popup = option.GetPopup();
        if (popup != null)
        {
            popup.AddThemeStyleboxOverride("panel", BlueBox("182647", "5a74d5", 2, 6));
            popup.AddThemeColorOverride("font_color", Colors.White);
            popup.AddThemeColorOverride("font_hover_color", new Color("ffd86b"));
            popup.AddThemeConstantOverride("outline_size", 2);
            popup.AddThemeColorOverride("font_outline_color", Colors.Black);
        }
    }

    private void UpdateFullscreenToggleLabel()
    {
        if (_fullscreenToggleLabel == null || _fullscreenCheck == null) return;
        string label = Tr("Legacy.LegacyMenu.50");
        string state = Tr(_fullscreenCheck.ButtonPressed ? "Legacy.LegacyMenu.126" : "Legacy.LegacyMenu.117");
        _fullscreenToggleLabel.Text = $"{label}   {state}";
    }

    private void UpdateSettingLabels()
    {
        void SetLabel(string name, string titleKey, HSlider? slider)
        {
            if (slider == null) return;
            var label = Find<Label>(name);
            if (label != null)
                label.Text = $"{Tr(titleKey)} {Mathf.RoundToInt((float)slider.Value)}%";
        }
        SetLabel("MusicLabel", "Legacy.LegacyMenu.99", Find<HSlider>("MusicSlider"));
        SetLabel("SoundLabel", "Legacy.LegacyMenu.98", Find<HSlider>("SoundSlider"));
        SetLabel("ParallaxLabel", "Legacy.LegacyMenu.52", Find<HSlider>("ParallaxSlider"));
    }

    // ── Signal handlers ──────────────────────────────────────────

    private void OnFullscreenChanged(bool toggled)
    {
        StartGame.SetFullscreen(toggled);
    }

    private void OnResolutionChanged(long idx)
    {
        var ro = Find<OptionButton>("ResolutionOption");
        if (ro == null) return;
        var parts = ro.GetItemText((int)idx).Split('x');
        if (parts.Length == 2)
            StartGame.SetResolution(int.Parse(parts[0]), int.Parse(parts[1]));
    }

    private void OnParallaxChanged(double value)
    {
        StartGame.SetParallaxPercent((int)value);
        UpdateSettingLabels();
    }

    private void OnMusicChanged(double value)
    {
        StartGame.SetMusicVolume((float)(value / 100.0));
        UpdateSettingLabels();
    }

    private void OnSoundChanged(double value)
    {
        StartGame.SetSoundVolume((float)(value / 100.0));
        UpdateSettingLabels();
    }

    private void OnLanguageChanged(long idx)
    {
        var lo = Find<OptionButton>("LanguageOption");
        if (lo == null) return;
        StartGame.SetLanguage((string)lo.GetItemMetadata((int)idx));
    }

    private void OnBackPressed()
    {
        UIManager.GoBack();
    }

    /// <summary>
    /// Settings controls are nested inside tab containers.
    /// </summary>
    private T Find<T>(string name) where T : class
    {
        return FindChild(name, true, false) as T;
    }
}
