using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 launcher projectiles: Projectile.cs aiStyle 16
/// (bombs) for Grenade 133-144 / 777... , Rocket 134-144 / 776..., Mine 135-144 / 778...,
/// Cluster fragments 779/783, Wet/Lava/Honey/Dry and MiniNuke variants.
/// </summary>
public partial class SpecialLauncherProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public SpecialLauncherProjectileSpec Spec { get; private set; } = null!;
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public float Knockback { get; set; }
    public Vector3 Velocity { get; set; }
    public int RemainingUpdates { get; set; } = 3600;
    public int TimeLeftUpdates { get; set; } = 3600;
    public int UpdateAge { get; private set; }
    public ulong SpawnSequence { get; set; }
    public bool Finished => _finished;
    public bool HasExploded { get; private set; }
    public int BounceCount { get; private set; }
    public int DirectHitCount { get; private set; }
    public int ExplosionHitCount { get; private set; }
    public int SpawnedChildrenCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public bool WasStationaryAtExplosion { get; private set; }
    public int StationaryDamageMultiplier { get; private set; } = 1;
    public float AgeSeconds => _ageSeconds;
    public int ExtraUpdates => 0;
    public int PierceRemaining => -1;
    public int GravityDelayUpdates => Spec.Movement == LauncherMovementKind.Grenade
        ? SpecialLauncherCatalog.GrenadeGravityDelayUpdates
        : Spec.Movement == LauncherMovementKind.Fragment
            ? (int)SpecialLauncherCatalog.FragmentGravityDelayUpdates
            : Spec.Movement == LauncherMovementKind.Mine ? 0 : -1;
    public float GravityPxPerUpdateSquared => Spec.Movement == LauncherMovementKind.Rocket
        ? 0f
        : SpecialLauncherCatalog.GravityPxPerUpdateSquared;
    public string SpriteName => Spec.SpriteName;
    public int SpriteFrames => Spec.SpriteFrames;
    public float ExplosionWidthPx => Spec.ExplosionWidthPx;
    public float ExplosionKnockback => Spec.ExplosionKnockback;
    public float ExplosionRadius => Spec.ExplosionRadiusWorld;
    public int TileBreakRadius => Spec.TileBreakRadius;
    public bool IsProximityMine => Spec.IsProximityMine;
    public bool IsRocketDoubleDamage => Spec.RocketDoubleDamage;
    public bool DealsTripleDamageWhenStationary => Spec.MineTripleDamage;
    public bool IsStationary =>
        Velocity.Length() < SpecialLauncherCatalog.StationarySpeedThresholdPxPerTick *
            SpecialLauncherCatalog.PxPerTickToWorldPerSec(1f);
    public float LifeSeconds => TimeLeftUpdates / SpecialLauncherCatalog.TicksPerSecond;

    private readonly List<Entity> _hostileBuffer = new();
    private readonly PhysicsRayQueryParameters3D _rayQuery = new()
    {
        CollisionMask = 1,
        HitFromInside = true,
    };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private Hd2dSprite? _sprite;
    private MeshInstance3D? _fallback;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private ulong _directHitEntityId;
    private float _ageSeconds;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.32f;

    public static SpecialLauncherProjectile Create(int projectileId, Player? owner,
        string sourceItemId, int damage, float knockback, Vector3 velocity, int critChance,
        int armorPenetration)
    {
        var spec = SpecialLauncherCatalog.GetProjectileSpec(projectileId);
        return new SpecialLauncherProjectile
        {
            OwnerPlayer = owner,
            SourceItemId = sourceItemId,
            ProjectileId = projectileId,
            Spec = spec,
            Damage = damage,
            Knockback = knockback,
            Velocity = velocity,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = armorPenetration,
            RemainingUpdates = spec.TimeLeftUpdates,
            TimeLeftUpdates = spec.TimeLeftUpdates,
        };
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_launcher_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(Spec.SpriteName, Mathf.Max(1, Spec.SpriteFrames));
        if (frames.Length > 0)
        {
            int count = Mathf.Min(frames.Length, Mathf.Max(1, Spec.SpriteFrames));
            float pixel = Spec.PixelWorldSize;
            _sprite = new Hd2dSprite
            {
                Name = "SpecialLauncherSprite",
                SpriteName = Spec.SpriteName,
                TotalFrames = count,
                SheetColumns = 1,
                SheetRows = Mathf.Max(1, Spec.SpriteFrames),
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = count > 1 ? count : 0,
                AnimationFps = 15f,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                AlwaysAnimate = count > 1,
            };
            AddChild(_sprite);
        }
        if (_sprite == null)
        {
            _fallback = new MeshInstance3D
            {
                Name = "SpecialLauncherFallback",
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Spec.Color,
                    EmissionEnabled = true,
                    Emission = Spec.Color,
                    EmissionEnergyMultiplier = 2.6f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_fallback);
        }
        _light = new OmniLight3D
        {
            Name = "SpecialLauncherLight",
            LightColor = Spec.Color,
            LightEnergy = 1.3f,
            OmniRange = 3.6f,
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
        _ageSeconds += dt;
        UpdateAge++;
        if (RemainingUpdates > 0) RemainingUpdates--;
        // AI_016_Bombs: owner == Main.myPlayer && timeLeft <= 3 -> Kill() -> explosion.
        if (RemainingUpdates <= 3)
        {
            Explode();
            return;
        }
        TickMovementState();
        if (_finished || HasExploded) return;
        StepMovement(dt);
    }

    private void TickMovementState()
    {
        float pxToWorldVel = SpecialLauncherCatalog.PxPerTickToWorldPerSec(1f);
        float gravityStep = SpecialLauncherCatalog.GravityPxPerUpdateSquared * pxToWorldVel;
        switch (Spec.Movement)
        {
            case LauncherMovementKind.Rocket:
                {
                    float maxWorld = SpecialLauncherCatalog.RocketMaxSpeedPxPerTick * pxToWorldVel;
                    if (Mathf.Abs(Velocity.X) < maxWorld &&
                        Mathf.Abs(Velocity.Y) < maxWorld &&
                        Mathf.Abs(Velocity.Z) < maxWorld)
                        Velocity *= SpecialLauncherCatalog.RocketAccelerationPerUpdate;
                    break;
                }
            case LauncherMovementKind.Grenade:
                {
                    // AI_016_Bombs: ai[0] > 15f (ai[0] was incremented earlier this update).
                    if (UpdateAge > SpecialLauncherCatalog.GrenadeGravityDelayUpdates)
                    {
                        if (Mathf.Abs(Velocity.Y) < 0.0001f)
                        {
                            Velocity = new Vector3(
                                Velocity.X * 0.95f, Velocity.Y, Velocity.Z * 0.95f);
                        }
                        Velocity += Vector3.Down * gravityStep;
                    }
                    break;
                }
            case LauncherMovementKind.Mine:
                {
                    Velocity += Vector3.Down * gravityStep;
                    Velocity *= SpecialLauncherCatalog.MineDragPerUpdate;
                    float stopThreshold = 0.1f * pxToWorldVel;
                    Velocity = new Vector3(
                        Mathf.Abs(Velocity.X) < stopThreshold ? 0f : Velocity.X,
                        Mathf.Abs(Velocity.Y) < stopThreshold ? 0f : Velocity.Y,
                        Mathf.Abs(Velocity.Z) < stopThreshold ? 0f : Velocity.Z);
                    if (Velocity.Length() < stopThreshold * 0.1f)
                        Velocity = Vector3.Zero;
                    break;
                }
            case LauncherMovementKind.Fragment:
                {
                    // Generic aiStyle16 grounded branch: 779/783 delay 10 (ai[0] > 10f).
                    if (UpdateAge > SpecialLauncherCatalog.FragmentGravityDelayUpdates)
                    {
                        if (Mathf.Abs(Velocity.Y) < 0.0001f &&
                            (Mathf.Abs(Velocity.X) > 0.0001f || Mathf.Abs(Velocity.Z) > 0.0001f))
                        {
                            Velocity = new Vector3(
                                Velocity.X * SpecialLauncherCatalog.FragmentHorizontalDragWhenGroundedPerUpdate,
                                Velocity.Y,
                                Velocity.Z * SpecialLauncherCatalog.FragmentHorizontalDragWhenGroundedPerUpdate);
                            float stopThreshold = 0.01f * pxToWorldVel;
                            if (Mathf.Abs(Velocity.X) < stopThreshold) Velocity = new Vector3(0f, Velocity.Y, Velocity.Z);
                            if (Mathf.Abs(Velocity.Z) < stopThreshold) Velocity = new Vector3(Velocity.X, Velocity.Y, 0f);
                        }
                        Velocity += Vector3.Down * gravityStep;
                    }
                    break;
                }
        }
    }

    private void StepMovement(float dt)
    {
        FillHostiles();
        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * dt;
        Vector3 next = prev + step;
        float stepLen = step.Length();
        bool terrainHit = false;
        Vector3 terrainPoint = next;
        Vector3 terrainNormal = Vector3.Zero;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null && stepLen > 0.0001f)
        {
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            foreach (var hostile in _hostileBuffer)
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
        Entity? hit = FindHostileAt(checkPoint);
        if (hit != null)
        {
            GlobalPosition = checkPoint;
            HandleEnemyContact(hit);
            return;
        }
        if (terrainHit)
        {
            GlobalPosition = terrainPoint + terrainNormal * 0.001f;
            HandleTerrainContact(terrainNormal);
            return;
        }
        GlobalPosition = next;
    }

    private void FillHostiles()
    {
        _hostileBuffer.Clear();
        if (OwnerPlayer == null) return;
        foreach (var hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            _hostileBuffer.Add(hostile);
    }

    private Entity? FindHostileAt(Vector3 point)
    {
        float hitRange = Spec.CollisionRadius + 0.62f;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEnemyContact(Entity target)
    {
        if (Spec.IsProximityMine)
        {
            // Projectile.Damage_PVE_Inner aiStyle16 sets timeLeft = 3; next update explodes.
            if (RemainingUpdates > 3) RemainingUpdates = 3;
            return;
        }
        if (_directHitEntityId == target.GetInstanceId() && RemainingUpdates <= 3)
            return;
        _directHitEntityId = target.GetInstanceId();
        bool doubleDamage = Spec.RocketDoubleDamage &&
            RemainingUpdates >= SpecialLauncherCatalog.DoubleDamageMinTimeLeftUpdates;
        int hitDamage = doubleDamage ? Damage * 2 : Damage;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(hitDamage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            DirectHitCount++;
            LastHitDamage = before - after;
        }
        // All aiStyle16 projectiles fuse to timeLeft=3 on contact.
        RemainingUpdates = 3;
        Velocity = Vector3.Zero;
    }

    private void HandleTerrainContact(Vector3 normal)
    {
        if (Spec.Movement == LauncherMovementKind.Rocket)
        {
            // Rocket group stops dead and fuses timeLeft=3 in UpdateTileCollisions.
            Velocity = Vector3.Zero;
            RemainingUpdates = 3;
            return;
        }
        // Bounce: velocity = lastVelocity * -0.4 per colliding axis when fast enough;
        // slow vertical contacts settle to zero like vanilla tile collision.
        float vn = Velocity.Dot(normal);
        if (vn < 0f)
        {
            float normalSpeedPx = -vn / SpecialLauncherCatalog.PxPerTickToWorldPerSec(1f);
            if (normalSpeedPx > SpecialLauncherCatalog.BounceMinNormalSpeedPxPerTick)
            {
                Velocity -= normal * (2f * vn);
                Velocity *= SpecialLauncherCatalog.BounceRestitution;
                BounceCount++;
            }
            else
            {
                Velocity -= normal * vn;
            }
        }
    }

    public void DetonateFromMineCap()
    {
        if (HasExploded || _finished) return;
        Explode();
    }

    private void Explode()
    {
        if (HasExploded || _finished) return;
        HasExploded = true;
        _finished = true;
        Vector3 center = GlobalPosition;
        WasStationaryAtExplosion = IsStationary;
        StationaryDamageMultiplier = Spec.MineTripleDamage && WasStationaryAtExplosion
            ? SpecialLauncherCatalog.StationaryMineDamageMultiplier
            : 1;
        Velocity = Vector3.Zero;
        if (_sprite != null) _sprite.Visible = false;
        if (_fallback != null) _fallback.Visible = false;
        if (_light != null)
        {
            _light.LightColor = Spec.ExplosionColor;
            _light.LightEnergy = 0f;
        }
        BuildExplosionVisual();
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
        {
            _explodeTimer = ExplosionVisualDuration;
            return;
        }
        if (Spec.DestroysTiles && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.ExplodeTreeShakeArea(center, Spec.TileBreakRadius);
        int explosionDamage = Damage * StationaryDamageMultiplier;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
                entity.IsQueuedForDeletion())
                continue;
            if (entity.GetInstanceId() == _directHitEntityId)
                continue;
            Vector3 entityCenter = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (entityCenter.DistanceTo(center) > ExplosionRadius + 0.55f) continue;
            Vector3 kb = entityCenter - center;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.ReceiveDamage(explosionDamage, kb, Spec.ExplosionKnockback, Kind,
                playerAttack: true, respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                ExplosionHitCount++;
        }
        if (Spec.ClusterChildProjectileId > 0)
            SpawnClusterFragments(center);
        _explodeTimer = ExplosionVisualDuration;
    }

    private void SpawnClusterFragments(Vector3 center)
    {
        Node? parent = GetTree()?.CurrentScene is Main main ? main : GetParent();
        if (parent == null) return;
        float baseAngle = (float)GD.RandRange(0.0, Mathf.Tau);
        Camera3D? cam = OwnerPlayer?.GetViewport()?.GetCamera3D();
        Vector3 right = cam?.GlobalBasis.X.Normalized() ?? Vector3.Right;
        Vector3 up = cam?.GlobalBasis.Y.Normalized() ?? Vector3.Up;
        float pxToWorldVel = SpecialLauncherCatalog.PxPerTickToWorldPerSec(1f);
        int childDamage = Damage / 2;
        for (int i = 0; i < SpecialLauncherCatalog.ClusterFragmentCount; i++)
        {
            float angle = baseAngle + i * Mathf.Tau / SpecialLauncherCatalog.ClusterFragmentCount;
            Vector3 dir = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
            float speedPx = (float)GD.RandRange(
                SpecialLauncherCatalog.ClusterFragmentMinSpeedPxPerTick,
                SpecialLauncherCatalog.ClusterFragmentMaxSpeedPxPerTick);
            Vector3 velocity = dir * (speedPx * pxToWorldVel) +
                Vector3.Up * (SpecialLauncherCatalog.ClusterFragmentUpBiasPxPerTick * pxToWorldVel);
            var child = Create(Spec.ClusterChildProjectileId, OwnerPlayer, SourceItemId,
                childDamage, 0f, velocity, CritChance, ArmorPenetration);
            child.ApplyDamageVariance = ApplyDamageVariance;
            child.RemainingUpdates = 60 - GD.RandRange(0,
                SpecialLauncherCatalog.ClusterFragmentMinTimeLeftSubtract - 1);
            parent.AddChild(child);
            child.GlobalPosition = center;
            SpawnedChildrenCount++;
        }
    }

    private void BuildExplosionVisual()
    {
        float radius = Mathf.Max(0.35f, ExplosionRadius * 0.42f);
        _explosionVisual = new MeshInstance3D
        {
            Name = "SpecialLauncherExplosion",
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2f,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(Spec.ExplosionColor.R, Spec.ExplosionColor.G,
                    Spec.ExplosionColor.B, 0.58f),
                EmissionEnabled = true,
                Emission = Spec.ExplosionColor,
                EmissionEnergyMultiplier = 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(_explosionVisual);
        if (_light != null)
        {
            _light.LightColor = Spec.ExplosionColor;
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

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
