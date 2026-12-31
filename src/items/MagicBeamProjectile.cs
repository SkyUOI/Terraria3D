using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Shadowbeam Staff Projectile 294: a 6 px/update x 101 updates/tick x 300-update
/// (56.25 world units) ricocheting hitscan beam that pierces every enemy on its path.
/// Traced once along voxel terrain / entity colliders on the first physics frame, then a
/// short-lived emissive trail is rendered.
/// </summary>
public partial class MagicBeamProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int Damage { get; set; } = 80;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Magic;
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public float MaxDistance { get; set; } = 56.25f;
    public float CollisionRadius { get; set; } = 0.7f;
    public float Knockback { get; set; } = 4.5f;
    public Color Color { get; set; } = new(0.72f, 0.35f, 1.0f);
    public float VisualDuration { get; set; } = 0.2f;

    public bool TraceDone { get; private set; }
    public int HitCount { get; private set; }
    public int RicochetCount { get; private set; }
    public int PathPointCount => _path.Count;
    public float TracedDistance { get; private set; }
    public Vector3 EndPoint { get; private set; }

    private readonly List<Vector3> _path = new();
    private readonly HashSet<ulong> _hitIds = new();
    private bool _traced;
    private float _age;

    public Vector3 GetPathPointForTest(int index) =>
        index >= 0 && index < _path.Count ? _path[index] : Vector3.Zero;

    public override void _Ready()
    {
        AddToGroup("magic_projectile");
        AddToGroup("magic_beam_projectile");
        _path.Add(GlobalPosition);
        EndPoint = GlobalPosition;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!_traced)
        {
            _traced = true;
            TraceDone = true;
            ExecuteTrace();
        }
        _age += dt;
        if (_age >= VisualDuration)
            QueueFree();
    }

    private void ExecuteTrace()
    {
        _path.Clear();
        Vector3 start = GlobalPosition;
        Vector3 point = start;
        _path.Add(point);
        EndPoint = point;
        Vector3 dir = Direction.LengthSquared() > 0.0001f ? Direction.Normalized() : Vector3.Forward;
        float remaining = Mathf.Max(0.01f, MaxDistance);
        Vector3 lastRecorded = point;
        float total = 0f;

        var main = GetTree()?.CurrentScene as Main;
        using var terrainTool = main?.Terrain?.GetVoxelTool();
        int guard = 0;
        while (remaining > 0.01f && guard++ < 256)
        {
            float step = Mathf.Min(0.5f, remaining);
            Vector3 probe = point + dir * step;
            bool hitTerrain = false;
            Vector3 hitPoint = probe;
            Vector3 normal = -dir;
            if (terrainTool != null)
            {
                var terrainHit = terrainTool.Raycast(point, dir, step + 0.02f);
                if (terrainHit != null)
                {
                    float dist = Mathf.Clamp(terrainHit.Distance, 0f, step);
                    hitPoint = point + dir * dist;
                    normal = terrainHit.Normal.LengthSquared() > 0.01f
                        ? terrainHit.Normal.Normalized()
                        : -dir;
                    hitTerrain = true;
                    probe = hitPoint;
                }
            }

            ProbeEntities(probe, dir, main);

            if (hitTerrain)
            {
                _path.Add(hitPoint);
                EndPoint = hitPoint;
                total += point.DistanceTo(hitPoint);
                TracedDistance = total;
                Vector3 bounced = dir.Bounce(normal);
                dir = bounced.LengthSquared() > 0.0001f ? bounced.Normalized() : -dir;
                point = hitPoint + normal * 0.05f;
                remaining -= point.DistanceTo(hitPoint);
                RicochetCount++;
                lastRecorded = hitPoint;
                continue;
            }

            point = probe;
            remaining -= step;
            EndPoint = point;
            total += step;
            TracedDistance = total;
            if (lastRecorded.DistanceTo(point) >= 1.0f)
            {
                _path.Add(point);
                lastRecorded = point;
            }
        }
        if (_path.Count == 0 || _path[_path.Count - 1].DistanceTo(EndPoint) > 0.02f)
            _path.Add(EndPoint);
        BuildVisual();
    }

    private void ProbeEntities(Vector3 probe, Vector3 dir, Main? main)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        var sphere = new SphereShape3D { Radius = CollisionRadius };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = sphere,
            Transform = new Transform3D(Basis.Identity, probe),
            CollisionMask = 1,
        };
        foreach (var hit in space.IntersectShape(query))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not IDamageable target || target.IsDead)
                continue;
            if (!_hitIds.Add(collider.GetInstanceId()))
                continue;
            if (collider is entities.bosses.Boss reflectingBoss &&
                reflectingBoss.TryReflectPlayerProjectile(this, probe))
                continue;
            Vector3 kb = dir;
            if (target is Entity victim)
            {
                int before = victim.Health?.CurrentHealth ?? 0;
                if (OwnerPlayer == null)
                    victim.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: false, respectInvincibility: true,
                        crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                else
                    victim.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true, respectInvincibility: true,
                        crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                if ((victim.Health?.CurrentHealth ?? 0) != before)
                    HitCount++;
            }
            else
            {
                target.TakeDamage(Damage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                HitCount++;
            }
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            {
                OwnerPlayer.OnMagicProjectileHit(probe);
                if (Kind == DamageType.Magic)
                    OwnerPlayer.TrySpawnManaCloakStarProc(probe);
            }
            if (HitCount > 0 && main != null)
            {
                entities.bosses.DeerclopsDustBurst.Spawn(main, probe, 3,
                    Color, 1.2f, 0.35f, 0.3f, 0.07f, "shadowbeam_staff_hit");
            }
        }
    }

    private void BuildVisual()
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(Color.R, Color.G, Color.B, 0.9f),
            EmissionEnabled = true,
            Emission = Color,
            EmissionEnergyMultiplier = 3.0f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        Vector3 localOffset = GlobalPosition;
        for (int i = 0; i + 1 < _path.Count; i++)
        {
            Vector3 a = _path[i];
            Vector3 b = _path[i + 1];
            float length = a.DistanceTo(b);
            if (length < 0.03f) continue;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = (b - a) / length;
            Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
            var basis = Basis.LookingAt(dir, up);
            AddChild(new MeshInstance3D
            {
                Name = "BeamSegment" + i,
                Mesh = new BoxMesh { Size = new Vector3(0.11f, 0.11f, length) },
                MaterialOverride = material,
                Transform = new Transform3D(basis, mid - localOffset),
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "ShadowbeamLight",
            LightColor = Color,
            LightEnergy = 2.4f,
            OmniRange = 7f,
            ShadowEnabled = false,
            Position = Vector3.Zero,
        });
    }
}
