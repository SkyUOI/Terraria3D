using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Flying Dutchman cannon (vanilla NPC 492, AI_075 type-492 branch): 2000 HP / 20 defense /
/// 30 contact damage, life tweak 0.85 for Expert. Anchored to the hull at rotated
/// (-122 + 68*slot, -6) px and fires Projectile 240 every 240 ticks while it can hit the
/// target. Four cannon ports must all be destroyed to defeat NPC 491.
/// </summary>
public partial class PirateShipCannon : BossPart
{
    public int CannonIndex { get; set; }
    public int Ai075Slot => (int)_ai075State.Ai1;
    public int Ai075Ai2 => (int)_ai075State.Ai2;
    public int Ai075Ai3 => (int)_ai075State.Ai3;
    public int Ai075TicksProcessed { get; private set; }
    public int Ai075ShotsFired { get; private set; }
    public bool Ai075Initialized => _ai075Initialized;
    public Ai075State Ai075Snapshot => _ai075State;

    private Ai075State _ai075State;
    private Ai075Events _ai075Events;
    private float _ai075Accumulator;
    private bool _ai075Initialized;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("pirate_ship_cannon");
        if (Health != null)
            Health.KnockbackResistance = 0f;
    }

    private void EnsureAi075Initialized()
    {
        if (_ai075Initialized && (int)_ai075State.Ai1 == CannonIndex) return;
        _ai075Initialized = true;
        _ai075State = CreateAi075State(CannonIndex);
        _ai075Events = default;
        _ai075Accumulator = 0f;
        Ai075TicksProcessed = 0;
        Ai075ShotsFired = 0;
    }

    protected override void TickPart(float dt)
    {
        var owner = OwnerBoss;
        if (owner == null || owner.TypeId != "PirateShip") return;
        EnsureAi075Initialized();
        _ai075Accumulator += dt * 60f;
        int steps = (int)_ai075Accumulator;
        if (steps <= 0) return;
        _ai075Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion() || !GodotObject.IsInstanceValid(owner)) return;
            StepAi075RuntimeTick(owner);
        }
    }

    private void StepAi075RuntimeTick(Boss owner)
    {
        var shipState = owner.PirateShipAi093Snapshot;
        Vector2 anchorOffset = Ai075AnchorOffsetPx(_ai075State.Ai1,
            shipState.SpriteDirection, shipState.Rotation, 1f);
        float anchorX = shipState.CenterXPx + anchorOffset.X;
        float anchorY = shipState.CenterYScreenPx + anchorOffset.Y;
        bool canHit = owner.PirateCannonCanHitTarget(anchorX, anchorY);
        var ctx = owner.BuildPirateCannonContext(canHit);
        var ev = _ai075Events;
        _ai075State = StepAi075PirateCannon(_ai075State, ctx, ref ev);
        _ai075Events = ev;
        Ai075TicksProcessed++;

        if (ev.Anchored)
            GlobalPosition = owner.PirateCannonWorldPosition(_ai075State.CenterXPx, _ai075State.CenterYScreenPx);

        if (ev.Despawn)
        {
            if (!IsQueuedForDeletion())
                QueueFree();
            return;
        }

        if (ev.FireCannonball)
        {
            Ai075ShotsFired++;
            owner.FirePirateShipCannonFromAi075(this, ev);
        }
        Velocity = Vector3.Zero;
    }

    protected override void OnPartDied()
    {
        OwnerBoss?.NotifyPirateShipCannonDestroyed(this);
        base.OnPartDied();
    }
}
