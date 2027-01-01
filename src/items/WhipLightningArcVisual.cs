using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Visual-only Electric Eel (EelWhip 5478) tag proc chain arc. Vanilla requests
/// ParticleOrchestraType.BlueLightningSmallLong between the tagged target and each
/// chained NPC; in 3D this renders as emissive cyan/white cylinder beams with an
/// additive glow between the two entity centers and fades over 0.22s.
/// </summary>
public partial class WhipLightningArcVisual : Node3D
{
    public Vector3 StartWorld { get; set; }
    public Vector3 EndWorld { get; set; }
    public float LifeSeconds { get; set; } = 0.22f;
    public int SegmentCount => _meshes.Count;
    public float AgeSeconds { get; private set; }
    public bool Finished { get; private set; }

    private readonly List<MeshInstance3D> _meshes = new();
    private readonly List<StandardMaterial3D> _materials = new();
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_tag_lightning_arc");
        AddToGroup("whip_tag_proc");
        var core = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.8f, 0.96f, 1f, 0.95f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.3f, 0.72f, 1f),
            EmissionEnergyMultiplier = 4f,
        };
        var glow = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.62f, 1f, 0.32f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.25f, 0.62f, 1f),
            EmissionEnergyMultiplier = 2.4f,
        };
        _materials.Add(core);
        _materials.Add(glow);
        Vector3 mid = (StartWorld + EndWorld) * 0.5f;
        GlobalPosition = mid;
        Vector3 a = StartWorld - mid;
        Vector3 b = EndWorld - mid;
        Vector3 delta = b - a;
        float length = delta.Length();
        if (length > 0.01f)
        {
            Vector3 dir = delta / length;
            foreach ((float radius, StandardMaterial3D mat) in new[]
            {
                (0.035f, core), (0.11f, glow),
            })
            {
                Basis basis = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f
                    ? Basis.Identity
                    : new Basis(new Quaternion(Vector3.Up, dir));
                var mesh = new MeshInstance3D
                {
                    Name = "WhipLightningArcBeam",
                    Transform = new Transform3D(basis, (a + b) * 0.5f),
                    Mesh = new CylinderMesh
                    {
                        TopRadius = radius,
                        BottomRadius = radius,
                        Height = length,
                        RadialSegments = 6,
                        Rings = 1,
                    },
                    MaterialOverride = mat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(mesh);
                _meshes.Add(mesh);
            }
        }
        _light = new OmniLight3D
        {
            Name = "WhipLightningArcLight",
            LightColor = new Color(0.25f, 0.62f, 1f),
            LightEnergy = 2.8f,
            OmniRange = 6f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        if (Finished) return;
        AgeSeconds += (float)delta;
        float t = Mathf.Clamp(AgeSeconds / Mathf.Max(0.03f, LifeSeconds), 0f, 1f);
        float alpha = 1f - t;
        if (_materials.Count >= 2)
        {
            _materials[0].AlbedoColor = new Color(0.8f, 0.96f, 1f, alpha * 0.95f);
            _materials[1].AlbedoColor = new Color(0.25f, 0.62f, 1f, alpha * 0.32f);
        }
        foreach (MeshInstance3D mesh in _meshes)
            if (GodotObject.IsInstanceValid(mesh)) mesh.Visible = alpha > 0.02f;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 2.8f * alpha;
        if (t >= 1f)
        {
            Finished = true;
            QueueFree();
        }
    }
}
