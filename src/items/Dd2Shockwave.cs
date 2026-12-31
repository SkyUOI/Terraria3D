using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Delayed melee shockwave for Sleepy Octopod's Projectile 698 ground impact.
/// Shows a brief telegraph, then damages all hostiles inside the ground radius once
/// with Melee damage and an expanding emerald ring.
/// </summary>
public partial class Dd2Shockwave : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public int Damage { get; set; } = 150;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 6.5f;
    public float Radius { get; set; } = 2.34375f;
    public float Delay { get; set; } = 0.4f;
    public int BonusCritChance { get; set; } = 25;
    public int HitCount { get; private set; }
    public bool Applied { get; private set; }

    private float _age;
    private float _ringAge;
    private MeshInstance3D? _ring;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("dd2_shockwave");
        _ring = new MeshInstance3D
        {
            Name = "ShockwaveRing",
            Mesh = new SphereMesh { Radius = 1f, Height = 0.35f },
            Scale = new Vector3(Radius * 0.35f, 0.08f, Radius * 0.35f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.35f, 1f, 0.55f, 0.28f),
                EmissionEnabled = true,
                Emission = new Color(0.25f, 0.95f, 0.42f),
                EmissionEnergyMultiplier = 1.8f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            Position = new Vector3(0f, 0.12f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_ring);
        _light = new OmniLight3D
        {
            Name = "ShockwaveLight",
            Position = new Vector3(0f, 0.8f, 0f),
            LightColor = new Color(0.35f, 1f, 0.55f),
            LightEnergy = 2.2f,
            OmniRange = Radius * 1.4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (!Applied && _age >= Delay)
        {
            Applied = true;
            _ringAge = 0f;
            ApplyDamage();
        }
        if (Applied)
        {
            _ringAge += dt;
            float progress = Mathf.Clamp(_ringAge / 0.28f, 0f, 1f);
            if (_ring != null)
            {
                float s = Mathf.Lerp(Radius * 0.35f, Radius, progress);
                _ring.Scale = new Vector3(s, 0.08f, s);
                if (_ring.MaterialOverride is StandardMaterial3D mat)
                    mat.AlbedoColor = new Color(0.35f, 1f, 0.55f, 0.28f * (1f - progress));
            }
            if (_light != null)
                _light.LightEnergy = Mathf.Lerp(2.2f, 0f, progress);
            if (_ringAge >= 0.28f)
                QueueFree();
        }
    }

    private void ApplyDamage()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            // Still works as a visual-only effect in isolated tests/showcases.
        }
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 delta = entity.GlobalPosition - GlobalPosition;
            if (delta.X * delta.X + delta.Z * delta.Z > Radius * Radius) continue;
            if (Mathf.Abs(delta.Y) > Radius) continue;
            Vector3 kb = new(delta.X, 0f, delta.Z);
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, Knockback, DamageType.Melee, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }
}
