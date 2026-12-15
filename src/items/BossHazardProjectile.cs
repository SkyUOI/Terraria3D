using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Hostile 3D boss projectile (Twins lasers/flames, Queen Bee stingers, Destroyer probes,
/// Plantera seeds, Golem fireballs, Cultist phantasmal bolts). Damages the target player
/// once and bursts on terrain contact.
/// </summary>
public partial class BossHazardProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 20;
    public float Radius { get; set; } = 0.35f;
    public float LifeSeconds { get; set; } = 5f;
    public Color BoltColor { get; set; } = new(1f, 0.32f, 0.22f);
    public Player? TargetPlayer { get; set; }
    /// <summary>Host-assigned network id for multiplayer mirroring (0 = not networked).</summary>
    public long NetId { get; set; }
    /// <summary>True on clients for display-only mirrors spawned by the host snapshot/RPC.</summary>
    public bool IsNetworkProxy { get; set; }

    private float _age;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = BoltColor,
                EmissionEnabled = true,
                Emission = BoltColor,
                EmissionEnergyMultiplier = 2.8f,
                Roughness = 0.2f,
            },
        });
        _light = new OmniLight3D
        {
            LightColor = BoltColor,
            LightEnergy = 1.6f,
            OmniRange = 4.0f + Radius * 2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (!IsNetworkProxy && NetId > 0 && GetTree()?.CurrentScene is Main main)
            main.Network?.NotifyBossProjectileRemoved(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        Vector3 next = GlobalPosition + Velocity * dt;

        // Terrain collision (avoid passing through solid voxels): use short physics ray on layer 1.
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition, next, uint.MaxValue, TargetPlayer != null ? [TargetPlayer.GetRid()] : []));
            if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
            {
                QueueFree();
                return;
            }
        }
        GlobalPosition = next;

        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.75f)
            {
                Vector3 dir = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                if (Damage > 0)
                    TargetPlayer.TakeDamage(Damage, dir, 3.5f, DamageType.Contact);
                QueueFree();
            }
        }
    }
}
