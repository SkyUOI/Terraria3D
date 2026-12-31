using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 sword projectile: aiStyle 27/28 beams (Beam Sword 116,
/// Ice Blade 118, Frostbrand 119, Enchanted Sword 173), aiStyle 18 spinning sickles
/// (Ice Sickle 263, Death Sickle 274), aiStyle 14 Seedler pod (483 -> 4-7 seeds 484)
/// and Bladetongue ichor spit (524). Uses an oriented quad for sword sprites and
/// camera-plane spinning quads for sickle/orb sprites.
/// </summary>
public partial class VanillaSwordProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public SwordBeamWeaponDefinition? Definition { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; }
    public Vector3 Velocity { get; set; }
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = SwordBeamWeaponCatalog.WorldUnitsPerPixel;
    public Color Color { get; set; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; set; } = new(0.8f, 0.8f, 0.85f);
    public float LifeSeconds { get; set; } = 1.6f;
    public int PierceRemaining { get; set; } = 1;
    public float CollisionRadius { get; set; } = 0.5f;
    public float StaticImmunitySeconds { get; set; } = 10f / 60f;
    public string HitBuffId { get; set; } = "";
    public float HitBuffMinSeconds { get; set; }
    public float HitBuffMaxSeconds { get; set; }
    public float VelocityDampingPerTick { get; set; } = 1f;
    public float GravityWorldPerSec2 { get; set; }
    public float GravityDelayTicks { get; set; }
    public float HorizontalDragPerTick { get; set; } = 1f;
    public bool TileCollide { get; set; } = true;
    public bool OrientAlongVelocity { get; set; }
    public float SpinRadiansPerSecond { get; set; }
    public bool SpawnsSeedsOnDeath { get; set; }

    public float AgeSeconds { get; private set; }
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public int SeedsSpawned { get; private set; }
    public bool Finished => _finished;

    private bool _finished;
    private bool _seedsSpawned;
    private float _spinAngle;
    private MeshInstance3D? _quad;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("sword_projectile");
        AddToGroup("vanilla_sword_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        if (!string.IsNullOrEmpty(SpriteName) && SpriteName != "Projectile_524")
        {
            var texture = ResourceLoader.Load<Texture2D>($"res://resources/images/{SpriteName}.png");
            if (texture != null && texture.GetWidth() > 0 && texture.GetHeight() > 0)
            {
                _quad = new MeshInstance3D
                {
                    Name = "SwordProjectileQuad",
                    Mesh = new QuadMesh
                    {
                        Size = new Vector2(texture.GetWidth() * SpritePixelWorldSize,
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
        }
        if (_quad == null)
        {
            _quad = new MeshInstance3D
            {
                Name = "SwordProjectileFallback",
                Mesh = new SphereMesh { Radius = Mathf.Max(0.12f, CollisionRadius * 0.6f), Height = Mathf.Max(0.24f, CollisionRadius * 1.2f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Color,
                    EmissionEnabled = true,
                    Emission = Color,
                    EmissionEnergyMultiplier = 2.0f,
                    Roughness = 0.2f,
                },
            };
            AddChild(_quad);
        }
        _light = new OmniLight3D
        {
            Name = "SwordProjectileLight",
            LightColor = LightColor,
            LightEnergy = 1.0f,
            OmniRange = 3.8f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        float dt = (float)delta;
        if (SpinRadiansPerSecond != 0f)
            _spinAngle += SpinRadiansPerSecond * dt;
        UpdateVisual();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        AgeSeconds += dt;
        if (AgeSeconds >= LifeSeconds)
        {
            SpawnSeedsIfNeeded();
            Finish();
            return;
        }
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }

        float dtTicks = dt * 60f;
        if (!Mathf.IsEqualApprox(VelocityDampingPerTick, 1f))
            Velocity *= Mathf.Pow(VelocityDampingPerTick, dtTicks);
        if (GravityWorldPerSec2 != 0f && AgeSeconds * 60f >= GravityDelayTicks)
        {
            Velocity += Vector3.Down * GravityWorldPerSec2 * dt;
            if (!Mathf.IsEqualApprox(HorizontalDragPerTick, 1f))
            {
                float drag = Mathf.Pow(HorizontalDragPerTick, dtTicks);
                Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
            }
        }

        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * dt;
        float stepLen = step.Length();
        if (TileCollide && stepLen > 0.0001f &&
            TryTerrainRay(prev, step / stepLen, stepLen, out float hitDist, out _))
        {
            GlobalPosition = prev + step / stepLen * Mathf.Max(0f, hitDist - 0.12f);
            SpawnSeedsIfNeeded();
            Finish();
            return;
        }
        GlobalPosition = prev + step;

        if (GlobalPosition.DistanceTo(OwnerPlayer.GlobalPosition) > 80f)
        {
            Finish();
            return;
        }
        ApplyHits();
        if (_finished) return;
    }

    private void ApplyHits()
    {
        if (OwnerPlayer == null || _finished) return;
        if (GetTree()?.CurrentScene is Main netMain && netMain.Network?.IsClient == true)
            return;
        string immunityKey = $"sword_projectile_{OwnerPlayer.GetInstanceId()}";
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > CollisionRadius + 0.55f) continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowStatic(id, immunityKey, StaticImmunitySeconds))
                continue;
            Vector3 kb = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
            int damage = OwnerPlayer.ApplySwordFlaskImbue(entity, Damage);
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            int after = entity.Health?.CurrentHealth ?? 0;
            int dealt = Mathf.Max(0, before - after);
            if (dealt <= 0) continue;
            HitCount++;
            LastHitDamage = dealt;
            LastHitKnockback = Knockback;
            if (!string.IsNullOrEmpty(HitBuffId) && HitBuffMinSeconds > 0f)
            {
                float seconds = HitBuffMaxSeconds > HitBuffMinSeconds
                    ? (float)GD.RandRange(HitBuffMinSeconds, HitBuffMaxSeconds)
                    : HitBuffMinSeconds;
                entity.ApplyEntityDebuff(HitBuffId, seconds);
                LastAppliedBuffId = HitBuffId;
            }
            if (PierceRemaining > 0)
            {
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    SpawnSeedsIfNeeded();
                    Finish();
                    return;
                }
            }
        }
    }

    private void SpawnSeedsIfNeeded()
    {
        if (_seedsSpawned || !SpawnsSeedsOnDeath) return;
        _seedsSpawned = true;
        if (GetTree()?.CurrentScene is not Main main || OwnerPlayer == null) return;
        int count = GD.RandRange(SwordBeamWeaponCatalog.SeedMinCount,
            SwordBeamWeaponCatalog.SeedMaxCount);
        Vector3 baseDir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        for (int i = 0; i < count; i++)
        {
            Vector3 randVec = new(
                (float)GD.RandRange(-1.0, 1.0),
                (float)GD.RandRange(-0.6, 0.6),
                (float)GD.RandRange(-1.0, 1.0));
            Vector3 dir = baseDir * 0.35f + randVec;
            if (dir.LengthSquared() < 0.001f) dir = baseDir;
            dir = dir.Normalized();
            float speed = SwordBeamWeaponCatalog.PxPerTickToWorldPerSec(
                (float)GD.RandRange(SwordBeamWeaponCatalog.SeedMinSpeedPxPerTick,
                    SwordBeamWeaponCatalog.SeedMaxSpeedPxPerTick));
            var seed = new VanillaSwordProjectile
            {
                Name = "SeedlerSeed",
                OwnerPlayer = OwnerPlayer,
                SourceItemId = SourceItemId,
                ProjectileId = 484,
                Damage = Mathf.Max(1, (int)(Damage * SwordBeamWeaponCatalog.SeedDamageMultiplier)),
                CritChance = OwnerPlayer.SelectedWeaponCritChance(),
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                Knockback = Knockback * SwordBeamWeaponCatalog.SeedKnockbackMultiplier,
                Velocity = dir * speed,
                SpriteName = "Projectile_484",
                SpritePixelWorldSize = SwordBeamWeaponCatalog.SeedPixelWorldSize,
                Color = Color,
                LightColor = LightColor,
                LifeSeconds = SwordBeamWeaponCatalog.SeedLifeSeconds,
                PierceRemaining = 1,
                CollisionRadius = SwordBeamWeaponCatalog.SeedCollisionRadius,
                StaticImmunitySeconds = 10f / 60f,
                TileCollide = true,
                SpinRadiansPerSecond = 4f,
            };
            main.AddChild(seed);
            seed.GlobalPosition = GlobalPosition;
            SeedsSpawned++;
        }
    }

    private bool TryTerrainRay(Vector3 origin, Vector3 direction, float distance,
        out float hitDistance, out Vector3 normal)
    {
        hitDistance = distance;
        normal = -direction;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(origin, direction, distance + 0.04f);
        if (hit == null) return false;
        hitDistance = Mathf.Clamp(hit.Distance, 0f, distance);
        normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -direction;
        return true;
    }

    private void UpdateVisual()
    {
        if (_quad == null) return;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 camPos = cam != null ? cam.GlobalPosition : GlobalPosition + Vector3.Back;
        Vector3 zAxis = camPos - GlobalPosition;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Basis basis;
        if (OrientAlongVelocity)
        {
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
            basis = new Basis(xAxis, yAxis, zAxis);
        }
        else
        {
            Vector3 camBasisX = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
            Vector3 yAxis = zAxis.Cross(camBasisX).Normalized();
            Vector3 xAxis = camBasisX;
            if (SpinRadiansPerSecond != 0f)
            {
                xAxis = xAxis.Rotated(zAxis, _spinAngle);
                yAxis = yAxis.Rotated(zAxis, _spinAngle);
            }
            basis = new Basis(xAxis, yAxis, zAxis);
        }
        _quad.GlobalTransform = new Transform3D(basis, GlobalPosition);
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
