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
    }

    private readonly List<BackgroundLayer> _layers = new();
    private readonly List<BackgroundLayer> _frontLayers = new();
    private BackgroundLayer? _mountainStep1;
    private BackgroundLayer? _mountainStep2;
    private readonly List<(int TextureId, float BaseTopY, int StartXAdjust)> _pendingMountains = new();
    private readonly List<(int TextureId, int Slot, int FirstTextureId, bool Corrupt)> _pendingFront = new();

    private TextureRect? _skyRect;
    private MenuStarfield? _starfield;
    private StartGame? _startGame;
    private VBoxContainer? _mainButtons;
    private MenuClouds _clouds = new();
    private Color _skyTint = Colors.White;
    private Color _sunColor = Colors.White;
    private Color _moonColor = Colors.White;
    private Color _menuColor = Colors.White;
    private double _elapsed;
    private double _scroll;
    private int _animatedFrame;
    private bool _builtStyleForNight;
    private int _builtForestStyle = -999;
    private int _builtCorruptStyle = -999;
    private Vector2 _lastViewportSize;
    private float _backgroundZoom = 1f;

    public Color CurrentSkyTintForTest => _skyTint;
    public Color SunColorForTest => _sunColor;
    public Color MoonColorForTest => _moonColor;
    public Color MenuColorForTest => _menuColor;
    public int LayerCountForTest => _layers.Count;
    public Color LayerTintForTest => _skyTint;
    public double LayerScrollForTest => _scroll;
    public int AnimatedForestFrameForTest => _animatedFrame;
    public float BackgroundZoomForTest => _backgroundZoom;
    public int CloudActiveCountForTest => _clouds.ActiveCountForTest();
    public int CloudTargetCountForTest => _clouds.TargetCount;
    public float CloudWindSpeedForTest => _clouds.WindSpeed;
    public int CloudCountInPassForTest(int pass) => _clouds.ActiveInPassForTest(pass);

    /// <summary>Vanilla Main.SetBackColor title-screen sky color.</summary>
    public static Color ComputeMenuSkyColor(bool dayTime, double time) =>
        StartGame.ComputeSkyColor(dayTime, time);

    public Color MenuSkyColorForTest(bool dayTime, double time) =>
        StartGame.ComputeSkyColor(dayTime, time);

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        TextureRepeat = TextureRepeatEnum.Disabled;
        _startGame = GetParent() as StartGame;

        foreach (Node child in GetChildren())
        {
            if (child is Parallax2D)
                child.QueueFree();
        }

        RebuildLayers();
        CallDeferred(nameof(BuildAuthenticSkyAndClouds));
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
        _layers.Clear();
        _frontLayers.Clear();
        _mountainStep1 = null;
        _mountainStep2 = null;
        _pendingMountains.Clear();
        _pendingFront.Clear();

        bool night = _startGame != null && !_startGame.IsDayTime;
        int forestStyle = _startGame?.TitleForestStyle ?? 13;
        int corruptStyle = _startGame?.TitleCorruptStyle ?? 0;
        _builtStyleForNight = night;
        _builtForestStyle = forestStyle;
        _builtCorruptStyle = corruptStyle;

        (int m0, int m1, int[] trees) = night
            ? (7, 8, GetCorruptLayers(corruptStyle))
            : GetForestLayers(forestStyle);

        if (m0 >= 0) _pendingMountains.Add((m0, 280f, 0));
        if (m1 >= 0) _pendingMountains.Add((m1, 410f, -500));
        for (int slot = 0; slot < trees.Length; slot++)
            if (trees[slot] >= 0) _pendingFront.Add((trees[slot], slot, trees[0], night));

        // Build in vanilla draw order: step1 mountain, step2 mountain, forest/corrupt layers.
        if (_pendingMountains.Count > 0)
            _mountainStep1 = BuildMountainLayer(_pendingMountains[0]);
        if (_pendingMountains.Count > 1)
            _mountainStep2 = BuildMountainLayer(_pendingMountains[1]);
        if (_mountainStep1 != null) _layers.Add(_mountainStep1);
        if (_mountainStep2 != null) _layers.Add(_mountainStep2);
        foreach (var def in _pendingFront)
        {
            var layer = BuildFrontLayer(def.TextureId, def.Slot, def.FirstTextureId, def.Corrupt);
            if (layer == null) continue;
            _frontLayers.Add(layer);
            _layers.Add(layer);
        }
    }

    private static (int m0, int m1, int[] trees) GetForestLayers(int style)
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

    private static int[] GetCorruptLayers(int style)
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

    private BackgroundLayer? BuildMountainLayer((int TextureId, float BaseTopY, int StartXAdjust) def)
    {
        Texture2D? texture = LoadBackgroundTexture(def.TextureId);
        if (texture == null) return null;
        return new BackgroundLayer
        {
            Name = $"Mountain{def.TextureId}",
            Texture = texture,
            TextureId = def.TextureId,
            LogicalScale = 2f, // vanilla DrawSurfaceBG bgGlobalScaleMultiplier = 2 for gameMenu
            Parallax = 0.15,
            TopY = def.BaseTopY + GetMountainLayerYOffset(def.TextureId),
            StartXAdjust = def.StartXAdjust,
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

    private Texture2D? LoadBackgroundTexture(int id)
    {
        if (id == 7 && BackMountainLayers != null && BackMountainLayers.Count > 0)
            return BackMountainLayers[0];
        if (id == 8 && BackMountainLayers != null && BackMountainLayers.Count > 1)
            return BackMountainLayers[1];
        if (id == 341 && FirstDayLayers != null && FirstDayLayers.Count > 0)
            return FirstDayLayers[0];
        if (id == 342 && SecondDayLayers != null && SecondDayLayers.Count > 0)
            return SecondDayLayers[0];
        if (id == 343 && ThirdDayLayers != null && ThirdDayLayers.Count > 0)
            return ThirdDayLayers[0];
        string path = $"res://src/ui/start_game/background/Background_{id}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    private void BuildAuthenticSkyAndClouds()
    {
        var startRoot = GetParent<Control>();
        if (startRoot == null) return;
        _startGame = startRoot as StartGame;

        // Vanilla title sky: TextureAssets.Background[0] (48x1400 vertical gradient)
        // drawn with ColorOfTheSkies tint and stretched to max(screenHeight, 1400) logical.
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
        Vector2 initialView = GetViewportRect().Size;
        if (initialView.X > 0f && initialView.Y > 0f)
        {
            _lastViewportSize = initialView;
            _backgroundZoom = StartGame.ComputeBackgroundZoom(initialView);
            UpdateSkyRectSize(initialView);
            EnsureCloudsInitialized();
        }

        // Vanilla DrawStarsInBackground: star field sits above the sky gradient,
        // behind the sun/moon and surface background layers.
        _starfield = new MenuStarfield
        {
            Name = "MenuStarfield",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _starfield.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        startRoot.AddChild(_starfield);
        startRoot.MoveChild(_starfield, 1);

        var mainButtons = startRoot is StartGame startGame ? startGame.UIManager?.MainButtons : null;
        _mainButtons = mainButtons;
        if (mainButtons != null)
        {
            mainButtons.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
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

    public override void _Process(double delta)
    {
        _elapsed += delta;
        // Vanilla Main.DrawMenu: MenuXMovement = 4 per draw (60 Hz) in logical pixels.
        _scroll += 4.0 * 60.0 * delta;
        Vector2 view = GetViewportRect().Size;
        if (_startGame != null && view != _lastViewportSize)
        {
            _lastViewportSize = view;
            _backgroundZoom = StartGame.ComputeBackgroundZoom(view);
            UpdateSkyRectSize(view);
            EnsureCloudsInitialized();
            LayoutMainButtons(view);
        }
        if (_startGame != null)
        {
            bool night = !_startGame.IsDayTime;
            if (night != _builtStyleForNight ||
                _startGame.TitleForestStyle != _builtForestStyle ||
                _startGame.TitleCorruptStyle != _builtCorruptStyle)
                RebuildLayers();
            LayoutMainButtons(view);
        }
        UpdateSkyState(delta);
        _clouds.Update(delta);
        QueueRedraw();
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

    private Texture2D GetLayerTexture(BackgroundLayer layer, uint counter)
    {
        if (layer.Animated173)
        {
            int variant = (int)(counter / 10u) % 4;
            Texture2D? alt = LoadBackgroundTexture(251 + variant);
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

    private void DrawLayer(CanvasItem canvas, BackgroundLayer layer, uint counter, Color tint)
    {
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

        for (int i = 0; i < loops; i++)
        {
            float drawX = x + step * i;
            if (drawX + drawWidth <= 0f) continue;
            if (drawX >= view.X) break;
            if (layer.Flip)
            {
                // SpriteEffects.FlipHorizontally around the tile's own span.
                canvas.DrawSetTransform(new Vector2(drawX + drawWidth, y), 0f,
                    new Vector2(-physicalScale, physicalScale));
                canvas.DrawTextureRectRegion(texture,
                    new Rect2(0f, 0f, source.Size.X, source.Size.Y), source, tint);
                canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
            else
            {
                canvas.DrawTextureRectRegion(texture,
                    new Rect2(drawX, y, drawWidth, drawHeight), source, tint);
            }
        }
    }

    public override void _Draw()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;

        float zoom = _backgroundZoom > 0f ? _backgroundZoom : StartGame.ComputeBackgroundZoom(view);
        Color tint = new(_skyTint.R, _skyTint.G, _skyTint.B, 1f);
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        _animatedFrame = (int)((counter / 15u) % 4u);
        Vector2 bgSize = view / zoom;

        // Vanilla DrawSurfaceBG order:
        // distant clouds -> mountain step 1 -> closer clouds -> mountain step 2 ->
        // closest clouds -> forest / corruption front layers.
        _clouds.Draw(this, 1, zoom, _skyTint);
        if (_mountainStep1 != null) DrawLayer(this, _mountainStep1, counter, tint);
        _clouds.Draw(this, 2, zoom, _skyTint);
        if (_mountainStep2 != null) DrawLayer(this, _mountainStep2, counter, tint);
        _clouds.Draw(this, 3, zoom, _skyTint);
        foreach (var layer in _frontLayers)
            DrawLayer(this, layer, counter, tint);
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
    public Vector2 CloudPositionAtForTest(int index) => _clouds.PositionForTest(index);
    public float CloudAlphaAtForTest(int index) => _clouds.AlphaForTest(index);
    public int CloudPassAtForTest(int index) => _clouds.PassForSlotForTest(index);

    public bool HasLayerForTest(string name)
    {
        foreach (var layer in _layers)
            if (layer.Name == name) return true;
        return false;
    }

    public string LayerTexturePathForTest(string name)
    {
        foreach (var layer in _layers)
            if (layer.Name == name && layer.Texture != null)
                return layer.Texture.ResourcePath;
        return string.Empty;
    }

    public float LayerLogicalScaleForTest(string name)
    {
        foreach (var layer in _layers)
            if (layer.Name == name) return layer.LogicalScale;
        return 0f;
    }

    public double LayerParallaxForTest(string name)
    {
        foreach (var layer in _layers)
            if (layer.Name == name) return layer.Parallax;
        return 0.0;
    }

    public float LayerTopYForTest(string name)
    {
        foreach (var layer in _layers)
            if (layer.Name == name) return layer.TopY;
        return 0f;
    }

    public float LayerLogicalStartXForTest(string name, double scrollLogical)
    {
        foreach (var layer in _layers)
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

    public void RebuildBackgroundStyleForTest() => RebuildLayers();
}
