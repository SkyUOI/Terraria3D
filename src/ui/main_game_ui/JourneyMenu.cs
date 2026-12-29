using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla-style Journey Mode Creative Powers menu. Mirrors UICreativePowersMenu's
/// left-edge icon strips, Infinite_Powers icons, time/weather/personal powers and
/// the research / duplication window with vanilla Sacrifices.tsv unlock counts.
/// </summary>
public partial class JourneyMenu : Control
{
    public Player? Player { get; set; }
    public DayCycle? Cycle { get; set; }
    public WorldEventManager? Events { get; set; }
    public Action? OnClosed { get; set; }

    public HashSet<string> ResearchedItems { get; } = new();
    private readonly Dictionary<string, int> _researchProgress = new();
    public IReadOnlyDictionary<string, int> ResearchProgress => _researchProgress;
    public int ResearchedCount => ResearchedItems.Count;

    public string ActiveCategory { get; private set; } = "none";
    public bool ShowingResearchWindow => ActiveCategory == "research";
    public bool ShowingDuplicationWindow => ActiveCategory == "duplication";
    public bool TimeSpeedPanelOpen => _timeSliderOpen;
    public string SelectedResearchItem => _selectedResearchItem ?? string.Empty;
    public string SelectedDuplicateItem => _selectedDuplicateItem ?? string.Empty;
    public int DuplicateAmount => (int)(_duplicateSlider?.Value ?? 1);
    public int ActiveFilterIndex => _filterIndex;
    public int VisibleResearchItemCount { get; private set; }
    public int VisibleDuplicateItemCount { get; private set; }

    private static readonly (string Name, int IconFrame, ItemCategory Category)[] Filters =
    [
        ("Weapons", 0, ItemCategory.Weapon),
        ("Accessories", 1, ItemCategory.Accessory),
        ("Armor", 2, ItemCategory.Armor),
        ("Consumables", 3, ItemCategory.Consumable),
        ("Blocks", 4, ItemCategory.Block),
        ("Tools", 6, ItemCategory.Tool),
        ("Vanity", 8, ItemCategory.Vanity),
        ("Materials", 10, ItemCategory.Material),
    ];

    private static readonly Color PowerPicked = new(152f / 255f, 175f / 255f, 235f / 255f, 1f);
    private static readonly Color PowerUnpicked = new(63f / 255f * 0.7f, 65f / 255f * 0.7f, 158f / 255f * 0.7f, 0.7f);
    private static readonly Color PowerUnpickedHover = new(63f / 255f, 65f / 255f, 158f / 255f, 0.86f);

    private ColorRect _backdrop = null!;
    private VBoxContainer _mainStrip = null!;
    private VBoxContainer _timeStrip = null!;
    private VBoxContainer _weatherStrip = null!;
    private VBoxContainer _personalStrip = null!;
    private Control _timeSliderPanel = null!;
    private Control _weatherActionsPanel = null!;
    private Control _window = null!;
    private Control _hintPanel = null!;
    private Label _hintLabel = null!;
    private Button _closeButton = null!;

    private Button _btnDup = null!;
    private Button _btnResearch = null!;
    private Button _btnTime = null!;
    private Button _btnWeather = null!;
    private Button _btnPersonal = null!;
    private Button _btnFreezeTime = null!;
    private Button _btnDawn = null!;
    private Button _btnNoon = null!;
    private Button _btnDusk = null!;
    private Button _btnMidnight = null!;
    private Button _btnTimeSpeed = null!;
    private Button _btnRain = null!;
    private Button _btnFreezeWeather = null!;
    private Button _btnGodmode = null!;

    private Label _windowTitle = null!;
    private LineEdit _searchField = null!;
    private HBoxContainer _filterRow = null!;
    private readonly TextureButton[] _filterButtons = new TextureButton[Filters.Length];
    private ScrollContainer _itemsScroll = null!;
    private GridContainer _itemsGrid = null!;
    private VBoxContainer _researchPane = null!;
    private VBoxContainer _duplicatePane = null!;
    private Label _emptyGridLabel = null!;

    private TextureRect _researchSlotBack = null!;
    private TextureRect _researchPistons = null!;
    private AtlasTexture? _pistonsAtlas;
    private TextureRect _researchSlotIcon = null!;
    private Label _researchCountLabel = null!;
    private Label _researchSelectedName = null!;
    private Label _researchStatusLabel = null!;
    private Button _researchConfirm = null!;
    private readonly List<(TextureRect Gear, float Speed, float Direction)> _gears = [];

    private TextureRect _duplicateIcon = null!;
    private Label _duplicateSelectedName = null!;
    private Label _duplicateAmountLabel = null!;
    private HSlider _duplicateSlider = null!;
    private Button _duplicateConfirm = null!;
    private Label _duplicateStatusLabel = null!;

    private Label _timeSpeedValueLabel = null!;
    private VSlider _timeSpeedSlider = null!;
    private AudioStreamPlayer _sfx = null!;

    private readonly List<string> _allItemIds = [];
    private readonly Dictionary<string, Texture2D?> _itemIconCache = new();
    private readonly List<(Button Button, Action Refresh)> _gridSlots = [];
    private readonly Dictionary<Button, Action<bool>> _powerVisualUpdaters = [];

    private string _searchText = string.Empty;
    private bool _suppressSearchSignal;
    private int _filterIndex = -1;
    private string? _selectedResearchItem;
    private string? _selectedDuplicateItem;
    private bool _timeSliderOpen;
    private double _seconds;
    private double _stateRefreshTimer;
    private float _researchPulse;
    private const float ResearchPulseSeconds = 0.55f;
    private Vector2 _lastLayoutSize;
    private bool _uiBuilt;

    public override void _Ready()
    {
        Name = "JourneyPowersMenu";
        Visible = false;
        ZIndex = 24;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildUi();
        _uiBuilt = true;
        if (GetViewport() != null)
            GetViewport().SizeChanged += OnViewportSizeChanged;
        LayoutMenu();
        SyncFromWorld();
        RefreshAll();
    }

    public override void _ExitTree()
    {
        if (GetViewport() != null)
            GetViewport().SizeChanged -= OnViewportSizeChanged;
        if (_sfx != null && GodotObject.IsInstanceValid(_sfx))
        {
            _sfx.Stop();
            _sfx.Stream = null;
        }
        _itemIconCache.Clear();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            _researchPulse = 0f;
            return;
        }

        Vector2 viewportSize = GetViewportRect().Size;
        if (!viewportSize.IsEqualApprox(_lastLayoutSize) && viewportSize.X > 1f && viewportSize.Y > 1f)
            LayoutMenu();

        _seconds += delta;
        if (ActiveCategory == "research")
            AnimateResearchGears(delta);

        _stateRefreshTimer += delta;
        if (_stateRefreshTimer >= 0.15)
        {
            _stateRefreshTimer = 0;
            UpdatePowerVisuals();
            if (ActiveCategory == "duplication" || ActiveCategory == "research")
                RefreshDetails();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && IsInsideTree() && _uiBuilt)
        {
            if (Visible)
            {
                SyncFromWorld();
                LayoutMenu();
                RefreshAll();
            }
            else
            {
                _researchPulse = 0f;
                ApplyPistonFrame(0);
            }
        }
        base._Notification(what);
    }

    private void OnViewportSizeChanged()
    {
        LayoutMenu();
    }

    private void SyncFromWorld()
    {
        if (Cycle != null)
        {
            float rate = Mathf.Clamp(Cycle.TimeSpeedMultiplier, 1f, 24f);
            if (_timeSpeedSlider != null && !Mathf.IsEqualApprox((float)_timeSpeedSlider.Value, rate))
                _timeSpeedSlider.SetValueNoSignal(rate);
            if (_timeSpeedValueLabel != null)
                _timeSpeedValueLabel.Text = $"x{rate:0}";
        }
    }

    private static StyleBoxTexture GrayPanelStyle(Color tint, int margin = 10, int content = 2)
    {
        var box = new StyleBoxTexture
        {
            ModulateColor = tint,
            TextureMarginLeft = margin,
            TextureMarginTop = margin,
            TextureMarginRight = margin,
            TextureMarginBottom = margin,
            ContentMarginLeft = content,
            ContentMarginTop = content,
            ContentMarginRight = content,
            ContentMarginBottom = content,
        };
        if (LocalAssets.Image("UI/CharCreation/PanelGrayscale") is { } texture)
            box.Texture = texture;
        return box;
    }

    private static StyleBoxFlat InputStyle(string background, string border) => new()
    {
        BgColor = new Color(background),
        BorderColor = new Color(border),
        BorderWidthLeft = 2,
        BorderWidthTop = 2,
        BorderWidthRight = 2,
        BorderWidthBottom = 2,
        ContentMarginLeft = 6,
        ContentMarginRight = 6,
        ContentMarginTop = 2,
        ContentMarginBottom = 2,
    };

    private static StyleBoxFlat SlotBorderStyle(string color) => new()
    {
        BgColor = Colors.Transparent,
        BorderColor = new Color(color),
        BorderWidthLeft = 2,
        BorderWidthTop = 2,
        BorderWidthRight = 2,
        BorderWidthBottom = 2,
        ContentMarginLeft = 0,
        ContentMarginTop = 0,
        ContentMarginRight = 0,
        ContentMarginBottom = 0,
    };

    private void BuildUi()
    {
        _backdrop = new ColorRect
        {
            Name = "JourneyBackdrop",
            Color = new Color(0.02f, 0.03f, 0.08f, 0.26f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        _sfx = new AudioStreamPlayer { Name = "JourneySfx", Bus = "Effects", MaxPolyphony = 4 };
        AddChild(_sfx);

        BuildMainStrip();
        BuildTimeStrip();
        BuildWeatherStrip();
        BuildPersonalStrip();
        BuildTimeSliderPanel();
        BuildWeatherActionsPanel();
        BuildWindow();
        BuildHintAndClose();
    }

    private Button CreatePowerButton(Node parent, string name, int iconFrame, Func<string> hint, Action onPressed)
    {
        var button = new Button
        {
            Name = name,
            Text = string.Empty,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(40, 40),
            SizeFlagsHorizontal = SizeFlags.Fill,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            Icon = HudElements.Frame("UI/Creative/Infinite_Powers", 21, 1, iconFrame),
            IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Center,
            ExpandIcon = true,
        };
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        parent.AddChild(button);

        var hoverBorder = new TextureRect
        {
            Name = "HoverBorder",
            Texture = LocalAssets.Image("UI/CharCreation/CategoryPanelBorder"),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Visible = false,
        };
        hoverBorder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        button.AddChild(hoverBorder);

        button.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            onPressed();
        };
        button.MouseEntered += () =>
        {
            hoverBorder.Visible = true;
            SetHint(hint());
        };
        button.MouseExited += () =>
        {
            hoverBorder.Visible = false;
            SetDefaultHint();
        };

        bool? lastActive = null;
        _powerVisualUpdaters[button] = active =>
        {
            if (lastActive == active) return;
            lastActive = active;
            ApplyPowerButtonVisual(button, active);
        };
        ApplyPowerButtonVisual(button, false);
        lastActive = false;
        return button;
    }

    private static StyleBoxTexture? _powerPickedStyle;
    private static StyleBoxTexture? _powerUnpickedStyle;
    private static StyleBoxTexture? _powerUnpickedHoverStyle;
    private static StyleBoxTexture? _powerDisabledStyle;

    private static void ApplyPowerButtonVisual(Button button, bool active)
    {
        _powerPickedStyle ??= GrayPanelStyle(PowerPicked);
        _powerUnpickedStyle ??= GrayPanelStyle(PowerUnpicked);
        _powerUnpickedHoverStyle ??= GrayPanelStyle(PowerUnpickedHover);
        _powerDisabledStyle ??= GrayPanelStyle(new Color(0.2f, 0.2f, 0.25f, 0.5f));
        button.AddThemeStyleboxOverride("normal", active ? _powerPickedStyle : _powerUnpickedStyle);
        button.AddThemeStyleboxOverride("hover", active ? _powerPickedStyle : _powerUnpickedHoverStyle);
        button.AddThemeStyleboxOverride("pressed", active ? _powerPickedStyle : _powerUnpickedHoverStyle);
        button.AddThemeStyleboxOverride("disabled", _powerDisabledStyle);
        Color iconTint = active ? Colors.White : new Color(0.82f, 0.87f, 0.98f, 0.95f);
        button.AddThemeColorOverride("icon_normal_color", iconTint);
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", Colors.White);
        button.AddThemeColorOverride("icon_focus_color", Colors.White);
        button.AddThemeColorOverride("icon_disabled_color", new Color(0.45f, 0.45f, 0.5f, 0.7f));
    }

    private void BuildMainStrip()
    {
        _mainStrip = new VBoxContainer { Name = "MainPowerStrip", MouseFilter = MouseFilterEnum.Stop };
        _mainStrip.AddThemeConstantOverride("separation", 3);
        AddChild(_mainStrip);

        _btnDup = CreatePowerButton(_mainStrip, "JourneyCategory_duplication", 0,
            () => CategoryHint("InfiniteItemsCategory", "duplication"), () => ToggleCategory("duplication"));
        _btnResearch = CreatePowerButton(_mainStrip, "JourneyCategory_research", 1,
            () => CategoryHint("ResearchItemsCategory", "research"), () => ToggleCategory("research"));
        _btnTime = CreatePowerButton(_mainStrip, "JourneyCategory_time", 2,
            () => CategoryHint("TimeCategory", "time"), () => ToggleCategory("time"));
        _btnWeather = CreatePowerButton(_mainStrip, "JourneyCategory_weather", 3,
            () => CategoryHint("WeatherCategory", "weather"), () => ToggleCategory("weather"));
        _btnPersonal = CreatePowerButton(_mainStrip, "JourneyCategory_personal", 20,
            () => CategoryHint("PersonalCategory", "personal"), () => ToggleCategory("personal"));
    }

    private void BuildTimeStrip()
    {
        _timeStrip = new VBoxContainer { Name = "TimePowerStrip", MouseFilter = MouseFilterEnum.Stop };
        _timeStrip.AddThemeConstantOverride("separation", 3);
        AddChild(_timeStrip);

        _btnFreezeTime = CreatePowerButton(_timeStrip, "JourneyFreezeTime", 10,
            () => PowerHint(
                Cycle?.TimeFrozen == true ? "FreezeTime_Enabled" : "FreezeTime_Disabled",
                "FreezeTime_Description"),
            () =>
            {
                if (Cycle != null) Cycle.TimeFrozen = !Cycle.TimeFrozen;
                UpdatePowerVisuals();
                RefreshDetails();
            });
        _btnDawn = CreatePowerButton(_timeStrip, "JourneyDawn", 11,
            () => PowerHint("StartDayImmediately", "StartDayImmediately_Description"),
            () => { Cycle?.SetMinutes(270); RefreshDetails(); });
        _btnNoon = CreatePowerButton(_timeStrip, "JourneyNoon", 12,
            () => PowerHint("StartNoonImmediately", "StartNoonImmediately_Description"),
            () => { Cycle?.SetMinutes(720); RefreshDetails(); });
        _btnDusk = CreatePowerButton(_timeStrip, "JourneyDusk", 13,
            () => PowerHint("StartNightImmediately", "StartNightImmediately_Description"),
            () => { Cycle?.SetMinutes(1170); RefreshDetails(); });
        _btnMidnight = CreatePowerButton(_timeStrip, "JourneyMidnight", 14,
            () => PowerHint("StartMidnightImmediately", "StartMidnightImmediately_Description"),
            () => { Cycle?.SetMinutes(0); RefreshDetails(); });
        _btnTimeSpeed = CreatePowerButton(_timeStrip, "JourneyTimeSpeedButton", 19,
            () => Tr(_timeSliderOpen ? "Game.CreativePowers.ModifyTimeRate_Opened" : "Game.CreativePowers.ModifyTimeRate_Closed"),
            () => { _timeSliderOpen = !_timeSliderOpen; UpdateCategoryVisibility(); UpdatePowerVisuals(); });
    }

    private void BuildWeatherStrip()
    {
        _weatherStrip = new VBoxContainer { Name = "WeatherPowerStrip", MouseFilter = MouseFilterEnum.Stop };
        _weatherStrip.AddThemeConstantOverride("separation", 3);
        AddChild(_weatherStrip);

        _btnRain = CreatePowerButton(_weatherStrip, "JourneyRain", 17,
            () => PowerHint(
                Events?.IsRaining == true ? "StopRainImmediately" : "StartRainImmediately",
                Events?.IsRaining == true ? "StopRainImmediately_Description" : "StartRainImmediately_Description"),
            () =>
            {
                if (Events != null) Events.SetRain(!Events.IsRaining);
                UpdatePowerVisuals();
            });
        _btnFreezeWeather = CreatePowerButton(_weatherStrip, "JourneyFreezeWeather", 18,
            () => Tr(Events != null && !Events.AutoWeatherEnabled
                ? "Game.CreativePowers.FreezeRainPower_Enabled"
                : "Game.CreativePowers.FreezeRainPower_Disabled"),
            () =>
            {
                if (Events != null) Events.AutoWeatherEnabled = !Events.AutoWeatherEnabled;
                UpdatePowerVisuals();
            });
    }

    private void BuildPersonalStrip()
    {
        _personalStrip = new VBoxContainer { Name = "PersonalPowerStrip", MouseFilter = MouseFilterEnum.Stop };
        _personalStrip.AddThemeConstantOverride("separation", 3);
        AddChild(_personalStrip);

        _btnGodmode = CreatePowerButton(_personalStrip, "JourneyGodmode", 6,
            () => PowerHint(
                Player?.Godmode == true ? "Godmode_Enabled" : "Godmode_Disabled",
                "Godmode_Description"),
            () =>
            {
                if (Player != null) Player.Godmode = !Player.Godmode;
                UpdatePowerVisuals();
            });
    }

    private void BuildTimeSliderPanel()
    {
        _timeSliderPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, 8, "TimeSpeedPanel");
        _timeSliderPanel.MouseFilter = MouseFilterEnum.Stop;
        _timeSliderPanel.Visible = false;
        AddChild(_timeSliderPanel);
        var margin = _timeSliderPanel.GetNode<MarginContainer>("Content");
        var content = new Control { Name = "TimeSpeedContent", MouseFilter = MouseFilterEnum.Ignore };
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddChild(content);

        var title = new Label
        {
            Name = "TimeSpeedTitle",
            Text = Tr("Main.Terraria3D.Journey.TimeSpeed"),
            Position = new Vector2(26, 0),
            Size = new Vector2(110, 24),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(title, 15, TerrariaUiKit.HoverGold, 2);
        content.AddChild(title);

        _timeSpeedSlider = new VSlider
        {
            Name = "TimeSpeedSlider",
            MinValue = 1,
            MaxValue = 24,
            Step = 1,
            Value = 1,
            Position = new Vector2(18, 26),
            Size = new Vector2(26, 132),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        StyleSlider(_timeSpeedSlider, vertical: true);
        _timeSpeedSlider.ValueChanged += value =>
        {
            if (Cycle != null) Cycle.TimeSpeedMultiplier = (float)value;
            if (_timeSpeedValueLabel != null) _timeSpeedValueLabel.Text = $"x{(int)value}";
            SetHint(string.Format(Tr("Main.Terraria3D.Journey.TimeSpeedValue"), (int)value));
        };
        content.AddChild(_timeSpeedSlider);

        void AddSpeedShortcut(string text, float value, float y)
        {
            var button = MakeSpeedButton(content, $"TimeSpeed_{text}", text, y);
            button.Pressed += () =>
            {
                PlaySfx("Menu_Tick");
                _timeSpeedSlider.Value = value;
            };
        }
        AddSpeedShortcut("x24", 24, 18);
        AddSpeedShortcut("x12", 12, 74);
        AddSpeedShortcut("x1", 1, 130);

        _timeSpeedValueLabel = new Label
        {
            Name = "TimeSpeedValue",
            Text = "x1",
            Position = new Vector2(8, 168),
            Size = new Vector2(144, 22),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_timeSpeedValueLabel, 16, Colors.White, 2);
        content.AddChild(_timeSpeedValueLabel);
    }

    private static Button MakeSpeedButton(Node parent, string name, string text, float y)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            Flat = true,
            FocusMode = FocusModeEnum.None,
            Position = new Vector2(56, y),
            Size = new Vector2(88, 32),
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeFontOverride("font", TerrariaUiKit.GetFont());
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeColorOverride("font_color", Colors.White);
        button.AddThemeColorOverride("font_hover_color", TerrariaUiKit.HoverGold);
        button.AddThemeColorOverride("font_pressed_color", TerrariaUiKit.HoverGold);
        button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        parent.AddChild(button);
        return button;
    }

    private static void StyleSlider(Slider slider, bool vertical)
    {
        var grabber = LocalAssets.Image("ColorSlider");
        slider.AddThemeIconOverride("grabber", grabber);
        slider.AddThemeIconOverride("grabber_highlight", grabber);
        slider.AddThemeIconOverride("grabber_disabled", grabber);
        var track = new StyleBoxFlat
        {
            BgColor = new Color("16172c"),
            BorderColor = Colors.Black,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = vertical ? 0 : 2,
            BorderWidthBottom = vertical ? 0 : 2,
            ContentMarginTop = vertical ? 0 : 6,
            ContentMarginBottom = vertical ? 0 : 6,
            ContentMarginLeft = vertical ? 6 : 0,
            ContentMarginRight = vertical ? 6 : 0,
        };
        var fill = (StyleBoxFlat)track.Duplicate();
        fill.BgColor = new Color("c8cbe0");
        slider.AddThemeStyleboxOverride("slider", track);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        if (vertical) slider.CustomMinimumSize = new Vector2(26, 136);
        else slider.CustomMinimumSize = new Vector2(160, 26);
    }

    private void BuildWeatherActionsPanel()
    {
        _weatherActionsPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, 8, "WeatherActionsPanel");
        _weatherActionsPanel.MouseFilter = MouseFilterEnum.Stop;
        _weatherActionsPanel.Visible = false;
        AddChild(_weatherActionsPanel);
        var content = _weatherActionsPanel.GetNode<MarginContainer>("Content");
        var vbox = new VBoxContainer { Name = "WeatherActions", SizeFlagsVertical = SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 8);
        content.AddChild(vbox);

        var title = new Label { Text = Tr("Main.Terraria3D.Journey.EventsTitle"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 15, TerrariaUiKit.HoverGold, 2);
        vbox.AddChild(title);

        var blood = TerrariaUiKit.CreateOptionButton("BloodMoonButton", Tr("Main.Terraria3D.Journey.BloodMoon"), null);
        blood.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Events?.StartBloodMoon();
        };
        blood.MouseEntered += () => SetHint(Tr("Main.Terraria3D.Journey.BloodMoon"));
        blood.MouseExited += SetDefaultHint;
        vbox.AddChild(blood);

        var slime = TerrariaUiKit.CreateOptionButton("SlimeRainButton", Tr("Main.Terraria3D.Journey.SlimeRain"), null);
        slime.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Events?.SetRain(false);
            Events?.StartSlimeRain();
        };
        slime.MouseEntered += () => SetHint(Tr("Main.Terraria3D.Journey.SlimeRain"));
        slime.MouseExited += SetDefaultHint;
        vbox.AddChild(slime);

        var party = TerrariaUiKit.CreateOptionButton("PartyButton", Tr("Main.Terraria3D.Journey.Party"), null);
        party.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Events?.ToggleParty();
        };
        party.MouseEntered += () => SetHint(Tr("Main.Terraria3D.Journey.Party"));
        party.MouseExited += SetDefaultHint;
        vbox.AddChild(party);

        var meteor = TerrariaUiKit.CreateOptionButton("MeteoriteButton", Tr("Items.ItemName.Meteorite"), null);
        meteor.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Events?.DropMeteor();
        };
        meteor.MouseEntered += () => SetHint(Tr("Items.ItemName.Meteorite"));
        meteor.MouseExited += SetDefaultHint;
        vbox.AddChild(meteor);

        var shower = TerrariaUiKit.CreateOptionButton("MeteorShowerButton", Tr("Main.Terraria3D.Journey.MeteorShower"), null);
        shower.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Events?.StartMeteorShower();
        };
        shower.MouseEntered += () => SetHint(Tr("Main.Terraria3D.Journey.MeteorShower"));
        shower.MouseExited += SetDefaultHint;
        vbox.AddChild(shower);
    }

    private void BuildWindow()
    {
        _window = TerrariaUiKit.CreateNineSlicePanel(new Color(0.1294f, 0.1686f, 0.3098f, 0.94f), Colors.Black, 14, "JourneyWindow");
        _window.MouseFilter = MouseFilterEnum.Stop;
        _window.Visible = false;
        AddChild(_window);
        var content = _window.GetNode<MarginContainer>("Content");

        var root = new VBoxContainer { Name = "WindowRoot", SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 6);
        content.AddChild(root);

        var header = new HBoxContainer { Name = "WindowHeader" };
        header.AddThemeConstantOverride("separation", 10);
        root.AddChild(header);
        _windowTitle = new Label
        {
            Name = "WindowTitle",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_windowTitle, 22, TerrariaUiKit.HoverGold, 2);
        header.AddChild(_windowTitle);

        _searchField = new LineEdit
        {
            Name = "JourneySearch",
            PlaceholderText = Tr("Main.Terraria3D.Journey.Search"),
            CustomMinimumSize = new Vector2(170, 30),
            MaxLength = 48,
            ClearButtonEnabled = true,
            FocusMode = FocusModeEnum.All,
        };
        TerrariaUiKit.StyleLineEdit(_searchField, 16);
        _searchField.AddThemeStyleboxOverride("normal", InputStyle("182647", "5a74d5"));
        _searchField.AddThemeStyleboxOverride("focus", InputStyle("182647", "ffd86b"));
        _searchField.AddThemeStyleboxOverride("read_only", InputStyle("182647", "43599d"));
        _searchField.AddThemeColorOverride("font_color", Colors.White);
        _searchField.AddThemeColorOverride("font_placeholder_color", new Color("9fb4e6"));
        _searchField.AddThemeColorOverride("caret_color", Colors.White);
        _searchField.TextChanged += text =>
        {
            if (_suppressSearchSignal) return;
            _searchText = text;
            RefreshWindowContent();
        };
        header.AddChild(_searchField);

        _filterRow = new HBoxContainer { Name = "JourneyFilterRow" };
        _filterRow.AddThemeConstantOverride("separation", 2);
        root.AddChild(_filterRow);
        BuildFilterButtons();

        var divider = new ColorRect
        {
            Name = "WindowDivider",
            Color = new Color(0.12f, 0.16f, 0.36f, 0.85f),
            CustomMinimumSize = new Vector2(0, 2),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(divider);

        var body = new HBoxContainer { Name = "WindowBody", SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        root.AddChild(body);

        _itemsScroll = new ScrollContainer
        {
            Name = "ItemsScroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(286, 0),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        body.AddChild(_itemsScroll);

        var gridWrap = new VBoxContainer { Name = "ItemsGridWrap", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _itemsScroll.AddChild(gridWrap);
        _itemsGrid = new GridContainer
        {
            Name = "ItemsGrid",
            Columns = 6,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Pass,
        };
        _itemsGrid.AddThemeConstantOverride("h_separation", 4);
        _itemsGrid.AddThemeConstantOverride("v_separation", 4);
        gridWrap.AddChild(_itemsGrid);

        _emptyGridLabel = new Label
        {
            Name = "EmptyGridLabel",
            Text = Tr("Main.Terraria3D.Journey.ResearchEmpty"),
            Visible = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_emptyGridLabel, 17, new Color("b6c5ef"), 2);
        gridWrap.AddChild(_emptyGridLabel);

        _researchPane = new VBoxContainer
        {
            Name = "ResearchPane",
            CustomMinimumSize = new Vector2(176, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false,
        };
        _researchPane.AddThemeConstantOverride("separation", 4);
        body.AddChild(_researchPane);
        BuildResearchPane();

        _duplicatePane = new VBoxContainer
        {
            Name = "DuplicatePane",
            CustomMinimumSize = new Vector2(176, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false,
        };
        _duplicatePane.AddThemeConstantOverride("separation", 6);
        body.AddChild(_duplicatePane);
        BuildDuplicatePane();
    }

    private void BuildFilterButtons()
    {
        var frames = new AtlasTexture?[8];
        for (int i = 0; i < 8; i++)
            frames[i] = HudElements.Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, i);

        for (int i = 0; i < Filters.Length; i++)
        {
            int filterIndex = i;
            var button = new TextureButton
            {
                Name = $"JourneyFilter_{i}",
                CustomMinimumSize = new Vector2(40, 42),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                TextureNormal = frames[0],
                TextureHover = frames[2],
                TexturePressed = frames[2],
                TextureDisabled = frames[0],
                IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.Scale,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            _filterRow.AddChild(button);

            var icon = new TextureRect
            {
                Name = "Icon",
                Texture = HudElements.Frame("UI/Creative/Infinite_Icons", 11, 1, Filters[i].IconFrame),
                Position = new Vector2(6, 6),
                Size = new Vector2(28, 30),
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
            };
            button.AddChild(icon);

            button.Pressed += () =>
            {
                PlaySfx("Menu_Tick");
                _filterIndex = _filterIndex == filterIndex ? -1 : filterIndex;
                RefreshWindowContent();
            };
            button.MouseEntered += () => SetHint(Tr($"Game.CreativePowers.Tab{Filters[filterIndex].Name}"));
            button.MouseExited += SetDefaultHint;
            _filterButtons[i] = button;
        }
        RefreshFilterButtons(frames);
    }

    private void RefreshFilterButtons(AtlasTexture?[]? frames = null)
    {
        if (frames == null)
        {
            frames = new AtlasTexture?[8];
            for (int i = 0; i < 8; i++)
                frames[i] = HudElements.Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, i);
        }
        for (int i = 0; i < _filterButtons.Length; i++)
        {
            if (_filterButtons[i] == null) continue;
            bool active = _filterIndex == i;
            _filterButtons[i].TextureNormal = frames[active ? 5 : 0];
            _filterButtons[i].TextureHover = frames[active ? 7 : 2];
            _filterButtons[i].TexturePressed = frames[active ? 7 : 2];
            _filterButtons[i].TextureDisabled = frames[active ? 5 : 0];
        }
    }

    private TextureRect AddGear(Control parent, string name, string textureName, Vector2 position, float speed, float direction)
    {
        var texture = LocalAssets.Image(textureName);
        var gear = new TextureRect
        {
            Name = name,
            Texture = texture,
            Position = position,
            Size = texture?.GetSize() ?? Vector2.Zero,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        gear.PivotOffset = gear.Size * 0.5f;
        parent.AddChild(gear);
        _gears.Add((gear, speed, direction));
        return gear;
    }

    private void BuildResearchPane()
    {
        var composite = new Control
        {
            Name = "ResearchComposite",
            CustomMinimumSize = new Vector2(176, 152),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass,
        };
        _researchPane.AddChild(composite);

        AddGear(composite, "ResearchGearA1", "UI/Creative/Research_GearA", new Vector2(0, 0), 1.0f, -1f);
        AddGear(composite, "ResearchGearA2", "UI/Creative/Research_GearA", new Vector2(144, 0), 1.0f, 1f);
        AddGear(composite, "ResearchGearB1", "UI/Creative/Research_GearB", new Vector2(2, 122), 1.4f, -1f);
        AddGear(composite, "ResearchGearB2", "UI/Creative/Research_GearB", new Vector2(146, 122), 1.4f, 1f);
        AddGear(composite, "ResearchGearC1", "UI/Creative/Research_GearC", new Vector2(2, 58), 0.7f, 1f);
        AddGear(composite, "ResearchGearC2", "UI/Creative/Research_GearC", new Vector2(158, 58), 0.7f, -1f);

        _researchSlotBack = new TextureRect
        {
            Name = "ResearchSlotBack",
            Texture = LocalAssets.Image("UI/Creative/Research_Slots"),
            Position = new Vector2(36, 17),
            Size = new Vector2(104, 96),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        composite.AddChild(_researchSlotBack);

        var pistonTexture = LocalAssets.Image("UI/Creative/Research_FramedPistons");
        if (pistonTexture != null)
        {
            int frameHeight = pistonTexture.GetHeight() / 9;
            _pistonsAtlas = new AtlasTexture
            {
                Atlas = pistonTexture,
                Region = new Rect2(0, 0, pistonTexture.GetWidth(), frameHeight),
                FilterClip = true,
            };
        }
        _researchPistons = new TextureRect
        {
            Name = "ResearchPistons",
            Texture = _pistonsAtlas,
            Position = new Vector2(26, 8),
            Size = new Vector2(124, 114),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        composite.AddChild(_researchPistons);

        _researchSlotIcon = new TextureRect
        {
            Name = "ResearchSlotIcon",
            Position = new Vector2(64, 26),
            Size = new Vector2(48, 48),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        composite.AddChild(_researchSlotIcon);

        _researchCountLabel = new Label
        {
            Name = "ResearchCountLabel",
            Text = "(0/0)",
            Position = new Vector2(36, 82),
            Size = new Vector2(104, 22),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_researchCountLabel, 15, Colors.White, 2);
        composite.AddChild(_researchCountLabel);

        _researchSelectedName = new Label
        {
            Name = "ResearchSelectedName",
            Text = Tr("Main.Terraria3D.Journey.SelectItem"),
            CustomMinimumSize = new Vector2(176, 44),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_researchSelectedName, 17, Colors.White, 2);
        _researchPane.AddChild(_researchSelectedName);

        _researchStatusLabel = new Label
        {
            Name = "ResearchStatusLabel",
            Text = string.Empty,
            CustomMinimumSize = new Vector2(176, 38),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_researchStatusLabel, 14, new Color("b6c5ef"), 2);
        _researchPane.AddChild(_researchStatusLabel);

        _researchConfirm = TerrariaUiKit.CreateBigPanelButton("ResearchConfirmButton",
            Tr("Game.CreativePowers.ConfirmInfiniteItemSacrifice"), 18);
        _researchConfirm.CustomMinimumSize = new Vector2(176, 42);
        _researchConfirm.Pressed += () =>
        {
            if (!string.IsNullOrEmpty(_selectedResearchItem))
                SacrificeItemForResearch(_selectedResearchItem!);
        };
        _researchPane.AddChild(_researchConfirm);
    }

    private void BuildDuplicatePane()
    {
        var slotWrap = new Control
        {
            Name = "DuplicateSlotWrap",
            CustomMinimumSize = new Vector2(176, 136),
            MouseFilter = MouseFilterEnum.Pass,
        };
        _duplicatePane.AddChild(slotWrap);

        var slotBack = new TextureRect
        {
            Name = "DuplicateSlotBack",
            Texture = LocalAssets.Image("Inventory_Back"),
            Position = new Vector2(53, 28),
            Size = new Vector2(70, 70),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        slotWrap.AddChild(slotBack);
        AddGear(slotWrap, "DuplicateGear1", "UI/Creative/Research_GearB", new Vector2(12, 42), 1.2f, 1f);
        AddGear(slotWrap, "DuplicateGear2", "UI/Creative/Research_GearC", new Vector2(144, 52), 0.8f, -1f);

        _duplicateIcon = new TextureRect
        {
            Name = "DuplicateIcon",
            Position = new Vector2(64, 39),
            Size = new Vector2(48, 48),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        slotWrap.AddChild(_duplicateIcon);

        _duplicateSelectedName = new Label
        {
            Name = "DuplicateSelectedName",
            Text = Tr("Main.Terraria3D.Journey.NoResearchedItems"),
            CustomMinimumSize = new Vector2(176, 44),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_duplicateSelectedName, 17, Colors.White, 2);
        _duplicatePane.AddChild(_duplicateSelectedName);

        _duplicateAmountLabel = new Label
        {
            Name = "DuplicateAmountLabel",
            Text = string.Format(Tr("Main.Terraria3D.Journey.DuplicateAmount"), 1),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_duplicateAmountLabel, 16, new Color("b6c5ef"), 2);
        _duplicatePane.AddChild(_duplicateAmountLabel);

        _duplicateSlider = new HSlider
        {
            Name = "DuplicateAmountSlider",
            MinValue = 1,
            MaxValue = 999,
            Step = 1,
            Value = 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(160, 26),
            FocusMode = FocusModeEnum.None,
        };
        StyleSlider(_duplicateSlider, vertical: false);
        _duplicateSlider.ValueChanged += value =>
        {
            _duplicateAmountLabel.Text = string.Format(Tr("Main.Terraria3D.Journey.DuplicateAmount"), (int)value);
        };
        _duplicatePane.AddChild(_duplicateSlider);

        _duplicateConfirm = TerrariaUiKit.CreateBigPanelButton("DuplicateConfirmButton",
            Tr("Main.Terraria3D.Journey.DuplicateButton"), 18);
        _duplicateConfirm.CustomMinimumSize = new Vector2(176, 42);
        _duplicateConfirm.Pressed += () => TryDuplicateSelected();
        _duplicatePane.AddChild(_duplicateConfirm);

        _duplicateStatusLabel = new Label
        {
            Name = "DuplicateStatusLabel",
            Text = string.Empty,
            CustomMinimumSize = new Vector2(176, 38),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_duplicateStatusLabel, 14, new Color("b6c5ef"), 2);
        _duplicatePane.AddChild(_duplicateStatusLabel);
    }

    private void BuildHintAndClose()
    {
        _hintPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, 7, "JourneyHintPanel");
        _hintPanel.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_hintPanel);
        _hintLabel = new Label
        {
            Name = "JourneyHintLabel",
            Text = Tr("Main.Terraria3D.Journey.HintDefault"),
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_hintLabel, 15, Colors.White, 2);
        _hintPanel.GetNode<MarginContainer>("Content").AddChild(_hintLabel);

        _closeButton = TerrariaUiKit.CreateBigPanelButton("CloseJourney",
            Tr("Main.Terraria3D.Journey.Close"), 16);
        _closeButton.MouseFilter = MouseFilterEnum.Stop;
        _closeButton.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            Visible = false;
            OnClosed?.Invoke();
        };
        AddChild(_closeButton);
    }

    private void SetHint(string text)
    {
        if (_hintLabel != null) _hintLabel.Text = text;
    }

    private void SetDefaultHint()
    {
        SetHint(Tr("Main.Terraria3D.Journey.HintDefault"));
    }

    private string CategoryHint(string baseKey, string category)
    {
        string stateKey = $"Game.CreativePowers.{baseKey}{(ActiveCategory == category ? "Opened" : "Closed")}";
        string state = Tr(stateKey);
        string descKey = $"Game.CreativePowers.{baseKey}";
        string desc = Tr(descKey);
        return desc == descKey ? state : $"{state} — {desc}";
    }

    private string PowerHint(string firstKey, string descriptionKey)
    {
        string first = Tr($"Game.CreativePowers.{firstKey}");
        string desc = Tr($"Game.CreativePowers.{descriptionKey}");
        return desc == $"Game.CreativePowers.{descriptionKey}" ? first : $"{first} — {desc}";
    }

    private void PlaySfx(string id)
    {
        var stream = LocalAssets.Sound(id);
        if (stream == null || _sfx == null || !GodotObject.IsInstanceValid(_sfx)) return;
        _sfx.Stop();
        _sfx.Stream = stream;
        _sfx.Play();
    }

    private void LayoutMenu()
    {
        if (!IsInsideTree()) return;
        Vector2 viewport = GetViewportRect().Size;
        if (viewport.X < 2f || viewport.Y < 2f) return;
        _lastLayoutSize = viewport;

        PositionStrip(_mainStrip, 20f, viewport);
        PositionStrip(_timeStrip, 80f, viewport);
        PositionStrip(_weatherStrip, 80f, viewport);
        PositionStrip(_personalStrip, 80f, viewport);

        float windowHeight = Mathf.Clamp(viewport.Y - 120f, 430f, 540f);
        _window.Position = new Vector2(140f, (viewport.Y - windowHeight) * 0.5f);
        _window.Size = new Vector2(500f, windowHeight);

        _timeSliderPanel.Position = new Vector2(140f, (viewport.Y - 214f) * 0.5f);
        _timeSliderPanel.Size = new Vector2(176f, 214f);

        _weatherActionsPanel.Position = new Vector2(140f, (viewport.Y - 262f) * 0.5f);
        _weatherActionsPanel.Size = new Vector2(190f, 262f);

        float hintWidth = Mathf.Clamp(viewport.X - 280f, 320f, 760f);
        _hintPanel.Position = new Vector2(20f, viewport.Y - 52f);
        _hintPanel.Size = new Vector2(hintWidth, 40f);
        _closeButton.Position = new Vector2(viewport.X - 220f, viewport.Y - 56f);
        _closeButton.Size = new Vector2(200f, 44f);
    }

    private static void PositionStrip(VBoxContainer strip, float x, Vector2 viewport)
    {
        int count = strip.GetChildCount();
        float height = count * 40f + Mathf.Max(0, count - 1) * 3f;
        strip.Position = new Vector2(x, (viewport.Y - height) * 0.5f);
        strip.Size = new Vector2(40f, height);
    }

    private void ToggleCategory(string category)
    {
        ActiveCategory = ActiveCategory == category ? "none" : category;
        if (ActiveCategory == "time" && Cycle != null)
        {
            // keep the last time slider open state, matching vanilla subcategory memory
        }
        _duplicateStatusLabel.Text = string.Empty;
        SetDefaultHint();
        RefreshAll();
    }

    public void OpenCategory(string category)
    {
        ActiveCategory = category is "duplication" or "research" or "time" or "weather" or "personal"
            ? category
            : "none";
        _duplicateStatusLabel.Text = string.Empty;
        SetDefaultHint();
        RefreshAll();
    }

    private void UpdateCategoryVisibility()
    {
        _timeStrip.Visible = ActiveCategory == "time";
        _weatherStrip.Visible = ActiveCategory == "weather";
        _personalStrip.Visible = ActiveCategory == "personal";
        _timeSliderPanel.Visible = ActiveCategory == "time" && _timeSliderOpen;
        _weatherActionsPanel.Visible = ActiveCategory == "weather";
        bool showWindow = ActiveCategory is "research" or "duplication";
        _window.Visible = showWindow;
        _researchPane.Visible = ActiveCategory == "research";
        _duplicatePane.Visible = ActiveCategory == "duplication";
    }

    private void UpdatePowerVisuals()
    {
        if (_btnDup == null) return;
        void Set(Button button, bool active)
        {
            if (button != null && _powerVisualUpdaters.TryGetValue(button, out var apply))
                apply(active);
        }
        Set(_btnDup, ActiveCategory == "duplication");
        Set(_btnResearch, ActiveCategory == "research");
        Set(_btnTime, ActiveCategory == "time");
        Set(_btnWeather, ActiveCategory == "weather");
        Set(_btnPersonal, ActiveCategory == "personal");
        Set(_btnFreezeTime, Cycle?.TimeFrozen == true);
        Set(_btnTimeSpeed, _timeSliderOpen);
        Set(_btnRain, Events?.IsRaining == true);
        Set(_btnFreezeWeather, Events != null && !Events.AutoWeatherEnabled);
        Set(_btnGodmode, Player?.Godmode == true);
    }

    private void RefreshAll()
    {
        UpdateCategoryVisibility();
        UpdatePowerVisuals();
        RefreshWindowContent();
        RefreshFilterButtons();
    }

    private Texture2D? ItemIcon(string itemId)
    {
        if (_itemIconCache.TryGetValue(itemId, out var cached))
            return cached;
        var icon = ItemIcons.Icon(itemId);
        _itemIconCache[itemId] = icon;
        return icon;
    }

    private void EnsureItemList()
    {
        if (_allItemIds.Count > 0) return;
        foreach (string id in ModLoader.Content.Items.Keys)
            _allItemIds.Add(id);
        _allItemIds.Sort((a, b) =>
            string.Compare(ItemArt.Name(a), ItemArt.Name(b), StringComparison.OrdinalIgnoreCase));
    }

    public int ResearchRequirement(string itemId) => JourneyResearchCatalog.RequirementFor(itemId);

    public bool IsResearched(string itemId) =>
        !string.IsNullOrEmpty(itemId) &&
        (ResearchedItems.Contains(itemId) ||
         (_researchProgress.TryGetValue(itemId, out int progress) && progress >= ResearchRequirement(itemId)));

    public int GetResearchProgress(string itemId)
    {
        if (IsResearched(itemId)) return ResearchRequirement(itemId);
        return _researchProgress.TryGetValue(itemId, out int progress) ? progress : 0;
    }

    public bool ResearchItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return false;
        int requirement = ResearchRequirement(itemId);
        _researchProgress[itemId] = requirement;
        ResearchedItems.Add(itemId);
        TriggerResearchAnimation();
        PlaySfx("Research_1");
        RefreshAll();
        return true;
    }

    /// <summary>Consume matching items from the player inventory toward vanilla research progress.</summary>
    public bool SacrificeItemForResearch(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId) || IsResearched(itemId))
            return false;
        int requirement = ResearchRequirement(itemId);
        if (requirement <= 0) return false;
        int current = GetResearchProgress(itemId);
        int remaining = requirement - current;
        if (remaining <= 0)
        {
            ResearchedItems.Add(itemId);
            return true;
        }
        int available = Player?.Inventory.CountItem(itemId) ?? 0;
        if (available <= 0) return false;
        int take = Math.Min(available, remaining);
        if (Player == null || !Player.Inventory.ConsumeItem(itemId, take)) return false;
        int updated = current + take;
        bool completed = updated >= requirement;
        if (completed)
        {
            updated = requirement;
            ResearchedItems.Add(itemId);
        }
        _researchProgress[itemId] = updated;
        TriggerResearchAnimation();
        PlaySfx(completed ? "Research_1" : "Research_0");
        RefreshAll();
        return true;
    }

    public bool DuplicateItem(string itemId, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId))
            return false;
        if (!IsResearched(itemId)) return false;
        if (Player == null || Player.Inventory == null) return false;
        if (!Player.Inventory.CanAdd(itemId, amount)) return false;
        int leftover = Player.Inventory.AddItem(itemId, amount);
        return leftover == 0;
    }

    public bool TryDuplicateSelected()
    {
        if (string.IsNullOrEmpty(_selectedDuplicateItem) || !IsResearched(_selectedDuplicateItem!))
        {
            SetDuplicateStatus(Tr("Main.Terraria3D.Journey.NoResearchedItems"));
            return false;
        }
        int amount = Math.Max(1, (int)_duplicateSlider.Value);
        string itemId = _selectedDuplicateItem!;
        if (!DuplicateItem(itemId, amount))
        {
            SetDuplicateStatus(Tr("Main.Terraria3D.Journey.DuplicateInventoryFull"));
            PlaySfx("Menu_Close");
            return false;
        }
        PlaySfx("Menu_Tick");
        string name = ItemArt.Name(itemId);
        SetDuplicateStatus(string.Format(Tr("Main.Terraria3D.Journey.DuplicateResult"), name, amount));
        return true;
    }

    public void SelectResearchItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return;
        _selectedResearchItem = itemId;
        _duplicateStatusLabel.Text = string.Empty;
        RefreshWindowContent();
    }

    public void SelectDuplicateItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !IsResearched(itemId)) return;
        _selectedDuplicateItem = itemId;
        _duplicateStatusLabel.Text = string.Empty;
        RefreshWindowContent();
    }

    public void SetDuplicateAmount(int amount)
    {
        if (_duplicateSlider == null) return;
        _duplicateSlider.Value = Mathf.Clamp(amount, 1, 999);
    }

    public void SetSearchText(string text)
    {
        text ??= string.Empty;
        _searchText = text;
        if (_searchField != null)
        {
            _suppressSearchSignal = true;
            _searchField.Text = text;
            _suppressSearchSignal = false;
        }
        RefreshWindowContent();
    }

    public void ApplyFilter(int index)
    {
        _filterIndex = index >= 0 && index < Filters.Length ? index : -1;
        RefreshFilterButtons();
        RefreshWindowContent();
    }

    private void SetDuplicateStatus(string text)
    {
        if (_duplicateStatusLabel != null) _duplicateStatusLabel.Text = text;
    }

    private void RefreshWindowContent()
    {
        if (_window == null || !IsInsideTree()) return;
        if (ActiveCategory is not ("research" or "duplication"))
            return;

        EnsureItemList();
        _windowTitle.Text = Tr(ActiveCategory == "research"
            ? "Main.Terraria3D.Journey.ResearchTitle"
            : "Main.Terraria3D.Journey.DuplicationTitle");

        foreach (Node child in _itemsGrid.GetChildren())
        {
            _itemsGrid.RemoveChild(child);
            child.QueueFree();
        }
        _gridSlots.Clear();

        string query = _searchText.Trim();
        ItemCategory? filterCategory = _filterIndex >= 0 ? Filters[_filterIndex].Category : null;
        var visibleIds = new List<string>();
        foreach (string id in _allItemIds)
        {
            if (ActiveCategory == "duplication" && !IsResearched(id)) continue;
            ItemType type = ItemRegistry.Get(id);
            if (filterCategory.HasValue && type.Category != filterCategory.Value) continue;
            if (query.Length > 0)
            {
                string name = ItemArt.Name(id);
                if (!name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains(query, StringComparison.OrdinalIgnoreCase))
                    continue;
            }
            visibleIds.Add(id);
        }

        if (ActiveCategory == "research") VisibleResearchItemCount = visibleIds.Count;
        else VisibleDuplicateItemCount = visibleIds.Count;

        if (ActiveCategory == "research")
        {
            if (_selectedResearchItem == null || !visibleIds.Contains(_selectedResearchItem))
                _selectedResearchItem = visibleIds.Count > 0 ? visibleIds[0] : null;
        }
        else
        {
            if (_selectedDuplicateItem == null || !IsResearched(_selectedDuplicateItem) ||
                !visibleIds.Contains(_selectedDuplicateItem))
                _selectedDuplicateItem = visibleIds.Count > 0 ? visibleIds[0] : null;
        }

        foreach (string id in visibleIds)
            AddGridSlot(id);

        _emptyGridLabel.Visible = visibleIds.Count == 0;
        _emptyGridLabel.Text = Tr(ActiveCategory == "duplication" && ResearchedItems.Count == 0
            ? "Main.Terraria3D.Journey.NoResearchedItems"
            : "Main.Terraria3D.Journey.ResearchEmpty");
        _emptyGridLabel.CustomMinimumSize = new Vector2(280, 40);

        RefreshDetails();
        RefreshFilterButtons();
    }

    private void AddGridSlot(string itemId)
    {
        var button = new Button
        {
            Name = $"ItemSlot_{itemId}",
            Flat = true,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(40, 40),
            MouseDefaultCursorShape = CursorShape.PointingHand,
            MouseFilter = MouseFilterEnum.Stop,
        };
        button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _itemsGrid.AddChild(button);

        // Vanilla UICreativeItemGrid uses ItemSlot.Draw context 29 when fully researched
        // (Inventory_Back18 tinted 53,69,127,255) and context 34 otherwise
        // (Inventory_Back18 tinted (25,44,65,180) * 0.9).
        var bg = new TextureRect
        {
            Name = "Bg",
            Texture = LocalAssets.Image("Inventory_Back18"),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Modulate = new Color(25f / 255f, 44f / 255f, 65f / 255f, 180f / 255f) * 0.9f,
        };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        button.AddChild(bg);

        var icon = new TextureRect
        {
            Name = "Icon",
            Texture = ItemIcon(itemId),
            Position = new Vector2(4, 4),
            Size = new Vector2(32, 32),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        button.AddChild(icon);

        int requirement = ResearchRequirement(itemId);
        float ratio = ActiveCategory == "research" && requirement > 0
            ? Mathf.Clamp((float)GetResearchProgress(itemId) / requirement, 0f, 1f)
            : 0f;
        var barBg = new ColorRect
        {
            Name = "ProgressBg",
            Color = new Color(0f, 0f, 0f, 0.72f),
            Position = new Vector2(3, 36),
            Size = new Vector2(34, 3),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = ActiveCategory == "research",
        };
        button.AddChild(barBg);
        var barFill = new ColorRect
        {
            Name = "ProgressFill",
            Color = ratio >= 1f ? new Color("ffd86b") : new Color("6ea4ff"),
            Position = new Vector2(3, 36),
            Size = new Vector2(34f * ratio, 3),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = ActiveCategory == "research",
        };
        button.AddChild(barFill);

        var selection = new Panel
        {
            Name = "Selection",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        selection.AddThemeStyleboxOverride("panel", SlotBorderStyle("ffd86b"));
        selection.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        button.AddChild(selection);

        bool IsSelected() => ActiveCategory == "research"
            ? _selectedResearchItem == itemId
            : _selectedDuplicateItem == itemId;

        void RefreshSlot()
        {
            bool selected = IsSelected();
            bg.Texture = LocalAssets.Image("Inventory_Back18");
            bg.Modulate = IsResearched(itemId)
                ? new Color(53f / 255f, 69f / 255f, 127f / 255f, 1f)
                : new Color(25f / 255f, 44f / 255f, 65f / 255f, 180f / 255f) * 0.9f;
            selection.Visible = selected;
            if (ActiveCategory == "research")
            {
                float r = requirement > 0
                    ? Mathf.Clamp((float)GetResearchProgress(itemId) / requirement, 0f, 1f)
                    : 0f;
                barFill.Size = new Vector2(34f * r, 3);
                barFill.Color = r >= 1f ? new Color("ffd86b") : new Color("6ea4ff");
            }
        }
        RefreshSlot();

        button.Pressed += () =>
        {
            PlaySfx("Menu_Tick");
            if (ActiveCategory == "research")
            {
                _selectedResearchItem = itemId;
                TriggerResearchAnimation();
            }
            else
            {
                _selectedDuplicateItem = itemId;
                _duplicateStatusLabel.Text = string.Empty;
            }
            foreach (var (_, refresh) in _gridSlots) refresh();
            RefreshDetails();
        };
        button.MouseEntered += () => SetHint(GridHint(itemId));
        button.MouseExited += SetDefaultHint;
        _gridSlots.Add((button, RefreshSlot));
    }

    private string GridHint(string itemId)
    {
        string name = ItemArt.Name(itemId);
        if (ActiveCategory == "duplication")
            return $"{name} — {Tr("Main.Terraria3D.Journey.ResearchedLabel")}";
        int requirement = ResearchRequirement(itemId);
        int progress = GetResearchProgress(itemId);
        return $"{name} ({progress}/{requirement})";
    }

    private void RefreshDetails()
    {
        if (_researchPane == null) return;

        if (ActiveCategory == "research")
        {
            string? id = _selectedResearchItem;
            bool valid = !string.IsNullOrEmpty(id) && ItemRegistry.Exists(id!);
            if (!valid)
            {
                _researchSlotIcon.Texture = null;
                _researchCountLabel.Text = "(0/0)";
                _researchSelectedName.Text = Tr("Main.Terraria3D.Journey.SelectItem");
                _researchStatusLabel.Text = string.Empty;
                _researchConfirm.Disabled = true;
                _researchConfirm.Modulate = new Color(1, 1, 1, 0.55f);
                return;
            }
            string selectedId = id!;
            int requirement = ResearchRequirement(selectedId);
            int progress = GetResearchProgress(selectedId);
            bool done = IsResearched(selectedId);
            _researchSlotIcon.Texture = ItemIcon(selectedId);
            _researchCountLabel.Text = $"({progress}/{requirement})";
            _researchSelectedName.Text = ItemArt.Name(selectedId);
            _researchSelectedName.AddThemeColorOverride("font_color", done ? new Color("ffd86b") : Colors.White);
            int available = Player?.Inventory.CountItem(selectedId) ?? 0;
            if (done)
            {
                _researchStatusLabel.Text = Tr("Game.CreativePowers.ResearchButtonTooltip");
                _researchConfirm.Disabled = true;
            }
            else if (available > 0)
            {
                _researchStatusLabel.Text = string.Format(Tr("Main.Terraria3D.Journey.ResearchInventory"), available);
                _researchConfirm.Disabled = false;
            }
            else
            {
                _researchStatusLabel.Text = string.Format(Tr("Main.Terraria3D.Journey.ResearchNeedMore"),
                    Math.Max(0, requirement - progress));
                _researchConfirm.Disabled = true;
            }
            _researchConfirm.Modulate = _researchConfirm.Disabled ? new Color(1, 1, 1, 0.55f) : Colors.White;
            return;
        }

        if (ActiveCategory == "duplication")
        {
            string? id = _selectedDuplicateItem;
            bool valid = !string.IsNullOrEmpty(id) && IsResearched(id!);
            if (!valid)
            {
                _duplicateIcon.Texture = null;
                _duplicateSelectedName.Text = Tr("Main.Terraria3D.Journey.NoResearchedItems");
                _duplicateConfirm.Disabled = true;
                _duplicateConfirm.Modulate = new Color(1, 1, 1, 0.55f);
                return;
            }
            string selectedId = id!;
            _duplicateIcon.Texture = ItemIcon(selectedId);
            _duplicateSelectedName.Text = ItemArt.Name(selectedId);
            _duplicateConfirm.Disabled = false;
            _duplicateConfirm.Modulate = Colors.White;
            _duplicateAmountLabel.Text = string.Format(Tr("Main.Terraria3D.Journey.DuplicateAmount"),
                (int)_duplicateSlider.Value);
        }
    }

    private void TriggerResearchAnimation()
    {
        _researchPulse = ResearchPulseSeconds;
    }

    private void AnimateResearchGears(double delta)
    {
        float spin = _researchPulse > 0f ? 8f : 0.25f;
        foreach (var (gear, speed, direction) in _gears)
        {
            if (!GodotObject.IsInstanceValid(gear)) continue;
            gear.Rotation += (float)delta * spin * speed * direction;
        }
        if (_researchPulse > 0f)
        {
            _researchPulse = Mathf.Max(0f, _researchPulse - (float)delta);
            float progress = 1f - _researchPulse / ResearchPulseSeconds;
            int frame = progress >= 0.95f ? 8 : Mathf.Clamp(1 + (int)(progress * 7.5f), 1, 8);
            if (_researchPulse <= 0f) frame = 0;
            ApplyPistonFrame(frame);
        }
        else
        {
            ApplyPistonFrame(0);
        }
    }

    private void ApplyPistonFrame(int frame)
    {
        if (_pistonsAtlas?.Atlas == null) return;
        int height = _pistonsAtlas.Atlas.GetHeight() / 9;
        frame = Mathf.Clamp(frame, 0, 8);
        var region = _pistonsAtlas.Region;
        float targetY = frame * height;
        if (!Mathf.IsEqualApprox(region.Position.Y, targetY))
            _pistonsAtlas.Region = new Rect2(region.Position.X, targetY, region.Size.X, height);
    }
}
