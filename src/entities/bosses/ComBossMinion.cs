using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Brain of Cthulhu's Creepers (NPC 267, aiStyle 55) and shared lightweight boss minion.
/// Phase 1 orbit within 90 px of the Brain; every tick there is a 1/200 (1/100 Expert)
/// chance to fire a straight 8 px/tick lunge at the player. Expert/Master Creepers scale
/// by vanilla NPC 267 tweaks (life x0.85, damage x0.9, x2/x3 difficulty). Hitting a
/// lunging Creeper cancels its lunge and returns it to the orbit.
/// </summary>
public partial class ComBossMinion : Entity
{
    public Boss? OwnerBoss { get; set; }
    public bool IsCreeper { get; set; } = true;
    public int CreeperState { get; private set; }
    public int CreeperDashes { get; private set; }

    private Vector3 _velPx;
    private float _orbitAngle;
    private float _clock;
    private bool _wasHit;
    private bool _statsApplied;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new HealthComponent { Name = "Health", MaxHealth = 100, Defense = 10 };
            AddChild(Health);
        }
        IsFlying = true;
        CollisionLayer = 1;
        CollisionMask = 0;
        base._Ready();
        AddToGroup("boss_minion");
        ApplyCreeperDifficulty();
        _orbitAngle = (float)GD.RandRange(0.0, Mathf.Tau);
    }

    private void ApplyCreeperDifficulty()
    {
        if (_statsApplied || Health == null || !IsCreeper) return;
        _statsApplied = true;
        string diff = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        float lifeMult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        float lifeTweak = diff switch { "Expert" => 0.85f, "Master" or "Legendary" => 0.85f * 0.85f, _ => 1f };
        float dmgMult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        float dmgTweak = diff is "Expert" or "Master" or "Legendary" ? 0.9f : 1f;
        int baseHp = Health.MaxHealth > 0 ? Health.MaxHealth : 100;
        Health.MaxHealth = System.Math.Max(1, (int)System.Math.Round(baseHp * lifeMult * lifeTweak,
            System.MidpointRounding.AwayFromZero));
        Health.CurrentHealth = Health.MaxHealth;
        int baseDamage = ContactDamage > 0 ? ContactDamage : 20;
        ContactDamage = System.Math.Max(1, (int)System.Math.Round(baseDamage * dmgMult * dmgTweak,
            System.MidpointRounding.AwayFromZero));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        float td = Mathf.Min(dt * 60f, 4f);
        _clock += dt;
        bool validOwner = OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss) && !OwnerBoss.IsDead;
        bool expert = (GetTree()?.CurrentScene as Main)?.WorldDifficulty is "Expert" or "Master" or "Legendary";

        if (!validOwner)
        {
            QueueFree();
            return;
        }

        if (CreeperState == 0)
        {
            // aiStyle 55 state 0: swirl within 90 px of the Brain, accelerating up to 8 px/tick.
            _orbitAngle += dt * 2.2f;
            float radiusMeters = 2.7f + 0.55f * Mathf.Sin(_clock * 1.1f + _orbitAngle);
            Vector3 desiredPos = OwnerBoss!.GlobalPosition + new Vector3(
                Mathf.Cos(_orbitAngle) * radiusMeters,
                Mathf.Sin(_orbitAngle * 1.7f) * 1.15f,
                Mathf.Sin(_orbitAngle) * radiusMeters);
            Vector3 toOrbit = desiredPos - GlobalPosition;
            float dist = toOrbit.Length();
            Vector3 desiredVel = dist > 0.05f ? toOrbit.Normalized() * Mathf.Min(8f, dist * 6f) : Vector3.Zero;
            _velPx = _velPx.Lerp(desiredVel, 1f - Mathf.Pow(15f / 16f, td));
            if (_velPx.Length() < 4f)
                _velPx *= Mathf.Pow(1.05f, td);
            if (_velPx.Length() > 8f)
                _velPx = _velPx.Normalized() * 8f;

            // 1/200 Classic, 1/100 Expert chance per tick to lunge at the player at 8 px/tick.
            var player = Player ?? OwnerBoss.Player;
            if (player != null && GodotObject.IsInstanceValid(player) && !player.IsDead &&
                MainSceneNetworkSafe() && GD.RandRange(0, expert ? 99 : 199) == 0)
            {
                Vector3 toPlayer = player.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
                if (toPlayer.LengthSquared() > 0.0001f)
                {
                    _velPx = toPlayer.Normalized() * 8f;
                    CreeperState = 1;
                    CreeperDashes++;
                }
            }
        }
        else
        {
            // State 1 lunge: straight 8 px/tick for Classic; Expert homes gently (9 px/tick).
            var player = Player ?? OwnerBoss.Player;
            if (player != null && GodotObject.IsInstanceValid(player) && !player.IsDead)
            {
                Vector3 dir = player.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
                if (dir.LengthSquared() > 0.0001f) dir = dir.Normalized(); else dir = Vector3.Forward;
                if (expert)
                    _velPx = (_velPx * 99f + dir * 9f) / 100f;
            }
            Vector3 toBrain = GlobalPosition - OwnerBoss!.GlobalPosition;
            if (toBrain.Length() > 700f * 0.03125f || _wasHit)
                CreeperState = 0;
            _wasHit = false;
        }

        GlobalPosition += _velPx * (0.03125f * 60f) * dt;
        Velocity = Vector3.Zero;
    }

    private bool MainSceneNetworkSafe()
    {
        var main = GetTree()?.CurrentScene as Main;
        return main?.Network?.IsClient != true;
    }

    /// <summary>Test/showcase hook: start a direct lunge toward the player.</summary>
    public void ForceCreeperDashForTest()
    {
        var player = Player ?? OwnerBoss?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 toPlayer = player.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
        if (toPlayer.LengthSquared() < 0.0001f) return;
        _velPx = toPlayer.Normalized() * 8f;
        CreeperState = 1;
        CreeperDashes++;
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        _wasHit = true;
    }

    public override void OnDeath()
    {
        OwnerBoss?.NotifyCreeperDied(this);
        base.OnDeath();
    }
}
