using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Flying Dutchman cannon (vanilla NPC 492): 2000 HP / 20 defense / 30 contact damage,
/// life tweak 0.85 for Expert, 1.0 for Master. Four cannon ports are mounted along the
/// hull at vanilla offsets (-122 + 68 * index, +30 px) and must all be destroyed to
/// defeat the ship.
/// </summary>
public partial class PirateShipCannon : BossPart
{
    public int CannonIndex { get; set; }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("pirate_ship_cannon");
        if (Health != null)
            Health.KnockbackResistance = 0f;
    }

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null || OwnerBoss.TypeId != "PirateShip") return;
        GlobalPosition = OwnerBoss.GlobalPosition +
            OwnerBoss.PirateShipWorldOffset(-122f + 68f * CannonIndex, 30f, 0.35f);
        Velocity = Vector3.Zero;
    }

    protected override void OnPartDied()
    {
        OwnerBoss?.NotifyPirateShipCannonDestroyed(this);
        base.OnPartDied();
    }
}
