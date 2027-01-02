using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.components;

/// <summary>
/// Reusable health container attached to any <see cref="IDamageable"/> entity.
/// Handles damage intake, invincibility frames, and death signalling.
/// Add as a child Node to any entity that needs health.
/// </summary>
public partial class HealthComponent : Node
{
    /// <summary>Duration in seconds the entity is invulnerable after taking damage.</summary>
    public const float InvincibilityDuration = 0.66f;

    [Export]
    public int MaxHealth { get; set; } = 100;

    [Export]
    public int Defense { get; set; } = 0;

    [Export]
    public float KnockbackResistance { get; set; } = 0f;

    /// <summary>Flat defense reduction from debuffs such as Ichor (NPC defense -15).</summary>
    public int DefensePenalty { get; set; }

    /// <summary>Current health. Starts at MaxHealth on _Ready.</summary>
    public int CurrentHealth { get; set; }

    /// <summary>
    /// Post-defense damage computed by the most recent TakeDamage/TakeImmortalHit call.
    /// Needed because some bosses (Moon Lord core death sequence) reset CurrentHealth
    /// inside their Damaged handler, so deriving dealt damage from HP difference is wrong.
    /// </summary>
    public int LastDamageTaken { get; private set; }

    /// <summary>True while the entity cannot take damage.</summary>
    public bool IsInvincible { get; private set; }

    /// <summary>True after CurrentHealth reaches 0.</summary>
    public bool IsDead { get; private set; }

    private float _invincibilityTimer;

    /// <summary>Emitted when the entity dies. Connect in the editor or code.</summary>
    [Signal]
    public delegate void DiedEventHandler();

    /// <summary>Emitted when the entity takes damage (after invincibility check).</summary>
    [Signal]
    public delegate void DamagedEventHandler(int damage, Vector3 knockbackDir, float knockbackForce);

    public override void _Ready()
    {
        base._Ready();
        CurrentHealth = MaxHealth;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (IsInvincible)
        {
            _invincibilityTimer -= (float)delta;
            if (_invincibilityTimer <= 0f)
            {
                IsInvincible = false;
                _invincibilityTimer = 0f;
            }
        }
    }

    /// <summary>
    /// Apply damage with knockback. Respects invincibility frames and vanilla NPC defense.
    /// Critical strikes are applied after defense; weapon hits may optionally roll the
    /// vanilla Main.DamageVar ±15% variance before defense.
    /// Returns true if damage was actually applied.
    /// </summary>
    public bool TakeDamage(int amount, DamageType type, Vector3 knockbackDir, float knockbackForce,
        bool respectInvincibility = true, bool crit = false, bool rollDamageVariance = false,
        float attackerLuck = 0f, int armorPenetration = 0, float invincibilitySeconds = -1f,
        float damageTakenMultiplier = 1f)
    {
        LastDamageTaken = 0;
        if (IsDead || (respectInvincibility && IsInvincible))
            return false;

        var owner = GetParent();
        if (owner is Entity entity)
        {
            // Vanilla Guide to Critter Companionship: player melee/ranged/magic hits do
            // nothing to critters while an active book is carried; Summon (minions/sentries)
            // and non-player Contact/trap damage remain allowed.
            if (Player.BlocksPlayerCritterDamage(entity, type))
                return false;
            amount = modding.hooks.HookManager.FireWithReturn<int>(
                "ModifyEntityDamage", entity, amount, type, amount);
        }

        if (rollDamageVariance && amount > 0)
            amount = DamageVariance.Roll(amount, attackerLuck);

        int totalArmorPenetration = armorPenetration + Mathf.Max(0, DefensePenalty);
        int actualDamage = DamageCalculator.CalculateNpcHit(
            amount, Mathf.Max(0, Defense), crit, totalArmorPenetration);
        if (damageTakenMultiplier > 1f)
            actualDamage = System.Math.Max(1,
                (int)((float)actualDamage * damageTakenMultiplier));
        LastDamageTaken = actualDamage;
        float actualKnockback = DamageCalculator.Knockback(knockbackForce, KnockbackResistance);

        CurrentHealth = Mathf.Max(0, CurrentHealth - actualDamage);
        if (respectInvincibility)
        {
            IsInvincible = true;
            _invincibilityTimer = invincibilitySeconds >= 0f
                ? invincibilitySeconds
                : InvincibilityDuration;
        }

        EmitSignal(SignalName.Damaged, actualDamage, knockbackDir, actualKnockback);

        if (CurrentHealth <= 0)
        {
            IsDead = true;
            EmitSignal(SignalName.Died);
        }

        return true;
    }

    /// <summary>
    /// Vanilla NPC 488 Training Dummy StrikeNPC: calculate damage, respect invincibility
    /// frames and emit the Damaged signal, but never reduce CurrentHealth or die.
    /// </summary>
    public bool TakeImmortalHit(int amount, DamageType type, Vector3 knockbackDir, float knockbackForce,
        bool respectInvincibility, out int actualDamage, out float actualKnockback,
        bool crit = false, bool rollDamageVariance = false, float attackerLuck = 0f, int armorPenetration = 0)
    {
        LastDamageTaken = 0;
        actualDamage = 0;
        actualKnockback = 0f;
        if (IsDead || (respectInvincibility && IsInvincible)) return false;

        var owner = GetParent();
        if (owner is Entity entity)
            amount = modding.hooks.HookManager.FireWithReturn<int>(
                "ModifyEntityDamage", entity, amount, type, amount);

        if (rollDamageVariance && amount > 0)
            amount = DamageVariance.Roll(amount, attackerLuck);
        int totalArmorPenetration = armorPenetration + Mathf.Max(0, DefensePenalty);
        actualDamage = DamageCalculator.CalculateNpcHit(
            amount, Mathf.Max(0, Defense), crit, totalArmorPenetration);
        LastDamageTaken = actualDamage;
        actualKnockback = DamageCalculator.Knockback(knockbackForce, KnockbackResistance);
        if (respectInvincibility)
        {
            IsInvincible = true;
            _invincibilityTimer = InvincibilityDuration;
        }
        EmitSignal(SignalName.Damaged, actualDamage, knockbackDir, actualKnockback);
        return true;
    }

    /// <summary>Heal by the given amount, clamped to MaxHealth.</summary>
    public void Heal(int amount)
    {
        if (IsDead) return;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
    }

    /// <summary>Direct damage-over-time hit ignoring defense, knockback and invincibility frames.</summary>
    public void ApplyTrueDamage(int amount)
    {
        if (IsDead || amount <= 0) return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        if (CurrentHealth <= 0)
        {
            IsDead = true;
            EmitSignal(SignalName.Died);
        }
    }

    /// <summary>Restore a dead entity to life (vanilla NPC.checkDead scripted sequences such as
    /// Eternia Crystal AI_105 loss transition that set life = lifeMax and return).</summary>
    public void Revive(int health)
    {
        IsDead = false;
        CurrentHealth = Mathf.Clamp(health, 1, Mathf.Max(1, MaxHealth));
    }

    /// <summary>Force death (used by scripted vanilla death sequences such as Moon Lord).</summary>
    public void Kill()
    {
        if (IsDead) return;
        CurrentHealth = 0;
        IsDead = true;
        EmitSignal(SignalName.Died);
    }
}
