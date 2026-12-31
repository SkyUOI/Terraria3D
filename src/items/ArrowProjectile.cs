using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// A physical 3D parabolic arrow projectile fired by Terraria bows.
/// Applies gravity, aligns with velocity, damages <see cref="IDamageable"/> entities via raycast sweep,
/// and stops on hitting solid voxel terrain.
/// </summary>
public partial class ArrowProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 9;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 3.5f;
    public Player? OwnerPlayer { get; set; }
    public float Gravity { get; set; } = 12.0f;
    public float RemainingLifeSeconds => Mathf.Max(0f, MaxLife - _life);

    private static readonly BoxMesh SharedShaftMesh = new() { Size = new Vector3(0.05f, 0.05f, 0.72f) };
    private static readonly BoxMesh SharedTipMesh = new() { Size = new Vector3(0.09f, 0.09f, 0.14f) };
    private static readonly BoxMesh SharedFletchMesh = new() { Size = new Vector3(0.14f, 0.14f, 0.14f) };
    private static readonly StandardMaterial3D SharedShaftMaterial = new() { AlbedoColor = new Color(0.56f, 0.36f, 0.20f) };
    private static readonly StandardMaterial3D SharedTipMaterial = new() { AlbedoColor = new Color(0.65f, 0.68f, 0.74f), Metallic = 0.6f };
    private static readonly StandardMaterial3D SharedFletchMaterial = new() { AlbedoColor = new Color(0.95f, 0.95f, 0.98f) };

    private readonly PhysicsRayQueryParameters3D _rayQuery = new();
    private float _life;
    private const float MaxLife = 6.0f;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("arrow_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        // Sleek 3D arrow shaft + dark tip + white fletching (shared static meshes/materials)
        var shaft = new MeshInstance3D
        {
            Mesh = SharedShaftMesh,
            MaterialOverride = SharedShaftMaterial,
        };
        var tip = new MeshInstance3D
        {
            Position = new Vector3(0f, 0f, -0.38f),
            Mesh = SharedTipMesh,
            MaterialOverride = SharedTipMaterial,
        };
        var fletch = new MeshInstance3D
        {
            Position = new Vector3(0f, 0f, 0.32f),
            Mesh = SharedFletchMesh,
            MaterialOverride = SharedFletchMaterial,
        };
        AddChild(shaft);
        AddChild(tip);
        AddChild(fletch);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _life += dt;
        if (_life >= MaxLife)
        {
            QueueFree();
            return;
        }

        Velocity += Vector3.Down * Gravity * dt;
        Vector3 from = GlobalPosition;
        Vector3 to = from + Velocity * dt;

        // Sweep raycast from previous position to next position so fast arrows never tunnel
        var spaceState = GetWorld3D().DirectSpaceState;
        _rayQuery.From = from;
        _rayQuery.To = to;
        _rayQuery.Exclude = OwnerPlayer != null ? [OwnerPlayer.GetRid()] : [];
        var hit = spaceState.IntersectRay(_rayQuery);

        if (hit.Count > 0)
        {
            var collider = hit["collider"].As<Node>();
            if (collider is entities.bosses.Boss reflectingBoss &&
                reflectingBoss.TryReflectPlayerProjectile(this, hit["position"].AsVector3()))
                return;
            if (collider is not entities.npcs.Npc && collider is IDamageable target && target != OwnerPlayer && !target.IsDead)
            {
                Vector3 dir = Velocity.Normalized();
                target.TakeDamage(Damage, dir, Knockback, DamageType.Ranged, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                // Legacy bow arrows (Tsunami/Eventide outer/DD2 bows) are vanilla
                // arrow=true projectiles and trigger Phantasm 631 echoes on hit.
                if (collider is Entity hitEntity)
                    OwnerPlayer?.SpawnPhantasmEchoesForLegacyArrowHit(Damage,
                        ArmorPenetration, hitEntity, Velocity);
            }
            QueueFree();
            return;
        }

        GlobalPosition = to;
        if (Velocity.LengthSquared() > 0.01f)
            LookAt(to + Velocity.Normalized(), Vector3.Up);
    }
}
