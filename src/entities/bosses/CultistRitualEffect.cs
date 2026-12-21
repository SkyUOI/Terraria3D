using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Lunatic Cultist ritual projectile 490 (aiStyle 89) visual: a brilliant
/// golden arcane sigil centred on the ring of Cultist decoys. It fades in over the
/// first half-second, remains for the 300-tick summon window and fades out as the
/// Phantasm Dragon is called. Purely presentational; the boss drives the timings.
/// </summary>
public partial class CultistRitualEffect : Node3D
{
    public Boss? OwnerBoss { get; set; }
    public int MaxAgeTicks { get; set; } = 320;
    public bool DragonSpawned { get; set; }
    public float Opacity { get; private set; }
    public int VisualRingCount => 3;

    private float _ageTicks;
    private float _spin;
    private OmniLight3D? _light;
    private readonly System.Collections.Generic.List<StandardMaterial3D> _materials = [];

    public override void _Ready()
    {
        AddToGroup("cultist_ritual");
        Name = "CultistRitualSigil";
        BuildVisual();
    }

    private StandardMaterial3D MakeGoldMaterial(float alpha)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.82f, 0.28f, alpha),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.78f, 0.24f),
            EmissionEnergyMultiplier = 2.4f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };
        _materials.Add(material);
        return material;
    }

    private void BuildVisual()
    {
        // Three concentric rotating gold rings echo the vanilla 490 spinning sigil.
        var outer = new MeshInstance3D
        {
            Name = "SigilOuterRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.92f,
                OuterRadius = 1.06f,
                Rings = 72,
                RingSegments = 8,
            },
            MaterialOverride = MakeGoldMaterial(0.75f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        outer.Scale = new Vector3(4.4f, 0.08f, 4.4f);
        outer.Position = Vector3.Up * 0.14f;
        AddChild(outer);

        var middle = new MeshInstance3D
        {
            Name = "SigilMiddleRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.82f,
                OuterRadius = 0.9f,
                Rings = 6,
                RingSegments = 6,
            },
            MaterialOverride = MakeGoldMaterial(0.62f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        middle.Scale = new Vector3(3.1f, 0.06f, 3.1f);
        middle.Position = Vector3.Up * 0.16f;
        AddChild(middle);

        var inner = new MeshInstance3D
        {
            Name = "SigilInnerRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.7f,
                OuterRadius = 0.82f,
                Rings = 32,
                RingSegments = 6,
            },
            MaterialOverride = MakeGoldMaterial(0.58f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        inner.Scale = new Vector3(2.0f, 0.06f, 2.0f);
        inner.Position = Vector3.Up * 0.18f;
        AddChild(inner);

        _light = new OmniLight3D
        {
            Name = "SigilLight",
            Position = Vector3.Up * 0.8f,
            LightColor = new Color(1f, 0.78f, 0.3f),
            LightEnergy = 2.2f,
            OmniRange = 10f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (OwnerBoss != null && (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead))
        {
            QueueFree();
            return;
        }
        _ageTicks = Mathf.Min(MaxAgeTicks, _ageTicks + dt * 60f);
        _spin += dt * (DragonSpawned ? 3.4f : 1.8f);
        Rotation = new Vector3(0f, _spin, 0f);

        // Vanilla projectile 490 fades in (alpha -> 0) over ~25 ticks, shines through
        // tick 300, then fades out over the final 20 ticks.
        float fadeIn = Mathf.Clamp(_ageTicks / 22f, 0f, 1f);
        float fadeOut = 1f - Mathf.Clamp((_ageTicks - 285f) / 35f, 0f, 1f);
        Opacity = Mathf.Clamp(fadeIn * fadeOut, 0f, 1f);
        float pulse = 0.82f + Mathf.Sin(_spin * 2.2f) * 0.18f;
        foreach (var material in _materials)
        {
            var color = material.AlbedoColor;
            color.A = Opacity * 0.72f * pulse;
            material.AlbedoColor = color;
            material.EmissionEnergyMultiplier = 1.4f + Opacity * 1.8f;
        }
        if (_light != null)
            _light.LightEnergy = 0.4f + Opacity * 2.4f * (DragonSpawned ? 1.2f : 1f);
        if (_ageTicks >= MaxAgeTicks)
            QueueFree();
    }
}
