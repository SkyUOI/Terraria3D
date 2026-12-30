using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Wraith (vanilla NPC 82): flying Hardmode enemy spawned when a Demon/Crimson Altar
/// is smashed. Drifts through terrain toward the player while its 4-frame sprite animates.
/// </summary>
public partial class WraithEnemy : Entity
{
    private float _clock;
    private EnemyModel3D? _model3d;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new components.HealthComponent { Name = "Health" };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("enemy");
        AddToGroup("wraith");
        _model3d = EnemyModel3D.TryAttach(this, string.IsNullOrEmpty(TypeId) ? "Wraith" : TypeId);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _clock += dt;
        if (Player == null || !GodotObject.IsInstanceValid(Player))
            return;
        Vector3 bob = new Vector3(
            Mathf.Sin(_clock * 1.3f) * 1.1f,
            Mathf.Sin(_clock * 2.2f) * 0.35f,
            Mathf.Cos(_clock * 1.1f) * 1.1f);
        Vector3 target = Player.GlobalPosition + Vector3.Up * 1.1f + bob;
        Vector3 dir = target - GlobalPosition;
        if (dir.LengthSquared() > 0.01f)
            GlobalPosition += dir.Normalized() * MoveSpeed * dt;
        _model3d?.Update(dt);
    }
}
