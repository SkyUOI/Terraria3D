using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Ranged gun projectile: SDMG's high-speed bullet (sphere/tracer) or Celebration Mk2's
/// explosive rocket (authentic Projectile_714 7-frame sprite). Rockets detonate on impact
/// or lifetime expiry for an AoE Ranged hit; bullets pierce their configured targets.
/// </summary>
public partial class GunProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 85;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public Player? OwnerPlayer { get; set; }
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public int PierceRemaining { get; set; } = 1;
    public float Knockback { get; set; } = 3.5f;
    public Color BoltColor { get; set; } = new(1.0f, 0.86f, 0.35f);
    public float ExplosionRadius { get; set; }
    public float LifeSeconds { get; set; } = 3.0f;
    public float Gravity { get; set; }
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 14f;
    public float HomingRange { get; set; }
    public float HomingSpeed { get; set; } = 16f;
    public float HomingTurn { get; set; } = 0.09f;
    public Color ExplosionColor { get; set; } = new(1.0f, 0.62f, 0.2f);
    public int HitCount { get; private set; }
    public bool HasExploded { get; private set; }
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - _age);

    private readonly HashSet<ulong> _hitIds = new();
    private Node3D? _rocketRig;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;
    private float _explodeTimer;
    private bool _spriteRocket;
    private const float ExplosionVisualDuration = 0.28f;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        if (ExplosionRadius > 0f)
        {
            BuildRocketVisual();
        }
        else
        {
            bool builtSprite = false;
            if (!string.IsNullOrEmpty(SpriteName))
            {
                var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
                if (frames.Length > 0)
                {
                    int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                    AddChild(new Hd2dSprite
                    {
                        Name = "BulletSprite",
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
                    builtSprite = true;
                }
            }
            if (!builtSprite)
            {
                // SDMG bullet: glowing capsule tracer aligned along the firing direction.
                AddChild(new MeshInstance3D
                {
                    Name = "BulletMesh",
                    RotationDegrees = new Vector3(90f, 0f, 0f),
                    Mesh = new CapsuleMesh { Radius = 0.065f, Height = 0.85f },
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = BoltColor,
                        EmissionEnabled = true,
                        Emission = BoltColor,
                        EmissionEnergyMultiplier = 3.2f,
                        Roughness = 0.15f,
                    },
                });
                if (Velocity.LengthSquared() > 0.001f)
                {
                    Vector3 dir = Velocity.Normalized();
                    Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
                    GlobalTransform = new Transform3D(Basis.LookingAt(dir, up), GlobalPosition);
                }
            }
        }
        _light = new OmniLight3D
        {
            Name = "ProjectileLight",
            LightColor = BoltColor,
            LightEnergy = 1.8f,
            OmniRange = ExplosionRadius > 0f ? 6.5f : 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (HasExploded)
        {
            TickExplosionVisual(dt);
            return;
        }
        _age += dt;
        if (_age >= LifeSeconds)
        {
            if (ExplosionRadius > 0f)
                BeginExplosion(GlobalPosition);
            else
                QueueFree();
            return;
        }
        if (Gravity != 0f)
            Velocity += Vector3.Down * Gravity * dt;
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
        UpdateRocketOrientation();

        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
            {
                Vector3 impact = ray["position"].AsVector3();
                if (ExplosionRadius > 0f) BeginExplosion(impact);
                else QueueFree();
                return;
            }

            _sphereShape.Radius = ExplosionRadius > 0f ? 0.5f : 0.28f;
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, next);
            _shapeQuery.Exclude = _excludeRids;
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is entities.npcs.Npc ||
                    collider is not IDamageable target || target.IsDead)
                    continue;
                if (collider is entities.bosses.Boss reflectingBoss &&
                    reflectingBoss.TryReflectPlayerProjectile(this, next))
                    return;
                if (ExplosionRadius > 0f)
                {
                    BeginExplosion(next);
                    return;
                }
                if (!_hitIds.Add(collider.GetInstanceId()))
                    continue;
                Vector3 dir = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int before = target is Entity e ? e.Health?.CurrentHealth ?? 0 : 0;
                target.TakeDamage(Damage, dir, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                if (target is not Entity hitEntity || (hitEntity.Health?.CurrentHealth ?? 0) < before)
                    HitCount++;
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    QueueFree();
                    return;
                }
            }
        }
        GlobalPosition = next;
    }

    private void BuildRocketVisual()
    {
        if (!string.IsNullOrEmpty(SpriteName))
        {
            _spriteRocket = true;
            _rocketRig = new Node3D { Name = "RocketVisual" };
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                _rocketRig.AddChild(new Hd2dSprite
                {
                    Name = "RocketSprite",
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
            AddChild(_rocketRig);
            return;
        }
        // Vanilla projectile 714 draws the Celebration Mk2 item sprite (item 3930) rotated
        // along its velocity, with the 7-frame Projectile_714 sheet as a rainbow overlay.
        var itemTex = LocalAssets.Image("Item_3930");
        _rocketRig = new Node3D { Name = "RocketVisual" };
        if (itemTex != null)
        {
            _rocketRig.AddChild(new MeshInstance3D
            {
                Name = "RocketMesh",
                RotationDegrees = new Vector3(0f, 90f, 0f),
                Mesh = new QuadMesh { Size = new Vector2(1.75f, 0.70f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = itemTex,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.5f,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        var overlayFrames = Hd2dSprite.GetOrBuildSheet("Projectile_714", 7);
        if (overlayFrames.Length > 0)
        {
            _rocketRig.AddChild(new MeshInstance3D
            {
                Name = "RocketOverlay",
                RotationDegrees = new Vector3(0f, 90f, 0f),
                Mesh = new QuadMesh { Size = new Vector2(1.95f, 0.78f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = overlayFrames[0].Albedo,
                    AlbedoColor = new Color(1.0f, 0.55f, 0.95f, 0.55f),
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        AddChild(_rocketRig);
        UpdateRocketOrientation();
    }

    private void UpdateRocketOrientation()
    {
        if (_spriteRocket || _rocketRig == null || Velocity.LengthSquared() <= 0.001f) return;
        Vector3 dir = Velocity.Normalized();
        Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        _rocketRig.Basis = Basis.LookingAt(dir, up);
    }

    /// <summary>Immediately detonate at a world position (used by showcase staging/tests).</summary>
    public void DetonateAt(Vector3 position)
    {
        if (HasExploded) return;
        BeginExplosion(position);
    }

    private void BeginExplosion(Vector3 position)
    {
        HasExploded = true;
        _explodeTimer = ExplosionVisualDuration;
        GlobalPosition = position;
        Velocity = Vector3.Zero;
        if (_rocketRig != null)
            _rocketRig.Visible = false;
        _explosionVisual = new MeshInstance3D
        {
            Name = "ExplosionBurst",
            Mesh = new SphereMesh { Radius = ExplosionRadius * 0.42f, Height = ExplosionRadius * 0.84f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(ExplosionColor.R, ExplosionColor.G, ExplosionColor.B, 0.55f),
                EmissionEnabled = true,
                Emission = ExplosionColor,
                EmissionEnergyMultiplier = 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_explosionVisual);
        if (_light != null)
        {
            _light.LightColor = ExplosionColor;
            _light.LightEnergy = 3.4f;
            _light.OmniRange = ExplosionRadius * 3.0f;
        }
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(position) > ExplosionRadius + 0.55f)
                continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - position;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            entity.TakeDamage(Damage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }

    private void TickExplosionVisual(float dt)
    {
        _explodeTimer -= dt;
        float progress = 1f - Mathf.Clamp(_explodeTimer / ExplosionVisualDuration, 0f, 1f);
        if (_explosionVisual != null)
            _explosionVisual.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.45f, progress);
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(3.4f, 0f, progress);
        if (_explodeTimer <= 0f)
            QueueFree();
    }
}
