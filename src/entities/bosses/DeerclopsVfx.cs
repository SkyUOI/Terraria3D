using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Lightweight snow/ice dust burst for Deerclops footsteps, ice spikes, rubble launch and
/// death. Vanilla dust colors are approximated with unshaded alpha-fading 3D puffs.
/// </summary>
public partial class DeerclopsDustBurst : Node3D
{
    private sealed class Puff
    {
        public MeshInstance3D Node = null!;
        public StandardMaterial3D Material = null!;
        public Vector3 Velocity;
        public float Spin;
        public float BaseScale = 1f;
    }

    private readonly List<Puff> _puffs = [];
    private Color _color = new(0.92f, 0.97f, 1f, 1f);
    private float _age;
    private float _duration = 0.55f;

    public int PuffCount => _puffs.Count;
    public float AgeSeconds => _age;
    public float DurationSeconds => _duration;
    public string DustColorHex => _color.ToHtml(false);

    public static DeerclopsDustBurst Spawn(Node parent, Vector3 worldPosition, int count,
        Color color, float speed = 2.2f, float spread = 0.65f, float duration = 0.55f, float scale = 0.14f,
        string group = "deerclops_dust")
    {
        var burst = new DeerclopsDustBurst
        {
            Name = "DeerclopsDustBurst",
            _color = color,
            _duration = Mathf.Max(0.12f, duration),
        };
        var mesh = new BoxMesh { Size = Vector3.One * Mathf.Max(0.02f, scale) };
        for (int i = 0; i < count; i++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            float radial = (float)GD.RandRange(0.25, 1.0) * spread;
            float verticalOffset = (float)GD.RandRange(-0.15, 0.35) * spread;
            float baseScale = (float)GD.RandRange(0.65, 1.35);
            var material = new StandardMaterial3D
            {
                AlbedoColor = color,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 0.65f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            };
            var puff = new MeshInstance3D
            {
                Name = $"Puff_{i}",
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Scale = Vector3.One * baseScale,
                Position = new Vector3(Mathf.Cos(angle) * radial, verticalOffset, Mathf.Sin(angle) * radial),
            };
            burst._puffs.Add(new Puff
            {
                Node = puff,
                Material = material,
                Velocity = new Vector3(Mathf.Cos(angle) * radial, (float)GD.RandRange(0.35, 1.0) * speed * 0.55f,
                    Mathf.Sin(angle) * radial) * speed,
                Spin = (float)GD.RandRange(-3.0, 3.0),
                BaseScale = baseScale,
            });
            burst.AddChild(puff);
        }
        parent.AddChild(burst);
        burst.GlobalPosition = worldPosition;
        burst.AddToGroup(group);
        return burst;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        float t = Mathf.Clamp(_age / Mathf.Max(0.01f, _duration), 0f, 1f);
        float fade = 1f - t;
        foreach (var puff in _puffs)
        {
            if (!GodotObject.IsInstanceValid(puff.Node)) continue;
            puff.Node.GlobalPosition += puff.Velocity * dt;
            puff.Velocity += Vector3.Down * 3.4f * dt;
            puff.Velocity *= Mathf.Pow(0.22f, dt);
            puff.Node.RotateY(puff.Spin * dt);
            puff.Node.Scale = Vector3.One * puff.BaseScale * Mathf.Lerp(1f, 0.35f, t);
            var c = puff.Material.AlbedoColor;
            puff.Material.AlbedoColor = new Color(c.R, c.G, c.B, fade * 0.9f);
        }
        if (_age >= _duration)
            QueueFree();
    }
}
