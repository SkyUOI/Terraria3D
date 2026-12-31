using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 arrow ammo projectile implementation (Projectile 1 WoodenArrow,
/// 2 FlamingArrow, 4 UnholyArrow, 5 JestersArrow, 41 HellfireArrow, 91 HolyArrow +
/// 92 HallowStar, 103 CursedArrow, 172 FrostburnArrow, 225 ChlorophyteArrow,
/// 278 IchorArrow, 282 VenomArrow, 474 BoneArrow, 639 MoonlordArrow +
/// 640 MoonlordArrowTrail, 1006 ShimmerArrow). Reprocesses extraUpdates as
/// physics sub-steps and applies source-backed delayed gravity, debuffs, bouncing,
/// piercing, explosions and kill-spawned children.
/// </summary>
public partial class SpecialArrowProjectile : Node3D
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
    public float Knockback { get; set; } = 3.5f;

    public Vector3 Velocity { get; set; }
    public int ExtraUpdates { get; set; }
    public int TimeLeftUpdates { get; set; } = 3600;
    public int RemainingUpdates { get; set; } = 3600;
    public int UpdateAge { get; private set; }
    public int PierceRemaining { get; set; } = 1;
    public int LocalNpcHitCooldownTicks { get; set; } = -1;
    public bool IgnoreWater { get; set; }
    public bool TileCollide { get; set; } = true;

    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03125f;
    public float VisualScale { get; set; } = 1f;
    public Color BoltColor { get; set; } = new(0.95f, 0.9f, 0.8f);
    public Color LightColor { get; set; } = new(0.95f, 0.9f, 0.8f);
    public Color ExplosionColor { get; set; } = new(1f, 0.55f, 0.2f);
    public float CollisionRadius { get; set; } = 0.38f;

    /// <summary>Signed vanilla px/update^2 (+ down, - up).</summary>
    public float GravityPxPerUpdateSquared { get; set; }
    public int GravityDelayUpdates { get; set; } = -1;
    public int GravityRemainingUpdatesThreshold { get; set; } = -1;

    public bool BounceOnTerrain { get; set; }
    public int MaxTerrainBounces { get; set; }
    public float FirstBounceDamageDecay { get; set; } = 1f;
    public bool RetargetOnBounce { get; set; }
    /// <summary>Projectile 469 Bee's Knees arrow: on death spawns 3-6 ranged bees.</summary>
    public bool SpawnBeesOnDeath { get; set; }

    public bool ExplodeOnDeath { get; set; }
    public float ExplosionRadius { get; set; }
    public bool SpawnHallowStarOnDeath { get; set; }
    public int HallowStarDamageDivisor { get; set; } = 1;
    public bool IsHallowStar { get; set; }
    public bool HallowStarSpawnsFollowup { get; set; }
    public float HallowStarSpeedPxPerTick { get; set; } = 22f;
    /// <summary>Type 92 ai[0]: 1 = spawned from Holy Arrow 91 and kills spawn a follow-up star.</summary>
    public float Ai0Marker { get; set; }
    /// <summary>Type 92 ai[1]: 2D impact Y; tileCollide enabled once below it (3D Y &lt; trigger).</summary>
    public float? HallowStarTriggerY { get; set; }

    public bool SpawnMoonlordEchoOnDeath { get; set; }
    public int EchoProjectileId { get; set; } = SpecialArrowCatalog.MoonlordArrowEchoProjectileId;
    public bool EchoDelayFromRemainingUpdates { get; set; }
    /// <summary>Type 640 ai[1]: skip this many substeps before moving (and before aging).</summary>
    public int EchoDelayUpdates { get; set; }
    public int EchoRemainingDelayUpdates => Math.Max(0, _echoDelayRemaining);

    public float HitDamageDecay { get; set; } = 1f;
    public IReadOnlyList<SpecialAmmoBuffSpec> OnHitBuffs { get; set; } =
        Array.Empty<SpecialAmmoBuffSpec>();

    /// <summary>Projectile 485 Hellwing steering target (vanilla ai[0]/ai[1] in world/s).</summary>
    public Vector3 SteeringTargetVelocity { get; set; }
    public float SteeringBlendDenominator { get; set; } = 40f;
    public int ShadowFlameTicksMin { get; set; }
    public int ShadowFlameTicksMax { get; set; }

    /// <summary>Vanilla Harpy Charm / Seraph Necklace / Phoenix Quiver mark.</summary>
    public bool HarpyCharmed { get; private set; }
    public bool HarpyCharmConsumed { get; private set; }
    public bool PhoenixQuivered { get; private set; }
    public bool SeraphNecklaced { get; private set; }
    public int HarpyCharmItemId { get; private set; }
    public bool HarpyCharmEligible => IsVanillaArrowProjectile;

    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    /// <summary>Vanilla Projectile.arrow flag: 92 HallowStar and 640 echo trail are not arrows.</summary>
    public bool IsVanillaArrowProjectile =>
        ProjectileId != SpecialArrowCatalog.HallowStarProjectileId &&
        ProjectileId != SpecialArrowCatalog.MoonlordArrowEchoProjectileId;
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * SpecialArrowCatalog.TicksPerSecond);
    public float RemainingLifeSeconds =>
        RemainingUpdates / (MaxUpdates * SpecialArrowCatalog.TicksPerSecond);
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
    public int SpawnedHallowStars { get; private set; }
    public int SpawnedMoonlordEchoes { get; private set; }
    public int RetargetCount { get; private set; }
    public bool IsExplosionVisible =>
        _explosionVisual != null && GodotObject.IsInstanceValid(_explosionVisual);
    public bool GravityActiveForTest { get; private set; }

    private readonly HashSet<ulong> _hitIds = new();
    private readonly List<Entity> _hostileBuffer = new();
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = 1 };
    private readonly PhysicsRayQueryParameters3D _losQuery = new() { CollisionMask = 1 };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private MeshInstance3D? _quad;
    private MeshInstance3D? _fallback;
    private OmniLight3D? _light;
    private MeshInstance3D? _explosionVisual;
    private Vector3 _spawnPosition;
    private Vector3 _initialVelocity;
    private bool _initialCaptured;
    private ulong? _lastEntityHitId;
    private int _echoDelayRemaining;
    private float _age;
    private float _explodeTimer;
    private bool _finished;
    private const float ExplosionVisualDuration = 0.28f;
    private const float NpcCenterHeight = 0.7f;

    public static SpecialArrowProjectile Create(int projectileId, Player? owner,
        string sourceItemId, int damage, float knockback, Vector3 velocity, int critChance,
        int armorPenetration)
    {
        var spec = SpecialArrowCatalog.GetProjectileSpec(projectileId);
        return new SpecialArrowProjectile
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
            SpriteFrames = spec.SpriteFrames,
            SpritePixelWorldSize = spec.PixelWorldSize,
            VisualScale = spec.Scale > 0f ? spec.Scale : 1f,
            BoltColor = spec.Color,
            LightColor = spec.Color,
            ExplosionColor = spec.ExplosionColor,
            CollisionRadius = spec.CollisionRadius,
            GravityPxPerUpdateSquared = spec.GravityPxPerUpdateSquared,
            GravityDelayUpdates = spec.GravityDelayUpdates,
            GravityRemainingUpdatesThreshold = spec.GravityRemainingUpdatesThreshold,
            BounceOnTerrain = spec.BounceOnTerrain,
            MaxTerrainBounces = spec.MaxTerrainBounces,
            FirstBounceDamageDecay = spec.FirstBounceDamageDecay,
            RetargetOnBounce = spec.RetargetOnBounce,
            SpawnBeesOnDeath = spec.SpawnBeesOnDeath,
            ExplodeOnDeath = spec.ExplodeOnDeath,
            ExplosionRadius = spec.ExplosionRadiusWorld,
            SpawnHallowStarOnDeath = spec.SpawnHallowStarOnDeath,
            HallowStarDamageDivisor = spec.HallowStarDamageDivisor,
            IsHallowStar = spec.IsHallowStar,
            HallowStarSpawnsFollowup = spec.HallowStarSpawnsFollowup,
            HallowStarSpeedPxPerTick = spec.HallowStarSpeedPxPerTick,
            SpawnMoonlordEchoOnDeath = spec.SpawnMoonlordEchoOnDeath,
            EchoProjectileId = spec.EchoProjectileId,
            EchoDelayFromRemainingUpdates = spec.EchoDelayFromRemainingUpdates,
            HitDamageDecay = spec.HitDamageDecay,
            OnHitBuffs = spec.OnHitBuffs,
            ShadowFlameTicksMin = spec.ShadowFlameTicksMin,
            ShadowFlameTicksMax = spec.ShadowFlameTicksMax,
        };
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_arrow_projectile");
        if (!IsHallowStar)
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
        bool usableTexture = texture != null && texture.GetWidth() >= 2 && texture.GetHeight() >= 2;
        if (usableTexture && SpriteFrames > 1)
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, SpriteFrames);
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, SpriteFrames);
                float pixel = SpritePixelWorldSize * VisualScale;
                AddChild(new Hd2dSprite
                {
                    Name = "ArrowAnimatedSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    SheetColumns = 1,
                    SheetRows = Mathf.Max(1, SpriteFrames),
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = count > 1 ? count : 0,
                    AnimationFps = 30f,
                    PixelWorldSize = pixel,
                    BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                    AlwaysAnimate = count > 1,
                });
            }
        }
        else if (usableTexture)
        {
            _quad = new MeshInstance3D
            {
                Name = "ArrowProjectileQuad",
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
                Name = "ArrowProjectileFallback",
                Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.8f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_fallback);
        }
        _light = new OmniLight3D
        {
            Name = "ArrowProjectileLight",
            LightColor = LightColor,
            LightEnergy = ExplosionRadius > 0f ? 1.8f : 0.9f,
            OmniRange = ExplosionRadius > 0f ? 5.0f : 3.0f,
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

        // Lazy Player.Update_HarpyCharm tick: one scan opportunity per physics frame.
        OwnerPlayer.TryApplyHarpyCharmProc();

        int substeps = MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished && !HasExploded; i++)
        {
            // Type 640 waits ai[1] substeps and skips aging/movement entirely.
            if (_echoDelayRemaining > 0)
            {
                _echoDelayRemaining--;
                continue;
            }
            if (!_initialCaptured)
            {
                _initialCaptured = true;
                _spawnPosition = GlobalPosition;
                _initialVelocity = Velocity;
            }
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
        if (IsHallowStar)
        {
            if (TileCollide == false && HallowStarTriggerY.HasValue &&
                GlobalPosition.Y < HallowStarTriggerY.Value)
            {
                // AI style 5 type 92: tileCollide becomes true below ai[1] (2D Y).
                TileCollide = true;
            }
            return;
        }

        // AI_001 arrow gravity branches: flag3=true arrows increment ai[0] each
        // update and use their per-type delay; flag3=false arrows (5 Jester) never
        // gain gravity.
        if (GravityDelayUpdates >= 0 && UpdateAge >= GravityDelayUpdates)
        {
            ApplyGravity();
            GravityActiveForTest = true;
        }
        else if (GravityRemainingUpdatesThreshold >= 0 &&
            RemainingUpdates <= GravityRemainingUpdatesThreshold)
        {
            // Projectile 639: gravity starts once timeLeft <= MaxUpdates*45-14.
            ApplyGravity();
            GravityActiveForTest = true;
        }
        if (SteeringTargetVelocity.LengthSquared() > 0.0001f)
        {
            // Projectile 485: velocity = (velocity * 39 + target) / 40.
            float denom = SteeringBlendDenominator > 1f ? SteeringBlendDenominator : 40f;
            Velocity = (Velocity * (denom - 1f) + SteeringTargetVelocity) / denom;
        }
        if (HarpyCharmed && !HarpyCharmConsumed)
            TickHarpyCharmHoming();
    }

    /// <summary>
    /// Projectile.ApplyHarpyCharm: rotate velocity toward the target (maxChange
    /// = PI, so full turn), set charm flags and cap timeLeft at 300 updates.
    /// </summary>
    public void ApplyHarpyCharm(Entity target, int itemId)
    {
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 delta = targetCenter - GlobalPosition;
        if (delta.LengthSquared() < 0.000001f)
            delta = Velocity.LengthSquared() > 0.000001f ? Velocity : Vector3.Forward;
        Vector3 dir = delta.Normalized();
        float speed = Velocity.Length();
        if (speed < 0.0001f)
            speed = SpecialArrowCatalog.WorldUnitsPerPixel * SpecialArrowCatalog.TicksPerSecond * MaxUpdates;
        Velocity = dir * speed;
        HarpyCharmed = true;
        HarpyCharmConsumed = false;
        PhoenixQuivered = itemId == Player.PhoenixQuiverItemId;
        SeraphNecklaced = itemId == Player.SeraphNecklaceItemId;
        HarpyCharmItemId = itemId;
        if (TimeLeftUpdates > Player.HarpyCharmTimeLeftCapUpdates)
            TimeLeftUpdates = Player.HarpyCharmTimeLeftCapUpdates;
        if (RemainingUpdates > Player.HarpyCharmTimeLeftCapUpdates)
            RemainingUpdates = Player.HarpyCharmTimeLeftCapUpdates;
    }

    /// <summary>Rendered showcase helper: mark an arrow as HarpyCharmed without a live target.</summary>
    public void ConfigureHarpyCharmForShowcase(int itemId, Vector3 velocity)
    {
        HarpyCharmed = true;
        HarpyCharmConsumed = false;
        PhoenixQuivered = itemId == Player.PhoenixQuiverItemId;
        SeraphNecklaced = itemId == Player.SeraphNecklaceItemId;
        HarpyCharmItemId = itemId;
        Velocity = velocity;
        if (TimeLeftUpdates > Player.HarpyCharmTimeLeftCapUpdates)
            TimeLeftUpdates = Player.HarpyCharmTimeLeftCapUpdates;
        if (RemainingUpdates > Player.HarpyCharmTimeLeftCapUpdates)
            RemainingUpdates = Player.HarpyCharmTimeLeftCapUpdates;
    }

    /// <summary>AI_001 HarpyCharmed steering appended at the end of arrow AI.</summary>
    private void TickHarpyCharmHoming()
    {
        Entity? target = OwnerPlayer?.FindHarpyCharmTarget(GlobalPosition);
        if (target == null)
        {
            HarpyCharmConsumed = true;
            return;
        }
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 delta = targetCenter - GlobalPosition;
        if (delta.LengthSquared() < 0.000001f) return;
        Vector3 dir = delta.Normalized();
        float speed = Velocity.Length();
        float unitSpeed = SpecialArrowCatalog.WorldUnitsPerPixel *
            SpecialArrowCatalog.TicksPerSecond * MaxUpdates;
        float pxPerUpdate = speed / Math.Max(0.0001f, unitSpeed);
        if (pxPerUpdate < 1f)
        {
            pxPerUpdate = 1f;
            speed = unitSpeed;
        }
        Velocity = dir * speed;
        if (pxPerUpdate < Player.HarpyCharmMinSpeedPxPerUpdate)
            Velocity *= Player.HarpyCharmSpeedAcceleration;
        if (UpdateAge % 3 == 0)
            SpawnHarpyCharmTrail();
    }

    private void SpawnHarpyCharmTrail()
    {
        Node? parent = GetTree()?.CurrentScene ?? GetParent();
        if (parent == null || HarpyCharmItemId <= 0) return;
        entities.bosses.DeerclopsDustBurst.Spawn(parent, GlobalPosition, 1,
            Player.HarpyCharmParticleColor(HarpyCharmItemId),
            0.35f, 0.15f, 0.28f, 0.04f, "harpy_charm_dust");
    }

    private void ApplyGravity()
    {
        if (GravityPxPerUpdateSquared == 0f) return;
        float accelPerUpdate = GravityPxPerUpdateSquared *
            SpecialArrowCatalog.WorldUnitsPerPixel *
            SpecialArrowCatalog.TicksPerSecond * MaxUpdates;
        // Positive px gravity is downward (-Y world); negative is upward (ShimmerArrow).
        Velocity += Vector3.Down * accelPerUpdate;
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
        if (LocalNpcHitCooldownTicks > 0)
        {
            // Arrows in this batch don't use timed local immunity except -1.
            return _hitIds.Contains(candidate.GetInstanceId());
        }
        return _hitIds.Contains(candidate.GetInstanceId());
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
        _hitIds.Add(target.GetInstanceId());
        Vector3 dir = Velocity.LengthSquared() > 0.0001f
            ? Velocity.Normalized()
            : Vector3.Forward;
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
        _lastEntityHitId = target.GetInstanceId();
        ApplyOnHitBuffs(target);
        if (IsVanillaArrowProjectile && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.ApplyArrowAccessoryOnHit(target, Damage,
                target.GlobalPosition + Vector3.Up * 0.7f);
        if (IsVanillaArrowProjectile)
        {
            // Projectile.Damage_PVE_Inner arrow branch: any aiStyle-1 arrow hit
            // marks HarpyCharm consumed/charmed so it cannot be charmed later.
            HarpyCharmed = true;
            HarpyCharmConsumed = true;
        }
        if (IsVanillaArrowProjectile && OwnerPlayer != null &&
            OwnerPlayer.IsPhantasmTimeActive)
            OwnerPlayer.SpawnPhantasmEchoesForArrowHit(this, target);
        if (ProjectileId == SpecialArrowCatalog.HellfireArrowProjectileId)
        {
            // Projectile.Damage: if (type == 41 && timeLeft > 1) timeLeft = 1;
            if (RemainingUpdates > 1)
                RemainingUpdates = 1;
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
        if (ShadowFlameTicksMax > 0)
        {
            int ticks = GD.RandRange(ShadowFlameTicksMin, ShadowFlameTicksMax);
            float seconds = ticks / SpecialArrowCatalog.TicksPerSecond;
            if (seconds > 0f)
            {
                target.ApplyEntityDebuff("ShadowFlame", seconds);
                LastAppliedBuffId = "ShadowFlame";
                LastAppliedBuffSeconds = seconds;
            }
        }
    }

    private void HandleTerrainHit(Vector3 point, Vector3 normal)
    {
        if (IsHallowStar)
        {
            Die(point, null);
            return;
        }
        bool canBounce = BounceOnTerrain && BounceCount < MaxTerrainBounces;
        if (canBounce)
        {
            BounceCount++;
            if (BounceCount == 1 && FirstBounceDamageDecay < 0.9999f)
                Damage = (int)(Damage * FirstBounceDamageDecay);
            Vector3 reflected = Velocity.Bounce(normal);
            if (reflected.LengthSquared() < 0.000001f)
            {
                Die(point, null);
                return;
            }
            Velocity = reflected;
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
        float range = SpecialArrowCatalog.ChlorophyteArrowRetargetRangePx *
            SpecialArrowCatalog.WorldUnitsPerPixel;
        Entity? target = FindNearestHostile(range);
        if (target == null) return;
        float speed = Velocity.Length();
        Vector3 center = target.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 offset = center - GlobalPosition;
        if (offset.LengthSquared() < 0.0001f) return;
        Vector3 aimPoint = center + Vector3.Up * 0.35f;
        Vector3 aimOffset = aimPoint - GlobalPosition;
        if (aimOffset.LengthSquared() < 0.0001f) aimOffset = offset;
        Velocity = aimOffset.Normalized() * speed;
        RetargetCount++;
    }

    private Entity? FindNearestHostile(float maxRangeWorld)
    {
        Entity? best = null;
        float bestDistance = maxRangeWorld;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * NpcCenterHeight;
            float distance = center.DistanceTo(GlobalPosition);
            if (distance >= bestDistance) continue;
            if (!HasLineOfSight(candidate)) continue;
            bestDistance = distance;
            best = candidate;
        }
        return best;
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
        return collider is Entity;
    }

    private void Die(Vector3 position, ulong? skipInstanceId)
    {
        if (_finished) return;
        if (ExplodeOnDeath)
        {
            ulong? explosionSkip = skipInstanceId ?? _lastEntityHitId;
            Explode(position, explosionSkip);
            return;
        }
        SpawnDeathChildren(position);
        _finished = true;
        QueueFree();
    }

    private void SpawnDeathChildren(Vector3 position)
    {
        if (SpawnBeesOnDeath && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.SpawnBeesKneesBees(position, Velocity, Damage, ArmorPenetration);
        if (SpawnMoonlordEchoOnDeath)
            SpawnMoonlordEcho(position);
        if (SpawnHallowStarOnDeath || (IsHallowStar && HallowStarSpawnsFollowup && Ai0Marker > 0f))
            SpawnHallowStar(position, spawnFollowupMarker: SpawnHallowStarOnDeath ||
                (IsHallowStar && Ai0Marker > 0f), divisor: SpawnHallowStarOnDeath
                ? HallowStarDamageDivisor : 1);
        if (ProjectileId == SpecialArrowCatalog.HellfireArrowProjectileId)
            SpawnImpactDust(position, 31, 10);
    }

    private void SpawnMoonlordEcho(Vector3 position)
    {
        int delay = EchoDelayFromRemainingUpdates ? Math.Max(1, RemainingUpdates + 1) : 1;
        var parent = GetParent();
        if (parent == null) return;
        var echo = Create(EchoProjectileId, OwnerPlayer, SourceItemId, Damage, Knockback,
            _initialVelocity, CritChance, ArmorPenetration);
        echo.EchoDelayUpdates = delay;
        echo._echoDelayRemaining = delay;
        parent.AddChild(echo);
        echo.GlobalPosition = _initialCaptured ? _spawnPosition : position;
        SpawnedMoonlordEchoes++;
    }

    private void SpawnHallowStar(Vector3 position, bool spawnFollowupMarker, int divisor)
    {
        var parent = GetParent();
        if (parent == null) return;
        float lateral = (float)GD.RandRange(-SpecialArrowCatalog.HallowStarLateralSpreadPx,
            SpecialArrowCatalog.HallowStarLateralSpreadPx) * SpecialArrowCatalog.WorldUnitsPerPixel;
        float height = (float)GD.RandRange(SpecialArrowCatalog.HallowStarMinAbovePx,
            SpecialArrowCatalog.HallowStarMaxAbovePx) * SpecialArrowCatalog.WorldUnitsPerPixel;
        float angle = GD.Randf() * Mathf.Tau;
        Vector3 lateralVector = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 spawnPos = position + lateralVector * lateral + Vector3.Up * height;
        Vector3 toTarget = position - spawnPos;
        if (toTarget.LengthSquared() < 0.0001f) toTarget = Vector3.Down;
        Vector3 velocity = toTarget.Normalized() *
            SpecialArrowCatalog.PxPerTickToWorldPerSec(HallowStarSpeedPxPerTick, 1);
        int childDamage = divisor > 1 ? Math.Max(1, Damage / divisor) : Damage;
        var star = Create(SpecialArrowCatalog.HallowStarProjectileId, OwnerPlayer,
            SourceItemId, childDamage, Knockback, velocity, CritChance, ArmorPenetration);
        // Type 91 sets ai[0]=1; the follow-up type 92 spawned by a marked star
        // leaves ai[0] at its default 0 (no further follow-up).
        star.Ai0Marker = IsHallowStar ? 0f : 1f;
        star.HallowStarTriggerY = position.Y;
        parent.AddChild(star);
        star.GlobalPosition = spawnPos;
        SpawnedHallowStars++;
    }

    private void SpawnImpactDust(Vector3 position, int dustId, int count)
    {
        Node? dustParent = GetTree()?.CurrentScene ?? GetParent();
        if (dustParent == null) return;
        VanillaDustBurst.Spawn(dustParent, position, dustId, count, 1.6f, 0.55f, 0.35f,
            1.1f, "vanilla_dust");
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
        SpawnImpactDust(position, 31, 10);
        SpawnImpactDust(position, 6, 5);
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
            Name = "ArrowExplosionBurst",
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
            _light.OmniRange = Mathf.Max(4.2f, ExplosionRadius * 2.2f);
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
