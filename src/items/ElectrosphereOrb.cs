using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Stationary Post-Kill electrosphere (vanilla Projectile 443): 4-frame 102x102 spinning
/// electric field that repeatedly zaps nearby hostiles for the launcher's ranged damage
/// (8-tick per-target immunity from Projectile.Damage_PVE case 443) before dissipating.
/// </summary>
public partial class ElectrosphereOrb : Node3D
{
    public const float Radius = 1.65f;
    public const float RepeatHitSeconds = 8f / 60f;
    public Player? OwnerPlayer { get; set; }
    public int Damage { get; set; } = 40;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 2f;
    public float LifeSeconds { get; set; } = 2.5f;
    public int HitCount { get; private set; }
    public string SpriteName => "Projectile_443";
    public int SpriteFrames => 4;

    private readonly Dictionary<ulong, float> _nextHit = new();
    private float _age;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("electrosphere_orb");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 4);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "ElectrosphereOrbSprite",
                SpriteName = SpriteName,
                TotalFrames = 4,
                SheetColumns = 1,
                SheetRows = 4,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 4,
                AnimationFps = 12f,
                PixelWorldSize = 0.032f,
                BottomOffsetY = -frames[0].Height * 0.032f * 0.5f,
                AlwaysAnimate = true,
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "ElectrosphereOrbLight",
            LightColor = new Color(0.35f, 0.72f, 1f),
            LightEnergy = 2.6f,
            OmniRange = 8f,
            ShadowEnabled = false,
        });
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
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 center = GlobalPosition;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || entity.IsDead) continue;
            float distance = (entity.GlobalPosition + Vector3.Up * 0.7f).DistanceTo(center);
            if (distance > Radius) continue;
            ulong id = entity.GetInstanceId();
            if (_nextHit.TryGetValue(id, out float next) && _age < next) continue;
            _nextHit[id] = _age + RepeatHitSeconds;
            Vector3 kb = entity.GlobalPosition - center;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, Knockback, DamageType.Ranged, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }

    public override void _Process(double delta)
    {
        float fade = Mathf.Clamp((LifeSeconds - _age) / 0.25f, 0f, 1f);
        Scale = Vector3.One * Mathf.Lerp(0.85f, 1.0f, fade);
    }
}
