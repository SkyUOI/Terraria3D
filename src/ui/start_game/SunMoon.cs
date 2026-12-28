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
    private Sprite2D? _sunOverlay;
    private float _sunModY;
    private float _moonModY;
    private bool _grabbing;
    private float _baseSunY;
    private float _baseMoonY;
    private float _currentScale = 1f;
    private float _currentLogicalX;
    private float _currentLogicalY;
    private float _currentZoom = 1f;

    public bool IsGrabbingForTest => _grabbing;
    public float SunModYForTest => _sunModY;
    public float MoonModYForTest => _moonModY;
    public Vector2 CelestialLogicalPositionForTest => new(_currentLogicalX, _currentLogicalY);

    public override void _Ready()
    {
        // Vanilla DrawSunAndMoon draws in screen space, before DrawBG (trees) and
        // DrawMenu (logo/buttons), so it must stay in the scene's tree order rather
        // than using top_level (which draws above the menu controls).
        TextureFilter = TextureFilterEnum.Nearest;
        _startGame = Owner as StartGame ?? GetParent()?.GetParent()?.GetParent() as StartGame;
        _sunOverlay = new Sprite2D
        {
            Name = "SunOverlay",
            Centered = true,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        AddChild(_sunOverlay);
        ApplyCelestialState();
    }

    public override void _Process(double delta)
    {
        HandleSunMoonGrab();
        ApplyCelestialState();
        _sunModY *= 0.999f;
        _moonModY *= 0.999f;
    }

    /// <summary>Vanilla Main.DrawSunAndMoon title-screen positioning, scale and rotation.</summary>
    public void ApplyCelestialState()
    {
        if (_startGame == null) return;
        Vector2 viewport = GetViewportRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        float zoom = StartGame.ComputeBackgroundZoom(viewport);
        float logicalWidth = viewport.X / zoom;
        _currentZoom = zoom;
        if (_startGame.IsDayTime)
            ApplySun(logicalWidth, _startGame.Time, zoom, _startGame.SunColor);
        else
            ApplyMoon(logicalWidth, _startGame.Time, _startGame.MoonPhase, _startGame.MoonType, zoom, _startGame.MoonColor);
    }

    private void ApplySun(float logicalWidth, double time, float zoom, Color sunColor)
    {
        double fraction = time / StartGame.DayDurationTime;
        double curve = Math.Abs(fraction * 2.0 - 1.0);
        int curveSquared = (int)(curve * curve * 250.0);
        int sunWidth = Sun.GetWidth();
        float x = (int)(fraction * (logicalWidth + sunWidth * 2.0)) - sunWidth;
        float baseY = curveSquared + 180f;
        _baseSunY = baseY;
        float y = baseY + _sunModY;
        float scale = (1.2f - (float)(curve * curve) * 0.4f) * 1.1f;
        float rotation = (float)(fraction * 2.0) - 7.3f;
        if (Texture != Sun || Vframes != 1)
        {
            Vframes = 1;
            Hframes = 1;
            Frame = 0;
            Texture = Sun;
        }
        _currentLogicalX = x;
        _currentLogicalY = y;
        _currentScale = scale;
        GlobalTransform = new Transform2D(rotation, new Vector2(scale * zoom, scale * zoom), 0f, new Vector2(x * zoom, y * zoom));
        _startGame.SetCelestialLogicalPosition(new Vector2(x, y));
        Modulate = Colors.White;
        // Second vanilla pass: new Color(sunColor.R, G, B, B) (alpha = blue channel).
        Color tint = new(sunColor.R, sunColor.G, sunColor.B, sunColor.B);
        if (_sunOverlay != null)
        {
            _sunOverlay.Visible = true;
            _sunOverlay.Texture = Sun;
            _sunOverlay.Modulate = tint;
        }
        Visible = true;
    }

    private void ApplyMoon(float logicalWidth, double time, int moonPhase, int moonType, float zoom, Color moonColor)
    {
        double fraction = time / StartGame.NightDurationTime;
        double curve = Math.Abs(fraction * 2.0 - 1.0);
        int curveSquared = (int)(curve * curve * 250.0);
        int type = Math.Clamp(moonType, 0, Moons.Count - 1);
        Texture2D target = Moons[type];
        int moonWidth = target.GetWidth();
        float x = (int)(fraction * (logicalWidth + moonWidth * 2.0)) - moonWidth;
        float baseY = curveSquared + 180f;
        _baseMoonY = baseY;
        float y = baseY + _moonModY;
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
        _currentLogicalX = x;
        _currentLogicalY = y;
        _currentScale = scale;
        GlobalTransform = new Transform2D(rotation, new Vector2(scale * zoom, scale * zoom), 0f, new Vector2(x * zoom, y * zoom));
        _startGame.SetCelestialLogicalPosition(new Vector2(x, y));
        Modulate = moonColor;
        if (_sunOverlay != null)
            _sunOverlay.Visible = false;
        Visible = true;
    }

    private bool WindowHasPoint(float logicalX, float logicalY, float logicalWidth, float logicalHeight)
    {
        if (_startGame == null) return false;
        Vector2 mousePhysical = GetViewport().GetMousePosition();
        float mouseX = mousePhysical.X / _currentZoom;
        float mouseY = mousePhysical.Y / _currentZoom;
        return mouseX >= logicalX && mouseX <= logicalX + logicalWidth &&
               mouseY >= logicalY && mouseY <= logicalY + logicalHeight;
    }

    /// <summary>Vanilla Main.DrawSunAndMoon mouse grabbing on the title screen.</summary>
    private void HandleSunMoonGrab()
    {
        if (_startGame == null || _startGame.SunManual) return;
        if (_startGame.UIManager == null || _startGame.UIManager.CurrentPanel != UIManager.MenuPanel.Main)
        {
            if (_grabbing)
            {
                _grabbing = false;
                _startGame.GrabbingCelestial = false;
            }
            return;
        }

        bool leftDown = Input.IsMouseButtonPressed(MouseButton.Left);
        if (!leftDown)
        {
            if (_grabbing)
            {
                _grabbing = false;
                _startGame.GrabbingCelestial = false;
            }
            return;
        }

        Vector2 viewport = GetViewportRect().Size;
        float zoom = _currentZoom > 0f ? _currentZoom : StartGame.ComputeBackgroundZoom(viewport);
        float logicalWidth = viewport.X / zoom;
        int width = _startGame.IsDayTime ? Sun.GetWidth() : Moons[Math.Clamp(_startGame.MoonType, 0, Moons.Count - 1)].GetWidth();
        float scale = _currentScale;
        float centerX = _currentLogicalX;
        float centerY = _currentLogicalY;
        float rectX = centerX - width * 0.5f * scale;
        float rectY = centerY - width * 0.5f * scale;
        float rectSize = width * scale;

        if (!_grabbing && !WindowHasPoint(rectX, rectY, rectSize, rectSize))
            return;

        _grabbing = true;
        _startGame.GrabbingCelestial = true;
        Vector2 mousePhysical = GetViewport().GetMousePosition();
        float mouseX = mousePhysical.X / zoom;
        float mouseY = mousePhysical.Y / zoom;

        if (_startGame.IsDayTime)
        {
            double newTime = StartGame.DayDurationTime *
                ((mouseX + width) / (logicalWidth + width * 2.0));
            if (newTime > 53990.0) newTime = 53990.0;
            if (newTime < 10.0) newTime = 10.0;
            _startGame.SetTitleTimeFromGrab(newTime);
            _sunModY = (short)(mouseY - _baseSunY);
        }
        else
        {
            double newTime = StartGame.NightDurationTime *
                ((mouseX + width) / (logicalWidth + width * 2.0));
            if (newTime > 32390.0) newTime = 32390.0;
            if (newTime < 10.0) newTime = 10.0;
            _startGame.SetTitleTimeFromGrab(newTime);
            _moonModY = (short)(mouseY - _baseMoonY);
        }
    }

    /// <summary>
    /// Called from .tscn signal connection: screen_exited -> _on_visible_on_screen_notifier_2d_screen_exited.
    /// Day/night and moon frames are driven by vanilla title time, so visibility toggles are no longer used.
    /// </summary>
    private void _on_visible_on_screen_notifier_2d_screen_exited()
    {
    }
}
