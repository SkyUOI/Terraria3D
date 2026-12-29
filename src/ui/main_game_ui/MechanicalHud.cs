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
    private SmartInteractOverlay? _smartInteractOverlay;
    private Control? _blockCrosshairFrame;

    public RulerGridOverlay? RulerGridOverlayNode => _rulerGrid;
    public SmartCursorOverlay? SmartCursorOverlayNode => _smartCursorOverlay;
    public SmartInteractOverlay? SmartInteractOverlayNode => _smartInteractOverlay;
    public bool BlockCrosshairStyleApplied => _blockCrosshairFrame?.Visible == true;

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

    private void EnsureSmartInteractOverlay()
    {
        if (_smartInteractOverlay != null || Player?.MainScene == null) return;
        _smartInteractOverlay = new SmartInteractOverlay { Name = "SmartInteractOverlay" };
        Player.MainScene.AddChild(_smartInteractOverlay);
    }

    private void EnsureBlockCrosshairFrame()
    {
        if (_blockCrosshairFrame != null || Crosshair == null) return;
        var frame = new Control
        {
            Name = "BlockCrosshairFrame",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = Vector2.Zero,
            Size = Crosshair.Size,
        };
        void Bar(string name, Rect2 rect)
        {
            var bar = new ColorRect
            {
                Name = name,
                Color = new Color(1f, 1f, 1f, 0.85f),
                MouseFilter = MouseFilterEnum.Ignore,
                Position = rect.Position,
                Size = rect.Size,
            };
            frame.AddChild(bar);
        }
        float w = Mathf.Max(16f, Crosshair.Size.X);
        float h = Mathf.Max(16f, Crosshair.Size.Y);
        Bar("Top", new Rect2(0f, 0f, w, 2f));
        Bar("Bottom", new Rect2(0f, h - 2f, w, 2f));
        Bar("Left", new Rect2(0f, 0f, 2f, h));
        Bar("Right", new Rect2(w - 2f, 0f, 2f, h));
        frame.Visible = false;
        Crosshair.AddChild(frame);
        _blockCrosshairFrame = frame;
    }

    private bool? _lastBlockCrosshair;

    /// <summary>Toggle the square "block" crosshair style while keeping the classic plus available.</summary>
    public void RefreshCrosshairStyle()
    {
        if (Crosshair == null) return;
        EnsureBlockCrosshairFrame();
        bool block = GameSettings.BlockCrosshair;
        if (_lastBlockCrosshair == block) return;
        _lastBlockCrosshair = block;
        if (_blockCrosshairFrame != null)
            _blockCrosshairFrame.Visible = block;
        foreach (Node child in Crosshair.GetChildren())
        {
            if (child is ColorRect bar && child != _blockCrosshairFrame)
                bar.Visible = !block;
        }
    }

    private void UpdateMechanicalHud(float delta)
    {
        if (Player == null) return;
        EnsureRulerGridOverlay();
        EnsureSmartCursorOverlay();
        EnsureSmartInteractOverlay();
        _rulerGrid?.UpdateGrid(Player);
        _smartCursorOverlay?.UpdateOverlay(Player, delta);
        _smartInteractOverlay?.UpdateOverlay(Player, delta);
        RefreshCrosshairStyle();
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
