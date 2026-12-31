using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding.hooks;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 accessory follow-ups:
/// - Snake Band / Ouroboros Ring / Druidic Serpent Cloak repeat whip swing
///   (Player.Update_SnakeBand + ItemCheck_Shoot bonus strike).
/// - Philosopher's Stone / Charm of Myths / Catalyst Band pStone potion-sickness reduction
///   and AdjustRemainingPotionSickness.
/// - Catalyst Band catalystBand affliction acceleration is applied by Entity hits.
/// </summary>
public partial class Player
{
    public const float PhilosopherStoneDurationMultiplier = 0.75f;
    public const float SnakeBandWhipResetSeconds = 120f / 60f;
    public const float SnakeBandExtraDamageMultiplier = 0.3f;
    public const int SnakeBandExtraDamageMinimum = 3;
    public const float SnakeBandExtraKnockbackMultiplier = 0.25f;

    private int _snakeBandWhipSwings = -1;
    private float _snakeBandResetTimer;
    private bool _lastPhilosophersStoneActive;

    public int SnakeBandExtraSwings { get; private set; }
    public int SnakeBandExtraHits { get; private set; }
    public int SnakeBandExtraHitsLastSwing { get; private set; }
    public int SnakeBandLastExtraDamage { get; private set; }
    public float SnakeBandLastExtraKnockback { get; private set; }
    public string SnakeBandLastExtraItemId { get; private set; } = string.Empty;
    public int SnakeBandWhipSwings => _snakeBandWhipSwings;
    public int PotionSicknessAdjustments { get; private set; }
    public bool HasPhilosopherStoneEffect => Equipment.HasPhilosopherStoneEffect;
    public bool HasCatalystBandEffect => Equipment.HasCatalystBand;
    public bool HasSnakeBandEffect => Equipment.HasSnakeBand;
    public int MaxTagEffects => Equipment.MaxTagEffects;
    public float TagEffectDurationMultiplier => Equipment.TagEffectDurationMultiplier;

    public void ResetSnakeBandStateForTest()
    {
        _snakeBandWhipSwings = -1;
        _snakeBandResetTimer = 0f;
        SnakeBandExtraSwings = 0;
        SnakeBandExtraHits = 0;
        SnakeBandExtraHitsLastSwing = 0;
        SnakeBandLastExtraDamage = 0;
        SnakeBandLastExtraKnockback = 0f;
        SnakeBandLastExtraItemId = string.Empty;
    }

    public void AdvanceSnakeBandResetForTest(float seconds)
    {
        if (seconds <= 0f) return;
        TickSnakeBandReset(seconds);
    }

    /// <summary>Deterministic test hook: advance BuffManager by an exact duration.</summary>
    public void ProcessBuffsForTest(float seconds) =>
        Buffs.Process(Math.Max(0f, seconds), this);

    private void TickAccessoryFollowupEffects(float dt)
    {
        bool pStone = Equipment.HasPhilosopherStoneEffect;
        if (pStone != _lastPhilosophersStoneActive)
        {
            _lastPhilosophersStoneActive = pStone;
            AdjustRemainingPotionSickness(pStone);
        }
        TickSnakeBandReset(dt);
    }

    private void TickSnakeBandReset(float dt)
    {
        if (_snakeBandResetTimer <= 0f) return;
        _snakeBandResetTimer = Mathf.Max(0f, _snakeBandResetTimer - Mathf.Max(0f, dt));
        if (_snakeBandResetTimer <= 0f)
            _snakeBandWhipSwings = -1;
    }

    private void AdjustRemainingPotionSickness(bool pStoneActive)
    {
        if (!HasBuff("PotionSickness")) return;
        float remaining = GetBuffRemainingTime("PotionSickness");
        if (remaining <= 0f || float.IsInfinity(remaining)) return;
        float adjusted = pStoneActive
            ? remaining * PhilosopherStoneDurationMultiplier
            : remaining / PhilosopherStoneDurationMultiplier;
        foreach (var buff in Buffs.ActiveBuffs)
        {
            if (buff.BuffId != "PotionSickness") continue;
            buff.RemainingTime = adjusted;
            PotionSicknessAdjustments++;
            break;
        }
    }

    private bool TryBeginSnakeBandExtraWhipSwing(out string extraItemId, out ItemStack extraStack)
    {
        extraItemId = string.Empty;
        extraStack = ItemStack.Empty;
        if (!Equipment.HasSnakeBand) return false;
        _snakeBandResetTimer = SnakeBandWhipResetSeconds;
        _snakeBandWhipSwings++;
        if (_snakeBandWhipSwings % 3 != 0) return false;
        var current = Inventory.SelectedItem;
        if (current == null || string.IsNullOrEmpty(current.ItemId) || current.IsEmpty)
            return false;
        extraItemId = current.ItemId!;
        extraStack = current;
        // Vanilla ItemCheck: only with more than one tag effect slot does the extra
        // swing search inventory slots after selectedItem for the next whip.
        if (Equipment.MaxTagEffects <= 1) return true;
        for (int k = Inventory.SelectedIndex + 1; k < Inventory.Main.Length; k++)
        {
            var slot = Inventory.Main[k];
            if (slot == null || slot.IsEmpty || string.IsNullOrEmpty(slot.ItemId)) continue;
            if (!slot.ItemId!.EndsWith("Whip", StringComparison.Ordinal)) continue;
            extraItemId = slot.ItemId!;
            extraStack = slot;
            break;
        }
        return true;
    }

    private void ExecuteSnakeBandExtraWhipSwing(string extraItemId, ItemStack extraStack)
    {
        if (_camera3D == null || string.IsNullOrEmpty(extraItemId) ||
            !ItemRegistry.Exists(extraItemId))
            return;
        var extraType = ItemRegistry.Get(extraItemId);
        var extraPrefix = ItemPrefix.Get(extraStack.PrefixId);
        int extraBaseDamage = ItemPrefix.ApplyWeaponDamage(extraType.Damage, extraStack.PrefixId);
        int extraDamage = Math.Max(SnakeBandExtraDamageMinimum,
            (int)(ComputeSummonDamage(extraBaseDamage) * SnakeBandExtraDamageMultiplier));
        float extraKnockback = (extraType.KnockBack ?? 5f) *
            (extraPrefix?.KnockbackMult ?? 1f) * SnakeBandExtraKnockbackMultiplier;
        int extraArmorPenetration = (extraPrefix?.ArmorPenetration ?? 0) +
            Equipment.AccessoryArmorPenetration;
        float range = 4.2f * WhipRangeMultiplier;
        var spaceState = GetWorld3D().DirectSpaceState;
        var origin = _camera3D.GlobalPosition;
        var sphere = new SphereShape3D { Radius = 1.0f };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = sphere,
            Transform = new Transform3D(Basis.Identity, origin - _camera3D.GlobalBasis.Z * range),
            CollisionMask = 1,
        };
        var results = spaceState.IntersectShape(query);
        var hitIds = new HashSet<ulong>();
        int hits = 0;
        var tagInfo = GetWhipTagInfo(extraItemId);
        foreach (var result in results)
        {
            var collider = result["collider"].As<Node>();
            if (collider is entities.npcs.Npc ||
                collider is not IDamageable target || target == this || target.IsDead)
                continue;
            if (!hitIds.Add(collider.GetInstanceId())) continue;
            Vector3 knockbackDir = (target.GlobalPosition - GlobalPosition).Normalized();
            int appliedExtraDamage = extraDamage;
            if (target is Entity flaskTarget)
                appliedExtraDamage = ApplyFlaskImbueToEntity(flaskTarget, appliedExtraDamage, true);
            collider.SetMeta("whip_tagged", true);
            collider.SetMeta("whip_tag_bonus", tagInfo.Damage);
            collider.SetMeta("whip_tag_crit", tagInfo.CritChance);
            collider.SetMeta("whip_tag_item", extraItemId);
            collider.SetMeta("whip_tag_expire",
                Time.GetTicksMsec() * 0.001 +
                tagInfo.DurationSeconds * Equipment.TagEffectDurationMultiplier);
            WhipTagsAppliedTotal++;
            hits++;
            if (extraItemId == "ScytheWhip")
            {
                collider.SetMeta("scythe_whip_tagged", true);
                if (BuffRegistry.Exists("ScytheWhip"))
                    ApplyBuff("ScytheWhip", 3f);
            }
            if (target is Entity whipVictim)
            {
                whipVictim.ReceiveDamage(appliedExtraDamage, knockbackDir, extraKnockback,
                    DamageType.Summon, playerAttack: true, respectInvincibility: false,
                    crit: false, rollDamageVariance: true,
                    armorPenetration: extraArmorPenetration);
            }
            else
            {
                target.TakeDamage(appliedExtraDamage, knockbackDir, extraKnockback,
                    DamageType.Summon, false, true, extraArmorPenetration);
            }
            HookManager.Fire("OnHitEntity", extraItemId, target, appliedExtraDamage, DamageType.Summon);
        }
        SnakeBandExtraSwings++;
        SnakeBandExtraHitsLastSwing = hits;
        SnakeBandExtraHits += hits;
        SnakeBandLastExtraDamage = extraDamage;
        SnakeBandLastExtraKnockback = extraKnockback;
        SnakeBandLastExtraItemId = extraItemId;
    }
}
