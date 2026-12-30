using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Queen Slime's three royal slime minions (vanilla NPC 658/659/660):
/// - Crystal Slime (NPC 658): blue slime that spits QueenSlimeMinionBlueSpike (projectile 920).
/// - Bouncy Slime (NPC 659): pink slime that lobs QueenSlimeMinionPinkBall (projectile 921).
/// - Heavenly Slime (NPC 660): winged purple slime that flies at the player.
/// </summary>
public partial class QueenSlimeMinion : Entity
{
    public Boss? OwnerBoss { get; set; }
    /// <summary>"Crystal", "Bouncy" or "Heavenly".</summary>
    public string MinionKind { get; set; } = "Crystal";
    public float ShootCooldown { get; private set; }
    public int ShotsFired { get; private set; }

    private float _hopTimer;
    private float _clock;
    private float _verticalVelocity;
    private bool _initialized;
    private enemies.EnemyModel3D? _model3d;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new HealthComponent { Name = "Health", MaxHealth = 150, Defense = 35 };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("boss_minion");
        ApplyDifficultyScaledStats();
        _clock = (float)GD.RandRange(0.0, Mathf.Tau);
        ShootCooldown = (float)GD.RandRange(0.35, 0.9);
        _model3d = enemies.EnemyModel3D.TryAttach(this);
    }

    private void ApplyDifficultyScaledStats()
    {
        if (Health == null) return;
        string diff = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        float lifeMult = diff switch
        {
            "Expert" => 2f * 0.75f,
            "Master" or "Legendary" => 3f * 0.75f * 0.85f,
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
        int baseMax = Health.MaxHealth;
        Health.MaxHealth = System.Math.Max(1, (int)System.Math.Round(baseMax * lifeMult));
        Health.CurrentHealth = Health.MaxHealth;
        ContactDamage = System.Math.Max(1, (int)System.Math.Round(ContactDamage * damageMult));
    }

    private bool IsExpertOrMaster()
    {
        string diff = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        return diff is "Expert" or "Master" or "Legendary";
    }

    private int VanillaMinionProjectileDamage(int classic, int expert, int master)
    {
        string diff = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        return diff switch
        {
            "Expert" => expert * 2,
            "Master" or "Legendary" => master * 3,
            "Journey" => System.Math.Max(1, (int)System.Math.Round(classic * 0.5f)),
            _ => classic,
        };
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        float dt = (float)delta;
        _model3d?.Update(dt);
        _clock += dt;
        if (ShootCooldown > 0f) ShootCooldown -= dt;

        if (!_initialized)
        {
            _initialized = true;
            // Keep a stable flight/ground reference near the player's feet.
            GlobalPosition = new Vector3(GlobalPosition.X, Player.GlobalPosition.Y + 0.55f, GlobalPosition.Z);
        }

        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        if (MinionKind == "Heavenly")
        {
            float phase = (float)(GetInstanceId() % 1000) * 0.017f;
            Vector3 orbit = new Vector3(
                Mathf.Sin(_clock * 1.25f + phase) * 2.9f,
                1.3f + Mathf.Sin(_clock * 2.3f + phase) * 0.4f,
                Mathf.Cos(_clock * 1.05f + phase) * 2.9f);
            Vector3 target = Player.GlobalPosition + orbit;
            Vector3 to = target - GlobalPosition;
            Velocity = to.LengthSquared() > 0.0001f
                ? to.Normalized() * Mathf.Min(MoveSpeed, to.Length() * 2.2f)
                : Vector3.Zero;
            GlobalPosition += Velocity * dt;
            return;
        }

        // Ground slime hop cycle (Crystal / Bouncy).
        float groundY = Player.GlobalPosition.Y + 0.45f;
        bool grounded = GlobalPosition.Y <= groundY + 0.035f && _verticalVelocity <= 0f;
        if (grounded)
        {
            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
            _verticalVelocity = 0f;
            _hopTimer += dt;
            float interval = MinionKind == "Bouncy" ? 0.55f : 0.8f;
            if (_hopTimer >= interval)
            {
                _hopTimer = 0f;
                Vector3 flat = Player.GlobalPosition - GlobalPosition;
                flat.Y = 0f;
                flat = flat.LengthSquared() > 0.001f ? flat.Normalized() : Vector3.Forward;
                float hopHeight = MinionKind == "Bouncy" ? 8.4f : 6.4f;
                float horizontal = MinionKind == "Bouncy" ? 5.8f : 4.6f;
                _verticalVelocity = hopHeight;
                Velocity = new Vector3(flat.X * horizontal, 0f, flat.Z * horizontal);
            }
            else
            {
                Velocity = new Vector3(Velocity.X * Mathf.Exp(-6f * dt), 0f, Velocity.Z * Mathf.Exp(-6f * dt));
            }
        }
        else
        {
            _verticalVelocity -= 19f * dt;
        }

        Velocity = new Vector3(Velocity.X, _verticalVelocity, Velocity.Z);
        GlobalPosition += Velocity * dt;

        if (MinionKind is "Crystal" or "Bouncy" && ShootCooldown <= 0f && GlobalPosition.DistanceTo(playerCenter) < 22f)
        {
            FireProjectile();
        }
    }

    private void FireProjectile()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.25f;
        Vector3 aim = Player!.GlobalPosition + Vector3.Up * 0.85f - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        float distance = aim.Length();
        Vector3 dir = aim.Normalized();

        if (MinionKind == "Crystal")
        {
            bool expert = IsExpertOrMaster();
            int crystalCount = 0;
            foreach (var node in GetTree().GetNodesInGroup("boss_minion"))
                if (node is QueenSlimeMinion other && GodotObject.IsInstanceValid(other) && other.MinionKind == "Crystal") crystalCount++;
            bool triple = expert && crystalCount < 5;
            int spikeCount = triple ? 3 : 1;
            int damage = VanillaMinionProjectileDamage(15, 17, 20);
            float speed = distance > 14f ? 11.5f : distance > 10f ? 9.5f : 7.5f;
            Vector3 right = Vector3.Up.Cross(dir).Normalized();
            if (right.LengthSquared() < 0.001f) right = Vector3.Right;
            for (int i = 0; i < spikeCount; i++)
            {
                float offset = spikeCount == 1 ? 0f : (i - 1) * 0.16f;
                Vector3 shotDir = dir.Rotated(Vector3.Up, offset);
                if (i == 1 && spikeCount == 3) shotDir = (dir * speed + right * 2.2f).Normalized();
                if (i == 2 && spikeCount == 3) shotDir = (dir * speed - right * 2.2f).Normalized();
                main.SpawnManager.SpawnHostileProjectile(origin, shotDir * speed, new Color(0.3f, 0.62f, 1f),
                    damage, 0.28f, 4f, Player, "Projectile_920", 3, 0.04f, 10f);
            }
            ShootCooldown = triple ? 0.55f : 0.9f;
            ShotsFired += spikeCount;
        }
        else
        {
            int damage = VanillaMinionProjectileDamage(15, 17, 20);
            float speed = distance > 14f ? 11f : 8.5f;
            Vector3 arc = (dir + Vector3.Up * 0.12f).Normalized();
            main.SpawnManager.SpawnHostileProjectile(origin, arc * speed, new Color(1f, 0.35f, 0.86f),
                damage, 0.32f, 4f, Player, "Projectile_921", 1, 0.04f, 8f);
            ShootCooldown = IsExpertOrMaster() ? 0.5f : 0.67f;
            ShotsFired++;
        }
    }
}
