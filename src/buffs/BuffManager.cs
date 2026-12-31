using System.Collections.Generic;
using Godot;

namespace Terraria3D.buffs;

/// <summary>An active buff instance on a player, with remaining duration.</summary>
public class ActiveBuff
{
    public string BuffId { get; set; } = "";
    public float RemainingTime { get; set; }

    public BuffData Data => BuffRegistry.Get(BuffId);
    public bool IsExpired => RemainingTime < 0f;
    public bool IsPermanent => RemainingTime == 0f;

    public ActiveBuff(string buffId, float duration)
    {
        BuffId = buffId;
        RemainingTime = duration;
    }
}

/// <summary>
/// Per-player buff manager. Tracks active buffs, ticks durations,
/// applies regeneration and damage-over-time, and computes combined
/// stat modifiers from all active buffs.
/// </summary>
public class BuffManager
{
    private readonly List<ActiveBuff> _buffs = [];
    private BuffEffect _cachedCombined = new();
    private bool _combinedDirty = true;
    private float _externalDamageReduction;
    private float _healthRegenAccumulator;
    private float _manaRegenAccumulator;
    private float _damageAccumulator;
    /// <summary>Vanilla UpdateLifeRegen honey +4 lifeRegen clamp before Honey's own +2: 2 HP/s.</summary>
    public const float HoneyNegativeRegenCancellationPerSec = 2f;

    /// <summary>Owner used for vanilla AddBuff buffImmune checks (Player.UpdateEquips flags).</summary>
    public Player? OwnerPlayer { get; set; }

    /// <summary>Read-only view of all active buffs.</summary>
    public IReadOnlyList<ActiveBuff> ActiveBuffs => _buffs;

    /// <summary>
    /// Process all active buffs for one frame: tick durations, expire
    /// elapsed buffs, apply regeneration and damage-over-time to the player.
    /// </summary>
    public void Process(double delta, Player player)
    {
        float dt = (float)delta;
        // Hunger, Electrified movement, Vampire sunlight and Wall of Flesh tongue state
        // are driven by vanilla buff/world-state mechanics before expiration/DOT handling.
        player.UpdateVanillaBuffMechanics(dt);
        var combined = GetCombinedEffects();
        player.Equipment.ApplyBuffEffects(combined);

        // Apply regeneration/damage-over-time using fractional accumulators. Truncating
        // each 60 Hz frame's rate*dt to int made 2 HP/s buffs (Regeneration, Poisoned)
        // and 2 mana/s (Mana Regeneration) deal/heal zero at normal frame rates.
        if (combined.HealthRegenPerSec != 0f)
        {
            _healthRegenAccumulator += combined.HealthRegenPerSec * dt;
            int whole = WholeUnits(ref _healthRegenAccumulator);
            if (whole != 0)
                player.Health = Mathf.Clamp(player.Health + whole, 0, player.EffectiveMaxHealth);
        }
        else
        {
            _healthRegenAccumulator = 0f;
        }

        if (combined.ManaRegenPerSec != 0f)
        {
            _manaRegenAccumulator += combined.ManaRegenPerSec * dt;
            int whole = WholeUnits(ref _manaRegenAccumulator);
            if (whole != 0)
                player.Mana = Mathf.Clamp(player.Mana + whole, 0, player.EffectiveMaxMana);
        }
        else
        {
            _manaRegenAccumulator = 0f;
        }

        float damagePerSec = combined.DamagePerSec;
        if (damagePerSec > 0f && HasBuff("Honey"))
            damagePerSec = Mathf.Max(0f, damagePerSec - HoneyNegativeRegenCancellationPerSec);
        if (damagePerSec > 0f)
        {
            _damageAccumulator += damagePerSec * dt;
            int whole = WholeUnits(ref _damageAccumulator);
            if (whole != 0)
                player.ApplyBuffDamage(whole);
        }
        else
        {
            _damageAccumulator = 0f;
        }

        // Tick durations and expire
        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            if (_buffs[i].IsPermanent) continue;

            _buffs[i].RemainingTime -= dt;
            if (_buffs[i].IsExpired)
            {
                var expired = _buffs[i];
                _buffs.RemoveAt(i);
                _combinedDirty = true;
                string? fallback = expired.Data.DowngradeTo;
                if (!string.IsNullOrEmpty(fallback) && BuffRegistry.Exists(fallback))
                {
                    var fallbackData = BuffRegistry.Get(fallback);
                    _buffs.Add(new ActiveBuff(fallback, fallbackData.DefaultDuration));
                    GD.Print($"[Buff] {expired.BuffId} downgraded to {fallback}");
                }
                else
                {
                    GD.Print($"[Buff] {expired.BuffId} expired");
                }
            }
        }
    }

    /// <summary>
    /// Extract whole units from a fractional accumulator, keeping the remainder so
    /// continuous per-second effects work at any frame delta (positive or negative).
    /// </summary>
    private static int WholeUnits(ref float accumulator)
    {
        int whole = accumulator >= 0f
            ? Mathf.FloorToInt(accumulator)
            : Mathf.CeilToInt(accumulator);
        if (whole == 0) return 0;
        accumulator -= whole;
        return whole;
    }

    /// <summary>
    /// Apply or refresh a buff. If a buff with the same Group is already
    /// active, the old one is replaced. If the same buff ID is already
    /// active, its duration is refreshed (or extended).
    /// </summary>
    public void ApplyBuff(string buffId, float? customDuration = null, bool log = true)
    {
        if (!BuffRegistry.Exists(buffId)) return;
        if (OwnerPlayer != null && Godot.GodotObject.IsInstanceValid(OwnerPlayer) &&
            OwnerPlayer.IsImmuneToBuff(buffId))
            return;

        var data = BuffRegistry.Get(buffId);
        float duration = customDuration ?? data.DefaultDuration;

        // Same-group replacement
        if (!string.IsNullOrEmpty(data.Group))
        {
            for (int i = _buffs.Count - 1; i >= 0; i--)
            {
                if (BuffRegistry.Exists(_buffs[i].BuffId) && BuffRegistry.Get(_buffs[i].BuffId).Group == data.Group)
                {
                    _buffs.RemoveAt(i);
                    _combinedDirty = true;
                }
            }
        }

        // Refresh existing same-ID buff
        ActiveBuff? existing = null;
        for (int i = 0; i < _buffs.Count; i++)
        {
            if (_buffs[i].BuffId == buffId)
            {
                existing = _buffs[i];
                break;
            }
        }
        if (existing != null)
        {
            existing.RemainingTime = Mathf.Max(existing.RemainingTime, duration);
            if (log) GD.Print($"[Buff] Refreshed {buffId} to {existing.RemainingTime}s");
            return;
        }

        _buffs.Add(new ActiveBuff(buffId, duration));
        _combinedDirty = true;
        if (log) GD.Print($"[Buff] Applied {buffId} for {duration}s");
    }

    /// <summary>Remove a buff by ID (e.g., right-click cancel, equipment unequip).</summary>
    public void RemoveBuff(string buffId)
    {
        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            if (_buffs[i].BuffId == buffId)
            {
                _buffs.RemoveAt(i);
                _combinedDirty = true;
            }
        }
    }

    /// <summary>Check if a buff is currently active.</summary>
    public bool HasBuff(string buffId)
    {
        for (int i = 0; i < _buffs.Count; i++)
            if (_buffs[i].BuffId == buffId) return true;
        return false;
    }

    /// <summary>Remaining duration for a buff (-1 if absent; float.PositiveInfinity if permanent).</summary>
    public float GetRemainingTime(string buffId)
    {
        for (int i = 0; i < _buffs.Count; i++)
        {
            if (_buffs[i].BuffId == buffId)
            {
                var buff = _buffs[i];
                return buff.IsPermanent ? float.PositiveInfinity : buff.RemainingTime;
            }
        }
        return -1f;
    }

    /// <summary>
    /// Vanilla Player.UpdateEquips/UpdateBuffs passive equipment endurance (Worm Scarf 0.17,
    /// Ice Barrier buff 62 0.25) feeds the same single endurance value as Endurance buff 114.
    /// Kept separate from active buff list so no hidden HUD buff is created.
    /// </summary>
    public void SetExternalDamageReduction(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, 0.99f);
        if (Mathf.IsEqualApprox(_externalDamageReduction, clamped)) return;
        _externalDamageReduction = clamped;
        _combinedDirty = true;
    }

    public float ExternalDamageReduction => _externalDamageReduction;

    /// <summary>
    /// Compute the combined stat effects from all active buffs.
    /// Buffs stack additively using <see cref="BuffEffect.operator+"/>.
    /// </summary>
    public BuffEffect GetCombinedEffects()
    {
        if (!_combinedDirty) return _cachedCombined;
        BuffEffect total = new();
        for (int i = 0; i < _buffs.Count; i++)
        {
            var effects = _buffs[i].Data.Effects;
            if (effects != null)
                total += effects;
        }
        if (_externalDamageReduction > 0f)
            total += new BuffEffect(DamageReduction: _externalDamageReduction);
        _cachedCombined = total;
        _combinedDirty = false;
        return total;
    }

    /// <summary>Remove all active buffs (e.g., on death).</summary>
    public void ClearAll()
    {
        if (_buffs.Count > 0)
        {
            _buffs.Clear();
            _combinedDirty = true;
        }
    }

    /// <summary>Get active buff IDs and their remaining times for serialization.</summary>
    public List<(string Id, float Time)> GetSerializableState()
    {
        var state = new List<(string, float)>();
        foreach (var b in _buffs)
            state.Add((b.BuffId, b.RemainingTime));
        return state;
    }

    /// <summary>Restore buffs from serialized state.</summary>
    public void RestoreFromState(List<(string Id, float Time)> state)
    {
        _buffs.Clear();
        foreach (var (id, time) in state)
        {
            if (BuffRegistry.Exists(id))
                _buffs.Add(new ActiveBuff(id, time));
        }
        _combinedDirty = true;
    }
}
