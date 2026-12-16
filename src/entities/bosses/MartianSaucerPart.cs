using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Martian Saucer turret (NPC 393, 5000 HP / 20 defense / 60 contact damage) and cannon
/// (NPC 394, 3500 HP / 20 defense / 60 contact damage). Both are attached to the saucer
/// with vanilla pixel offsets (+/-60,+29 for turrets, +/-49,-13 for cannons) and must be
/// destroyed before the core can be defeated (Classic) or enters its enraged phase (Expert+).
/// </summary>
public partial class MartianSaucerPart : BossPart
{
    public bool IsTurret { get; set; }
    public bool IsRightSide { get; set; }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_saucer_part");
        if (Health != null)
            Health.KnockbackResistance = 0f;
    }

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null || OwnerBoss.TypeId != "MartianSaucer") return;
        float side = IsRightSide ? 1f : -1f;
        float offsetX = (IsTurret ? 60f : 49f) * 0.03125f * side;
        float offsetY = (IsTurret ? -29f : 13f) * 0.03125f;
        float phase = (IsRightSide ? 0f : Mathf.Pi) + (IsTurret ? 0f : 1.2f);
        float bob = Mathf.Sin(_partClock * 2.2f + phase) * 0.05f;
        GlobalPosition = OwnerBoss.GlobalPosition + new Vector3(offsetX, offsetY + bob, 0.35f);
        Velocity = Vector3.Zero;
    }

    protected override void OnPartDied()
    {
        OwnerBoss?.NotifyMartianSaucerPartDestroyed(this);
        base.OnPartDied();
    }
}
