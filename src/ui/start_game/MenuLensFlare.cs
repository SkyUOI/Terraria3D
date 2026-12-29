using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// NextHorizonRenderer.DrawLensFlare + LensFlareElement additive additive flare chain.
/// Drawn after the surface background and before the title UI, exactly like Main.cs.
/// </summary>
public partial class MenuLensFlare : Control
{
    private readonly struct FlareElement
    {
        public readonly Texture2D? Texture;
        public readonly int RepeatTimes;
        public readonly float ScaleStart;
        public readonly float ScaleOverIndex;
        public readonly float DistanceStart;
        public readonly float DistanceAlongIndex;
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float IntensityOverIndex;
        public readonly float Rotation;

        public FlareElement(Texture2D? texture, int repeatTimes, float scaleStart, float scaleOverIndex,
            float distanceStart, float distanceAlongIndex, Color color, float intensityOverIndex = 0f,
            float rotation = 0f)
        {
            Texture = texture;
            RepeatTimes = repeatTimes;
            ScaleStart = scaleStart;
            ScaleOverIndex = scaleOverIndex;
            DistanceStart = distanceStart;
            DistanceAlongIndex = distanceAlongIndex;
            R = color.R;
            G = color.G;
            B = color.B;
            IntensityOverIndex = intensityOverIndex;
            Rotation = rotation;
        }
    }

    private Texture2D? _pointBlurry;
    private Texture2D? _pointSharp;
    private Texture2D? _bokeh;
    private Texture2D? _spectra;
    private StartGame? _startGame;
    private MenuBackground? _background;
    private int _drawnElements;
    private bool _wasActive;
    private FlareElement[] _sunriseFlare = Array.Empty<FlareElement>();
    private FlareElement[] _sunsetFlare = Array.Empty<FlareElement>();

    public int LastDrawnElementCountForTest => _drawnElements;
    public bool TexturesLoadedForTest => _pointBlurry != null && _pointSharp != null && _bokeh != null && _spectra != null;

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
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _startGame ??= GetParent() as StartGame;
        _pointBlurry = LoadTex("sunflare/PointBlurry");
        _pointSharp = LoadTex("sunflare/PointSharp");
        _bokeh = LoadTex("sunflare/Flare1");
        _spectra = LoadTex("sunflare/Flare2");

        Color sunsetBase = MenuHorizonData.C(43, 32, 0) * (1f / 2.125f);
        Color sunriseBase = MenuHorizonData.C(0, 32, 43) * (1f / 2.125f);
        _sunriseFlare = new[]
        {
            new FlareElement(_pointSharp, 3, 0.3f, -0.04f, 0.33f, 0.05f, sunriseBase, -0.125f, 0f),
            new FlareElement(_pointSharp, 3, 0.3f, 0.04f, 0.03f, 0.05f, sunriseBase, -0.125f, 0f),
            new FlareElement(_pointBlurry, 1, 0.3f, 0f, 0.41f, 0f, MenuHorizonData.C(65, 0, 255) * (1f / 8.5f), 0f, 0f),
            new FlareElement(_bokeh, 1, 0.3f, 0f, 0.525f, 0f, Colors.White * (8f / 51f), 0f, 0.01f),
            new FlareElement(_bokeh, 6, 0.24f, -0.04f, 0.225f, 0.04f, Colors.White * (4f / 51f), 0f, 0f),
            new FlareElement(_pointBlurry, 1, 1f, 0f, 0.6f, 0f, MenuHorizonData.C(0, 157, 255) * (8f / 51f), 0f, 0f),
            new FlareElement(_spectra, 1, 0.38f, 0f, 0.65f, 0f, Colors.White * (2f / 51f), 0f, Mathf.Pi),
        };
        _sunsetFlare = new[]
        {
            new FlareElement(_pointBlurry, 3, 0.3f, -0.04f, 0.33f, 0.05f, sunsetBase, -0.125f, 0f),
            new FlareElement(_pointSharp, 3, 0.3f, 0.04f, 0.03f, 0.05f, sunsetBase, -0.125f, 0f),
            new FlareElement(_pointBlurry, 1, 0.3f, 0f, 0.41f, 0f, MenuHorizonData.C(255, 0, 65) * (1f / 8.5f), 0f, 0f),
            new FlareElement(_bokeh, 1, 0.3f, 0f, 0.475f, 0f, Colors.White * (8f / 51f), 0f, 0f),
            new FlareElement(_bokeh, 6, 0.24f, -0.04f, 0.225f, 0.04f, Colors.White * (4f / 51f), 0f, 0f),
            new FlareElement(_pointBlurry, 1, 1f, 0f, 0.6f, 0f, MenuHorizonData.C(255, 157, 0) * (8f / 51f), 0f, 0f),
            new FlareElement(_spectra, 1, 0.4f, 0f, 0.65f, 0f, Colors.White * (2f / 51f), 0f, Mathf.Pi),
        };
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

    public override void _Process(double delta)
    {
        if (!Visible || !IsVisibleInTree() || _startGame == null) return;
        MenuHorizonData.GetVisibilities(_startGame.IsDayTime, _startGame.Time,
            out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility);
        bool active = AdjustIntensity(sunriseVisibility, celestialVisibility) > 0.01f ||
                      AdjustIntensity(sunsetVisibility, celestialVisibility) > 0.01f;
        if (active || _wasActive)
        {
            _wasActive = active;
            QueueRedraw();
        }
    }

    /// <summary>NextHorizonRenderer.AdjustIntensity (title sunScorchCounter = 0).</summary>
    public static float AdjustIntensity(float temporalIntensity, float celestialVisibility)
    {
        float num = temporalIntensity * celestialVisibility;
        num *= num * num;
        return num;
    }

    public float CurrentSunVisibilityForTest()
    {
        if (_startGame == null) return 0f;
        return _background?.SampleSunVisibility(_startGame.CelestialLogicalPosition, 64f) ?? 1f;
    }

    private void DrawElement(CanvasItem canvas, in FlareElement element, Vector2 sunPhysical,
        Vector2 centerPhysical, Vector2 sunLogical, Vector2 centerLogical, float zoom,
        float intensity, float screenPosY)
    {
        if (element.Texture == null || intensity <= 0f) return;
        float baseRot = (centerLogical - sunLogical).Angle();
        for (int i = 0; i < element.RepeatTimes; i++)
        {
            float scale = element.ScaleStart + element.ScaleOverIndex * i;
            float colorScale = (1f + element.IntensityOverIndex * i) * intensity;
            if (colorScale <= 0f) continue;
            float dist = element.DistanceStart + element.DistanceAlongIndex * i;
            dist %= 1f;
            Vector2 posLogical = sunLogical.Lerp(centerLogical, dist * 2f);
            Vector2 posPhysical = posLogical * zoom;
            float rot = baseRot + element.Rotation;
            if (element.Rotation == 0f)
                rot += screenPosY * 0.001f;
            Color color = new(
                Mathf.Clamp(element.R * colorScale, 0f, 1f),
                Mathf.Clamp(element.G * colorScale, 0f, 1f),
                Mathf.Clamp(element.B * colorScale, 0f, 1f), 1f);
            float physicalScale = scale * zoom;
            canvas.DrawSetTransform(posPhysical, rot, new Vector2(physicalScale, physicalScale));
            canvas.DrawTexture(element.Texture, -element.Texture.GetSize() * 0.5f, color);
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            _drawnElements++;
        }
    }

    public override void _Draw()
    {
        _drawnElements = 0;
        if (_startGame == null) return;
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        MenuHorizonData.GetVisibilities(_startGame.IsDayTime, _startGame.Time,
            out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility);
        float sunriseIntensity = AdjustIntensity(sunriseVisibility, celestialVisibility);
        float sunsetIntensity = AdjustIntensity(sunsetVisibility, celestialVisibility);
        if (sunriseIntensity <= 0.01f && sunsetIntensity <= 0.01f) return;

        float zoom = StartGame.ComputeBackgroundZoom(view);
        Vector2 logicalSize = view / zoom;
        Vector2 sunLogical = _startGame.CelestialLogicalPosition;
        Vector2 centerLogical = logicalSize * 0.5f;
        Vector2 sunPhysical = sunLogical * zoom;
        Vector2 centerPhysical = centerLogical * zoom;

        float sunVisibility = _background?.SampleSunVisibility(sunLogical, 64f) ?? 1f;
        if (sunVisibility <= 0f) return;
        sunriseIntensity *= sunVisibility;
        sunsetIntensity *= sunVisibility;

        // PostDrawMenu leaves Main.screenPosition.Y = -physical screenHeight before DrawLensFlare.
        float screenPosY = -view.Y;

        if (sunriseIntensity > 0.01f)
        {
            for (int i = 0; i < _sunriseFlare.Length; i++)
                DrawElement(this, _sunriseFlare[i], sunPhysical, centerPhysical, sunLogical, centerLogical, zoom,
                    sunriseIntensity, screenPosY);
        }

        if (sunsetIntensity > 0.01f)
        {
            for (int i = 0; i < _sunsetFlare.Length; i++)
                DrawElement(this, _sunsetFlare[i], sunPhysical, centerPhysical, sunLogical, centerLogical, zoom,
                    sunsetIntensity, screenPosY);
        }
    }
}
