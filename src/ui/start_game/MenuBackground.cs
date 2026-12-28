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
        public float LogicalScale;
        public double Parallax;
        public float TopY;
        public int StartXAdjust;
        public bool AnimatedAtlas;
    }

    private readonly List<BackgroundLayer> _layers = new();
    private TextureRect? _skyRect;
    private MenuStarfield? _starfield;
    private StartGame? _startGame;
    private Color _skyTint = Colors.White;
    private double _elapsed;
    private double _scroll;
    private int _animatedFrame;

    public Color CurrentSkyTintForTest => _skyTint;
    public int LayerCountForTest => _layers.Count;
    public Color LayerTintForTest => _skyTint;
    public double LayerScrollForTest => _scroll;
    public int AnimatedForestFrameForTest => _animatedFrame;

    /// <summary>
    /// Vanilla Main.SetBackColor with gameMenu=true and no blood moon/eclipse:
    /// day dawn 0..13500 warms from dark to white, sunset 37800..54000 shifts pink
    /// to dusk, and the title menu night is forced to RGB(35,35,35).
    /// </summary>
    public static Color ComputeMenuSkyColor(bool dayTime, double time)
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
            else if (time > 45900.0)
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
            r = 35;
            g = 35;
            b = 35;
        }
        r = Math.Clamp(r, 0, 255);
        g = Math.Clamp(g, 0, 255);
        b = Math.Clamp(b, 0, 255);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    public Color MenuSkyColorForTest(bool dayTime, double time) =>
        ComputeMenuSkyColor(dayTime, time);

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        TextureRepeat = TextureRepeatEnum.Disabled;

        // The legacy scene children were non-vanilla Parallax2D placeholders.
        foreach (Node child in GetChildren())
        {
            if (child is Parallax2D)
                child.QueueFree();
        }

        BuildVanillaStyle13Layers();
        CallDeferred(nameof(BuildAuthenticSkyAndClouds));
    }

    /// <summary>
    /// Vanilla WorldGen.SetForestBGSet(13) / Main.DrawSurfaceBG_BackMountainsStep1/2 /
    /// Main.DrawSurfaceBG_Forest with gameMenu=true:
    ///   Mountain 7  scale 2.00 parallax 0.15 y=100+180
    ///   Mountain 8  scale 2.00 parallax 0.15 y=230+180, startX-=500
    ///   Forest 343  scale 2.50 parallax 0.40 y=320-300
    ///   Forest 342  scale 2.62 parallax 0.43 y=400-300, startX-=80
    ///   Forest 341  scale 2.68 parallax 0.49 y=480-50, startX-=120, 2x2 animated frame
    /// All scales include vanilla DrawSurfaceBG bgGlobalScaleMultiplier = 2 for gameMenu.
    /// </summary>
    private void BuildVanillaStyle13Layers()
    {
        _layers.Clear();
        Texture2D? forest341 = FirstDayLayers != null && FirstDayLayers.Count > 0
            ? FirstDayLayers[0] : LoadBackgroundTexture(341);
        Texture2D? forest342 = SecondDayLayers != null && SecondDayLayers.Count > 0
            ? SecondDayLayers[0] : LoadBackgroundTexture(342);
        Texture2D? forest343 = ThirdDayLayers != null && ThirdDayLayers.Count > 0
            ? ThirdDayLayers[0] : LoadBackgroundTexture(343);
        Texture2D? mountain7 = BackMountainLayers != null && BackMountainLayers.Count > 0
            ? BackMountainLayers[0] : LoadBackgroundTexture(7);
        Texture2D? mountain8 = BackMountainLayers != null && BackMountainLayers.Count > 1
            ? BackMountainLayers[1] : LoadBackgroundTexture(8);
        AddLayer("Mountain7", mountain7, 2.0f, 0.15, 280f, 0, animatedAtlas: false);
        AddLayer("Mountain8", mountain8, 2.0f, 0.15, 410f, -500, animatedAtlas: false);
        AddLayer("Forest343", forest343, 2.50f, 0.40, 20f, 0, animatedAtlas: false);
        AddLayer("Forest342", forest342, 2.62f, 0.43, 100f, -80, animatedAtlas: false);
        AddLayer("Forest341", forest341, 2.68f, 0.49, 430f, -120, animatedAtlas: true);
    }

    private void AddLayer(string name, Texture2D? texture, float logicalScale, double parallax,
        float topY, int startXAdjust, bool animatedAtlas)
    {
        if (texture == null) return;
        _layers.Add(new BackgroundLayer
        {
            Name = name,
            Texture = texture,
            LogicalScale = logicalScale,
            Parallax = parallax,
            TopY = topY,
            StartXAdjust = startXAdjust,
            AnimatedAtlas = animatedAtlas,
        });
    }

    private static Texture2D? LoadBackgroundTexture(int id)
    {
        string path = $"res://src/ui/start_game/background/Background_{id}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    private void BuildAuthenticSkyAndClouds()
    {
        var startRoot = GetParent<Control>();
        if (startRoot == null) return;
        _startGame = startRoot as StartGame;

        // 1. Authentic Terraria daytime sky gradient placed at index 0 (behind SunPath & surface layers)
        var grad = new Gradient();
        grad.Offsets = [0.0f, 0.52f, 1.0f];
        grad.Colors =
        [
            new Color(0.19f, 0.18f, 0.96f, 1f), // vibrant Terraria zenith blue
            new Color(0.42f, 0.59f, 0.98f, 1f), // mid sky
            new Color(0.68f, 0.84f, 1.00f, 1f), // bright horizon
        ];
        var skyTex = new GradientTexture2D
        {
            Gradient = grad,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f),
            Width = 8,
            Height = 256,
        };
        _skyRect = new TextureRect
        {
            Name = "TerrariaSkyGradient",
            Texture = skyTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _skyRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        startRoot.AddChild(_skyRect);
        startRoot.MoveChild(_skyRect, 0);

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
        if (mainButtons != null)
        {
            mainButtons.AnchorTop = 0.25f;
            mainButtons.AnchorBottom = 0.25f;
            mainButtons.OffsetTop = 0f;
            mainButtons.OffsetBottom = 360f;
            mainButtons.AddThemeConstantOverride("separation", 4);
            foreach (var child in mainButtons.GetChildren())
            {
                if (child is Button b)
                {
                    // Scene-local values take precedence over theme variations.
                    b.RemoveThemeFontSizeOverride("font_size");
                    b.RemoveThemeColorOverride("font_color");
                    b.RemoveThemeColorOverride("font_hover_color");
                    b.RemoveThemeConstantOverride("outline_size");
                    b.RemoveThemeStyleboxOverride("focus");
                    b.ThemeTypeVariation = "MenuAction";
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        // Vanilla Main.DrawMenu: MenuXMovement = 4 per draw (60 Hz) in logical pixels.
        _scroll += 4.0 * 60.0 * delta;
        UpdateSkyState(delta);
        QueueRedraw();
    }

    private void UpdateSkyState(double delta)
    {
        if (_startGame == null) return;
        _skyTint = ComputeMenuSkyColor(_startGame.IsDayTime, _startGame.Time);
        if (_skyRect != null)
            _skyRect.Modulate = _skyTint;
        _starfield?.UpdateSky(delta, _skyTint);
    }

    public override void _Draw()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;

        // Vanilla BackgroundViewMatrix: zoom = max(1, screenW/1920, screenH/1200)
        // and the background SpriteBatch matrix ends up as a pure scale about (0,0).
        float zoom = Mathf.Max(1f, Mathf.Max(view.X / 1920f, view.Y / 1200f));
        Color tint = new(_skyTint.R, _skyTint.G, _skyTint.B, 1f);
        uint counter = (uint)((_elapsed % 3600.0) * 40.0);
        _animatedFrame = (int)((counter / 15u) % 4u);

        foreach (var layer in _layers)
        {
            Texture2D? texture = layer.Texture;
            if (texture == null) continue;

            int frameWidth = layer.AnimatedAtlas ? texture.GetWidth() / 2 : texture.GetWidth();
            int frameHeight = layer.AnimatedAtlas ? texture.GetHeight() / 2 : texture.GetHeight();
            Rect2 source = layer.AnimatedAtlas
                ? new Rect2(
                    (_animatedFrame % 2) * frameWidth,
                    (_animatedFrame / 2) * frameHeight + 2,
                    frameWidth,
                    frameHeight - 4)
                : new Rect2(0, 0, frameWidth, frameHeight);

            int widthScaled = (int)(frameWidth * layer.LogicalScale);
            if (widthScaled <= 0) widthScaled = 1;
            double remainder = Math.IEEERemainder(_scroll * layer.Parallax, widthScaled);
            int startX = (int)(0.0 - remainder - widthScaled / 2);
            startX += layer.StartXAdjust;

            float physicalScale = layer.LogicalScale * zoom;
            float drawWidth = source.Size.X * physicalScale;
            float drawHeight = source.Size.Y * physicalScale;
            float y = layer.TopY * zoom;
            float step = widthScaled * zoom;
            float x = startX * zoom;

            // Vanilla draws bgLoops = screenWidth / bgWidthScaled + 2 copies.
            int loops = (int)(view.X / step) + 3;
            for (int i = 0; i < loops; i++)
            {
                float drawX = x + step * i;
                if (drawX + drawWidth <= 0f) continue;
                if (drawX >= view.X) break;
                DrawTextureRectRegion(texture, new Rect2(drawX, y, drawWidth, drawHeight), source, tint);
            }
        }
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
            int frameWidth = layer.AnimatedAtlas ? layer.Texture.GetWidth() / 2 : layer.Texture.GetWidth();
            int widthScaled = (int)(frameWidth * layer.LogicalScale);
            if (widthScaled <= 0) widthScaled = 1;
            double remainder = Math.IEEERemainder(scrollLogical * layer.Parallax, widthScaled);
            return (float)(0.0 - remainder - widthScaled / 2) + layer.StartXAdjust;
        }
        return 0f;
    }
}
