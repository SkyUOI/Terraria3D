using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.ui.start_game;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// In-game submenus opened from the vanilla left column (Keybinds and Achievements).
/// Mirrors IngameFancyUI.OpenKeybinds / OpenAchievements while reusing the
/// project's keybinding persistence and AchievementsPanelView.
/// </summary>
internal static class IngameShell
{
    public static Control CreateAchievementsView(MainGameUi ui, Action onBack)
    {
        var root = new Control
        {
            Name = "InGameAchievementsSubmenu",
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.55f),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        var panel = new NinePatchRect
        {
            Name = "AchievementsPanel",
            Texture = LocalAssets.Image("Inventory_Back13"),
            SelfModulate = new Color(33f / 255f, 15f / 255f, 91f / 255f, 1f) * 0.685f,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            TextureFilter = Control.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        root.AddChild(panel);

        var view = new AchievementsPanelView
        {
            Name = "InGameAchievementsView",
            CompactMode = true,
            ShowTitleTab = false,
            ShowBackButton = false,
            Position = new Vector2(26, 46),
        };
        panel.AddChild(view);

        var title = new Label
        {
            Name = "AchievementsTitle",
            Text = TranslationServer.Translate("Main.UI.Achievements").ToString(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(title, 24, Colors.White, 3);
        title.Position = new Vector2(0, 12);
        title.Size = new Vector2(710, 32);
        panel.AddChild(title);

        var back = TerrariaUiKit.CreateBigPanelButton("AchievementsBackButton",
            TranslationServer.Translate("Main.UI.Back").ToString(), 20);
        back.Position = new Vector2(280, 486);
        back.Size = new Vector2(150, 38);
        back.FocusMode = Control.FocusModeEnum.None;
        back.Pressed += onBack;
        panel.AddChild(back);

        void Layout()
        {
            Vector2 vp = root.Size;
            float scale = Math.Min(vp.Y / 982f, vp.X / 780f);
            panel.Scale = Vector2.One * scale;
            panel.Size = new Vector2(710f, 560f);
            panel.Position = ((vp - panel.Size * scale) * 0.5f).Round();
            view.Size = new Vector2(658f, 400f);
        }
        root.Resized += Layout;
        Layout();
        return root;
    }

    public static Control CreateKeybindsView(MainGameUi ui, Action onBack) =>
        new IngameKeybindsView { Name = "InGameKeybindsView", OnBack = onBack, Ui = ui };
}

/// <summary>Vanilla-styled in-game keybind editor opened from Controls.</summary>
internal partial class IngameKeybindsView : Control
{
    private const string KeybindingsPath = "user://keybindings.cfg";
    private static readonly Dictionary<string, Key> DefaultKeybindings = new()
    {
        ["jump"] = Key.Space,
        ["move_forward"] = Key.W,
        ["move_back"] = Key.S,
        ["move_left"] = Key.A,
        ["move_right"] = Key.D,
        ["LockOn3D"] = Key.F,
    };

    public Action? OnBack { get; set; }
    public MainGameUi? Ui { get; set; }
    public bool RebindingActive => _rebindingAction != null;
    public string RebindingAction => _rebindingAction ?? string.Empty;

    private readonly Dictionary<string, Button> _keyButtons = new();
    private readonly Dictionary<string, Label> _keyActionLabels = new();
    private Control _panel = null!;
    private Label? _promptLabel;
    private Button? _resetButton;
    private string? _rebindingAction;
    private bool _built;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (_built) return;
        _built = true;
        LoadKeybindings();
        Build();
        Resized += Layout;
        Layout();
        SetProcessInput(true);
    }

    public override void _ExitTree()
    {
        _rebindingAction = null;
        base._ExitTree();
    }

    private void Build()
    {
        var dim = new ColorRect
        {
            Name = "Dim",
            Color = new Color(0f, 0f, 0f, 0.55f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var panel = new NinePatchRect
        {
            Name = "KeybindsPanel",
            Texture = LocalAssets.Image("Inventory_Back13"),
            SelfModulate = new Color(33f / 255f, 15f / 255f, 91f / 255f, 1f) * 0.685f,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(panel);
        _panel = panel;

        var title = new Label
        {
            Name = "KeybindsTitle",
            Text = TranslationServer.Translate("Legacy.LegacyMenu.66").ToString(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(title, 24, Colors.White, 3);
        title.Position = new Vector2(0, 12);
        title.Size = new Vector2(710, 32);
        panel.AddChild(title);

        var sensLabel = new Label
        {
            Name = "SensitivityLabel",
            Text = TranslationServer.Translate("Main.Terraria3D.Settings.Sensitivity").ToString() +
                $" {Math.Round(GameSettings.Sensitivity * 100f)}%",
            Position = new Vector2(40, 54),
            Size = new Vector2(260, 28),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(sensLabel, 18, Colors.White, 2);
        panel.AddChild(sensLabel);
        var slider = new HSlider
        {
            Name = "Sensitivity",
            MinValue = 0.2,
            MaxValue = 3.0,
            Step = 0.01,
            Value = GameSettings.Sensitivity,
            Position = new Vector2(310, 56),
            Size = new Vector2(330, 24),
            FocusMode = FocusModeEnum.None,
        };
        slider.ValueChanged += value =>
        {
            GameSettings.Sensitivity = (float)value;
            sensLabel.Text = TranslationServer.Translate("Main.Terraria3D.Settings.Sensitivity").ToString() +
                $" {Math.Round(GameSettings.Sensitivity * 100f)}%";
            SettingsBridge.ApplyAll(Ui);
        };
        panel.AddChild(slider);

        var scroll = new ScrollContainer
        {
            Name = "KeybindsScroll",
            Position = new Vector2(34, 92),
            Size = new Vector2(642, 392),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseFilter = MouseFilterEnum.Stop,
        };
        panel.AddChild(scroll);

        var list = new VBoxContainer
        {
            Name = "KeybindingsList",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);

        foreach (string action in RebindableActions())
        {
            var row = new HBoxContainer
            {
                Name = $"KeyRow_{action}",
                CustomMinimumSize = new Vector2(0, 36),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 8);
            list.AddChild(row);

            var label = new Label
            {
                Name = $"KeyLabel_{action}",
                Text = ActionDisplayName(action),
                VerticalAlignment = VerticalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            TerrariaUiKit.StyleLabel(label, 18, Colors.White, 2);
            row.AddChild(label);
            _keyActionLabels[action] = label;

            var button = TerrariaUiKit.CreateOptionButton($"KeyButton_{action}", KeyText(FirstKey(action)), null);
            button.CustomMinimumSize = new Vector2(170, 34);
            button.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            button.FocusMode = FocusModeEnum.None;
            row.AddChild(button);
            _keyButtons[action] = button;

            string actionId = action;
            button.Pressed += () =>
            {
                if (_rebindingAction == actionId) CancelRebinding();
                else BeginRebinding(actionId);
            };
        }

        _promptLabel = new Label
        {
            Name = "KeybindPrompt",
            Text = "",
            Position = new Vector2(40, 492),
            Size = new Vector2(300, 28),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_promptLabel, 16, new Color("ffd86b"), 2);
        panel.AddChild(_promptLabel);

        _resetButton = TerrariaUiKit.CreateBigPanelButton("ResetKeybindsButton",
            TranslationServer.Translate("Main.Terraria3D.Settings.KeyReset").ToString(), 18);
        _resetButton.Position = new Vector2(382, 488);
        _resetButton.Size = new Vector2(140, 36);
        _resetButton.FocusMode = FocusModeEnum.None;
        _resetButton.Pressed += () =>
        {
            ResetKeybindings();
        };
        panel.AddChild(_resetButton);

        var back = TerrariaUiKit.CreateBigPanelButton("KeybindsBackButton",
            TranslationServer.Translate("Main.UI.Back").ToString(), 20);
        back.Position = new Vector2(536, 488);
        back.Size = new Vector2(140, 36);
        back.FocusMode = FocusModeEnum.None;
        back.Pressed += () => OnBack?.Invoke();
        panel.AddChild(back);

        RefreshKeybindingRows();
    }

    private void Layout()
    {
        if (_panel == null) return;
        Vector2 vp = Size;
        float scale = Math.Min(vp.Y / 982f, vp.X / 780f);
        _panel.Scale = Vector2.One * scale;
        _panel.Size = new Vector2(710f, 540f);
        _panel.Position = ((vp - _panel.Size * scale) * 0.5f).Round();
    }

    public override void _Input(InputEvent @event)
    {
        if (_rebindingAction == null) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            Key captured = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (captured == Key.Escape)
                CancelRebinding();
            else if (captured != Key.None)
                ApplyRebinding(_rebindingAction, captured);
            GetViewport().SetInputAsHandled();
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton { Pressed: true })
            CancelRebinding();
    }

    private static string ActionDisplayKey(string action) => action switch
    {
        "jump" => "Main.Terraria3D.Settings.KeyJump",
        "move_forward" => "Main.Terraria3D.Settings.KeyMoveForward",
        "move_back" => "Main.Terraria3D.Settings.KeyMoveBack",
        "move_left" => "Main.Terraria3D.Settings.KeyMoveLeft",
        "move_right" => "Main.Terraria3D.Settings.KeyMoveRight",
        _ => string.Empty,
    };

    private static string ActionDisplayName(string action)
    {
        string key = ActionDisplayKey(action);
        if (key.Length == 0) return action.Capitalize();
        string translated = TranslationServer.Translate(key).ToString();
        return translated == key ? action.Capitalize() : translated;
    }

    private static InputEventKey? FirstKeyEvent(string action)
    {
        foreach (var ev in InputMap.ActionGetEvents(action))
            if (ev is InputEventKey key) return key;
        return null;
    }

    private static Key? FirstKey(string action)
    {
        var keyEvent = FirstKeyEvent(action);
        if (keyEvent == null) return null;
        Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
        return key == Key.None ? null : key;
    }

    public static string KeyText(Key? key)
    {
        if (key is null || key.Value == Key.None)
            return TranslationServer.Translate("Main.Terraria3D.Settings.KeyUnbound").ToString();
        return OS.GetKeycodeString(key.Value);
    }

    private static List<string> RebindableActions()
    {
        var result = new List<string>();
        foreach (var actionName in InputMap.GetActions())
        {
            string action = actionName.ToString();
            if (action.StartsWith("ui_", StringComparison.Ordinal) || action == "escape")
                continue;
            if (InputMap.ActionGetEvents(actionName).Count == 0) continue;
            result.Add(action);
        }
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    private static void SetActionKey(string action, Key key)
    {
        if (!InputMap.HasAction(action)) return;
        var preserved = new List<InputEvent>();
        foreach (var ev in InputMap.ActionGetEvents(action))
            if (ev is not InputEventKey)
                preserved.Add(ev);
        InputMap.ActionEraseEvents(action);
        foreach (var ev in preserved)
            InputMap.ActionAddEvent(action, ev);
        InputMap.ActionAddEvent(action, new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
        });
    }

    private static void RemoveActionKey(string action)
    {
        if (!InputMap.HasAction(action)) return;
        var preserved = new List<InputEvent>();
        foreach (var ev in InputMap.ActionGetEvents(action))
            if (ev is not InputEventKey)
                preserved.Add(ev);
        InputMap.ActionEraseEvents(action);
        foreach (var ev in preserved)
            InputMap.ActionAddEvent(action, ev);
    }

    private static void LoadKeybindings()
    {
        var config = new ConfigFile();
        if (config.Load(KeybindingsPath) != Error.Ok || !config.HasSection("keys")) return;
        foreach (string action in config.GetSectionKeys("keys"))
        {
            if (!InputMap.HasAction(action)) continue;
            int value = (int)config.GetValue("keys", action, 0);
            if (value > 0) SetActionKey(action, (Key)value);
        }
    }

    private static void SaveKeybindings()
    {
        var config = new ConfigFile();
        foreach (string action in RebindableActions())
            if (FirstKey(action) is { } key)
                config.SetValue("keys", action, (int)key);
        config.Save(KeybindingsPath);
    }

    public void ResetKeybindings()
    {
        foreach (var (action, key) in DefaultKeybindings)
            if (InputMap.HasAction(action))
                SetActionKey(action, key);
        string path = ProjectSettings.GlobalizePath(KeybindingsPath);
        if (System.IO.File.Exists(path))
            System.IO.File.Delete(path);
        CancelRebinding();
        RefreshKeybindingRows();
    }

    public void BeginRebinding(string action)
    {
        if (!_keyButtons.ContainsKey(action)) return;
        _rebindingAction = action;
        RefreshKeybindingRows();
    }

    public void CancelRebinding()
    {
        if (_rebindingAction == null) return;
        _rebindingAction = null;
        RefreshKeybindingRows();
    }

    public void ApplyRebinding(string action, Key newKey)
    {
        if (newKey == Key.None || !_keyButtons.ContainsKey(action)) return;
        Key? previous = FirstKey(action);
        foreach (string other in RebindableActions())
        {
            if (other == action) continue;
            if (FirstKey(other) != newKey) continue;
            if (previous is { } swapKey)
                SetActionKey(other, swapKey);
            else
                RemoveActionKey(other);
        }
        SetActionKey(action, newKey);
        _rebindingAction = null;
        SaveKeybindings();
        RefreshKeybindingRows();
    }

    public string KeyLabelFor(string action) => _keyButtons.TryGetValue(action, out var button)
        ? OptionLabel(button)?.Text ?? string.Empty : string.Empty;

    private static Label? OptionLabel(Button button) =>
        button.FindChild("OptionLabel", true, false) as Label;

    private void RefreshKeybindingRows()
    {
        foreach (var (action, label) in _keyActionLabels)
            if (GodotObject.IsInstanceValid(label))
                label.Text = ActionDisplayName(action);
        foreach (var (action, button) in _keyButtons)
        {
            if (!GodotObject.IsInstanceValid(button)) continue;
            var label = OptionLabel(button);
            bool prompting = _rebindingAction == action;
            string text = prompting
                ? TranslationServer.Translate("Main.Terraria3D.Settings.KeyPrompt").ToString()
                : KeyText(FirstKey(action));
            if (label != null)
            {
                label.Text = text;
                label.AddThemeColorOverride("font_color", prompting ? new Color("ffd86b") : Colors.White);
            }
        }
        if (_promptLabel != null)
            _promptLabel.Text = _rebindingAction == null
                ? string.Empty
                : $"{ActionDisplayName(_rebindingAction)}: " +
                  TranslationServer.Translate("Main.Terraria3D.Settings.KeyPrompt").ToString();
    }
}
