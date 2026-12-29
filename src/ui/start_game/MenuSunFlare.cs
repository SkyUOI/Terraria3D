using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// NextHorizonRenderer.DrawSun additive flares drawn after the sun sprite and before surface layers.
/// </summary>
public partial class MenuSunFlare : Control
{
    private Texture2D? _flare1;
    private Texture2D? _flare2;
    private StartGame? _startGame;
    private bool _wasActive;

    public void Configure(StartGame startGame) => _startGame = startGame;

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _startGame ??= GetParent() as StartGame;
        _flare1 = LoadTex("sunflare/flare1");
        _flare2 = LoadTex("sunflare/flare2");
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
        bool active = false;
        if (_startGame.IsDayTime)
        {
            MenuHorizonData.GetVisibilities(true, _startGame.Time,
                out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility);
            active = (sunsetVisibility * celestialVisibility > 0f) || (sunriseVisibility * celestialVisibility > 0f);
        }
        if (active || _wasActive)
        {
            _wasActive = active;
            QueueRedraw();
        }
    }

    private void DrawFlare(Texture2D? tex, Vector2 centerPhysical, float zoom, float scaleFactor, float strength)
    {
        if (tex == null || strength <= 0f) return;
        float s = scaleFactor * zoom;
        DrawSetTransform(centerPhysical, 0f, new Vector2(s, s));
        DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(strength, strength, strength, 1f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    public override void _Draw()
    {
        if (_startGame == null || !_startGame.IsDayTime) return;
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        float zoom = StartGame.ComputeBackgroundZoom(view);
        MenuHorizonData.GetVisibilities(_startGame.IsDayTime, _startGame.Time,
            out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility);
        sunsetVisibility *= celestialVisibility;
        sunriseVisibility *= celestialVisibility;
        if (sunsetVisibility <= 0f && sunriseVisibility <= 0f) return;
        Vector2 center = _startGame.CelestialLogicalPosition * zoom;
        DrawFlare(_flare1, center, zoom, 3f, sunsetVisibility * 0.75f);
        DrawFlare(_flare1, center, zoom, 2f, sunsetVisibility * 0.35f);
        DrawFlare(_flare2, center, zoom, 2f, sunriseVisibility * 0.7f * 0.5f);
        DrawFlare(_flare2, center, zoom, 1.5f, sunriseVisibility * 0.3f * 0.5f);
        DrawFlare(_flare2, center, zoom, 1f, sunriseVisibility * 0.2f * 0.5f);
    }
}
