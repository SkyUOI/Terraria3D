using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla Star.SpawnStars / Main.DrawStarsInBackground title-screen star field.
/// 200..400 stars are placed in the vanilla 1920x1200 star arena, then mapped to the
/// current viewport; brightness follows (255 - skyColor - 100) * twinkle * 1.4.
/// </summary>
public partial class MenuStarfield : Control
{
    private struct StarState
    {
        public Vector2 Position;
        public float Scale;
        public float Rotation;
        public int Type;
        public float Twinkle;
        public float TwinkleSpeed;
        public float RotationSpeed;
    }

    private const float ArenaWidth = 1920f;
    private const float ArenaHeight = 1200f;

    private StarState[] _stars = Array.Empty<StarState>();
    private Texture2D?[] _textures = Array.Empty<Texture2D?>();
    private int _skyR = 255;
    private int _skyG = 255;
    private int _skyB = 255;
    private bool _active;

    public int StarCountForTest => _stars.Length;
    public bool IsActiveForTest => _active;
    public bool StarsVisibleForTest => Visible;
    public float VisualScale { get; set; } = 1f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        _textures = new Texture2D?[4];
        for (int i = 0; i < _textures.Length; i++)
            _textures[i] = LocalAssets.Image($"Star_{i}");
        BuildStars(null);
        UpdateSky(0.0, Colors.White);
    }

    public void RegenerateStarsForTest(int seed)
    {
        BuildStars((ulong)seed);
        QueueRedraw();
    }

    private void BuildStars(ulong? seed)
    {
        var rng = new RandomNumberGenerator();
        if (seed.HasValue)
            rng.Seed = seed.Value;
        else
            rng.Randomize();
        int count = rng.RandiRange(200, 399);
        _stars = new StarState[count];
        for (int i = 0; i < count; i++)
        {
            var star = new StarState
            {
                Position = new Vector2(rng.RandiRange(0, 1920), rng.RandiRange(0, 1200)),
                Rotation = rng.RandiRange(0, 627) * 0.01f,
                Scale = rng.RandiRange(70, 129) * 0.006f,
                Type = rng.RandiRange(0, 3),
                Twinkle = rng.RandiRange(60, 100) * 0.01f,
                TwinkleSpeed = rng.RandiRange(30, 109) * 0.0001f,
                RotationSpeed = rng.RandiRange(5, 49) * 0.0001f,
            };
            if (rng.RandiRange(0, 1) == 0)
                star.TwinkleSpeed *= -1f;
            if (rng.RandiRange(0, 1) == 0)
                star.RotationSpeed *= -1f;
            if (rng.RandiRange(0, 39) == 0)
            {
                star.Scale *= 2f;
                star.TwinkleSpeed /= 2f;
                star.RotationSpeed /= 2f;
            }
            _stars[i] = star;
        }
    }

    public void UpdateSky(double delta, Color skyTint)
    {
        _skyR = Math.Clamp(Mathf.RoundToInt(skyTint.R * 255f), 0, 255);
        _skyG = Math.Clamp(Mathf.RoundToInt(skyTint.G * 255f), 0, 255);
        _skyB = Math.Clamp(Mathf.RoundToInt(skyTint.B * 255f), 0, 255);
        _active = 255 - _skyR - 25 > 0;
        Visible = _active;
        if (!_active) return;
        float ticks = (float)delta * 60f;
        for (int i = 0; i < _stars.Length; i++)
        {
            StarState star = _stars[i];
            star.Twinkle += star.TwinkleSpeed * ticks;
            if (star.Twinkle > 1f)
            {
                star.Twinkle = 1f;
                star.TwinkleSpeed *= -1f;
            }
            else if (star.Twinkle < 0.6f)
            {
                star.Twinkle = 0.6f;
                star.TwinkleSpeed *= -1f;
            }
            star.Rotation += star.RotationSpeed * ticks;
            if (star.Rotation > MathF.Tau)
                star.Rotation -= MathF.Tau;
            else if (star.Rotation < 0f)
                star.Rotation += MathF.Tau;
            _stars[i] = star;
        }
        QueueRedraw();
    }

    public Vector2 StarNormalizedPositionForTest(int index) => new(
        _stars[index].Position.X / ArenaWidth, _stars[index].Position.Y / ArenaHeight);

    public int StarTypeForTest(int index) => _stars[index].Type;
    public float StarScaleForTest(int index) => _stars[index].Scale;
    public float StarRotationForTest(int index) => _stars[index].Rotation;
    public float StarTwinkleForTest(int index) => _stars[index].Twinkle;
    public float StarRotationSpeedForTest(int index) => _stars[index].RotationSpeed;
    public float StarTwinkleSpeedForTest(int index) => _stars[index].TwinkleSpeed;

    public int StarBrightnessForTest(int index) => StarBrightness(_stars[index]);

    private int StarBrightness(in StarState star)
    {
        float twinkle = star.Twinkle;
        int r = (int)((255 - _skyR - 100) * twinkle);
        int g = (int)((255 - _skyG - 100) * twinkle);
        int b = (int)((255 - _skyB - 100) * twinkle);
        int average = (r + g + b) / 3;
        if (average <= 0) return 0;
        return Math.Min(255, (int)(average * 1.4f));
    }

    public override void _Draw()
    {
        if (!_active) return;
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;
        for (int i = 0; i < _stars.Length; i++)
        {
            StarState star = _stars[i];
            int brightness = StarBrightness(star);
            if (brightness <= 0) continue;
            Texture2D? texture = _textures[star.Type];
            if (texture == null) continue;
            Vector2 screenPosition = new(
                star.Position.X / ArenaWidth * view.X,
                star.Position.Y / ArenaHeight * view.Y);
            DrawSetTransform(screenPosition, star.Rotation,
                new Vector2(star.Scale * VisualScale, star.Scale * VisualScale));
            float v = brightness / 255f;
            DrawTexture(texture, -texture.GetSize() * 0.5f, new Color(v, v, v, 1f));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
