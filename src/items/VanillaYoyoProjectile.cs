using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 yoyo projectile (Projectile.cs aiStyle 99 / AI_099_2_Yoyos):
/// flies toward the aim point within YoyosMaximumRange, hovers while the use button is
/// held, follows the aim, spins on an authentic chain sprite, applies 10-tick local NPC
/// immunity and the per-yoyo special hit effects (buff applications, Cascade fireballs,
/// Chik shards/2x damage, Eye of Cthulhu shockwave/2x damage, HiveFive bees).
/// </summary>
public partial class VanillaYoyoProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public YoyoWeaponDefinition? Definition { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 4f;
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float RangeWorld { get; set; } = 6.25f;
    public float TopSpeedWorldPerSec { get; set; } = 18.75f;
    /// <summary>Vanilla yoyo lifetime in seconds; negative means infinite.</summary>
    public float LifetimeSeconds { get; set; } = -1f;
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = YoyoWeaponCatalog.WorldUnitsPerPixel;
    public Color Color { get; set; } = new(0.85f, 0.85f, 0.9f);
    public Color LightColor { get; set; } = new(0.85f, 0.85f, 0.9f);
    /// <summary>Deterministic test override forcing the 1/3 chance procs (Cascade/HiveFive/Amarok).</summary>
    public bool ForceSpecialProcForTest { get; set; }

    public bool IsHovering { get; private set; }
    public bool IsReturning { get; private set; }
    public bool Finished => _finished;
    public bool ChainVisible => _chainMesh != null && _chainMesh.Visible;
    public float AgeSeconds { get; private set; }
    public float RemainingLifetimeSeconds => LifetimeSeconds <= 0f ? -1f : Mathf.Max(0f, LifetimeSeconds - AgeSeconds);
    public int HoverTicks { get; private set; }
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public int SpecialProcCount { get; private set; }
    public string LastSpecialEffect { get; private set; } = "";
    public string LastAppliedBuffId { get; private set; } = "";
    public int CascadeFireballsSpawned { get; private set; }
    public int ChikShardsSpawned { get; private set; }
    public int EyeShockwavesSpawned { get; private set; }
    public int HiveBeesSpawned { get; private set; }
    public Vector3 Velocity { get; private set; }

    private bool _finished;
    private int _hitCounter;
    private Hd2dSprite? _sprite;
    private MeshInstance3D? _chainMesh;
    private ImmediateMesh? _chainGeometry;
    private StandardMaterial3D? _chainMaterial;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();

    private const float InitialShootSpeedPxPerTick = 16f;

    public override void _Ready()
    {
        AddToGroup("yoyo_projectile");
        AddToGroup("vanilla_yoyo_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();

        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
            float frameHeight = frames.Length > 0 ? frames[0].Height : 16f;
            _sprite = new Hd2dSprite
            {
                Name = "YoyoSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = SpritePixelWorldSize,
                BottomOffsetY = -frameHeight * SpritePixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        AddChild(new OmniLight3D
        {
            Name = "YoyoLight",
            LightColor = LightColor,
            LightEnergy = 1.1f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
        _chainGeometry = new ImmediateMesh();
        _chainMesh = new MeshInstance3D
        {
            Name = "YoyoChain",
            Mesh = _chainGeometry,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_chainMesh);

        Vector3 ownerCenter = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f
            : Vector3.Zero;
        GlobalPosition = ownerCenter + InitialDirection * 0.9f;
        Velocity = InitialDirection * YoyoWeaponCatalog.PxPerTickToWorldPerSec(InitialShootSpeedPxPerTick);
        UpdateChain();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        UpdateChain();
        if (_sprite != null)
            _sprite.Position = new Vector3(0f, Mathf.Sin(AgeSeconds * 22f) * 0.055f, 0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead ||
            Definition == null)
        {
            Finish();
            return;
        }
        float dt = (float)delta;
        float dtTicks = dt * 60f;
        AgeSeconds += dt;

        bool selected = OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId;
        bool holding = OwnerPlayer.UseInputHeld && selected;
        if (LifetimeSeconds > 0f && AgeSeconds >= LifetimeSeconds && !IsReturning)
            IsReturning = true;
        if (!holding)
            IsReturning = true;

        Vector3 aimDir = OwnerPlayer.AimDirection;
        if (aimDir.LengthSquared() < 0.0001f) aimDir = InitialDirection;
        aimDir = aimDir.Normalized();
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f;

        if (!IsReturning)
        {
            float distToOwner = GlobalPosition.DistanceTo(ownerCenter);
            if (distToOwner > RangeWorld * YoyoWeaponCatalog.RangeLeashFactor)
            {
                IsReturning = true;
                IsHovering = false;
            }
            else
            {
                float topPx = YoyoWeaponCatalog.WorldPerSecToPxPerTick(TopSpeedWorldPerSec);
                float num8 = Mathf.Max(1f, 14f - topPx * 0.5f);
                if (Velocity.Length() > TopSpeedWorldPerSec)
                    Velocity *= Mathf.Pow(0.98f, dtTicks);

                if (distToOwner > RangeWorld)
                {
                    Vector3 outward = (GlobalPosition - ownerCenter).Normalized();
                    float outSpeed = Velocity.Dot(outward);
                    if (outSpeed > 0f)
                        Velocity -= outward * outSpeed * Mathf.Clamp(0.5f * dtTicks, 0f, 1f);
                }

                Vector3 target = ownerCenter + aimDir * RangeWorld;
                Vector3 toTarget = target - GlobalPosition;
                float deltaLen = toTarget.Length();
                float thresholdWorld = (5f + topPx * 0.5f) * YoyoWeaponCatalog.WorldUnitsPerPixel;
                if (deltaLen > thresholdWorld)
                {
                    float desiredSpeed = Mathf.Min(
                        deltaLen * YoyoWeaponCatalog.TicksPerSecond * 0.5f, TopSpeedWorldPerSec);
                    Vector3 desired = toTarget / deltaLen * desiredSpeed;
                    float blend = Mathf.Clamp(1f - Mathf.Pow(Mathf.Max(0f, 1f - 1f / num8), dtTicks), 0f, 1f);
                    Velocity = Velocity.Lerp(desired, blend);
                    IsHovering = false;
                }
                else
                {
                    Velocity *= Mathf.Pow(0.8f, dtTicks);
                    IsHovering = distToOwner >= RangeWorld * 0.78f;
                    if (IsHovering) HoverTicks++;
                }
                MoveWithTerrain(dt);
            }
        }

        if (IsReturning)
        {
            IsHovering = false;
            Vector3 toOwner = ownerCenter - GlobalPosition;
            float dist = toOwner.Length();
            if (dist <= YoyoWeaponCatalog.HoverReturnKillDistanceWorld || dist > 2000f * YoyoWeaponCatalog.WorldUnitsPerPixel)
            {
                Finish();
                return;
            }
            float topPx = YoyoWeaponCatalog.WorldPerSecToPxPerTick(TopSpeedWorldPerSec);
            float num8 = Mathf.Max(1f, (14f - topPx * 0.5f) * 0.8f);
            float returnSpeed = TopSpeedWorldPerSec * 1.5f;
            Vector3 desired = toOwner / dist * returnSpeed;
            float blend = Mathf.Clamp(1f - Mathf.Pow(Mathf.Max(0f, 1f - 1f / num8), dtTicks), 0f, 1f);
            Velocity = Velocity.Lerp(desired, Mathf.Max(0.12f, blend));
            GlobalPosition += Velocity * dt;
        }

        ApplyYoyoHits();
    }

    private void MoveWithTerrain(float dt)
    {
        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _excludeRids.Clear();
            _excludeRids.Add(OwnerPlayer!.GetRid());
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
            {
                Vector3 hitPos = ray["position"].AsVector3();
                Vector3 normal = ray["normal"].AsVector3();
                next = hitPos - (next - prev).Normalized() * 0.18f;
                if (normal.LengthSquared() < 0.01f) normal = (prev - hitPos).Normalized();
                Velocity = Velocity.Bounce(normal) * 0.35f;
            }
        }
        GlobalPosition = next;
    }

    private void ApplyYoyoHits()
    {
        if (OwnerPlayer == null || Definition == null) return;
        if (GetTree()?.CurrentScene is Main netMain && netMain.Network?.IsClient == true)
            return;
        YoyoWeaponDefinition def = Definition;
        float hitRange = 0.95f * def.ProjectileScale + 0.55f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > hitRange) continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowLocal(id, GetInstanceId(), YoyoWeaponCatalog.LocalHitCooldownSeconds))
                continue;

            int hitNumber = _hitCounter + 1;
            int damage = Damage;
            if (def.IsChik && hitNumber % YoyoWeaponCatalog.ChikHitInterval == 0)
                damage = YoyoWeaponCatalog.ChikDamage(Damage);
            if (def.IsEyeOfCthulhu && hitNumber % YoyoWeaponCatalog.EyeHitInterval == 0)
                damage = YoyoWeaponCatalog.EyeDamage(Damage);
            damage = OwnerPlayer.ApplyYoyoFlaskImbue(entity, damage);
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : aimOrForward();
            entity.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            int after = entity.Health?.CurrentHealth ?? 0;
            int dealt = Mathf.Max(0, before - after);
            if (dealt <= 0) continue;

            HitCount++;
            LastHitDamage = dealt;
            _hitCounter = hitNumber;

            ApplyOnHitStatuses(def, entity);
            if (def.IsCascade && hitNumber % YoyoWeaponCatalog.CascadeHitInterval == 0)
                SpawnCascadeFireball(entity);
            if (def.IsChik && hitNumber % YoyoWeaponCatalog.ChikHitInterval == 0)
                SpawnChikShards();
            if (def.IsEyeOfCthulhu && hitNumber % YoyoWeaponCatalog.EyeHitInterval == 0)
                SpawnEyeShockwave(entity);
            if (def.IsHiveFive && (ForceSpecialProcForTest || GD.Randf() < 1f / 3f))
                SpawnHiveBee(entity);

            // Vanilla AI_099_2 bounce: velocity *= -0.5 then pushed away by 16 px/tick.
            Vector3 away = GlobalPosition - center;
            if (away.LengthSquared() < 0.001f) away = InitialDirection;
            Velocity = -Velocity * 0.5f +
                away.Normalized() * YoyoWeaponCatalog.PxPerTickToWorldPerSec(16f);
            IsHovering = false;
        }
    }

    private Vector3 aimOrForward()
    {
        if (OwnerPlayer != null && OwnerPlayer.AimDirection.LengthSquared() > 0.001f)
            return OwnerPlayer.AimDirection;
        return InitialDirection;
    }

    private void ApplyOnHitStatuses(YoyoWeaponDefinition def, Entity target)
    {
        if (def.ApplyIchorOnHit)
        {
            target.ApplyEntityDebuff("Ichor", YoyoWeaponCatalog.YeletsIchorSeconds);
            LastAppliedBuffId = "Ichor";
        }
        if (def.ApplyOnFire3OnHit)
        {
            float seconds = (float)GD.RandRange(YoyoWeaponCatalog.HelFireMinSeconds,
                YoyoWeaponCatalog.HelFireMaxSeconds);
            target.ApplyEntityDebuff("OnFire3", seconds);
            LastAppliedBuffId = "OnFire3";
        }
        if (def.ApplyFrostburnOnHit && (ForceSpecialProcForTest || GD.Randf() < 2f / 3f))
        {
            // Vanilla buff 324 Frostburn2 is mapped to the shared Frostburn debuff in this project.
            float seconds = (float)GD.RandRange(YoyoWeaponCatalog.AmarokMinSeconds,
                YoyoWeaponCatalog.AmarokMaxSeconds);
            target.ApplyEntityDebuff("Frostburn", seconds);
            LastAppliedBuffId = "Frostburn";
        }
        if (def.ApplyOnFireOnHit && (ForceSpecialProcForTest || GD.Randf() < 1f / 3f))
        {
            float seconds = (float)GD.RandRange(YoyoWeaponCatalog.CascadeOnFireMinSeconds,
                YoyoWeaponCatalog.CascadeOnFireMaxSeconds);
            target.ApplyEntityDebuff("OnFire", seconds);
            LastAppliedBuffId = "OnFire";
        }
    }

    private MagicProjectile? SpawnMagicEffect(string name, string spriteName, int frames, float pixelSize,
        Vector3 velocity, int damage, float lifeSeconds, float collisionRadius)
    {
        if (GetTree()?.CurrentScene is not Main main) return null;
        Godot.Color effectColor = Color;
        var fx = new MagicProjectile
        {
            Name = name,
            OwnerPlayer = OwnerPlayer,
            Position = GlobalPosition,
            Velocity = velocity,
            Damage = damage,
            CritChance = OwnerPlayer != null ? OwnerPlayer.SelectedWeaponCritChance() : 0,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 1,
            Kind = DamageType.Melee,
            SpriteName = spriteName,
            SpriteFrames = frames,
            SpriteColumns = 1,
            SpriteRows = frames,
            SpritePixelWorldSize = pixelSize,
            SpriteFps = 14f,
            LifeSeconds = lifeSeconds,
            CollisionRadius = collisionRadius,
            BoltColor = effectColor,
            SourceItemId = SourceItemId,
        };
        main.AddChild(fx);
        fx.GlobalPosition = GlobalPosition;
        return fx;
    }

    private Entity? FindOtherNearestHostile(Entity? exclude, float maxDistance)
    {
        Entity? best = null;
        float bestDistance = maxDistance;
        foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (candidate == exclude || candidate.IsDead) continue;
            float d = candidate.GlobalPosition.DistanceTo(GlobalPosition);
            if (d < bestDistance && d > 0.05f)
            {
                bestDistance = d;
                best = candidate;
            }
        }
        return best;
    }

    private void SpawnCascadeFireball(Entity victim)
    {
        Vector3 direction;
        Entity? other = FindOtherNearestHostile(victim, 208f * YoyoWeaponCatalog.WorldUnitsPerPixel);
        if (other != null)
            direction = (other.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition).Normalized();
        else
            direction = aimOrForward();
        Vector3 velocity = direction * YoyoWeaponCatalog.PxPerTickToWorldPerSec(1.1f);
        var fx = SpawnMagicEffect("CascadeFireball", "Projectile_1125", 1, 0.015f, velocity,
            YoyoWeaponCatalog.CascadeDamage(Damage), YoyoWeaponCatalog.CascadeLifeSeconds, 0.9f);
        if (fx == null) return;
        fx.PierceRemaining = YoyoWeaponCatalog.CascadePierce;
        fx.UsesLocalNPCImmunity = true;
        fx.LocalHitCooldownSeconds = 1f;
        CascadeFireballsSpawned++;
        SpecialProcCount++;
        LastSpecialEffect = "CascadeFireball";
    }

    private void SpawnChikShards()
    {
        Vector3 baseDir = aimOrForward();
        Vector3 right = Mathf.Abs(baseDir.Dot(Vector3.Up)) > 0.95f
            ? Vector3.Right : baseDir.Cross(Vector3.Up).Normalized();
        Vector3 up = right.Cross(baseDir).Normalized();
        for (int i = 0; i < YoyoWeaponCatalog.ChikShardCount; i++)
        {
            float angle = Mathf.Tau * i / YoyoWeaponCatalog.ChikShardCount +
                (float)GD.RandRange(-0.25, 0.25);
            Vector3 dir = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).Normalized();
            Vector3 velocity = dir * (float)GD.RandRange(7.5, 12.0);
            var fx = SpawnMagicEffect($"ChikShard_{i}", "Projectile_1134", 1, 0.05f, velocity,
                Damage, YoyoWeaponCatalog.ChikShardLifeSeconds, 0.3f);
            if (fx == null) continue;
            fx.UsesLocalNPCImmunity = true;
            fx.LocalHitCooldownSeconds = 0f;
            ChikShardsSpawned++;
        }
        SpecialProcCount++;
        LastSpecialEffect = "ChikShards";
    }

    private void SpawnEyeShockwave(Entity victim)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 dir = FindOtherNearestHostile(victim, 400f * YoyoWeaponCatalog.WorldUnitsPerPixel) is { } other
            ? (other.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition).Normalized()
            : aimOrForward();
        var fx = new MagicProjectile
        {
            Name = "EyeOfCthulhuShockwave",
            OwnerPlayer = OwnerPlayer,
            Position = GlobalPosition,
            Velocity = dir * 14f,
            Damage = YoyoWeaponCatalog.EyeDamage(Damage),
            CritChance = OwnerPlayer != null ? OwnerPlayer.SelectedWeaponCritChance() : 0,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 9999,
            Kind = DamageType.Melee,
            SpriteName = "",
            LifeSeconds = YoyoWeaponCatalog.EyeShockwaveLifeSeconds,
            CollisionRadius = YoyoWeaponCatalog.EyeShockwaveRadius,
            BoltColor = new Color(1f, 0.86f, 0.42f),
            SourceItemId = SourceItemId,
            UsesLocalNPCImmunity = true,
            LocalHitCooldownSeconds = 0f,
        };
        main.AddChild(fx);
        fx.GlobalPosition = GlobalPosition;
        entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition, 10,
            new Color(1f, 0.85f, 0.4f, 0.8f), 2.2f, 0.7f, 0.35f, 0.08f, "yoyo_eye_shockwave");
        EyeShockwavesSpawned++;
        SpecialProcCount++;
        LastSpecialEffect = "EyeShockwave";
    }

    private void SpawnHiveBee(Entity victim)
    {
        Vector3 dir = GlobalPosition - (victim.GlobalPosition + Vector3.Up * 0.7f);
        if (dir.LengthSquared() < 0.001f) dir = InitialDirection;
        dir = dir.Normalized();
        if (GetTree()?.CurrentScene is not Main main) return;
        var bee = new MagicProjectile
        {
            Name = "HiveFiveBee",
            OwnerPlayer = OwnerPlayer,
            Position = GlobalPosition,
            Velocity = dir * 5f,
            Damage = YoyoWeaponCatalog.HiveBeeDamage(Damage),
            CritChance = OwnerPlayer != null ? OwnerPlayer.SelectedWeaponCritChance() : 0,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 4,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_566",
            SpriteFrames = 4,
            SpriteColumns = 1,
            SpriteRows = 4,
            SpritePixelWorldSize = 0.03f,
            SpriteFps = 10f,
            LifeSeconds = YoyoWeaponCatalog.HiveBeeLifeSeconds,
            CollisionRadius = 0.35f,
            BoltColor = new Color(1f, 0.82f, 0.3f),
            SourceItemId = SourceItemId,
            HomingRange = YoyoWeaponCatalog.HiveBeeHomingRange,
            HomingSpeed = YoyoWeaponCatalog.HiveBeeHomingSpeed,
            HomingTurn = 0.14f,
            UsesStaticNPCImmunity = true,
            StaticHitCooldownSeconds = YoyoWeaponCatalog.HiveBeeStaticImmunitySeconds,
            ImmunityKey = "yoyo_hive_bee_566",
        };
        main.AddChild(bee);
        bee.GlobalPosition = GlobalPosition;
        HiveBeesSpawned++;
        SpecialProcCount++;
        LastSpecialEffect = "HiveBee";
    }

    private void UpdateChain()
    {
        if (_chainGeometry == null || _chainMesh == null) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            _chainMesh.Visible = false;
            return;
        }
        _chainMesh.Visible = true;
        Vector3 from = OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f;
        Vector3 to = GlobalPosition;
        _chainMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = LightColor,
            EmissionEnabled = true,
            Emission = LightColor,
            EmissionEnergyMultiplier = 1.6f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _chainMaterial.AlbedoColor = LightColor;
        _chainMaterial.Emission = LightColor;

        const int segments = 8;
        var points = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector3 point = from.Lerp(to, t);
            point.Y -= Mathf.Sin(t * Mathf.Pi) * 0.1f;
            points[i] = point;
        }
        Camera3D? camera = GetViewport()?.GetCamera3D();
        _chainGeometry.ClearSurfaces();
        _chainGeometry.SurfaceBegin(Mesh.PrimitiveType.Triangles, _chainMaterial);
        const float halfWidth = 0.028f;
        for (int i = 0; i < segments; i++)
        {
            Vector3 p0 = points[i];
            Vector3 p1 = points[i + 1];
            Vector3 seg = p1 - p0;
            if (seg.LengthSquared() < 0.0001f) continue;
            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 toCam = camera != null ? camera.GlobalPosition - mid : Vector3.Back;
            Vector3 side = seg.Cross(toCam);
            if (side.LengthSquared() < 0.0001f) side = seg.Cross(Vector3.Up);
            side = side.LengthSquared() < 0.0001f ? Vector3.Right : side.Normalized() * halfWidth;
            Vector3 a = p0 - side - GlobalPosition;
            Vector3 b = p0 + side - GlobalPosition;
            Vector3 c = p1 - side - GlobalPosition;
            Vector3 d = p1 + side - GlobalPosition;
            _chainGeometry.SurfaceAddVertex(a);
            _chainGeometry.SurfaceAddVertex(c);
            _chainGeometry.SurfaceAddVertex(b);
            _chainGeometry.SurfaceAddVertex(b);
            _chainGeometry.SurfaceAddVertex(c);
            _chainGeometry.SurfaceAddVertex(d);
        }
        _chainGeometry.SurfaceEnd();
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
