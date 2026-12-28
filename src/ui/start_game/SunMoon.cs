using System;
using Godot;

namespace Terraria3D.ui.start_game;

public partial class SunMoon : Sprite2D
{
    [Export]
    public Texture2D Sun { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> Moons { get; set; }

    private const int MoonFrames = 8;
    private StartGame? _startGame;

    public override void _Ready()
    {
        // Vanilla DrawSunAndMoon draws in screen space, before DrawBG (trees) and
        // DrawMenu (logo/buttons), so it must stay in the scene's tree order rather
        // than using top_level (which draws above the menu controls).
        _startGame = Owner as StartGame ?? GetParent()?.GetParent()?.GetParent() as StartGame;
        ApplyCelestialState();
    }

    public override void _Process(double delta)
    {
        ApplyCelestialState();
    }

    /// <summary>Vanilla Main.DrawSunAndMoon title-screen positioning, scale and rotation.</summary>
    public void ApplyCelestialState()
    {
        if (_startGame == null) return;
        Vector2 viewport = GetViewportRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        if (_startGame.IsDayTime)
            ApplySun(viewport.X, _startGame.Time);
        else
            ApplyMoon(viewport.X, _startGame.Time, _startGame.MoonPhase, _startGame.MoonType);
    }

    private void ApplySun(float screenWidth, double time)
    {
        double fraction = time / StartGame.DayDurationTime;
        double curve = Math.Abs(fraction * 2.0 - 1.0);
        int curveSquared = (int)(curve * curve * 250.0);
        int sunWidth = Sun.GetWidth();
        float x = (int)(fraction * (screenWidth + sunWidth * 2.0)) - sunWidth;
        float y = curveSquared + 180;
        float scale = (1.2f - (float)(curve * curve) * 0.4f) * 1.1f;
        float rotation = (float)(fraction * 2.0) - 7.3f;
        if (Texture != Sun || Vframes != 1)
        {
            Vframes = 1;
            Hframes = 1;
            Frame = 0;
            Texture = Sun;
        }
        GlobalTransform = new Transform2D(rotation, new Vector2(scale, scale), 0f, new Vector2(x, y));
        Visible = true;
    }

    private void ApplyMoon(float screenWidth, double time, int moonPhase, int moonType)
    {
        double fraction = time / StartGame.NightDurationTime;
        double curve = Math.Abs(fraction * 2.0 - 1.0);
        int curveSquared = (int)(curve * curve * 250.0);
        int type = Math.Clamp(moonType, 0, Moons.Count - 1);
        Texture2D target = Moons[type];
        int moonWidth = target.GetWidth();
        float x = (int)(fraction * (screenWidth + moonWidth * 2.0)) - moonWidth;
        float y = curveSquared + 180;
        float scale = 1.2f - (float)(curve * curve) * 0.4f;
        float rotation = (float)(fraction * 2.0) - 7.3f;
        if (Texture != target)
        {
            Vframes = 1;
            Hframes = 1;
            Frame = 0;
            Texture = target;
        }
        if (Vframes != MoonFrames)
        {
            Vframes = MoonFrames;
            Hframes = 1;
        }
        int frame = Math.Clamp(moonPhase, 0, MoonFrames - 1);
        if (Frame != frame)
            Frame = frame;
        GlobalTransform = new Transform2D(rotation, new Vector2(scale, scale), 0f, new Vector2(x, y));
        Visible = true;
    }

    /// <summary>
    /// Called from .tscn signal connection: screen_exited -> _on_visible_on_screen_notifier_2d_screen_exited.
    /// Day/night and moon frames are driven by vanilla title time, so visibility toggles are no longer used.
    /// </summary>
    private void _on_visible_on_screen_notifier_2d_screen_exited()
    {
    }
}
