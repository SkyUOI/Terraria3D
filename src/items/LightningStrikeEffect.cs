using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Visual-only bolt spawned by Projectile 1117 Kill() (LightningStrikeWeapon path):
/// emissive blue/white cylinders along the generated 2D bolt mapped into 3D world
/// space, plus a flash sphere and omni light at the strike point. Fades over 0.32s.
/// </summary>
public partial class LightningStrikeEffect : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public List<Vector3> PathWorld { get; set; } = new();
    public Vector3 StrikeCenter { get; set; }
    public Color Color { get; set; } = new(60f / 255f, 120f / 255f, 1f);
    public float LifeSeconds { get; set; } = 0.32f;
    public int PathPointCount => PathWorld.Count;
    public int SegmentCount { get; private set; }
    public float AgeSeconds { get; private set; }
    public bool Finished { get; private set; }

    private MeshInstance3D? _flash;
    private readonly List<StandardMaterial3D> _materials = new();
    private readonly List<MeshInstance3D> _meshes = new();
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("lightning_strike_effect");
        var coreMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.78f, 0.92f, 1f, 0.95f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.45f, 0.75f, 1f),
            EmissionEnergyMultiplier = 4.2f,
        };
        var glowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(Color.R, Color.G, Color.B, 0.32f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = Color,
            EmissionEnergyMultiplier = 2.6f,
        };
        _materials.Add(coreMat);
        _materials.Add(glowMat);
        // PathWorld is in world coordinates; children use local coordinates relative
        // to the effect root (which StrikeNow places at StrikeCenter).
        for (int i = 0; i < PathWorld.Count - 1; i++)
        {
            Vector3 a = PathWorld[i] - StrikeCenter;
            Vector3 b = PathWorld[i + 1] - StrikeCenter;
            if (a.DistanceSquaredTo(b) < 1e-6f) continue;
            AddBeam(a, b, 0.045f, coreMat);
            AddBeam(a, b, 0.13f, glowMat);
            SegmentCount++;
        }
        var flashMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.75f, 0.9f, 1f, 0.75f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            EmissionEnabled = true,
            Emission = new Color(0.4f, 0.72f, 1f),
            EmissionEnergyMultiplier = 4.5f,
        };
        _materials.Add(flashMat);
        _flash = new MeshInstance3D
        {
            Name = "LightningStrikeFlash",
            Mesh = new SphereMesh { Radius = 0.95f, Height = 1.9f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = flashMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_flash);
        _flash.Position = Vector3.Zero;
        _light = new OmniLight3D
        {
            Name = "LightningStrikeBoltLight",
            LightColor = Color,
            LightEnergy = 6.5f,
            OmniRange = 16f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        _light.Position = Vector3.Up * 1.2f;
    }

    private void AddBeam(Vector3 a, Vector3 b, float radius, Material material)
    {
        Vector3 delta = b - a;
        float length = delta.Length();
        if (length <= 0.001f) return;
        Vector3 dir = delta / length;
        Basis basis = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f
            ? Basis.Identity
            : new Basis(new Quaternion(Vector3.Up, dir));
        var mesh = new MeshInstance3D
        {
            Name = "LightningStrikeBeam",
            Transform = new Transform3D(basis, (a + b) * 0.5f),
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = length,
                RadialSegments = 6,
                Rings = 1,
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mesh);
        _meshes.Add(mesh);
    }

    public override void _Process(double delta)
    {
        if (Finished) return;
        AgeSeconds += (float)delta;
        float t = Mathf.Clamp(AgeSeconds / Mathf.Max(0.05f, LifeSeconds), 0f, 1f);
        float alpha = 1f - t;
        foreach (StandardMaterial3D mat in _materials)
        {
            Color color = mat.AlbedoColor;
            color.A = mat == _materials[^1]
                ? alpha * 0.75f
                : mat == _materials[1] ? alpha * 0.32f : alpha * 0.95f;
            mat.AlbedoColor = color;
            mat.EmissionEnergyMultiplier = 0.5f + alpha * 4.2f;
        }
        if (_flash != null && GodotObject.IsInstanceValid(_flash))
        {
            float flashScale = 0.6f + t * 1.8f;
            _flash.Scale = Vector3.One * flashScale;
            _flash.Visible = alpha > 0.02f;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 6.5f * alpha;
        foreach (MeshInstance3D mesh in _meshes)
            if (GodotObject.IsInstanceValid(mesh))
                mesh.Visible = alpha > 0.02f;
        if (t >= 1f)
        {
            Finished = true;
            QueueFree();
        }
    }
}
