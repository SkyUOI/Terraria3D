using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Rainbow Cursor (item 5075) UI parity: vanilla Main.DrawCursor replaces the configured
/// cursorColor with hslToRgb(GlobalTimeWrappedHourly * 0.25f % 1f, 1f, 0.5f) while
/// LocalPlayer.hasRainbowCursor is true.
/// </summary>
public partial class MainGameUi
{
    private float _rainbowCursorHourly;
    private bool _rainbowCursorShowing;
    private Color _lastRainbowCursorColor;

    public float RainbowCursorHourlyForTest => _rainbowCursorHourly;
    public bool RainbowCursorShowingForTest => _rainbowCursorShowing;
    public Color EffectiveCursorColorForTest =>
        Player?.HasRainbowCursorEffect == true
            ? GameSettings.RainbowCursorColor(_rainbowCursorHourly)
            : GameSettings.CursorColor;
    public Color LastAppliedCursorColorForTest => GameSettings.LastAppliedCursorColorForTest;

    public void AdvanceRainbowCursorForTest(float seconds) => UpdateRainbowCursor(seconds);

    public void ResetRainbowCursorForTest()
    {
        _rainbowCursorHourly = 0f;
        _lastRainbowCursorColor = default;
        _rainbowCursorShowing = false;
        GameSettings.ApplyCursor();
    }

    private void UpdateRainbowCursor(float delta)
    {
        if (Player == null) return;
        _rainbowCursorHourly += Mathf.Max(0f, delta);
        if (_rainbowCursorHourly >= 3600f)
            _rainbowCursorHourly %= 3600f;

        if (Player.HasRainbowCursorEffect)
        {
            Color color = GameSettings.RainbowCursorColor(_rainbowCursorHourly);
            if (!_rainbowCursorShowing || _lastRainbowCursorColor != color)
            {
                GameSettings.ApplyCursor(color);
                _lastRainbowCursorColor = color;
                _rainbowCursorShowing = true;
            }
        }
        else if (_rainbowCursorShowing)
        {
            GameSettings.ApplyCursor();
            _lastRainbowCursorColor = default;
            _rainbowCursorShowing = false;
        }
    }
}
