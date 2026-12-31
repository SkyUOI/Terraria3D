using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 special bullet ammo projectile implementation
/// (Bullet 14, MeteorShot 36, SilverBullet 981, CrystalBullet 89 + CrystalShard 90,
/// CursedBullet 104, ChlorophyteBullet 207, HighVelocityBullet 242, IchorBullet 279,
/// VenomBullet 283, PartyBullet 284, NanoBullet 285, ExplodingBullet 286,
/// GoldenBullet 287, MoonlordBullet 638).
/// Reprocesses extraUpdates as physics sub-steps and drives all special effects
/// from <see cref="SpecialAmmoCatalog"/>.
/// </summary>
public partial class SpecialAmmoProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public float Knockback { get; set; }

    public Vector3 Velocity { get; set; }
    public int ExtraUpdates { get; set; }
    public int TimeLeftUpdates { get; set; } = 600;
    public int RemainingUpdates { get; set; } = 600;
    public int UpdateAge { get; private set; }
    public int PierceRemaining { get; set; } = 1;
    public int LocalNpcHitCooldownTicks { get; set; } = -1;
    public bool IgnoreWater { get; set; }
    public bool TileCollide { get; set; } = true;

    public string SpriteName { get; set; } = "";
    public int SpriteFrames => 1;
    public float SpritePixelWorldSize { get; set; } = 0.0375f;
    public float VisualScale { get; set; } = 1f;
    public Color BoltColor { get; set; } = new(1f, 0.86f, 0.35f);
    public Color LightColor { get; set; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; set; } = new(1f, 0.62f, 0.2f);
    public float CollisionRadius { get; set; } = 0.3f;

    public float ExplosionRadius { get; set; }
    public bool ExplodeOnDeath { get; set; }
    public int StaticHitCooldownTicks { get; set; }
    public bool BounceOnTerrain { get; set; }
    public int MaxTerrainBounces { get; set; }
    public float BounceDamageDecay { get; set; } = 1f;
    public bool BounceConsumesPierce { get; set; }
    public bool RequirePierceAboveOneForBounce { get; set; }
    public bool RetargetOnBounce { get; set; }
    public float HitDamageDecay { get; set; } = 1f;

    public bool Homing { get; set; }
    public int HomingDelayUpdates { get; set; }
    public float HomingRangePx { get; set; }
    public float HomingHoldRangePx { get; set; }
    public int HomingBlend { get; set; } = 8;

    public bool SpawnShardsOnDeath { get; set; }
    public int ShardProjectileId { get; set; } = SpecialAmmoCatalog.CrystalShardProjectileId;
    public int ShardCount { get; set; } = 2;
    public float ShardDamageMultiplier { get; set; } = 0.5f;

    public string NpcTypeDamageBonusTypeId { get; set; } = "";
    public int NpcTypeDamageBonusMultiplier { get; set; } = 1;

    public float SlowPerUpdate { get; set; } = 1f;
    public int ShrinkAfterUpdates { get; set; } = -1;
    public float ShrinkStep { get; set; }
    public float MinScale { get; set; }
    public bool EmitsConfettiOnDeath { get; set; }
    public IReadOnlyList<SpecialAmmoBuffSpec> OnHitBuffs { get; set; } =
        Array.Empty<SpecialAmmoBuffSpec>();

    // Classic-gun compatibility (bullets have no gravity: AI_001 flag3=false).
    public int GravityDelayUpdates { get; set; } = -1;
    public float GravityPxPerUpdateSquared { get; set; }

    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * SpecialAmmoCatalog.TicksPerSecond);
    public float RemainingLifeSeconds =>
        RemainingUpdates / (MaxUpdates * SpecialAmmoCatalog.TicksPerSecond);
    public float AgeSeconds => _age;
    public bool HasExploded { get; private set; }
    public bool Finished => _finished;
    public int HitCount { get; private set; }
    public int BounceCount { get; private set; }
    public int ExplosionHitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public float LastAppliedBuffSeconds { get; private set; }
    public int SpawnedChildrenCount { get; private set; }
    public int SpawnedConfettiBursts { get; private set; }
    public int RetargetCount { get; private set; }
    public int HomingSearchCount { get; private set; }
    public ulong HomingTargetInstanceId =>
        _homingTarget != null && GodotObject.IsInstanceValid(_homingTarget)
            ? _homingTarget.GetInstanceId()
            : 0UL;
    public bool IsExplosionVisible =>
        _explosionVisual != null && GodotObject.IsInstanceValid(_explosionVisual);

    private readonly HashSet<ulong> _hitIds = new();
    private readonly Dictionary<ulong, float> _hitTimes = new();
    private readonly List<Entity> _hostileBuffer = new();
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = 1 };
    private readonly PhysicsRayQueryParameters3D _losQuery = new() { CollisionMask = 1 };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private MeshInstance3D? _quad;
    private MeshInstance3D? _fallback;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private Entity? _homingTarget;
    private float _homingBaseSpeed;
    private float _age;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.28f;
    private const float NpcCenterHeight = 0.7f;

    public static SpecialAmmoProjectile Create(int projectileId, Player? owner,
        string sourceItemId, int damage, float knockback, Vector3 velocity, int critChance,
        int armorPenetration)
    {
        var spec = SpecialAmmoCatalog.GetProjectileSpec(projectileId);
        return new SpecialAmmoProjectile
        {
            OwnerPlayer = owner,
            SourceItemId = sourceItemId,
            ProjectileId = projectileId,
            Damage = damage,
            Knockback = knockback,
            Velocity = velocity,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = armorPenetration,
            ExtraUpdates = spec.ExtraUpdates,
            TimeLeftUpdates = spec.TimeLeftUpdates,
            RemainingUpdates = spec.TimeLeftUpdates,
            PierceRemaining = spec.Pierce,
            LocalNpcHitCooldownTicks = spec.LocalNpcHitCooldownTicks,
            IgnoreWater = spec.IgnoreWater,
            TileCollide = spec.TileCollide,
            SpriteName = spec.SpriteName,
            SpritePixelWorldSize = spec.PixelWorldSize,
            VisualScale = 1f,
            BoltColor = spec.Color,
            LightColor = spec.Color,
            ExplosionColor = spec.ExplosionColor,
            CollisionRadius = spec.CollisionRadius,
            ExplosionRadius = spec.ExplosionRadiusWorld,
            ExplodeOnDeath = spec.ExplodeOnDeath,
            StaticHitCooldownTicks = spec.ExplodeOnDeath
                ? SpecialAmmoCatalog.ExplodingBulletStaticHitCooldownTicks
                : 0,
            BounceOnTerrain = spec.BounceOnTerrain,
            MaxTerrainBounces = spec.MaxTerrainBounces,
            BounceDamageDecay = spec.BounceDamageDecay,
            BounceConsumesPierce = spec.BounceConsumesPierce,
            RequirePierceAboveOneForBounce = spec.RequirePierceAboveOneForBounce,
            RetargetOnBounce = spec.RetargetOnBounce,
            HitDamageDecay = spec.HitDamageDecay,
            Homing = spec.Homing,
            HomingRangePx = spec.HomingRangePx,
            HomingHoldRangePx = spec.HomingHoldRangePx,
            HomingBlend = spec.HomingBlend,
            SpawnShardsOnDeath = spec.SpawnShardsOnDeath,
            ShardProjectileId = spec.ShardProjectileId,
            ShardCount = spec.ShardCount,
            ShardDamageMultiplier = spec.ShardDamageMultiplier,
            NpcTypeDamageBonusTypeId = spec.NpcTypeDamageBonusTypeId,
            NpcTypeDamageBonusMultiplier = spec.NpcTypeDamageBonusMultiplier,
            SlowPerUpdate = spec.SlowPerUpdate,
            ShrinkAfterUpdates = spec.ShrinkAfterUpdates,
            ShrinkStep = spec.ShrinkStep,
            MinScale = spec.MinScale,
            EmitsConfettiOnDeath = spec.EmitsConfettiOnDeath,
            OnHitBuffs = spec.OnHitBuffs,
        };
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_ammo_projectile");
        // Compatibility with both classic gun and special ranged weapon test groups;
        // tests filter by SourceItemId and ProjectileId.
        AddToGroup("special_gun_projectile");
        AddToGroup("special_ranged_projectile");
        if (ProjectileId == SpecialAmmoCatalog.CrystalShardProjectileId)
            AddToGroup("crystal_shard_projectile");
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
        // Vanilla bullet strips are 2px wide (e.g. Projectile_14 2x20); only treat
        // 1x1 transparent placeholders as unusable.
        bool usableTexture = texture != null && texture.GetWidth() >= 2 && texture.GetHeight() >= 2;
        if (usableTexture)
        {
            _quad = new MeshInstance3D
            {
                Name = "AmmoProjectileQuad",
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
                Name = "AmmoProjectileFallback",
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
            Name = "AmmoProjectileLight",
            LightColor = LightColor,
            LightEnergy = ExplosionRadius > 0f ? 1.8f : 1.1f,
            OmniRange = ExplosionRadius > 0f ? 5.2f : 3.4f,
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
            RemainingUpdates--;
            if (RemainingUpdates <= 0)
            {
                Die(GlobalPosition, null);
                break;
            }
            UpdateAge++;
            TickPerUpdate();
            if (_finished || HasExploded) break;
            StepSubUpdate(subDt);
        }
        if (!_finished && !HasExploded)
            UpdateQuadOrientation();
    }

    private void TickPerUpdate()
    {
        if (SlowPerUpdate > 0f && !Mathf.IsEqualApprox(SlowPerUpdate, 1f))
            Velocity *= SlowPerUpdate;
        if (ShrinkAfterUpdates >= 0 && UpdateAge > ShrinkAfterUpdates && ShrinkStep > 0f)
        {
            VisualScale = Mathf.Max(MinScale, VisualScale - ShrinkStep);
            ApplyVisualScale();
            if (VisualScale <= MinScale + 0.0001f)
            {
                VisualScale = MinScale;
                ApplyVisualScale();
                Finish();
                return;
            }
        }
        if (Homing && UpdateAge > HomingDelayUpdates)
            TickHoming();
    }

    private void ApplyVisualScale()
    {
        if (_fallback != null && GodotObject.IsInstanceValid(_fallback))
            _fallback.Scale = Vector3.One * VisualScale;
    }

    private void TickHoming()
    {
        float speed = Velocity.Length();
        if (_homingBaseSpeed <= 0f)
            _homingBaseSpeed = speed;
        if (_homingBaseSpeed <= 0f) return;

        FillHostiles();
        bool hasTarget = false;
        if (_homingTarget != null)
        {
            if (!GodotObject.IsInstanceValid(_homingTarget) || _homingTarget.IsDead ||
                _homingTarget.IsQueuedForDeletion())
            {
                _homingTarget = null;
            }
            else
            {
                Vector3 center = _homingTarget.GlobalPosition + Vector3.Up * NpcCenterHeight;
                float holdRange = HomingHoldRangePx * SpecialAmmoCatalog.WorldUnitsPerPixel;
                if (ManhattanDistance(center, GlobalPosition) < holdRange)
                    hasTarget = true;
                else
                    _homingTarget = null;
            }
        }
        if (!hasTarget && _homingTarget == null)
        {
            HomingSearchCount++;
            float range = HomingRangePx * SpecialAmmoCatalog.WorldUnitsPerPixel;
            _homingTarget = FindNearestHostile(range, requireLineOfSight: true, manhattan: true);
            if (_homingTarget != null)
                hasTarget = true;
        }
        if (!hasTarget || _homingTarget == null) return;
        Vector3 targetCenter = _homingTarget.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 offset = targetCenter - GlobalPosition;
        if (offset.LengthSquared() < 0.0001f) return;
        Vector3 desired = offset.Normalized() * _homingBaseSpeed;
        int blend = Math.Max(2, HomingBlend);
        Velocity = (Velocity * (blend - 1) + desired) / blend;
    }

    private void StepSubUpdate(float dt)
    {
        FillHostiles();
        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;

        bool terrainHit = false;
        Vector3 terrainPoint = next;
        Vector3 terrainNormal = Vector3.Zero;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null && TileCollide && Velocity.LengthSquared() > 0.000001f)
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
        if (hit == null && terrainHit && !terrainPoint.IsEqualApprox(next))
            hit = FindHostileAt(next);
        if (hit != null)
        {
            GlobalPosition = checkPoint;
            HandleEnemyHit(hit);
            return;
        }
        if (terrainHit)
        {
            GlobalPosition = terrainPoint;
            HandleTerrainHit(terrainPoint, terrainNormal);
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

    private bool HasHitRecently(Entity candidate)
    {
        ulong id = candidate.GetInstanceId();
        if (LocalNpcHitCooldownTicks > 0)
        {
            if (_hitTimes.TryGetValue(id, out float previous) &&
                _age - previous < LocalNpcHitCooldownTicks / 60f)
                return true;
            return false;
        }
        return _hitIds.Contains(id);
    }

    private void RecordHit(Entity candidate)
    {
        ulong id = candidate.GetInstanceId();
        if (LocalNpcHitCooldownTicks > 0)
            _hitTimes[id] = _age;
        else
            _hitIds.Add(id);
    }

    private Entity? FindHostileAt(Vector3 point)
    {
        float hitRange = CollisionRadius + 0.62f;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            if (HasHitRecently(candidate)) continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * NpcCenterHeight;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEnemyHit(Entity target)
    {
        RecordHit(target);
        int hitDamage = Damage;
        if (NpcTypeDamageBonusMultiplier > 1 &&
            !string.IsNullOrEmpty(NpcTypeDamageBonusTypeId) &&
            target.TypeId == NpcTypeDamageBonusTypeId)
        {
            hitDamage *= NpcTypeDamageBonusMultiplier;
        }
        Vector3 dir = Velocity.LengthSquared() > 0.0001f
            ? Velocity.Normalized()
            : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(hitDamage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            HitCount++;
            LastHitDamage = before - after;
            LastHitKnockback = Knockback;
        }
        ApplyOnHitBuffs(target);
        if (ExplodeOnDeath)
        {
            if (StaticHitCooldownTicks > 0 && OwnerPlayer != null)
                OwnerPlayer.TryRegisterSpecialAmmoStaticHit(ProjectileId, target.GetInstanceId(),
                    StaticHitCooldownTicks / 60f);
            Explode(GlobalPosition, target.GetInstanceId());
            return;
        }
        if (HitDamageDecay < 0.9999f)
            Damage = (int)(Damage * HitDamageDecay);
        if (PierceRemaining > 0)
        {
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Die(GlobalPosition, target.GetInstanceId());
                return;
            }
        }
    }

    private void ApplyOnHitBuffs(Entity target)
    {
        foreach (var buff in OnHitBuffs)
        {
            float seconds;
            if (buff.Chance < 0.9999f)
            {
                if (GD.Randf() < buff.Chance)
                    seconds = buff.Seconds;
                else if (buff.FallbackSeconds >= 0f)
                    seconds = buff.FallbackSeconds;
                else
                    continue;
            }
            else
            {
                seconds = buff.Seconds;
            }
            if (seconds <= 0f) continue;
            target.ApplyEntityDebuff(buff.BuffId, seconds);
            LastAppliedBuffId = buff.BuffId;
            LastAppliedBuffSeconds = seconds;
        }
    }

    private void HandleTerrainHit(Vector3 point, Vector3 normal)
    {
        bool canBounce = BounceOnTerrain && BounceCount < MaxTerrainBounces;
        if (canBounce && RequirePierceAboveOneForBounce && PierceRemaining <= 1)
            canBounce = false;
        if (canBounce && BounceConsumesPierce && PierceRemaining <= 0)
            canBounce = false;
        if (canBounce)
        {
            if (BounceDamageDecay < 0.9999f)
                Damage = (int)(Damage * BounceDamageDecay);
            if (BounceConsumesPierce)
                PierceRemaining--;
            Vector3 reflected = Velocity.Bounce(normal);
            if (reflected.LengthSquared() < 0.000001f)
            {
                Die(point, null);
                return;
            }
            Velocity = reflected;
            BounceCount++;
            GlobalPosition = point + normal * 0.06f;
            if (RetargetOnBounce)
                RetargetToNearestHostile();
            return;
        }
        Die(point, null);
    }

    private void RetargetToNearestHostile()
    {
        FillHostiles();
        float range = 800f * SpecialAmmoCatalog.WorldUnitsPerPixel;
        Entity? target = FindNearestHostile(range, requireLineOfSight: true, manhattan: false);
        if (target == null) return;
        float speed = Velocity.Length();
        Vector3 center = target.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 offset = center - GlobalPosition;
        if (offset.LengthSquared() < 0.0001f) return;
        Velocity = offset.Normalized() * speed;
        RetargetCount++;
    }

    private Entity? FindNearestHostile(float maxRangeWorld, bool requireLineOfSight,
        bool manhattan)
    {
        Entity? best = null;
        float bestDistance = maxRangeWorld;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * NpcCenterHeight;
            float distance = manhattan
                ? ManhattanDistance(center, GlobalPosition)
                : center.DistanceTo(GlobalPosition);
            if (distance >= bestDistance) continue;
            if (requireLineOfSight && !HasLineOfSight(candidate)) continue;
            bestDistance = distance;
            best = candidate;
        }
        return best;
    }

    private static float ManhattanDistance(Vector3 a, Vector3 b)
    {
        Vector3 d = a - b;
        return Mathf.Abs(d.X) + Mathf.Abs(d.Y) + Mathf.Abs(d.Z);
    }

    private bool HasLineOfSight(Entity target)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return true;
        _excludeRids.Clear();
        if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
        if (target is CollisionObject3D collision) _excludeRids.Add(collision.GetRid());
        _losQuery.From = GlobalPosition;
        _losQuery.To = target.GlobalPosition + Vector3.Up * NpcCenterHeight;
        _losQuery.Exclude = _excludeRids;
        var ray = space.IntersectRay(_losQuery);
        if (ray.Count == 0) return true;
        var collider = ray["collider"].AsGodotObject();
        // Vanilla Collision.CanHit only rejects solid tiles; ignore other entities.
        return collider is Entity;
    }

    private void Die(Vector3 position, ulong? skipInstanceId)
    {
        if (_finished) return;
        if (ExplodeOnDeath)
        {
            Explode(position, skipInstanceId);
            return;
        }
        SpawnDeathEffects(position);
        _finished = true;
        QueueFree();
    }

    private void SpawnDeathEffects(Vector3 position)
    {
        if (SpawnShardsOnDeath)
            SpawnCrystalShards(position);
        if (EmitsConfettiOnDeath)
            SpawnPartyConfetti(position);
        if (ProjectileId == SpecialAmmoCatalog.ExplodingBulletProjectileId ||
            ProjectileId == SpecialAmmoCatalog.CrystalBulletProjectileId)
        {
            Node? dustParent = GetTree()?.CurrentScene ?? GetParent();
            if (dustParent != null)
            {
                if (ProjectileId == SpecialAmmoCatalog.CrystalBulletProjectileId)
                {
                    VanillaDustBurst.Spawn(dustParent, position, 68, 5, 1.6f, 0.45f, 0.35f,
                        0.8f, "vanilla_dust");
                }
                else
                {
                    VanillaDustBurst.Spawn(dustParent, position, 31, 7, 1.5f, 0.55f, 0.35f,
                        1.1f, "vanilla_dust");
                }
            }
        }
    }

    private void SpawnCrystalShards(Vector3 position)
    {
        Node? parent = GetParent();
        if (parent == null || ShardCount <= 0) return;
        Vector3 parentPxVelocity = Velocity /
            (SpecialAmmoCatalog.WorldUnitsPerPixel * SpecialAmmoCatalog.TicksPerSecond * MaxUpdates);
        Vector3 forward = parentPxVelocity.LengthSquared() > 0.0001f
            ? parentPxVelocity.Normalized()
            : Vector3.Forward;
        Vector3 right = forward.Cross(Vector3.Up);
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        right = right.Normalized();
        Vector3 up = right.Cross(forward).Normalized();
        float shardWorldScale = SpecialAmmoCatalog.WorldUnitsPerPixel * SpecialAmmoCatalog.TicksPerSecond;
        int shardDamage = (int)(Damage * ShardDamageMultiplier);
        for (int i = 0; i < ShardCount; i++)
        {
            // Vanilla: -(velocity) * rand(40,70)*0.01 + rand(-20,21)*0.4 per axis.
            float factor = GD.RandRange(40, 69) * 0.01f;
            float jitterA = GD.RandRange(-20, 20) * 0.4f;
            float jitterB = GD.RandRange(-20, 20) * 0.4f;
            Vector3 shardPxVelocity = -parentPxVelocity * factor + right * jitterA + up * jitterB;
            Vector3 shardVelocity = shardPxVelocity * shardWorldScale;
            var shard = Create(ShardProjectileId, OwnerPlayer, SourceItemId, shardDamage,
                0f, shardVelocity, CritChance, ArmorPenetration);
            parent.AddChild(shard);
            shard.GlobalPosition = position + shardVelocity / SpecialAmmoCatalog.TicksPerSecond;
            SpawnedChildrenCount++;
        }
    }

    private void SpawnPartyConfetti(Vector3 position)
    {
        Node? parent = GetTree()?.CurrentScene ?? GetParent();
        if (parent == null) return;
        int total = SpecialAmmoCatalog.PartyBulletConfettiCount;
        for (int i = 0; i < total; i++)
        {
            int dustId = GD.RandRange(139, 142);
            VanillaDustBurst.Spawn(parent, position, dustId, 1, 3.0f, 0.8f, 0.65f, 1.2f,
                "confetti_dust");
        }
        SpawnedConfettiBursts += total;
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
        Node? dustParent = GetTree()?.CurrentScene ?? GetParent();
        if (dustParent != null)
        {
            VanillaDustBurst.Spawn(dustParent, position, 31, 7, 1.5f, 0.55f, 0.35f, 1.1f,
                "vanilla_dust");
            VanillaDustBurst.Spawn(dustParent, position, 6, 3, 2.4f, 0.35f, 0.35f, 1.3f,
                "vanilla_dust");
        }
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (skipInstanceId.HasValue && entity.GetInstanceId() == skipInstanceId.Value)
                continue;
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * NpcCenterHeight;
            if (center.DistanceTo(position) > ExplosionRadius + 0.55f)
                continue;
            if (StaticHitCooldownTicks > 0 && OwnerPlayer != null &&
                !OwnerPlayer.TryRegisterSpecialAmmoStaticHit(ProjectileId,
                    entity.GetInstanceId(), StaticHitCooldownTicks / 60f))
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
            Name = "AmmoExplosionBurst",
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
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 camPos = cam != null ? cam.GlobalPosition : GlobalPosition + Vector3.Back;
        Vector3 zAxis = camPos - GlobalPosition;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 forward = Velocity.LengthSquared() > 0.0001f
            ? Velocity.Normalized()
            : Vector3.Back;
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
        _quad.GlobalTransform = new Transform3D(
            new Basis(xAxis * VisualScale, yAxis * VisualScale, zAxis), GlobalPosition);
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }

    /// <summary>Immediately detonate for tests/showcase staging.</summary>
    public void DetonateAt(Vector3 position)
    {
        if (HasExploded || _finished) return;
        Explode(position, null);
    }
}
