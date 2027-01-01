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
    private readonly List<string> _activeWhipTagItems = new();
    private readonly Dictionary<string, int> _whipTagGenerations = new();

    /// <summary>Test hook: force the per-tag crit roll percentage (-1 = random GD.Randf()*100).</summary>
    public float WhipTagCritRollOverrideForTest { get; set; } = -1f;
    /// <summary>Test hook: add seconds to the current time used by whip tag expiry checks.</summary>
    public float WhipTagTimeOffsetForTest { get; set; }
    public int ActiveWhipTagCount => _activeWhipTagItems.Count;

    public void ResetAccessoryTagStackForTest()
    {
        _activeWhipTagItems.Clear();
        _whipTagGenerations.Clear();
        WhipTagsAppliedTotal = 0;
    }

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
        TickHardmodeArmorSetEffects(dt);
        TrimActiveWhipTags(Equipment.MaxTagEffects);
        TickCelestialAccessoryEffects();
        TickSurvivalAccessories(dt);
        TickBrainOfConfusion(dt);
        TickSporeSac(dt);
        TickDebuffImmunities();
    }

    public string ActiveWhipTagItemAtForTest(int index) =>
        index >= 0 && index < _activeWhipTagItems.Count ? _activeWhipTagItems[index] : string.Empty;

    /// <summary>Vanilla TagEffectStack.TrySetActiveEffect / LimitActiveEffects.</summary>
    private void TrimActiveWhipTags(int limit)
    {
        limit = Math.Clamp(limit, 0, 5);
        while (_activeWhipTagItems.Count > limit)
        {
            int last = _activeWhipTagItems.Count - 1;
            string evicted = _activeWhipTagItems[last];
            _activeWhipTagItems.RemoveAt(last);
            _whipTagGenerations[evicted] =
                (_whipTagGenerations.TryGetValue(evicted, out int generation) ? generation : 0) + 1;
        }
    }

    /// <summary>
    /// Vanilla Player.TagEffectStack.TryApplyTagToNPC + TagEffectState.ApplyTagToNPC:
    /// maintain newest-first active tag types capped by maxTagEffects and per-target timer.
    /// Legacy single-tag meta keys are kept for compatibility with existing hooks/tests.
    /// </summary>
    public void ApplyWhipTagToTarget(Node target, string itemId)
    {
        if (target == null || !GodotObject.IsInstanceValid(target) ||
            string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId))
            return;
        int index = _activeWhipTagItems.IndexOf(itemId);
        if (index < 0)
        {
            TrimActiveWhipTags(Math.Max(0, Equipment.MaxTagEffects - 1));
            if (!_whipTagGenerations.ContainsKey(itemId))
                _whipTagGenerations[itemId] = 0;
            _activeWhipTagItems.Insert(0, itemId);
        }
        else if (index > 0)
        {
            _activeWhipTagItems.RemoveAt(index);
            _activeWhipTagItems.Insert(0, itemId);
        }
        var tagInfo = GetWhipTagInfo(itemId);
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        float expire = (float)(now + tagInfo.DurationSeconds * Equipment.TagEffectDurationMultiplier);
        int generation = _whipTagGenerations[itemId];
        target.SetMeta("whip_tag_stack_mode", true);
        target.SetMeta("whip_tag_expire_" + itemId, expire);
        target.SetMeta("whip_tag_bonus_" + itemId, tagInfo.Damage);
        target.SetMeta("whip_tag_crit_" + itemId, tagInfo.CritChance);
        target.SetMeta("whip_tag_gen_" + itemId, generation);
        // Legacy latest-tag fields.
        target.SetMeta("whip_tagged", true);
        target.SetMeta("whip_tag_bonus", tagInfo.Damage);
        target.SetMeta("whip_tag_crit", tagInfo.CritChance);
        target.SetMeta("whip_tag_item", itemId);
        target.SetMeta("whip_tag_expire", expire);
        // Vanilla whip player buffs (Projectile hit switch in the whip damage block):
        // 3s / 180-tick hidden buffs that speed up whip attacks (see Player.WhipSpeedBonus).
        if (itemId is "SwordWhip" or "ScytheWhip" or "ThornWhip")
        {
            if (BuffRegistry.Exists(itemId))
                ApplyBuff(itemId, 3f);
        }
        // Unique WhipTagEffect proc enabling (Projectile.cs 12122-12168):
        // FireWhip/FlowerWhip/EelWhip/MoonLordWhip enable proc on the tagged NPC;
        // ScytheWhip always runs OnTaggedHit while tagged.
        EnableWhipTagProcForTarget(target, itemId, expire, generation);
        ApplyWhipSpecialOnHit(target, itemId);
        WhipTagsAppliedTotal++;
    }

    public int ReadWhipTagBonusForTest(Entity target) =>
        ReadWhipTagBonusForMinion(target, out _);

    public bool RollWhipTagCritForTest(Entity target)
    {
        ReadWhipTagBonusForMinion(target, out bool crit);
        return crit;
    }

    /// <summary>
    /// Sum TagDamage from all currently active, non-expired tag effects on the target and
    /// roll each tag's CritChance independently (vanilla TagEffectStack.ModifyHit loop).
    /// Falls back to legacy single-tag metadata for manually staged tests.
    /// </summary>
    public int ReadWhipTagBonusForMinion(Entity target, out bool crit)
    {
        crit = false;
        if (target == null || !GodotObject.IsInstanceValid(target)) return 0;
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        bool stackMode = target.HasMeta("whip_tag_stack_mode") &&
            target.GetMeta("whip_tag_stack_mode").AsBool();
        int totalBonus = 0;
        foreach (string itemId in _activeWhipTagItems)
        {
            string expireKey = "whip_tag_expire_" + itemId;
            string genKey = "whip_tag_gen_" + itemId;
            if (!target.HasMeta(expireKey) || !target.HasMeta(genKey)) continue;
            int targetGen = target.GetMeta(genKey).AsInt32();
            int currentGen = _whipTagGenerations.TryGetValue(itemId, out int g) ? g : 0;
            if (targetGen != currentGen) continue;
            double expire = target.GetMeta(expireKey).AsDouble();
            if (expire <= now) continue;
            string bonusKey = "whip_tag_bonus_" + itemId;
            string critKey = "whip_tag_crit_" + itemId;
            if (target.HasMeta(bonusKey))
                totalBonus += target.GetMeta(bonusKey).AsInt32();
            if (target.HasMeta(critKey))
            {
                int critChance = target.GetMeta(critKey).AsInt32();
                if (critChance > 0)
                {
                    float roll = WhipTagCritRollOverrideForTest >= 0f
                        ? WhipTagCritRollOverrideForTest
                        : GD.Randf() * 100f;
                    if (roll < critChance) crit = true;
                }
            }
        }
        if (stackMode) return totalBonus;
        // Legacy single-tag metadata fallback.
        if (!target.HasMeta("whip_tagged") || !target.GetMeta("whip_tagged").AsBool())
            return 0;
        if (target.HasMeta("whip_tag_expire") &&
            target.GetMeta("whip_tag_expire").AsDouble() <= now)
            return 0;
        if (target.HasMeta("whip_tag_crit"))
        {
            int critChance = target.GetMeta("whip_tag_crit").AsInt32();
            if (critChance > 0)
            {
                float roll = WhipTagCritRollOverrideForTest >= 0f
                    ? WhipTagCritRollOverrideForTest
                    : GD.Randf() * 100f;
                if (roll < critChance) crit = true;
            }
        }
        return target.HasMeta("whip_tag_bonus")
            ? target.GetMeta("whip_tag_bonus").AsInt32()
            : 6;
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
                appliedExtraDamage = ApplyFlaskImbueToEntity(flaskTarget, appliedExtraDamage, true,
                    applyMagmaStone: false);
            ApplyWhipTagToTarget(collider, extraItemId);
            hits++;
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
