using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// NextHorizonRenderer.DrawHorizon sky layer (drawn above Background_0 sky and under stars).
/// </summary>
public partial class MenuHorizon : Control
{
    private static readonly (Color Color, int AlphaIndex, int SetIndex, int[] TextureIds)[] BackgroundDrawers =
    {
        (MenuHorizonData.C(116, 191, 255), 0, 0, new[] { 176 }),
        (MenuHorizonData.C(157, 192, 255), 0, 0, new[] { 179 }),
        (MenuHorizonData.C(116, 191, 255), 10, 1, new[] { 176 }),
        (MenuHorizonData.C(157, 192, 255), 10, 1, new[] { 179 }),
        (MenuHorizonData.C(116, 191, 255), 11, 2, new[] { 176 }),
        (MenuHorizonData.C(157, 192, 255), 11, 2, new[] { 179 }),
        (MenuHorizonData.C(116, 191, 255), 12, 3, new[] { 176 }),
        (MenuHorizonData.C(157, 192, 255), 12, 3, new[] { 179 }),
        (MenuHorizonData.C(184, 211, 245), 2, -1, new[] { 248 }),
        (MenuHorizonData.C(169, 241, 255), 7, -2, new[] { 263, 268, 269 }),
        (MenuHorizonData.C(220, 255, 109), 3, -3, new[] { 59 }),
        (MenuHorizonData.C(141, 232, 131), 3, -3, new[] { 284 }),
        (MenuHorizonData.C(157, 192, 255), 4, -4, new[] { 283 }),
    };

    private readonly Texture2D?[] _sunriseTextures = new Texture2D?[4];
    private readonly Texture2D?[] _sunsetTextures = new Texture2D?[4];
    private Texture2D? _gradientDither;
    private StartGame? _startGame;
    private MenuBackground? _background;
    private int _lastDrawerCount;

    public int BackgroundDrawerCountForTest => BackgroundDrawers.Length;
    public int LastDrawnDrawerCountForTest => _lastDrawerCount;
    public string SunriseTexturePathForTest(int index) =>
        index >= 0 && index < 4 ? _sunriseTextures[index]?.ResourcePath ?? string.Empty : string.Empty;
    public string SunsetTexturePathForTest(int index) =>
        index >= 0 && index < 4 ? _sunsetTextures[index]?.ResourcePath ?? string.Empty : string.Empty;
    public bool GradientDitherLoadedForTest => _gradientDither != null;

    public void Configure(StartGame startGame, MenuBackground background)
    {
        _startGame = startGame;
        _background = background;
    }

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
        _startGame ??= GetParent() as StartGame;
        LoadTextures();
    }

    private static readonly System.Collections.Generic.Dictionary<string, Texture2D?> TextureCache = new();

    public static Texture2D? LoadHorizonTexture(string relative)
    {
        if (TextureCache.TryGetValue(relative, out var cached)) return cached;
        string path = $"res://src/ui/start_game/horizon/{relative}.png";
        Texture2D? tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        TextureCache[relative] = tex;
        return tex;
    }

    private static Texture2D? LoadTex(string relative) => LoadHorizonTexture(relative);

    private void LoadTextures()
    {
        string[] sunrise = { "sunrise/Sunrise_Blue", "sunrise/Sunrise_Violet", "sunrise/Sunrise_Yellow", "sunrise/Sunrise_Aluminum" };
        string[] sunset = { "sunset/Sunset_Blue", "sunset/Sunset_Dark", "sunset/Sunset_Pink", "sunset/Sunset_Red" };
        for (int i = 0; i < 4; i++)
        {
            _sunriseTextures[i] ??= LoadTex(sunrise[i]);
            _sunsetTextures[i] ??= LoadTex(sunset[i]);
        }
        _gradientDither ??= LoadTex("sunflare/colorgradientdither");
    }

    public override void _Process(double delta)
    {
        if (Visible && IsVisibleInTree())
            QueueRedraw();
    }

    private Rect2 GetGradientRect(Vector2 view, float zoom)
    {
        // worldSurface = 0, screenPosition.Y = -logicalH on the title screen =>
        // y = max(0, val) - 400 = -400 in logical coordinates, scaled by BackgroundZoom.
        return new Rect2(0f, -400f * zoom, view.X, view.Y + 400f * zoom);
    }

    private bool ShouldDrawForTextures(int setIndex, int[] textureIds)
    {
        if (_startGame == null) return false;
        if (setIndex >= 0 && setIndex < 4)
        {
            int style = setIndex switch
            {
                0 => _startGame.TitleForestStyle,
                1 => _startGame.TreeBG2,
                2 => _startGame.TreeBG3,
                _ => _startGame.TreeBG4,
            };
            int[] trees = StartGame.GetForestBGSet(style).Trees;
            foreach (int id in textureIds)
                foreach (int tree in trees)
                    if (id == tree) return true;
            return false;
        }
        // Other biome sets are not activated on the title screen gameMenu bgStyle 0/1.
        return false;
    }

    private void DrawBackgroundDrawers(CanvasItem canvas, Rect2 gradientRect, Color skyColor)
    {
        _lastDrawerCount = 0;
        if (_startGame == null || _background == null || _gradientDither == null) return;
        for (int i = 0; i < BackgroundDrawers.Length; i++)
        {
            var drawer = BackgroundDrawers[i];
            float weight = _background.GetFrontAlphaForDrawerForTest(drawer.AlphaIndex);
            if (weight <= 0f) continue;
            if (!ShouldDrawForTextures(drawer.SetIndex, drawer.TextureIds)) continue;
            Color c = drawer.Color * skyColor * weight;
            c.A = weight;
            canvas.DrawTextureRectRegion(_gradientDither, gradientRect,
                new Rect2(0, 0, _gradientDither.GetWidth(), _gradientDither.GetHeight()), c);
            _lastDrawerCount++;
        }
    }

    public override void _Draw()
    {
        if (_startGame == null) return;
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        float zoom = StartGame.ComputeBackgroundZoom(view);
        Rect2 gradientRect = GetGradientRect(view, zoom);

        DrawBackgroundDrawers(this, gradientRect, _startGame.SkyTint);

        MenuHorizonData.GetVisibilities(_startGame.IsDayTime, _startGame.Time,
            out float sunsetVisibility, out float sunriseVisibility, out _);
        int idx = MenuHorizonData.HorizonPhase(_startGame.IsDayTime, _startGame.Time, _startGame.MoonPhase);
        if (sunriseVisibility != 0f && _sunriseTextures[idx % 4] is { } sunriseTex)
            DrawTextureRectRegion(sunriseTex, gradientRect,
                new Rect2(0, 0, sunriseTex.GetWidth(), sunriseTex.GetHeight()),
                new Color(1f, 1f, 1f, sunriseVisibility));
        if (sunsetVisibility != 0f && _sunsetTextures[idx % 4] is { } sunsetTex)
            DrawTextureRectRegion(sunsetTex, gradientRect,
                new Rect2(0, 0, sunsetTex.GetWidth(), sunsetTex.GetHeight()),
                new Color(1f, 1f, 1f, sunsetVisibility));
    }

    /// <summary>
    /// NextHorizonRenderer.DrawSurfaceLayer(layerIndex). In 1.4.5.8 only layer 3 draws:
    /// colorgradient.png flipped for sunrise then normal for sunset at 0.6 visibility.
    /// </summary>
    public static void DrawSurfaceLayerOverlay(CanvasItem canvas, StartGame start, MenuBackground background, int layerIndex)
    {
        if (layerIndex != 3) return;
        Vector2 view = canvas.GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        float zoom = StartGame.ComputeBackgroundZoom(view);
        Rect2 gradientRect = new(0f, -400f * zoom, view.X, view.Y + 400f * zoom);
        MenuHorizonData.GetVisibilities(start.IsDayTime, start.Time,
            out float sunsetVisibility, out float sunriseVisibility, out _);
        if (sunsetVisibility <= 0f && sunriseVisibility <= 0f) return;
        Texture2D? tex = LoadTex("sunflare/colorgradient");
        if (tex == null) return;
        int idx = MenuHorizonData.HorizonPhase(start.IsDayTime, start.Time, start.MoonPhase);
        Color sunrise = MenuHorizonData.SunriseGradient(idx)[0];
        Color sunset = MenuHorizonData.SunsetGradient(idx)[0];
        const float num2 = 0.6f;
        float num = 1f; // layerIndex 3 -> 1f
        Rect2 source = new(0, 0, tex.GetWidth(), tex.GetHeight());
        if (sunriseVisibility > 0f)
        {
            Color c = new(sunrise.R, sunrise.G, sunrise.B, num * sunriseVisibility * num2);
            canvas.DrawSetTransform(new Vector2(view.X, 0f), 0f, new Vector2(-1f, 1f));
            canvas.DrawTextureRectRegion(tex, new Rect2(0f, gradientRect.Position.Y, view.X, gradientRect.Size.Y), source, c);
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        if (sunsetVisibility > 0f)
        {
            Color c = new(sunset.R, sunset.G, sunset.B, num * sunsetVisibility * num2);
            canvas.DrawTextureRectRegion(tex, gradientRect, source, c);
        }
    }
}
