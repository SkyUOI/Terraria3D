using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Owns the runtime Mechanical Ruler grid overlay and pushes the local
/// player's Mechanical Lens state into the wiring renderer each frame.
/// </summary>
public partial class MainGameUi
{
    private RulerGridOverlay? _rulerGrid;

    public RulerGridOverlay? RulerGridOverlayNode => _rulerGrid;

    private void EnsureRulerGridOverlay()
    {
        if (_rulerGrid != null || Player?.MainScene == null) return;
        _rulerGrid = new RulerGridOverlay { Name = "RulerGridOverlay" };
        Player.MainScene.AddChild(_rulerGrid);
    }

    private void UpdateMechanicalHud(float delta)
    {
        if (Player == null) return;
        EnsureRulerGridOverlay();
        _rulerGrid?.UpdateGrid(Player);
        Player.MainScene?.Wiring?.RefreshWireVision(Player);
    }

    /// <summary>Test/showcase hook: refresh the ruler grid and wire vision immediately.</summary>
    public void RefreshMechanicalHudForTest()
    {
        UpdateMechanicalHud(0f);
    }
}
