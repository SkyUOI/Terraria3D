using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Friendly ambient graveyard critter (vanilla Maggot NPC 606 and Rat NPC 610).
/// Harmless 5 HP critters with no aggro/contact damage that wander along the
/// ground; they use the vanilla NPC_606 / NPC_610 sheets and enter the Bestiary.
/// </summary>
public partial class GraveyardCritter : Entity
{
    private float _wanderTimer;
    private Vector3 _heading = Vector3.Zero;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("graveyard_critters");
        // Friendly critters never deal contact damage or chase the player.
        ContactDamage = 0;
        AggroRange = 0f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        _wanderTimer -= (float)delta;
        if (_wanderTimer <= 0f)
        {
            _wanderTimer = (float)GD.RandRange(1.2, 3.6);
            if (GD.RandRange(0, 2) == 0)
            {
                _heading = Vector3.Zero;
            }
            else
            {
                float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                _heading = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
        }
        var velocity = Velocity;
        velocity.X = _heading.X * MoveSpeed;
        velocity.Z = _heading.Z * MoveSpeed;
        Velocity = velocity;
        base._PhysicsProcess(delta);
    }
}
