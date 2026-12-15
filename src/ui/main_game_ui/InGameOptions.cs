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
    private string Menu(int key) => Tr($"Legacy.LegacyMenu.{key}");

    private void BuildSettingsModal()
    {
        _settingsModal = Layer(this, "InGameSettingsModal");
        _settingsModal.MouseFilter = MouseFilterEnum.Stop;
        _settingsModal.ZIndex = 40;
        _settingsModal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _settingsModal.Visible = false;
        _options = Panel(_settingsModal, "Options", new Rect2(0, 0, 708, 520), new Color("180f4dbf"));
        var title = Caption(_options, "SettingsTitle", Tr("Main.GameUI.SettingsMenu"), 0, 14, 19);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Size = new Vector2(708, 30);
        var categories = Panel(_options, "Categories", new Rect2(30, 70, 312, 420), new Color("424599cc"));
        _settingsPage = Panel(_options, "OptionsPage", new Rect2(374, 70, 304, 420), new Color("424599cc"));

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

    private static Button OptionCategory(Node parent, string name, string text, int row, Action action)
    {
        var option = TextAction(parent, name, text, action, 33, new Color("ababab"));
        option.Position = new Vector2(156 - option.Size.X * 0.5f, 10 + row * 47.5f);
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
                SliderRow("CameraZoom", Local("缩放", "Zoom"), GameSettings.CameraZoom, 0.8f, 1.5f,
                    v => { GameSettings.CameraZoom = v; Player.ApplyZoom(); });
                SliderRow("UiScale", Local("界面", "UI Scale"), GameSettings.UiScale, 0.7f, 1.4f,
                    v => { GameSettings.UiScale = v; LayoutHud(); });
                _row += 18;
                Heading(Tr("Main.GameUI.Gameplay"));
                ToggleRow("AutoSave", Local("自动保存", "Autosave"), () => GameSettings.AutoSave, v => GameSettings.AutoSave = v);
                ActionRow("ToggleCamBtn", () => Player.ThirdPersonView ? Local("第三人称", "Third Person") :
                    Local("第一人称", "First Person"), Player.ToggleCameraView);
                _row += 16;
                Heading($"{Player.MainScene?.WorldName}   {Player.MainScene?.FormattedTime}");
                break;
            case 1:
                Heading(Menu(210));
                ToggleRow("ShowTips", Local("物品提示", "Item Tooltips"), () => GameSettings.ShowTips, v => GameSettings.ShowTips = v);
                ToggleRow("BossNumbers", Local("显示 Boss 生命值", "Boss Health Text"), () => GameSettings.BossNumbers, v => GameSettings.BossNumbers = v);
                ToggleRow("ShowDamage", Local("伤害数字", "Damage Numbers"), () => GameSettings.ShowDamage, v => GameSettings.ShowDamage = v);
                ActionRow("MapStyle", () => _minimap.MapStyle switch
                {
                    1 => Local("小地图", "Minimap"), 2 => Local("半透明地图", "Overlay Map"), _ => Local("关闭地图", "Map Off"),
                }, _minimap.ToggleMinimapVisible);
                break;
            case 2:
                Heading(Menu(63));
                ToggleRow("Fullscreen", Local("全屏", "Fullscreen"), () => GameSettings.Fullscreen, value =>
                {
                    GameSettings.Fullscreen = value;
                    if (DisplayServer.GetName() != "headless")
                        DisplayServer.WindowSetMode(value ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
                });
                ToggleRow("VSync", Local("垂直同步", "VSync"), () => GameSettings.VSync, v =>
                {
                    GameSettings.VSync = v;
                    GameSettings.ApplyVSync();
                });
                SliderRow("Parallax", Local("视差", "Parallax"), GameSettings.ParallaxPercent / 100f, 0, 1, v =>
                    GameSettings.ParallaxPercent = Mathf.RoundToInt(v * 100));
                break;
            case 3:
                Heading(Menu(64));
                SliderRow("Red", Local("红", "Red"), GameSettings.CursorColor.R, 0, 1, v => AdjustCursor(0, v));
                SliderRow("Green", Local("绿", "Green"), GameSettings.CursorColor.G, 0, 1, v => AdjustCursor(1, v));
                SliderRow("Blue", Local("蓝", "Blue"), GameSettings.CursorColor.B, 0, 1, v => AdjustCursor(2, v));
                ToggleRow("Crosshair", Local("准星", "Crosshair"), () => GameSettings.ShowCrosshair, v => GameSettings.ShowCrosshair = v);
                break;
            case 4:
                Heading(Menu(219));
                SliderRow("Sensitivity", Local("灵敏度", "Sensitivity"), GameSettings.Sensitivity, 0.2f, 3, v => GameSettings.Sensitivity = v);
                _row += 12;
                Heading(Local("W A S D   移动", "W A S D   Move"));
                Heading(Local("空格   跳跃", "Space   Jump"));
                Heading(Local("鼠标左键   使用物品", "Left Click   Use Item"));
                Heading(Local("点击 NPC   对话", "Click NPC   Talk"));
                Heading(Local("E   打开宝箱", "E   Open Chest"));
                Heading("Esc   " + Ui(4));
                Heading(Local("H   快速治疗", "H   Quick Heal"));
                Heading(Local("V   切换视角", "V   Switch View"));
                Heading(Local("M   地图", "M   Map"));
                break;
            case 5:
                Heading($"{Menu(131)}   {AchievementManager.UnlockedCount} / {AchievementManager.TotalCount}");
                var scroll = new ScrollContainer
                {
                    Position = new Vector2(14, 42), Size = new Vector2(276, 360),
                    HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                };
                _settingsPage.AddChild(scroll);
                var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                scroll.AddChild(list);
                foreach (var (id, entry) in AchievementRegistry.Data)
                {
                    Caption(list, id, entry.Name, 0, 0, 17, 2,
                        AchievementManager.IsUnlocked(id) ? Colors.Gold : Colors.White);
                    var description = Caption(list, id + "Description", entry.Description, 0, 0, 15, 1, new Color("b6c5ef"));
                    description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                }
                break;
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
        var label = Caption(_settingsPage, "Heading", title, 0, _row, 17);
        label.Size = new Vector2(304, 25);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        _row += 28;
    }

    private void SliderRow(string name, string title, float value, float min, float max, Action<float> onChange)
    {
        var label = Caption(_settingsPage, name + "Value", $"{title} {value:P0}", 12, _row, 16);
        var slider = new HSlider
        {
            Name = name, MinValue = min, MaxValue = max, Step = 0.01, Value = value,
            Position = new Vector2(150, _row), Size = new Vector2(134, 24), FocusMode = FocusModeEnum.None,
        };
        var grabber = LocalAssets.Image("ColorSlider");
        slider.AddThemeIconOverride("grabber", grabber);
        slider.AddThemeIconOverride("grabber_highlight", grabber);
        var track = new StyleBoxFlat
        {
            BgColor = new Color("16172c"), BorderColor = Colors.Black,
            BorderWidthTop = 2, BorderWidthBottom = 2, ContentMarginTop = 6, ContentMarginBottom = 6,
        };
        var fill = (StyleBoxFlat)track.Duplicate();
        fill.BgColor = new Color("c8cbe0");
        slider.AddThemeStyleboxOverride("slider", track);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        slider.ValueChanged += current =>
        {
            label.Text = $"{title} {current:P0}";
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
        button.Position = new Vector2(2, _row);
        button.Size = new Vector2(300, 26);
        button.PivotOffset = button.Size * 0.5f;
        _row += 29;
    }

    private void ToggleRow(string name, string title, Func<bool> read, Action<bool> write) =>
        ActionRow(name, () => title + "  " + (read() ? Local("开", "On") : Local("关", "Off")), () => write(!read()));
}
