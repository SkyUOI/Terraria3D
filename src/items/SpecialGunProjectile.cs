using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 special gun projectile family: Star Cannon Star 955,
/// Super Star 728 + Super Star Slash 729, darts 267/477/478/479/480,
/// Nail 514, Stynger 246 and Stynger Shrapnel 249.
/// </summary>
public partial class SpecialGunProjectile : Node3D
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
    public int TimeLeftUpdates { get; set; } = 3600;
    public int RemainingUpdates { get; set; } = 3600;
    public int UpdateAge { get; private set; }
    public int GravityDelayUpdates { get; set; } = -1;
    public float GravityPxPerUpdateSquared { get; set; }
    public float GravityHorizontalDragPerUpdate { get; set; } = 1f;
    public bool TileCollide { get; set; } = true;
    public bool SticksToTiles { get; set; }
    public bool IsStuck { get; private set; }
    public float CollisionRadius { get; set; } = 0.4f;
    public int PierceRemaining { get; set; } = 1;
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.045f;
    public float VisualScale { get; set; } = 1f;
    public Color BoltColor { get; set; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; set; } = new(1f, 0.62f, 0.2f);
    public float ExplosionRadius { get; set; }
    public int SplitState { get; set; } = SpecialGunCatalog.IchorChildSplitState;
    /// <summary>0 = flying, 1 = embedded/falling after tile bounce, 2 = latched to NPC.</summary>
    public int NailState { get; private set; }
    public bool HasExploded { get; private set; }
    public bool Finished => _finished;
    public bool IsLatched => NailState == 2 && _latchedTarget != null &&
        GodotObject.IsInstanceValid(_latchedTarget) && !_latchedTarget.IsDead;
    public int HitCount { get; private set; }
    public int ExplosionHitCount { get; private set; }
    public int SpawnedChildrenCount { get; private set; }
    public int SpawnedFlamesCount { get; private set; }
    public int SpawnedSlashCount { get; private set; }
    public int RetargetCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public float LastAppliedBuffSeconds { get; private set; }
    public float AgeSeconds => _ageSeconds;
    public int MaxUpdates => Mathf.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / ((ExtraUpdates + 1) * SpecialGunCatalog.TicksPerSecond);
    public float RemainingLifeSeconds => RemainingUpdates / ((ExtraUpdates + 1) * SpecialGunCatalog.TicksPerSecond);

    private readonly HashSet<ulong> _hitIds = new();
    private readonly List<Entity> _hostileBuffer = new();
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = 1 };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private Hd2dSprite? _sprite;
    private MeshInstance3D? _fallback;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private Entity? _latchedTarget;
    private Vector3 _latchedOffset;
    private int _nailHitsDone;
    private int _nailFallUpdatesLeft;
    private int _cursedTrailCounter;
    private float _ageSeconds;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.28f;

    public static SpecialGunProjectile Create(int projectileId, Player? owner, string sourceItemId,
        int damage, float knockback, Vector3 velocity, int critChance, int armorPenetration)
    {
        var spec = SpecialGunCatalog.GetProjectileSpec(projectileId);
        var projectile = new SpecialGunProjectile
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
            GravityDelayUpdates = spec.GravityDelayUpdates,
            GravityPxPerUpdateSquared = spec.GravityPxPerUpdateSquared,
            GravityHorizontalDragPerUpdate = spec.GravityHorizontalDragPerUpdate,
            TileCollide = spec.TileCollide,
            SticksToTiles = spec.SticksToTiles,
            CollisionRadius = spec.CollisionRadius,
            PierceRemaining = spec.Pierce,
            SpriteName = spec.SpriteName,
            SpriteFrames = spec.SpriteFrames,
            SpritePixelWorldSize = spec.PixelWorldSize,
            VisualScale = projectileId == SpecialGunCatalog.SuperStarSlashProjectileId
                ? 1f + GD.RandRange(0, 29) * 0.01f
                : 1f,
            BoltColor = spec.Color,
            ExplosionColor = spec.ExplosionColor,
            ExplosionRadius = spec.ExplosionRadiusWorld,
            SplitState = projectileId == SpecialGunCatalog.IchorDartProjectileId
                ? 0
                : SpecialGunCatalog.IchorChildSplitState,
        };
        if (projectileId == SpecialGunCatalog.PaintballProjectileId)
            projectile.BoltColor = Color.FromHsv(GD.RandRange(0, 11) / 6f, 1f, 0.95f);
        return projectile;
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_gun_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                float pixel = SpritePixelWorldSize * VisualScale;
                _sprite = new Hd2dSprite
                {
                    Name = "SpecialGunSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    SheetColumns = 1,
                    SheetRows = Mathf.Max(1, SpriteFrames),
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
        }
        if (_sprite == null)
        {
            _fallback = new MeshInstance3D
            {
                Name = "SpecialGunFallback",
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.6f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_fallback);
        }
        _light = new OmniLight3D
        {
            Name = "SpecialGunLight",
            LightColor = BoltColor,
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
        if (NailState == 2)
        {
            TickLatchedNail(dt);
            return;
        }

        int substeps = MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished && !HasExploded; i++)
        {
            _ageSeconds += subDt;
            RemainingUpdates--;
            if (RemainingUpdates <= 0)
            {
                OnDeath(GlobalPosition);
                break;
            }
            UpdateAge++;
            TickPerUpdateState(subDt);
            if (_finished || HasExploded) break;
            if (NailState == 1)
            {
                StepEmbeddedNail(subDt);
                continue;
            }
            StepSubUpdate(subDt);
        }
    }

    private void TickPerUpdateState(float subDt)
    {
        if (IsStuck) return;
        if (GravityDelayUpdates >= 0 && UpdateAge >= GravityDelayUpdates)
        {
            float accelPerUpdate = GravityPxPerUpdateSquared * SpecialGunCatalog.WorldUnitsPerPixel *
                SpecialGunCatalog.TicksPerSecond * MaxUpdates;
            Velocity += Vector3.Down * accelPerUpdate;
            if (GravityHorizontalDragPerUpdate < 0.9999f)
            {
                Velocity = new Vector3(
                    Velocity.X * GravityHorizontalDragPerUpdate,
                    Velocity.Y,
                    Velocity.Z * GravityHorizontalDragPerUpdate);
            }
        }
        if (ProjectileId == SpecialGunCatalog.NailProjectileId && NailState == 0 &&
            UpdateAge > SpecialGunCatalog.NailGravityDelayTicks)
        {
            Velocity += Vector3.Down *
                (SpecialGunCatalog.NailGravityPxPerUpdateSquared * SpecialGunCatalog.WorldUnitsPerPixel *
                    SpecialGunCatalog.TicksPerSecond);
            float drag = Mathf.Pow(SpecialGunCatalog.NailHorizontalDragPerTick, subDt * 60f);
            Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
        }
        if (ProjectileId == SpecialGunCatalog.IchorDartProjectileId)
        {
            if (SplitState >= 0)
            {
                PierceRemaining = -1;
                SplitState++;
                int threshold = GD.RandRange(SpecialGunCatalog.IchorSplitThresholdMin,
                    SpecialGunCatalog.IchorSplitThresholdMax);
                if (SplitState > threshold)
                {
                    SplitState = SpecialGunCatalog.IchorChildSplitState;
                    SplitIchorDart();
                }
            }
            else if (PierceRemaining < 0)
            {
                PierceRemaining = 1;
            }
        }
        if (ProjectileId == SpecialGunCatalog.CursedDartProjectileId)
        {
            _cursedTrailCounter++;
            // Vanilla: Main.rand.Next(5, 20) each update (5..19).
            int threshold = GD.RandRange(5, 19);
            if (_cursedTrailCounter > threshold)
            {
                _cursedTrailCounter = 0;
                if (RemainingUpdates > SpecialGunCatalog.CursedDartTrailMinTimeLeft)
                    RemainingUpdates -= SpecialGunCatalog.CursedDartTrailTimeLeftPenalty;
                SpawnCursedFlame(GlobalPosition);
            }
        }
    }

    private void StepSubUpdate(float subDt)
    {
        if (IsStuck) return;
        FillHostiles();
        if (ProjectileId == SpecialGunCatalog.CursedDartFlameProjectileId)
        {
            Entity? stationaryHit = FindHostileAt(GlobalPosition);
            if (stationaryHit != null)
                HandleEnemyHit(stationaryHit);
            return;
        }

        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * subDt;
        Vector3 next = prev + step;
        float stepLen = step.Length();
        bool terrainHit = false;
        Vector3 terrainPoint = next;
        Vector3 terrainNormal = Vector3.Zero;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null && TileCollide && stepLen > 0.0001f)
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
            HandleEnemyHit(hit);
            return;
        }
        if (terrainHit)
        {
            GlobalPosition = terrainPoint;
            HandleTerrainHit(terrainNormal);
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
        float hitRange = CollisionRadius + 0.62f;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            if (ProjectileId != SpecialGunCatalog.NailProjectileId &&
                _hitIds.Contains(candidate.GetInstanceId()))
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEnemyHit(Entity target)
    {
        if (ProjectileId == SpecialGunCatalog.NailProjectileId)
        {
            HandleNailEnemyHit(target);
            return;
        }
        if (ProjectileId == SpecialGunCatalog.WaterProjectileId ||
            ProjectileId == SpecialGunCatalog.ShimmerProjectileId)
        {
            string buffId = ProjectileId == SpecialGunCatalog.WaterProjectileId ? "Wet" : "Shimmer";
            float seconds = ProjectileId == SpecialGunCatalog.WaterProjectileId
                ? SpecialGunCatalog.WetBuffSeconds
                : SpecialGunCatalog.ShimmerBuffSeconds;
            target.ApplyEntityDebuff(buffId, seconds);
            LastAppliedBuffId = buffId;
            LastAppliedBuffSeconds = seconds;
            HitCount++;
            Finish();
            return;
        }
        if (!_hitIds.Add(target.GetInstanceId())) return;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        // Vanilla TryDoingOnHitEffects excludes Projectile 729 (Super Star Slash)
        // from Player.OnHit.
        target.ReceiveDamage(Damage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration,
            triggerOnHit: ProjectileId != SpecialGunCatalog.SuperStarSlashProjectileId);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            HitCount++;
            LastHitDamage = before - after;
        }
        ApplyHitStatus(target);
        if (ProjectileId == SpecialGunCatalog.SuperStarProjectileId)
            SpawnSuperStarSlash(target.GlobalPosition + Vector3.Up * 0.7f);
        if (ProjectileId == SpecialGunCatalog.StarCannonProjectileId ||
            ProjectileId == SpecialGunCatalog.SuperStarProjectileId ||
            ProjectileId == SpecialGunCatalog.SuperStarSlashProjectileId)
            return;
        if (PierceRemaining != -1)
        {
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                OnDeath(GlobalPosition);
                return;
            }
        }
        if (ProjectileId == SpecialGunCatalog.CrystalDartProjectileId && PierceRemaining > 0)
            RetargetCrystalDart();
    }

    private void ApplyHitStatus(Entity target)
    {
        string buff = "";
        float seconds = 0f;
        switch (ProjectileId)
        {
            case SpecialGunCatalog.PoisonDartProjectileId:
                buff = "Poisoned";
                seconds = GD.RandRange(0, 2) == 0
                    ? SpecialGunCatalog.PoisonedBuffMaxSeconds
                    : SpecialGunCatalog.PoisonedBuffMinSeconds;
                break;
            case SpecialGunCatalog.CursedDartProjectileId:
            case SpecialGunCatalog.CursedDartFlameProjectileId:
                buff = "CursedInferno";
                seconds = GD.RandRange(SpecialGunCatalog.CursedInfernoBuffMinSeconds,
                    SpecialGunCatalog.CursedInfernoBuffMaxSeconds);
                break;
            case SpecialGunCatalog.IchorDartProjectileId:
                buff = "Ichor";
                seconds = GD.RandRange(SpecialGunCatalog.IchorBuffMinSeconds,
                    SpecialGunCatalog.IchorBuffMaxSeconds);
                break;
        }
        if (buff.Length == 0) return;
        target.ApplyEntityDebuff(buff, seconds);
        LastAppliedBuffId = buff;
        LastAppliedBuffSeconds = seconds;
    }

    private void HandleTerrainHit(Vector3 normal)
    {
        if (ProjectileId == SpecialGunCatalog.NailProjectileId)
        {
            HandleNailTerrainHit(normal);
            return;
        }
        if (SticksToTiles)
        {
            IsStuck = true;
            TileCollide = false;
            Velocity = Vector3.Zero;
            Damage = 0;
            return;
        }
        OnDeath(GlobalPosition);
    }

    private void OnDeath(Vector3 position)
    {
        if (_finished || HasExploded) return;
        GlobalPosition = position;
        switch (ProjectileId)
        {
            case SpecialGunCatalog.NailProjectileId:
                ExplodeNail(position);
                break;
            case SpecialGunCatalog.StyngerProjectileId:
                ExplodeArea(true);
                break;
            case SpecialGunCatalog.StyngerShrapnelProjectileId:
                ExplodeArea(false);
                break;
            case SpecialGunCatalog.CursedDartProjectileId:
                SpawnCursedFlame(position);
                Finish();
                break;
            default:
                Finish();
                break;
        }
    }

    private void SpawnCursedFlame(Vector3 position)
    {
        int flameDamage = Mathf.Max(1, (int)(Damage * SpecialGunCatalog.CursedDartTrailDamageMultiplier));
        float flameKnockback = Knockback * SpecialGunCatalog.CursedDartTrailKnockbackMultiplier;
        if (SpawnChild(SpecialGunCatalog.CursedDartFlameProjectileId, position, Vector3.Zero,
            flameDamage, flameKnockback) != null)
            SpawnedFlamesCount++;
    }

    private void SplitIchorDart()
    {
        float speed = Velocity.Length();
        if (speed < 0.001f) speed = 1f;
        Vector3 baseDir = Velocity.Normalized();
        int count = GD.RandRange(SpecialGunCatalog.IchorSplitMinChildren,
            SpecialGunCatalog.IchorSplitMaxBaseChildren);
        if (GD.Randf() < SpecialGunCatalog.IchorSplitExtraChildChance)
            count++;
        int childDamage = Mathf.Max(1, (int)(Damage * SpecialGunCatalog.IchorSplitDamageMultiplier));
        for (int i = 0; i < count; i++)
        {
            Vector3 random = new(GD.Randf() * 2f - 1f, (GD.Randf() * 2f - 1f) * 0.6f, GD.Randf() * 2f - 1f);
            if (random.LengthSquared() < 0.0001f) random = Vector3.Up;
            Vector3 dir = (random.Normalized() + baseDir * 2f).Normalized();
            if (dir.LengthSquared() < 0.0001f) dir = baseDir;
            var child = SpawnChild(SpecialGunCatalog.IchorDartProjectileId, GlobalPosition,
                dir * speed, childDamage, Knockback);
            if (child == null) continue;
            child.SplitState = SpecialGunCatalog.IchorChildSplitState;
            child.PierceRemaining = 1;
            SpawnedChildrenCount++;
        }
    }

    private void RetargetCrystalDart()
    {
        float minDist = SpecialGunCatalog.CrystalRetargetMinPx * SpecialGunCatalog.WorldUnitsPerPixel;
        float maxDist = SpecialGunCatalog.CrystalRetargetMaxPx * SpecialGunCatalog.WorldUnitsPerPixel;
        var candidates = new List<Entity>();
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            if (_hitIds.Contains(entity.GetInstanceId())) continue;
            Vector3 delta = entity.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
            float distance = delta.Length();
            if (distance > minDist && distance < maxDist)
                candidates.Add(entity);
        }
        if (candidates.Count == 0) return;
        var pick = candidates[GD.RandRange(0, candidates.Count - 1)];
        Vector3 to = pick.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
        if (to.LengthSquared() < 0.0001f) return;
        float speed = Velocity.Length();
        if (speed < 0.001f) speed = 1f;
        Velocity = to.Normalized() * speed;
        RetargetCount++;
    }

    private void SpawnSuperStarSlash(Vector3 targetCenter)
    {
        Vector3 dir = new((GD.Randf() * 2f - 1f) * 2f, 1f + GD.Randf() * 2f,
            (GD.Randf() * 2f - 1f) * 0.35f);
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Down;
        dir = dir.Normalized();
        float speed = SpecialGunCatalog.PxPerTickToWorldPerSec(
            SpecialGunCatalog.SuperStarSlashSpeedPxPerTick, SpecialGunCatalog.SuperStarSlashExtraUpdates + 1);
        Vector3 spawn = targetCenter - dir *
            (SpecialGunCatalog.SuperStarSlashSpawnOffsetPx * SpecialGunCatalog.WorldUnitsPerPixel);
        int slashDamage = Mathf.Max(1, (int)(Damage * SpecialGunCatalog.SuperStarSlashDamageMultiplier));
        if (SpawnChild(SpecialGunCatalog.SuperStarSlashProjectileId, spawn, dir * speed,
            slashDamage, 0f) != null)
            SpawnedSlashCount++;
    }

    private void HandleNailEnemyHit(Entity target)
    {
        if (NailState != 0) return;
        NailState = 2;
        _latchedTarget = target;
        _nailHitsDone = 1;
        _latchedOffset = new Vector3((GD.Randf() - 0.5f) * 0.25f, 0f, (GD.Randf() - 0.5f) * 0.25f);
        PierceRemaining = Mathf.Max(0, PierceRemaining - 1);
        Velocity = Vector3.Zero;
        GlobalPosition = target.GlobalPosition + Vector3.Up * 0.7f + _latchedOffset;
        DealNailTickHit(target);
    }

    private void DealNailTickHit(Entity target)
    {
        int amount = Mathf.Max(1, (int)(Damage * SpecialGunCatalog.NailHitDamageMultiplier));
        Vector3 dir = Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(amount, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            HitCount++;
            LastHitDamage = before - after;
        }
    }

    private void TickLatchedNail(float dt)
    {
        if (_latchedTarget == null || !GodotObject.IsInstanceValid(_latchedTarget) ||
            _latchedTarget.IsDead || _latchedTarget.IsQueuedForDeletion())
        {
            ExplodeNail(GlobalPosition);
            return;
        }
        _ageSeconds += dt;
        RemainingUpdates--;
        UpdateAge++;
        GlobalPosition = _latchedTarget.GlobalPosition + Vector3.Up * 0.7f + _latchedOffset;
        if (RemainingUpdates <= 0)
        {
            ExplodeNail(GlobalPosition);
            return;
        }
        DealNailTickHit(_latchedTarget);
        _nailHitsDone++;
        PierceRemaining = Mathf.Max(0, PierceRemaining - 1);
        if (_nailHitsDone >= 3 || PierceRemaining <= 0)
            ExplodeNail(GlobalPosition);
    }

    private void HandleNailTerrainHit(Vector3 normal)
    {
        NailState = 1;
        _nailFallUpdatesLeft = SpecialGunCatalog.NailFallExplosionDelayTicks;
        TileCollide = false;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f
            ? Velocity.Normalized()
            : -normal;
        Velocity = dir * SpecialGunCatalog.PxPerTickToWorldPerSec(SpecialGunCatalog.NailFallSpeedPxPerTick);
    }

    private void StepEmbeddedNail(float subDt)
    {
        float decay = Mathf.Pow(SpecialGunCatalog.NailFallDecayPerTick, subDt * 60f);
        Velocity *= decay;
        GlobalPosition += Velocity * subDt;
        _nailFallUpdatesLeft--;
        if (_nailFallUpdatesLeft <= 0)
            ExplodeNail(GlobalPosition);
    }

    private void ExplodeNail(Vector3 center)
    {
        if (HasExploded || _finished) return;
        HasExploded = true;
        _finished = true;
        GlobalPosition = center;
        Velocity = Vector3.Zero;
        if (_sprite != null) _sprite.Visible = false;
        if (_fallback != null) _fallback.Visible = false;
        BuildExplosionVisual();
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
        {
            _explodeTimer = ExplosionVisualDuration;
            return;
        }
        int explosionDamage = Mathf.Max(1, (int)(Damage * SpecialGunCatalog.NailExplosionDamageMultiplier));
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 entityCenter = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (entityCenter.DistanceTo(center) > ExplosionRadius + 0.55f) continue;
            Vector3 kb = entityCenter - center;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.ReceiveDamage(explosionDamage, kb, Knockback, Kind, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                ExplosionHitCount++;
        }
        _explodeTimer = ExplosionVisualDuration;
    }

    private void ExplodeArea(bool spawnShrapnel)
    {
        if (HasExploded || _finished) return;
        HasExploded = true;
        _finished = true;
        Vector3 center = GlobalPosition;
        Vector3 lastVelocity = Velocity;
        Velocity = Vector3.Zero;
        if (_sprite != null) _sprite.Visible = false;
        if (_fallback != null) _fallback.Visible = false;
        BuildExplosionVisual();
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
        {
            _explodeTimer = ExplosionVisualDuration;
            return;
        }
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 entityCenter = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (entityCenter.DistanceTo(center) > ExplosionRadius + 0.55f) continue;
            Vector3 kb = entityCenter - center;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                ExplosionHitCount++;
        }
        if (spawnShrapnel && ProjectileId == SpecialGunCatalog.StyngerProjectileId)
        {
            int count = GD.RandRange(SpecialGunCatalog.StyngerShrapnelMinCount,
                SpecialGunCatalog.StyngerShrapnelMaxCount);
            Vector3 spawn = center - lastVelocity * (1f / SpecialGunCatalog.TicksPerSecond);
            for (int i = 0; i < count; i++)
            {
                Vector3 rnd = new(GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f);
                if (rnd.LengthSquared() < 0.0001f) rnd = Vector3.Up;
                float speed = SpecialGunCatalog.PxPerTickToWorldPerSec(
                    SpecialGunCatalog.StyngerShrapnelSpeedPxPerTick);
                if (SpawnChild(SpecialGunCatalog.StyngerShrapnelProjectileId, spawn,
                    rnd.Normalized() * speed, Damage, Knockback) != null)
                    SpawnedChildrenCount++;
            }
        }
        _explodeTimer = ExplosionVisualDuration;
    }

    private SpecialGunProjectile? SpawnChild(int projectileId, Vector3 position, Vector3 velocity,
        int damage, float knockback)
    {
        Node? parent = GetTree()?.CurrentScene is Main main ? main : GetParent();
        if (parent == null) return null;
        var child = Create(projectileId, OwnerPlayer, SourceItemId, damage, knockback, velocity,
            CritChance, ArmorPenetration);
        child.ApplyDamageVariance = ApplyDamageVariance;
        parent.AddChild(child);
        child.GlobalPosition = position;
        return child;
    }

    private void BuildExplosionVisual()
    {
        _explosionVisual = new MeshInstance3D
        {
            Name = "SpecialGunExplosion",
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

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
