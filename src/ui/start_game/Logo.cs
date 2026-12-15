using Godot;

namespace Terraria3D.ui.start_game;

public partial class Logo : Sprite2D
{
    private Vector2 _originalScale;
    private float _originalRotation;
    private float _elapsed;
    private float _direction;

    public override void _Ready()
    {
        _originalScale = Scale;
        _originalRotation = Rotation;
        _direction = GD.Randi() % 2 == 0 ? 1 : -1;
        _Process(0);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        var view = GetViewportRect().Size;
        // Keep the full animated silhouette above the first entry at 25.8% height.
        float fit = Mathf.Min(1, Mathf.Min(view.Y / 900f, view.X / 720f));
        GlobalPosition = new Vector2(view.X * 0.5f, 100 * fit).Round();
        Scale = _originalScale * fit * (1.06f - 0.06f * Mathf.Cos(_elapsed * Mathf.Tau / 25));
        Rotation = _originalRotation + _direction * Mathf.DegToRad(4) * Mathf.Sin(_elapsed * Mathf.Tau / 68);
    }
}
