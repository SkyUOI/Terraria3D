using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Hittable Eater of Worlds segment (NPC 13/14/15). Forwards damage to the owning
/// WormBoss segment HP pool and applies that segment's vanilla defense/contact damage.
/// </summary>
public partial class WormSegmentHitbox : StaticBody3D, IDamageable
{
    public WormBoss? OwnerWorm { get; set; }
    public int SegmentIndex { get; set; }
    public bool IsHead { get; set; }
    public bool IsTail { get; set; }
    public float ContactCooldown { get; set; }

    public bool IsDead => OwnerWorm == null || !GodotObject.IsInstanceValid(OwnerWorm) ||
        OwnerWorm.IsDead || !OwnerWorm.IsSegmentAlive(SegmentIndex);

    public override void _Ready()
    {
        AddToGroup("worm_segment");
        CollisionLayer = 1;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Name = "SegmentCollider",
            Shape = new SphereShape3D { Radius = IsHead ? 0.78f : 0.62f },
        });
        var area = new Area3D { Name = "ContactArea", CollisionLayer = 0, CollisionMask = 1 };
        area.AddChild(new CollisionShape3D
        {
            Name = "ContactShape",
            Shape = new SphereShape3D { Radius = IsHead ? 1.0f : 0.8f },
        });
        AddChild(area);
        area.BodyEntered += OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (ContactCooldown > 0f) ContactCooldown = Mathf.Max(0f, ContactCooldown - (float)delta);
    }

    private void OnBodyEntered(Node3D body)
    {
        if (IsDead || ContactCooldown > 0f || OwnerWorm == null) return;
        if (body is not Player player || player.IsDead || player.IsInGroup("network_proxy")) return;
        int damage = OwnerWorm.SegmentContactDamage(SegmentIndex);
        if (damage <= 0) return;
        ContactCooldown = 0.4f;
        Vector3 dir = (player.GlobalPosition - GlobalPosition).Normalized();
        player.TakeDamage(player.BannerDamage(OwnerWorm.TypeId, damage, incoming: true), dir, 3.0f,
            DamageType.Contact, VanillaDeathMessages.ForEntity(OwnerWorm));
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (IsDead || OwnerWorm == null) return;
        OwnerWorm.ApplySegmentDamage(SegmentIndex, amount, knockbackDirection, knockbackForce, type);
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type,
        bool crit, bool rollDamageVariance = false, int armorPenetration = 0)
    {
        if (IsDead || OwnerWorm == null) return;
        int damage = amount;
        if (rollDamageVariance && damage > 0)
            damage = world.DamageVariance.Roll(damage, OwnerWorm.Player?.Luck ?? 0f);
        OwnerWorm.ApplySegmentDamage(SegmentIndex, damage, knockbackDirection, knockbackForce, type,
            crit, armorPenetration);
    }
}
