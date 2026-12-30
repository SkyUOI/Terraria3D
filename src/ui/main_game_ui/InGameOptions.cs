using System;
using Godot;
using Terraria3D.achievements;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Control _options = null!;
    private Control _settingsPage = null!;
    private readonly Button[] _categories = new Button[6];
    private float _row;
    private const float SettingsRightCenterX = 147.5f;
    private const float SettingsSliderCenterX = 77.5f;
    private const float SettingsSliderX = 152f;
    private const float SettingsSliderWidth = 133.5f;
    private string Menu(int key) => Tr($"Legacy.LegacyMenu.{key}");

    private void BuildSettingsModal()
    {
        _settingsModal = Layer(this, "InGameSettingsModal");
        _settingsModal.MouseFilter = MouseFilterEnum.Stop;
        _settingsModal.ZIndex = 40;
        _settingsModal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _settingsModal.Visible = false;
        // Vanilla IngameOptions.Draw: Utils.DrawInvBG uses Inventory_Back13 with
        // ten-pixel corners; outer panel Color(33,15,91,255)*0.685 and the two
        // category/options columns use the default Color(63,65,151,255)*0.785.
        // Vanilla IngameOptions.Draw: vector2 670x480 and num3 20 => outer
        // DrawInvBG panel 710x520; left column width 315 at x=30 and right
        // column width 305 at x=375, both at y=70 with 420 height.
        _options = VanillaInvPanel(_settingsModal, "Options", new Rect2(0, 0, 710, 520),
            new Color(33f / 255f, 15f / 255f, 91f / 255f, 1f) * 0.685f);
        var title = Caption(_options, "SettingsTitle", Tr("Main.GameUI.SettingsMenu"), 0, 14, 19);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Size = new Vector2(710, 30);
        var defaultInvBack = new Color(63f / 255f, 65f / 255f, 151f / 255f, 1f) * 0.785f;
        var categories = VanillaInvPanel(_options, "Categories", new Rect2(30, 70, 315, 420), defaultInvBack);
        _settingsPage = VanillaInvPanel(_options, "OptionsPage", new Rect2(375, 70, 305, 420), defaultInvBack);

        int[] labels = [114, 210, 63, 218, 219, 131];
        for (int i = 0; i < labels.Length; i++)
        {
            int category = i;
            _categories[i] = OptionCategory(categories, $"Category_{i}", Menu(labels[i]), i, () => ShowOptions(category));
        }
        OptionCategory(categories, "ResumeBtn", Menu(118), 6, () => { CloseSettings(); SetPlayerInventoryOpen(false); });
        OptionCategory(categories, "SaveExitBtn", Ui(35), 7, () =>
        {
            CloseSettings();
            SetPlayerInventoryOpen(false);
            Player.MainScene?.SaveAndExitToMenu();
        });
    }

    private static NinePatchRect VanillaInvPanel(Node parent, string name, Rect2 rect, Color color)
    {
        var panel = new NinePatchRect
        {
            Name = name,
            Texture = LocalAssets.Image("Inventory_Back13"),
            TextureFilter = TextureFilterEnum.Nearest,
            Position = rect.Position,
            Size = rect.Size,
            SelfModulate = color,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        parent.AddChild(panel);
        return panel;
    }

    private static Button OptionCategory(Node parent, string name, string text, int row, Action action)
    {
        var option = TextAction(parent, name, text, action, 33, new Color("ababab"));
        option.Position = new Vector2(157.5f - option.Size.X * 0.5f, 10 + row * 47.5f);
        return option;
    }

    private void OpenSettings()
    {
        Sound("Menu_Open");
        _settingsModal.Visible = true;
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = false;
        PositionSettings();
        ShowOptions(0);
        SyncMouseMode();
    }

    private void CloseSettings()
    {
        GameSettings.Save();
        _settingsModal.Visible = false;
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = true;
        SyncMouseMode();
    }

    private void PositionSettings()
    {
        _options.Scale = Vector2.One * Math.Min(_lastViewport.Y / 982f, _lastViewport.X / 780f);
        _options.Position = ((_lastViewport - _options.Size * _options.Scale) * 0.5f).Round();
    }

    private void ShowOptions(int index)
    {
        for (int i = 0; i < _categories.Length; i++)
            _categories[i].AddThemeColorOverride("font_color", i == index ? Colors.Gold : new Color("ababab"));
        foreach (Node node in _settingsPage.GetChildren())
        {
            _settingsPage.RemoveChild(node);
            node.QueueFree();
        }
        _row = 8;
        switch (index)
        {
            case 0:
                Heading(Menu(65));
                SliderRow("MusicVolume", Menu(99), GameSettings.MusicVolume, 0, 1, v =>
                {
                    GameSettings.MusicVolume = v;
                    GameSettings.EnsureMusicBus();
                });
                SliderRow("SoundVolume", Menu(98), GameSettings.SoundVolume, 0, 1, v =>
                {
                    GameSettings.SoundVolume = v;
                    GameSettings.EnsureMusicBus();
                });
                _row += 18;
                Heading(Tr("Main.GameUI.ZoomCategory"));
                SliderRow("CameraZoom", Tr("Main.Terraria3D.Settings.Zoom"), GameSettings.CameraZoom, 0.8f, 1.5f,
                    v => { GameSettings.CameraZoom = v; Player.ApplyZoom(); });
                SliderRow("UiScale", Tr("Main.Terraria3D.Settings.UiScale"), GameSettings.UiScale, 0.7f, 1.4f,
                    v => { GameSettings.UiScale = v; LayoutHud(); });
                _row += 18;
                Heading(Tr("Main.GameUI.Gameplay"));
                ToggleRow("AutoSave", Tr("Main.Terraria3D.Settings.Autosave"), () => GameSettings.AutoSave, v => GameSettings.AutoSave = v);
                ActionRow("ToggleCamBtn", () => Player.ThirdPersonView ? Tr("Main.Terraria3D.Settings.ThirdPerson") :
                    Tr("Main.Terraria3D.Settings.FirstPerson"), Player.ToggleCameraView);
                _row += 16;
                Heading($"{Player.MainScene?.WorldName}   {Player.MainScene?.FormattedTime}");
                break;
            case 1:
                Heading(Menu(210));
                ToggleRow("ShowTips", Tr("Main.Terraria3D.Settings.ItemTooltips"), () => GameSettings.ShowTips, v => GameSettings.ShowTips = v);
                ToggleRow("BossNumbers", Tr("Main.Terraria3D.Settings.BossHealthText"), () => GameSettings.BossNumbers, v => GameSettings.BossNumbers = v);
                ToggleRow("ShowDamage", Tr("Main.Terraria3D.Settings.DamageNumbers"), () => GameSettings.ShowDamage, v => GameSettings.ShowDamage = v);
                ActionRow("MapStyle", () => _minimap.MapStyle switch
                {
                    1 => Tr("Main.Terraria3D.Settings.Minimap"),
                    2 => Tr("Main.Terraria3D.Settings.OverlayMap"),
                    _ => Tr("Main.Terraria3D.Settings.MapOff"),
                }, _minimap.ToggleMinimapVisible);
                break;
            case 2:
                Heading(Menu(63));
                ToggleRow("Fullscreen", Tr("Main.Terraria3D.Settings.Fullscreen"), () => GameSettings.Fullscreen, value =>
                {
                    GameSettings.Fullscreen = value;
                    if (DisplayServer.GetName() != "headless")
                        DisplayServer.WindowSetMode(value ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
                });
                ToggleRow("VSync", Tr("Main.Terraria3D.Settings.VSync"), () => GameSettings.VSync, v =>
                {
                    GameSettings.VSync = v;
                    GameSettings.ApplyVSync();
                });
                SliderRow("Parallax", Tr("Main.Terraria3D.Settings.Parallax"), GameSettings.ParallaxPercent / 100f, 0, 1, v =>
                    GameSettings.ParallaxPercent = Mathf.RoundToInt(v * 100));
                break;
            case 3:
                Heading(Menu(64));
                SliderRow("Red", Tr("Main.Terraria3D.Settings.Red"), GameSettings.CursorColor.R, 0, 1, v => AdjustCursor(0, v));
                SliderRow("Green", Tr("Main.Terraria3D.Settings.Green"), GameSettings.CursorColor.G, 0, 1, v => AdjustCursor(1, v));
                SliderRow("Blue", Tr("Main.Terraria3D.Settings.Blue"), GameSettings.CursorColor.B, 0, 1, v => AdjustCursor(2, v));
                ToggleRow("Crosshair", Tr("Main.Terraria3D.Settings.Crosshair"), () => GameSettings.ShowCrosshair, v => GameSettings.ShowCrosshair = v);
                ToggleRow("BlockCrosshair", Tr("Main.Terraria3D.Settings.BlockCrosshair"), () => GameSettings.BlockCrosshair, v =>
                {
                    GameSettings.BlockCrosshair = v;
                    RefreshCrosshairStyle();
                });
                ToggleRow("SmartCursorHoldRelease", Tr("Main.Terraria3D.Settings.SmartCursorHoldRelease"),
                    () => GameSettings.SmartCursorHoldCanReleaseMidUse,
                    v => GameSettings.SmartCursorHoldCanReleaseMidUse = v);
                _row += 10;
                Heading(Menu(161));
                ActionRow("SmartCursorMode", () => Menu(GameSettings.SmartCursorModeIsToggle ? 121 : 122),
                    () => GameSettings.SmartCursorModeIsToggle = !GameSettings.SmartCursorModeIsToggle);
                ActionRow("SmartAxePriority", () => Menu(GameSettings.SmartAxeAfterPickaxe ? 214 : 213),
                    () => GameSettings.SmartAxeAfterPickaxe = !GameSettings.SmartAxeAfterPickaxe);
                ActionRow("SmartBlocks", () => Menu(GameSettings.SmartBlocksEnabled ? 215 : 216),
                    () => GameSettings.SmartBlocksEnabled = !GameSettings.SmartBlocksEnabled);
                break;
            case 4:
                Heading(Menu(219));
                SliderRow("Sensitivity", Tr("Main.Terraria3D.Settings.Sensitivity"), GameSettings.Sensitivity, 0.2f, 3, v => GameSettings.Sensitivity = v);
                _row += 12;
                Heading(Tr("Main.Terraria3D.Settings.Controls.Move"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.Jump"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.UseItem"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.Talk"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.OpenChest"));
                Heading("Esc   " + Ui(4));
                Heading(Tr("Main.Terraria3D.Settings.Controls.QuickHeal"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.QuickMana"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.QuickBuff"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.GrappleMount"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.Journey"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.SwitchView"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.Map"));
                Heading(Tr("Main.Terraria3D.Settings.Controls.RightClick"));
                Heading("Ctrl   " + Menu(161));
                break;
            case 5:
                {
                    string achievementsTitle = TranslationServer.Translate("Main.UI.Achievements").ToString();
                    if (string.IsNullOrEmpty(achievementsTitle) || achievementsTitle == "Main.UI.Achievements")
                        achievementsTitle = Menu(131);
                    Heading($"{achievementsTitle}   {AchievementManager.UnlockedCount} / {AchievementManager.TotalCount}");
                    var view = new Terraria3D.ui.start_game.AchievementsPanelView
                    {
                        Name = "InGameAchievementsView",
                        CompactMode = true,
                        ShowTitleTab = false,
                        ShowBackButton = false,
                        Position = new Vector2(0, 38),
                        Size = new Vector2(305, 382),
                    };
                    _settingsPage.AddChild(view);
                    break;
                }
        }
    }

    private static void AdjustCursor(int channel, float value)
    {
        var color = GameSettings.CursorColor;
        color[channel] = value;
        GameSettings.CursorColor = color;
        GameSettings.ApplyCursor();
    }

    private void Heading(string title)
    {
        var label = Caption(_settingsPage, "Heading", title, SettingsRightCenterX - 152.5f, _row, 17);
        label.Size = new Vector2(305, 25);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        _row += 28;
    }

    private void SliderRow(string name, string title, float value, float min, float max, Action<float> onChange)
    {
        var label = Caption(_settingsPage, name + "Value", $"{title} {value:P0}", 0, _row, 16);
        void CenterLabel(string text)
        {
            label.Text = text;
            label.Position = new Vector2(SettingsSliderCenterX - label.GetCombinedMinimumSize().X * 0.5f, _row);
        }
        CenterLabel($"{title} {value:P0}");
        var slider = new HSlider
        {
            Name = name,
            MinValue = min,
            MaxValue = max,
            Step = 0.01,
            Value = value,
            Position = new Vector2(SettingsSliderX, _row),
            Size = new Vector2(SettingsSliderWidth, 24),
            FocusMode = FocusModeEnum.None,
        };
        var grabber = LocalAssets.Image("ColorSlider");
        slider.AddThemeIconOverride("grabber", grabber);
        slider.AddThemeIconOverride("grabber_highlight", grabber);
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
        slider.ValueChanged += current =>
        {
            CenterLabel($"{title} {current:P0}");
            onChange((float)current);
        };
        _settingsPage.AddChild(slider);
        _row += 27;
    }

    private void ActionRow(string name, Func<string> title, Action action)
    {
        Button button = null!;
        button = TextAction(_settingsPage, name, title(), () =>
        {
            action();
            button.Text = title();
        }, 17, new Color("c5c5c5"));
        button.Position = new Vector2(SettingsRightCenterX - 150f, _row);
        button.Size = new Vector2(300, 26);
        button.PivotOffset = button.Size * 0.5f;
        _row += 29;
    }

    private void ToggleRow(string name, string title, Func<bool> read, Action<bool> write) =>
        ActionRow(name, () => title + "  " + (read() ? Tr("Legacy.LegacyMenu.126") : Tr("Legacy.LegacyMenu.117")), () => write(!read()));
}
