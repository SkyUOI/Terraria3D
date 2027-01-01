using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 boomerang / chakram projectile (Projectile.cs aiStyle 3):
/// flies outward for OutboundTicks, optionally reflects off terrain (Thorn Chakram /
/// Light Disc) or reverses into the return phase, then steers back to the owner with
/// vanilla return speed/acceleration, damaging enemies with melee hits/debuffs.
/// </summary>
public partial class BoomerangProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Melee;
    public float Knockback { get; set; } = 5f;
    public Color Color { get; set; } = new(0.8f, 0.8f, 0.8f);
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public int SpriteColumns { get; set; } = 1;
    public int SpriteRows { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.04f;
    public float SpriteFps { get; set; } = 10f;

    public float CollisionRadius { get; set; } = 0.65f;
    public float OutboundTicks { get; set; } = 30f;
    public bool DoesOutboundHoming { get; set; }
    public float HomingRangeWorld { get; set; }
    public float HomingTargetSpeedWorld { get; set; }
    public float HomingAccelPerTick { get; set; }
    public float HomingStartTicks { get; set; } = 10f;
    public float HomingExpireTicks { get; set; } = 360f;
    public float ReturnSpeedWorld { get; set; } = 16.875f;
    public float ReturnAccelPerTick { get; set; } = 0.75f;
    public bool ZeroVelocityOnReturn { get; set; }
    public bool ReflectOutboundOnTerrain { get; set; }
    public bool UsesLocalImmunity { get; set; }
    public float LocalHitCooldownSeconds { get; set; }
    public float KillDistanceWorld { get; set; } = 93.75f;

    public string HitBuffId { get; set; } = "";
    public float HitBuffSeconds { get; set; }
    public float HitBuffChance { get; set; } = 1f;

    public Vector3 Velocity { get; set; }
    public bool IsReturning { get; private set; }
    public float OutboundTicksElapsed { get; private set; }
    public int Bounces { get; private set; }
    public int HitCount { get; private set; }
    public bool HasHomingTarget { get; private set; }
    public Vector3 HomingTargetPosition { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public float SpinRadians { get; private set; }
    public bool Finished => _finished;

    private bool _finished;
    private float _trailTimer;
    private Node3D? _pivot;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly HashSet<ulong> _frameHits = new();

    public override void _Ready()
    {
        AddToGroup("boomerang_projectile");
        _pivot = new Node3D { Name = "BoomerangPivot" };
        AddChild(_pivot);
        bool builtSprite = false;
        if (!string.IsNullOrEmpty(SpriteName))
        {
            int frames = Mathf.Max(1, SpriteFrames);
            int columns = Mathf.Max(1, SpriteColumns);
            int rows = SpriteRows > 0 ? SpriteRows : frames;
            if (columns == 1 && rows == 1 && frames > 1) rows = frames;
            var sheet = Hd2dSprite.GetOrBuildSheet(SpriteName, frames, columns, rows);
            if (sheet.Length > 0)
            {
                int count = Mathf.Min(sheet.Length, frames);
                _pivot.AddChild(new Hd2dSprite
                {
                    Name = "BoomerangSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    SheetColumns = columns,
                    SheetRows = rows,
                    WalkStartFrame = 0,
                    WalkFrameCount = count > 1 ? count : 0,
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -sheet[0].Height * SpritePixelWorldSize * 0.5f,
                    AlwaysAnimate = count > 1,
                });
                builtSprite = true;
            }
        }
        if (!builtSprite)
        {
            _pivot.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.28f, Height = 0.56f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Color,
                    EmissionEnabled = true,
                    Emission = Color,
                    EmissionEnergyMultiplier = 2.2f,
                    Roughness = 0.2f,
                },
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "BoomerangLight",
            LightColor = Color,
            LightEnergy = 1.5f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        if (!IsReturning)
        {
            TickOutbound(dt);
            return;
        }
        TickReturn(dt);
    }

    private void TickOutbound(float dt)
    {
        OutboundTicksElapsed += dt * 60f;
        SpinRadians += 0.4f * dt * 60f;
        if (_pivot != null) _pivot.RotateZ(0.4f * dt * 60f);
        if (DoesOutboundHoming)
        {
            if (UpdateHomingOutbound(dt))
            {
                BeginReturn();
                return;
            }
        }
        else if (OutboundTicksElapsed >= OutboundTicks)
        {
            BeginReturn();
            return;
        }

        Vector3 move = Velocity * dt;
        float moveDist = move.Length();
        if (moveDist > 0.0001f)
        {
            Vector3 dir = move / moveDist;
            if (TryTerrainRay(GlobalPosition, dir, moveDist, out float hitDist, out Vector3 normal))
            {
                GlobalPosition += dir * Mathf.Max(0f, hitDist - 0.04f);
                ProbeEnemies();
                Bounces++;
                SpawnImpactDust(GlobalPosition);
                if (ReflectOutboundOnTerrain)
                {
                    Velocity = ReflectVelocity(Velocity, normal);
                    GlobalPosition += normal * 0.06f;
                    return;
                }
                // Non-reflecting boomerangs reverse into the return phase on wall impact.
                BeginReturn();
                Velocity = -Velocity;
                return;
            }
            GlobalPosition += move;
        }
        ProbeEnemies();
        SpawnTrail(dt);
    }

    /// <summary>
    /// AI_003 type 182 outbound homing (Possessed Hatchet): while ai[1] is in
    /// (10, 360) updates, acquire the nearest visible hostile within 800 px and steer
    /// toward a 12 px/update target at 0.25 px/update^2. Without a target it waits
    /// until ai[1] >= 30 updates (OutboundTicks) before returning.
    /// </summary>
    private bool UpdateHomingOutbound(float dt)
    {
        HasHomingTarget = false;
        if (OutboundTicksElapsed > HomingStartTicks && OutboundTicksElapsed < HomingExpireTicks &&
            TryFindHomingTarget(out Vector3 targetPos))
        {
            HasHomingTarget = true;
            HomingTargetPosition = targetPos;
        }
        if (!HasHomingTarget)
        {
            if (OutboundTicksElapsed >= OutboundTicks) return true;
            return false;
        }
        Vector3 toTarget = HomingTargetPosition - GlobalPosition;
        float distance = toTarget.Length();
        if (distance <= 0.05f) return false;
        Vector3 desired = toTarget / distance * HomingTargetSpeedWorld;
        Velocity = Velocity.MoveToward(desired, HomingAccelPerTick * dt * 60f);
        return false;
    }

    private bool TryFindHomingTarget(out Vector3 targetPos)
    {
        targetPos = default;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return false;
        float bestDistance = HomingRangeWorld > 0f ? HomingRangeWorld : 25f;
        bool found = false;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = center - GlobalPosition;
            float distance = delta.Length();
            if (distance <= 0.05f || distance >= bestDistance) continue;
            Vector3 dir = delta / distance;
            // Vanilla uses Collision.CanHit from weapon center to NPC hitbox; map it to
            // a voxel terrain ray so a wall blocks acquiring targets behind it.
            if (TryTerrainRay(GlobalPosition, dir, Mathf.Max(0.1f, distance - 0.35f), out _, out _))
                continue;
            bestDistance = distance;
            targetPos = center;
            found = true;
        }
        return found;
    }

    private void TickReturn(float dt)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        Vector3 ownerPos = OwnerPlayer.GlobalPosition + Vector3.Up * 1.1f;
        Vector3 toOwner = ownerPos - GlobalPosition;
        float distance = toOwner.Length();
        if (distance <= CollisionRadius + 0.55f)
        {
            Finish();
            return;
        }
        if (distance > KillDistanceWorld)
        {
            Finish();
            return;
        }
        Vector3 desired = toOwner / distance * ReturnSpeedWorld;
        Velocity = Velocity.MoveToward(desired, ReturnAccelPerTick * dt * 60f);
        GlobalPosition += Velocity * dt;
        ProbeEnemies();
        SpawnTrail(dt);
    }

    private void BeginReturn()
    {
        IsReturning = true;
        if (ZeroVelocityOnReturn)
            Velocity = Vector3.Zero;
    }

    private bool TryTerrainRay(Vector3 origin, Vector3 dir, float distance, out float hitDist, out Vector3 normal)
    {
        hitDist = distance;
        normal = -dir;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(origin, dir, distance + 0.05f);
        if (hit == null) return false;
        hitDist = Mathf.Clamp(hit.Distance, 0f, distance);
        normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
        return true;
    }

    private static Vector3 ReflectVelocity(Vector3 velocity, Vector3 normal)
    {
        const float minPxTick = 1f * (0.5f / 16f) * 60f;
        if (Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) && Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z))
            return new Vector3(Mathf.Abs(velocity.X) > minPxTick ? -velocity.X : 0f, velocity.Y, velocity.Z);
        if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
            return new Vector3(velocity.X, Mathf.Abs(velocity.Y) > minPxTick ? -velocity.Y : 0f, velocity.Z);
        return new Vector3(velocity.X, velocity.Y, Mathf.Abs(velocity.Z) > minPxTick ? -velocity.Z : 0f);
    }

    private void ProbeEnemies()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        _frameHits.Clear();
        _sphereShape.Radius = CollisionRadius;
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
            if (UsesLocalImmunity &&
                !WeaponHitImmunity.AllowLocal(id, GetInstanceId(), LocalHitCooldownSeconds))
                continue;
            Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Up;
            bool damaged = false;
            if (target is Entity victim)
            {
                int before = victim.Health?.CurrentHealth ?? 0;
                victim.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true,
                    respectInvincibility: !UsesLocalImmunity, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                    rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                damaged = (victim.Health?.CurrentHealth ?? 0) != before;
            }
            else
            {
                target.TakeDamage(Damage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                damaged = true;
            }
            if (!damaged) continue;
            HitCount++;
            if (!string.IsNullOrEmpty(HitBuffId) && HitBuffSeconds > 0f &&
                target is Entity buffVictim &&
                (HitBuffChance >= 1f || GD.Randf() <= HitBuffChance))
            {
                buffVictim.ApplyEntityDebuff(HitBuffId, HitBuffSeconds);
                LastAppliedBuffId = HitBuffId;
            }
            if (GetTree()?.CurrentScene is Main main)
            {
                entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition, 4, Color,
                    1.5f, 0.45f, 0.3f, 0.06f, "boomerang_hit");
            }
        }
    }

    private void SpawnTrail(float dt)
    {
        _trailTimer -= dt;
        if (_trailTimer > 0f) return;
        _trailTimer = 0.055f;
        if (GetTree()?.CurrentScene is not Main main) return;
        entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition, 1,
            new Color(Color.R, Color.G, Color.B, 0.5f), 0.9f, 0.22f, 0.25f, 0.045f, "boomerang_trail");
    }

    private void SpawnImpactDust(Vector3 pos)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        entities.bosses.DeerclopsDustBurst.Spawn(main, pos, 6,
            new Color(Color.R, Color.G, Color.B, 0.7f), 1.6f, 0.5f, 0.35f, 0.07f, "boomerang_bounce");
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
