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
    public float Knockback { get; set; } = 3.5f;
    public Player? OwnerPlayer { get; set; }
    public float Gravity { get; set; } = 12.0f;
    public float RemainingLifeSeconds => Mathf.Max(0f, MaxLife - _life);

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
        // Sleek 3D arrow shaft + dark tip + white fletching
        var shaft = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.72f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.56f, 0.36f, 0.20f) },
        };
        var tip = new MeshInstance3D
        {
            Position = new Vector3(0f, 0f, -0.38f),
            Mesh = new BoxMesh { Size = new Vector3(0.09f, 0.09f, 0.14f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.65f, 0.68f, 0.74f), Metallic = 0.6f },
        };
        var fletch = new MeshInstance3D
        {
            Position = new Vector3(0f, 0f, 0.32f),
            Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.14f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.95f, 0.98f) },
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
        var query = PhysicsRayQueryParameters3D.Create(from, to);
        if (OwnerPlayer != null)
            query.Exclude = [OwnerPlayer.GetRid()];
        var hit = spaceState.IntersectRay(query);

        if (hit.Count > 0)
        {
            var collider = hit["collider"].As<Node>();
            if (collider is entities.bosses.Boss reflectingBoss &&
                reflectingBoss.TryReflectPlayerProjectile(this, hit["position"].AsVector3()))
                return;
            if (collider is not entities.npcs.Npc && collider is IDamageable target && target != OwnerPlayer && !target.IsDead)
            {
                Vector3 dir = Velocity.Normalized();
                target.TakeDamage(Damage, dir, Knockback, DamageType.Ranged);
                GD.Print($"[ArrowProjectile] Hit {collider.Name} for {Damage} ranged damage");
            }
            QueueFree();
            return;
        }

        GlobalPosition = to;
        if (Velocity.LengthSquared() > 0.01f)
            LookAt(to + Velocity.Normalized(), Vector3.Up);
    }
}
