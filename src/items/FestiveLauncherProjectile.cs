using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 festive launcher projectiles:
/// Snowman Cannon 338-341 / 803-810 + fragments 862/863 (aiStyle16 homing rockets),
/// Celebration Mk2 715-718 (aiStyle147, extraUpdates2, firework modes 0-6).
/// </summary>
public partial class FestiveLauncherProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public FestiveProjectileSpec Spec { get; private set; } = null!;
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
    public bool Finished => _finished;
    public bool HasExploded { get; private set; }
    public int BounceCount { get; private set; }
    public int DirectHitCount { get; private set; }
    public int ExplosionHitCount { get; private set; }
    public int SpawnedChildrenCount { get; private set; }
    public int ExplosionBurstCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float AgeSeconds => _ageSeconds;

    // Test/read metadata.
    public int ExtraUpdates => Spec.ExtraUpdates;
    public int MaxUpdates => Spec.MaxUpdates;
    public int PierceRemaining => Spec.Kind == FestiveProjectileKind.CelebrationRocket
        ? (InfinitePierce ? -1 : 1) : -1;
    public string SpriteName => Spec.SpriteName;
    public int SpriteFrames => Spec.SpriteFrames;
    public float ExplosionWidthPx => Spec.ExplosionWidthPx;
    public float ExplosionRadius => Spec.ExplosionRadiusWorld;
    public float ExplosionKnockback => Spec.UseProjectileKnockback
        ? Knockback : Spec.ExplosionKnockback;
    public int TileBreakRadius => Spec.TileBreakRadius;
    public float LifeSeconds => Spec.LifeSeconds;

    // Snowman Cannon homing state.
    public float HomingSearchRangePx => FestiveLauncherCatalog.SnowmanHomingSearchRangePx;
    public float HomingSpeedPxPerTick => FestiveLauncherCatalog.SnowmanHomingSpeedPxPerTick;
    public float Ai0 => _ai0;
    public bool HasHomingTarget => _snowmanTargetId != 0;
    public ulong HomingTargetId => _snowmanTargetId;

    // Celebration Mk2 715-718 state (ai[0] is the 0-6 firework mode).
    public int Mode { get; private set; }
    public float LocalAI0 => _localAi0;
    public float ExtraRocketPhase { get; private set; }
    public bool InfinitePierce { get; private set; }
    public float VisualScale { get; private set; } = 1f;
    public bool HasCelebrationHomingTarget => _celebrationTargetLocked;
    public ulong CelebrationHomingTargetId => _celebrationTargetId;

    private readonly List<Entity> _hostileBuffer = new();
    private readonly HashSet<ulong> _directHitIds = new();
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
    private ulong _snowmanTargetId;
    private ulong _celebrationTargetId;
    private Entity? _celebrationTarget;
    private bool _celebrationTargetLocked;
    private float _celebrationHomingSpeed;
    private Vector3 _wobblePerpendicular;
    private float _ai0;
    private float _localAi0;
    private float _ageSeconds;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.32f;

    public static FestiveLauncherProjectile Create(int projectileId, Player? owner,
        string sourceItemId, int damage, float knockback, Vector3 velocity, int critChance,
        int armorPenetration, int mode = 0, float extraPhase = 0f)
    {
        var spec = FestiveLauncherCatalog.GetProjectileSpec(projectileId);
        var projectile = new FestiveLauncherProjectile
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
            Mode = mode,
            ExtraRocketPhase = extraPhase,
        };
        if (spec.Kind == FestiveProjectileKind.CelebrationRocket)
        {
            var color = FestiveLauncherCatalog.GetCelebrationColor(mode);
            projectile._celebrationColor = color;
        }
        return projectile;
    }

    private Color _celebrationColor = new(1f, 0f, 0f);

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("festive_launcher_projectile");
        if (Spec.Kind == FestiveProjectileKind.CelebrationRocket)
            AddToGroup("celebration_rocket_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        Color color = Spec.Kind == FestiveProjectileKind.CelebrationRocket
            ? _celebrationColor : Spec.Color;
        var frames = Hd2dSprite.GetOrBuildSheet(Spec.SpriteName, Mathf.Max(1, Spec.SpriteFrames));
        if (frames.Length > 0)
        {
            int count = Mathf.Min(frames.Length, Mathf.Max(1, Spec.SpriteFrames));
            float pixel = Spec.PixelWorldSize;
            _sprite = new Hd2dSprite
            {
                Name = "FestiveLauncherSprite",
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
                Name = "FestiveLauncherFallback",
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = color,
                    EmissionEnabled = true,
                    Emission = color,
                    EmissionEnergyMultiplier = 2.6f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_fallback);
        }
        _light = new OmniLight3D
        {
            Name = "FestiveLauncherLight",
            LightColor = color,
            LightEnergy = 1.5f,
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
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        _ageSeconds += dt;
        if (Spec.Kind == FestiveProjectileKind.CelebrationRocket)
        {
            TickCelebrationRocket(dt);
            if (_sprite != null) _sprite.Scale = Vector3.One * VisualScale;
            if (_fallback != null) _fallback.Scale = Vector3.One * VisualScale;
            return;
        }
        TickSnowmanProjectile(dt);
    }

    private void TickSnowmanProjectile(float dt)
    {
        RemainingUpdates--;
        UpdateAge++;
        if (RemainingUpdates <= 3)
        {
            Explode();
            return;
        }
        if (Spec.Kind == FestiveProjectileKind.SnowmanRocket)
            TickSnowmanHoming();
        else
            TickSnowmanFragmentMovement();
        StepSubUpdate(dt);
    }

    private void TickSnowmanHoming()
    {
        _ai0 += 1f;
        bool hasTarget = false;
        Vector3 targetPoint = GlobalPosition + Velocity * 100f;
        if (_ai0 > FestiveLauncherCatalog.SnowmanAi0TargetSearchThreshold)
        {
            _ai0 = FestiveLauncherCatalog.SnowmanAi0TargetSearchThreshold;
            FillHostiles();
            float best = FestiveLauncherCatalog.SnowmanHomingSearchRangePx;
            ulong bestId = 0;
            foreach (var candidate in _hostileBuffer)
            {
                if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                    candidate.IsDead || candidate.IsQueuedForDeletion())
                    continue;
                Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
                float manhattan = ManhattanDistancePx(GlobalPosition, center);
                if (manhattan >= best) continue;
                if (!HasLineOfSight(GlobalPosition, center)) continue;
                best = manhattan;
                targetPoint = center;
                bestId = candidate.GetInstanceId();
                hasTarget = true;
            }
            _snowmanTargetId = hasTarget ? bestId : 0;
        }
        if (!hasTarget)
        {
            if (Velocity.LengthSquared() < 0.0001f)
                targetPoint = GlobalPosition + Vector3.Up;
            else
                targetPoint = GlobalPosition + Velocity.Normalized() * 100f;
        }
        float speed = FestiveLauncherCatalog.SnowmanHomingSpeedPxPerTick *
            FestiveLauncherCatalog.PxPerUpdateToWorldPerSec();
        Vector3 delta = targetPoint - GlobalPosition;
        if (delta.LengthSquared() < 0.0001f) delta = Vector3.Up;
        Vector3 desired = delta.Normalized() * speed;
        Velocity = Velocity.Lerp(desired, FestiveLauncherCatalog.SnowmanHomingLerp);
        // AI_016_Bombs unconditionally increments ai[0] again after the homing block.
        _ai0 += 1f;
    }

    private void TickSnowmanFragmentMovement()
    {
        if (UpdateAge > FestiveLauncherCatalog.FragmentGravityDelayUpdates)
        {
            if (Mathf.Abs(Velocity.Y) < 0.0001f &&
                (Mathf.Abs(Velocity.X) > 0.0001f || Mathf.Abs(Velocity.Z) > 0.0001f))
            {
                Velocity = new Vector3(
                    Velocity.X * FestiveLauncherCatalog.FragmentHorizontalDragWhenGroundedPerUpdate,
                    Velocity.Y,
                    Velocity.Z * FestiveLauncherCatalog.FragmentHorizontalDragWhenGroundedPerUpdate);
                float stop = 0.01f * FestiveLauncherCatalog.PxPerUpdateToWorldPerSec();
                if (Mathf.Abs(Velocity.X) < stop) Velocity = new Vector3(0f, Velocity.Y, Velocity.Z);
                if (Mathf.Abs(Velocity.Z) < stop) Velocity = new Vector3(Velocity.X, Velocity.Y, 0f);
            }
            Velocity += Vector3.Down *
                (FestiveLauncherCatalog.GravityPxPerUpdateSquared *
                 FestiveLauncherCatalog.PxPerUpdateToWorldPerSec());
        }
    }

    private void TickCelebrationRocket(float dt)
    {
        int substeps = Spec.MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished && !HasExploded; i++)
        {
            RemainingUpdates--;
            if (RemainingUpdates <= 0)
            {
                Explode();
                break;
            }
            UpdateAge++;
            _localAi0 += 1f;
            TickCelebrationMode(subDt);
            if (_finished || HasExploded) break;
            StepSubUpdate(subDt);
        }
    }

    private float CelebrationSpeedFactor =>
        FestiveLauncherCatalog.PxPerUpdateToWorldPerSec(Spec.ExtraUpdates);

    private void TickCelebrationMode(float subDt)
    {
        float factor = CelebrationSpeedFactor;
        float maxDown = FestiveLauncherCatalog.CelebrationRocketMaxDownSpeedPxPerTick * factor;
        switch (Mode)
        {
            case 0:
                if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeZeroGravityDelayUpdates)
                {
                    Velocity += Vector3.Down *
                        (FestiveLauncherCatalog.CelebrationModeZeroGravityPx * factor);
                    InfinitePierce = true;
                }
                ClampCelebrationDownSpeed(maxDown);
                if (_localAi0 > FestiveLauncherCatalog.CelebrationModeZeroGravityDelayUpdates &&
                    Mathf.Abs(_localAi0 % 20f) < 0.0001f)
                    ExplosionBurstCount++;
                break;
            case 1:
                if (Mathf.Abs(_localAi0 - FestiveLauncherCatalog.CelebrationModeOneJumpUpdate) < 0.0001f)
                    Velocity += Vector3.Up *
                        (FestiveLauncherCatalog.CelebrationModeOneJumpPx * factor);
                if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeOneJumpUpdate)
                {
                    Velocity += Vector3.Down *
                        (FestiveLauncherCatalog.CelebrationModeOneGravityPx * factor);
                    VisualScale = Mathf.Min(2.5f, VisualScale + 0.015f);
                }
                ClampCelebrationDownSpeed(maxDown);
                break;
            case 2:
                if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeTwoGravityDelayUpdates)
                    Velocity += Vector3.Down *
                        (FestiveLauncherCatalog.CelebrationModeTwoGravityPx * factor);
                ClampCelebrationDownSpeed(maxDown);
                break;
            case 3:
                TickCelebrationModeThree(factor, maxDown);
                break;
            case 4:
                TickCelebrationModeFour(factor, maxDown);
                break;
            case 5:
                if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeFiveGravityDelayUpdates)
                    Velocity += Vector3.Down *
                        (FestiveLauncherCatalog.CelebrationModeFiveGravityPx * factor);
                ClampCelebrationDownSpeed(maxDown);
                break;
            default:
                if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeSixGravityDelayUpdates)
                    Velocity += Vector3.Down *
                        (FestiveLauncherCatalog.CelebrationModeSixGravityPx * factor);
                ClampCelebrationDownSpeed(maxDown);
                break;
        }
    }

    private void TickCelebrationModeThree(float factor, float maxDown)
    {
        if (_celebrationHomingSpeed <= 0f)
            _celebrationHomingSpeed = Velocity.Length();
        if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeThreeSearchDelayUpdates)
        {
            if (!_celebrationTargetLocked)
            {
                FillHostiles();
                float best = FestiveLauncherCatalog.CelebrationModeThreeHomingRangePx;
                Entity? picked = null;
                ulong pickedId = 0;
                foreach (var candidate in _hostileBuffer)
                {
                    if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                        candidate.IsDead || candidate.IsQueuedForDeletion())
                        continue;
                    Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
                    float manhattan = ManhattanDistancePx(GlobalPosition, center);
                    if (manhattan >= best) continue;
                    if (!HasLineOfSight(GlobalPosition, center)) continue;
                    best = manhattan;
                    picked = candidate;
                    pickedId = candidate.GetInstanceId();
                }
                if (picked != null)
                {
                    _celebrationTarget = picked;
                    _celebrationTargetId = pickedId;
                    _celebrationTargetLocked = true;
                }
            }
            else if (_celebrationTarget == null || !GodotObject.IsInstanceValid(_celebrationTarget) ||
                _celebrationTarget.IsDead || _celebrationTarget.IsQueuedForDeletion())
            {
                _celebrationTarget = null;
                _celebrationTargetId = 0;
                _celebrationTargetLocked = false;
            }
        }
        if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeThreeGravityDelayUpdates &&
            !_celebrationTargetLocked)
            Velocity += Vector3.Down * (0.15f * factor);
        ClampCelebrationDownSpeed(maxDown);
        if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeThreeSearchDelayUpdates &&
            _celebrationTargetLocked && _celebrationTarget != null)
        {
            Vector3 center = _celebrationTarget.GlobalPosition + Vector3.Up * 0.7f;
            float manhattan = ManhattanDistancePx(GlobalPosition, center);
            if (manhattan < FestiveLauncherCatalog.CelebrationModeThreeLockRangePx)
            {
                Vector3 delta = center - GlobalPosition;
                if (delta.LengthSquared() > 0.0001f)
                {
                    float speed = _celebrationHomingSpeed > 0.0001f
                        ? _celebrationHomingSpeed
                        : Velocity.Length();
                    Vector3 desired = delta.Normalized() * speed;
                    Velocity = (Velocity * 7f + desired) / 8f;
                }
            }
        }
    }

    private void TickCelebrationModeFour(float factor, float maxDown)
    {
        if (Mathf.Abs(_localAi0 - 1f) < 0.0001f && Mathf.Abs(ExtraRocketPhase - 1f) < 0.0001f)
            _localAi0 += FestiveLauncherCatalog.CelebrationModeFourWobbleOffsetUpdates;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        if (_wobblePerpendicular.LengthSquared() < 0.001f)
        {
            Vector3 perp = Vector3.Up.Cross(dir);
            _wobblePerpendicular = perp.LengthSquared() > 0.001f
                ? perp.Normalized()
                : Vector3.Right;
        }
        float phase = _localAi0 * (Mathf.Pi / FestiveLauncherCatalog.CelebrationModeFourWobblePhasePeriod);
        float lateral = Mathf.Cos(phase);
        GlobalPosition += _wobblePerpendicular *
            (lateral * FestiveLauncherCatalog.CelebrationModeFourWobbleDisplacementPx *
             FestiveLauncherCatalog.WorldUnitsPerPixel);
        VisualScale = 2f;
        if (_localAi0 >= FestiveLauncherCatalog.CelebrationModeFourGravityDelayUpdates)
            Velocity += Vector3.Down *
                (FestiveLauncherCatalog.CelebrationModeFourGravityPx * factor);
        ClampCelebrationDownSpeed(maxDown);
    }

    private void ClampCelebrationDownSpeed(float maxDownWorldPerSec)
    {
        if (Velocity.Y < -maxDownWorldPerSec)
            Velocity = new Vector3(Velocity.X, -maxDownWorldPerSec, Velocity.Z);
    }

    private void StepSubUpdate(float subDt)
    {
        FillHostiles();
        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * subDt;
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
            if (InfinitePierce && _directHitIds.Contains(candidate.GetInstanceId()))
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEnemyContact(Entity target)
    {
        ulong id = target.GetInstanceId();
        if (Spec.Kind == FestiveProjectileKind.CelebrationRocket)
        {
            if (_directHitIds.Contains(id)) return;
            _directHitIds.Add(id);
            DealDirectHit(target, Damage);
            if (InfinitePierce) return;
            _directHitEntityId = id;
            Explode();
            return;
        }
        if (_directHitIds.Contains(id)) return;
        _directHitIds.Add(id);
        _directHitEntityId = id;
        DealDirectHit(target, Damage);
        RemainingUpdates = 3;
        Velocity = Vector3.Zero;
    }

    private void DealDirectHit(Entity target, int amount)
    {
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(amount, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            DirectHitCount++;
            LastHitDamage = before - after;
        }
    }

    private void HandleTerrainContact(Vector3 normal)
    {
        if (Spec.Kind == FestiveProjectileKind.CelebrationRocket)
        {
            Explode();
            return;
        }
        if (Spec.Kind == FestiveProjectileKind.SnowmanRocket)
        {
            Velocity = Vector3.Zero;
            RemainingUpdates = 3;
            return;
        }
        float vn = Velocity.Dot(normal);
        if (vn < 0f)
        {
            float normalSpeedPx = -vn / FestiveLauncherCatalog.PxPerUpdateToWorldPerSec();
            if (normalSpeedPx > FestiveLauncherCatalog.BounceMinNormalSpeedPxPerTick)
            {
                Velocity -= normal * (2f * vn);
                Velocity *= FestiveLauncherCatalog.BounceRestitution;
                BounceCount++;
            }
            else
            {
                Velocity -= normal * vn;
            }
        }
    }

    private float ManhattanDistancePx(Vector3 a, Vector3 b)
    {
        Vector3 d = (a - b) / FestiveLauncherCatalog.WorldUnitsPerPixel;
        return Mathf.Abs(d.X) + Mathf.Abs(d.Y) + Mathf.Abs(d.Z);
    }

    private bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return true;
        _excludeRids.Clear();
        if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
        foreach (var hostile in _hostileBuffer)
        {
            if (hostile is CollisionObject3D collision)
                _excludeRids.Add(collision.GetRid());
        }
        _rayQuery.From = from;
        _rayQuery.To = to;
        _rayQuery.Exclude = _excludeRids;
        var ray = space.IntersectRay(_rayQuery);
        return ray.Count == 0;
    }

    private void Explode()
    {
        if (HasExploded || _finished) return;
        HasExploded = true;
        _finished = true;
        Vector3 center = GlobalPosition;
        Color explosionColor = Spec.Kind == FestiveProjectileKind.CelebrationRocket
            ? _celebrationColor : Spec.ExplosionColor;
        Velocity = Vector3.Zero;
        if (_sprite != null) _sprite.Visible = false;
        if (_fallback != null) _fallback.Visible = false;
        if (_light != null)
        {
            _light.LightColor = explosionColor;
            _light.LightEnergy = 0f;
        }
        BuildExplosionVisual(explosionColor);
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
        {
            _explodeTimer = ExplosionVisualDuration;
            return;
        }
        if (Spec.DestroysTiles && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.ExplodeTreeShakeArea(center, Spec.TileBreakRadius);
        float explosionKnockback = ExplosionKnockback;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
                entity.IsQueuedForDeletion())
                continue;
            ulong id = entity.GetInstanceId();
            if (id == _directHitEntityId || _directHitIds.Contains(id))
                continue;
            Vector3 entityCenter = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (entityCenter.DistanceTo(center) > ExplosionRadius + 0.55f) continue;
            Vector3 kb = entityCenter - center;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.ReceiveDamage(Damage, kb, explosionKnockback, Kind, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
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
        float pxToWorldVel = FestiveLauncherCatalog.PxPerUpdateToWorldPerSec();
        int childDamage = Damage / 2;
        for (int i = 0; i < FestiveLauncherCatalog.ClusterFragmentCount; i++)
        {
            float angle = baseAngle + i * Mathf.Tau / FestiveLauncherCatalog.ClusterFragmentCount;
            Vector3 dir = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
            float speedPx = (float)GD.RandRange(
                FestiveLauncherCatalog.ClusterFragmentMinSpeedPxPerTick,
                FestiveLauncherCatalog.ClusterFragmentMaxSpeedPxPerTick);
            Vector3 velocity = dir * (speedPx * pxToWorldVel) +
                Vector3.Up * (FestiveLauncherCatalog.ClusterFragmentUpBiasPxPerTick * pxToWorldVel);
            var child = Create(Spec.ClusterChildProjectileId, OwnerPlayer, SourceItemId,
                childDamage, 0f, velocity, CritChance, ArmorPenetration);
            child.ApplyDamageVariance = ApplyDamageVariance;
            child.RemainingUpdates = 60 - GD.RandRange(0,
                FestiveLauncherCatalog.ClusterFragmentMinTimeLeftSubtract - 1);
            parent.AddChild(child);
            child.GlobalPosition = center;
            SpawnedChildrenCount++;
        }
    }

    private void BuildExplosionVisual(Color explosionColor)
    {
        float radius = Mathf.Max(0.35f, ExplosionRadius * 0.42f);
        _explosionVisual = new MeshInstance3D
        {
            Name = "FestiveLauncherExplosion",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(explosionColor.R, explosionColor.G,
                    explosionColor.B, 0.58f),
                EmissionEnabled = true,
                Emission = explosionColor,
                EmissionEnergyMultiplier = 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(_explosionVisual);
        if (_light != null)
        {
            _light.LightColor = explosionColor;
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
