using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Child projectile spawned by a vanilla spear (Projectiles 131 Mushroom, 228 Chlorophyte
/// spore cloud, 732 Storm Spear bolt, 1107-1109 Obsidian Swordfish). Implements the
/// per-type kinematics (drag, gravity, terrain death/bounce), piercing, immunity rule
/// and on-hit debuff together with an authentic vanilla sprite billboard.
/// </summary>
public partial class SpearSecondaryProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int SourceProjectileId { get; set; }
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; }
    public DamageType Kind { get; set; } = DamageType.Melee;
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = SpearWeaponCatalog.WorldUnitsPerPixel;
    public float SpriteFps { get; set; } = 12f;
    public Color Color { get; set; } = new(0.8f, 0.8f, 0.85f);
    public float CollisionRadius { get; set; } = 0.35f;
    public float LifeSeconds { get; set; } = 3f;
    /// <summary>Remaining targets; negative means infinite piercing (Projectile 228).</summary>
    public int PierceRemaining { get; set; } = 1;
    public bool UsesStaticImmunity { get; set; }
    public float StaticImmunitySeconds { get; set; }
    public string ImmunityKey { get; set; } = "";
    public float DragPerTick { get; set; } = 1f;
    public float GravityPxPerTickSquared { get; set; }
    public float GravityDelaySeconds { get; set; }
    public bool TileCollide { get; set; }
    public int MaxTerrainBounces { get; set; }
    public float BounceDamping { get; set; } = 0.1f;
    public string HitBuffId { get; set; } = "";
    public float HitBuffMinSeconds { get; set; }
    public float HitBuffMaxSeconds { get; set; }

    public float AgeSeconds { get; private set; }
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - AgeSeconds);
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public int TerrainBounces { get; private set; }
    public bool Finished => _finished;

    private bool _finished;
    private float _trailTimer;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly HashSet<ulong> _frameHits = new();

    public override void _Ready()
    {
        AddToGroup("spear_secondary_projectile");
        bool builtSprite = false;
        if (!string.IsNullOrEmpty(SpriteName))
        {
            int frames = Mathf.Max(1, SpriteFrames);
            var sheet = Hd2dSprite.GetOrBuildSheet(SpriteName, frames, 1, frames);
            if (sheet.Length > 0)
            {
                float frameHeight = sheet[0].Height * SpritePixelWorldSize;
                AddChild(new Hd2dSprite
                {
                    Name = "SpearChildSprite",
                    SpriteName = SpriteName,
                    TotalFrames = Mathf.Min(sheet.Length, frames),
                    SheetColumns = 1,
                    SheetRows = frames,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = frames > 1 ? frames : 0,
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -frameHeight * 0.5f,
                    AlwaysAnimate = frames > 1,
                });
                builtSprite = true;
            }
        }
        if (!builtSprite)
        {
            AddChild(new MeshInstance3D
            {
                Name = "SpearChildMesh",
                Mesh = new SphereMesh { Radius = Mathf.Max(0.12f, CollisionRadius * 0.75f), Height = Mathf.Max(0.24f, CollisionRadius * 1.5f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Color,
                    EmissionEnabled = true,
                    Emission = Color,
                    EmissionEnergyMultiplier = 1.8f,
                    Roughness = 0.25f,
                },
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "SpearChildLight",
            LightColor = Color,
            LightEnergy = 0.9f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        AgeSeconds += dt;
        if (AgeSeconds >= LifeSeconds)
        {
            Finish();
            return;
        }
        if (GravityPxPerTickSquared != 0f && AgeSeconds >= GravityDelaySeconds)
        {
            float gravityWorld = GravityPxPerTickSquared * SpearWeaponCatalog.WorldUnitsPerPixel * 3600f;
            Velocity += Vector3.Down * gravityWorld * dt;
        }
        if (!Mathf.IsEqualApprox(DragPerTick, 1f))
            Velocity *= Mathf.Pow(Mathf.Max(0f, DragPerTick), dt * 60f);

        Vector3 move = Velocity * dt;
        float distance = move.Length();
        if (distance > 0.0001f)
        {
            Vector3 direction = move / distance;
            if (TileCollide &&
                TryTerrainRay(GlobalPosition, direction, distance, out float hitDistance, out Vector3 normal))
            {
                GlobalPosition += direction * Mathf.Max(0f, hitDistance - 0.03f);
                ProbeEnemies();
                if (_finished) return;
                if (TerrainBounces < MaxTerrainBounces)
                {
                    TerrainBounces++;
                    Velocity = ReflectAxis(Velocity, normal) * BounceDamping;
                    return;
                }
                Finish();
                return;
            }
            GlobalPosition += move;
        }

        ProbeEnemies();
        if (_finished) return;
        SpawnTrail(dt);
    }

    private void ProbeEnemies()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        _frameHits.Clear();
        _sphereShape.Radius = Mathf.Max(0.08f, CollisionRadius);
        _shapeQuery.Shape = _sphereShape;
        _shapeQuery.Transform = new Transform3D(Basis.Identity, GlobalPosition);
        foreach (var hit in space.IntersectShape(_shapeQuery))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not IDamageable target || target.IsDead)
                continue;
            ulong id = collider.GetInstanceId();
            if (!_frameHits.Add(id)) continue;
            if (UsesStaticImmunity &&
                !WeaponHitImmunity.AllowStatic(id, ImmunityKey, StaticImmunitySeconds))
                continue;

            Vector3 knockback = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
            bool damaged = false;
            int before = 0;
            if (target is Entity victim)
            {
                before = victim.Health?.CurrentHealth ?? 0;
                victim.ReceiveDamage(Damage, knockback, Knockback, Kind, playerAttack: true,
                    respectInvincibility: !UsesStaticImmunity, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                    rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                damaged = (victim.Health?.CurrentHealth ?? 0) != before;
            }
            else
            {
                target.TakeDamage(Damage, knockback, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                damaged = true;
            }
            if (!damaged) continue;

            HitCount++;
            int after = target is Entity damagedEntity ? damagedEntity.Health?.CurrentHealth ?? 0 : before;
            LastHitDamage = target is Entity ? Mathf.Max(0, before - after) : Damage;
            if (!string.IsNullOrEmpty(HitBuffId) && target is Entity buffVictim)
            {
                float seconds = HitBuffMaxSeconds > HitBuffMinSeconds
                    ? (float)GD.RandRange(HitBuffMinSeconds, HitBuffMaxSeconds)
                    : HitBuffMinSeconds;
                if (seconds > 0f)
                {
                    buffVictim.ApplyEntityDebuff(HitBuffId, seconds);
                    LastAppliedBuffId = HitBuffId;
                }
            }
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

    private static Vector3 ReflectAxis(Vector3 velocity, Vector3 normal) =>
        new(
            Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) && Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z) ? -velocity.X : velocity.X,
            Mathf.Abs(normal.Y) > Mathf.Abs(normal.X) && Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z) ? -velocity.Y : velocity.Y,
            Mathf.Abs(normal.Z) > Mathf.Abs(normal.X) && Mathf.Abs(normal.Z) > Mathf.Abs(normal.Y) ? -velocity.Z : velocity.Z);

    private void SpawnTrail(float dt)
    {
        _trailTimer -= dt;
        if (_trailTimer > 0f) return;
        _trailTimer = 0.08f;
        if (GetTree()?.CurrentScene is not Main main) return;
        entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition, 1,
            new Color(Color.R, Color.G, Color.B, 0.5f), 0.8f, 0.2f, 0.22f, 0.05f,
            "spear_secondary_trail");
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
