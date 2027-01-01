using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Lightweight pooled 3D wing dust renderer. Uses the authentic vanilla Dust.png 8x8
/// frames (same atlas bands as VanillaDustBurst) and world-space billboarded puffs.
/// The trail node is top-level and stays at world origin so puff positions are world
/// coordinates; Player.WingVisuals drives emission from fixed 60 Hz wing state.
/// </summary>
public partial class WingDustTrail : Node3D
{
    private const int MaxPuffs = 192;
    private static readonly Dictionary<int, ImageTexture[]> FrameCache = new();
    private static readonly Dictionary<string, StandardMaterial3D> MaterialCache = new();
    private static readonly QuadMesh PuffMesh = new() { Size = Vector2.One };

    private sealed class Puff
    {
        public MeshInstance3D Node = null!;
        public Vector3 Velocity;
        public float Age;
        public float Duration;
        public float BaseScale;
        public bool NoGravity;
        public bool FadeIn;
    }

    private readonly List<Puff> _puffs = [];
    public int SpawnCount { get; private set; }
    public int LastDustId { get; private set; } = -1;
    public Color LastTint { get; private set; } = Colors.White;
    public Vector3 LastWorldPosition { get; private set; }
    public Vector3 LastVelocity { get; private set; }
    public float LastScale { get; private set; }
    public bool LastNoGravity { get; private set; }
    public int ActiveCount => _puffs.Count;

    public override void _Ready()
    {
        base._Ready();
        // Keep the layer at the world origin so child puffs can use world positions directly.
        TopLevel = true;
        Transform = Transform3D.Identity;
    }

    public bool Spawn(int dustId, Vector3 worldPosition, Vector3 worldVelocity, float scale,
        float duration = 0.55f, bool noGravity = false, Color? tint = null, bool fadeIn = false)
    {
        if (dustId < 0 || dustId > 399 || scale <= 0f) return false;
        if (_puffs.Count >= MaxPuffs)
        {
            var oldest = _puffs[0];
            _puffs.RemoveAt(0);
            if (GodotObject.IsInstanceValid(oldest.Node)) oldest.Node.QueueFree();
        }

        Color color = tint ?? Colors.White;
        var node = new MeshInstance3D
        {
            Name = $"WingDustPuff_{dustId}",
            Mesh = PuffMesh,
            MaterialOverride = GetMaterial(dustId, color),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = worldPosition,
            Scale = Vector3.One * (scale * 0.25f * (fadeIn ? 0.45f : 1f)),
        };
        AddChild(node);
        _puffs.Add(new Puff
        {
            Node = node,
            Velocity = worldVelocity,
            Duration = Mathf.Max(0.12f, duration),
            BaseScale = scale,
            NoGravity = noGravity,
            FadeIn = fadeIn,
        });
        SpawnCount++;
        LastDustId = dustId;
        LastTint = color;
        LastWorldPosition = worldPosition;
        LastVelocity = worldVelocity;
        LastScale = scale;
        LastNoGravity = noGravity;
        return true;
    }

    public void ClearPuffs()
    {
        foreach (var puff in _puffs)
            if (GodotObject.IsInstanceValid(puff.Node)) puff.Node.QueueFree();
        _puffs.Clear();
    }

    public void ResetStatsForTest()
    {
        SpawnCount = 0;
        LastDustId = -1;
        LastTint = Colors.White;
        LastWorldPosition = Vector3.Zero;
        LastVelocity = Vector3.Zero;
        LastScale = 0f;
        LastNoGravity = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0f) return;
        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            var puff = _puffs[i];
            puff.Age += dt;
            if (puff.Age >= puff.Duration || !GodotObject.IsInstanceValid(puff.Node))
            {
                if (GodotObject.IsInstanceValid(puff.Node)) puff.Node.QueueFree();
                _puffs.RemoveAt(i);
                continue;
            }
            if (!puff.NoGravity)
                puff.Velocity += Vector3.Down * 0.65f * dt;
            puff.Velocity *= Mathf.Max(0f, 1f - 0.9f * dt);
            puff.Node.Position += puff.Velocity * dt;
            float t = puff.Age / puff.Duration;
            float grow = puff.FadeIn ? Mathf.Min(1f, t * 4f) : 1f;
            puff.Node.Scale = Vector3.One * (puff.BaseScale * 0.25f * grow * (1f + t * 0.18f));
            puff.Node.Transparency = puff.FadeIn ? t * t : t * 0.85f;
        }
    }

    private static ImageTexture[] FramesForDust(int dustId)
    {
        if (FrameCache.TryGetValue(dustId, out var cached)) return cached;
        var atlas = LocalAssets.RawImage("Dust");
        var frames = new ImageTexture[3];
        if (atlas == null || atlas.IsEmpty())
        {
            FrameCache[dustId] = frames;
            return frames;
        }
        int band = dustId / 100;
        int column = dustId % 100;
        for (int sub = 0; sub < 3; sub++)
        {
            int frameRow = band * 3 + sub;
            if (frameRow * 10 + 10 > atlas.GetHeight() || column * 10 + 10 > atlas.GetWidth())
                continue;
            var region = atlas.GetRegion(new Rect2I(column * 10, frameRow * 10, 8, 8));
            frames[sub] = ImageTexture.CreateFromImage(region);
        }
        FrameCache[dustId] = frames;
        return frames;
    }

    private static StandardMaterial3D GetMaterial(int dustId, Color tint)
    {
        string key = $"{dustId}:{tint.ToHtml(false)}";
        if (MaterialCache.TryGetValue(key, out var cached)) return cached;
        var frames = FramesForDust(dustId);
        var material = new StandardMaterial3D
        {
            AlbedoTexture = frames[0],
            AlbedoColor = tint,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        // Dust.png frames are grayscale masks; subframe variation is not needed for the
        // low-opacity trail puffs, so the first 8x8 frame is reused for performance.
        MaterialCache[key] = material;
        return material;
    }
}
