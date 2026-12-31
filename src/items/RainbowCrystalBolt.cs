using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Rainbow Crystal sentry projectile / burst (vanilla projectile 644): flies to the
/// target point as an authentic Projectile_644 sprite, then explodes in a 2.2 m radius
/// rainbow burst dealing Summon damage once to each hostile inside.
/// </summary>
public partial class RainbowCrystalBolt : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public int Damage { get; set; } = 130;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public bool VisualOnly { get; set; }
    public Vector3 StartPosition { get; set; }
    public Vector3 TargetPosition { get; set; }
    public float TravelSeconds { get; set; } = 0.36f;
    public float ExplosionRadius { get; set; } = 2.2f;
    public Color BoltColor { get; set; } = new(0.8f, 0.7f, 1f);
    public bool HasExploded { get; private set; }
    public int HitCount { get; private set; }

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private float _age;
    private float _explodeTimer;

    public override void _Ready()
    {
        AddToGroup("sentry_bolt");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_644", 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "BoltSprite",
                SpriteName = "Projectile_644",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.022f,
                BottomOffsetY = -frames[0].Height * 0.022f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        _light = new OmniLight3D
        {
            Name = "BoltLight",
            LightColor = BoltColor,
            LightEnergy = 1.8f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        GlobalPosition = StartPosition;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (!HasExploded)
        {
            float progress = TravelSeconds > 0f ? Mathf.Clamp(_age / TravelSeconds, 0f, 1f) : 1f;
            float eased = progress * progress * (3f - 2f * progress);
            Vector3 pos = StartPosition.Lerp(TargetPosition, eased);
            pos.Y += Mathf.Sin(progress * Mathf.Pi) * 1.15f;
            GlobalPosition = pos;
            if (progress >= 1f)
                Explode();
            return;
        }
        _explodeTimer -= dt;
        float burst = 1f - Mathf.Clamp(_explodeTimer / 0.28f, 0f, 1f);
        Scale = Vector3.One * Mathf.Lerp(1.0f, 2.5f, burst);
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(3.2f, 0f, burst);
        if (_explodeTimer <= 0f)
            QueueFree();
    }

    private void Explode()
    {
        HasExploded = true;
        _explodeTimer = 0.28f;
        GlobalPosition = TargetPosition;
        if (_light != null)
        {
            _light.LightColor = new Color(1f, 0.72f, 1f);
            _light.LightEnergy = 3.2f;
            _light.OmniRange = ExplosionRadius * 2.8f;
        }
        if (VisualOnly) return;
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(TargetPosition) > ExplosionRadius + 0.55f)
                continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - TargetPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            entity.TakeDamage(Damage, kb, 5.0f, DamageType.Summon,
                DamageCalculator.RollHitCrit(false, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }
}
