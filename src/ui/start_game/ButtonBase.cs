using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla Main.DrawMenu menu item rendering (Main.cs:45900-46080):
/// menuItemScale 0.8 at rest rising to 1.0 by +0.02 per 60 Hz update when focused;
/// fill = white -> (255,215,0) blend with alpha 255*(scale*2-1), 4-way black outline
/// offsets ±2 logical px, centered in each 52 logical px row under UIScale.
/// </summary>
public partial class ButtonBase : Button
{
    private const float MenuScaleMin = 0.8f;
    private const float MenuScaleMax = 1.0f;
    private const float MenuScaleStep = 0.02f;
    private const float BaseFontSize = 40f; // calibrated vanilla Death_Text menu glyph size
    private const float BaseOutlineSize = 2.2f;
    private const double TickSeconds = 1.0 / 60.0;

    private float _menuScale = MenuScaleMin;
    private double _tickAccumulator;
    private bool _hovered;
    private bool _menuInteractionEnabled = true;
    private StartGame? _startGame;

    public float MenuScaleForTest => _menuScale;
    public bool IsMenuHoveredForTest => _hovered;

    public override void _Ready()
    {
        base._Ready();
        _startGame = GetParent()?.GetParent() as StartGame;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;

        RemoveThemeFontSizeOverride("font_size");
        RemoveThemeColorOverride("font_color");
        RemoveThemeColorOverride("font_hover_color");
        RemoveThemeConstantOverride("outline_size");
        RemoveThemeStyleboxOverride("focus");
        foreach (string state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());

        MouseEntered += () => _hovered = true;
        MouseExited += () => _hovered = false;
    }

    public override void _Process(double delta)
    {
        if (_startGame != null && _startGame.UIManager != null)
            _menuInteractionEnabled = _startGame.UIManager.CurrentPanel == UIManager.MenuPanel.Main;

        // Mouse hit state mirrors Main.DrawMenu focusMenu checks around the text glyphs.
        Vector2 localMouse = GetLocalMousePosition();
        bool inside = new Rect2(Vector2.Zero, Size).HasPoint(localMouse) && _HasPoint(localMouse);
        _hovered = _menuInteractionEnabled && inside;

        _tickAccumulator += delta;
        while (_tickAccumulator >= TickSeconds)
        {
            _tickAccumulator -= TickSeconds;
            StepMenuScale();
        }
        ApplyVanillaStyling();
    }

    private void StepMenuScale()
    {
        if (_hovered)
        {
            if (_menuScale < MenuScaleMax)
            {
                _menuScale += MenuScaleStep;
                if (_menuScale > MenuScaleMax) _menuScale = MenuScaleMax;
            }
        }
        else if (_menuScale > MenuScaleMin)
        {
            _menuScale -= MenuScaleStep;
            if (_menuScale < MenuScaleMin) _menuScale = MenuScaleMin;
        }
    }

    private void ApplyVanillaStyling()
    {
        Vector2 view = GetViewportRect().Size;
        float ui = StartGame.ComputeUiScale(view);
        int fontSize = Mathf.Max(1, Mathf.RoundToInt(BaseFontSize * ui));
        int outlineSize = Mathf.Max(1, Mathf.RoundToInt(BaseOutlineSize * ui));

        float opacity = Mathf.Clamp(_menuScale * 2f - 1f, 0f, 1f);
        Color menu = _startGame?.MenuColor ?? Colors.White;
        Color baseFill = new((1f + menu.R) * 0.5f, (1f + menu.G) * 0.5f, (1f + menu.B) * 0.5f, 1f);
        Color gold = new(1f, 215f / 255f, 0f, 1f);
        Color fill = _hovered ? baseFill.Lerp(gold, opacity) : baseFill;
        fill.A = opacity;
        Color outline = new(0f, 0f, 0f, opacity);

        AddThemeFontSizeOverride("font_size", fontSize);
        AddThemeConstantOverride("outline_size", outlineSize);
        AddThemeColorOverride("font_color", fill);
        AddThemeColorOverride("font_hover_color", fill);
        AddThemeColorOverride("font_pressed_color", fill);
        AddThemeColorOverride("font_focus_color", fill);
        AddThemeColorOverride("font_hover_pressed_color", fill);
        AddThemeColorOverride("font_outline_color", outline);

        PivotOffset = Size * 0.5f;
        Scale = new Vector2(_menuScale, _menuScale);
    }

    public override bool _HasPoint(Vector2 point)
    {
        if (!_menuInteractionEnabled) return false;
        if (point.Y < 0f || point.Y > Size.Y) return false;
        Font font = GetThemeFont("font");
        int fontSize = GetThemeFontSize("font_size");
        string text = Tr(Text);
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
        float half = width * 0.5f;
        float cx = Size.X * 0.5f;
        return point.X >= cx - half && point.X <= cx + half;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!_menuInteractionEnabled)
        {
            AcceptEvent();
            return;
        }
        base._GuiInput(@event);
    }

    public void AdvanceMenuScaleTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            StepMenuScale();
        ApplyVanillaStyling();
    }

    public void SetMenuHoverForTest(bool hovered)
    {
        _hovered = hovered;
        ApplyVanillaStyling();
    }
}
