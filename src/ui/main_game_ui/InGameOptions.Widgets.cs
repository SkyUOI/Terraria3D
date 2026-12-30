using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Custom-drawn recreation of vanilla 1.4.6.2 <c>Terraria.IngameOptions.Draw</c>.
/// All pixel math is in the 710x520 outer panel coordinate space; the owning
/// <see cref="MainGameUi"/> scales and centers this control like the source panel.
/// </summary>
public partial class IngameOptionsView : Control
{
    private sealed class LeftRow
    {
        public int Index;
        public string Text = string.Empty;
        public Vector2 Center;
        public float Scale;
        public Rect2 Rect;
    }

    private sealed class RightRow
    {
        public int Index;
        public string Text = string.Empty;
        public bool Skip;
        public bool IsBar;
        public float AnchorX = 522.5f;
        public float ScaleFactor = 1f;
        public float BarRightX = 660f;
        public float BarPercent;
        public int BarColorKind;
        public int BarHslContext;
        public bool SuppressClickSound;
        public Action? Click;
        public Action<float>? SetBar;
        public Rect2 TextRect;
        public Rect2 BarRect;
        public Rect2 BarHitRect;
    }

    // Vanilla IngameOptions.Draw constants (outer panel = 670x480 + 20px DrawInvBG margin).
    public const float PanelWidth = 710f;
    public const float PanelHeight = 520f;
    private const float LeftAnchorX = 187.5f; // vector4.X - outer left
    private const float LeftAnchorY = 70f;
    private const float LeftRowStep = 47.5f;
    private const float RightAnchorX = 522.5f; // vector6.X - outer left
    private const float RightAnchorY = 70f;
    private const float RightShift = 70f;
    private const float BarRight = 660f;
    private const float BarScale = 0.75f;
    private const float BarWidth = 178f * BarScale;
    private const float BarHeight = 16f * BarScale;
    private static readonly Color Gold = new(1f, 215f / 255f, 0f);
    private static readonly Color FavoriteGold = new(1f, 231f / 255f, 69f / 255f);

    private static readonly int[] MainCategorySlots = [17, 14, 14, 15];

    public Action? KeybindsRequested { get; set; }
    public Action? AchievementsRequested { get; set; }
    public Action? CloseMenuRequested { get; set; }
    public Action? SaveExitRequested { get; set; }
    public Action<string>? SoundRequested { get; set; }
    public Action? SettingsChanged { get; set; }
    public Action? LayoutChanged { get; set; }

    private readonly float[] _leftScale = new float[10];
    private readonly float[] _rightScale = new float[20];
    private readonly bool[] _skipRightSlot = new bool[20];
    private readonly List<LeftRow> _leftRows = [];
    private readonly List<RightRow> _rightRows = [];
    private readonly List<RightRow> _rightRowsByIndex = [];

    private int _category;
    private int _leftHover = -1;
    private int _rightHover = -1;
    private int _oldLeftHover = -1;
    private int _oldRightHover = -1;
    private int _rightLock = -1;
    private bool _inBar;
    private bool _notBar;
    private bool _noSound;
    private int _activeBarRow = -1;
    private float _hoveredBarPercent;
    private bool _hoveredBarHit;
    private int _hoveredBarRow = -1;

    private bool _mouseLeft;
    private bool _mouseLeftPrev;
    private bool _pressQueued;
    private Vector2 _mouseLocal = new(-1000f, -1000f);
    private bool _mousePositionFromEvent;
    private bool _opened;

    private float _tempUiScale = 1f;
    private float _cursorH = 0.95f, _cursorS = 0.72f, _cursorL = 0.44f;
    private float _borderH = 0f, _borderS = 0f, _borderL = 0.25f, _borderAlpha = 64f / 255f;

    private Texture2D? _colorBar;
    private Texture2D? _colorBlip;
    private Texture2D? _colorSlider;
    private Texture2D? _barHighlight;
    private static Font? _mouseFont;
    private static Font? _deathFont;

    private static Font MouseFont => _mouseFont ??= ResourceLoader.Load<Font>("res://resources/fonts/Mouse_Text.fnt") ?? TerrariaUiKit.GetFont();
    private static Font DeathFont => _deathFont ??= ResourceLoader.Load<Font>("res://resources/fonts/Death_Text.fnt") ?? TerrariaUiKit.GetFont();

    public int ActiveCategory => _category;
    public int RightHover => _rightHover;
    public int LeftHover => _leftHover;
    public bool IsOpenState => _opened;
    public int RightRowCount => _rightRowsByIndex.Count;
    public float LeftScaleForTest(int row) => row >= 0 && row < _leftScale.Length ? _leftScale[row] : 0f;
    public float RightScaleForTest(int row) => row >= 0 && row < _rightScale.Length ? _rightScale[row] : 0f;
    public float TempUiScale => _tempUiScale;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        TextureFilter = TextureFilterEnum.Nearest;
        Position = Vector2.Zero;
        Size = new Vector2(PanelWidth, PanelHeight);
        _colorBar = LocalAssets.Image("ColorBar");
        _colorBlip = LocalAssets.Image("ColorBlip");
        _colorSlider = LocalAssets.Image("ColorSlider");
        _barHighlight = LocalAssets.Image("Slider_Highlight");
    }

    public void ResetForOpen()
    {
        _opened = true;
        _category = 0;
        Array.Fill(_leftScale, 0f);
        Array.Fill(_rightScale, 0f);
        Array.Fill(_skipRightSlot, false);
        _leftHover = _rightHover = _oldLeftHover = _oldRightHover = -1;
        _rightLock = _activeBarRow = _hoveredBarRow = -1;
        _inBar = _notBar = _noSound = false;
        _mouseLeft = _mouseLeftPrev = _pressQueued = false;
        _tempUiScale = GameSettings.UiScale;
        var cursorHsl = RgbToHsl(GameSettings.CursorColor);
        _cursorH = cursorHsl.X;
        _cursorS = cursorHsl.Y;
        _cursorL = cursorHsl.Z;
        var borderHsl = RgbToHsl(GameSettings.CursorBorderColor);
        _borderH = borderHsl.X;
        _borderS = borderHsl.Y;
        _borderL = borderHsl.Z;
        _borderAlpha = GameSettings.CursorBorderColor.A;
        RefreshLayout();
        QueueRedraw();
    }

    public void CloseView()
    {
        _opened = false;
        _mouseLeft = _pressQueued = false;
        _activeBarRow = _rightLock = -1;
        _applyUiScaleOnRelease();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!_opened) return;
        if (@event is InputEventMouseMotion motion)
        {
            _mouseLocal = motion.Position;
            _mousePositionFromEvent = true;
        }
        else if (@event is InputEventMouseButton button)
        {
            _mouseLocal = button.Position;
            _mousePositionFromEvent = true;
            if (button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    _mouseLeft = true;
                    _pressQueued = true;
                }
                else
                {
                    _mouseLeft = false;
                    _activeBarRow = -1;
                    _applyUiScaleOnRelease();
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!_opened || !IsVisibleInTree()) return;
        // Mouse motion/press/release arrive through _GuiInput in view-local
        // coordinates; Godot keeps mouse focus on this Control while dragging.
        TickFrame();
    }

    /// <summary>Advance one 60 Hz-equivalent vanilla update/draw tick.</summary>
    public void TickFrame()
    {
        if (!_opened) return;
        RefreshLayout();
        int previousCategory = _category;
        _inBar = false;
        _notBar = false;
        _noSound = false;
        _hoveredBarRow = -1;
        _hoveredBarHit = false;
        _hoveredBarPercent = 0f;

        // Hover resolution (topmost left entry consumes hover like _canConsumeHover).
        int newLeft = -1;
        int newRight = -1;
        RightRow? hoveredBar = null;
        for (int i = 0; i < _leftRows.Count; i++)
        {
            if (_leftRows[i].Rect.HasPoint(_mouseLocal))
            {
                newLeft = i;
                break;
            }
        }
        if (newLeft < 0)
        {
            for (int i = 0; i < _rightRows.Count; i++)
            {
                RightRow row = _rightRows[i];
                if (row.Skip) continue;
                if (row.TextRect.HasPoint(_mouseLocal))
                {
                    newRight = row.Index;
                    if (row.IsBar) _notBar = true;
                    break;
                }
            }
            if (newRight < 0)
            {
                for (int i = 0; i < _rightRows.Count; i++)
                {
                    RightRow row = _rightRows[i];
                    if (!row.IsBar) continue;
                    if (row.BarHitRect.HasPoint(_mouseLocal))
                    {
                        newRight = row.Index;
                        hoveredBar = row;
                        _inBar = true;
                        _hoveredBarHit = true;
                        _hoveredBarRow = row.Index;
                        _hoveredBarPercent = BarPercentAt(row, _mouseLocal.X);
                        break;
                    }
                }
            }
        }
        _leftHover = newLeft;
        _rightHover = newRight;

        // Vanilla hover tick sounds.
        if (_oldLeftHover != _leftHover && _leftHover != -1)
            PlaySound("Menu_Tick");
        if (_oldRightHover != _rightHover && _rightHover != -1)
            PlaySound("Menu_Tick");

        bool click = _pressQueued;
        _pressQueued = false;
        if (click && _leftHover >= 0)
        {
            TriggerLeft(_leftHover);
        }
        else if (click && _rightHover >= 0)
        {
            RightRow? row = FindRightRow(_rightHover);
            if (row != null && !row.Skip)
            {
                if (row.IsBar)
                {
                    if (_hoveredBarHit && _hoveredBarRow == row.Index)
                    {
                        if (!row.SuppressClickSound) PlaySound("Menu_Tick");
                        _activeBarRow = row.Index;
                        ApplyBarValue(row, _hoveredBarPercent);
                    }
                }
                else
                {
                    if (!_noSound && !row.SuppressClickSound) PlaySound("Menu_Tick");
                    row.Click?.Invoke();
                    SettingsChanged?.Invoke();
                    RefreshLayout();
                }
            }
        }
        if (_activeBarRow >= 0)
        {
            RightRow? active = FindRightRow(_activeBarRow);
            if (active == null || !active.IsBar || !_mouseLeft)
            {
                _activeBarRow = -1;
            }
            else
            {
                float pct = BarPercentAt(active, _mouseLocal.X);
                ApplyBarValue(active, pct);
            }
        }

        // rightLock mirrors IngameOptions.Draw (keeps slider/row active while pressed).
        if (!_mouseLeft)
            _rightLock = -1;
        else if (_rightHover >= 0 && _rightLock == -1)
            _rightLock = _rightHover;

        // Scale animations.
        for (int j = 0; j < 8; j++)
        {
            bool selected = j < 4 && _category == j;
            if (_leftHover == j || selected) _leftScale[j] = Math.Min(0.8f, _leftScale[j] + 0.01f);
            else _leftScale[j] = Math.Max(0.7f, _leftScale[j] - 0.01f);
            if (_leftScale[j] < 0.7f) _leftScale[j] = 0.7f;
        }
        if (previousCategory != _category)
        {
            Array.Fill(_rightScale, 0f);
            _rightHover = -1;
            _rightLock = -1;
            _activeBarRow = -1;
        }
        for (int l = 0; l < _rightScale.Length; l++)
        {
            if (_rightLock == l || (_rightHover == l && _rightLock == -1))
                _rightScale[l] = Math.Min(1.001f, _rightScale[l] + 0.001f);
            else
                _rightScale[l] = Math.Max(1f, _rightScale[l] - 0.001f);
            if (_rightScale[l] < 1f) _rightScale[l] = 1f;
        }

        _oldLeftHover = _leftHover;
        _oldRightHover = _rightHover;
        RefreshLayout();
        QueueRedraw();
    }

    private RightRow? FindRightRow(int index)
    {
        foreach (var row in _rightRows)
            if (row.Index == index) return row;
        return null;
    }

    public void TriggerLeft(int row)
    {
        if (row < 0 || row >= 8) return;
        if (row < 4)
        {
            bool changed = _category != row;
            _category = row;
            if (changed)
            {
                Array.Fill(_rightScale, 0f);
                _rightHover = -1;
                _rightLock = -1;
                _activeBarRow = -1;
            }
            _leftHover = row;
            PlaySound("Menu_Open"); // SoundEngine.PlaySound(10)
        }
        else if (row == 4)
        {
            CloseForSubmenu();
            KeybindsRequested?.Invoke();
        }
        else if (row == 5)
        {
            CloseForSubmenu();
            AchievementsRequested?.Invoke();
        }
        else if (row == 6)
        {
            CloseMenuRequested?.Invoke();
        }
        else if (row == 7)
        {
            CloseForSubmenu();
            SaveExitRequested?.Invoke();
        }
        _oldLeftHover = _leftHover;
        RefreshLayout();
        QueueRedraw();
    }

    private void CloseForSubmenu()
    {
        _applyUiScaleOnRelease();
        PlaySound("Menu_Close"); // SoundEngine.PlaySound(11) from IngameOptions.Close()
    }

    private void ApplyBarValue(RightRow row, float value)
    {
        value = Mathf.Clamp(value, 0f, 1f);
        row.SetBar?.Invoke(value);
        SettingsChanged?.Invoke();
        RefreshLayout();
    }

    private void _applyUiScaleOnRelease()
    {
        if (Mathf.IsEqualApprox(_tempUiScale, GameSettings.UiScale)) return;
        GameSettings.UiScale = Mathf.Round(_tempUiScale * 100f) / 100f;
        SettingsChanged?.Invoke();
    }

    private void PlaySound(string id) => SoundRequested?.Invoke(id);

    public void RefreshLayout()
    {
        BuildLeftRows();
        BuildRightRows();
        ComputeRightRects();
        LayoutChanged?.Invoke();
    }

    private void ComputeRightRects()
    {
        float step = RightRowStep();
        foreach (RightRow row in _rightRows)
        {
            float rightScale = _rightScale[row.Index] <= 0f ? 1f : _rightScale[row.Index];
            float scale = rightScale * row.ScaleFactor;
            Vector2 baseSize = Measure(MouseFont, row.Text, 18);
            Vector2 size = baseSize * scale;
            Vector2 center = new(row.AnchorX, RightAnchorY + step * (1 + row.Index));
            row.TextRect = new Rect2(center - size * 0.5f, size);
            if (row.IsBar)
            {
                float barLeft = row.BarRightX - 133f;
                float barTop = Mathf.Floor(center.Y - 3f) - 6f;
                row.BarRect = new Rect2(barLeft, barTop, 133f, 12f);
                row.BarHitRect = new Rect2(barLeft + 3f, barTop, 127f, 12f);
            }
        }
    }

    private void ApplyCursorColors()
    {
        _cursorL = Mathf.Clamp(_cursorL, 0.15f, 1f);
        GameSettings.CursorColor = HslToRgb(_cursorH, _cursorS, _cursorL);
        var border = HslToRgb(_borderH, _borderS, Mathf.Clamp(_borderL, 0f, 1f));
        border.A = Mathf.Clamp(_borderAlpha, 0f, 1f);
        GameSettings.CursorBorderColor = border;
        GameSettings.ApplyCursor();
    }

    private void BuildLeftRows()
    {
        _leftRows.Clear();
        string[] keys =
        [
            MenuText(114), MenuText(210), MenuText(63), MenuText(218),
            MenuText(66), MenuText(131), MenuText(118), UiText(35),
        ];
        for (int i = 0; i < keys.Length; i++)
        {
            float scale = Math.Max(0.7f, _leftScale[i]);
            Vector2 baseSize = Measure(DeathFont, keys[i], 45);
            Vector2 size = baseSize * scale;
            Vector2 center = new(LeftAnchorX, LeftAnchorY + LeftRowStep * (1 + i));
            _leftRows.Add(new LeftRow
            {
                Index = i,
                Text = keys[i],
                Center = center,
                Scale = scale,
                Rect = new Rect2(center - size * 0.5f, size),
            });
        }
    }

    private void BuildRightRows()
    {
        _rightRows.Clear();
        _rightRowsByIndex.Clear();
        Array.Clear(_skipRightSlot, 0, _skipRightSlot.Length);
        int buttonIndex = 0;
        switch (_category)
        {
            case 0:
                AddSkip(buttonIndex++, MenuText(65));
                AddBar(buttonIndex++, $"{MenuText(99)} {Math.Round(GameSettings.MusicVolume * 100f)}%", 452.5f, 1f, 660f,
                    GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; }, 0, suppressClick: true);
                AddBar(buttonIndex++, $"{MenuText(98)} {Math.Round(GameSettings.SoundVolume * 100f)}%", 452.5f, 1f, 660f,
                    GameSettings.SoundVolume, v => { GameSettings.SoundVolume = v; }, 0, suppressClick: true);
                AddBar(buttonIndex++, $"{MenuText(119)} {Math.Round(GameSettings.AmbientVolume * 100f)}%", 452.5f, 1f, 660f,
                    GameSettings.AmbientVolume, v => { GameSettings.AmbientVolume = v; }, 0, suppressClick: true);
                AddSkip(buttonIndex++, "");
                AddSkip(buttonIndex++, Text("Main.GameUI.ZoomCategory"));
                AddBar(buttonIndex++, string.Format(Text("Main.GameUI.GameZoom"),
                        Math.Round(GameSettings.CameraZoom * 100f), Math.Round(GameSettings.CameraZoom * 100f)),
                    452.5f, 0.85f, 660f, GameSettings.CameraZoom - 1f,
                    v => { GameSettings.CameraZoom = Mathf.Clamp(1f + v, 1f, 2f); }, 0);
                AddBar(buttonIndex++, string.Format(Text("Main.GameUI.UIScale"),
                        Math.Round(_tempUiScale * 100f), Math.Round(GameSettings.UiScale * 100f)),
                    452.5f, 0.75f, 660f, (_tempUiScale - 0.5f) / 1.5f,
                    v =>
                    {
                        _tempUiScale = 0.5f + v * 1.5f;
                        _tempUiScale = Mathf.Floor(_tempUiScale * 100f) / 100f;
                        GameSettings.UiScale = _tempUiScale;
                    }, 0);
                AddSkip(buttonIndex++, "");
                AddSkip(buttonIndex++, Text("Main.GameUI.Gameplay"));
                AddAction(buttonIndex++, GameSettings.AutoSave ? MenuText(67) : MenuText(68), () => GameSettings.AutoSave = !GameSettings.AutoSave);
                AddAction(buttonIndex++, GameSettings.AutoPause ? MenuText(69) : MenuText(70), () => GameSettings.AutoPause = !GameSettings.AutoPause);
                AddAction(buttonIndex++, GameSettings.PlayWhenUnfocused ? Text("Main.UI.PlayWhenUnfocusedOn") : Text("Main.UI.PlayWhenUnfocusedOff"),
                    () => GameSettings.PlayWhenUnfocused = !GameSettings.PlayWhenUnfocused);
                AddAction(buttonIndex++, GameSettings.ReversedUpDownArmorSetBonuses ? MenuText(220) : MenuText(221),
                    () => GameSettings.ReversedUpDownArmorSetBonuses = !GameSettings.ReversedUpDownArmorSetBonuses);
                AddAction(buttonIndex++, SmartDoorText(), CycleSmartDoors);
                AddAction(buttonIndex++, GameSettings.HoverControlClick ? Text("Main.UI.HoverControlSettingIsClick") : Text("Main.UI.HoverControlSettingIsHold"),
                    () => GameSettings.HoverControlClick = !GameSettings.HoverControlClick);
                AddAction(buttonIndex++, GameSettings.AutoReuseAllItems ? Text("Main.UI.AutoReuseAllOn") : Text("Main.UI.AutoReuseAllOff"),
                    () => GameSettings.AutoReuseAllItems = !GameSettings.AutoReuseAllItems);
                AddSkip(buttonIndex++, "");
                break;
            case 1:
                AddAction(buttonIndex++, GameSettings.ShowItemText ? MenuText(71) : MenuText(72), () => GameSettings.ShowItemText = !GameSettings.ShowItemText);
                AddAction(buttonIndex++, $"{MenuText(123)} {MenuText(124 + GameSettings.InvasionProgressMode)}",
                    () => GameSettings.InvasionProgressMode = (GameSettings.InvasionProgressMode + 1) % 3);
                AddAction(buttonIndex++, GameSettings.PlacementPreview ? MenuText(128) : MenuText(129), () => GameSettings.PlacementPreview = !GameSettings.PlacementPreview);
                AddAction(buttonIndex++, UiText(GameSettings.HighlightNewItems ? 117 : 116), () => GameSettings.HighlightNewItems = !GameSettings.HighlightNewItems);
                AddAction(buttonIndex++, GameSettings.MouseShowBuildingGrid ? MenuText(229) : MenuText(230), () => GameSettings.MouseShowBuildingGrid = !GameSettings.MouseShowBuildingGrid);
                AddAction(buttonIndex++, GameSettings.GamepadDisableInstructionsDisplay ? MenuText(241) : MenuText(242),
                    () => GameSettings.GamepadDisableInstructionsDisplay = !GameSettings.GamepadDisableInstructionsDisplay);
                AddAction(buttonIndex++, string.Format(Text("Main.UI.SelectMapBorder"), Text("Main.UI.MinimapFrame_" + GameSettings.MinimapFrame)),
                    CycleMinimapFrame);
                AddBar(buttonIndex++, string.Format(Text("Main.GameUI.MapScale"), Math.Round(GameSettings.MapScale * 100f)),
                    452.5f, 0.85f, 660f, (GameSettings.MapScale - 0.5f) / 0.5f,
                    v => { GameSettings.MapScale = Mathf.Clamp(0.5f + v * 0.5f, 0.5f, 1f); });
                AddAction(buttonIndex++, string.Format(Text("Main.UI.SelectHealthStyle"), Text("Main.UI.HealthManaStyle_" + GameSettings.ResourceSet)),
                    CycleResourceSet);
                AddAction(buttonIndex++, PortraitText(), () => GameSettings.DialoguePortraitPreference = (GameSettings.DialoguePortraitPreference + 1) % 4);
                AddAction(buttonIndex++, GameSettings.BossNumbers ? Text("Main.UI.ShowBossLifeTextOn") : Text("Main.UI.ShowBossLifeTextOff"),
                    () => GameSettings.BossNumbers = !GameSettings.BossNumbers);
                AddAction(buttonIndex++, GameSettings.HoverTextBoxes ? Text("Main.GameUI.HoverTextBoxesOn") : Text("Main.GameUI.HoverTextBoxesOff"),
                    () => GameSettings.HoverTextBoxes = !GameSettings.HoverTextBoxes);
                AddAction(buttonIndex++, QuickTrashText(), CycleQuickTrash);
                AddAction(buttonIndex++, GameSettings.FlashyEffectsInterface ? Text("Main.UI.FlashyEffectsInterfaceOn") : Text("Main.UI.FlashyEffectsInterfaceOff"),
                    () => GameSettings.FlashyEffectsInterface = !GameSettings.FlashyEffectsInterface);
                break;
            case 2:
                AddAction(buttonIndex++, GameSettings.Fullscreen ? MenuText(49) : MenuText(50), ToggleFullscreen);
                AddAction(buttonIndex++, $"{MenuText(51)}: {GameSettings.Resolution.X}x{GameSettings.Resolution.Y}", CycleResolution);
                AddBar(buttonIndex++, $"{MenuText(52)}: {GameSettings.ParallaxPercent}%", 452.5f, 1f, 660f,
                    GameSettings.ParallaxPercent / 100f,
                    v => { GameSettings.ParallaxPercent = Mathf.Clamp(Mathf.RoundToInt(v * 100f), 0, 100); }, 0, suppressClick: true);
                AddAction(buttonIndex++, MenuText(247 + GameSettings.FrameSkipMode), () => GameSettings.FrameSkipMode = (GameSettings.FrameSkipMode + 1) % 3);
                AddAction(buttonIndex++, Text("Main.UI.LightMode_" + LightModeName(GameSettings.LightingMode)),
                    () => GameSettings.LightingMode = (GameSettings.LightingMode + 1) % 4);
                AddAction(buttonIndex++, MenuText(59 + GameSettings.GraphicsQuality), () => GameSettings.GraphicsQuality = (GameSettings.GraphicsQuality + 1) % 4);
                AddAction(buttonIndex++, GameSettings.BackgroundEnabled ? MenuText(100) : MenuText(101), () => GameSettings.BackgroundEnabled = !GameSettings.BackgroundEnabled);
                AddAction(buttonIndex++, GameSettings.GoreVisualsAllowed ? MenuText(132) : MenuText(133), () => GameSettings.GoreVisualsAllowed = !GameSettings.GoreVisualsAllowed);
                AddAction(buttonIndex++, string.Format(Text("Main.GameUI.ForegroundSunlightEffects"), EnabledDisabled(GameSettings.ForegroundSunlightEffects)),
                    () => GameSettings.ForegroundSunlightEffects = !GameSettings.ForegroundSunlightEffects);
                AddAction(buttonIndex++, string.Format(Text("Main.GameUI.HeatDistortion"), EnabledDisabled(GameSettings.HeatDistortion)),
                    () => GameSettings.HeatDistortion = !GameSettings.HeatDistortion);
                AddAction(buttonIndex++, string.Format(Text("Main.GameUI.StormEffects"), EnabledDisabled(GameSettings.StormEffects)),
                    () => GameSettings.StormEffects = !GameSettings.StormEffects);
                AddAction(buttonIndex++, string.Format(Text("Main.GameUI.WaveQuality"), WaveQualityText(GameSettings.WaveQuality)),
                    () => GameSettings.WaveQuality = (GameSettings.WaveQuality + 1) % 4);
                AddAction(buttonIndex++, Text(GameSettings.TilesSwayInWind ? "Main.UI.TilesSwayInWindOn" : "Main.UI.TilesSwayInWindOff"),
                    () => GameSettings.TilesSwayInWind = !GameSettings.TilesSwayInWind);
                AddAction(buttonIndex++, string.Format(Text("Main.GameUI.ScreenShake"), EnabledDisabled(GameSettings.ScreenShake)),
                    () => GameSettings.ScreenShake = !GameSettings.ScreenShake);
                AddAction(buttonIndex++, GameSettings.FlashyEffectsWorld ? Text("Main.UI.FlashyEffectsWorldOn") : Text("Main.UI.FlashyEffectsWorldOff"),
                    () => GameSettings.FlashyEffectsWorld = !GameSettings.FlashyEffectsWorld);
                break;
            case 3:
                AddSkip(buttonIndex++, MenuText(64));
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _cursorH, v => { _cursorH = v; ApplyCursorColors(); }, 1, hslContext: 0);
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _cursorS, v => { _cursorS = v; ApplyCursorColors(); }, 2, hslContext: 0);
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, Mathf.Clamp((_cursorL - 0.15f) / 0.85f, 0f, 1f),
                    v => { _cursorL = v * 0.85f + 0.15f; ApplyCursorColors(); }, 3, hslContext: 0);
                AddSkip(buttonIndex++, "");
                AddSkip(buttonIndex++, MenuText(217));
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _borderH, v => { _borderH = v; ApplyCursorColors(); }, 1, hslContext: 1);
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _borderS, v => { _borderS = v; ApplyCursorColors(); }, 2, hslContext: 1);
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _borderL, v => { _borderL = v; ApplyCursorColors(); }, 3, hslContext: 1);
                AddBar(buttonIndex++, "", 452.5f, 1f, 600f, _borderAlpha, v => { _borderAlpha = v; ApplyCursorColors(); }, 4, hslContext: 1);
                AddSkip(buttonIndex++, "");
                AddAction(buttonIndex++, LockOnText(), CycleLockOn, 0.9f);
                AddAction(buttonIndex++, GameSettings.SmartBlocksEnabled ? MenuText(215) : MenuText(216),
                    () => GameSettings.SmartBlocksEnabled = !GameSettings.SmartBlocksEnabled, 0.9f);
                AddAction(buttonIndex++, GameSettings.SmartCursorModeIsToggle ? MenuText(121) : MenuText(122),
                    () => GameSettings.SmartCursorModeIsToggle = !GameSettings.SmartCursorModeIsToggle);
                AddAction(buttonIndex++, GameSettings.SmartAxeAfterPickaxe ? MenuText(214) : MenuText(213),
                    () => GameSettings.SmartAxeAfterPickaxe = !GameSettings.SmartAxeAfterPickaxe, 0.9f);
                break;
        }
    }

    private void AddSkip(int index, string text)
    {
        _skipRightSlot[index] = true;
        var row = new RightRow
        {
            Index = index,
            Text = text,
            Skip = true,
            AnchorX = RightAnchorX,
            ScaleFactor = 1f,
        };
        _rightRows.Add(row);
        _rightRowsByIndex.Add(row);
    }

    private void AddAction(int index, string text, Action onClick, float scaleFactor = 1f)
    {
        var row = new RightRow
        {
            Index = index,
            Text = text,
            Skip = false,
            AnchorX = RightAnchorX,
            ScaleFactor = scaleFactor,
            Click = onClick,
        };
        _rightRows.Add(row);
        _rightRowsByIndex.Add(row);
    }

    private void AddBar(int index, string text, float anchorX, float scaleFactor, float barRight, float percent,
        Action<float> setBar, int colorKind = 0, bool suppressClick = false, int hslContext = 0)
    {
        var row = new RightRow
        {
            Index = index,
            Text = text,
            Skip = false,
            IsBar = true,
            AnchorX = anchorX,
            ScaleFactor = scaleFactor,
            BarRightX = barRight,
            BarPercent = Mathf.Clamp(percent, 0f, 1f),
            SetBar = setBar,
            BarColorKind = colorKind,
            BarHslContext = hslContext,
            SuppressClickSound = suppressClick,
        };
        _rightRows.Add(row);
        _rightRowsByIndex.Add(row);
    }

    public void SelectCategoryForTest(int category)
    {
        TriggerLeft(category);
        _leftScale[category] = 0.8f;
    }

    public void ClickRightRowForTest(int index)
    {
        RightRow? row = FindRightRow(index);
        if (row == null || row.Skip) return;
        _rightHover = index;
        _oldRightHover = index;
        if (row.IsBar)
        {
            ApplyBarValue(row, row.BarPercent);
        }
        else
        {
            row.Click?.Invoke();
            SettingsChanged?.Invoke();
        }
        RefreshLayout();
        QueueRedraw();
    }

    public void SetBarValueForTest(int index, float value)
    {
        RightRow? row = FindRightRow(index);
        if (row is not { IsBar: true }) return;
        ApplyBarValue(row, value);
    }

    /// <summary>Deterministic headless pointer helper: move hover, optionally press/release.</summary>
    public void PointerForTest(Vector2 local, bool leftDown = false, bool pressEdge = false)
    {
        _mouseLocal = local;
        _mouseLeft = leftDown;
        if (pressEdge) _pressQueued = true;
    }

    public void MoveMouseForTest(Vector2 local, int ticks = 1)
    {
        _mouseLocal = local;
        _mouseLeft = false;
        for (int i = 0; i < ticks; i++) TickFrame();
    }

    public void ClickAtForTest(Vector2 local)
    {
        _mouseLocal = local;
        _mouseLeft = true;
        _pressQueued = true;
        TickFrame();
        _mouseLeft = false;
        TickFrame();
    }

    public void DragBarForTest(int rowIndex, float percent)
    {
        RightRow? row = FindRightRow(rowIndex);
        if (row is not { IsBar: true }) return;
        Vector2 point = new(row.BarHitRect.Position.X + row.BarHitRect.Size.X * Mathf.Clamp(percent, 0f, 1f),
            row.BarHitRect.Position.Y + row.BarHitRect.Size.Y * 0.5f);
        ClickAtForTest(point);
    }

    public string RowTextForTest(int index) => FindRightRow(index)?.Text ?? string.Empty;
    public bool RowIsSkipForTest(int index) => FindRightRow(index)?.Skip ?? true;
    public bool RowIsBarForTest(int index) => FindRightRow(index)?.IsBar ?? false;
    public float RowBarPercentForTest(int index) => FindRightRow(index)?.BarPercent ?? 0f;
    public bool RowHighlightForTest(int index) => FindRightRow(index) != null && RowIsBarForTest(index) &&
        (FindRightRow(index)!.BarHitRect.HasPoint(_mouseLocal));
    public Rect2 RowTextRectForTest(int index) => FindRightRow(index)?.TextRect ?? new Rect2();
    public Rect2 RowBarRectForTest(int index) => FindRightRow(index)?.BarRect ?? new Rect2();
    public Rect2 LeftRowRectForTest(int index) => index >= 0 && index < _leftRows.Count ? _leftRows[index].Rect : new Rect2();
    public string LeftRowTextForTest(int index) => index >= 0 && index < _leftRows.Count ? _leftRows[index].Text : string.Empty;
    public int CategorySlotCountForTest => MainCategorySlots[Math.Clamp(_category, 0, 3)];

    public float RowCenterYForTest(int index) => RightAnchorY + RightRowStep() * (1 + index);
    private float RightRowStep() => 420f / (MainCategorySlots[Math.Clamp(_category, 0, 3)] + 1) - (_category == 2 ? 2f : 0f);

    public override void _Draw()
    {
        if (!_opened) return;
        DrawTitle();
        DrawLeftColumn();
        DrawRightColumn();
    }

    private void DrawTitle()
    {
        string title = Text("Main.GameUI.SettingsMenu");
        DrawOutlined(MouseFont, title, new Vector2(355f, 20f), 1f, 18, Colors.White, OutlineStyle.FourWay, topAnchored: true);
    }

    private void DrawLeftColumn()
    {
        for (int i = 0; i < _leftRows.Count; i++)
        {
            LeftRow row = _leftRows[i];
            float scale = Math.Max(0.7f, _leftScale[i]);
            Color color = i < 4 && _category == i
                ? Gold
                : Colors.Gray.Lerp(Colors.White, Mathf.Clamp((scale - 0.7f) / 0.1f, 0f, 1f));
            DrawOutlined(DeathFont, row.Text, row.Center, scale, 45, color, OutlineStyle.NineGrid);
        }
    }

    private void DrawRightColumn()
    {
        foreach (RightRow row in _rightRows)
        {
            float rightScale = _rightScale[row.Index];
            if (rightScale <= 0f) rightScale = 1f;
            float scale = rightScale * row.ScaleFactor;
            float colorScale = row.Skip ? 1f : Mathf.Clamp((rightScale - 1f) / 0.001f, 0f, 1f);
            Color color = Colors.Gray.Lerp(Colors.White, colorScale);
            if (!string.IsNullOrEmpty(row.Text))
                DrawOutlined(MouseFont, row.Text, new Vector2(row.AnchorX, RightAnchorY + RightRowStep() * (1 + row.Index)),
                    scale, 18, color, OutlineStyle.FourWay);
            if (row.IsBar)
            {
                bool highlight = row.BarHitRect.HasPoint(_mouseLocal);
                DrawValueBar(row, highlight);
            }
        }
    }

    private void DrawValueBar(RightRow row, bool highlight)
    {
        if (_colorBar == null || _colorBlip == null || _colorSlider == null) return;
        Rect2 rect = row.BarRect;
        int x = Mathf.FloorToInt(rect.Position.X);
        int y = Mathf.FloorToInt(rect.Position.Y);
        int w = Mathf.FloorToInt(rect.Size.X);
        int h = Mathf.FloorToInt(rect.Size.Y);
        var dest = new Rect2(x, y, w, h);
        DrawTextureRect(_colorBar, dest, false, Colors.White);

        float num2 = x + 5f * BarScale;
        float num3 = y + 4f * BarScale;
        for (int k = 0; k < 167; k++)
        {
            float percent = k / 167f;
            Color blipColor = BarBlipColor(row, percent);
            DrawTextureRect(_colorBlip, new Rect2(num2 + k * BarScale, num3, 2f * BarScale, 8f * BarScale), false, blipColor);
        }
        if (highlight && _barHighlight != null)
            DrawTextureRect(_barHighlight, dest, false, FavoriteGold);
        float knobCenterX = num2 + 167f * BarScale * row.BarPercent;
        float knobCenterY = num3 + 4f * BarScale;
        var knob = new Rect2(knobCenterX - 0.5f * 11f * BarScale, knobCenterY - 0.5f * 25f * BarScale,
            11f * BarScale, 25f * BarScale);
        DrawTextureRect(_colorSlider, knob, false, Colors.White);
    }

    private Color BarBlipColor(RightRow row, float percent)
    {
        bool border = row.BarHslContext == 1;
        float h = border ? _borderH : _cursorH;
        float s = border ? _borderS : _cursorS;
        float l = border ? _borderL : _cursorL;
        return row.BarColorKind switch
        {
            1 => HslToRgb(percent, 1f, 0.5f),
            2 => HslToRgb(h, percent, l),
            3 => HslToRgb(h, s, 0.15f + 0.85f * percent),
            4 => Colors.White.Lerp(HslToRgb(h, s, l), percent),
            _ => Colors.Black.Lerp(Colors.White, percent),
        };
    }

    private void DrawOutlined(Font font, string text, Vector2 center, float scale, int baseSize, Color color,
        OutlineStyle style, bool topAnchored = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        Vector2 textBase = font.GetStringSize(text, HorizontalAlignment.Left, -1, baseSize);
        Vector2 size = textBase * scale;
        Vector2 topLeft = topAnchored ? new Vector2(center.X - size.X * 0.5f, center.Y) : center - size * 0.5f;
        float ascent = font.GetAscent(baseSize);
        Color shadow = new(0f, 0f, 0f, color.A);
        if (style == OutlineStyle.FourWay)
        {
            Vector2[] offsets = [new(-1.5f, 0), new(1.5f, 0), new(0, -1.5f), new(0, 1.5f)];
            foreach (Vector2 off in offsets)
            {
                DrawSetTransform(topLeft + off, 0f, new Vector2(scale, scale));
                DrawString(font, new Vector2(0f, ascent), text, HorizontalAlignment.Left, -1, baseSize, shadow);
            }
        }
        else if (style == OutlineStyle.NineGrid)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    DrawSetTransform(topLeft + new Vector2(dx, dy), 0f, new Vector2(scale, scale));
                    DrawString(font, new Vector2(0f, ascent), text, HorizontalAlignment.Left, -1, baseSize, shadow);
                }
        }
        DrawSetTransform(topLeft, 0f, new Vector2(scale, scale));
        DrawString(font, new Vector2(0f, ascent), text, HorizontalAlignment.Left, -1, baseSize, color);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private enum OutlineStyle { FourWay, NineGrid }

    private static Vector2 Measure(Font font, string text, int baseSize) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1, baseSize);

    private float BarPercentAt(RightRow row, float mouseX)
    {
        Rect2 hit = row.BarHitRect;
        if (hit.Size.X <= 0f) return 0f;
        if (mouseX <= hit.Position.X) return 0f;
        if (mouseX >= hit.Position.X + hit.Size.X) return 1f;
        return (mouseX - hit.Position.X) / hit.Size.X;
    }

    private static string EnabledDisabled(bool value) => value ? TextStatic("Main.GameUI.Enabled") : TextStatic("Main.GameUI.Disabled");

    private static string TextStatic(string key) => ResolveTranslation(TranslationServer.Translate(key).ToString());
    private static string Text(string key) => ResolveTranslation(TranslationServer.Translate(key).ToString());
    internal static string ResolveTranslation(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("{$", StringComparison.Ordinal)) return text;
        // Vanilla JSON string references like {$LegacyMenu.56} map to Legacy.LegacyMenu.56.
        for (int guard = 0; guard < 4 && text.Contains("{$", StringComparison.Ordinal); guard++)
        {
            int start = text.IndexOf("{$", StringComparison.Ordinal);
            int end = text.IndexOf('}', start + 2);
            if (end < 0) break;
            string target = text.Substring(start + 2, end - start - 2);
            string key = target.StartsWith("LegacyMenu.", StringComparison.Ordinal)
                ? "Legacy." + target
                : target.StartsWith("GameUI.", StringComparison.Ordinal) ? "Main." + target
                : target.StartsWith("UI.", StringComparison.Ordinal) ? "Main." + target
                : target;
            string resolved = TranslationServer.Translate(key).ToString();
            if (string.IsNullOrEmpty(resolved) || resolved == key) resolved = target;
            text = text[..start] + resolved + text[(end + 1)..];
        }
        return text;
    }
    private string MenuText(int key) => ResolveTranslation(TranslationServer.Translate($"Legacy.LegacyMenu.{key}").ToString());
    private string UiText(int key) => TranslationServer.Translate($"Legacy.LegacyInterface.{key}").ToString();

    private static string LightModeName(int mode) => mode switch
    {
        0 => "White",
        1 => "Retro",
        2 => "Trippy",
        _ => "Color",
    };

    private static string WaveQualityText(int quality) => quality switch
    {
        1 => TextStatic("Main.GameUI.QualityLow"),
        2 => TextStatic("Main.GameUI.QualityMedium"),
        3 => TextStatic("Main.GameUI.QualityHigh"),
        _ => TextStatic("Main.GameUI.QualityOff"),
    };

    private static string SmartDoorText() => GameSettings.SmartDoors switch
    {
        2 => TextStatic("Main.UI.SmartDoorsEnabled"),
        1 => TextStatic("Main.UI.SmartDoorsGamepad"),
        _ => TextStatic("Main.UI.SmartDoorsDisabled"),
    };

    private static string PortraitText() => GameSettings.DialoguePortraitPreference switch
    {
        1 => TextStatic("Main.UI.PortraitsCloseUp"),
        2 => TextStatic("Main.UI.PortraitsFullBody"),
        3 => TextStatic("Main.UI.PortraitsDisabled"),
        _ => TextStatic("Main.UI.PortraitsDetailed"),
    };

    private static string QuickTrashText() => GameSettings.DisableQuickTrash
        ? MenuTextStatic(253)
        : GameSettings.DisableLeftShiftTrashCan ? MenuTextStatic(224) : MenuTextStatic(223);

    private static string LockOnText() => GameSettings.LockOnPriority switch
    {
        0 => MenuTextStatic(232),
        1 => MenuTextStatic(233),
        _ => MenuTextStatic(234),
    };

    private static string MenuTextStatic(int key) => TranslationServer.Translate($"Legacy.LegacyMenu.{key}").ToString();

    private void CycleSmartDoors() => GameSettings.SmartDoors = GameSettings.SmartDoors switch
    {
        0 => 2,
        2 => 1,
        _ => 0,
    };

    private void CycleQuickTrash()
    {
        if (GameSettings.DisableQuickTrash)
        {
            GameSettings.DisableQuickTrash = false;
            GameSettings.DisableLeftShiftTrashCan = true;
        }
        else if (GameSettings.DisableLeftShiftTrashCan)
        {
            GameSettings.DisableLeftShiftTrashCan = false;
        }
        else
        {
            GameSettings.DisableQuickTrash = true;
            GameSettings.DisableLeftShiftTrashCan = false;
        }
    }

    private void CycleLockOn()
    {
        GameSettings.LockOnPriority = GameSettings.LockOnPriority switch
        {
            0 => 1,
            1 => 2,
            _ => 1,
        };
    }

    private void CycleMinimapFrame()
    {
        int index = Array.IndexOf(GameSettings.MinimapFrameKeys, GameSettings.MinimapFrame);
        GameSettings.MinimapFrame = index <= 0
            ? GameSettings.MinimapFrameKeys[^1]
            : GameSettings.MinimapFrameKeys[index - 1];
    }

    private void CycleResourceSet()
    {
        int index = Array.IndexOf(GameSettings.ResourceSetKeys, GameSettings.ResourceSet);
        GameSettings.ResourceSet = index <= 0
            ? GameSettings.ResourceSetKeys[^1]
            : GameSettings.ResourceSetKeys[index - 1];
    }

    private void ToggleFullscreen()
    {
        GameSettings.Fullscreen = !GameSettings.Fullscreen;
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetMode(GameSettings.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    private static readonly Vector2I[] ResolutionChoices =
    [
        new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160),
    ];

    private void CycleResolution()
    {
        int current = -1;
        for (int i = 0; i < ResolutionChoices.Length; i++)
            if (ResolutionChoices[i] == GameSettings.Resolution) { current = i; break; }
        Vector2I next;
        if (current >= 0)
            next = ResolutionChoices[(current + 1) % ResolutionChoices.Length];
        else
        {
            Vector2I screen = DisplayServer.WindowGetSize();
            int found = 0;
            for (int i = 0; i < ResolutionChoices.Length; i++)
                if (ResolutionChoices[i] == screen) found = (i + 1) % ResolutionChoices.Length;
            next = ResolutionChoices[found];
        }
        GameSettings.Resolution = next;
        if (!GameSettings.Fullscreen && DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetSize(next);
    }

    public static Vector3 RgbToHsl(Color color)
    {
        float r = Math.Min(255f, MathF.Round(color.R * 255f)) / 255f;
        float g = Math.Min(255f, MathF.Round(color.G * 255f)) / 255f;
        float b = Math.Min(255f, MathF.Round(color.B * 255f)) / 255f;
        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        float h = 0f, s = 0f;
        float l = (max + min) / 2f;
        if (max != min)
        {
            float d = max - min;
            s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6f : 0f);
            else if (max == g) h = (b - r) / d + 2f;
            else h = (r - g) / d + 4f;
            h /= 6f;
        }
        return new Vector3(h, s, l);
    }

    public static Color HslToRgb(float hue, float saturation, float luminosity)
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
}
