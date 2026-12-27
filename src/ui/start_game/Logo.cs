using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla Main.DrawMenu logo animation (Main.cs:42942-42987): a 60 Hz pulse whose
/// scale accelerates between 1.0 and 1.35 and whose rotation oscillates within ±0.08
/// radians, drawn centered at (screenWidth / 2, 100). Small viewports keep the
/// project's fit factor so the logo never covers the first menu entry.
/// </summary>
public partial class Logo : Sprite2D
{
    private const double TickSeconds = 1.0 / 60.0;
    private const float RotationStep = 4e-6f;
    private const float RotationSpeedStep = 1f;
    private const float RotationSpeedMax = 20f;
    private const float RotationLimit = 0.08f;
    private const float ScaleStep = 9e-6f;
    private const float ScaleSpeedStep = 1f;
    private const float ScaleSpeedMax = 50f;
    private const float ScaleMin = 1f;
    private const float ScaleMax = 1.35f;

    private Vector2 _originalScale;
    private float _originalRotation;
    private float _rotation;
    private float _rotationDirection;
    private float _rotationSpeed;
    private float _scale;
    private float _scaleDirection;
    private float _scaleSpeed;
    private double _tickAccumulator;
    private bool _pausedForTest;

    public float LogoScaleForTest => _scale;
    public float LogoRotationForTest => _rotation;
    public float LogoRotationSpeedForTest => _rotationSpeed;
    public float LogoScaleSpeedForTest => _scaleSpeed;

    public override void _Ready()
    {
        _originalScale = Scale;
        _originalRotation = Rotation;
        ResetAnimationForTest();
    }

    public override void _Process(double delta)
    {
        if (_pausedForTest) return;
        _tickAccumulator += delta;
        while (_tickAccumulator >= TickSeconds)
        {
            _tickAccumulator -= TickSeconds;
            StepAnimation();
        }
        ApplyLogoTransform();
    }

    private void StepAnimation()
    {
        // Main.cs:42967-42987 ordered exactly as the vanilla update.
        _rotation += _rotationSpeed * RotationStep;
        if (_rotation > RotationLimit)
            _rotationDirection = -1f;
        else if (_rotation < -RotationLimit)
            _rotationDirection = 1f;
        if (_rotationSpeed < RotationSpeedMax && _rotationDirection == 1f)
            _rotationSpeed += RotationSpeedStep;
        else if (_rotationSpeed > -RotationSpeedMax && _rotationDirection == -1f)
            _rotationSpeed -= RotationSpeedStep;

        _scale += _scaleSpeed * ScaleStep;
        if (_scale > ScaleMax)
            _scaleDirection = -1f;
        else if (_scale < ScaleMin)
            _scaleDirection = 1f;
        if (_scaleSpeed < ScaleSpeedMax && _scaleDirection == 1f)
            _scaleSpeed += ScaleSpeedStep;
        else if (_scaleSpeed > -ScaleSpeedMax && _scaleDirection == -1f)
            _scaleSpeed -= ScaleSpeedStep;
    }

    private void ApplyLogoTransform()
    {
        var view = GetViewportRect().Size;
        // Keep the full animated silhouette above the first entry at 25.8% height.
        float fit = Mathf.Min(1f, Mathf.Min(view.Y / 900f, view.X / 720f));
        GlobalPosition = new Vector2(view.X * 0.5f, 100f * fit).Round();
        Scale = _originalScale * (fit * _scale);
        Rotation = _originalRotation + _rotation;
    }

    /// <summary>Reset to vanilla Main field defaults (logoScale=1, scaleDirection=1, scaleSpeed=1, rotation=0, rotationDirection=-1, rotationSpeed=1).</summary>
    public void ResetAnimationForTest()
    {
        _rotation = 0f;
        _rotationDirection = -1f;
        _rotationSpeed = 1f;
        _scale = ScaleMin;
        _scaleDirection = 1f;
        _scaleSpeed = 1f;
        _tickAccumulator = 0d;
        ApplyLogoTransform();
    }

    public void AdvanceTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            StepAnimation();
        ApplyLogoTransform();
    }

    public void SetAnimationPausedForTest(bool paused) => _pausedForTest = paused;
}
