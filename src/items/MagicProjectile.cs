using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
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
    /// <summary>Delay before gravity begins (vanilla Aerial Bane Projectile 710 waits 20 updates).</summary>
    public float GravityDelaySeconds { get; set; }
    public Color BoltColor { get; set; } = new(0.35f, 0.72f, 1.0f);
    public DamageType Kind { get; set; } = DamageType.Magic;
    public Player? OwnerPlayer { get; set; }
    /// <summary>Client-side visual mirror of a host trap projectile; never collides or deals damage.</summary>
    public bool NetworkVisualOnly { get; set; }
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;
    public float LifeSeconds { get; set; } = 3.5f;
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - _age);
    public float HomingRange { get; set; }
    public float HomingSpeed { get; set; } = 15f;
    public float HomingTurn { get; set; } = 0.075f;
    public float RepeatHitCooldownSeconds { get; set; }
    /// <summary>Vanilla Projectile.usesLocalNPCImmunity: per projectile+target hit cooldown,
    /// allowing repeat hits without the target's global 0.66s i-frame blocking them.</summary>
    public bool UsesLocalNPCImmunity { get; set; }
    /// <summary>Vanilla Projectile.usesIDStaticNPCImmunity: shared cooldown per shooter/projectile type.</summary>
    public bool UsesStaticNPCImmunity { get; set; }
    public string ImmunityKey { get; set; } = "";
    public float LocalHitCooldownSeconds { get; set; }
    public float StaticHitCooldownSeconds { get; set; } = 0.5f;
    /// <summary>Player-guided projectile (Magic Missile / Rainbow Rod / Flamelash): steers toward
    /// the owner's current aim direction while alive (vanilla channeled projectile control).</summary>
    public bool GuidedByOwner { get; set; }
    public float GuidedSpeed { get; set; }
    public float GuidedTurnRate { get; set; } = 0.25f;
    public string SourceItemId { get; set; } = "";
    public int LocalImmunityHits { get; private set; }
    public int StaticImmunityHits { get; private set; }
    public int GuidedSteeringTicks { get; private set; }
    public int RepeatHits { get; private set; }
    public bool LastHitBypassedGlobalIFrame { get; private set; }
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
    /// <summary>Weather Pain (Projectile 969) solid-tile bounce: reflect axis * -0.75 like vanilla.</summary>
    // Optional sentry/blast trail + impact dust (Houndius Projectile_967).
    public Color TrailColor { get; set; } = Colors.Transparent;
    public float TrailIntervalSeconds { get; set; } = 0.04f;
    public int TrailDustParticlesSpawned { get; private set; }
    public int SplitShardsSpawned { get; private set; }
    public bool SpawnSoundPlayed { get; private set; }
    public bool IsAerialBaneShrapnel { get; private set; }
    public int ImpactSoundCount { get; private set; }
    public int AirborneBonusHits { get; private set; }
    public int LastAppliedDamage { get; private set; }
    public int ImpactDustCount { get; set; }
    public Color ImpactDustColor { get; set; } = new(0.95f, 0.80f, 0.45f);
    public string ImpactSoundName { get; set; } = "";
    public string DustGroupName { get; set; } = "deerclops_dust";
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private float _trailTimer;
    public bool BounceOnTerrain { get; set; }
    /// <summary>Horizontal velocity drag applied per 60 Hz tick after <see cref="GravityDelaySeconds"/> (thrown potions use 0.98 after 15 ticks).</summary>
    public float AirDragPerTick { get; set; } = 1f;
    public float MaxFallSpeed { get; set; }
    /// <summary>When non-empty, the projectile bursts as a thrown Love/Stink potion and applies this status to players/entities in radius.</summary>
    public string ShatterStatusBuffId { get; set; } = "";
    public bool ShatterOnTerrain { get; set; }
    public float ShatterRadius { get; set; } = 2.5f;
    public float ShatterDuration { get; set; } = 30f;
    public bool StatusPotionShattered => _statusPotionShattered;
    public int StatusPotionBursts { get; private set; }
    private bool _statusPotionShattered;
    public int TerrainBounceCount { get; private set; }
    public Vector3 LastTerrainBounceNormal { get; private set; }
    public bool HasWindLoop => _windLoop != null && GodotObject.IsInstanceValid(_windLoop);
    public bool WindLoopActive => HasWindLoop && _windLoop!.Playing;
    private AudioStreamPlayer3D? _windLoop;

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
    private float _periodicSpawnTimer;
    private int _periodicIndex;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("magic_projectile");
        _periodicSpawnTimer = PeriodicChildInterval;

        // COM-22 authentic Flying Dragon / Aerial Bane presentation and tuning.
        if (SpriteName == "Projectile_684")
        {
            // Vanilla Projectile 684: timeLeft = 60 ticks (1.0 s), piercing 5, white arc dust.
            LifeSeconds = Mathf.Min(LifeSeconds, 1.0f);
            CollisionRadius = Mathf.Max(CollisionRadius, 0.95f);
            if (TrailColor.A <= 0f)
                TrailColor = new Color(1f, 0.86f, 0.9f, 0.9f);
            TrailIntervalSeconds = 0.08f;
            string slashSound = $"dd2_sonic_boom_blade_slash_{GD.RandRange(0, 2)}";
            SoundManager.Play(slashSound, -8f, 0.05f);
            SpawnSoundPlayed = true;
        }
        else if (SpriteName == "Projectile_710")
        {
            // Vanilla Projectile 710: extraUpdates arrow; gravity after 20 updates.
            if (GravityDelaySeconds <= 0f && GravityScale > 0f)
                GravityDelaySeconds = 0.17f;
            if (TrailColor.A <= 0f)
                TrailColor = new Color(1f, 0.68f, 0.32f, 0.85f);
            TrailIntervalSeconds = 0.12f;
            if (ImpactDustCount <= 0)
            {
                ImpactDustCount = 10;
                ImpactDustColor = new Color(1f, 0.62f, 0.28f);
                ImpactSoundName = "Item_14";
            }
        }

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
        if (SpriteName == "Projectile_969")
        {
            BounceOnTerrain = true;
            // Vanilla Weather Pain plays the looping DD2 Book Staff twister sound.
            if (LocalAssets.Sound("dd2_book_staff_twister_loop") is { } stream)
            {
                if (stream is AudioStreamWav wav)
                    wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                _windLoop = new AudioStreamPlayer3D
                {
                    Name = "WeatherPainWindLoop",
                    Stream = stream,
                    VolumeDb = -7f,
                    MaxDistance = 32f,
                    UnitSize = 8f,
                    Autoplay = true,
                };
                AddChild(_windLoop);
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            if (!string.IsNullOrEmpty(ShatterStatusBuffId))
                ShatterStatusPotion();
            else
                QueueFree();
            return;
        }
        if (NetworkVisualOnly)
        {
            if (_age >= GravityDelaySeconds && GravityScale > 0f)
                Velocity += Vector3.Down * (9.8f * GravityScale * dt);
            GlobalPosition += Velocity * dt;
            return;
        }

        if (_age >= GravityDelaySeconds)
        {
            if (GravityScale > 0f)
                Velocity += Vector3.Down * (9.8f * GravityScale * dt);
            if (AirDragPerTick < 1f)
            {
                float drag = Mathf.Pow(Mathf.Max(0f, AirDragPerTick), dt * 60f);
                Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
            }
        }
        if (MaxFallSpeed > 0f && Velocity.Y < -MaxFallSpeed)
            Velocity = new Vector3(Velocity.X, -MaxFallSpeed, Velocity.Z);

        if (TrailColor.A > 0f && TrailIntervalSeconds > 0f)
        {
            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = TrailIntervalSeconds;
                if (GetTree()?.CurrentScene is Main trailMain && trailMain.Network?.IsClient != true)
                {
                    entities.bosses.DeerclopsDustBurst.Spawn(trailMain, GlobalPosition, 1,
                        TrailColor, 1.0f, 0.24f, 0.28f, 0.052f, "magic_projectile_trail");
                    TrailDustParticlesSpawned++;
                }
            }
        }

        if (GuidedByOwner && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            if (GuidedSpeed <= 0f)
                GuidedSpeed = Mathf.Max(1f, Velocity.Length());
            Vector3 aim = OwnerPlayer.AimDirection;
            if (aim.LengthSquared() > 0.0001f)
            {
                aim = aim.Normalized();
                Vector3 desired = aim * GuidedSpeed;
                float alpha = 1f - Mathf.Pow(1f - Mathf.Clamp(GuidedTurnRate, 0f, 1f), dt * 60f);
                Velocity = Velocity.Lerp(desired, Mathf.Clamp(alpha, 0f, 1f));
                GuidedSteeringTicks++;
            }
        }
        if (HomingRange > 0f && !GuidedByOwner)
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

        Vector3 moveDelta = Velocity * dt;
        if (BounceOnTerrain && moveDelta.LengthSquared() > 0.000001f &&
            GetTree()?.CurrentScene is Main bounceMain && bounceMain.Terrain != null)
        {
            using var tool = bounceMain.Terrain.GetVoxelTool();
            float moveDist = moveDelta.Length();
            Vector3 rayDir = moveDelta / moveDist;
            if (tool != null && moveDist > 0.0001f)
            {
                // VoxelToolTerrain.Raycast takes world-space origin/direction/distance and
                // returns a world-space normal plus terrain-local hit voxel coordinates.
                var hit = tool.Raycast(GlobalPosition, rayDir, moveDist + 0.05f);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized()
                        : -Velocity.Normalized();
                    Vector3 bounced = Velocity;
                    const float minPxTick = 1f * 0.03125f * 60f;
                    if (Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) && Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z))
                    {
                        bounced.X = Mathf.Abs(Velocity.X) > minPxTick ? -Velocity.X * 0.75f : 0f;
                    }
                    else if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
                    {
                        bounced.Y = Mathf.Abs(Velocity.Y) > minPxTick ? -Velocity.Y * 0.75f : 0f;
                    }
                    else
                    {
                        bounced.Z = Mathf.Abs(Velocity.Z) > minPxTick ? -Velocity.Z * 0.75f : 0f;
                    }
                    TerrainBounceCount++;
                    LastTerrainBounceNormal = normal;
                    Velocity = bounced;
                    float advance = Mathf.Max(0f, hit.Distance - 0.04f);
                    Vector3 hitWorld = GlobalPosition + rayDir * hit.Distance;
                    GlobalPosition += rayDir * advance;
                    entities.bosses.DeerclopsDustBurst.Spawn(bounceMain, hitWorld, 5,
                        new Color(0.86f, 0.92f, 1f), 1.4f, 0.45f, 0.32f, 0.075f);
                    return;
                }
            }
        }
        if (ShatterOnTerrain && !string.IsNullOrEmpty(ShatterStatusBuffId) &&
            moveDelta.LengthSquared() > 0.000001f &&
            GetTree()?.CurrentScene is Main shatterMain && shatterMain.Terrain != null)
        {
            using var tool = shatterMain.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float moveDist = moveDelta.Length();
                Vector3 rayDir = moveDelta / moveDist;
                var hit = tool.Raycast(GlobalPosition, rayDir, moveDist + 0.05f);
                if (hit != null)
                {
                    GlobalPosition += rayDir * Mathf.Max(0f, hit.Distance - 0.04f);
                    ShatterStatusPotion();
                    return;
                }
            }
        }
        Vector3 nextPos = GlobalPosition + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _sphereShape.Radius = CollisionRadius;
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, nextPos);
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (collider is entities.npcs.Npc)
                {
                    if (!string.IsNullOrEmpty(ShatterStatusBuffId))
                    {
                        GlobalPosition = nextPos;
                        ShatterStatusPotion();
                        return;
                    }
                    continue;
                }
                if (collider is entities.bosses.Boss reflectingBoss &&
                    reflectingBoss.TryReflectPlayerProjectile(this, nextPos))
                    return;
                ulong id = collider.GetInstanceId();
                bool localImmunity = UsesLocalNPCImmunity || RepeatHitCooldownSeconds > 0f;
                bool repeatHit = false;
                if (UsesStaticNPCImmunity)
                {
                    string staticKey = !string.IsNullOrEmpty(ImmunityKey)
                        ? ImmunityKey
                        : !string.IsNullOrEmpty(SourceItemId) ? SourceItemId
                        : !string.IsNullOrEmpty(SpriteName) ? SpriteName : Name;
                    if (!WeaponHitImmunity.AllowStatic(id, staticKey, StaticHitCooldownSeconds))
                        continue;
                    StaticImmunityHits++;
                }
                else if (localImmunity)
                {
                    float cooldown = UsesLocalNPCImmunity
                        ? Mathf.Max(0f, LocalHitCooldownSeconds)
                        : RepeatHitCooldownSeconds;
                    if (!WeaponHitImmunity.AllowLocal(id, GetInstanceId(), cooldown))
                        continue;
                    LocalImmunityHits++;
                    if (!_hitIds.Add(id)) repeatHit = true;
                }
                else
                {
                    if (!_hitIds.Add(id))
                        continue;
                }
                if (repeatHit) RepeatHits++;
                bool bypassGlobalIFrame = UsesLocalNPCImmunity || UsesStaticNPCImmunity || RepeatHitCooldownSeconds > 0f;
                LastHitBypassedGlobalIFrame = bypassGlobalIFrame;

                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int appliedDamage = Damage;
                if (appliedDamage > 0 && ArmorPenetration > 0 && collider is Entity hitEntity &&
                    hitEntity.Health != null && hitEntity.Health.Defense > 0)
                {
                    int ignored = System.Math.Min(ArmorPenetration, hitEntity.Health.Defense);
                    appliedDamage += (int)System.Math.Ceiling(ignored * 0.5f);
                }
                if (appliedDamage > 0 && AirborneDamageMultiplier > 1f &&
                    collider is Node3D airborneBody && IsAirborneEnemyForAerialBane(airborneBody))
                {
                    appliedDamage = (int)System.Math.Round(appliedDamage * AirborneDamageMultiplier);
                    AirborneBonusHits++;
                }
                LastAppliedDamage = appliedDamage;
                if (appliedDamage > 0)
                {
                    // Unowned darts fired by mechanisms do not establish player participation.
                    if (target is Entity victim)
                    {
                        if (OwnerPlayer == null)
                            victim.ReceiveDamage(appliedDamage, kb, 4.5f, Kind, playerAttack: false,
                                respectInvincibility: !bypassGlobalIFrame);
                        else
                            victim.ReceiveDamage(appliedDamage, kb, 4.5f, Kind, playerAttack: true,
                                respectInvincibility: !bypassGlobalIFrame);
                    }
                    else
                    {
                        target.TakeDamage(appliedDamage, kb, 4.5f, Kind);
                    }
                }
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
                if (ImpactDustCount > 0 && GetTree()?.CurrentScene is Main impactMain)
                {
                    Vector3 impactPos = collider is Node3D hitNode
                        ? hitNode.GlobalPosition + Vector3.Up * 0.8f
                        : nextPos;
                    entities.bosses.DeerclopsDustBurst.Spawn(impactMain, impactPos, ImpactDustCount,
                        ImpactDustColor, 2.2f, 0.55f, 0.35f, 0.09f, DustGroupName);
                    if (!string.IsNullOrEmpty(ImpactSoundName))
                    {
                        SoundManager.Play(ImpactSoundName, -5f, 0.08f);
                        ImpactSoundCount++;
                    }
                }
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    if (!string.IsNullOrEmpty(ShatterStatusBuffId))
                    {
                        GlobalPosition = nextPos;
                        ShatterStatusPotion();
                    }
                    else
                        QueueFree();
                    return;
                }
            }
        }

        GlobalPosition = nextPos;
    }

    /// <summary>Burst a thrown Love/Stink potion (vanilla Projectile 370/371 Kill): 1800-tick status to the owner and entities within 80px.</summary>
    public void ShatterStatusPotion()
    {
        if (_statusPotionShattered) return;
        _statusPotionShattered = true;
        string buffId = ShatterStatusBuffId;
        if (string.IsNullOrEmpty(buffId))
        {
            QueueFree();
            return;
        }
        bool love = buffId == "Lovestruck";
        Vector3 center = GlobalPosition;
        var main = GetTree()?.CurrentScene as Main;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            OwnerPlayer.GlobalPosition.DistanceTo(center) <= ShatterRadius)
            OwnerPlayer.ApplyBuff(buffId, ShatterDuration);
        if (main != null)
        {
            var affected = new HashSet<ulong>();
            foreach (string group in new[] { "enemy", "npc", "boss" })
            {
                foreach (Node node in main.GetTree().GetNodesInGroup(group))
                {
                    if (node is not Entity entity || entity.IsDead) continue;
                    if (!affected.Add(entity.GetInstanceId())) continue;
                    if (entity.GlobalPosition.DistanceTo(center) > ShatterRadius) continue;
                    entity.ApplyEntityDebuff(buffId, ShatterDuration);
                }
            }
            entities.bosses.DeerclopsDustBurst.Spawn(main, center,
                love ? 16 : 14,
                love ? new Color(1f, 0.35f, 0.55f) : new Color(0.45f, 0.78f, 0.25f),
                love ? 2.2f : 1.8f, 0.75f, 0.55f, 0.07f,
                love ? "love_potion_burst" : "stink_potion_burst");
        }
        // Vanilla Projectile 370 uses SoundID.Item4 and 371 uses SoundID.Item16;
        // Item_4.wav is not shipped in the project sound pack, so both reuse the shipped Item_16 chime.
        SoundManager.Play("Item_16", -5f, 0.08f);
        StatusPotionBursts++;
        QueueFree();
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

    private bool IsAirborneEnemyForAerialBane(Node3D target)
    {
        // Vanilla Projectile 710: dmg *= 1.5 when there is no solid tile within 12 tiles
        // directly below the struck enemy. In 3D, raycast 6 world units (12 tiles) down
        // through the voxel terrain from the enemy center.
        if (GetTree()?.CurrentScene is Main main && main.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 probe = target.GlobalPosition + Vector3.Up * 0.45f;
                var hit = tool.Raycast(probe, Vector3.Down, 6.0f);
                if (hit == null)
                    return true;
                return false;
            }
        }
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            target.GlobalPosition.Y > OwnerPlayer.GlobalPosition.Y + 1.0f;
    }

    private void SpawnSplitShards(Vector3 origin, Vector3 forward)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        // Vanilla BetsySharpnel spawns 5 Projectile 710 arrows in a 90-degree downward fan
        // (Vector2(0,6).RotatedBy(pi/4 .. -pi/4)). In 3D, rotate Down around the travel
        // forward axis so the fan spreads left/right while all shards fall downward.
        Vector3 flatForward = new(forward.X, 0f, forward.Z);
        if (flatForward.LengthSquared() < 0.0001f) flatForward = Vector3.Forward;
        flatForward = flatForward.Normalized();
        int count = SplitOnHitCount;
        for (int i = 0; i < count; i++)
        {
            float t = count <= 1 ? 0f : i / (float)(count - 1) - 0.5f;
            float angle = t * SplitSpreadRadians;
            Vector3 dir = Vector3.Down.Rotated(flatForward, angle).Normalized();
            var shard = new MagicProjectile
            {
                Name = "AerialBaneShrapnel",
                Position = origin,
                Velocity = dir * SplitSpeed,
                Damage = SplitDamage,
                PierceRemaining = 1,
                GravityScale = SplitGravityScale,
                GravityDelaySeconds = 0.17f,
                BoltColor = BoltColor,
                Kind = Kind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = SplitSpriteName,
                SpriteFrames = SplitSpriteFrames,
                SpritePixelWorldSize = SplitPixelWorldSize,
                SpriteFps = SpriteFps,
                LifeSeconds = SplitLifeSeconds,
                CollisionRadius = 0.5f,
                TrailColor = new Color(1f, 0.68f, 0.32f, 0.85f),
                TrailIntervalSeconds = 0.14f,
                ImpactDustCount = 8,
                ImpactDustColor = new Color(1f, 0.62f, 0.28f),
                ImpactSoundName = "Item_14",
                IsAerialBaneShrapnel = true,
            };
            main.AddChild(shard);
            shard.GlobalPosition = origin;
            SplitShardsSpawned++;
        }
    }
}
