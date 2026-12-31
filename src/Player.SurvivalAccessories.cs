using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 defensive/survival accessories:
/// - Worm Scarf (3224): endurance += 0.17 (Player.UpdateEquips).
/// - Frozen Turtle Shell (1253) / Frozen Shield (3997): while life &lt;= 50% max,
///   AddBuff(62, 5) Ice Barrier; UpdateBuffs buff 62 grants endurance += 0.25 and
///   removes the buff above 50% life.
/// - Paladin's Shield (938) / Frozen Shield (3997) / Hero Shield (3998): hasPaladinShield
///   while life &gt; 25% max (team damage share handled by ShareDamageWithPaladinShield).
/// - Shiny Stone (3337): natural regen x1.1, Expert/Master penalty x0.75 instead of x0.5,
///   and the standing-still lifeRegen branch (IsConsideredStandingStill &amp;&amp; itemTime 0).
/// </summary>
public partial class Player
{
    public const string IceBarrierBuffId = "IceBarrier";
    public const float IceBarrierBuffDurationSeconds = 5f / 60f;
    public const float WormScarfEndurance = 0.17f;
    public const float IceBarrierEndurance = 0.25f;
    public const float ShinyStoneRegenMultiplier = 1.1f;
    /// <summary>Vanilla IsConsideredStandingStill: |velocity.X| and |velocity.Y| &lt; 0.05 px/tick.</summary>
    public const float ShinyStoneStandingStillVelocityThreshold =
        0.05f * PlayerMovementRules.PxPerTickToWorldPerSec; // 0.09375 world units/s
    /// <summary>Vanilla lifeRegenTime &gt;= 1800 base point steps: 300/600/900/1200/1500/1800 = 6.</summary>
    public const float ShinyStoneStandingStillBaseRegenPoints = 6f;

    private float _shinyStoneHealAccumulator;
    private float _shinyStoneRegenTime;
    private int _lastShinyStoneDamageSerial = -1;

    public bool HasIceBarrierAccessory => Equipment.HasAccessory("FrozenTurtleShell") ||
        Equipment.HasAccessory("FrozenShield");
    public bool HasShinyStone => Equipment.HasAccessory("ShinyStone");
    public bool HasPaladinShieldEffect => Equipment.HasAccessory("PaladinsShield") ||
        Equipment.HasAccessory("FrozenShield") || Equipment.HasAccessory("HeroShield");
    /// <summary>Vanilla Player.UpdateEquips noKnockback shields + Webbed buff 149.</summary>
    public bool HasNoKnockbackAccessory => Equipment.HasAccessory("CobaltShield") ||
        Equipment.HasAccessory("ObsidianShield") || Equipment.HasAccessory("PaladinsShield") ||
        Equipment.HasAccessory("FrozenShield") || Equipment.HasAccessory("HeroShield") ||
        Equipment.HasAccessory("AnkhShield") || Equipment.HasAccessory("RoyalGuardHarness") ||
        Equipment.HasAccessory("SilverShield") || Equipment.HasAccessory("RestorationShield");
    public bool NoKnockbackActive => HasNoKnockbackAccessory || Buffs.HasBuff("Webbed");
    public bool IceBarrierActive =>
        Buffs.HasBuff(IceBarrierBuffId) && Health <= EffectiveMaxHealth * 0.5f;
    public float EquipmentEndurance =>
        (Equipment.HasAccessory("WormScarf") ? WormScarfEndurance : 0f) +
        (IceBarrierActive ? IceBarrierEndurance : 0f);
    public float TotalEndurance =>
        Mathf.Clamp(Buffs.GetCombinedEffects().DamageReduction, 0f, 0.99f);
    public bool IsConsideredStandingStill =>
        Mathf.Abs(Velocity.X) < ShinyStoneStandingStillVelocityThreshold &&
        Mathf.Abs(Velocity.Y) < ShinyStoneStandingStillVelocityThreshold &&
        Mathf.Abs(Velocity.Z) < ShinyStoneStandingStillVelocityThreshold;
    public bool ShinyStoneStandingStillActive =>
        HasShinyStone && IsConsideredStandingStill && ItemTimeIsZero &&
        Enable && !IsDead && Health < EffectiveMaxHealth;
    public float ShinyStoneHealingPerSecond { get; private set; }
    public float ShinyStoneTotalHealed { get; private set; }

    private void TickSurvivalAccessories(float dt)
    {
        UpdateIceBarrierState();
        Buffs.SetExternalDamageReduction(EquipmentEndurance);
        UpdateShinyStoneRegen(dt);
    }

    private void UpdateIceBarrierState()
    {
        bool belowHalf = Health <= EffectiveMaxHealth * 0.5f;
        if (HasIceBarrierAccessory && belowHalf)
            Buffs.ApplyBuff(IceBarrierBuffId, IceBarrierBuffDurationSeconds, log: false);
        else if (!belowHalf && Buffs.HasBuff(IceBarrierBuffId))
            Buffs.RemoveBuff(IceBarrierBuffId);
        // If the accessory is removed while still <=50% life, the 5-tick buff
        // naturally expires (vanilla UpdateEquips no longer refreshes it).
    }

    private void UpdateShinyStoneRegen(float dt)
    {
        if (DamageTakenSerial != _lastShinyStoneDamageSerial)
        {
            _lastShinyStoneDamageSerial = DamageTakenSerial;
            _shinyStoneRegenTime = 0f;
            _shinyStoneHealAccumulator = 0f;
        }
        if (dt <= 0f || !ShinyStoneStandingStillActive)
        {
            _shinyStoneHealAccumulator = 0f;
            _shinyStoneRegenTime = 0f;
            ShinyStoneHealingPerSecond = 0f;
            return;
        }
        // Vanilla UpdateLifeRegen flag branch: lifeRegenTime jumps to 1800 (6 point steps),
        // then +1 base +4 flag per tick; after 3000 ticks num5 += (time-3000)/300 capped 30.
        if (_shinyStoneRegenTime < 1800f)
            _shinyStoneRegenTime = 1800f;
        _shinyStoneRegenTime += dt * 60f * (5f + (UsedAegisCrystal ? 0.2f : 0f));
        float extraPoints = Mathf.Clamp((_shinyStoneRegenTime - 3000f) / 300f, 0f, 30f);
        float regenPoints = ShinyStoneStandingStillBaseRegenPoints + extraPoints;
        // num5 = points * 1.25 (still) * 1.1 (shinyStone) * (maxLife/400*0.85+0.15);
        // lifeRegen += 4 (flag) and lifeRegenCount += 1 (flag), 120 count = 1 HP at 60 Hz.
        float maxLifeFactor = (float)EffectiveMaxHealth / 400f * 0.85f + 0.15f;
        int roundedPoints = Mathf.RoundToInt(
            regenPoints * 1.25f * ShinyStoneRegenMultiplier * maxLifeFactor);
        int countPerTick = roundedPoints + 5; // +4 flag lifeRegen, +1 flag extra count
        ShinyStoneHealingPerSecond = countPerTick * 0.5f;
        _shinyStoneHealAccumulator += ShinyStoneHealingPerSecond * dt;
        int heal = (int)_shinyStoneHealAccumulator;
        if (heal <= 0) return;
        _shinyStoneHealAccumulator -= heal;
        int before = Health;
        Health = Math.Min(EffectiveMaxHealth, Health + heal);
        ShinyStoneTotalHealed += Math.Max(0, Health - before);
    }

    /// <summary>Deterministic test hook: advance survival accessory timers by exact seconds.</summary>
    public void AdvanceSurvivalAccessoriesForTest(float seconds)
    {
        if (seconds <= 0f) return;
        TickSurvivalAccessories(seconds);
    }

    /// <summary>Test hook: run the per-frame Ice Barrier refresh and endurance sync immediately.</summary>
    public void RefreshIceBarrierStateForTest()
    {
        UpdateIceBarrierState();
        Buffs.SetExternalDamageReduction(EquipmentEndurance);
    }

    public void ResetShinyStoneStateForTest()
    {
        _shinyStoneHealAccumulator = 0f;
        _shinyStoneRegenTime = 0f;
        _lastShinyStoneDamageSerial = DamageTakenSerial;
        ShinyStoneHealingPerSecond = 0f;
        ShinyStoneTotalHealed = 0f;
    }
}
