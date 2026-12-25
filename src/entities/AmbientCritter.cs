using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Natural ambient critter spawned in the world and catchable with a Bug Net.
/// Harmless 5 HP creature using the authentic vanilla critter sprite sheet and
/// a simple 3D wander/flight loop (GraveyardCritter-style behavior).
/// </summary>
public partial class AmbientCritter : Entity
{
    public string CatchItemId { get; set; } = string.Empty;
    /// <summary>False for vanilla uncatchable critters (Dolphin, Sea Turtle, Owl mimic).</summary>
    public bool Catchable { get; set; } = true;
    private float _wanderTimer;
    private Vector3 _heading = Vector3.Zero;
    private float _bobPhase;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("ambient_critters");
        ContactDamage = 0;
        AggroRange = 0f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        _wanderTimer -= (float)delta;
        if (_wanderTimer <= 0f)
        {
            _wanderTimer = (float)GD.RandRange(1.0, 3.4);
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
        if (IsFlying)
        {
            _bobPhase += (float)delta * 2.4f;
            velocity.Y = Mathf.Sin(_bobPhase) * 0.35f;
        }
        Velocity = velocity;
        base._PhysicsProcess(delta);
    }
}
