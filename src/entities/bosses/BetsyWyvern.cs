using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Etherian Wyvern (vanilla NPC 560) summoned by Betsy during Old One's Army Tier 3.
/// Classic 600 HP / 30 defense / 100 contact damage; Expert x2 life/damage, Master
/// x3*0.85 life and x3 damage (Old One's Army minion difficulty scaling).
/// </summary>
public partial class BetsyWyvern : Entity
{
    public Boss? OwnerBoss { get; set; }
    public int DiveCount { get; private set; }

    private float _clock;
    private float _phase;
    private float _diveTimer;
    private float _diveCooldown = 1.2f;
    private bool _diving;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new HealthComponent { Name = "Health", MaxHealth = 600, Defense = 30 };
            AddChild(Health);
        }
        Health.MaxHealth = 600;
        Health.Defense = 30;
        Health.CurrentHealth = 600;
        Health.KnockbackResistance = 0.05f;
        ContactDamage = 100;
        MoveSpeed = 8f;
        IsFlying = true;
        base._Ready();
        AddToGroup("boss_minion");
        ApplyDifficultyScaledStats();
        _phase = (float)GD.RandRange(0.0, Mathf.Tau);
    }

    private void ApplyDifficultyScaledStats()
    {
        if (Health == null) return;
        string diff = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        float lifeMult = diff switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f * 0.85f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        float damageMult = diff switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        Health.MaxHealth = System.Math.Max(1, (int)System.Math.Round(600 * lifeMult));
        Health.CurrentHealth = Health.MaxHealth;
        ContactDamage = System.Math.Max(1, (int)System.Math.Round(100 * damageMult));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        if (OwnerBoss != null && (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead))
        {
            QueueFree();
            return;
        }
        float dt = (float)delta;
        _clock += dt;
        _diveCooldown -= dt;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 destination;
        float speed;
        if (_diving)
        {
            destination = playerCenter;
            speed = 16f;
            _diveTimer -= dt;
            if (_diveTimer <= 0f)
            {
                _diving = false;
                _diveCooldown = 1.6f + (float)GD.RandRange(0.0, 0.7);
            }
        }
        else
        {
            float orbitSpeed = 1.7f + (_phase % 0.6f);
            Vector3 orbit = new(
                Mathf.Cos(_clock * orbitSpeed + _phase) * 5.2f,
                2.2f + Mathf.Sin(_clock * 2.1f + _phase) * 0.9f,
                Mathf.Sin(_clock * orbitSpeed + _phase) * 5.2f);
            destination = Player.GlobalPosition + orbit;
            speed = 8f;
            if (_diveCooldown <= 0f)
            {
                _diving = true;
                _diveTimer = 0.55f;
                DiveCount++;
            }
        }
        Vector3 to = destination - GlobalPosition;
        if (to.LengthSquared() > 0.0001f)
            GlobalPosition += to.Normalized() * Mathf.Min(speed, to.Length() * 3f) * dt;
    }
}
