using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Lightweight damageable minion spawned by COM-01 bosses (Brain of Cthulhu's Creepers).
/// Uses the authentic vanilla NPC sprite and contributes contact damage while alive.
/// </summary>
public partial class ComBossMinion : Entity
{
    public Boss? OwnerBoss { get; set; }
    public bool IsCreeper { get; set; } = true;

    private float _angle;
    private float _clock;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new HealthComponent { Name = "Health", MaxHealth = 100, Defense = 10 };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("boss_minion");
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _clock += dt;
        _angle += dt * 1.8f;
        Vector3 target;
        if (OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss) && !OwnerBoss.IsDead)
            target = OwnerBoss.GlobalPosition + new Vector3(Mathf.Cos(_angle) * 4.2f, Mathf.Sin(_clock * 2.4f) * 1.3f, Mathf.Sin(_angle) * 4.2f);
        else if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 toPlayer = (Player.GlobalPosition - GlobalPosition);
            target = Player.GlobalPosition + new Vector3(Mathf.Cos(_angle) * 1.4f, 1.0f + Mathf.Sin(_clock * 3f) * 0.4f, Mathf.Sin(_angle) * 1.4f);
            if (toPlayer.Length() > 30f) target = GlobalPosition;
        }
        else
            return;
        Vector3 dir = target - GlobalPosition;
        Velocity = dir.LengthSquared() > 0.01f ? dir.Normalized() * Mathf.Max(MoveSpeed, 3.5f) : Vector3.Zero;
        GlobalPosition += Velocity * dt;
    }

    public override void OnDeath()
    {
        OwnerBoss?.NotifyCreeperDied(this);
        base.OnDeath();
    }
}
