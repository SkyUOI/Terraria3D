using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>Pure rule and constants for vanilla WorldItem.DespawnIfMeetingConditions (Item 75).</summary>
public static class FallenStarDayDespawnRules
{
    public const int VanillaItemType = 75;
    public const int DustId = 15; // DustID.JesterSparkleBlue
    public const int DustCount = 10;
    public const int DustAlpha = 150;
    public const float DustScale = 1.2f;
    public const int GoreMinType = 16; // gold star fragment
    public const int GoreMaxTypeExclusive = 18; // Main.rand.Next(16, 18) -> 16 or 17 (blue)
    public const int GoreCount = 3;
    public const float GoreScale = 0.7f;
    public const int GoreAlpha = 100;
    public const float GoreLight = 1f;

    /// <summary>
    /// Vanilla WorldItem line 545:
    /// type == 75 &amp;&amp; Main.dayTime &amp;&amp; !Main.remixWorld &amp;&amp; !shimmered &amp;&amp; !beingGrabbed.
    /// </summary>
    public static bool ShouldDespawn(bool dayTime, bool remixWorld, bool shimmered, bool beingGrabbed) =>
        dayTime && !remixWorld && !shimmered && !beingGrabbed;
}

/// <summary>
/// Vanilla 1.4.6.2 Fallen Star daytime despawn VFX (WorldItem.DespawnIfMeetingConditions):
/// - 10x Dust.NewDust(..., type 15, ..., alpha 150, default color, scale 1.2)
/// - 3x Gore.NewGore(..., Main.rand.Next(16, 18)) with alpha 100, scale 0.7, light 1
/// Authentic Dust.png frame 15 and Gore_16/Gore_17 sprites are used as 3D billboards.
/// The vanilla branch calls TurnToAirAndSync without playing a sound, so none is invented.
/// 3D mapping: the 2D horizontal/vertical dust &amp; gore axes spread over 3D X/Z + Y and
/// Y is clamped to the local ground plane because vanilla 2D draws particles over tiles.
/// </summary>
public partial class FallenStarDespawnEffect : Node3D
{
    public const float PixelsToWorld = Constants.BlockSize / 16f;
    private const float SimulationTickRate = 60f;
    // Vanilla 2D dust/gore draw in front of tiles (over the ground). In 3D, clamp their
    // local height to the item's ground plane so they stay visible instead of sinking
    // beneath the voxel surface (pickup effect origin is ~0.41wu above ground, drop ~0.35wu).
    private const float FloorLocalY = -0.2f;

    private sealed class DustParticle
    {
        public MeshInstance3D Node = null!;
        public Vector3 PositionPx;
        public Vector3 VelocityPxPerTick;
        public float Scale;
        public float Rotation;
    }

    private sealed class GoreParticle
    {
        public MeshInstance3D Node = null!;
        public Vector3 PositionPx;
        public Vector3 VelocityPxPerTick;
        public float Rotation;
        public int Alpha;
    }

    public int DustSpawned { get; private set; }
    public int GoreSpawned { get; private set; }
    public int GoldGoreSpawned { get; private set; }
    public int BlueGoreSpawned { get; private set; }
    public int DustParticlesAlive => _dust.Count;
    public int GoreParticlesAlive => _gore.Count;
    public float AgeSeconds { get; private set; }
    public bool Finished => _dust.Count == 0 && _gore.Count == 0;
    public bool UsesVanillaDustAtlas => _usesVanillaDustAtlas;
    public bool UsesVanillaGoreSprites => _usesVanillaGoreSprites;

    private readonly List<DustParticle> _dust = new();
    private readonly List<GoreParticle> _gore = new();
    private bool _usesVanillaDustAtlas;
    private bool _usesVanillaGoreSprites;
    private float _accumulator;
    private int _simulatedTicks;
    private OmniLight3D? _light;

    private static Texture2D[]? _dustFrames;
    private static StandardMaterial3D?[] _dustMaterials;
    private static StandardMaterial3D? _goldGoreMaterial;
    private static StandardMaterial3D? _blueGoreMaterial;
    private static Mesh? _dustMesh;
    private static Mesh? _goreMesh;

    public static FallenStarDespawnEffect Spawn(Node? parent, Vector3 worldCenter, Vector3 inheritedVelocityWorld)
    {
        var effect = new FallenStarDespawnEffect { Name = "FallenStarDespawnEffect" };
        effect.Build(inheritedVelocityWorld);
        if (parent != null)
        {
            parent.AddChild(effect);
            effect.GlobalPosition = worldCenter;
        }
        effect.AddToGroup("fallen_star_despawn");
        return effect;
    }

    private void Build(Vector3 inheritedVelocityWorld)
    {
        // Vanilla dust/gore velocity is px per 60Hz tick; convert inherited item velocity (wu/s).
        Vector3 inheritedPxPerTick = inheritedVelocityWorld / (SimulationTickRate * PixelsToWorld);

        var dustFrames = GetDustFrames();
        _usesVanillaDustAtlas = dustFrames.Length == 3;
        _dustMesh ??= new QuadMesh { Size = new Vector2(8f, 8f) * PixelsToWorld };
        for (int i = 0; i < FallenStarDayDespawnRules.DustCount; i++)
        {
            int subFrame = (int)GD.RandRange(0, 2);
            var node = new MeshInstance3D
            {
                Name = $"Dust_{i}",
                Mesh = _dustMesh,
                MaterialOverride = GetDustMaterial(subFrame, dustFrames),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            // Dust.NewDust(position, width, height, ...) places within the 16x16 Item 75 box.
            // 2D X/Y maps to the 3D horizontal X/Z plane and vertical Y.
            Vector3 offsetPx = new(
                RandRangePxInclusive(-4f, 7f),
                RandRangePxInclusive(-4f, 7f),
                RandRangePxInclusive(-4f, 7f));
            Vector3 velocityPx = new Vector3(
                RandRangePxInclusive(-2f, 2f),
                RandRangePxInclusive(-2f, 2f),
                RandRangePxInclusive(-2f, 2f)) + inheritedPxPerTick;
            float scale = (1f + (float)GD.RandRange(-20, 20) * 0.01f) *
                FallenStarDayDespawnRules.DustScale;
            _dust.Add(new DustParticle
            {
                Node = node,
                PositionPx = offsetPx,
                VelocityPxPerTick = velocityPx,
                Scale = scale,
                Rotation = 0f,
            });
            DustSpawned++;
        }

        var goldSprite = LocalAssets.Image("Gore_16");
        var blueSprite = LocalAssets.Image("Gore_17");
        _usesVanillaGoreSprites = goldSprite != null && blueSprite != null;
        _goreMesh ??= new QuadMesh { Size = new Vector2(22f, 24f) * PixelsToWorld };
        for (int i = 0; i < FallenStarDayDespawnRules.GoreCount; i++)
        {
            // Vanilla Main.rand.Next(16, 18): equally gold (16) or blue (17).
            int type = (int)GD.RandRange(
                FallenStarDayDespawnRules.GoreMinType,
                FallenStarDayDespawnRules.GoreMaxTypeExclusive - 1);
            var node = new MeshInstance3D
            {
                Name = type == 16 ? $"GoreGold_{i}" : $"GoreBlue_{i}",
                Mesh = _goreMesh,
                MaterialOverride = type == 16
                    ? GetGoreMaterial(16, goldSprite)
                    : GetGoreMaterial(17, blueSprite),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            // Gore.NewGore adds vx ±2 px/tick and upward vy 1.0..3.0 px/tick, then 0.2 gravity.
            Vector3 offsetPx = new(
                RandRangePxInclusive(-4f, 4f),
                RandRangePxInclusive(-4f, 4f),
                RandRangePxInclusive(-4f, 4f));
            Vector3 velocityPx = inheritedPxPerTick + new Vector3(
                RandRangePxInclusive(-2f, 2f),
                (float)GD.RandRange(10, 30) * 0.1f,
                RandRangePxInclusive(-2f, 2f));
            _gore.Add(new GoreParticle
            {
                Node = node,
                PositionPx = offsetPx,
                VelocityPxPerTick = velocityPx,
                Rotation = 0f,
                Alpha = FallenStarDayDespawnRules.GoreAlpha,
            });
            GoreSpawned++;
            if (type == 16) GoldGoreSpawned++;
            else BlueGoreSpawned++;
        }

        // Vanilla DustID 15 adds blue light (0.45, 0.55, 1.0) * scale per particle.
        _light = new OmniLight3D
        {
            Name = "DespawnLight",
            LightColor = new Color(0.55f, 0.68f, 1f),
            LightEnergy = 1.35f,
            OmniRange = 3.4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        ApplyVisuals();
    }

    private static float RandRangePxInclusive(float min, float max) =>
        min + GD.Randf() * (max - min);

    private static Texture2D[] GetDustFrames()
    {
        if (_dustFrames != null) return _dustFrames;
        var atlas = LocalAssets.RawImage("Dust");
        if (atlas == null || atlas.IsEmpty())
            return _dustFrames = [];
        const int dustId = FallenStarDayDespawnRules.DustId;
        int band = dustId / 100;
        int column = dustId % 100;
        var frames = new Texture2D[3];
        for (int sub = 0; sub < 3; sub++)
        {
            // Dust.png: 10px atlas cells, 8x8 frame, 3 subframes per DustID in bands of 100.
            var region = new Rect2I(column * 10, (band * 3 + sub) * 10, 8, 8);
            frames[sub] = ImageTexture.CreateFromImage(atlas.GetRegion(region));
        }
        return _dustFrames = frames;
    }

    private static StandardMaterial3D? GetDustMaterial(int subFrame, Texture2D[] frames)
    {
        _dustMaterials ??= new StandardMaterial3D?[3];
        if (_dustMaterials[subFrame] != null) return _dustMaterials[subFrame];
        Texture2D? texture = subFrame >= 0 && subFrame < frames.Length ? frames[subFrame] : null;
        if (texture == null && frames.Length > 0) texture = frames[0];
        // Dust.GetAlpha for type 15 with alpha 150 yields ~0.85 RGB brightness / pale cyan glow.
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(1f, 1f, 1f, 0.86f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _dustMaterials[subFrame] = material;
        return material;
    }

    private static StandardMaterial3D? GetGoreMaterial(int type, Texture2D? texture)
    {
        if (type == 16)
        {
            if (_goldGoreMaterial != null) return _goldGoreMaterial;
            return _goldGoreMaterial = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = Colors.White,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
        if (_blueGoreMaterial != null) return _blueGoreMaterial;
        return _blueGoreMaterial = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    public override void _Process(double delta)
    {
        if (Finished)
        {
            QueueFree();
            return;
        }
        _accumulator += Mathf.Min((float)delta * SimulationTickRate, 4f);
        while (_accumulator >= 1f && !Finished)
        {
            StepTick();
            _accumulator -= 1f;
        }
        if (Finished)
        {
            QueueFree();
            return;
        }
        ApplyVisuals();
    }

    /// <summary>Test hook: advance vanilla 60Hz dust/gore simulation without waiting real frames.</summary>
    public void AdvanceForTest(float seconds)
    {
        if (seconds <= 0f) return;
        _accumulator += seconds * SimulationTickRate;
        while (_accumulator >= 1f && !Finished)
        {
            StepTick();
            _accumulator -= 1f;
        }
        if (Finished)
        {
            QueueFree();
            return;
        }
        ApplyVisuals();
    }

    /// <summary>Lowest live dust/gore local Y (world units) for 3D ground-plane mapping tests.</summary>
    public float LowestParticleYForTest
    {
        get
        {
            float lowest = float.MaxValue;
            foreach (var d in _dust)
                lowest = Mathf.Min(lowest, d.PositionPx.Y * PixelsToWorld);
            foreach (var g in _gore)
                lowest = Mathf.Min(lowest, g.PositionPx.Y * PixelsToWorld);
            return lowest == float.MaxValue ? 0f : lowest;
        }
    }

    private void StepTick()
    {
        _simulatedTicks++;
        AgeSeconds = _simulatedTicks / SimulationTickRate;

        // Dust type 15 (Dust.cs 1278-1300, 1555-1565, 1750-1800):
        // drag 0.98/tick, gravity +0.1 px/tick^2 (down in 3D), scale -0.01/tick, dies below 0.1.
        for (int i = _dust.Count - 1; i >= 0; i--)
        {
            var d = _dust[i];
            d.VelocityPxPerTick *= 0.98f;
            d.VelocityPxPerTick.Y -= 0.1f;
            d.PositionPx += d.VelocityPxPerTick;
            ClampToGround(ref d.PositionPx, ref d.VelocityPxPerTick);
            d.Rotation += d.VelocityPxPerTick.X * 0.5f;
            d.Scale -= 0.01f;
            if (d.Scale < 0.1f)
            {
                _dust.RemoveAt(i);
                if (GodotObject.IsInstanceValid(d.Node))
                    d.Node.QueueFree();
            }
        }

        // Gore 16/17 (Gore.cs 560-575, 830-845, 1213-1225):
        // gravity 0.2 px/tick^2, spin vx*0.05/tick, alpha starts 100 and +2/tick until 255.
        for (int i = _gore.Count - 1; i >= 0; i--)
        {
            var g = _gore[i];
            g.VelocityPxPerTick.Y -= 0.2f;
            g.Rotation += g.VelocityPxPerTick.X * 0.05f;
            g.PositionPx += g.VelocityPxPerTick;
            ClampToGround(ref g.PositionPx, ref g.VelocityPxPerTick);
            g.Alpha += 2;
            if (g.Alpha >= 255)
            {
                _gore.RemoveAt(i);
                if (GodotObject.IsInstanceValid(g.Node))
                    g.Node.QueueFree();
            }
        }
    }

    private static void ClampToGround(ref Vector3 positionPx, ref Vector3 velocityPx)
    {
        float floorPx = FloorLocalY / PixelsToWorld;
        if (positionPx.Y < floorPx)
        {
            positionPx.Y = floorPx;
            if (velocityPx.Y < 0f) velocityPx.Y = 0f;
        }
    }

    private void ApplyVisuals()
    {
        var camera = GetViewport()?.GetCamera3D();
        Basis cameraBasis = camera != null ? camera.GlobalBasis.Orthonormalized() : Basis.Identity;
        float dustEnergy = 0f;
        foreach (var d in _dust)
        {
            if (!GodotObject.IsInstanceValid(d.Node)) continue;
            SetBillboard(d.Node, d.PositionPx * PixelsToWorld, cameraBasis, -d.Rotation, d.Scale);
            dustEnergy += Mathf.Clamp((d.Scale - 0.1f) / 1.1f, 0f, 1f);
        }
        foreach (var g in _gore)
        {
            if (!GodotObject.IsInstanceValid(g.Node)) continue;
            SetBillboard(g.Node, g.PositionPx * PixelsToWorld, cameraBasis, -g.Rotation,
                FallenStarDayDespawnRules.GoreScale);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.LightEnergy = 1.35f *
                Mathf.Clamp(dustEnergy / FallenStarDayDespawnRules.DustCount, 0f, 1f);
        }
    }

    private static void SetBillboard(MeshInstance3D node, Vector3 localPosition, Basis cameraBasis,
        float roll, float scale)
    {
        node.Position = localPosition;
        Basis rollBasis = new(Vector3.Back, roll);
        Basis local = rollBasis * Basis.FromScale(Vector3.One * scale);
        node.Basis = cameraBasis * local;
    }
}
