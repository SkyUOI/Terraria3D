using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Owns the runtime Mechanical Ruler grid overlay and pushes the local
/// player's Mechanical Lens state into the wiring renderer each frame.
/// </summary>
public partial class MainGameUi
{
    private RulerGridOverlay? _rulerGrid;
    private SmartCursorOverlay? _smartCursorOverlay;

    public RulerGridOverlay? RulerGridOverlayNode => _rulerGrid;
    public SmartCursorOverlay? SmartCursorOverlayNode => _smartCursorOverlay;

    private void EnsureRulerGridOverlay()
    {
        if (_rulerGrid != null || Player?.MainScene == null) return;
        _rulerGrid = new RulerGridOverlay { Name = "RulerGridOverlay" };
        Player.MainScene.AddChild(_rulerGrid);
    }

    private void EnsureSmartCursorOverlay()
    {
        if (_smartCursorOverlay != null || Player?.MainScene == null) return;
        _smartCursorOverlay = new SmartCursorOverlay { Name = "SmartCursorOverlay" };
        Player.MainScene.AddChild(_smartCursorOverlay);
    }

    private void UpdateMechanicalHud(float delta)
    {
        if (Player == null) return;
        EnsureRulerGridOverlay();
        EnsureSmartCursorOverlay();
        _rulerGrid?.UpdateGrid(Player);
        _smartCursorOverlay?.UpdateOverlay(Player, delta);
        if (Crosshair != null)
        {
            // Golden crosshair tint indicates Smart Cursor mode is active (vanilla Main.SmartCursorIsUsed).
            Crosshair.Modulate = Player.SmartCursorWanted
                ? new Color(1.0f, 0.92f, 0.25f, 1.0f)
                : Colors.White;
        }
        Player.MainScene?.Wiring?.RefreshWireVision(Player);
    }

    /// <summary>Test/showcase hook: refresh the ruler grid and wire vision immediately.</summary>
    public void RefreshMechanicalHudForTest()
    {
        UpdateMechanicalHud(0f);
    }
}
