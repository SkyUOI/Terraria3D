using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Don't Starve / Blood Moon broadswords:
/// - Slap Hand (Item 3258): useStyle 1, useTime/useAnimation 20, autoReuse, damage 55,
///   crit 15, knockBack 20, scale 1.1, UseSound Item1. On npc hit Player.cs 36642
///   requests ParticleOrchestraType.SlapHand, which in vanilla 1.4.6.2 only plays
///   SoundID.Item175 at the target center.
/// - Tentacle Spike (Item 5094): useStyle 1, useTurn false, useTime/useAnimation 21,
///   damage 20, knockBack 5.5, scale 1.2, no autoReuse, UseSound Item1. On the first
///   melee hit per swing Player.cs 36475 spawns Projectile 971 (ai0=1, ai1=target)
///   with the weapon damage/knockback, calls StatusNPC (buff 337 TentacleSpike for
///   540 ticks = 9s) and KillOldestJavelin max 5 per target. Projectile 971 deals no
///   impact damage; each attached spike contributes 3 DPS via DOTTally stacked
///   projectile DoT (1 true damage / 20 ticks) for 540 updates (9s).
/// - Ham Bat (Item 5096): useStyle 1, useTurn true, autoReuse, useTime/useAnimation 20,
///   damage 57, knockBack 6.5, scale 1.2, no crit, UseSound Item1. Player.cs 36612
///   scales hit damage by 1 + 0.05 * wellFedTier (WellFed1/2/3 = 1/2/3) before
///   Main.DamageVar. Killing an NPC while holding Ham Bat (Player.cs 16545) grants
///   buff 336 HeartyMeal for 420 ticks (7s), which adds lifeRegen +6/tick = 3 HP/s.
/// - Bat Bat (Item 5097): useStyle 1, useTurn false, useTime/useAnimation 40, damage 36,
///   knockBack 5.5, scale 1.15, no autoReuse, UseSound Item1. _batbatCanHeal is reset
///   at each use start (Player.cs 35904); the first melee hit while missing health
///   against a HittableForOnHitRewards target (not critter/immortal) heals 1 HP.
/// 3D mapping: all four use the existing single-target 3D melee sphere cast; item scale
/// (1.1/1.2/1.15) is not applied to the hitbox (same project-wide convention as classic
/// broadswords); useTurn=false is not separately modeled because aim is camera-based;
/// Tentacle Spike attaches at a fixed offset from the 3D target center toward the owner.
/// </summary>
public partial class Player
{
    public const string SlapHandItemId = "SlapHand";
    public const string TentacleSpikeItemId = "TentacleSpike";
    public const string HamBatItemId = "HamBat";
    public const string BatBatItemId = "BatBat";
    public const int TentacleSpikeMaxPerTarget = 5;
    public const float HeartyMealBuffSeconds = 420f / 60f;

    public int SlapHandHitsForTest { get; private set; }
    public int TentacleSpikesSpawnedForTest { get; private set; }
    public int HamBatKillsForTest { get; private set; }
    public int BatBatHealsForTest { get; private set; }
    public bool BatBatCanHealForTest => _batBatCanHeal;
    public bool TentacleSpikePendingForTest => _spawnTentacleSpikes;

    private bool _batBatCanHeal;
    private bool _spawnTentacleSpikes;

    public void ResetDontStarveMeleeWeaponsForTest()
    {
        SlapHandHitsForTest = 0;
        TentacleSpikesSpawnedForTest = 0;
        HamBatKillsForTest = 0;
        BatBatHealsForTest = 0;
        _batBatCanHeal = false;
        _spawnTentacleSpikes = false;
    }

    internal static bool IsDontStarveMeleeWeapon(string? itemId) =>
        itemId is SlapHandItemId or TentacleSpikeItemId or HamBatItemId or BatBatItemId;

    /// <summary>Vanilla Player.ItemCheck_OwnerOnlyCode ItemAnimationJustStarted flags.</summary>
    internal void BeginDontStarveMeleeWeaponSwing(string? itemId)
    {
        if (itemId == BatBatItemId)
            _batBatCanHeal = true;
        if (itemId == TentacleSpikeItemId)
            _spawnTentacleSpikes = true;
    }

    /// <summary>Vanilla Player.cs 36612 Ham Bat well-fed damage multiplier tier 0..3.</summary>
    public int HamBatFoodBuffTierForTest()
    {
        if (HasBuff("WellFed3")) return 3;
        if (HasBuff("WellFed2")) return 2;
        if (HasBuff("WellFed1")) return 1;
        return 0;
    }

    public float HamBatFoodBuffMultiplierForTest =>
        1f + 0.05f * HamBatFoodBuffTierForTest();

    public int HamBatDamageForTest(int damage) => ApplyHamBatFoodBuffDamage(damage);

    /// <summary>Vanilla: damage = (int)(damage * (1f + 0.05f * tier)) before DamageVar.</summary>
    internal int ApplyHamBatFoodBuffDamage(int damage) =>
        (int)(damage * (1f + 0.05f * HamBatFoodBuffTierForTest()));

    /// <summary>
    /// Generic melee hit hooks for the four Don't Starve / Blood Moon broadswords.
    /// Called after the melee hit's TakeDamage so lethal-hit Ham Bat and Bat Bat
    /// conditions observe the same post-damage state as vanilla Player.cs.
    /// </summary>
    internal void ApplyDontStarveMeleeWeaponHitEffects(string? itemId, Entity target, int damage)
    {
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        if (itemId == BatBatItemId)
        {
            TryBatBatLifeLeech(target);
            return;
        }
        if (itemId == TentacleSpikeItemId)
        {
            TrySpawnTentacleSpike(target, damage);
            return;
        }
        if (itemId == HamBatItemId)
        {
            if (target.IsDead)
            {
                HamBatKillsForTest++;
                ApplyBuff("HeartyMeal", HeartyMealBuffSeconds);
            }
            return;
        }
        if (itemId == SlapHandItemId)
        {
            SlapHandHitsForTest++;
            // Vanilla ParticleOrchestraType.SlapHand is a sound-only effect in 1.4.6.2.
            SoundManager.PlayLegacyNamedCue("Item_175",
                target.GlobalPosition + Vector3.Up * 0.6f);
        }
    }

    private static bool IsBatBatRewardTarget(Entity target) =>
        !target.Immortal && target is not entities.AmbientCritter;

    private void TryBatBatLifeLeech(Entity target)
    {
        if (!_batBatCanHeal || Health >= EffectiveMaxHealth || !IsBatBatRewardTarget(target))
            return;
        _batBatCanHeal = false;
        int before = Health;
        Health = Math.Min(EffectiveMaxHealth, Health + 1);
        if (Health > before)
            BatBatHealsForTest++;
    }

    private void TrySpawnTentacleSpike(Entity target, int damage)
    {
        if (!_spawnTentacleSpikes || _main == null || target.IsDead ||
            target.IsQueuedForDeletion())
            return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.6f;
        Vector3 playerCenter = GlobalPosition + Vector3.Up * 0.95f;
        Vector3 fromTargetToPlayer = playerCenter - targetCenter;
        if (fromTargetToPlayer.LengthSquared() < 0.0001f)
            fromTargetToPlayer = -AimDirection;
        if (fromTargetToPlayer.LengthSquared() < 0.0001f)
            fromTargetToPlayer = Vector3.Up;
        Vector3 attachOffset = fromTargetToPlayer.Normalized() * 0.55f + Vector3.Up * 0.05f;
        var spike = new TentacleSpikeProjectile
        {
            Name = "TentacleSpike971",
            OwnerPlayer = this,
            Target = target,
            SourceItemId = TentacleSpikeItemId,
            Damage = damage,
            Knockback = ApplySelectedPrefixKnockback(5.5f),
            AttachOffset = attachOffset,
        };
        _main.AddChild(spike);
        spike.GlobalPosition = targetCenter + attachOffset;
        TentacleSpikesSpawnedForTest++;
        _spawnTentacleSpikes = false;
    }
}
