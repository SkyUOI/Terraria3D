using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Glowing 3D Terraria magic / sword-beam projectile (Wand of Sparking, Gem Staffs,
/// Water Bolt, Starfury, Terra Blade beam, Meowmere). Deals <see cref="DamageType.Magic"/>
/// or <see cref="DamageType.Melee"/> damage with optional piercing and light trail.
/// </summary>
public partial class MagicProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 16;
    public int PierceRemaining { get; set; } = 1;
    public float GravityScale { get; set; } = 0f;
    public Color BoltColor { get; set; } = new(0.35f, 0.72f, 1.0f);
    public DamageType Kind { get; set; } = DamageType.Magic;
    public Player? OwnerPlayer { get; set; }
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;
    public float LifeSeconds { get; set; } = 3.5f;
    public float HomingRange { get; set; }
    public float HomingSpeed { get; set; } = 15f;
    public float HomingTurn { get; set; } = 0.075f;
    public float RepeatHitCooldownSeconds { get; set; }
    public int ArmorPenetration { get; set; }
    public float CollisionRadius { get; set; } = 0.55f;

    private float _age;
    private readonly HashSet<ulong> _hitIds = new();
    private readonly Dictionary<ulong, float> _nextRepeatHit = new();

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("magic_projectile");

        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                AddChild(new Hd2dSprite
                {
                    Name = "ProjectileSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    SheetColumns = 1,
                    SheetRows = Mathf.Max(1, SpriteFrames),
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = count > 1 ? count : 0,
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                    AlwaysAnimate = count > 1,
                });
            }
        }
        if (GetChildCount() == 0)
        {
            var mesh = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.6f,
                    Roughness = 0.2f,
                },
            };
            AddChild(mesh);
        }

        AddChild(new OmniLight3D
        {
            LightColor = BoltColor,
            LightEnergy = 2.0f,
            OmniRange = 5.5f,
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

        if (GravityScale > 0f)
            Velocity += Vector3.Down * (9.8f * GravityScale * dt);

        if (HomingRange > 0f)
        {
            Entity? homingTarget = null;
            float bestDistance = HomingRange;
            foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            {
                float d = candidate.GlobalPosition.DistanceTo(GlobalPosition);
                if (d < bestDistance && d > 0.05f)
                {
                    bestDistance = d;
                    homingTarget = candidate;
                }
            }
            if (homingTarget != null)
            {
                Vector3 toTarget = homingTarget.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
                float dist = toTarget.Length();
                if (dist > 0.75f)
                {
                    Vector3 desired = toTarget / dist * HomingSpeed;
                    float alpha = 1f - Mathf.Pow(1f - Mathf.Clamp(HomingTurn, 0f, 1f), dt * 60f);
                    Velocity = Velocity.Lerp(desired, Mathf.Clamp(alpha, 0f, 1f));
                }
            }
        }

        Vector3 nextPos = GlobalPosition + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var sphere = new SphereShape3D { Radius = CollisionRadius };
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = sphere,
                Transform = new Transform3D(Basis.Identity, nextPos),
                CollisionMask = 1,
            };
            foreach (var hit in space.IntersectShape(query))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (collider is entities.npcs.Npc)
                    continue;
                ulong id = collider.GetInstanceId();
                if (RepeatHitCooldownSeconds > 0f)
                {
                    if (_nextRepeatHit.TryGetValue(id, out float nextHit) && _age < nextHit)
                        continue;
                    _nextRepeatHit[id] = _age + RepeatHitCooldownSeconds;
                }
                else
                {
                    if (!_hitIds.Add(id))
                        continue;
                }

                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int appliedDamage = Damage;
                if (appliedDamage > 0 && ArmorPenetration > 0 && collider is Entity hitEntity &&
                    hitEntity.Health != null && hitEntity.Health.Defense > 0)
                {
                    int ignored = System.Math.Min(ArmorPenetration, hitEntity.Health.Defense);
                    appliedDamage += (int)System.Math.Ceiling(ignored * 0.5f);
                }
                if (appliedDamage > 0)
                    target.TakeDamage(appliedDamage, kb, 4.5f, Kind);
                if (Kind == DamageType.Magic && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                {
                    Vector3 hitPos = collider is Node3D node ? node.GlobalPosition + Vector3.Up * 0.8f : nextPos;
                    OwnerPlayer.OnMagicProjectileHit(hitPos);
                }
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    QueueFree();
                    return;
                }
            }
        }

        GlobalPosition = nextPos;
    }
}
