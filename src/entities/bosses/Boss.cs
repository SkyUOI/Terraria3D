using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>One phase in a boss fight.</summary>
public record BossPhase(
    string Name,
    float HealthThreshold,  // fraction of max HP (0..1) at which this phase activates
    float MoveSpeedMultiplier,
    int ContactDamageMultiplier
);

/// <summary>
/// Boss base class. Adds multi-phase AI and boss-specific UI hooks.
/// Bosses are spawned via summoning items, not the regular spawn system.
/// </summary>
public partial class Boss : Entity
{
    /// <summary>Boss phases. Set programmatically or via JSON data.</summary>
    public BossPhase[] Phases { get; set; } = [];

    /// <summary>Index into Phases for the currently active phase.</summary>
    public int CurrentPhaseIndex { get; protected set; }

    /// <summary>Current active phase data (read-only).</summary>
    public BossPhase CurrentPhase => Phases[CurrentPhaseIndex];

    /// <summary>Emitted when the boss changes phase.</summary>
    [Signal]
    public delegate void PhaseChangedEventHandler(int newPhaseIndex, string phaseName);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("boss");

        // Sort phases by threshold descending so we match highest threshold first
        System.Array.Sort(Phases, (a, b) => b.HealthThreshold.CompareTo(a.HealthThreshold));
        UpdatePhaseVisuals(0);

        GD.Print($"[Boss] {TypeId} spawned with {Phases.Length} phases");
    }

    private float _specialTimer;
    private float _dashTimer;
    private Vector3 _dashVelocity;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!IsDead && Player != null && GodotObject.IsInstanceValid(Player))
            ProcessBossSpecialBehavior(dt);

        base._PhysicsProcess(delta);
        if (IsDead) return;

        CheckPhaseTransition();
    }

    private void ProcessBossSpecialBehavior(float dt)
    {
        _specialTimer += dt;

        if (TypeId == "EyeOfCthulhu")
        {
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
                return;
            }

            // Hover & track player altitude gently
            float desiredY = Player.GlobalPosition.Y + (CurrentPhaseIndex == 0 ? 4.0f : 2.2f);
            float dy = desiredY - GlobalPosition.Y;
            Velocity = new Vector3(Velocity.X, Mathf.Clamp(dy * 2.4f, -4f, 4f), Velocity.Z);

            if (CurrentPhaseIndex == 0 && _specialTimer >= 5.5f)
            {
                _specialTimer = 0f;
                var main = GetTree()?.CurrentScene as Main;
                main?.SpawnManager?.SpawnMinion("DemonEye", GlobalPosition + Vector3.Down * 0.8f);
            }
            else if (CurrentPhaseIndex >= 1 && _specialTimer >= 2.6f)
            {
                // Phase 2 enraged lunge dash toward player!
                _specialTimer = 0f;
                _dashTimer = 0.55f;
                Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.6f - GlobalPosition).Normalized();
                _dashVelocity = dir * (MoveSpeed * 2.4f);
            }
        }
        else if (TypeId == "KingSlime")
        {
            // Classic King Slime high jump toward player every 2.8 seconds
            if (IsOnFloor() && _specialTimer >= 2.8f)
            {
                _specialTimer = 0f;
                Vector3 toPlayer = (Player.GlobalPosition - GlobalPosition);
                toPlayer.Y = 0;
                if (toPlayer.LengthSquared() > 0.01f)
                    toPlayer = toPlayer.Normalized();
                Velocity = toPlayer * (MoveSpeed * 1.9f) + Vector3.Up * 9.5f;
            }
        }
        else if (TypeId == "Skeletron")
        {
            float desiredY = Player.GlobalPosition.Y + (CurrentPhaseIndex == 0 ? 4.2f : 1.6f);
            float dy = desiredY - GlobalPosition.Y;
            Velocity = new Vector3(Velocity.X, Mathf.Clamp(dy * 2.6f, -5f, 5f), Velocity.Z);
            if (CurrentPhaseIndex >= 1)
            {
                // Phase 2 iconic spinning skull rotation + fast rush!
                var model = GetNodeOrNull<Node3D>("Model");
                if (model != null) model.RotateZ(dt * 9.0f);
            }
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (TypeId == "KingSlime" && !IsDead && GD.Randf() < 0.35f)
        {
            var main = GetTree()?.CurrentScene as Main;
            main?.SpawnManager?.SpawnMinion("BlueSlime", GlobalPosition + new Vector3((float)GD.RandRange(-1.5, 1.5), 0.8f, (float)GD.RandRange(-1.5, 1.5)));
        }
    }

    private void CheckPhaseTransition()
    {
        if (Health == null || Phases.Length == 0) return;

        float hpFraction = (float)Health.CurrentHealth / Health.MaxHealth;

        for (int i = CurrentPhaseIndex + 1; i < Phases.Length; i++)
        {
            if (hpFraction <= Phases[i].HealthThreshold)
            {
                CurrentPhaseIndex = i;
                OnPhaseChanged(i);
                EmitSignal(SignalName.PhaseChanged, i, Phases[i].Name);
                break;
            }
        }
    }

    /// <summary>Called when the boss enters a new phase. Override for custom logic.</summary>
    protected virtual void OnPhaseChanged(int phaseIndex)
    {
        var phase = Phases[phaseIndex];
        MoveSpeed *= phase.MoveSpeedMultiplier;
        ContactDamage *= phase.ContactDamageMultiplier;
        UpdatePhaseVisuals(phaseIndex);

        GD.Print($"[Boss] {TypeId} entered phase {phaseIndex}: {phase.Name}");
    }

    private void UpdatePhaseVisuals(int phaseIndex)
    {
        var p1 = FindChild("Phase1", true, false) as Node3D;
        var p2 = FindChild("Phase2", true, false) as Node3D;
        if (p1 != null && p2 != null)
        {
            p1.Visible = phaseIndex == 0;
            p2.Visible = phaseIndex >= 1;
        }
    }

    public override void OnDeath()
    {
        GD.Print($"[Boss] {TypeId} defeated!");
        var main = GetTree()?.CurrentScene as Main;
        main?.Persistence?.MarkBossDefeated(TypeId);
        if (TypeId == "WallOfFlesh")
        {
            if (main?.Persistence != null) main.Persistence.IsHardmode = true;
            achievements.AchievementManager.Unlock("STILL_HUNGRY");
            GD.Print("[World] The ancient spirits of light and dark have been released! (Hardmode unlocked)");
        }
        else if (TypeId == "MoonLord")
        {
            achievements.AchievementManager.Unlock("CHAMPION_OF_TERRARIA");
            GD.Print("[World] Champion of Terraria! Moon Lord defeated!");
        }
        base.OnDeath();
    }
}
