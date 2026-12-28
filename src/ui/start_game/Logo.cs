using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla Main.DrawMenu logo (Main.cs:42942-42987, 42990-43005):
/// 60 Hz scale pulse 1.0..1.35, rotation oscillation ±0.08 rad around (screenWidth/2, 100)
/// under UIScale, day Logo.png (LogoA) / night Logo2.png (LogoB) 2-step crossfade,
/// and old Logo3/Logo4 pair while grabbing the sun or moon.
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
    private int _logoA = 255;
    private int _logoB;
    private StartGame? _startGame;
    private Sprite2D? _dayLayer;
    private Sprite2D? _nightLayer;
    private Texture2D? _logoDay;
    private Texture2D? _logoNight;
    private Texture2D? _logoOldDay;
    private Texture2D? _logoOldNight;

    public float LogoScaleForTest => _scale;
    public float LogoRotationForTest => _rotation;
    public float LogoRotationSpeedForTest => _rotationSpeed;
    public float LogoScaleSpeedForTest => _scaleSpeed;
    public int LogoAForTest => _logoA;
    public int LogoBForTest => _logoB;
    public string DayTexturePathForTest => _dayLayer?.Texture?.ResourcePath ?? string.Empty;
    public string NightTexturePathForTest => _nightLayer?.Texture?.ResourcePath ?? string.Empty;

    public override void _Ready()
    {
        _originalScale = Scale;
        _originalRotation = Rotation;
        _startGame = GetParent()?.GetParent() as StartGame;
        _logoDay = Texture ?? LoadLogo("Logo");
        _logoNight = LoadLogo("Logo2");
        _logoOldDay = LoadLogo("Logo3");
        _logoOldNight = LoadLogo("Logo4");

        // Render through two child sprites so day/night crossfade matches vanilla's
        // Logo.png (LogoA) + Logo2.png (LogoB) double draw.
        Texture = null;
        _dayLayer = new Sprite2D
        {
            Name = "DayLayer",
            Texture = _logoDay,
            Centered = true,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        _nightLayer = new Sprite2D
        {
            Name = "NightLayer",
            Texture = _logoNight,
            Centered = true,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        AddChild(_dayLayer);
        AddChild(_nightLayer);

        ResetAnimationForTest();
    }

    private static Texture2D? LoadLogo(string name)
    {
        string path = $"res://src/ui/start_game/logo/{name}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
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

        // Main.cs:43002-43018: LogoA/LogoB crossfade after drawing the logo.
        bool day = _startGame?.IsDayTime ?? true;
        if (day)
        {
            _logoA += 2;
            if (_logoA > 255) _logoA = 255;
            _logoB--;
            if (_logoB < 0) _logoB = 0;
        }
        else
        {
            _logoB += 2;
            if (_logoB > 255) _logoB = 255;
            _logoA--;
            if (_logoA < 0) _logoA = 0;
        }
    }

    private void ApplyLogoTransform()
    {
        var view = GetViewportRect().Size;
        float ui = StartGame.ComputeUiScale(view);
        // Vanilla draws the logo at logical (screenWidth/2, 100) under UIScaleMatrix.
        GlobalPosition = new Vector2(view.X * 0.5f, 100f * ui);
        Scale = _originalScale * (_scale * ui);
        Rotation = _originalRotation + _rotation;

        bool grabbing = _startGame?.GrabbingCelestial ?? false;
        if (_dayLayer != null && _nightLayer != null)
        {
            _dayLayer.Texture = grabbing ? _logoOldDay : _logoDay;
            _nightLayer.Texture = grabbing ? _logoOldNight : _logoNight;
            Color menuColor = _startGame?.MenuColor ?? Colors.White;
            // Main.DrawMenu color2/color3: menu color * LogoA/LogoB.
            _dayLayer.Modulate = new Color(
                menuColor.R, menuColor.G, menuColor.B, _logoA / 255f);
            _nightLayer.Modulate = new Color(
                menuColor.R, menuColor.G, menuColor.B, _logoB / 255f);
        }
    }

    /// <summary>Reset to vanilla Main field defaults (scale=1, direction=1, speed=1, rotation=0, LogoA=255, LogoB=0).</summary>
    public void ResetAnimationForTest()
    {
        _rotation = 0f;
        _rotationDirection = -1f;
        _rotationSpeed = 1f;
        _scale = ScaleMin;
        _scaleDirection = 1f;
        _scaleSpeed = 1f;
        _tickAccumulator = 0d;
        _logoA = 255;
        _logoB = 0;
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
