using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla title-screen cloud simulation (Cloud.cs + Main.DrawClouds_Distant/Closer/Closest).
/// 200 slots, numClouds 0..199, windSpeedCurrent in [-0.8, 0.8], scale 0.70..1.30,
/// three depth passes filtered by scale, rotation oscillation, horizontal flip,
/// rare cloud pool 1/150 with progression gating, UpdateClouds slot sorting and
/// cloudColor = ColorOfTheSkies * clamp(scale * Alpha).
/// </summary>
public sealed class MenuClouds
{
    public const int MaxClouds = 200;
    private const float TickSeconds = 1f / 60f;
    private static readonly int[] RareCloudsNormal =
    {
        22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41,
    };
    private static readonly int[] RareCloudsCelebration =
    {
        22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 41,
    };

    private struct CloudState
    {
        public Vector2 Position;
        public float Scale;
        public float Rotation;
        public float RSpeed;
        public float SSpeed;
        public bool Active;
        public bool Flip;
        public int Type;
        public int Width;
        public int Height;
        public float Alpha;
        public bool Kill;
    }

    private readonly CloudState[] _clouds = new CloudState[MaxClouds];
    private readonly RandomNumberGenerator _rng = new();
    private static readonly Dictionary<int, Texture2D?> TextureCache = new();
    private float _bgWidth;
    private float _bgHeight;
    private float _windCurrent;
    private double _tickAccumulator;
    private bool _initialized;
    private bool _forceNextRareRollForTest;

    // Vanilla Main world flags (fresh title defaults all false).
    private bool _hardMode;
    private bool _downedBoss1;
    private bool _downedBoss2;
    private bool _downedBoss3;
    private bool _crimson;
    private bool _dontStarveWorld;
    private bool _tenthAnniversaryWorld;
    private bool _drunkWorldGenText;
    private bool _onlyShimmerOceanWorlds;
    private bool _dontStarveWorldGen;
    private bool _getGoodWorldGen;
    private float _cloudAlpha;
    private float _cloudBgActive;
    private float _bgAlphaFront4;

    public int TargetCount { get; private set; }
    public float WindSpeed => _windCurrent;
    public bool Initialized => _initialized;
    public int RareCloudRollCountForTest { get; private set; }
    public int LastRareCloudTypeForTest { get; private set; } = -1;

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

    public void SetProgressionFlagsForTest(bool hardMode = false, bool downedBoss1 = false,
        bool downedBoss2 = false, bool downedBoss3 = false, bool crimson = false,
        bool dontStarveWorld = false, bool tenthAnniversaryWorld = false)
    {
        _hardMode = hardMode;
        _downedBoss1 = downedBoss1;
        _downedBoss2 = downedBoss2;
        _downedBoss3 = downedBoss3;
        _crimson = crimson;
        _dontStarveWorld = dontStarveWorld;
        _tenthAnniversaryWorld = tenthAnniversaryWorld;
    }

    public void SetWorldFlagsForTest(bool drunkWorldGenText = false, bool onlyShimmerOceanWorlds = false,
        bool dontStarveWorldGen = false, bool getGoodWorldGen = false, float cloudAlpha = 0f,
        float cloudBgActive = 0f, float bgAlphaFront4 = 0f)
    {
        _drunkWorldGenText = drunkWorldGenText;
        _onlyShimmerOceanWorlds = onlyShimmerOceanWorlds;
        _dontStarveWorldGen = dontStarveWorldGen;
        _getGoodWorldGen = getGoodWorldGen;
        _cloudAlpha = cloudAlpha;
        _cloudBgActive = cloudBgActive;
        _bgAlphaFront4 = bgAlphaFront4;
    }

    public void ForceNextRareCloudForTest() => _forceNextRareRollForTest = true;

    private int Next(int maxValue) => maxValue <= 0 ? 0 : _rng.RandiRange(0, maxValue - 1);
    private int Next(int minValue, int maxValue) => maxValue <= minValue ? minValue : _rng.RandiRange(minValue, maxValue - 1);

    private void ResetClouds()
    {
        for (int i = 0; i < MaxClouds; i++)
            _clouds[i].Active = false;
        for (int j = 0; j < TargetCount; j++)
            AddCloud();
        for (int k = 0; k < MaxClouds; k++)
            _clouds[k].Alpha = 1f;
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

    /// <summary>Isolated Cloud.Update ticks on one slot without update/sort/add (formula tests).</summary>
    public void AdvanceSingleCloudForTest(int index, int ticks)
    {
        if (!_initialized || index < 0 || index >= MaxClouds) return;
        for (int t = 0; t < ticks; t++)
            UpdateCloud(index);
    }

    private void UpdateCloudsTick()
    {
        int alive = 0;
        for (int i = 0; i < MaxClouds; i++)
        {
            if (!_clouds[i].Active) continue;
            UpdateCloud(i);
            if (_clouds[i].Active && !_clouds[i].Kill)
                alive++;
        }

        // Cloud.UpdateClouds slot reordering (farther/smaller clouds first).
        for (int j = 0; j < MaxClouds; j++)
        {
            if (!_clouds[j].Active) continue;
            if (j > 1 && (!_clouds[j - 1].Active || _clouds[j - 1].Scale > _clouds[j].Scale + 0.02f))
                SwapSlots(j - 1, j);
            if (j < MaxClouds - 1 && (!_clouds[j + 1].Active || _clouds[j + 1].Scale < _clouds[j].Scale - 0.02f))
                SwapSlots(j + 1, j);
        }

        if (alive < TargetCount)
        {
            AddCloud();
        }
        else if (alive > TargetCount)
        {
            int pick = Next(Math.Max(1, alive));
            int guard = 0;
            while (pick >= 0 && pick < MaxClouds && _clouds[pick].Kill && guard < 100)
            {
                guard++;
                pick = Next(Math.Max(1, alive));
            }
            if (pick >= 0 && pick < MaxClouds)
                _clouds[pick].Kill = true;
        }
    }

    private void SwapSlots(int a, int b)
    {
        if (a < 0 || b < 0 || a >= MaxClouds || b >= MaxClouds) return;
        (_clouds[a], _clouds[b]) = (_clouds[b], _clouds[a]);
    }

    private void UpdateCloud(int i)
    {
        ref CloudState c = ref _clouds[i];
        if (_drunkWorldGenText)
        {
            if (_onlyShimmerOceanWorlds)
                c.Type = 29;
            else if (_dontStarveWorldGen)
                c.Type = c.Scale < 0.7f ? 40 : (c.Scale < 0.8f ? 39 : (c.Scale < 0.9f ? 38 : 37));
            else if (_getGoodWorldGen)
                c.Type = c.Scale < 0.8f ? 25 : 26;
            else
                c.Type = 28;
        }

        if (c.Scale == 1f) c.Scale -= 0.0001f;
        if (c.Scale == 1.15f) c.Scale -= 0.0001f;
        c.Position.X += _windCurrent * 9f * GetParallax(c.Scale);

        if (_bgAlphaFront4 == 1f && c.Position.Y > 200f)
        {
            c.Kill = true;
            c.Alpha -= 0.005f;
        }

        if (!c.Kill)
        {
            if (c.Alpha < 1f)
            {
                c.Alpha += 0.001f;
                if (c.Alpha > 1f) c.Alpha = 1f;
            }
        }
        else
        {
            c.Alpha -= 0.001f;
            if (c.Alpha <= 0f)
            {
                c.Active = false;
                return;
            }
        }

        Texture2D? tex = GetTexture(c.Type);
        float texWidth = tex != null ? tex.GetWidth() : 100f;
        float texHeight = tex != null ? tex.GetHeight() : 100f;
        if (c.Position.X + texWidth * c.Scale < -600f || c.Position.X > _bgWidth + 600f)
        {
            c.Active = false;
            return;
        }

        c.RSpeed += Next(-10, 11) * 2e-5f;
        if (c.RSpeed > 0.0002f) c.RSpeed = 0.0002f;
        if (c.RSpeed < -0.0002f) c.RSpeed = -0.0002f;
        if (c.Rotation > 0.02f) c.Rotation = 0.02f;
        if (c.Rotation < -0.02f) c.Rotation = -0.02f;
        c.Rotation += c.RSpeed;
        c.Width = (int)(texWidth * c.Scale);
        c.Height = (int)(texHeight * c.Scale);
        if (c.Type >= 9 && c.Type <= 13 && (_cloudAlpha > 0f || _cloudBgActive >= 1f))
            c.Kill = true;
    }

    private void AddCloud()
    {
        int slot = -1;
        for (int i = 0; i < MaxClouds; i++)
            if (!_clouds[i].Active) { slot = i; break; }
        if (slot < 0) return;

        ref CloudState c = ref _clouds[slot];
        c.Kill = false;
        c.RSpeed = 0f;
        c.SSpeed = 0f;
        c.Scale = Next(70, 131) * 0.01f;
        c.Rotation = Next(-10, 11) * 0.01f;
        Texture2D? oldTex = GetTexture(c.Type);
        float oldWidth = oldTex != null ? oldTex.GetWidth() : 100f;
        float oldHeight = oldTex != null ? oldTex.GetHeight() : 100f;
        c.Width = (int)(oldWidth * c.Scale);
        c.Height = (int)(oldHeight * c.Scale);
        c.Alpha = 0f;
        c.Flip = Next(2) == 0;

        int leftMargin = 0;
        int rightMargin = 0;
        if (_windCurrent > 0f) leftMargin -= 200;
        if (_windCurrent < 0f) rightMargin += 200;
        int x = Next(leftMargin - 300, (int)_bgWidth + rightMargin + 300);
        c.Position.Y = Next((int)(-_bgHeight * 0.25f), (int)(_bgHeight * 0.15f));
        if (Next(3) == 0)
            c.Position.Y -= Next((int)(_bgHeight * 0.1f));

        c.Type = Next(4);
        if ((_cloudAlpha > 0f && Next(4) != 0) || (_cloudBgActive >= 1f && Next(2) == 0))
        {
            c.Type = Next(18, 22);
            if (c.Scale >= 1.15f)
                c.Position.Y -= 150f;
            if (c.Scale >= 1f)
                c.Position.Y -= 150f;
        }
        else if (_cloudBgActive <= 0f && _cloudAlpha == 0f && c.Scale < 1f &&
                 c.Position.Y < -_bgHeight * 0.15f && TargetCount <= 80)
        {
            c.Type = Next(9, 14);
        }
        else if (((c.Scale < 1.15f && c.Position.Y < -_bgHeight * 0.3f) ||
                  (c.Scale < 0.85f && c.Position.Y < _bgHeight * 0.15f)) &&
                 (TargetCount > 70 || _cloudBgActive >= 1f))
        {
            c.Type = Next(4, 9);
        }
        else if (c.Position.Y > -_bgHeight * 0.15f && Next(2) == 0 && TargetCount > 20)
        {
            c.Type = Next(14, 18);
        }

        if (_forceNextRareRollForTest)
        {
            _forceNextRareRollForTest = false;
            c.Type = RollRareCloud();
            RareCloudRollCountForTest++;
        }
        else
        {
            int denom = (_dontStarveWorld || _tenthAnniversaryWorld) ? 25 : 150;
            if (Next(denom) == 0)
            {
                c.Type = RollRareCloud();
                RareCloudRollCountForTest++;
            }
            else if (_tenthAnniversaryWorld && Next(3) == 0)
            {
                c.Type = RollRareCloud();
                RareCloudRollCountForTest++;
            }
        }

        if (c.Scale > 1.2f)
            c.Position.Y += 100f;
        if (c.Scale > 1.3f)
            c.Scale = 1.3f;
        if (c.Scale < 0.7f)
            c.Scale = 0.7f;

        c.Active = true;
        c.Position.X = x;
        Texture2D? tex = GetTexture(c.Type);
        if (c.Position.X > _bgWidth + 400f)
            c.Alpha = 1f;
        if (tex != null && c.Position.X + tex.GetWidth() * c.Scale < -400f)
            c.Alpha = 1f;

        // Vanilla overlap check uses cloud.width/height from before the type overwrite.
        Rect2 rect = new(c.Position.X, c.Position.Y, c.Width, c.Height);
        for (int j = 0; j < MaxClouds; j++)
        {
            if (j == slot || !_clouds[j].Active) continue;
            Rect2 other = new(_clouds[j].Position.X, _clouds[j].Position.Y, _clouds[j].Width, _clouds[j].Height);
            if (rect.Intersects(other))
            {
                c.Active = false;
                break;
            }
        }
    }

    /// <summary>Cloud.RollRareCloud with CloudID.Sets.RareClouds_Normal / Celebration gating.</summary>
    public int RollRareCloud()
    {
        int num = -1;
        bool flag = false;
        int guard = 0;
        while (!flag && guard < 1000)
        {
            guard++;
            int[] pool = _tenthAnniversaryWorld ? RareCloudsCelebration : RareCloudsNormal;
            num = pool[Next(pool.Length)];
            switch (num)
            {
                default:
                    flag = true;
                    break;
                case 31:
                    flag = _downedBoss3;
                    break;
                case 36:
                    flag = _downedBoss2 && _crimson;
                    break;
                case 25:
                case 26:
                    flag = _downedBoss1;
                    break;
                case 30:
                case 35:
                case 41:
                    flag = _hardMode;
                    break;
                case 28:
                    if (Next(10) == 0) flag = true;
                    break;
                case 37:
                case 38:
                case 39:
                case 40:
                    if (_dontStarveWorld || Next(10) == 0) flag = true;
                    break;
            }
        }
        if (!flag) flag = true;
        LastRareCloudTypeForTest = num;
        return num;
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

    private static Texture2D? GetTexture(int type)
    {
        type = Mathf.Clamp(type, 0, 41);
        if (TextureCache.TryGetValue(type, out var cached)) return cached;
        string path = $"res://src/ui/start_game/clouds/Cloud_{type}.png";
        Texture2D? tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        TextureCache[type] = tex;
        return tex;
    }

    /// <summary>Vanilla Cloud.cloudColor: byte truncation of bgColor channels * min(1, scale * Alpha).</summary>
    private static Color CloudColor(in CloudState cloud, Color skyColor)
    {
        float k = cloud.Scale * cloud.Alpha;
        if (k > 1f) k = 1f;
        int r = (int)(Mathf.RoundToInt(skyColor.R * 255f) * k);
        int g = (int)(Mathf.RoundToInt(skyColor.G * 255f) * k);
        int b = (int)(Mathf.RoundToInt(skyColor.B * 255f) * k);
        int a = (int)(Mathf.RoundToInt(skyColor.A * 255f) * k);
        return new Color(Math.Clamp(r, 0, 255) / 255f, Math.Clamp(g, 0, 255) / 255f,
            Math.Clamp(b, 0, 255) / 255f, Math.Clamp(a, 0, 255) / 255f);
    }

    private static void OriginalColorsForCloud(ref Color cloudColor, float scale, int cloudPass)
    {
        if (cloudPass != 1) return;
        float num = scale * 0.8f;
        float num2 = (scale + 1f) / 2f * 0.9f;
        int r = (int)Mathf.RoundToInt(cloudColor.R * 255f);
        int g = (int)Mathf.RoundToInt(cloudColor.G * 255f);
        cloudColor = new Color((int)(r * num) / 255f, (int)(g * num2) / 255f, cloudColor.B, cloudColor.A);
    }

    public static int PassForScale(float scale) =>
        scale < 1f ? 1 : (scale < 1.15f ? 2 : 3);

    private sealed class AlphaMap
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Alpha;

        public AlphaMap(int width, int height, byte[] alpha)
        {
            Width = width;
            Height = height;
            Alpha = alpha;
        }
    }

    private readonly struct CloudSample
    {
        public readonly AlphaMap Map;
        public readonly Vector2 Center;
        public readonly float Cos;
        public readonly float Sin;
        public readonly float Scale;
        public readonly float Opacity;
        public readonly bool Flip;

        public CloudSample(AlphaMap map, Vector2 center, float cos, float sin, float scale, float opacity, bool flip)
        {
            Map = map; Center = center; Cos = cos; Sin = sin; Scale = scale; Opacity = opacity; Flip = flip;
        }
    }

    private readonly List<CloudSample> _samples = new();
    private static readonly Dictionary<int, AlphaMap?> AlphaCache = new();

    private static AlphaMap? GetCloudAlphaMap(Texture2D? texture, int type)
    {
        type = Mathf.Clamp(type, 0, 41);
        if (AlphaCache.TryGetValue(type, out var cached)) return cached;
        AlphaMap? map = null;
        if (texture != null)
        {
            try
            {
                using Image? image = texture.GetImage();
                if (image != null)
                {
                    if (image.IsCompressed()) image.Decompress();
                    if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
                    int w = image.GetWidth();
                    int h = image.GetHeight();
                    byte[] rgba = image.GetData();
                    int pxCount = w * h;
                    if (pxCount > 0 && rgba.Length >= pxCount * 4)
                    {
                        byte[] alpha = new byte[pxCount];
                        for (int p = 0; p < pxCount; p++)
                            alpha[p] = rgba[p * 4 + 3];
                        map = new AlphaMap(w, h, alpha);
                    }
                }
            }
            catch
            {
                map = null;
            }
        }
        AlphaCache[type] = map;
        return map;
    }

    private static float CloudLogicalY(in CloudState c, int pass, float bgHeight, Vector2 view, float zoom)
    {
        if (pass == 1)
        {
            float translationY = Mathf.Round(view.Y * 0.5f - (view.Y * 0.5f) / Mathf.Max(0.0001f, zoom));
            float screenPositionY = -view.Y + translationY;
            float backgroundTopMagicNumber = (0f - (screenPositionY - 300f)) / 16f;
            return c.Position.Y + backgroundTopMagicNumber * 750f + 830f;
        }
        if (pass == 2)
            return c.Position.Y * (bgHeight / 600f) + (280f - 50f + 200f);
        return c.Position.Y * (bgHeight / 600f) - 100f + (410f * 1.01f - 150f);
    }

    /// <summary>
    /// Precompute cloud quads for HorizonHelper-style sun visibility sampling
    /// (screenTarget alpha includes the cloud passes), culled to the sun sampling box.
    /// </summary>
    public void PrepareSunSampling(Vector2 view, float zoom, Color skyColor,
        Vector2? cullCenter = null, float cullHalfSize = 0f)
    {
        _samples.Clear();
        if (!_initialized) return;
        bool cull = cullCenter.HasValue && cullHalfSize > 0f;
        Vector2 sunPos = cullCenter.GetValueOrDefault();
        for (int i = 0; i < MaxClouds; i++)
        {
            ref CloudState c = ref _clouds[i];
            if (!c.Active) continue;
            int pass = PassForScale(c.Scale);
            Texture2D? tex = GetTexture(c.Type);
            if (tex == null) continue;
            float logicalY = CloudLogicalY(c, pass, _bgHeight, view, zoom);
            if (logicalY < -400f || logicalY > _bgHeight + 400f) continue;
            float scale = Mathf.Max(0.01f, c.Scale);
            float tw = tex.GetWidth();
            float th = tex.GetHeight();
            Vector2 center = new(c.Position.X + tw * 0.5f, logicalY + th * 0.5f);
            if (cull)
            {
                // Conservative bounding radius for rotated scaled cloud quad
                float radius = 0.5f * MathF.Sqrt(tw * tw + th * th) * scale + cullHalfSize;
                if (MathF.Abs(center.X - sunPos.X) > radius || MathF.Abs(center.Y - sunPos.Y) > radius)
                    continue;
            }
            Color color = CloudColor(c, skyColor);
            if (color.A <= 0f) continue;
            AlphaMap? map = GetCloudAlphaMap(tex, c.Type);
            if (map == null) continue;
            _samples.Add(new CloudSample(map, center, Mathf.Cos(c.Rotation), Mathf.Sin(c.Rotation),
                scale, color.A, c.Flip));
        }
    }

    /// <summary>Composite alpha of all cloud passes at a logical background-space point.</summary>
    public float SampleOpacityAt(Vector2 point)
    {
        float transparent = 1f;
        for (int i = 0; i < _samples.Count; i++)
        {
            var s = _samples[i];
            var map = s.Map;
            Vector2 d = point - s.Center;
            float invScale = 1f / s.Scale;
            float lx = (d.X * s.Cos + d.Y * s.Sin) * invScale;
            float ly = (-d.X * s.Sin + d.Y * s.Cos) * invScale;
            int iw = map.Width;
            int ih = map.Height;
            float u = (s.Flip ? -lx : lx) + iw * 0.5f;
            float v = ly + ih * 0.5f;
            if (u < 0f || v < 0f || u >= iw || v >= ih) continue;
            byte aByte = map.Alpha[(int)v * iw + (int)u];
            if (aByte == 0) continue;
            float texAlpha = aByte * (1f / 255f);
            transparent *= 1f - Mathf.Clamp(texAlpha * s.Opacity, 0f, 1f);
            if (transparent <= 0.001f) break;
        }
        return 1f - transparent;
    }

    public void Draw(CanvasItem canvas, int pass, float zoom, Color skyColor,
        Vector2? celestialPosLogical = null, float horizonPower = 0f, Color? celestialColor = null)
    {
        if (!_initialized) return;
        Vector2 view = canvas.GetViewportRect().Size;
        for (int i = 0; i < MaxClouds; i++)
        {
            ref CloudState c = ref _clouds[i];
            if (!c.Active) continue;
            if (PassForScale(c.Scale) != pass) continue;
            Texture2D? tex = GetTexture(c.Type);
            if (tex == null) continue;

            float logicalY = CloudLogicalY(c, pass, _bgHeight, view, zoom);
            if (logicalY < -400f || logicalY > _bgHeight + 400f)
                continue;

            Color color = CloudColor(c, skyColor);
            OriginalColorsForCloud(ref color, c.Scale, pass);

            // NextHorizonRenderer.CloudsEnd HorizonClouds shader: celestial glow near body.
            // (Compiled PixelShader.fx is unavailable; this reproduces the documented
            //  uColor/uShaderSpecificData inputs with proximity scatter.)
            if (horizonPower > 0f && celestialPosLogical.HasValue && celestialColor.HasValue)
            {
                float centerX = c.Position.X + tex.GetWidth() * 0.5f;
                float centerY = logicalY + tex.GetHeight() * 0.5f;
                float logicalWidth = _bgWidth;
                float dist = new Vector2(centerX, centerY).DistanceTo(celestialPosLogical.Value);
                float glow = Mathf.Clamp(1f - dist / Mathf.Max(1f, logicalWidth * 0.9f), 0f, 1f);
                glow *= glow;
                float add = glow * horizonPower * 0.35f;
                Color cel = celestialColor.Value;
                color = new Color(
                    Mathf.Clamp(color.R + cel.R * add, 0f, 1f),
                    Mathf.Clamp(color.G + cel.G * add, 0f, 1f),
                    Mathf.Clamp(color.B + cel.B * add, 0f, 1f),
                    color.A);
            }

            // NextHorizonRenderer.DrawCloud: DrawData position = cloud.position +
            // asset.Size()/2, origin = asset.Size()/2, so the unscaled texture center
            // sits at cloud.position + size/2 regardless of cloud.scale.
            Vector2 center = new(
                (c.Position.X + tex.GetWidth() * 0.5f) * zoom,
                (logicalY + tex.GetHeight() * 0.5f) * zoom);
            float s = c.Scale * zoom;
            canvas.DrawSetTransform(center, c.Rotation, new Vector2(c.Flip ? -s : s, s));
            canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, color);
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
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
    public bool IsRareCloudTypeForTest(int type) => type >= 22 && type <= 41;
    public int RareCloudPoolCountForTest(bool celebration) =>
        celebration ? RareCloudsCelebration.Length : RareCloudsNormal.Length;
}
