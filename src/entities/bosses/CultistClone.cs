using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Lunatic Cultist clone (vanilla NPC 440). Clones look identical to the real boss,
/// deal no contact damage, and disappear when hit or when the clone ritual ends.
/// </summary>
public partial class CultistClone : BossPart
{
    public int SlotIndex { get; set; }

    private bool _dismissed;

    protected override void TickPart(float dt)
    {
        Velocity = Vector3.Zero;
        PartSprite?.ShowFrame((int)(_partClock * 9f) % 16);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        if (_dismissed) return;
        base.OnDamage(amount, knockbackDir, knockbackForce);
        Dismiss();
        OwnerBoss?.NotifyCultistCloneHit(this);
    }

    public void Dismiss()
    {
        if (_dismissed) return;
        _dismissed = true;
        MainScene?.Network?.NotifyEntityDied(this);
        QueueFree();
    }

    protected override void OnPartDied()
    {
        OwnerBoss?.NotifyCultistCloneHit(this);
    }
}
