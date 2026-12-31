using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities;

/// <summary>
/// HD-2D sprite renderer for entities/NPCs/enemies:
/// - Uses 100% authentic vanilla sprite sheets from <see cref="LocalAssets"/>
/// - Generates smooth spherical/cylindrical 3D normal maps from each frame's silhouette distance field
/// - Casts real 3D shadows, receives 3D sun/torch lighting, faces camera on Y axis, and plays frame animations.
/// </summary>
public partial class Hd2dSprite : Node3D
{
    public readonly record struct FramePair(Texture2D Albedo, Texture2D Normal, int Width, int Height);

    private static readonly Dictionary<string, FramePair[]> SheetCache = new();

    [Export] public string SpriteName { get; set; } = "NPC_22";
    [Export] public int TotalFrames { get; set; } = 1;
    /// <summary>Horizontal frame columns; 1 = vertical strip, 3 = 3x3 grid (e.g. Moon Lord head).</summary>
    [Export] public int SheetColumns { get; set; } = 1;
    /// <summary>Grid rows; 0 = TotalFrames (vertical strip).</summary>
    [Export] public int SheetRows { get; set; }
    /// <summary>Read multi-column sheets column-major (all rows of column 0, then column 1...), e.g. Queen Slime NPC_657.</summary>
    [Export] public bool ColumnMajorFrames { get; set; }
    [Export] public int IdleFrame { get; set; } = 0;
    [Export] public int WalkStartFrame { get; set; } = 0;
    [Export] public int WalkFrameCount { get; set; } = 1;
    [Export] public float AnimationFps { get; set; } = 8f;
    [Export] public float PixelWorldSize { get; set; } = 0.041f;
    [Export] public float BottomOffsetY { get; set; } = -1.0f;
    [Export] public bool AlwaysAnimate { get; set; }

    private bool _suppressMesh;
    private bool _billboardEnabled = true;
    /// <summary>When false the material stops forcing FixedY billboarding so callers can impose
    /// a world-space orientation (e.g. a minecart pitched along a rail slope with the camera).</summary>
    public bool BillboardEnabled => _billboardEnabled;

    public void SetBillboardEnabled(bool enabled)
    {
        if (_billboardEnabled == enabled) return;
        _billboardEnabled = enabled;
        if (_material != null)
            _material.BillboardMode = enabled
                ? BaseMaterial3D.BillboardModeEnum.FixedY
                : BaseMaterial3D.BillboardModeEnum.Disabled;
    }

    /// <summary>Keep the sprite node logically visible for animation hooks while hiding its quad
    /// (used when a 3D boss model replaces the 2D billboard but code still scales/toggles it).</summary>
    public bool SuppressMesh
    {
        get => _suppressMesh;
        set
        {
            _suppressMesh = value;
            if (_meshInstance != null) _meshInstance.Visible = !value;
            SyncProcessState();
        }
    }

    private MeshInstance3D? _meshInstance;
    private StandardMaterial3D? _material;
    private FramePair[] _frames = [];
    private float _animClock;
    private int _currentFrame = -1;

    private void SyncProcessState()
    {
        SetProcess(!_suppressMesh && Visible && _frames.Length > 1 && _material != null);
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationVisibilityChanged)
            SyncProcessState();
    }

    public override void _Ready()
    {
        base._Ready();
        Rebuild();
    }

    public void Rebuild()
    {
        _frames = GetOrBuildSheet(SpriteName, Math.Max(1, TotalFrames), SheetColumns, SheetRows, ColumnMajorFrames);
        if (_frames.Length == 0) return;

        var first = _frames[0];
        float worldW = first.Width * PixelWorldSize;
        float worldH = first.Height * PixelWorldSize;

        if (_meshInstance == null)
        {
            _meshInstance = new MeshInstance3D
            {
                Name = "Hd2dQuad",
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            AddChild(_meshInstance);
        }

        _meshInstance.Mesh = new QuadMesh { Size = new Vector2(worldW, worldH) };
        _meshInstance.Visible = !SuppressMesh;
        _meshInstance.Position = new Vector3(0f, BottomOffsetY + worldH * 0.5f, 0f);

        _material = CreateHd2dMaterial(first.Albedo, first.Normal);
        if (!_billboardEnabled)
            _material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Disabled;
        _meshInstance.MaterialOverride = _material;
        _currentFrame = 0;
        ApplyFrame(Math.Clamp(IdleFrame, 0, _frames.Length - 1));

        if (GetParent() is Entity parentEntity)
            parentEntity.BodyMesh ??= _meshInstance;

        SyncProcessState();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_frames.Length <= 1 || _material == null) return;

        bool moving = AlwaysAnimate;
        if (!moving && GetParent() is CharacterBody3D body)
        {
            Vector3 v = body.Velocity;
            moving = (v.X * v.X + v.Z * v.Z) > 0.08f;
        }

        int targetFrame = IdleFrame;
        if (moving && WalkFrameCount > 0)
        {
            _animClock += (float)delta * AnimationFps;
            int step = ((int)_animClock) % WalkFrameCount;
            targetFrame = WalkStartFrame + step;
        }
        else
        {
            _animClock = 0f;
        }

        targetFrame = Math.Clamp(targetFrame, 0, _frames.Length - 1);
        if (targetFrame != _currentFrame)
            ApplyFrame(targetFrame);
    }

    /// <summary>Show a specific vanilla animation frame (used by multi-phase bosses).</summary>
    public void ShowFrame(int index)
    {
        if (_frames.Length == 0) return;
        ApplyFrame(Math.Clamp(index, 0, _frames.Length - 1));
    }

    private void ApplyFrame(int index)
    {
        if (_material == null || index < 0 || index >= _frames.Length) return;
        _currentFrame = index;
        _material.AlbedoTexture = _frames[index].Albedo;
        _material.NormalTexture = _frames[index].Normal;
    }

    public static StandardMaterial3D CreateHd2dMaterial(Texture2D albedo, Texture2D normal)
    {
        return new StandardMaterial3D
        {
            AlbedoTexture = albedo,
            NormalEnabled = true,
            NormalScale = 1.35f,
            NormalTexture = normal,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            Roughness = 0.68f,
        };
    }

    public static FramePair[] GetOrBuildSheet(string spriteName, int totalFrames, int columns = 1, int rows = 0,
        bool columnMajor = false)
    {
        columns = Math.Max(1, columns);
        rows = rows > 0 ? rows : totalFrames;
        string key = $"{spriteName}:{totalFrames}:{columns}:{rows}:{(columnMajor ? "col" : "row")}";
        if (SheetCache.TryGetValue(key, out var cached))
            return cached;

        var sheet = LocalAssets.RawImage(spriteName);
        if (sheet == null)
        {
            SheetCache[key] = [];
            return [];
        }

        int frameW = Math.Max(1, sheet.GetWidth() / columns);
        int frameH = Math.Max(1, sheet.GetHeight() / rows);
        var list = new FramePair[totalFrames];

        for (int i = 0; i < totalFrames; i++)
        {
            int col = columnMajor ? i / rows : i % columns;
            int row = columnMajor ? i % rows : i / columns;
            var frameImg = sheet.GetRegion(new Rect2I(col * frameW, row * frameH, frameW, frameH));
            list[i] = BuildNormalLitFrame(frameImg);
        }

        SheetCache[key] = list;
        return list;
    }

    /// <summary>Compute a smooth rounded 3D normal map from an RGBA sprite's silhouette distance field.</summary>
    public static FramePair BuildNormalLitFrame(Image frameImg)
    {
        int w = frameImg.GetWidth();
        int h = frameImg.GetHeight();
        if (w <= 0 || h <= 0)
            return new FramePair(ImageTexture.CreateFromImage(frameImg), ImageTexture.CreateFromImage(frameImg), w, h);

        Image rgbaImg = frameImg;
        bool converted = false;
        if (rgbaImg.IsCompressed() || rgbaImg.GetFormat() != Image.Format.Rgba8)
        {
            rgbaImg = (Image)frameImg.Duplicate();
            if (rgbaImg.IsCompressed()) rgbaImg.Decompress();
            if (rgbaImg.GetFormat() != Image.Format.Rgba8) rgbaImg.Convert(Image.Format.Rgba8);
            converted = true;
        }

        byte[] srcBytes = rgbaImg.GetData();
        if (converted) rgbaImg.Dispose();

        int count = w * h;
        var mask = new bool[count];
        for (int i = 0; i < count; i++)
            mask[i] = srcBytes[i * 4 + 3] > 127;

        // Exact O(W*H) 2D Euclidean Distance Transform (Felzenszwalb & Huttenlocher),
        // clamped to (radius + 1)^2 to match the original radius=10 brute-force window identically.
        const int radius = 10;
        const float maxDistSq = (radius + 1) * (radius + 1);
        const float inf = 1e9f;

        var g = new float[count];
        for (int x = 0; x < w; x++)
        {
            float d = inf;
            for (int y = 0; y < h; y++)
            {
                int idx = y * w + x;
                if (!mask[idx]) d = 0f;
                else if (d < inf) d += 1f;
                g[idx] = d < inf ? d * d : inf;
            }
            d = inf;
            for (int y = h - 1; y >= 0; y--)
            {
                int idx = y * w + x;
                if (!mask[idx]) d = 0f;
                else if (d < inf) d += 1f;
                float sq = d < inf ? d * d : inf;
                if (sq < g[idx]) g[idx] = sq;
            }
        }

        var dist = new float[count];
        var v = new int[w];
        var z = new float[w + 1];
        float maxD = 1f;
        for (int y = 0; y < h; y++)
        {
            int rowOff = y * w;
            int k = 0;
            v[0] = 0;
            z[0] = float.NegativeInfinity;
            z[1] = float.PositiveInfinity;
            for (int q = 1; q < w; q++)
            {
                float fq = g[rowOff + q];
                if (fq >= inf) continue;
                while (true)
                {
                    int vk = v[k];
                    float fvk = g[rowOff + vk];
                    if (fvk >= inf)
                    {
                        v[k] = q;
                        z[k] = float.NegativeInfinity;
                        z[k + 1] = float.PositiveInfinity;
                        break;
                    }
                    float s = ((fq + q * q) - (fvk + vk * vk)) / (2f * (q - vk));
                    if (s <= z[k])
                    {
                        k--;
                        if (k < 0)
                        {
                            k = 0;
                            v[0] = q;
                            z[0] = float.NegativeInfinity;
                            z[1] = float.PositiveInfinity;
                            break;
                        }
                    }
                    else
                    {
                        k++;
                        v[k] = q;
                        z[k] = s;
                        z[k + 1] = float.PositiveInfinity;
                        break;
                    }
                }
            }

            k = 0;
            for (int q = 0; q < w; q++)
            {
                int idx = rowOff + q;
                if (!mask[idx]) continue;
                while (z[k + 1] < q) k++;
                int vk = v[k];
                float fvk = g[rowOff + vk];
                float bestSq = fvk >= inf ? maxDistSq : (q - vk) * (q - vk) + fvk;
                if (bestSq > maxDistSq) bestSq = maxDistSq;
                float dVal = MathF.Sqrt(bestSq);
                dist[idx] = dVal;
                if (dVal > maxD) maxD = dVal;
            }
        }

        var height = new float[count];
        float invMax = 1f / MathF.Max(1f, maxD * 0.85f);
        for (int i = 0; i < count; i++)
        {
            if (!mask[i]) continue;
            float normDist = MathF.Min(1f, dist[i] * invMax);
            float oneMinus = 1f - normDist;
            height[i] = MathF.Sqrt(MathF.Max(0f, 1f - oneMinus * oneMinus));
        }

        var normBytes = new byte[count * 4];
        const float strength = 2.4f;
        for (int y = 0; y < h; y++)
        {
            int rowOff = y * w;
            int yUp = (y > 0 ? y - 1 : 0) * w;
            int yDn = (y < h - 1 ? y + 1 : h - 1) * w;
            for (int x = 0; x < w; x++)
            {
                int idx = rowOff + x;
                int bo = idx * 4;
                if (!mask[idx])
                {
                    normBytes[bo] = 128;
                    normBytes[bo + 1] = 128;
                    normBytes[bo + 2] = 255;
                    normBytes[bo + 3] = 0;
                    continue;
                }
                float hl = height[rowOff + (x > 0 ? x - 1 : 0)];
                float hr = height[rowOff + (x < w - 1 ? x + 1 : w - 1)];
                float hu = height[yUp + x];
                float hd = height[yDn + x];
                float nx = (hl - hr) * strength;
                float ny = (hd - hu) * strength;
                const float nz = 1f;
                float inv = 1f / MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                normBytes[bo] = (byte)Math.Clamp((int)MathF.Round((nx * inv * 0.5f + 0.5f) * 255f), 0, 255);
                normBytes[bo + 1] = (byte)Math.Clamp((int)MathF.Round((ny * inv * 0.5f + 0.5f) * 255f), 0, 255);
                normBytes[bo + 2] = (byte)Math.Clamp((int)MathF.Round((nz * inv * 0.5f + 0.5f) * 255f), 0, 255);
                normBytes[bo + 3] = 255;
            }
        }

        using var normalImg = Image.CreateFromData(w, h, false, Image.Format.Rgba8, normBytes);
        return new FramePair(
            ImageTexture.CreateFromImage(frameImg),
            ImageTexture.CreateFromImage(normalImg),
            w,
            h);
    }
}
