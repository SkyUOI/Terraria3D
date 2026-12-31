using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Tome of Infinite Wisdom right-click alternate fire: vanilla Projectile 704.
/// A towering stack of Projectile_704 60x60 swirl sprites (3D rendering of vanilla
/// Main.DrawProjectiles case 704's twisted column) travels horizontally at 11 px/tick,
/// lives 300 ticks (5 s), and repeatedly damages hostiles within its 60x210 px hitbox.
/// </summary>
public partial class Dd2Tornado : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public Vector3 Velocity => Direction * Speed;
    public int Damage { get; set; } = 63;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 2f;
    public DamageType Kind { get; set; } = DamageType.Magic;
    public float LifeSeconds { get; set; } = 5f;
    public float Speed { get; set; } = 5.5f;
    public float RepeatHitCooldownSeconds { get; set; } = 0.5f;
    public int HitCount { get; private set; }

    private const int LayerCount = 11;
    private const float LayerSpacing = 0.56f;
    private const float BaseY = 0.55f;
    private const float SpriteSize = 1.875f; // 60 px at 0.03125 m/px

    private readonly List<MeshInstance3D> _layers = [];
    private readonly List<StandardMaterial3D> _materials = [];
    private float _age;
    private float _hitTimer = 0.1f;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_tornado");
        var texture = LocalAssets.Image("Projectile_704");
        for (int i = 0; i < LayerCount; i++)
        {
            float t = i / (float)(LayerCount - 1);
            Color tint = i % 3 == 0
                ? new Color(0.58f, 0.72f, 1f, 0.78f)
                : new Color(0.95f, 0.86f, 0.66f, 0.86f);
            var material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = tint,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                NoDepthTest = false,
            };
            float scale = Mathf.Lerp(0.85f, 1.12f, Mathf.Sin(t * Mathf.Pi));
            var layer = new MeshInstance3D
            {
                Name = $"TornadoLayer{i}",
                Mesh = new QuadMesh { Size = new Vector2(SpriteSize, SpriteSize) },
                Position = new Vector3(0f, BaseY + i * LayerSpacing, 0f),
                Scale = new Vector3(scale, 1f, scale),
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(layer);
            _layers.Add(layer);
            _materials.Add(material);
        }
        _light = new OmniLight3D
        {
            Name = "TornadoLight",
            Position = new Vector3(0f, 2.6f, 0f),
            LightColor = new Color(0.78f, 0.78f, 0.66f),
            LightEnergy = 1.8f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        Vector3 flat = Direction;
        flat.Y = 0f;
        if (flat.LengthSquared() > 0.001f)
            flat = flat.Normalized();
        GlobalPosition += flat * Speed * dt;
        _hitTimer -= dt;
        if (_hitTimer <= 0f)
        {
            _hitTimer = Mathf.Max(0.05f, RepeatHitCooldownSeconds);
            ApplyAreaDamage();
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        float fade = _age > LifeSeconds - 1f ? Mathf.Clamp((LifeSeconds - _age) / 1f, 0f, 1f) : 1f;
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            float phase = _age * 5.4f + i * 0.85f;
            float radius = 0.16f * (0.4f + i * 0.08f);
            layer.Position = new Vector3(Mathf.Sin(phase) * radius, BaseY + i * LayerSpacing, Mathf.Cos(phase * 0.7f) * radius);
            var mat = _materials[i];
            Color baseTint = i % 3 == 0 ? new Color(0.58f, 0.72f, 1f, 0.78f) : new Color(0.95f, 0.86f, 0.66f, 0.86f);
            baseTint.A *= fade;
            mat.AlbedoColor = baseTint;
        }
        if (_light != null)
            _light.LightEnergy = 1.8f * fade;
    }

    private void ApplyAreaDamage()
    {
        bool hitAny = false;
        Vector3 origin = GlobalPosition;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 delta = entity.GlobalPosition - origin;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (Mathf.Abs(center.X - origin.X) > 1.25f || Mathf.Abs(center.Z - origin.Z) > 1.25f) continue;
            if (center.Y < origin.Y - 0.8f || center.Y > origin.Y + 6.4f) continue;
            Vector3 kb = new(delta.X, 0f, delta.Z);
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
            {
                hitAny = true;
                HitCount++;
            }
        }
        _ = hitAny;
    }
}
