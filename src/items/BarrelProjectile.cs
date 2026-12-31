using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Dead Cells Barrel Launcher projectile (vanilla Projectile 1023, item 5460):
/// - speed 11 px/tick, no gravity for the first 20 ticks, then +0.25 px/tick^2 downward;
/// - bounces off tiles indefinitely with a minimum 5 px/tick bounce speed; after any bounce
///   its damage is multiplied by 1.33 (vanilla localAI[1] &gt; 0 damage scaling);
/// - 180-tick (3s) lifetime, first enemy hit or lifetime expiry detonates a 192x192 px
///   (12 tile / 6 m diameter) ranged explosion with 8 knockback.
/// </summary>
public partial class BarrelProjectile : Node3D
{
    public const float VanillaSpeedPixelsPerTick = 11f;
    public const float PixelsPerTile = 16f;
    public static float SpeedUnitsPerSecond => VanillaSpeedPixelsPerTick / PixelsPerTile * Constants.BlockSize * 60f;
    /// <summary>Vanilla 0.25 px/tick^2 converted to world units/s^2.</summary>
    public static float GravityAcceleration => 0.25f / PixelsPerTile * Constants.BlockSize * 60f * 60f;
    public static float MinBounceSpeed => 5f / PixelsPerTile * Constants.BlockSize * 60f;
    public const int VanillaLifetimeTicks = 180;
    public const float LifetimeSeconds = VanillaLifetimeTicks / 60f;
    public const float BounceDamageMultiplier = 1.33f;
    public const float ExplosionRadius = 3f; // 192 px width = 12 tiles = 6 m diameter
    public const float ExplosionVisualSeconds = 0.24f;

    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 100;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 8f;
    public Player? OwnerPlayer { get; set; }
    public bool HasExploded { get; private set; }
    public bool Bounced { get; private set; }
    public int BounceCount { get; private set; }
    public int HitCount { get; private set; }
    public float AgeSeconds => _age;
    public float RemainingLifetimeTicks => Mathf.Max(0f, (LifetimeSeconds - _age) * 60f);
    public int EffectiveDamage => Bounced ? Mathf.RoundToInt(Damage * BounceDamageMultiplier) : Damage;
    public string SpriteName => "Projectile_1023";
    public int SpriteFrames => 1;
    public bool HasExplosionVisual => _burst != null && GodotObject.IsInstanceValid(_burst);

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private MeshInstance3D? _burst;
    private StandardMaterial3D? _burstMaterial;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new() { Radius = 0.62f };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;
    private float _explodeTimer;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("dead_cells_barrel");

        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "BarrelSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.03125f,
                BottomOffsetY = -frames[0].Height * 0.03125f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "BarrelFallback",
                Mesh = new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.34f, Height = 0.72f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.72f, 0.22f, 0.18f),
                    Roughness = 0.6f,
                },
            });
        }
        _light = new OmniLight3D
        {
            Name = "BarrelLight",
            LightColor = new Color(1f, 0.42f, 0.18f),
            LightEnergy = 1.6f,
            OmniRange = 4.2f,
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
        if (_age >= LifetimeSeconds)
        {
            Detonate();
            return;
        }

        // Projectile.cs: after ai[0] reaches 20 (pinned to 30), gravity rises by 0.25 px/tick.
        if (_age * 60f >= 20f)
            Velocity += Vector3.Down * GravityAcceleration * dt;

        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _excludeRids.Clear();
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                _excludeRids.Add(OwnerPlayer.GetRid());
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0)
            {
                var obj = ray["collider"].AsGodotObject();
                Vector3 hitPos = ray["position"].AsVector3();
                if (obj is Entity hitEntity && hitEntity is not entities.npcs.Npc)
                {
                    GlobalPosition = hitPos;
                    Detonate();
                    return;
                }
                if (obj is not Entity)
                {
                    Vector3 normal = ray["normal"].AsVector3();
                    if (normal.LengthSquared() < 0.0001f) normal = -Velocity.Normalized();
                    normal = normal.Normalized();
                    // AI style 1 tile collision: reflect the blocked component; localAI[1] marks
                    // the barrel as having bounced for the 1.33x damage multiplier.
                    Velocity = Velocity.Bounce(normal);
                    float along = Velocity.Dot(normal);
                    if (along < MinBounceSpeed)
                        Velocity += normal * (MinBounceSpeed - along);
                    Bounced = true;
                    BounceCount++;
                    GlobalPosition = hitPos + normal * 0.35f;
                    SoundManager.PlayLegacyNamedCue("Tink_0");
                    return;
                }
            }

            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, next);
            _shapeQuery.Exclude = _excludeRids;
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is entities.npcs.Npc ||
                    collider is not IDamageable target || target.IsDead ||
                    collider is not Entity)
                    continue;
                GlobalPosition = next;
                Detonate();
                return;
            }
        }

        GlobalPosition = next;
    }

    /// <summary>Trigger the 192x192 px barrel explosion (enemy contact, expiry, or tests/showcase).</summary>
    public void Detonate()
    {
        if (HasExploded) return;
        HasExploded = true;
        _explodeTimer = ExplosionVisualSeconds;
        Velocity = Vector3.Zero;
        if (_sprite != null) _sprite.Visible = false;

        if (_light != null)
        {
            _light.LightColor = new Color(1f, 0.48f, 251f / 255f);
            _light.LightEnergy = 4.2f;
            _light.OmniRange = ExplosionRadius * 3.1f;
        }
        _burstMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.48f, 0.22f, 0.38f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.42f, 0.16f),
            EmissionEnergyMultiplier = 2.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _burst = new MeshInstance3D
        {
            Name = "BarrelExplosionBurst",
            Mesh = new SphereMesh { Radius = ExplosionRadius * 0.5f, Height = ExplosionRadius },
            MaterialOverride = _burstMaterial,
            Scale = Vector3.One * 0.35f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_burst);
        _burst.AddChild(new MeshInstance3D
        {
            Name = "BarrelExplosionCore",
            Mesh = new SphereMesh { Radius = ExplosionRadius * 0.22f, Height = ExplosionRadius * 0.44f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.84f, 0.42f, 0.52f),
                EmissionEnabled = true,
                Emission = new Color(1f, 0.72f, 0.28f),
                EmissionEnergyMultiplier = 3.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > ExplosionRadius + 0.55f)
                continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0.15f;
            if (kb.LengthSquared() < 0.001f) kb = Vector3.Forward;
            kb = kb.Normalized();
            entity.TakeDamage(EffectiveDamage, kb, Knockback, DamageType.Ranged, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            if (entity.Health == null || entity.Health.CurrentHealth < before)
                HitCount++;
        }
    }

    private void TickExplosionVisual(float dt)
    {
        _explodeTimer -= dt;
        float progress = 1f - Mathf.Clamp(_explodeTimer / ExplosionVisualSeconds, 0f, 1f);
        if (_burst != null)
            _burst.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.25f, progress);
        if (_burstMaterial != null)
            _burstMaterial.AlbedoColor = new Color(1f, 0.55f, 0.25f, Mathf.Lerp(0.38f, 0f, progress));
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(4.2f, 0f, progress);
        if (_explodeTimer <= 0f)
            QueueFree();
    }
}
