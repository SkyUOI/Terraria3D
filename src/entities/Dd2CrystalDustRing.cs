using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Eternia Crystal AI_105 victory radial dust ring: vanilla spawns 120 Dust type 264
/// particles per snap tick at radius (810 - ai0) px, moving inward 14 + 5*(ai0/600) + 8*r.
/// Fixed-Z side-view mapping: circle in world X/Y around the crystal center.
/// </summary>
public partial class Dd2CrystalDustRing : Node3D
{
    private const float Pixel = 0.03125f;
    private const float Lifetime = 0.55f;
    private sealed class Particle
    {
        public MeshInstance3D Node = null!;
        public float Angle;
        public float Radius;
        public float Speed;
    }

    private readonly System.Collections.Generic.List<Particle> _particles = [];
    private StandardMaterial3D? _material;
    private float _age;
    private float _baseSpeed;
    private float _duration = Lifetime;

    public int ParticleCount => _particles.Count;

    public static Dd2CrystalDustRing Spawn(Node parent, Vector3 worldCenter,
        float radiusWorld, float ai0, int count = 120)
    {
        var ring = new Dd2CrystalDustRing();
        var mesh = new BoxMesh { Size = Vector3.One * 0.10f };
        ring._baseSpeed = (14f + 5f * (ai0 / 600f)) * Pixel * 60f;
        ring._material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 1f, 1f, 0.75f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = new Color(1f, 1f, 1f),
            EmissionEnergyMultiplier = 0.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        for (int i = 0; i < count; i++)
        {
            float angle = (float)i / count * Mathf.Tau;
            var particle = new MeshInstance3D
            {
                Mesh = mesh,
                MaterialOverride = ring._material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(Mathf.Cos(angle) * radiusWorld, Mathf.Sin(angle) * radiusWorld, 0f),
            };
            ring.AddChild(particle);
            float r = (float)GD.RandRange(14f, 22f) * Pixel * 60f;
            ring._particles.Add(new Particle
            {
                Node = particle,
                Angle = angle,
                Radius = radiusWorld,
                Speed = ring._baseSpeed + r,
            });
        }
        parent.AddChild(ring);
        ring.GlobalPosition = worldCenter;
        ring.AddToGroup("dd2_crystal_dust");
        return ring;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        float t = Mathf.Clamp(_age / Mathf.Max(0.01f, _duration), 0f, 1f);
        foreach (var particle in _particles)
        {
            particle.Radius = Mathf.Max(0f, particle.Radius - particle.Speed * dt);
            if (GodotObject.IsInstanceValid(particle.Node))
                particle.Node.Position = new Vector3(
                    Mathf.Cos(particle.Angle) * particle.Radius,
                    Mathf.Sin(particle.Angle) * particle.Radius,
                    0f);
        }
        if (_material != null)
        {
            var color = _material.AlbedoColor;
            color.A = Mathf.Lerp(0.75f, 0f, t);
            _material.AlbedoColor = color;
        }
        if (_age >= _duration)
            QueueFree();
    }
}
