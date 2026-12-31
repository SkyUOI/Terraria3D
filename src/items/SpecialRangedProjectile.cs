using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 special ranged projectile (Bullet 14, BulletHighVelocity 242,
/// PulseBolt 357, BlackBolt 661). Simulates extraUpdates as sub-steps per physics
/// frame so high-velocity 242 bullets do not tunnel. Projectile 357 reflects off
/// solid tiles while decaying damage (x0.9) and spending one penetrate point;
/// enemy hits decay damage x0.8. Projectile 661 detonates into a 160x160 px
/// (radius 2.5 world units) Ranged AoE when it hits an enemy, tile, or expires.
/// </summary>
public partial class SpecialRangedProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public int PierceRemaining { get; set; } = 1;
    public float Knockback { get; set; } = 3f;
    public Vector3 Velocity { get; set; }
    public Color BoltColor { get; set; } = new(1f, 0.86f, 0.35f);
    public Color LightColor { get; set; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; set; } = new(0.55f, 0.16f, 0.62f);
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float CollisionRadius { get; set; } = 0.3f;
    public float LifeSeconds { get; set; } = 5f;
    public int ExtraUpdates { get; set; } = 1;
    public float ExplosionRadius { get; set; }
    public bool BounceOnTerrain { get; set; }
    public float HitDamageDecay { get; set; } = 1f;
    public float BounceDamageDecay { get; set; } = 1f;
    public bool ExplodeOnDeath { get; set; }

    public float AgeSeconds => _age;
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - _age);
    public int MaxUpdates => Mathf.Max(1, ExtraUpdates + 1);
    public int HitCount { get; private set; }
    public int BounceCount { get; private set; }
    public int ExplosionHitCount { get; private set; }
    public bool HasExploded { get; private set; }
    public bool Finished => _finished;
    public bool IsExplosionVisible => _explosionVisual != null && GodotObject.IsInstanceValid(_explosionVisual);
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }

    private readonly HashSet<ulong> _hitIds = new();
    private readonly List<Entity> _hostileBuffer = new();
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = 1 };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private MeshInstance3D? _quad;
    private MeshInstance3D? _fallback;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private float _age;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.28f;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_ranged_projectile");
        // Preserve compatibility with legacy bow checks that look for arrow_projectile.
        if (ProjectileId == 357 || SourceItemId == "PulseBow")
            AddToGroup("arrow_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        Texture2D? texture = null;
        if (!string.IsNullOrEmpty(SpriteName))
        {
            string path = $"res://resources/images/{SpriteName}.png";
            if (ResourceLoader.Exists(path))
                texture = ResourceLoader.Load<Texture2D>(path);
        }
        // Projectile_357.png is a 1x1 transparent particle placeholder in vanilla; use a
        // readable glowing pulse orb in 3D instead of an invisible sprite.
        bool usableTexture = texture != null && texture.GetWidth() > 2 && texture.GetHeight() > 2;
        if (usableTexture)
        {
            _quad = new MeshInstance3D
            {
                Name = "ProjectileQuad",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(
                        texture!.GetWidth() * SpritePixelWorldSize,
                        texture.GetHeight() * SpritePixelWorldSize),
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = texture,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.5f,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
            };
            AddChild(_quad);
        }
        else
        {
            _fallback = new MeshInstance3D
            {
                Name = "ProjectileFallback",
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 3.0f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_fallback);
        }
        _light = new OmniLight3D
        {
            Name = "ProjectileLight",
            LightColor = LightColor,
            LightEnergy = 1.2f,
            OmniRange = 3.4f,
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
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }

        int substeps = MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished && !HasExploded; i++)
        {
            _age += subDt;
            if (_age >= LifeSeconds)
            {
                ExpireAt(GlobalPosition);
                break;
            }
            StepSubUpdate(subDt);
        }
        if (!_finished && !HasExploded)
            UpdateQuadOrientation();
    }

    private void StepSubUpdate(float dt)
    {
        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        var hostiles = _hostileBuffer;
        hostiles.Clear();
        if (OwnerPlayer != null)
        {
            foreach (var hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
                hostiles.Add(hostile);
        }

        bool terrainHit = false;
        Vector3 terrainPoint = next;
        Vector3 terrainNormal = Vector3.Zero;
        if (space != null)
        {
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            foreach (var hostile in hostiles)
            {
                if (hostile is CollisionObject3D collision)
                    _excludeRids.Add(collision.GetRid());
            }
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0)
            {
                var collider = ray["collider"].AsGodotObject();
                if (collider is not Entity)
                {
                    terrainHit = true;
                    terrainPoint = ray["position"].AsVector3();
                    terrainNormal = ray["normal"].AsVector3();
                    if (terrainNormal.LengthSquared() < 0.0001f)
                        terrainNormal = -Velocity.Normalized();
                    else
                        terrainNormal = terrainNormal.Normalized();
                }
            }
        }

        Vector3 checkPoint = terrainHit ? terrainPoint : next;
        Entity? hitEntity = FindHostileAt(hostiles, checkPoint);
        if (hitEntity == null && terrainHit && !terrainPoint.IsEqualApprox(next))
            hitEntity = FindHostileAt(hostiles, next);
        if (hitEntity != null)
        {
            HandleEntityHit(hitEntity, checkPoint);
            return;
        }
        if (terrainHit)
        {
            HandleTerrainHit(terrainPoint, terrainNormal);
            return;
        }
        GlobalPosition = next;
    }

    private Entity? FindHostileAt(List<Entity> hostiles, Vector3 point)
    {
        float hitRange = CollisionRadius + 0.62f;
        foreach (var candidate in hostiles)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            if (_hitIds.Contains(candidate.GetInstanceId())) continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEntityHit(Entity target, Vector3 impact)
    {
        GlobalPosition = impact;
        if (!_hitIds.Add(target.GetInstanceId())) return;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(Damage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            HitCount++;
            LastHitDamage = before - after;
            LastHitKnockback = Knockback;
        }
        if (ExplodeOnDeath)
        {
            Explode(impact, target.GetInstanceId());
            return;
        }
        if (HitDamageDecay < 0.9999f)
            Damage = Mathf.Max(1, (int)(Damage * HitDamageDecay));
        if (PierceRemaining > 0)
        {
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return;
            }
        }
    }

    private void HandleTerrainHit(Vector3 point, Vector3 normal)
    {
        GlobalPosition = point;
        if (ExplodeOnDeath)
        {
            Explode(point, null);
            return;
        }
        if (BounceOnTerrain && PierceRemaining > 0)
        {
            if (BounceDamageDecay < 0.9999f)
                Damage = Mathf.Max(1, (int)(Damage * BounceDamageDecay));
            PierceRemaining--;
            Vector3 reflected = Velocity.Bounce(normal);
            if (reflected.LengthSquared() < 0.0001f)
            {
                Finish();
                return;
            }
            Velocity = reflected;
            BounceCount++;
            GlobalPosition = point + normal * 0.06f;
            return;
        }
        Finish();
    }

    private void ExpireAt(Vector3 position)
    {
        if (ExplodeOnDeath)
            Explode(position, null);
        else
            Finish();
    }

    /// <summary>Immediately detonate (used by tests/showcase staging).</summary>
    public void DetonateAt(Vector3 position)
    {
        if (HasExploded || _finished) return;
        Explode(position, null);
    }

    private void Explode(Vector3 position, ulong? skipInstanceId)
    {
        if (HasExploded) return;
        HasExploded = true;
        _finished = true;
        GlobalPosition = position;
        Velocity = Vector3.Zero;
        if (_quad != null) _quad.Visible = false;
        if (_fallback != null) _fallback.Visible = false;
        BuildExplosionVisual();
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (skipInstanceId.HasValue && entity.GetInstanceId() == skipInstanceId.Value)
                continue;
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(position) > ExplosionRadius + 0.55f)
                continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - position;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            entity.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                ExplosionHitCount++;
        }
        _explodeTimer = ExplosionVisualDuration;
    }

    private void BuildExplosionVisual()
    {
        _explosionVisual = new MeshInstance3D
        {
            Name = "ExplosionBurst",
            Mesh = new SphereMesh
            {
                Radius = Mathf.Max(0.35f, ExplosionRadius * 0.42f),
                Height = Mathf.Max(0.7f, ExplosionRadius * 0.84f),
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(ExplosionColor.R, ExplosionColor.G, ExplosionColor.B, 0.58f),
                EmissionEnabled = true,
                Emission = ExplosionColor,
                EmissionEnergyMultiplier = 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(_explosionVisual);
        if (_light != null)
        {
            _light.LightColor = ExplosionColor;
            _light.LightEnergy = 3.2f;
            _light.OmniRange = Mathf.Max(4.5f, ExplosionRadius * 2.2f);
        }
    }

    private void TickExplosionVisual(float dt)
    {
        _explodeTimer -= dt;
        float progress = 1f - Mathf.Clamp(_explodeTimer / ExplosionVisualDuration, 0f, 1f);
        if (_explosionVisual != null && GodotObject.IsInstanceValid(_explosionVisual))
            _explosionVisual.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.45f, progress);
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(3.2f, 0f, progress);
        if (_explodeTimer <= 0f)
            QueueFree();
    }

    private void UpdateQuadOrientation()
    {
        if (_quad == null) return;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 camPos = cam != null ? cam.GlobalPosition : GlobalPosition + Vector3.Back;
        Vector3 zAxis = camPos - GlobalPosition;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 forward = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Back;
        Vector3 tip = forward - zAxis * forward.Dot(zAxis);
        if (tip.LengthSquared() < 0.04f)
        {
            Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
            Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
            tip = (camRight * 0.88f + camUp * 0.48f).Normalized();
        }
        else
        {
            tip = tip.Normalized();
        }
        Vector3 v = zAxis.Cross(tip);
        Vector3 xAxis = -(tip + v) / Mathf.Sqrt(2f);
        Vector3 yAxis = (tip - v) / Mathf.Sqrt(2f);
        _quad.GlobalTransform = new Transform3D(new Basis(xAxis, yAxis, zAxis), GlobalPosition);
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
