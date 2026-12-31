using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

public partial class MenuBackground : Control
{
    // Wired in start_game.tscn from the object-exclusive vanilla style-13 textures
    // under src/ui/start_game/background:
    //   BackMountainLayers = [Background_7, Background_8]
    //   FirstDayLayers     = [Background_341] (nearest scrolling tree layer)
    //   SecondDayLayers    = [Background_342] (middle cliff/forest layer)
    //   ThirdDayLayers     = [Background_343] (far mountain layer)
    [Export]
    public Godot.Collections.Array<Texture2D> BackMountainLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> FirstDayLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> SecondDayLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> ThirdDayLayers { get; set; }

    private enum MountainCycle
    {
        None = 0,
        // DoUpdate_AnimateBackgrounds_UpdateForest: 93/168/169/170 + 94/114/115/116
        ForestPairs = 1,
        // 180/181/182/183
        Hallow = 2,
    }

    private sealed class BackgroundLayer
    {
        public string Name = string.Empty;
        public Texture2D? Texture;
        public int TextureId;
        public float LogicalScale;
        public double Parallax;
        public float TopY;
        public int StartXAdjust;
        public bool Flip;
        public bool AnimatedAtlas341;
        public bool Animated173;
        public MountainCycle Cycle;
    }

    private readonly List<BackgroundLayer> _forestLayers = new();
    private readonly List<BackgroundLayer> _corruptLayers = new();
    private readonly List<BackgroundLayer> _forestFront = new();
    private readonly List<BackgroundLayer> _corruptFront = new();
    private BackgroundLayer? _forestM0;
    private BackgroundLayer? _forestM1;
    private BackgroundLayer? _corruptM0;
    private BackgroundLayer? _corruptM1;
    private readonly float[] _frontAlpha = new float[16];
    private readonly float[] _farAlpha = new float[16];
    private double _fadeAccumulator;
    private sealed class LayerAlphaMap
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Alpha;

        public LayerAlphaMap(int width, int height, byte[] alpha)
        {
            Width = width;
            Height = height;
            Alpha = alpha;
        }
    }

    private readonly Dictionary<string, LayerAlphaMap?> _alphaCache = new();
    private readonly List<SampleLayer> _sampleLayersScratch = new(16);
    private float _lastButtonsUiScale = -1f;

    private TextureRect? _skyRect;
    private MenuStarfield? _starfield;
    private MenuHorizon? _horizon;
    private StartGame? _startGame;
    private VBoxContainer? _mainButtons;
    private readonly MenuClouds _clouds = new();
    private Color _skyTint = Colors.White;
    private Color _sunColor = Colors.White;
    private Color _moonColor = Colors.White;
    private Color _menuColor = Colors.White;
    private double _elapsed;
    private double _scroll;
    private int _animatedFrame;
    private int _builtForestStyle = -999;
    private int _builtCorruptStyle = -999;
    private Vector2 _lastViewportSize;
    private float _backgroundZoom = 1f;

    public Color CurrentSkyTintForTest => _skyTint;
    public Color SunColorForTest => _sunColor;
    public Color MoonColorForTest => _moonColor;
    public Color MenuColorForTest => _menuColor;
    public int LayerCountForTest => ActiveLayersForTest().Count;
    public int ForestLayerCountForTest => _forestLayers.Count;
    public int CorruptLayerCountForTest => _corruptLayers.Count;
    public Color LayerTintForTest => _skyTint;
    public double LayerScrollForTest => _scroll;
    public int AnimatedForestFrameForTest => _animatedFrame;
    public float BackgroundZoomForTest => _backgroundZoom;
    public int CloudActiveCountForTest => _clouds.ActiveCountForTest();
    public int CloudTargetCountForTest => _clouds.TargetCount;
    public float CloudWindSpeedForTest => _clouds.WindSpeed;
    public int CloudCountInPassForTest(int pass) => _clouds.ActiveInPassForTest(pass);
    public MenuHorizon? HorizonForTest => _horizon;
    public bool LensFlarePresentForTest => GetParent()?.FindChild("MenuLensFlare", true, false) != null;
    public bool SunFlarePresentForTest => GetParent()?.FindChild("MenuSunFlare", true, false) != null;

    /// <summary>Vanilla Main.SetBackColor title-screen sky color (before HorizonRenderer.ModifyHorizonLight).</summary>
    public static Color ComputeMenuSkyColor(bool dayTime, double time) =>
        StartGame.ComputeSkyColor(dayTime, time);

    public Color MenuSkyColorForTest(bool dayTime, double time) =>
        StartGame.ComputeSkyColor(dayTime, time);

    /// <summary>Vanilla Utils.Remap for GDScript test hooks.</summary>
    public static float RemapForTest(float value, float fromMin, float fromMax, float toMin, float toMax) =>
        MenuHorizonData.Remap(value, fromMin, fromMax, toMin, toMax);

    /// <summary>NextHorizonRenderer.ModifyHorizonLight (ColorOfTheSkies final tint).</summary>
    public Color MenuSkyColorWithHorizonForTest(bool dayTime, double time, int moonPhase = 0) =>
        MenuHorizonData.ModifyHorizonLight(StartGame.ComputeSkyColor(dayTime, time), dayTime, time, moonPhase);

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        TextureRepeat = TextureRepeatEnum.Disabled;
        _startGame = GetParent() as StartGame;
        if (_startGame != null)
            _startGame.BackgroundStylesChanged += HandleBackgroundStylesChanged;

        // Main.Initialize: bgAlphaFrontLayer[0] = 1f; bgAlphaFarBackLayer[0] = 1f;
        _frontAlpha[0] = 1f;
        _farAlpha[0] = 1f;

        foreach (Node child in GetChildren())
        {
            if (child is Parallax2D)
                child.QueueFree();
        }

        RebuildLayers();
        CallDeferred(nameof(BuildAuthenticSkyAndClouds));
    }

    public override void _ExitTree()
    {
        if (_startGame != null)
            _startGame.BackgroundStylesChanged -= HandleBackgroundStylesChanged;
        base._ExitTree();
    }

    private void HandleBackgroundStylesChanged()
    {
        RebuildLayers();
        QueueRedraw();
    }

    private List<BackgroundLayer> ActiveLayersForTest()
    {
        bool night = _startGame != null && !_startGame.IsDayTime;
        return night ? _corruptLayers : _forestLayers;
    }

    private IEnumerable<BackgroundLayer> AllLayers()
    {
        foreach (var layer in _forestLayers) yield return layer;
        foreach (var layer in _corruptLayers) yield return layer;
    }

    private void EnsureCloudsInitialized()
    {
        if (_startGame == null) return;
        Vector2 bgSize = _startGame.BackgroundLogicalSize;
        if (bgSize.X <= 1f || bgSize.Y <= 1f) return;
        if (!_clouds.Initialized)
            _clouds.Initialize(bgSize.X, bgSize.Y);
        else
            _clouds.Resize(bgSize.X, bgSize.Y);
    }

    private void RebuildLayers()
    {
        _forestLayers.Clear();
        _corruptLayers.Clear();
        _forestFront.Clear();
        _corruptFront.Clear();
        _forestM0 = null;
        _forestM1 = null;
        _corruptM0 = null;
        _corruptM1 = null;

        int forestStyle = _startGame?.TitleForestStyle ?? 13;
        int corruptStyle = _startGame?.TitleCorruptStyle ?? 0;
        _builtForestStyle = forestStyle;
        _builtCorruptStyle = corruptStyle;

        // ── Day forest set (WorldGen.SetForestBGSet) ──────────────
        (int m0, int m1, int[] trees) = StartGame.GetForestBGSet(forestStyle);
        if (m0 >= 0)
            _forestM0 = BuildMountainLayer($"Mountain{m0}", m0, 280f, 0,
                m0 == 93 ? MountainCycle.ForestPairs : MountainCycle.None);
        if (m1 >= 0)
            _forestM1 = BuildMountainLayer($"Mountain{m1}", m1, 410f, -500,
                m1 == 94 ? MountainCycle.ForestPairs : (m1 == 180 ? MountainCycle.Hallow : MountainCycle.None));
        if (_forestM0 != null) _forestLayers.Add(_forestM0);
        if (_forestM1 != null) _forestLayers.Add(_forestM1);
        for (int slot = 0; slot < trees.Length; slot++)
        {
            if (trees[slot] < 0) continue;
            var layer = BuildFrontLayer(trees[slot], slot, trees[0], corrupt: false);
            if (layer == null) continue;
            _forestFront.Add(layer);
            _forestLayers.Add(layer);
        }

        // ── Night corruption set: UpdateBGVisibility_BackLayer case 1 draws
        // BackMountainsStep1 offset 24 and Step2 offset 25 + corruptBG layers.
        _corruptM0 = BuildMountainLayer("Mountain24", 24, 280f, 0, MountainCycle.None);
        _corruptM1 = BuildMountainLayer("Mountain25", 25, 410f, -500, MountainCycle.None);
        if (_corruptM0 != null) _corruptLayers.Add(_corruptM0);
        if (_corruptM1 != null) _corruptLayers.Add(_corruptM1);
        int[] corruptTrees = StartGame.GetCorruptBGSet(corruptStyle);
        for (int slot = 0; slot < corruptTrees.Length; slot++)
        {
            if (corruptTrees[slot] < 0) continue;
            var layer = BuildFrontLayer(corruptTrees[slot], slot, corruptTrees[0], corrupt: true);
            if (layer == null) continue;
            _corruptFront.Add(layer);
            _corruptLayers.Add(layer);
        }
    }

    private static float GetMountainLayerYOffset(int textureId)
    {
        return textureId switch
        {
            59 => -550f,
            93 or 168 or 169 or 170 => -50f,
            171 => -100f,
            172 => 130f,
            176 => -760f,
            177 => -200f,
            179 => -100f,
            180 or 181 or 182 or 183 => -350f,
            246 or 247 => -150f,
            263 => -700f,
            269 => -600f,
            270 => -50f,
            271 => -300f,
            272 => -380f,
            277 => -260f,
            278 => -120f,
            280 => -170f,
            281 => -300f,
            283 => -800f,
            332 or 340 => -25f,
            _ => 0f,
        };
    }

    private BackgroundLayer? BuildMountainLayer(string name, int textureId, float baseTopY,
        int startXAdjust, MountainCycle cycle)
    {
        Texture2D? texture = LoadBackgroundTexture(textureId);
        if (texture == null) return null;
        return new BackgroundLayer
        {
            Name = name,
            Texture = texture,
            TextureId = textureId,
            LogicalScale = 2f, // vanilla DrawSurfaceBG bgGlobalScaleMultiplier = 2 for gameMenu
            Parallax = 0.15,
            TopY = baseTopY + GetMountainLayerYOffset(textureId),
            StartXAdjust = startXAdjust,
            Cycle = cycle,
        };
    }

    private BackgroundLayer? BuildFrontLayer(int textureId, int slot, int firstTextureId, bool corrupt)
    {
        Texture2D? texture = LoadBackgroundTexture(textureId);
        if (texture == null) return null;

        float scale = slot switch { 0 => 1.25f, 1 => 1.31f, _ => 1.34f };
        double parallax = slot switch { 0 => 0.4, 1 => 0.43, _ => 0.49 };
        float topY = slot switch { 0 => 320f, 1 => 400f, _ => 480f };
        int startXAdjust = slot switch { 0 => 0, 1 => -80, _ => -120 };
        bool flip = slot == 1 && (corrupt || textureId == 51 || textureId == 54);

        if (!corrupt)
        {
            if (slot == 0)
            {
                if (textureId == 91) { parallax = 0.27; scale = 1.2f; }
                else if (textureId == 173) { parallax = 0.25; scale = 1.3f; }
                else if (textureId == 178) { parallax = 0.3; scale = 1.2f; }
                else if (textureId == 184) { parallax = 0.25; scale = 1.2f; }
                else if (textureId == 282) { scale = 1.4f; }
                topY += textureId switch
                {
                    50 => -50f,
                    53 => -100f,
                    91 => 200f,
                    173 => 200f,
                    178 => 75f,
                    330 => -150f,
                    335 => -150f,
                    343 => -300f,
                    _ => 0f,
                };
            }
            else if (slot == 1)
            {
                topY += textureId switch
                {
                    51 => -50f,
                    54 => -100f,
                    329 => -150f,
                    334 => -150f,
                    342 => -300f,
                    _ => 0f,
                };
            }
            else
            {
                if (firstTextureId == 91)
                {
                    scale = 1.3f;
                    parallax = 0.42;
                }
                topY += textureId switch
                {
                    52 => -50f,
                    55 => -100f,
                    92 => 150f,
                    328 => -150f,
                    333 => -150f,
                    341 => -50f,
                    _ => 0f,
                };
            }
        }
        else if (firstTextureId == 56)
        {
            topY -= 100f;
        }

        scale *= 2f; // vanilla DrawSurfaceBG bgGlobalScaleMultiplier
        return new BackgroundLayer
        {
            Name = $"Forest{textureId}",
            Texture = texture,
            TextureId = textureId,
            LogicalScale = scale,
            Parallax = parallax,
            TopY = topY,
            StartXAdjust = startXAdjust,
            Flip = flip,
            AnimatedAtlas341 = textureId == 341,
            Animated173 = textureId == 173,
        };
    }

    private static readonly Dictionary<int, Texture2D?> BackgroundTextureCache = new();

    private Texture2D? LoadBackgroundTexture(int id)
    {
        if (BackgroundTextureCache.TryGetValue(id, out var cached)) return cached;
        Texture2D? texture = null;
        if (id == 7 && BackMountainLayers != null && BackMountainLayers.Count > 0)
            texture = BackMountainLayers[0];
        else if (id == 8 && BackMountainLayers != null && BackMountainLayers.Count > 1)
            texture = BackMountainLayers[1];
        else if (id == 341 && FirstDayLayers != null && FirstDayLayers.Count > 0)
            texture = FirstDayLayers[0];
        else if (id == 342 && SecondDayLayers != null && SecondDayLayers.Count > 0)
            texture = SecondDayLayers[0];
        else if (id == 343 && ThirdDayLayers != null && ThirdDayLayers.Count > 0)
            texture = ThirdDayLayers[0];
        else
        {
            string path = $"res://src/ui/start_game/background/Background_{id}.png";
            texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        }
        BackgroundTextureCache[id] = texture;
        return texture;
    }

    private void BuildAuthenticSkyAndClouds()
    {
        if (GetParent() is not Control startRoot) return;
        _startGame = startRoot as StartGame;

        // Vanilla title sky: TextureAssets.Background[0] (48x1400 vertical gradient)
        // tiled 42 times horizontally under ColorOfTheSkies and stretched vertically
        // to max(screenHeightLogical, 1400) * BackgroundZoom.
        _skyRect = new TextureRect
        {
            Name = "TerrariaSkyGradient",
            Texture = LoadBackgroundTexture(0),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Linear,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _skyRect.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _skyRect.Position = Vector2.Zero;
        startRoot.AddChild(_skyRect);
        startRoot.MoveChild(_skyRect, 0);

        // NextHorizonRenderer.DrawHorizon layer (above sky, below stars/sun).
        _horizon = new MenuHorizon { Name = "MenuHorizon" };
        if (_startGame != null) _horizon.Configure(_startGame, this);
        startRoot.AddChild(_horizon);
        startRoot.MoveChild(_horizon, 1);

        // Vanilla DrawStarsInBackground: star field between horizon and sun/moon.
        _starfield = new MenuStarfield
        {
            Name = "MenuStarfield",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _starfield.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        startRoot.AddChild(_starfield);
        startRoot.MoveChild(_starfield, 2);

        // NextHorizonRenderer.DrawSun additive flares after the sun sprite and before surface BG.
        int backgroundIndex = GetIndex();
        var sunFlare = new MenuSunFlare { Name = "MenuSunFlare" };
        if (_startGame != null) sunFlare.Configure(_startGame);
        startRoot.AddChild(sunFlare);
        startRoot.MoveChild(sunFlare, backgroundIndex);
        backgroundIndex = GetIndex();

        // NextHorizonRenderer.DrawLensFlare after DrawBG (surface background) and before title UI.
        var lensFlare = new MenuLensFlare { Name = "MenuLensFlare" };
        if (_startGame != null) lensFlare.Configure(_startGame, this);
        startRoot.AddChild(lensFlare);
        startRoot.MoveChild(lensFlare, backgroundIndex + 1);

        Vector2 initialView = GetViewportRect().Size;
        if (initialView.X > 0f && initialView.Y > 0f)
        {
            _lastViewportSize = initialView;
            _backgroundZoom = StartGame.ComputeBackgroundZoom(initialView);
            UpdateSkyRectSize(initialView);
            EnsureCloudsInitialized();
        }

        var mainButtons = startRoot is StartGame startGame ? startGame.UIManager?.MainButtons : null;
        _mainButtons = mainButtons;
        if (mainButtons != null)
        {
            mainButtons.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
            // Vanilla PreDrawMenu anchors the menu block at (0, 220*UIScale) and lets
            // the rows grow downward/right; never let minimum-size growth shift it up.
            mainButtons.GrowHorizontal = GrowDirection.End;
            mainButtons.GrowVertical = GrowDirection.End;
            mainButtons.Position = Vector2.Zero;
            mainButtons.AddThemeConstantOverride("separation", 0);
            mainButtons.Alignment = BoxContainer.AlignmentMode.Begin;
            int index = 0;
            foreach (var child in mainButtons.GetChildren())
            {
                if (child is Button b)
                {
                    b.ThemeTypeVariation = "MenuAction";
                    b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    b.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
                    b.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
                    b.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
                    b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
                    b.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
                    b.AddThemeColorOverride("font_focus_color", Colors.Transparent);
                    b.AddThemeColorOverride("font_hover_pressed_color", Colors.Transparent);
                    b.SetMeta("vanilla_menu_index", index++);
                }
            }
            if (initialView.X > 0f && initialView.Y > 0f)
                LayoutMainButtons(initialView);
        }
    }

    private bool _freezeScrollForTest;

    public void SetScrollFrozenForTest(bool frozen) => _freezeScrollForTest = frozen;

    private bool _freezeCloudsForTest;

    public void SetCloudsFrozenForTest(bool frozen) => _freezeCloudsForTest = frozen;

    public override void _Process(double delta)
    {
        if (!_freezeScrollForTest)
        {
            _elapsed += delta;
            // Vanilla Main.DrawMenu: MenuXMovement = 4 per draw (60 Hz) in logical pixels.
            _scroll += 4.0 * 60.0 * delta;
        }
        Vector2 view = GetViewportRect().Size;
        if (_startGame != null && (view != _lastViewportSize || !Mathf.IsEqualApprox(_startGame.UiScale, _lastButtonsUiScale)))
        {
            _lastViewportSize = view;
            _lastButtonsUiScale = _startGame.UiScale;
            _backgroundZoom = StartGame.ComputeBackgroundZoom(view);
            UpdateSkyRectSize(view);
            EnsureCloudsInitialized();
            LayoutMainButtons(view);
        }
        if (_startGame != null &&
            (_startGame.TitleForestStyle != _builtForestStyle ||
             _startGame.TitleCorruptStyle != _builtCorruptStyle))
            RebuildLayers();

        // DrawBG -> UpdateBGVisibility_BackLayer/FrontLayer: 0.02 per draw frame.
        _fadeAccumulator += delta * 60.0;
        int fadeTicks = 0;
        while (_fadeAccumulator >= 1.0 && fadeTicks < 8)
        {
            _fadeAccumulator -= 1.0;
            fadeTicks++;
            StepBackgroundFade();
        }
        if (fadeTicks >= 8) _fadeAccumulator = 0.0;

        UpdateSkyState(delta);
        if (!_freezeCloudsForTest)
            _clouds.Update(delta);
        QueueRedraw();
    }

    private void StepBackgroundFade()
    {
        bool night = _startGame != null && !_startGame.IsDayTime;
        int desiredFar = night ? 2 : 0;
        int desiredFront = night ? 1 : 0;
        const float speed = 0.02f;
        for (int i = 0; i < _frontAlpha.Length; i++)
        {
            bool active = i == desiredFront;
            _frontAlpha[i] = Mathf.Clamp(_frontAlpha[i] + (active ? speed : -speed), 0f, 1f);
        }
        for (int i = 0; i < _farAlpha.Length; i++)
        {
            bool active = i == desiredFar;
            _farAlpha[i] = Mathf.Clamp(_farAlpha[i] + (active ? speed : -speed), 0f, 1f);
        }
    }

    private void UpdateSkyRectSize(Vector2 view)
    {
        if (_skyRect == null) return;
        float height = Mathf.Max(view.Y, 1400f * _backgroundZoom);
        _skyRect.Position = Vector2.Zero;
        _skyRect.Size = new Vector2(view.X, height);
    }

    private void LayoutMainButtons(Vector2 view)
    {
        if (_mainButtons == null || _startGame == null) return;
        float s = _startGame.UiScale;
        _mainButtons.Position = new Vector2(0f, 220f * s);
        const int itemCount = 7;
        _mainButtons.Size = new Vector2(view.X, 52f * s * itemCount);
        foreach (Node child in _mainButtons.GetChildren())
        {
            if (child is Button b)
                b.CustomMinimumSize = new Vector2(view.X, 52f * s);
        }
    }

    private void UpdateSkyState(double delta)
    {
        if (_startGame == null) return;
        _skyTint = _startGame.SkyTint;
        _sunColor = _startGame.SunColor;
        _moonColor = _startGame.MoonColor;
        _menuColor = _startGame.MenuColor;
        if (_skyRect != null)
            _skyRect.Modulate = _skyTint;
        if (_starfield != null)
        {
            _starfield.VisualScale = _backgroundZoom;
            _starfield.UpdateSky(delta, _skyTint);
        }
    }

    private int CurrentMountainFrame()
    {
        // DoUpdate_AnimateBackgrounds_UpdateForest: bgFrame increments every 6 updates.
        int updateTick = (int)(_elapsed * 60.0);
        return (updateTick / 6) % 4;
    }

    private Texture2D GetLayerTexture(BackgroundLayer layer, uint counter)
    {
        if (layer.Animated173)
        {
            int variant = (int)(counter / 10u) % 4;
            Texture2D? alt = LoadBackgroundTexture(251 + variant);
            if (alt != null) return alt;
        }
        if (layer.Cycle == MountainCycle.ForestPairs)
        {
            int frame = CurrentMountainFrame();
            int id = layer.TextureId == 94
                ? frame switch { 0 => 94, 1 => 114, 2 => 115, _ => 116 }
                : frame switch { 0 => 93, 1 => 168, 2 => 169, _ => 170 };
            Texture2D? alt = LoadBackgroundTexture(id);
            if (alt != null) return alt;
        }
        else if (layer.Cycle == MountainCycle.Hallow)
        {
            int frame = CurrentMountainFrame();
            Texture2D? alt = LoadBackgroundTexture(180 + frame);
            if (alt != null) return alt;
        }
        return layer.Texture!;
    }

    private Rect2 GetLayerSourceRect(BackgroundLayer layer, Texture2D texture, out int baseWidth)
    {
        if (layer.AnimatedAtlas341)
        {
            int frameWidth = texture.GetWidth() / 2;
            int frameHeight = texture.GetHeight() / 2;
            baseWidth = frameWidth;
            return new Rect2(
                (_animatedFrame % 2) * frameWidth,
                (_animatedFrame / 2) * frameHeight + 2,
                frameWidth,
                frameHeight - 4);
        }
        baseWidth = layer.Texture!.GetWidth();
        return new Rect2(0, 0, texture.GetWidth(), texture.GetHeight());
    }

    private void DrawLayer(CanvasItem canvas, BackgroundLayer layer, uint counter, Color tint, float alpha)
    {
        if (alpha <= 0f) return;
        Texture2D texture = GetLayerTexture(layer, counter);
        Rect2 source = GetLayerSourceRect(layer, texture, out int baseWidth);
        int widthScaled = (int)(baseWidth * layer.LogicalScale);
        if (widthScaled <= 0) widthScaled = 1;
        double remainder = Math.IEEERemainder(_scroll * layer.Parallax, widthScaled);
        int startX = (int)(0.0 - remainder - widthScaled / 2);
        startX += layer.StartXAdjust;

        Vector2 view = GetViewportRect().Size;
        float zoom = _backgroundZoom;
        float physicalScale = layer.LogicalScale * zoom;
        float drawWidth = source.Size.X * physicalScale;
        float drawHeight = source.Size.Y * physicalScale;
        float y = layer.TopY * zoom;
        float step = widthScaled * zoom;
        float x = startX * zoom;
        int loops = (int)(view.X / Mathf.Max(1f, step)) + 3;
        Color color = new(tint.R, tint.G, tint.B, alpha);

        for (int i = 0; i < loops; i++)
        {
            float drawX = x + step * i;
            if (drawX + drawWidth <= 0f) continue;
            if (drawX >= view.X) break;
            if (layer.Flip)
            {
                canvas.DrawSetTransform(new Vector2(drawX + drawWidth, y), 0f,
                    new Vector2(-physicalScale, physicalScale));
                canvas.DrawTextureRectRegion(texture,
                    new Rect2(0f, 0f, source.Size.X, source.Size.Y), source, color);
                canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
            else
            {
                canvas.DrawTextureRectRegion(texture,
                    new Rect2(drawX, y, drawWidth, drawHeight), source, color);
            }
        }
    }

    public override void _Draw()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f || _startGame == null) return;

        float zoom = _backgroundZoom > 0f ? _backgroundZoom : StartGame.ComputeBackgroundZoom(view);
        Color tint = new(_skyTint.R, _skyTint.G, _skyTint.B, 1f);
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        _animatedFrame = (int)((counter / 15u) % 4u);

        // Vanilla DrawSurfaceBG draw order:
        // layer0 (no-op) -> distant clouds -> mountain step1 -> layer1 ->
        // closer clouds -> mountain step2 -> closest clouds -> layer2 ->
        // forest/corruption front layers -> layer3 horizon colorgradient.
        MenuHorizonData.GetVisibilities(_startGame.IsDayTime, _startGame.Time,
            out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility);
        float cloudHorizonPower = Mathf.Max(sunsetVisibility, sunriseVisibility) * celestialVisibility;
        if (!_startGame.IsDayTime)
            cloudHorizonPower = Mathf.Max(cloudHorizonPower, celestialVisibility * 0.15f);
        MenuHorizonData.GetCelestialBodyColors(_startGame.MoonPhase, _startGame.MoonType,
            out Color cloudSunColor, out Color cloudMoonColor);
        Color cloudCelestialColor = _startGame.IsDayTime ? cloudSunColor : cloudMoonColor;
        Vector2 cloudCelestialPos = _startGame.CelestialLogicalPosition;

        MenuHorizon.DrawSurfaceLayerOverlay(this, _startGame, this, 0);
        _clouds.Draw(this, 1, zoom, _skyTint, cloudCelestialPos, cloudHorizonPower, cloudCelestialColor);
        MenuHorizon.DrawSurfaceLayerOverlay(this, _startGame, this, 1);
        if (_forestM0 != null) DrawLayer(this, _forestM0, counter, tint, _farAlpha[0]);
        if (_corruptM0 != null) DrawLayer(this, _corruptM0, counter, tint, _farAlpha[2]);
        _clouds.Draw(this, 2, zoom, _skyTint, cloudCelestialPos, cloudHorizonPower, cloudCelestialColor);
        if (_forestM1 != null) DrawLayer(this, _forestM1, counter, tint, _farAlpha[0]);
        if (_corruptM1 != null) DrawLayer(this, _corruptM1, counter, tint, _farAlpha[2]);
        _clouds.Draw(this, 3, zoom, _skyTint, cloudCelestialPos, cloudHorizonPower, cloudCelestialColor);
        MenuHorizon.DrawSurfaceLayerOverlay(this, _startGame, this, 2);
        foreach (var layer in _forestFront)
            DrawLayer(this, layer, counter, tint, _frontAlpha[0]);
        foreach (var layer in _corruptFront)
            DrawLayer(this, layer, counter, tint, _frontAlpha[1]);
        MenuHorizon.DrawSurfaceLayerOverlay(this, _startGame, this, 3);
    }

    // ── HorizonHelper.UpdateSunVisibility analytic layer-alpha sampling ──

    private LayerAlphaMap? GetCachedAlphaMap(Texture2D texture)
    {
        string key = texture.ResourcePath;
        if (string.IsNullOrEmpty(key)) key = texture.GetRid().ToString();
        if (_alphaCache.TryGetValue(key, out var cached)) return cached;
        LayerAlphaMap? map = null;
        try
        {
            using Image? image = texture.GetImage();
            if (image != null)
            {
                if (image.IsCompressed()) image.Decompress();
                if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
                int w = image.GetWidth();
                int h = image.GetHeight();
                byte[] rgba = image.GetData();
                int pxCount = w * h;
                if (pxCount > 0 && rgba.Length >= pxCount * 4)
                {
                    byte[] alpha = new byte[pxCount];
                    for (int p = 0; p < pxCount; p++)
                        alpha[p] = rgba[p * 4 + 3];
                    map = new LayerAlphaMap(w, h, alpha);
                }
            }
        }
        catch
        {
            map = null;
        }
        _alphaCache[key] = map;
        return map;
    }

    private readonly struct SampleLayer
    {
        public readonly LayerAlphaMap? Map;
        public readonly Rect2 Source;
        public readonly float StartX;
        public readonly float LogicalStep;
        public readonly float DrawWidth;
        public readonly float DrawHeight;
        public readonly float YTop;
        public readonly float Alpha;
        public readonly bool Flip;
        public readonly int Loops;

        public SampleLayer(LayerAlphaMap? map, Rect2 source, float startX, float logicalStep,
            float drawWidth, float drawHeight, float yTop, float alpha, bool flip, int loops)
        {
            Map = map; Source = source; StartX = startX; LogicalStep = logicalStep;
            DrawWidth = drawWidth; DrawHeight = drawHeight; YTop = yTop; Alpha = alpha;
            Flip = flip; Loops = loops;
        }

        public float Sample(float x, float y)
        {
            if (Map == null || Loops <= 0) return 0f;
            if (y < YTop || y >= YTop + DrawHeight) return 0f;
            float rel = x - StartX;
            int i = (int)MathF.Floor(rel / MathF.Max(0.001f, LogicalStep));
            if (i < 0 || i >= Loops) return 0f;
            float drawX = StartX + LogicalStep * i;
            if (x < drawX || x >= drawX + DrawWidth) return 0f;
            float u = Flip ? (drawX + DrawWidth - x) / DrawWidth : (x - drawX) / DrawWidth;
            float v = (y - YTop) / DrawHeight;
            int px = Math.Clamp((int)(Source.Position.X + u * Source.Size.X), (int)Source.Position.X, (int)(Source.Position.X + Source.Size.X) - 1);
            int py = Math.Clamp((int)(Source.Position.Y + v * Source.Size.Y), (int)Source.Position.Y, (int)(Source.Position.Y + Source.Size.Y) - 1);
            int iw = Map.Width;
            int ih = Map.Height;
            if (px < 0 || py < 0 || px >= iw || py >= ih) return 0f;
            byte aByte = Map.Alpha[py * iw + px];
            return aByte == 0 ? 0f : aByte * (1f / 255f) * Alpha;
        }
    }

    private void AddSampleLayer(List<SampleLayer> list, BackgroundLayer layer, uint counter, float alpha)
    {
        if (alpha <= 0f) return;
        Texture2D texture = GetLayerTexture(layer, counter);
        Rect2 source = GetLayerSourceRect(layer, texture, out int baseWidth);
        int widthScaled = (int)(baseWidth * layer.LogicalScale);
        if (widthScaled <= 0) widthScaled = 1;
        double remainder = Math.IEEERemainder(_scroll * layer.Parallax, widthScaled);
        float startX = (float)(0.0 - remainder - widthScaled / 2.0) + layer.StartXAdjust;
        Vector2 view = GetViewportRect().Size;
        float zoom = _backgroundZoom > 0f ? _backgroundZoom : 1f;
        float logicalViewWidth = view.X / zoom;
        int loops = (int)(logicalViewWidth / Mathf.Max(1f, widthScaled)) + 3;
        LayerAlphaMap? map = GetCachedAlphaMap(texture);
        list.Add(new SampleLayer(map, source, startX, widthScaled,
            source.Size.X * layer.LogicalScale, source.Size.Y * layer.LogicalScale,
            layer.TopY, alpha, layer.Flip, loops));
    }

    /// <summary>
    /// HorizonHelper.UpdateSunVisibility equivalent: samples the 128x128 logical area around
    /// the celestial body and returns (1 - opaque coverage) = 1 - average screenTarget alpha.
    /// </summary>
    public float SampleSunVisibility(Vector2 sunLogical, float halfSize = 64f)
    {
        if (_startGame == null) return 1f;
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        _animatedFrame = (int)((counter / 15u) % 4u);
        var samples = _sampleLayersScratch;
        samples.Clear();
        if (_forestM0 != null) AddSampleLayer(samples, _forestM0, counter, _farAlpha[0]);
        if (_forestM1 != null) AddSampleLayer(samples, _forestM1, counter, _farAlpha[0]);
        foreach (var layer in _forestFront) AddSampleLayer(samples, layer, counter, _frontAlpha[0]);
        if (_corruptM0 != null) AddSampleLayer(samples, _corruptM0, counter, _farAlpha[2]);
        if (_corruptM1 != null) AddSampleLayer(samples, _corruptM1, counter, _farAlpha[2]);
        foreach (var layer in _corruptFront) AddSampleLayer(samples, layer, counter, _frontAlpha[1]);
        if (samples.Count == 0) return 1f;

        const int grid = 16;
        float totalOpaque = 0f;
        float step = (halfSize * 2f) / grid;
        Vector2 view = GetViewportRect().Size;
        float zoom = _backgroundZoom > 0f ? _backgroundZoom : 1f;
        _clouds.PrepareSunSampling(view, zoom, _skyTint, sunLogical, halfSize);
        for (int gy = 0; gy < grid; gy++)
        {
            float y = sunLogical.Y - halfSize + (gy + 0.5f) * step;
            for (int gx = 0; gx < grid; gx++)
            {
                float x = sunLogical.X - halfSize + (gx + 0.5f) * step;
                float transparent = 1f;
                for (int i = 0; i < samples.Count; i++)
                {
                    float a = samples[i].Sample(x, y);
                    if (a <= 0f) continue;
                    transparent *= 1f - Mathf.Clamp(a, 0f, 1f);
                    if (transparent <= 0.001f) break;
                }
                if (transparent > 0.001f)
                {
                    float cloudAlpha = _clouds.SampleOpacityAt(new Vector2(x, y));
                    if (cloudAlpha > 0f)
                        transparent *= 1f - Mathf.Clamp(cloudAlpha, 0f, 1f);
                }
                totalOpaque += 1f - transparent;
            }
        }
        float coverage = totalOpaque / (grid * grid);
        return Mathf.Clamp(1f - coverage, 0f, 1f);
    }

    // ── Deterministic test hooks ────────────────────────────

    public void SetLayerClockForTest(double elapsedSeconds, double scrollLogical)
    {
        _elapsed = elapsedSeconds;
        _scroll = scrollLogical;
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        _animatedFrame = (int)((counter / 15u) % 4u);
        QueueRedraw();
    }

    public void SetCloudSeedForTest(ulong seed)
    {
        EnsureCloudsInitialized();
        if (_startGame != null)
        {
            Vector2 bgSize = _startGame.BackgroundLogicalSize;
            _clouds.Initialize(bgSize.X, bgSize.Y, seed);
        }
    }

    public void AdvanceCloudsForTest(int ticks) => _clouds.AdvanceClouds(ticks);
    public void CloudAdvanceSingleForTest(int index, int ticks) => _clouds.AdvanceSingleCloudForTest(index, ticks);

    public void CloudSetProgressionFlagsForTest(bool hardMode, bool downedBoss1, bool downedBoss2,
        bool downedBoss3, bool crimson, bool dontStarveWorld, bool tenthAnniversaryWorld) =>
        _clouds.SetProgressionFlagsForTest(hardMode, downedBoss1, downedBoss2, downedBoss3, crimson,
            dontStarveWorld, tenthAnniversaryWorld);

    public void CloudSetWorldFlagsForTest(bool drunkWorldGenText, bool onlyShimmerOceanWorlds,
        bool dontStarveWorldGen, bool getGoodWorldGen, float cloudAlpha, float cloudBgActive,
        float bgAlphaFront4) =>
        _clouds.SetWorldFlagsForTest(drunkWorldGenText, onlyShimmerOceanWorlds, dontStarveWorldGen,
            getGoodWorldGen, cloudAlpha, cloudBgActive, bgAlphaFront4);

    public void ForceNextRareCloudForTest() => _clouds.ForceNextRareCloudForTest();
    public int RollRareCloudForTest() => _clouds.RollRareCloud();
    public int CloudRareRollCountForTest => _clouds.RareCloudRollCountForTest;
    public int CloudLastRareTypeForTest => _clouds.LastRareCloudTypeForTest;
    public bool CloudIsRareTypeForTest(int type) => _clouds.IsRareCloudTypeForTest(type);
    public int CloudRarePoolCountForTest(bool celebration) => _clouds.RareCloudPoolCountForTest(celebration);

    public float HorizonSunriseVisibilityForTest(bool dayTime, double time, float atmo, float cloudAlpha)
    {
        MenuHorizonData.GetVisibilities(dayTime, time, out _, out float sunrise, out _, atmo, cloudAlpha);
        return sunrise;
    }

    public float HorizonSunsetVisibilityForTest(bool dayTime, double time, float atmo, float cloudAlpha)
    {
        MenuHorizonData.GetVisibilities(dayTime, time, out float sunset, out _, out _, atmo, cloudAlpha);
        return sunset;
    }

    public float HorizonCelestialPowerForTest(bool dayTime, double time) =>
        MenuHorizonData.GetCelestialEffectPower(dayTime, time);

    public float HorizonLensIntensityForTest(bool sunrise, bool dayTime, double time)
    {
        MenuHorizonData.GetVisibilities(dayTime, time, out float sunset, out float rise, out float celestial);
        float temporal = sunrise ? rise : sunset;
        return MenuLensFlare.AdjustIntensity(temporal, celestial);
    }

    public int HorizonPhaseForTest(bool dayTime, double time, int moonPhase) =>
        MenuHorizonData.HorizonPhase(dayTime, time, moonPhase);

    public void AdvanceBackgroundFadeTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++) StepBackgroundFade();
        QueueRedraw();
    }

    public void SetBackgroundTransitionImmediateForTest(bool night)
    {
        Array.Clear(_frontAlpha);
        Array.Clear(_farAlpha);
        _frontAlpha[night ? 1 : 0] = 1f;
        _farAlpha[night ? 2 : 0] = 1f;
        QueueRedraw();
    }

    public float FrontAlphaForTest(int index) => index >= 0 && index < _frontAlpha.Length ? _frontAlpha[index] : 0f;
    public float FarBackAlphaForTest(int index) => index >= 0 && index < _farAlpha.Length ? _farAlpha[index] : 0f;
    public float GetFrontAlphaForDrawerForTest(int index) => FrontAlphaForTest(index);

    public string SkyTexturePathForTest()
    {
        var sky = (GetParent() ?? this).FindChild("TerrariaSkyGradient", true, false) as TextureRect;
        return sky?.Texture?.ResourcePath ?? string.Empty;
    }

    public int CloudFirstActiveIndexForTest()
    {
        for (int i = 0; i < MenuClouds.MaxClouds; i++)
            if (_clouds.IsActiveForTest(i)) return i;
        return -1;
    }

    public bool CloudActiveAtForTest(int index) => _clouds.IsActiveForTest(index);
    public float CloudScaleAtForTest(int index) => _clouds.ScaleForTest(index);
    public int CloudTypeAtForTest(int index) => _clouds.TypeForTest(index);
    public Vector2 CloudPositionForTest(int index) => _clouds.PositionForTest(index);
    public Vector2 CloudPositionAtForTest(int index) => _clouds.PositionForTest(index);
    public float CloudAlphaAtForTest(int index) => _clouds.AlphaForTest(index);
    public int CloudPassAtForTest(int index) => _clouds.PassForSlotForTest(index);

    public bool HasLayerForTest(string name)
    {
        foreach (var layer in AllLayers())
            if (layer.Name == name) return true;
        return false;
    }

    public string LayerTexturePathForTest(string name)
    {
        foreach (var layer in AllLayers())
            if (layer.Name == name && layer.Texture != null)
                return layer.Texture.ResourcePath;
        return string.Empty;
    }

    public float LayerLogicalScaleForTest(string name)
    {
        foreach (var layer in AllLayers())
            if (layer.Name == name) return layer.LogicalScale;
        return 0f;
    }

    public double LayerParallaxForTest(string name)
    {
        foreach (var layer in AllLayers())
            if (layer.Name == name) return layer.Parallax;
        return 0.0;
    }

    public float LayerTopYForTest(string name)
    {
        foreach (var layer in AllLayers())
            if (layer.Name == name) return layer.TopY;
        return 0f;
    }

    public float LayerLogicalStartXForTest(string name, double scrollLogical)
    {
        foreach (var layer in AllLayers())
        {
            if (layer.Name != name || layer.Texture == null) continue;
            int baseWidth = layer.AnimatedAtlas341 ? layer.Texture.GetWidth() / 2 : layer.Texture.GetWidth();
            int widthScaled = (int)(baseWidth * layer.LogicalScale);
            if (widthScaled <= 0) widthScaled = 1;
            double remainder = Math.IEEERemainder(scrollLogical * layer.Parallax, widthScaled);
            return (float)(0.0 - remainder - widthScaled / 2) + layer.StartXAdjust;
        }
        return 0f;
    }

    public string LayerCurrentTexturePathForTest(string name)
    {
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        foreach (var layer in AllLayers())
            if (layer.Name == name)
                return GetLayerTexture(layer, counter).ResourcePath;
        return string.Empty;
    }

    public void RebuildBackgroundStyleForTest() => RebuildLayers();
    public void ResetBackgroundTransitionForTest(bool night = false) => SetBackgroundTransitionImmediateForTest(night);
}
