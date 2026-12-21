using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Hittable body/tail segment for The Destroyer. Vanilla destroyer segments share the
/// head's health pool (realLife -> head) but have their own defense and contact damage.
/// </summary>
public partial class DestroyerSegmentHitbox : StaticBody3D, IDamageable
{
    public Boss? OwnerBoss { get; set; }
    public bool IsTail { get; set; }
    public string PartKind { get; set; } = "Body";
    public int Defense { get; set; } = 30;
    public int BaseContactDamage { get; set; } = 55;
    public int ContactDamage { get; set; } = 55;
    public bool ProbeSpawned { get; set; }
    /// <summary>Vanilla type-135 localAI[0] laser charge accumulator.</summary>
    public float LaserCharge { get; set; }

    public bool IsDead => OwnerBoss == null || !GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead;

    public override void _Ready()
    {
        AddToGroup("destroyer_segment");
        CollisionLayer = 1;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Name = "SegmentCollider",
            Shape = new SphereShape3D { Radius = 0.72f },
        });
        var area = new Area3D { Name = "ContactArea", CollisionLayer = 0, CollisionMask = 1 };
        area.AddChild(new CollisionShape3D
        {
            Name = "ContactShape",
            Shape = new SphereShape3D { Radius = 0.95f },
        });
        AddChild(area);
        area.BodyEntered += OnBodyEntered;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (IsDead || body is not Player player || player.IsDead) return;
        if (player.IsInGroup("network_proxy") || player.IsDead) return;
        Vector3 dir = (player.GlobalPosition - GlobalPosition).Normalized();
        player.TakeDamage(ContactDamage, dir, 3.0f, DamageType.Contact);
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (IsDead || OwnerBoss == null) return;
        bool canTakeHit = OwnerBoss.Health != null && !OwnerBoss.Health.IsInvincible && !OwnerBoss.IsDead;
        if (!canTakeHit) return;
        if (!IsTail)
            OwnerBoss.TrySpawnDestroyerProbeFromHit(this, false);
        int effective = DamageCalculator.Calculate(amount, type, Defense, 1f);
        OwnerBoss.TakeDamage(System.Math.Max(1, effective), knockbackDirection, knockbackForce * 0.25f, type);
    }
}
