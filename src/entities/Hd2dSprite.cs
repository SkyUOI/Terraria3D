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
    /// <summary>Keep the sprite node logically visible for animation hooks while hiding its quad
    /// (used when a 3D boss model replaces the 2D billboard but code still scales/toggles it).</summary>
    public bool SuppressMesh
    {
        get => _suppressMesh;
        set
        {
            _suppressMesh = value;
            if (_meshInstance != null) _meshInstance.Visible = !value;
        }
    }

    private MeshInstance3D? _meshInstance;
    private StandardMaterial3D? _material;
    private FramePair[] _frames = [];
    private float _animClock;
    private int _currentFrame = -1;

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
        _meshInstance.MaterialOverride = _material;
        _currentFrame = 0;
        ApplyFrame(Math.Clamp(IdleFrame, 0, _frames.Length - 1));

        if (GetParent() is Entity parentEntity)
            parentEntity.BodyMesh ??= _meshInstance;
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
        var mask = new bool[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                mask[x, y] = frameImg.GetPixel(x, y).A > 0.5f;

        var dist = new float[w, h];
        float maxD = 1f;
        const int radius = 10;

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[x, y]) continue;
                float bestSq = (radius + 1) * (radius + 1);
                int y0 = Math.Max(0, y - radius), y1 = Math.Min(h - 1, y + radius);
                int x0 = Math.Max(0, x - radius), x1 = Math.Min(w - 1, x + radius);
                for (int yy = y0; yy <= y1; yy++)
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        if (mask[xx, yy]) continue;
                        float dSq = (x - xx) * (x - xx) + (y - yy) * (y - yy);
                        if (dSq < bestSq) bestSq = dSq;
                    }
                float d = MathF.Sqrt(bestSq);
                dist[x, y] = d;
                if (d > maxD) maxD = d;
            }

        var height = new float[w, h];
        float invMax = 1f / MathF.Max(1f, maxD * 0.85f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[x, y]) continue;
                float normDist = MathF.Min(1f, dist[x, y] * invMax);
                float oneMinus = 1f - normDist;
                height[x, y] = MathF.Sqrt(MathF.Max(0f, 1f - oneMinus * oneMinus));
            }

        var normalImg = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        const float strength = 2.4f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[x, y])
                {
                    normalImg.SetPixel(x, y, new Color(0.5f, 0.5f, 1f, 0f));
                    continue;
                }
                float hl = height[Math.Max(0, x - 1), y];
                float hr = height[Math.Min(w - 1, x + 1), y];
                float hu = height[x, Math.Max(0, y - 1)];
                float hd = height[x, Math.Min(h - 1, y + 1)];
                float nx = (hl - hr) * strength;
                float ny = (hd - hu) * strength;
                float nz = 1f;
                float inv = 1f / MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                normalImg.SetPixel(x, y, new Color(nx * inv * 0.5f + 0.5f, ny * inv * 0.5f + 0.5f, nz * inv * 0.5f + 0.5f, 1f));
            }

        return new FramePair(
            ImageTexture.CreateFromImage(frameImg),
            ImageTexture.CreateFromImage(normalImg),
            w,
            h);
    }
}
