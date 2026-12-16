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
    public float AirborneDamageMultiplier { get; set; } = 1f;
    public int SplitOnHitCount { get; set; }
    public int SplitDamage { get; set; }
    public float SplitSpreadRadians { get; set; } = Mathf.Pi / 2f;
    public float SplitSpeed { get; set; } = 11.25f;
    public string SplitSpriteName { get; set; } = "";
    public int SplitSpriteFrames { get; set; } = 1;
    public float SplitPixelWorldSize { get; set; } = 0.03125f;
    public float SplitGravityScale { get; set; }
    public float SplitLifeSeconds { get; set; } = 3.5f;

    // On-hit child projectiles (Horseman's Blade pumpkins 321, North Pole snowflakes 344, etc.).
    public int SpawnOnHitCount { get; set; }
    public string SpawnOnHitSprite { get; set; } = "";
    public int SpawnOnHitFrames { get; set; } = 1;
    public float SpawnOnHitPixel { get; set; } = 0.032f;
    public float SpawnOnHitFps { get; set; } = 10f;
    public int SpawnOnHitDamage { get; set; }
    public DamageType SpawnOnHitKind { get; set; } = DamageType.Melee;
    public float SpawnOnHitSpeed { get; set; } = 8f;
    public float SpawnOnHitGravity { get; set; }
    public float SpawnOnHitLife { get; set; } = 3.5f;
    public int SpawnOnHitPierce { get; set; } = 1;
    public float SpawnOnHitHomingRange { get; set; }
    public float SpawnOnHitHomingSpeed { get; set; } = 15f;
    public float SpawnOnHitHomingTurn { get; set; } = 0.08f;
    public float SpawnOnHitCollisionRadius { get; set; } = 0.55f;
    public bool SpawnOnHitAroundOwner { get; set; }
    public float SpawnOnHitOwnerRadius { get; set; } = 3.5f;
    public float SpawnOnHitSpreadRadians { get; set; } = 0.5f;

    // Periodic side-projectiles (Christmas Tree Sword OrnamentStar 907 fires Projectile 335 shards).
    public string PeriodicChildSprite { get; set; } = "";
    public int PeriodicChildFrames { get; set; } = 1;
    public float PeriodicChildPixel { get; set; } = 0.032f;
    public float PeriodicChildInterval { get; set; } = 10f / 60f;
    public int PeriodicChildDamage { get; set; }
    public float PeriodicChildSpeed { get; set; } = 8f;
    public float PeriodicChildGravity { get; set; } = 0.5f;
    public float PeriodicChildLife { get; set; } = 2.5f;
    public float PeriodicChildMaxAge { get; set; } = 50f / 60f;
    public float PeriodicChildSideAngle { get; set; } = Mathf.Pi / 2f;

    private float _age;
    private readonly HashSet<ulong> _hitIds = new();
    private readonly Dictionary<ulong, float> _nextRepeatHit = new();
    private float _periodicSpawnTimer;
    private int _periodicIndex;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("magic_projectile");
        _periodicSpawnTimer = PeriodicChildInterval;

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

        if (!string.IsNullOrEmpty(PeriodicChildSprite) && PeriodicChildInterval > 0f &&
            PeriodicChildDamage > 0 && _age <= PeriodicChildMaxAge)
        {
            _periodicSpawnTimer -= dt;
            int guard = 0;
            while (_periodicSpawnTimer <= 0f && guard++ < 4)
            {
                _periodicSpawnTimer += PeriodicChildInterval;
                SpawnPeriodicChild();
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
                if (appliedDamage > 0 && AirborneDamageMultiplier > 1f &&
                    OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
                    collider is Node3D airborneBody &&
                    airborneBody.GlobalPosition.Y > OwnerPlayer.GlobalPosition.Y + 1.0f)
                    appliedDamage = (int)System.Math.Round(appliedDamage * AirborneDamageMultiplier);
                if (appliedDamage > 0)
                    target.TakeDamage(appliedDamage, kb, 4.5f, Kind);
                if (SpawnOnHitCount > 0 && !string.IsNullOrEmpty(SpawnOnHitSprite) && SpawnOnHitDamage > 0)
                {
                    Vector3 childOrigin = collider is Node3D hitNode
                        ? hitNode.GlobalPosition + Vector3.Up * 0.8f
                        : nextPos;
                    SpawnOnHitChildren(childOrigin);
                }
                if (SplitOnHitCount > 0 && SplitDamage > 0)
                    SpawnSplitShards(nextPos, kb);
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

    private void SpawnOnHitChildren(Vector3 hitPos)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 ownerPos = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition
            : hitPos;
        for (int i = 0; i < SpawnOnHitCount; i++)
        {
            Vector3 origin;
            Vector3 dir;
            if (SpawnOnHitAroundOwner)
            {
                float angle = i * Mathf.Tau / Mathf.Max(1, SpawnOnHitCount) + (float)GD.RandRange(0.0, 0.6f);
                origin = ownerPos + new Vector3(Mathf.Cos(angle) * SpawnOnHitOwnerRadius,
                    1.3f + (i % 2) * 1.0f, Mathf.Sin(angle) * SpawnOnHitOwnerRadius);
                Vector3 toTarget = hitPos - origin;
                dir = toTarget.LengthSquared() > 0.001f ? toTarget.Normalized() : Vector3.Forward;
                dir = dir.Rotated(Vector3.Up, (float)GD.RandRange(-0.15f, 0.15f));
            }
            else
            {
                float angle = i * Mathf.Tau / Mathf.Max(1, SpawnOnHitCount) + (float)GD.RandRange(-0.3f, 0.3f);
                origin = hitPos + new Vector3(Mathf.Cos(angle) * 0.35f, 0.2f + (GD.Randf() - 0.5f) * 0.3f,
                    Mathf.Sin(angle) * 0.35f);
                dir = new Vector3(Mathf.Cos(angle), 0.35f, Mathf.Sin(angle)).Normalized();
            }
            var child = new MagicProjectile
            {
                Name = "MoonEventChildProjectile",
                Velocity = dir * SpawnOnHitSpeed,
                Damage = SpawnOnHitDamage,
                PierceRemaining = Math.Max(1, SpawnOnHitPierce),
                GravityScale = SpawnOnHitGravity,
                BoltColor = BoltColor,
                Kind = SpawnOnHitKind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = SpawnOnHitSprite,
                SpriteFrames = SpawnOnHitFrames,
                SpritePixelWorldSize = SpawnOnHitPixel,
                SpriteFps = SpawnOnHitFps,
                LifeSeconds = SpawnOnHitLife,
                HomingRange = SpawnOnHitHomingRange,
                HomingSpeed = SpawnOnHitHomingSpeed,
                HomingTurn = SpawnOnHitHomingTurn,
                CollisionRadius = SpawnOnHitCollisionRadius,
            };
            main.AddChild(child);
            child.GlobalPosition = origin;
        }
    }

    private void SpawnPeriodicChild()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 dir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        float side = (_periodicIndex++ % 2 == 0) ? 1f : -1f;
        float angle = side * PeriodicChildSideAngle + (GD.Randf() - 0.5f) * 0.22f;
        Vector3 childDir = dir.Rotated(Vector3.Up, angle);
        var child = new MagicProjectile
        {
            Name = "MoonEventPeriodicChild",
            Velocity = childDir * PeriodicChildSpeed,
            Damage = PeriodicChildDamage,
            PierceRemaining = 1,
            GravityScale = PeriodicChildGravity,
            BoltColor = BoltColor,
            Kind = Kind,
            OwnerPlayer = OwnerPlayer,
            SpriteName = PeriodicChildSprite,
            SpriteFrames = PeriodicChildFrames,
            SpritePixelWorldSize = PeriodicChildPixel,
            SpriteFps = 12f,
            LifeSeconds = PeriodicChildLife,
            CollisionRadius = 0.45f,
        };
        main.AddChild(child);
        child.GlobalPosition = GlobalPosition;
    }

    private void SpawnSplitShards(Vector3 origin, Vector3 forward)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 up = Mathf.Abs(forward.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
        int count = SplitOnHitCount;
        for (int i = 0; i < count; i++)
        {
            float t = count <= 1 ? 0f : i / (float)(count - 1) - 0.5f;
            float angle = t * SplitSpreadRadians;
            Vector3 dir = forward.Rotated(up, angle);
            var shard = new MagicProjectile
            {
                Name = "AerialBaneShrapnel",
                Position = origin,
                Velocity = dir * SplitSpeed,
                Damage = SplitDamage,
                PierceRemaining = 1,
                GravityScale = SplitGravityScale,
                BoltColor = BoltColor,
                Kind = Kind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = SplitSpriteName,
                SpriteFrames = SplitSpriteFrames,
                SpritePixelWorldSize = SplitPixelWorldSize,
                SpriteFps = SpriteFps,
                LifeSeconds = SplitLifeSeconds,
                CollisionRadius = CollisionRadius,
            };
            main.AddChild(shard);
            shard.GlobalPosition = origin;
        }
    }
}
