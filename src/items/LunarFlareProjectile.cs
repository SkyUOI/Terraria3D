using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Lunar Flare (vanilla projectile 645): one of three teal flares falling from the sky to
/// the aimed point, then bursting in a 2.2 m magic AoE using the authentic 7-frame
/// Projectile_645 sprite. Magic hits can trigger Nebula armor booster drops.
/// </summary>
public partial class LunarFlareProjectile : Node3D
{
    public const string FlareSpriteName = "Projectile_645";
    public const int FlareFrames = 7;
    public const float ExplosionRadius = 2.2f;

    public Player? OwnerPlayer { get; set; }
    public Vector3 StartPosition { get; set; }
    public Vector3 TargetPosition { get; set; }
    public int Damage { get; set; } = 100;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 4.5f;
    public bool HasExploded { get; private set; }
    public int HitCount { get; private set; }

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private float _age;
    private float _explodeTimer;
    private const float FallSpeed = 26f;
    private const float ExplosionVisualSeconds = 0.5f;

    public override void _Ready()
    {
        AddToGroup("lunar_flare_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(FlareSpriteName, FlareFrames);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "FlareSprite",
                SpriteName = FlareSpriteName,
                TotalFrames = FlareFrames,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.041f,
                BottomOffsetY = -frames[0].Height * 0.041f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
        }
        _light = new OmniLight3D
        {
            Name = "FlareLight",
            LightColor = new Color(0.45f, 1.0f, 0.84f),
            LightEnergy = 2.2f,
            OmniRange = 8.0f,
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
            Vector3 pos = GlobalPosition;
            pos.Y -= FallSpeed * dt;
            float towardX = Mathf.Lerp(pos.X, TargetPosition.X, Mathf.Clamp(dt * 3.5f, 0f, 1f));
            float towardZ = Mathf.Lerp(pos.Z, TargetPosition.Z, Mathf.Clamp(dt * 3.5f, 0f, 1f));
            pos.X = towardX;
            pos.Z = towardZ;
            if (pos.Y <= TargetPosition.Y)
            {
                GlobalPosition = TargetPosition;
                Explode();
                return;
            }
            GlobalPosition = pos;
            if (_sprite != null)
                _sprite.ShowFrame(((int)(_age * 14f)) % 2);
            return;
        }

        _explodeTimer -= dt;
        float progress = 1f - Mathf.Clamp(_explodeTimer / ExplosionVisualSeconds, 0f, 1f);
        if (_sprite != null)
        {
            int frame = 2 + Mathf.Min(4, (int)(progress * 5f));
            _sprite.ShowFrame(frame);
            _sprite.Scale = Vector3.One * Mathf.Lerp(0.9f, 1.25f, progress);
        }
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(3.2f, 0f, progress);
        if (_explodeTimer <= 0f)
            QueueFree();
    }

    private void Explode()
    {
        HasExploded = true;
        _explodeTimer = ExplosionVisualSeconds;
        if (_sprite != null)
        {
            _sprite.ShowFrame(2);
            _sprite.Scale = Vector3.One * 0.9f;
        }
        if (_light != null)
        {
            _light.LightEnergy = 3.2f;
            _light.OmniRange = ExplosionRadius * 3.0f;
        }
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
            entity.TakeDamage(Damage, kb, Knockback, DamageType.Magic, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
            {
                HitCount++;
                OwnerPlayer?.OnMagicProjectileHit(center);
                OwnerPlayer?.TrySpawnManaCloakStarProc(center);
            }
        }
    }
}
