using System;
using Godot;
using Terraria3D.achievements;
using Terraria3D.net;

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
    /// <summary>Version text shown by Main.DrawVersionNumber (Main.versionNumber, "v1.4.6.2").</summary>
    public const string TitleVersionText = "v1.4.6.2";
    public const int DefaultTitleForestStyle = 13;
    public const int DefaultTitleCorruptStyle = 0;

    [Export]
    public bool SunManual { get; set; } = false;
    /// <summary>Vanilla Main.Initialize/UpdateMenu randomizes title backgrounds from Main.rand.</summary>
    [Export]
    public bool RandomizeTitleBackgrounds { get; set; } = true;
    /// <summary>Non-zero pins the title background RNG for deterministic tests.</summary>
    [Export]
    public int TitleBackgroundSeed { get; set; } = 0;
    /// <summary>Visible daytime forest style (WorldGen.treeBG1); fixed style 13 when not randomized.</summary>
    [Export]
    public int TitleForestStyle { get; set; } = DefaultTitleForestStyle;
    /// <summary>Nightly corruption backdrop style (WorldGen.corruptBG).</summary>
    [Export]
    public int TitleCorruptStyle { get; set; } = DefaultTitleCorruptStyle;
    [Export]
    public PlayerChoose PlayerChoose { get; set; }
    [Export]
    public UIManager UIManager { get; set; }

    public double Time { get; private set; } = InitialMenuTime;
    public bool IsDayTime { get; private set; } = true;
    public int MoonPhase { get; private set; }
    public int MoonType { get; private set; }
    public bool GrabbingCelestial { get; set; }
    /// <summary>Logical background-space center of the drawn sun/moon (Main.LastCelestialBodyPosition * ScreenSize).</summary>
    public Vector2 CelestialLogicalPosition { get; private set; }

    public int TreeBG1 { get; private set; } = DefaultTitleForestStyle;
    public int TreeBG2 { get; private set; }
    public int TreeBG3 { get; private set; }
    public int TreeBG4 { get; private set; }
    public int CorruptBG { get; private set; } = DefaultTitleCorruptStyle;
    public int JungleBG { get; private set; }
    public int SnowBG { get; private set; }
    public int HallowBG { get; private set; }
    public int CrimsonBG { get; private set; }
    public int DesertBG { get; private set; }
    public int OceanBG { get; private set; }
    public int MushroomBG { get; private set; }
    public int UnderworldBG { get; private set; }

    private int[] _treeMountainSet1 = { 7, 8 };
    private int[] _treeBGSet1 = { 9, 10, 11 };
    private int[] _corruptLayers = { 12, 13, 14 };
    private readonly RandomNumberGenerator _titleRng = new();
    private bool _menuBGChangedDay;
    private bool _menuBGChangedNight;
    public event Action? BackgroundStylesChanged;

    public int TreeMountainId1ForTest(int index) => index >= 0 && index < 2 ? _treeMountainSet1[index] : -1;
    public int TreeBGSetIdForTest(int index) => index >= 0 && index < 3 ? _treeBGSet1[index] : -1;
    public int CorruptLayerIdForTest(int index) => index >= 0 && index < 3 ? _corruptLayers[index] : -1;
    public int MenuBGChangedDayForTest => _menuBGChangedDay ? 1 : 0;
    public int MenuBGChangedNightForTest => _menuBGChangedNight ? 1 : 0;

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
    private WorldGenLoadView _worldGenLoadView = null!;
    private WorldEnterLoadView _worldEnterLoadView = null!;
    private TitleMusicPlayer? _titleMusic;
    private double _menuTickAccumulator;

    public WorldGenLoadView WorldGenLoadView => _worldGenLoadView;
    public WorldEnterLoadView WorldEnterLoadView => _worldEnterLoadView;
    public TitleMusicPlayer? TitleMusicForTest => _titleMusic;
    /// <summary>Override minimum ms per generation pass for fast automated tests.</summary>
    public int WorldGenMinPassMsForTest { get; set; } = 70;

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
        // Terraria 1.4.6.2 style launch switches: dedicated server and direct client join.
        var launch = ServerRuntime.InitializeOnce();
        if (ServerRuntime.IsServerMode)
        {
            StartDedicatedServerFromLaunch(launch);
            return;
        }
        if (!string.IsNullOrEmpty(launch.JoinAddress))
        {
            StartDirectClientJoinFromLaunch(launch);
            return;
        }
        if (launch.Host)
        {
            StartDirectHostFromLaunch(launch);
            return;
        }
        InitializeTitleBackgrounds();
        RefreshMenuColors();
        PlayerChoose.UIManager = UIManager;

        _worldChoose = new WorldChoose { UIManager = UIManager };
        AddChild(_worldChoose);
        UIManager.RegisterPanel(UIManager.MenuPanel.WorldChoose, _worldChoose);
        _worldChoose.WorldSelected += OnWorldSelected;
        _worldChoose.WorldCreationRequested += OnWorldCreationRequested;

        _worldGenLoadView = new WorldGenLoadView();
        AddChild(_worldGenLoadView);
        UIManager.RegisterPanel(UIManager.MenuPanel.WorldGenerating, _worldGenLoadView);
        _worldGenLoadView.GenerationFinished += OnWorldGenerationFinished;

        _worldEnterLoadView = new WorldEnterLoadView { HostStartGame = this };
        AddChild(_worldEnterLoadView);
        UIManager.RegisterPanel(UIManager.MenuPanel.WorldLoading, _worldEnterLoadView);

        // Apply saved settings on startup
        GameSettings.Apply();

        // Vanilla gameMenu music: Music_50 intro -> Music_51 loop (or Old/Console title style).
        _titleMusic = new TitleMusicPlayer { Name = "TitleMusicPlayer" };
        AddChild(_titleMusic);

        // Vanilla title footer: replace the legacy low version label with the
        // localized Main.versionNumber ("v1.4.6.2") + TitleLinkButtons social link row.
        foreach (Node child in GetChildren())
        {
            if (child is Label legacyVersion && legacyVersion.Name == "Version")
                legacyVersion.Visible = false;
        }
        AddChild(new MenuFooter { Name = "MenuFooter", VersionText = TitleVersionText });

        if (MultiplayerManager.ConsumeReturnToLobbyAfterDisconnect())
        {
            if (!string.IsNullOrEmpty(MultiplayerManager.LastSelectedPlayerName))
                Main.SelectedPlayerName = MultiplayerManager.LastSelectedPlayerName;
            MultiplayerManager.SetMenuFlow(MultiplayerManager.MenuFlowMode.InLobby);
            Callable.From(() => UIManager.OpenMultiplayerLobby()).CallDeferred();
        }
    }

    // ── WorldGen.RandomizeBackgrounds / SetForestBGSet / setBG ──

    /// <summary>WorldGen.SetForestBGSet(style, mountainSet, treeSet).</summary>
    public static (int M0, int M1, int[] Trees) GetForestBGSet(int style)
    {
        int m0 = 7, m1 = 8;
        int[] t;
        switch (style)
        {
            case 1: t = new[] { 50, 51, 52 }; break;
            case 2: t = new[] { 53, 54, 55 }; break;
            case 3: m1 = 90; t = new[] { 91, -1, 92 }; break;
            case 31: m1 = 90; t = new[] { 91, -1, 11 }; break;
            case 4: m0 = 93; m1 = 94; t = new[] { -1, -1, -1 }; break;
            case 5: m0 = 93; m1 = 94; t = new[] { -1, -1, 55 }; break;
            case 51: m0 = 93; m1 = 94; t = new[] { -1, -1, 11 }; break;
            case 6: m0 = 171; m1 = 172; t = new[] { 173, -1, -1 }; break;
            case 7: m0 = 176; m1 = 177; t = new[] { 178, -1, -1 }; break;
            case 71: m0 = 176; m1 = 177; t = new[] { 178, -1, 11 }; break;
            case 72: m0 = 176; m1 = 177; t = new[] { 178, -1, 52 }; break;
            case 73: m0 = 176; m1 = 177; t = new[] { 178, -1, 55 }; break;
            case 8: m0 = 179; m1 = 180; t = new[] { 184, -1, -1 }; break;
            case 9: m0 = 277; m1 = 278; t = new[] { 279, -1, -1 }; break;
            case 10: m0 = 280; m1 = 281; t = new[] { 282, -1, -1 }; break;
            case 11: m1 = 331; t = new[] { 330, 329, 328 }; break;
            case 12: m1 = 336; t = new[] { 335, 334, 333 }; break;
            case 13: m1 = -1; t = new[] { 343, 342, 341 }; break;
            default: t = new[] { 9, 10, 11 }; break;
        }
        return (m0, m1, t);
    }

    /// <summary>WorldGen.setBG(1, style) corruption backdrop texture set.</summary>
    public static int[] GetCorruptBGSet(int style)
    {
        return style switch
        {
            1 => new[] { 56, 57, 58 },
            2 => new[] { 211, 212, 213 },
            3 => new[] { 225, 226, 227 },
            4 => new[] { 240, 241, 242 },
            51 => new[] { 324, 323, 322 },
            52 => new[] { 324, 226, 322 },
            _ => new[] { 12, 13, 14 },
        };
    }

    private static void SetForestBGSet(int style, int[] mountainSet, int[] treeSet)
    {
        (int m0, int m1, int[] trees) = GetForestBGSet(style);
        mountainSet[0] = m0;
        mountainSet[1] = m1;
        treeSet[0] = trees[0];
        treeSet[1] = trees[1];
        treeSet[2] = trees[2];
    }

    private void SetBG(int bg, int style)
    {
        // Full bg ids: 0/10/11/12 forest, 1 corruption, 2 jungle, 3 snow,
        // 4 hallow, 5 crimson, 6 desert, 7 ocean, 8 mushroom, 9 underworld.
        switch (bg)
        {
            case 0:
                TreeBG1 = style;
                SetForestBGSet(style, _treeMountainSet1, _treeBGSet1);
                break;
            case 10: TreeBG2 = style; break;
            case 11: TreeBG3 = style; break;
            case 12: TreeBG4 = style; break;
            case 1:
                CorruptBG = style;
                _corruptLayers = GetCorruptBGSet(style);
                break;
            case 2: JungleBG = style; break;
            case 3: SnowBG = style; break;
            case 4: HallowBG = style; break;
            case 5: CrimsonBG = style; break;
            case 6: DesertBG = style; break;
            case 7: OceanBG = style; break;
            case 8: MushroomBG = style; break;
            case 9: UnderworldBG = style; break;
        }
    }

    private static int Next(RandomNumberGenerator rng, int maxValue) =>
        maxValue <= 0 ? 0 : rng.RandiRange(0, maxValue - 1);

    private static int Next(RandomNumberGenerator rng, int minValue, int maxValue) =>
        maxValue <= minValue ? minValue : rng.RandiRange(minValue, maxValue - 1);

    /// <summary>WorldGen.RollRandomForestBGStyle(random).</summary>
    public static int RollRandomForestBGStyle(RandomNumberGenerator random)
    {
        int maxValue = 14;
        int num = Next(random, maxValue);
        if ((num == 1 || num == 2) && Next(random, 2) == 0)
            num = Next(random, maxValue);
        if (num == 0)
            num = Next(random, maxValue);
        if (num == 3 && Next(random, 3) == 0)
            num = 31;
        if (num == 5 && Next(random, 2) == 0)
            num = 51;
        if (num == 7 && Next(random, 4) == 0)
            num = Next(random, 71, 74);
        return num;
    }

    /// <summary>WorldGen.RandomizeBackgrounds_Corruption(random).</summary>
    public static int RandomizeBackgroundsCorruption(RandomNumberGenerator random)
    {
        int num = Next(random, 6);
        if (num == 5)
            num = Next(random, 2) == 0 ? 51 : 52;
        return num;
    }

    /// <summary>WorldGen.RandomizeBackgrounds_Desert(random).</summary>
    public static int RandomizeBackgroundsDesert(RandomNumberGenerator random)
    {
        int num = Next(random, 6);
        if (num == 5)
        {
            int num2 = Next(random, 5);
            num = 51 + num2 / 2;
        }
        return num;
    }

    /// <summary>WorldGen.RandomizeBackgrounds(random) full RNG call order.</summary>
    public void RandomizeBackgrounds(RandomNumberGenerator random)
    {
        int tree1 = RollRandomForestBGStyle(random);
        int tree2;
        for (tree2 = RollRandomForestBGStyle(random); tree2 == tree1; tree2 = RollRandomForestBGStyle(random)) { }
        int tree3;
        for (tree3 = RollRandomForestBGStyle(random); tree3 == tree1 || tree3 == tree2; tree3 = RollRandomForestBGStyle(random)) { }
        int tree4;
        for (tree4 = RollRandomForestBGStyle(random); tree4 == tree1 || tree4 == tree2 || tree4 == tree3; tree4 = RollRandomForestBGStyle(random)) { }

        SetBG(0, tree1);
        SetBG(10, tree2);
        SetBG(11, tree3);
        SetBG(12, tree4);
        SetBG(1, RandomizeBackgroundsCorruption(random));
        SetBG(2, Next(random, 7));
        int snow = Next(random, 9);
        if (snow == 2 && Next(random, 2) == 0)
            snow = Next(random, 2) == 0 ? 21 : 22;
        if (snow == 3 && Next(random, 2) == 0)
            snow = Next(random, 2) == 0 ? 31 : 32;
        if (snow == 4 && Next(random, 2) == 0)
            snow = Next(random, 2) == 0 ? 41 : 42;
        SetBG(3, snow);
        SetBG(4, Next(random, 6));
        SetBG(5, Next(random, 7));
        SetBG(6, RandomizeBackgroundsDesert(random));
        SetBG(7, Next(random, 8));
        SetBG(8, Next(random, 5));
        SetBG(9, Next(random, 3));
    }

    private void RandomizeTitleBackgroundsOnce() => RandomizeBackgrounds(_titleRng);

    private void InitializeTitleBackgrounds()
    {
        if (TitleBackgroundSeed != 0)
            _titleRng.Seed = (ulong)TitleBackgroundSeed;
        else
            _titleRng.Randomize();

        if (!RandomizeTitleBackgrounds)
        {
            SetBG(0, TitleForestStyle);
            SetBG(1, TitleCorruptStyle);
            SetBG(2, 0);
            SetBG(3, 0);
            SetBG(4, 0);
            SetBG(5, 0);
            SetBG(6, 0);
            SetBG(7, 0);
            SetBG(8, 0);
            SetBG(9, 0);
            TitleForestStyle = TreeBG1;
            TitleCorruptStyle = CorruptBG;
            return;
        }

        // Main.Initialize: WorldGen.RandomizeBackgrounds(rand); reroll twice
        // while treeBGSet1[0] == 173 (forest style 6).
        RandomizeTitleBackgroundsOnce();
        if (_treeBGSet1[0] == 173)
            RandomizeTitleBackgroundsOnce();
        if (_treeBGSet1[0] == 173)
            RandomizeTitleBackgroundsOnce();
        TitleForestStyle = TreeBG1;
        TitleCorruptStyle = CorruptBG;
    }

    /// <summary>Fixed style 13 option for tests/screenshots (disables UpdateMenu randomization).</summary>
    public void PinTitleBackgroundForTest(int forestStyle = DefaultTitleForestStyle, int corruptStyle = DefaultTitleCorruptStyle)
    {
        RandomizeTitleBackgrounds = false;
        TitleForestStyle = forestStyle;
        TitleCorruptStyle = corruptStyle;
        SetBG(0, forestStyle);
        SetBG(1, corruptStyle);
        BackgroundStylesChanged?.Invoke();
    }

    /// <summary>Re-run Main.Initialize seeded background roll for deterministic tests.</summary>
    public void RandomizeTitleBackgroundsWithSeedForTest(int seed)
    {
        RandomizeTitleBackgrounds = true;
        TitleBackgroundSeed = seed;
        _titleRng.Seed = (ulong)seed;
        RandomizeTitleBackgroundsOnce();
        if (_treeBGSet1[0] == 173)
            RandomizeTitleBackgroundsOnce();
        if (_treeBGSet1[0] == 173)
            RandomizeTitleBackgroundsOnce();
        TitleForestStyle = TreeBG1;
        TitleCorruptStyle = CorruptBG;
        _menuBGChangedDay = false;
        _menuBGChangedNight = false;
        BackgroundStylesChanged?.Invoke();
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
        Color baseSky = ComputeSkyColor(IsDayTime, Time);
        SkyTint = MenuHorizonData.ModifyHorizonLight(baseSky, IsDayTime, Time, MoonPhase);
        SunColor = ComputeSunColor(IsDayTime, Time);
        MoonColor = ComputeMoonColor(IsDayTime, Time);
        MenuColor = ComputeMenuColor(SkyTint);
        UpdateCelestialLogicalPosition();
    }

    private void UpdateCelestialLogicalPosition()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        float zoom = ComputeBackgroundZoom(view);
        float logicalWidth = view.X / zoom;
        double time = Time;
        if (IsDayTime)
        {
            double fraction = time / DayDurationTime;
            double curve = Math.Abs(fraction * 2.0 - 1.0);
            int x = (int)(fraction * (logicalWidth + 114 * 2.0)) - 114;
            float y = (float)(int)(curve * curve * 250.0) + 180f;
            CelestialLogicalPosition = new Vector2(x, y);
        }
        else
        {
            double fraction = time / NightDurationTime;
            double curve = Math.Abs(fraction * 2.0 - 1.0);
            int x = (int)(fraction * (logicalWidth + 50 * 2.0)) - 50;
            float y = (float)(int)(curve * curve * 250.0) + 180f;
            CelestialLogicalPosition = new Vector2(x, y);
        }
    }

    /// <summary>Called by SunMoon after applying drag offset so flares follow the clicked sun/moon.</summary>
    public void SetCelestialLogicalPosition(Vector2 position) => CelestialLogicalPosition = position;

    /// <summary>Vanilla Main.UpdateMenu title-screen time/phase transition (60Hz tick).</summary>
    private void AdvanceMenuTick()
    {
        // Main.UpdateMenu: title background changes happen BEFORE the time step.
        if (IsDayTime)
        {
            _menuBGChangedDay = false;
        }
        else if (!_menuBGChangedDay && Time >= 16200.0)
        {
            _menuBGChangedDay = true;
            int style = CorruptBG;
            if (RandomizeTitleBackgrounds)
            {
                RandomizeTitleBackgroundsOnce();
                if (_treeBGSet1[0] == 173)
                    RandomizeTitleBackgroundsOnce();
                if (_treeBGSet1[0] == 173)
                    RandomizeTitleBackgroundsOnce();
                SetBG(1, style);
                TitleForestStyle = TreeBG1;
                TitleCorruptStyle = style;
                BackgroundStylesChanged?.Invoke();
            }
        }

        if (!IsDayTime)
        {
            _menuBGChangedNight = false;
        }
        else if (!_menuBGChangedNight && Time >= 27000.0)
        {
            MoonType = Next(_titleRng, 9);
            _menuBGChangedNight = true;
            if (RandomizeTitleBackgrounds)
            {
                int treeBG = TreeBG1;
                RandomizeTitleBackgroundsOnce();
                SetBG(0, treeBG);
                TitleForestStyle = treeBG;
                TitleCorruptStyle = CorruptBG;
                BackgroundStylesChanged?.Invoke();
            }
        }

        if (GrabbingCelestial)
            return;

        if (IsDayTime)
        {
            Time += MenuDayTimeStep;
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
                IsDayTime = true;
                Time = 0.0;
                MoonPhase = (MoonPhase + 1) % 8;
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
        RefreshMenuColors();
    }

    /// <summary>Test helper: pin the vanilla title celestial phase without advancing real time.</summary>
    public void SetMenuCelestialForTest(double time, bool isDayTime, int moonPhase = 0, int moonType = 0)
    {
        SunManual = true;
        Time = time;
        IsDayTime = isDayTime;
        MoonPhase = moonPhase & 7;
        MoonType = moonType;
        _menuBGChangedDay = !isDayTime && time >= 16200.0;
        _menuBGChangedNight = isDayTime && time >= 27000.0;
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

    /// <summary>Vanilla Main.TitleMusicStyle: 0 Current, 1 Old, 2 Console, 3 Random.</summary>
    public int GetTitleMusicStyle() => GameSettings.TitleMusicStyle;
    public void SetTitleMusicStyle(int value)
    {
        GameSettings.TitleMusicStyle = Mathf.Clamp(value, 0, 3);
        GameSettings.Save();
    }

    public string GetLanguage() => GameSettings.Language;
    public void SetLanguage(string value) { GameSettings.Language = value; ApplyAndSave(); }

    public void ApplyAndSave()
    {
        GameSettings.Apply();
        GameSettings.Save();
    }

    // ── Terraria 1.4.6.2 command line startup ────────────────
    private void StartDedicatedServerFromLaunch(ServerLaunchOptions launch)
    {
        ServerRuntime.ApplyLanguage(launch);
        string worldName = ServerRuntime.ResolveServerWorld(launch);
        ServerRuntime.ResolvedWorldName = worldName;
        ServerRuntime.ResolvedBanListPath = launch.BanList;
        Main.SelectedWorldName = worldName;
        Main.SelectedPlayerName = string.Empty;
        Main.DeferEntryActivation = false;
        CallDeferred(nameof(ChangeToMainScene));
    }

    private void StartDirectClientJoinFromLaunch(ServerLaunchOptions launch)
    {
        ServerRuntime.ApplyLanguage(launch);
        int port = launch.JoinPort ?? launch.Port;
        string address = string.IsNullOrWhiteSpace(launch.JoinAddress) ? "127.0.0.1" : launch.JoinAddress;
        string cacheName = WorldFile.NewClientCacheName(address, port);
        WorldFile.PrepareClientCacheWorld(cacheName);
        MultiplayerManager.SetPendingJoin(address, port, launch.JoinPassword, string.Empty, cacheName, isolated: true);
        Main.SelectedWorldName = cacheName;
        Main.DeferEntryActivation = false;
        CallDeferred(nameof(ChangeToMainScene));
    }

    private void StartDirectHostFromLaunch(ServerLaunchOptions launch)
    {
        var worlds = WorldFile.ListWorlds();
        string worldName = !string.IsNullOrWhiteSpace(launch.World) ? launch.World
            : !string.IsNullOrWhiteSpace(launch.WorldName) ? launch.WorldName
            : worlds.Count > 0 ? worlds[0].WorldName : "Test";
        if (!WorldFile.WorldExists(worldName))
            WorldFile.CreateWorld(worldName, string.IsNullOrWhiteSpace(launch.Seed) ? null : launch.Seed,
                ServerCommandLine.NormalizeWorldSize(launch.AutoCreate) is { Length: > 0 } size ? size : "Medium",
                string.IsNullOrWhiteSpace(launch.Difficulty) ? "Classic" : launch.Difficulty, "Random");
        ServerRuntime.ApplyLanguage(launch);
        Main.SelectedWorldName = worldName;
        Main.DeferEntryActivation = true;
        MultiplayerManager.SetPendingHost(launch.Port, launch.Password, launch.MaxPlayers, launch.Motd,
            launch.BanList, launch.Secure, launch.AutoShutdown, launch.NoUpnp, launch.WorldRollbacksToKeep);
        CallDeferred(nameof(ChangeToMainScene));
    }

    private void ChangeToMainScene()
    {
        if (!IsInsideTree()) return;
        GetTree().ChangeSceneToFile(WorldEnterLoadView.MainScenePath);
    }

    // ── Player selection ────────────────────────────────────

    private bool _choosingHostWorld;

    public void OnPlayerSelected(string playerName)
    {
        Main.SelectedPlayerName = playerName;
        MultiplayerManager.LastSelectedPlayerName = playerName;
        if (MultiplayerManager.MenuFlow == MultiplayerManager.MenuFlowMode.PlayerSelectForLobby)
        {
            MultiplayerManager.SetMenuFlow(MultiplayerManager.MenuFlowMode.InLobby);
            UIManager.OpenMultiplayerLobby();
            return;
        }
        _worldChoose.LoadAndShow();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldChoose);
    }

    /// <summary>Lobby "Host" tab world chooser: returns to lobby host options after picking a world.</summary>
    public void OpenWorldChooseForHost()
    {
        _choosingHostWorld = true;
        UIManager.MultiplayerPanel?.Hide();
        _worldChoose.LoadAndShow();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldChoose);
    }

    public void BeginClientJoin(string cacheName)
    {
        WorldFile.PrepareClientCacheWorld(cacheName);
        Main.SelectedWorldName = cacheName;
        HideLobbyPanels();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldLoading);
        _worldEnterLoadView.BeginLoadWorld(cacheName);
    }

    public void BeginHostWorld(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName) || !WorldFile.WorldExists(worldName)) return;
        Main.SelectedWorldName = worldName;
        HideLobbyPanels();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldLoading);
        _worldEnterLoadView.BeginLoadWorld(worldName);
    }

    public void ReturnToLobbyHostOptions(string worldName)
    {
        _worldChoose.Hide();
        if (UIManager.CurrentPanel == UIManager.MenuPanel.WorldChoose)
            UIManager.GoBack();
        UIManager.MultiplayerPanel?.Show();
        UIManager.OpenMultiplayerLobby();
        (UIManager.MultiplayerPanel as StubPanel)?.Lobby?.OpenHostOptions(worldName);
    }

    private void HideLobbyPanels()
    {
        _worldChoose.Hide();
        PlayerChoose?.Hide();
        UIManager.MultiplayerPanel?.Hide();
    }

    public void OnWorldCreationRequested(
        string worldName,
        string seedText,
        string worldSize,
        string difficulty,
        string worldEvil)
    {
        var data = WorldFile.BuildWorldData(worldName, seedText, worldSize, difficulty, worldEvil);
        _worldChoose.Hide();
        PlayerChoose?.Hide();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldGenerating);
        _worldGenLoadView.StartGeneration(data, worldEvil, WorldGenMinPassMsForTest);
    }

    private void OnWorldGenerationFinished(string worldName, bool succeeded)
    {
        if (UIManager.CurrentPanel == UIManager.MenuPanel.WorldGenerating)
            UIManager.GoBack();
        _worldChoose.Show();
        _worldChoose.CompleteCreationReturn(worldName, succeeded);
    }

    public void OnWorldSelected(string worldName)
    {
        if (string.IsNullOrEmpty(worldName)) return;
        if (_choosingHostWorld)
        {
            _choosingHostWorld = false;
            ReturnToLobbyHostOptions(worldName);
            return;
        }
        _worldChoose.Hide();
        PlayerChoose?.Hide();
        UIManager.NavigateTo(UIManager.MenuPanel.WorldLoading);
        _worldEnterLoadView.BeginLoadWorld(worldName);
    }
}