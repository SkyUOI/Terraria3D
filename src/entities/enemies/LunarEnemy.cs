using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Celestial Pillar faction enemy (Solar Solenian, Vortex Rifleman, Nebula Brain,
/// Stardust Cell). Uses the authentic vanilla sprite and feeds the pillar's
/// shield counter when defeated.
/// </summary>
public partial class LunarEnemy : Entity
{
    public string PillarTypeId { get; set; } = string.Empty;

    private float _clock;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new components.HealthComponent { Name = "Health" };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("lunar_enemy");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        float dt = (float)delta;
        _clock += dt;
        if (Player == null || !GodotObject.IsInstanceValid(Player))
            return;
        Vector3 orbit = new Vector3(
            Mathf.Sin(_clock * 1.7f) * 1.6f,
            Mathf.Sin(_clock * 2.1f) * 0.45f,
            Mathf.Cos(_clock * 1.3f) * 1.6f);
        Vector3 target = Player.GlobalPosition + Vector3.Up * 1.0f + orbit;
        Vector3 dir = target - GlobalPosition;
        if (dir.LengthSquared() > 0.01f)
            GlobalPosition += dir.Normalized() * MoveSpeed * dt;
    }

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        main?.NotifyLunarEnemyKilled(PillarTypeId);
        base.OnDeath();
    }
}
