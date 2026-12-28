using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla title-screen cloud simulation (Cloud.cs + Main.DrawClouds_Distant/Closer/Closest).
/// 200 slots, numClouds 0..199, windSpeedCurrent in [-0.8, 0.8], scale 0.70..1.30,
/// three depth passes filtered by scale, rotation oscillation, horizontal flip and
/// cloudColor = ColorOfTheSkies * clamp(scale * Alpha).
/// </summary>
public sealed class MenuClouds
{
    public const int MaxClouds = 200;
    private const float TickSeconds = 1f / 60f;

    private struct CloudState
    {
        public Vector2 Position;
        public float Scale;
        public float Rotation;
        public float RSpeed;
        public bool Active;
        public bool Flip;
        public int Type;
        public float Alpha;
        public bool Kill;
    }

    private readonly CloudState[] _clouds = new CloudState[MaxClouds];
    private readonly RandomNumberGenerator _rng = new();
    private readonly Dictionary<int, Texture2D> _textureCache = new();
    private float _bgWidth;
    private float _bgHeight;
    private float _windCurrent;
    private double _tickAccumulator;
    private bool _initialized;

    public int TargetCount { get; private set; }
    public float WindSpeed => _windCurrent;
    public bool Initialized => _initialized;

    public void Initialize(float bgWidth, float bgHeight, ulong? seed = null)
    {
        _bgWidth = Mathf.Max(1f, bgWidth);
        _bgHeight = Mathf.Max(1f, bgHeight);
        if (seed.HasValue) _rng.Seed = seed.Value;
        else _rng.Randomize();
        // Main.PostContentLoadInitialize:
        // windSpeedCurrent = rand.Next(-800, 801) * 0.001f; numClouds = rand.Next(200);
        _windCurrent = _rng.RandiRange(-800, 800) * 0.001f;
        TargetCount = _rng.RandiRange(0, 199);
        ResetClouds();
        _initialized = true;
    }

    public void Resize(float bgWidth, float bgHeight)
    {
        _bgWidth = Mathf.Max(1f, bgWidth);
        _bgHeight = Mathf.Max(1f, bgHeight);
    }

    public void SetInitialSeedForTest(ulong seed) => Initialize(_bgWidth, _bgHeight, seed);

    private void ResetClouds()
    {
        for (int i = 0; i < MaxClouds; i++)
            _clouds[i].Active = false;
        for (int i = 0; i < TargetCount; i++)
            AddCloud();
        for (int i = 0; i < MaxClouds; i++)
            _clouds[i].Alpha = 1f;
    }

    public void Update(double delta)
    {
        if (!_initialized) return;
        _tickAccumulator += delta;
        int ticks = 0;
        while (_tickAccumulator >= TickSeconds)
        {
            _tickAccumulator -= TickSeconds;
            ticks++;
            if (ticks > 8) { _tickAccumulator = 0; break; }
        }
        if (ticks > 0)
            AdvanceClouds(ticks);
    }

    public void AdvanceClouds(int ticks)
    {
        if (!_initialized) return;
        for (int t = 0; t < ticks; t++)
            UpdateCloudsTick();
    }

    private void UpdateCloudsTick()
    {
        int alive = 0;
        for (int i = 0; i < MaxClouds; i++)
        {
            if (!_clouds[i].Active) continue;
            UpdateCloud(i);
            if (_clouds[i].Active && !_clouds[i].Kill) alive++;
        }

        if (alive < TargetCount)
        {
            AddCloud();
        }
        else if (alive > TargetCount)
        {
            int pick = _rng.RandiRange(0, Math.Max(0, alive - 1));
            int seen = 0;
            for (int i = 0; i < MaxClouds; i++)
            {
                if (!_clouds[i].Active || _clouds[i].Kill) continue;
                if (seen == pick)
                {
                    _clouds[i].Kill = true;
                    break;
                }
                seen++;
            }
        }
    }

    private void UpdateCloud(int i)
    {
        ref CloudState c = ref _clouds[i];
        if (c.Scale == 1f) c.Scale -= 0.0001f;
        if (c.Scale == 1.15f) c.Scale -= 0.0001f;

        c.Position.X += _windCurrent * 9f * GetParallax(c.Scale);
        if (c.Alpha < 1f)
        {
            c.Alpha += 0.001f;
            if (c.Alpha > 1f) c.Alpha = 1f;
        }
        if (c.Kill)
        {
            c.Alpha -= 0.001f;
            if (c.Alpha <= 0f)
            {
                c.Active = false;
                return;
            }
        }

        Texture2D? tex = GetTexture(c.Type);
        float width = tex != null ? tex.GetWidth() : 100f;
        if (c.Position.X + width * c.Scale < -600f || c.Position.X > _bgWidth + 600f)
        {
            c.Active = false;
            return;
        }

        c.RSpeed += _rng.RandiRange(-10, 10) * 2e-5f;
        c.RSpeed = Mathf.Clamp(c.RSpeed, -0.0002f, 0.0002f);
        c.Rotation = Mathf.Clamp(c.Rotation, -0.02f, 0.02f);
        c.Rotation = Mathf.Clamp(c.Rotation + c.RSpeed, -0.02f, 0.02f);
    }

    private void AddCloud()
    {
        int slot = -1;
        for (int i = 0; i < MaxClouds; i++)
            if (!_clouds[i].Active) { slot = i; break; }
        if (slot < 0) return;

        for (int attempt = 0; attempt < 24; attempt++)
        {
            CloudState c = default;
            c.Scale = _rng.RandiRange(70, 130) * 0.01f;
            c.Rotation = _rng.RandiRange(-10, 10) * 0.01f;
            c.Flip = _rng.RandiRange(0, 1) == 0;
            c.Alpha = 0f;
            c.Kill = false;
            c.RSpeed = 0f;

            int leftMargin = _windCurrent > 0f ? -200 : 0;
            int rightMargin = _windCurrent < 0f ? 200 : 0;
            c.Position.X = _rng.RandiRange(leftMargin - 300, (int)_bgWidth + rightMargin + 300);
            c.Position.Y = _rng.RandiRange(
                (int)(-_bgHeight * 0.25f),
                (int)(_bgHeight * 0.15f));
            if (_rng.RandiRange(0, 2) == 0)
                c.Position.Y -= _rng.RandiRange(0, (int)(_bgHeight * 0.1f));

            c.Type = _rng.RandiRange(0, 3);
            if (c.Scale < 1f && c.Position.Y < -_bgHeight * 0.15f && TargetCount <= 80)
            {
                c.Type = _rng.RandiRange(9, 13);
            }
            else if (((c.Scale < 1.15f && c.Position.Y < -_bgHeight * 0.3f) ||
                      (c.Scale < 0.85f && c.Position.Y < _bgHeight * 0.15f)) &&
                     TargetCount > 70)
            {
                c.Type = _rng.RandiRange(4, 8);
            }
            else if (c.Position.Y > -_bgHeight * 0.15f && _rng.RandiRange(0, 1) == 0 &&
                     TargetCount > 20)
            {
                c.Type = _rng.RandiRange(14, 17);
            }

            if (c.Scale > 1.2f) c.Position.Y += 100f;
            c.Scale = Mathf.Clamp(c.Scale, 0.7f, 1.3f);

            Texture2D? tex = GetTexture(c.Type);
            if (tex == null) continue;
            float w = tex.GetWidth() * c.Scale;
            float h = tex.GetHeight() * c.Scale;
            Rect2 rect = new(c.Position.X, c.Position.Y, w, h);
            bool overlaps = false;
            for (int j = 0; j < MaxClouds; j++)
            {
                if (j == slot || !_clouds[j].Active) continue;
                Texture2D? other = GetTexture(_clouds[j].Type);
                if (other == null) continue;
                Rect2 o = new(_clouds[j].Position.X, _clouds[j].Position.Y,
                    other.GetWidth() * _clouds[j].Scale, other.GetHeight() * _clouds[j].Scale);
                if (rect.Intersects(o))
                {
                    overlaps = true;
                    break;
                }
            }
            if (overlaps) continue;

            c.Active = true;
            if (c.Position.X > _bgWidth + 400f ||
                c.Position.X + w < -400f)
                c.Alpha = 1f;
            _clouds[slot] = c;
            return;
        }
    }

    private static float GetParallax(float scale)
    {
        float num;
        float num2;
        if (scale < 1f)
        {
            num = 0.07f;
            num2 = scale + 0.15f;
            num2 = (num2 + 1f) / 2f;
        }
        else if (scale <= 1.15f)
        {
            num = 0.19f;
            num2 = scale - 0.075f;
        }
        else
        {
            num = 0.23f;
            num2 = scale - 0.15f - 0.075f;
        }
        num2 *= num2;
        return num * num2;
    }

    private Texture2D? GetTexture(int type)
    {
        type = Mathf.Clamp(type, 0, 41);
        if (_textureCache.TryGetValue(type, out var cached)) return cached;
        string path = $"res://src/ui/start_game/clouds/Cloud_{type}.png";
        Texture2D? tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        _textureCache[type] = tex;
        return tex;
    }

    /// <summary>Vanilla Cloud.cloudColor: ColorOfTheSkies * min(1, scale * Alpha).</summary>
    private static Color CloudColor(in CloudState cloud, Color skyColor)
    {
        float k = cloud.Scale * cloud.Alpha;
        if (k > 1f) k = 1f;
        return new Color(skyColor.R * k, skyColor.G * k, skyColor.B * k, skyColor.A * k);
    }

    public static int PassForScale(float scale) =>
        scale < 1f ? 1 : (scale < 1.15f ? 2 : 3);

    public void Draw(CanvasItem canvas, int pass, float zoom, Color skyColor)
    {
        if (!_initialized) return;
        for (int i = 0; i < MaxClouds; i++)
        {
            ref CloudState c = ref _clouds[i];
            if (!c.Active) continue;
            if (PassForScale(c.Scale) != pass) continue;
            Texture2D? tex = GetTexture(c.Type);
            if (tex == null) continue;

            // Main.DrawClouds_* cY expressions with gameMenu scAdj=0 and
            // pushBGTopHack=180 during BackMountainsStep1/2:
            //   Distant: horizon band above the mountain steps (kept on-screen in menu)
            //   Closer:  cloud.position.Y * (screenHeight / 600) + (bgTopY - 50) + 200, bgTopY=280
            //   Closest: cloud.position.Y * (screenHeight / 600) - 100 + bgTopY*1.01 - 150, bgTopY=410
            float logicalY;
            if (pass == 1)
            {
                // Main.DrawClouds_Distant with fresh title worldSurface=0:
                // num3 = (0 - (screenPosition.Y - 300)) / 16 = 113.0625,
                // cY = cloud.position.Y + num3*750 + 830 + pushBGTopHack(180).
                logicalY = c.Position.Y + 85806.875f;
            }
            else if (pass == 2)
                logicalY = c.Position.Y * (_bgHeight / 600f) + (280f - 50f + 200f);
            else
                logicalY = c.Position.Y * (_bgHeight / 600f) - 100f + (410f * 1.01f - 150f);
            if (logicalY < -400f || logicalY > _bgHeight + 400f)
                continue;

            Color color = CloudColor(c, skyColor);
            if (pass == 1)
            {
                // NextHorizonRenderer.OriginalColorsForCloud: pass 1 darkens R/G.
                color.R *= c.Scale * 0.8f;
                color.G *= (c.Scale + 1f) / 2f * 0.9f;
            }

            Vector2 center = new(c.Position.X * zoom, logicalY * zoom);
            float s = c.Scale * zoom;
            canvas.DrawSetTransform(center, c.Rotation, new Vector2(c.Flip ? -s : s, s));
            canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, color);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // ── Test hooks ──────────────────────────────────────────

    public int ActiveCountForTest()
    {
        int n = 0;
        for (int i = 0; i < MaxClouds; i++)
            if (_clouds[i].Active) n++;
        return n;
    }

    public int ActiveInPassForTest(int pass)
    {
        int n = 0;
        for (int i = 0; i < MaxClouds; i++)
            if (_clouds[i].Active && PassForScale(_clouds[i].Scale) == pass) n++;
        return n;
    }

    public float ScaleForTest(int index) => _clouds[index].Scale;
    public int TypeForTest(int index) => _clouds[index].Type;
    public Vector2 PositionForTest(int index) => _clouds[index].Position;
    public float AlphaForTest(int index) => _clouds[index].Alpha;
    public bool IsActiveForTest(int index) => _clouds[index].Active;
    public int PassForSlotForTest(int index) => PassForScale(_clouds[index].Scale);
}
