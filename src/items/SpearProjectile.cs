using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 spear / jousting-lance melee projectile (Projectile.cs
/// aiStyle 19 / AI_019_Spears). Replicates the thrust offset curve, extension hitbox,
/// jousting-lance channeled line hitbox + velocity-scaled damage/knockback, 10-tick
/// vanilla melee immunity, and special child projectiles from Item.cs / Projectile.cs.
/// </summary>
public partial class SpearProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public SpearWeaponDefinition? Definition { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; }
    public Vector3 Forward { get; set; } = Vector3.Forward;
    /// <summary>Effective thrust animation length in 60 Hz ticks (useTime scaled by melee/prefix speed).</summary>
    public float AnimationMax { get; set; } = 31f;
    public float AnimationTicks { get; private set; } = 31f;
    public float AnimationElapsedTicks { get; private set; }
    public float ShootSpeedPxPerTick { get; set; } = 4f;
    public float HitboxMeleeSpeed { get; set; } = 1f;
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = SpearWeaponCatalog.WorldUnitsPerPixel;
    public Color Color { get; set; } = new(0.85f, 0.85f, 0.9f);
    public Color DustColor { get; set; } = new(0.85f, 0.85f, 0.9f);
    /// <summary>Showcase-only frozen sprite display (no owner or physics simulation).</summary>
    public bool StaticDisplay { get; set; }

    public bool IsLance { get; set; }
    public bool IsHoldingExtended { get; private set; }
    public bool HitboxActive { get; private set; }
    public bool Finished => _finished;
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }
    public int MushroomsSpawned { get; private set; }
    public int SporeCloudsSpawned { get; private set; }
    public int FishSpawned { get; private set; }
    public int LightningSpearsSpawned { get; private set; }
    public Vector3 SpriteCenterWorld { get; private set; }
    public Vector3 TipCenterWorld { get; private set; }
    public float TipRadiusWorld { get; private set; }
    public float ThrustTick => _thrustTick;

    private bool _finished;
    private bool _sporeCloudSpawned;
    private bool _lanceReleased;
    private float _lanceReleaseElapsed;
    private int _thrustTick;
    private float _trailTimer;
    private MeshInstance3D? _quad;
    private OmniLight3D? _light;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly HashSet<ulong> _frameHits = new();
    private readonly HashSet<ulong> _lineHits = new();

    public override void _Ready()
    {
        AddToGroup(StaticDisplay ? "spear_display" : "spear_projectile");
        // Field copies remain authoritative for tests/showcase; Definition is only used for
        // the vanilla curves when present.
        if (Definition != null)
        {
            IsLance = Definition.IsLance;
            if (SpritePixelWorldSize <= 0f) SpritePixelWorldSize = Definition.SpritePixelWorldSize;
            if (ShootSpeedPxPerTick <= 0f) ShootSpeedPxPerTick = Definition.ShootSpeedPxPerTick;
        }
        AnimationTicks = AnimationMax;
        Forward = Forward.LengthSquared() > 0.001f ? Forward.Normalized() : Vector3.Forward;
        BuildVisual();
        if (!StaticDisplay && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            SpriteCenterWorld = OwnerPlayer.SpearAimOrigin + Forward *
                SpearWeaponCatalog.ComputeSpriteCenterDistanceWorld(EffectiveDefinition(), AnimationTicks, AnimationMax);
            GlobalPosition = SpriteCenterWorld;
        }
    }

    private void BuildVisual()
    {
        if (!string.IsNullOrEmpty(SpriteName))
        {
            var texture = ResourceLoader.Load<Texture2D>($"res://resources/images/{SpriteName}.png");
            if (texture != null && texture.GetWidth() > 0 && texture.GetHeight() > 0)
            {
                float pixelSize = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : SpearWeaponCatalog.WorldUnitsPerPixel;
                _quad = new MeshInstance3D
                {
                    Name = "SpearQuad",
                    Mesh = new QuadMesh
                    {
                        Size = new Vector2(texture.GetWidth() * pixelSize, texture.GetHeight() * pixelSize),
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
        }
        if (_quad == null)
        {
            _quad = new MeshInstance3D
            {
                Name = "SpearFallback",
                Mesh = new CapsuleMesh { Radius = 0.1f, Height = 1.8f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Color,
                    EmissionEnabled = true,
                    Emission = Color,
                    EmissionEnergyMultiplier = 1.6f,
                    Roughness = 0.25f,
                },
            };
            AddChild(_quad);
        }
        _light = new OmniLight3D
        {
            Name = "SpearLight",
            LightColor = Color,
            LightEnergy = 0.55f,
            OmniRange = 3.4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private SpearWeaponDefinition EffectiveDefinition()
    {
        if (Definition != null) return Definition;
        if (SpearWeaponCatalog.TryGet(SourceItemId, out var def)) return def;
        return new SpearWeaponDefinition
        {
            ItemId = SourceItemId,
            ProjectileId = ProjectileId,
            SpriteName = SpriteName,
            ShootSpeedPxPerTick = ShootSpeedPxPerTick > 0f ? ShootSpeedPxPerTick : 4f,
        };
    }

    public override void _Process(double delta)
    {
        if (_quad != null && (StaticDisplay || _finished))
            UpdateSpriteBasis();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished || StaticDisplay) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            Finish();
            return;
        }
        float dt = (float)delta;
        float dtTicks = dt * 60f;
        SpearWeaponDefinition def = EffectiveDefinition();
        IsLance = def.IsLance;

        float animation;
        if (IsLance)
        {
            float holdTicks = AnimationMax / 3f;
            bool holding = OwnerPlayer.UseInputHeld &&
                OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId;
            if (_lanceReleased)
            {
                _lanceReleaseElapsed += dtTicks;
                animation = holdTicks - _lanceReleaseElapsed;
                IsHoldingExtended = false;
            }
            else if (AnimationElapsedTicks >= holdTicks)
            {
                if (holding)
                {
                    AnimationElapsedTicks = Mathf.Max(AnimationElapsedTicks, holdTicks);
                    animation = holdTicks;
                    IsHoldingExtended = true;
                }
                else
                {
                    _lanceReleased = true;
                    _lanceReleaseElapsed = Mathf.Max(0f, AnimationElapsedTicks - holdTicks);
                    animation = holdTicks - _lanceReleaseElapsed;
                    IsHoldingExtended = false;
                }
            }
            else
            {
                animation = AnimationMax - AnimationElapsedTicks;
                IsHoldingExtended = false;
            }
        }
        else
        {
            animation = AnimationMax - AnimationElapsedTicks;
        }

        if (animation <= 0f)
        {
            AnimationTicks = 0f;
            UpdateThrustPose(def, 0f, applyHit: false);
            Finish();
            return;
        }

        AnimationTicks = animation;
        UpdateThrustPose(def, animation, applyHit: true);
        if (_finished) return;

        SpawnSpecialChildren(def);
        SpawnTrail(dt);

        if (!IsLance)
        {
            AnimationElapsedTicks += dtTicks;
            if (AnimationElapsedTicks >= AnimationMax)
            {
                Finish();
                return;
            }
        }
        else
        {
            AnimationElapsedTicks += dtTicks;
        }
        _thrustTick++;
    }

    private void UpdateThrustPose(SpearWeaponDefinition def, float animation, bool applyHit)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 origin = OwnerPlayer.SpearAimOrigin;
        float spriteDistance = SpearWeaponCatalog.ComputeSpriteCenterDistanceWorld(def, animation, AnimationMax);
        SpriteCenterWorld = origin + Forward * spriteDistance;
        GlobalPosition = SpriteCenterWorld;
        UpdateSpriteBasis();

        if (IsLance)
        {
            HitboxActive = true;
            TipRadiusWorld = SpearWeaponCatalog.LanceLineWidthPx * 0.5f * SpearWeaponCatalog.WorldUnitsPerPixel;
            TipCenterWorld = SpriteCenterWorld + Forward *
                (SpearWeaponCatalog.LanceLineLengthPx * SpearWeaponCatalog.WorldUnitsPerPixel);
            if (applyHit) ProbeLanceLine();
            return;
        }

        HitboxActive = SpearWeaponCatalog.IsHitboxActive(def, animation, AnimationMax);
        float centerDistance = SpearWeaponCatalog.ComputeHitboxCenterDistanceWorld(
            def, animation, AnimationMax, HitboxMeleeSpeed);
        TipCenterWorld = origin + Forward * centerDistance;
        TipRadiusWorld = SpearWeaponCatalog.ComputeHitboxSizeWorld(def, animation, AnimationMax) * 0.5f;
        if (applyHit && HitboxActive)
            ProbeTipSphere();
    }

    private void ProbeTipSphere()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        float queryRadius = Mathf.Max(0.22f, TipRadiusWorld * 1.25f);
        _sphereShape.Radius = queryRadius;
        _shapeQuery.Shape = _sphereShape;
        _shapeQuery.Transform = new Transform3D(Basis.Identity, TipCenterWorld);
        _frameHits.Clear();
        foreach (var hit in space.IntersectShape(_shapeQuery))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not IDamageable target || target.IsDead)
                continue;
            ulong id = collider.GetInstanceId();
            if (!_frameHits.Add(id)) continue;
            TryHitTarget(collider, target, Damage, Knockback, Forward);
        }
    }

    private void ProbeLanceLine()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        float lengthWorld = SpearWeaponCatalog.LanceLineLengthPx * SpearWeaponCatalog.WorldUnitsPerPixel;
        float queryRadius = Mathf.Max(0.28f, TipRadiusWorld * 1.18f);
        _sphereShape.Radius = queryRadius;
        _shapeQuery.Shape = _sphereShape;
        _lineHits.Clear();
        float speedPx = SpearWeaponCatalog.WorldPerSecToPxPerTick(OwnerPlayer?.Velocity.Length() ?? 0f);
        float lanceDamageMultiplier = SpearWeaponCatalog.LanceDamageMultiplier(speedPx);
        float lanceKnockback = Knockback * SpearWeaponCatalog.LanceKnockbackMultiplier(speedPx);
        int lanceDamage = Mathf.Max(1, (int)(Damage * lanceDamageMultiplier));

        const int samples = 5;
        for (int i = 0; i < samples && !_finished; i++)
        {
            Vector3 point = SpriteCenterWorld + Forward * (lengthWorld * i / (samples - 1));
            _shapeQuery.Transform = new Transform3D(Basis.Identity, point);
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                    collider is not IDamageable target || target.IsDead)
                    continue;
                ulong id = collider.GetInstanceId();
                if (!_lineHits.Add(id)) continue;
                TryHitTarget(collider, target, lanceDamage, lanceKnockback, Forward);
            }
        }
    }

    private void TryHitTarget(Node collider, IDamageable target, int amount, float knockback, Vector3 direction)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        ulong id = collider.GetInstanceId();
        string immunityKey = $"spear_melee_{OwnerPlayer.GetInstanceId()}";
        if (!WeaponHitImmunity.AllowStatic(id, immunityKey, 10f / 60f)) return;

        int damage = amount;
        if (target is Entity victim)
        {
            damage = OwnerPlayer.ApplySpearFlaskImbue(victim, damage);
            int before = victim.Health?.CurrentHealth ?? 0;
            victim.ReceiveDamage(damage, direction, knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            int after = victim.Health?.CurrentHealth ?? 0;
            int dealt = Mathf.Max(0, before - after);
            if (dealt <= 0) return;
            LastHitDamage = dealt;
            LastHitKnockback = knockback;
        }
        else
        {
            target.TakeDamage(damage, direction, knockback, DamageType.Melee, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            LastHitDamage = damage;
            LastHitKnockback = knockback;
        }
        HitCount++;
    }

    private void SpawnSpecialChildren(SpearWeaponDefinition def)
    {
        if (OwnerPlayer == null || _mainScene() is not Main main) return;
        if (def.SpawnsStormBolt && LightningSpearsSpawned == 0)
        {
            LightningSpearsSpawned++;
            float speed = SpearWeaponCatalog.PxPerTickToWorldPerSec(
                ShootSpeedPxPerTick * SpearWeaponCatalog.StormBoltSpeedMultiplier);
            var bolt = new SpearSecondaryProjectile
            {
                Name = "StormSpearBolt",
                OwnerPlayer = OwnerPlayer,
                SourceItemId = SourceItemId,
                SourceProjectileId = 732,
                SpriteName = "Projectile_732",
                SpriteFrames = 4,
                SpritePixelWorldSize = SpearWeaponCatalog.WorldUnitsPerPixel,
                SpriteFps = 16f,
                Color = def.Color,
                Velocity = Forward * speed,
                Damage = SpearWeaponCatalog.StormBoltDamage(Damage),
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                Knockback = Knockback * SpearWeaponCatalog.StormBoltKnockbackMultiplier,
                Kind = DamageType.Melee,
                CollisionRadius = 0.3f,
                LifeSeconds = SpearWeaponCatalog.StormBoltLifeSeconds,
                PierceRemaining = 1,
                TileCollide = true,
                MaxTerrainBounces = 0,
            };
            main.AddChild(bolt);
            bolt.GlobalPosition = SpriteCenterWorld;
        }
        if (def.SpawnsFish && FishSpawned == 0)
        {
            int count = GD.RandRange(SpearWeaponCatalog.FishMinCount, SpearWeaponCatalog.FishMaxCount);
            for (int i = 0; i < count; i++)
            {
                int projectileId = GD.RandRange(1107, 1109);
                float forwardScale = (float)GD.RandRange(0.7, 1.3) * (float)GD.RandRange(0.8, 1.2);
                float lateralX = (float)GD.RandRange(-0.35, 0.35);
                float lateralY = (float)GD.RandRange(-0.25, 0.35);
                Vector3 flatForward = Forward;
                Vector3 right = Mathf.Abs(flatForward.Dot(Vector3.Up)) > 0.95f
                    ? Vector3.Right : flatForward.Cross(Vector3.Up).Normalized();
                Vector3 up = right.Cross(flatForward).Normalized();
                Vector3 fishDir = (flatForward * Mathf.Max(0.3f, forwardScale) + right * lateralX + up * lateralY).Normalized();
                float baseSpeed = SpearWeaponCatalog.PxPerTickToWorldPerSec(ShootSpeedPxPerTick);
                // Vanilla fish spawn velocity is spear velocity rand(0.7..1.3)*rand(0.8..1.2)*2.
                float speed = baseSpeed * forwardScale * 2f;
                var fish = new SpearSecondaryProjectile
                {
                    Name = "ObsidianSwordfishFish",
                    OwnerPlayer = OwnerPlayer,
                    SourceItemId = SourceItemId,
                    SourceProjectileId = projectileId,
                    SpriteName = $"Projectile_{projectileId}",
                    SpriteFrames = 1,
                    SpritePixelWorldSize = SpearWeaponCatalog.WorldUnitsPerPixel,
                    Color = new Color(1f, 0.52f, 0.18f),
                    Velocity = fishDir * speed,
                    Damage = SpearWeaponCatalog.FishDamage(Damage),
                    Crit = Crit,
                    CritChance = CritChance,
                    ApplyDamageVariance = ApplyDamageVariance,
                    ArmorPenetration = ArmorPenetration,
                    Knockback = 0f,
                    Kind = DamageType.Melee,
                    CollisionRadius = projectileId == 1107 ? 0.32f : projectileId == 1108 ? 0.28f : 0.22f,
                    LifeSeconds = (float)GD.RandRange(SpearWeaponCatalog.FishMinLifeTicks,
                        SpearWeaponCatalog.FishMaxLifeTicks) / 60f,
                    PierceRemaining = SpearWeaponCatalog.FishPenetrate,
                    TileCollide = true,
                    MaxTerrainBounces = 2,
                    BounceDamping = 0.1f,
                    GravityPxPerTickSquared = SpearWeaponCatalog.FishGravityPxPerTickSquared,
                    GravityDelaySeconds = SpearWeaponCatalog.FishGravityDelaySeconds,
                    HitBuffId = "OnFire3",
                    HitBuffMinSeconds = SpearWeaponCatalog.FishOnFireMinSeconds,
                    HitBuffMaxSeconds = SpearWeaponCatalog.FishOnFireMaxSeconds,
                };
                main.AddChild(fish);
                fish.GlobalPosition = SpriteCenterWorld;
                FishSpawned++;
            }
        }
        if (def.SpawnsMushrooms && _thrustTick <= SpearWeaponCatalog.MushroomLastTick &&
            _thrustTick % (int)SpearWeaponCatalog.MushroomIntervalTicks == 0)
        {
            float speed = SpearWeaponCatalog.PxPerTickToWorldPerSec(ShootSpeedPxPerTick);
            var mushroom = new SpearSecondaryProjectile
            {
                Name = "MushroomSpearProjectile",
                OwnerPlayer = OwnerPlayer,
                SourceItemId = SourceItemId,
                SourceProjectileId = 131,
                SpriteName = "Projectile_131",
                SpriteFrames = 1,
                SpritePixelWorldSize = SpearWeaponCatalog.WorldUnitsPerPixel,
                Color = def.Color,
                Velocity = Forward * speed,
                Damage = SpearWeaponCatalog.MushroomDamage(Damage),
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                Knockback = 0f,
                Kind = DamageType.Melee,
                CollisionRadius = 0.34f,
                LifeSeconds = SpearWeaponCatalog.MushroomLifeSeconds,
                PierceRemaining = 1,
                TileCollide = false,
                MaxTerrainBounces = 0,
            };
            main.AddChild(mushroom);
            mushroom.GlobalPosition = SpriteCenterWorld;
            MushroomsSpawned++;
        }
        if (def.SpawnsSporeCloud && !_sporeCloudSpawned && AnimationTicks < AnimationMax / 3f)
        {
            _sporeCloudSpawned = true;
            SporeCloudsSpawned++;
            float speed = SpearWeaponCatalog.PxPerTickToWorldPerSec(ShootSpeedPxPerTick);
            var cloud = new SpearSecondaryProjectile
            {
                Name = "ChlorophytePartisanCloud",
                OwnerPlayer = OwnerPlayer,
                SourceItemId = SourceItemId,
                SourceProjectileId = 228,
                SpriteName = "Projectile_228",
                SpriteFrames = 5,
                SpritePixelWorldSize = SpearWeaponCatalog.WorldUnitsPerPixel * 1.1f,
                SpriteFps = 12f,
                Color = def.Color,
                Velocity = Forward * speed,
                Damage = Damage,
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                Knockback = Knockback,
                Kind = DamageType.Melee,
                CollisionRadius = def.ProjectileScale > 0f ? 0.52f : 0.45f,
                LifeSeconds = SpearWeaponCatalog.SporeCloudLifeSeconds,
                PierceRemaining = -1,
                UsesStaticImmunity = true,
                StaticImmunitySeconds = SpearWeaponCatalog.SporeCloudStaticImmunitySeconds,
                ImmunityKey = "chlorophyte_partisan_228",
                DragPerTick = SpearWeaponCatalog.SporeCloudDragPerTick,
                TileCollide = true,
                MaxTerrainBounces = 0,
            };
            main.AddChild(cloud);
            cloud.GlobalPosition = SpriteCenterWorld;
        }
    }

    private Main? _mainScene() => GetTree()?.CurrentScene as Main;

    private void SpawnTrail(float dt)
    {
        _trailTimer -= dt;
        if (_trailTimer > 0f) return;
        _trailTimer = 0.09f;
        if (_mainScene() is not Main main) return;
        Vector3 tip = IsLance && HitboxActive ? TipCenterWorld : SpriteCenterWorld;
        entities.bosses.DeerclopsDustBurst.Spawn(main, tip, 1,
            new Color(DustColor.R, DustColor.G, DustColor.B, 0.45f), 0.75f, 0.2f, 0.2f, 0.045f,
            "spear_trail");
        if (IsLance && OwnerPlayer != null)
        {
            float speedPx = SpearWeaponCatalog.WorldPerSecToPxPerTick(OwnerPlayer.Velocity.Length());
            if (speedPx > 6f && _thrustTick % 3 == 0)
            {
                entities.bosses.DeerclopsDustBurst.Spawn(main, SpriteCenterWorld, 2,
                    new Color(DustColor.R, DustColor.G, DustColor.B, 0.7f), 1.5f, 0.35f, 0.25f, 0.06f,
                    "lance_charge_trail");
            }
        }
    }

    private void UpdateSpriteBasis()
    {
        if (_quad == null) return;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 zAxis = cam != null ? cam.GlobalPosition - GlobalPosition : Vector3.Back;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 forward = Forward.LengthSquared() > 0.001f ? Forward.Normalized() : Vector3.Back;
        Vector3 tip = forward - zAxis * forward.Dot(zAxis);
        if (tip.LengthSquared() < 0.04f)
        {
            if (StaticDisplay)
            {
                // Present the showcase sprite in a readable diagonal when its aim is
                // aligned with the viewing axis.
                Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
                Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
                tip = (camRight * 0.85f + camUp * 0.52f).Normalized();
            }
            else
            {
                // First-person aim along the shaft: show the classic diagonal held-spear
                // silhouette in the camera plane while the hitbox still uses true 3D aim.
                Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
                Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
                tip = (camRight * 0.88f + camUp * 0.48f).Normalized();
            }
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
