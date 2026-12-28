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
    private float _hopPhase;
    private Node3D? _model3d;
    private float _modelBaseY;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("graveyard_critters");
        // Friendly critters never deal contact damage or chase the player.
        ContactDamage = 0;
        AggroRange = 0f;
        _model3d = AmbientCritter.AttachCritterModel(this, out _modelBaseY);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        float dt = (float)delta;
        _wanderTimer -= dt;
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
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            float speed = new Vector2(velocity.X, velocity.Z).Length();
            float blend = Mathf.Min(1f, dt * 10f);
            if (speed > 0.05f)
            {
                float targetYaw = Mathf.Atan2(velocity.X, velocity.Z) - Rotation.Y;
                _model3d.Rotation = new Vector3(0f, Mathf.LerpAngle(_model3d.Rotation.Y, targetYaw, blend), 0f);
                _hopPhase += dt * 9f;
            }
            else
            {
                _hopPhase = 0f;
            }
            float hop = speed > 0.05f ? Mathf.Abs(Mathf.Sin(_hopPhase)) : 0f;
            _model3d.Position = new Vector3(0f, _modelBaseY + hop * 0.04f, 0f);
            _model3d.Scale = _model3d.Scale.Lerp(
                new Vector3(1f - hop * 0.05f, 1f + hop * 0.10f, 1f - hop * 0.05f), blend);
        }
        base._PhysicsProcess(delta);
    }
}
