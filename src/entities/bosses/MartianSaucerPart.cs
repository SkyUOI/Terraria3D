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
    /// <summary>Vanilla turret/cannon AI_075 ai[2] aim angle and ai[3] core timer.</summary>
    public float Ai075Ai2 { get; set; }
    public float Ai075Ai3 { get; set; }
    public float Ai075Rotation { get; set; }

    public void SetAi075PartState(Boss.Ai075PartState state)
    {
        Ai075Ai2 = state.Ai2;
        Ai075Ai3 = state.Ai3;
        Ai075Rotation = state.Rotation;
    }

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
        int side = IsRightSide ? 1 : 0;
        var (offsetX, offsetY, _) = Boss.Ai075PartOffset(
            IsTurret ? Boss.Ai075PartKind.Turret : Boss.Ai075PartKind.Cannon,
            side, OwnerBoss.MartianSaucerCoreRotation);
        const float px = Boss.Ai075Pixel;
        GlobalPosition = OwnerBoss.GlobalPosition + new Vector3(offsetX * px, -offsetY * px, 0.35f);
        Velocity = Vector3.Zero;
    }

    protected override void OnPartDied()
    {
        OwnerBoss?.NotifyMartianSaucerPartDestroyed(this);
        base.OnPartDied();
    }
}
