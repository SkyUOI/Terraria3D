using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    // ── Buff system ────────────────────────────────────────────────────

    /// <summary>Active buffs and debuffs on this player.</summary>
    public BuffManager Buffs { get; private set; } = new();

    public bool HasBuff(string buffId) => Buffs.HasBuff(buffId);
    public void ApplyBuff(string buffId, float duration = -1f)
    {
        if (buffId == "OnFire" && IsLavaImmune) return;
        float? customDuration = duration >= 0f ? duration : null;
        if (buffId == "PotionSickness")
        {
            float baseDuration = customDuration ?? BuffRegistry.Get(buffId).DefaultDuration;
            if (HasPhilosopherStoneEffect)
                baseDuration *= PhilosopherStoneDurationMultiplier;
            customDuration = baseDuration;
        }
        if (HasBuff("Warmth") && buffId is "Chilled" or "Frozen")
        {
            float baseDuration = customDuration ?? BuffRegistry.Get(buffId).DefaultDuration;
            customDuration = buffId == "Frozen" ? baseDuration / 2f : baseDuration / 4f;
        }
        Buffs.ApplyBuff(buffId, customDuration);
    }
    public void RemoveBuff(string buffId) => Buffs.RemoveBuff(buffId);
    public void ClearAllBuffsForTest() => Buffs.ClearAll();
    public float GetBuffRemainingTime(string buffId) => Buffs.GetRemainingTime(buffId);

    public bool IsStoned => Buffs.HasBuff("Stoned");
    private bool _lastStoned;
    public int StonedTransitions { get; private set; }

    /// <summary>Vanilla Player.Update stoned transition (buff 156).</summary>
    private void UpdateStonedTransition()
    {
        bool stoned = Buffs.HasBuff("Stoned");
        if (stoned == _lastStoned) return;
        if (stoned)
        {
            StonedTransitions++;
            int damage = StonedBurstDamage(_main?.WorldDifficulty ?? "Classic");
            if (!Godmode && !IsDead && _invincibilityTimer <= 0f && damage > 0)
            {
                // Vanilla Player.cs stoned transition: Hurt(PlayerDeathReason.ByOther(5), damage, 0).
                SetPendingDeathCause(VanillaDeathOtherPetrified);
                ApplyDamageAmount(damage, Vector3.Zero, 0f,
                    applyKnockback: false, setInvincibility: true);
                ClearPendingDeathCause();
            }
        }
        _lastStoned = stoned;
    }

    public static int StonedBurstDamage(string? difficulty)
    {
        double multiplier = difficulty switch
        {
            "Journey" => 0.5,
            "Expert" => 2.0,
            "Master" => 3.0,
            "Legendary" => 5.3333335,
            _ => 1.0,
        };
        return (int)(20.0 * multiplier);
    }

    public static int StonedFallDamage(int fallBlocks)
    {
        int damage = (fallBlocks - 2) * 20;
        return damage > 0 ? damage : 0;
    }

    /// <summary>Vanilla Obsidian Skin (buff 1), or Ash Wood full set + lavaRose (ObsidianRose/LavaWaders/Terraspark/etc): lavaImmune.</summary>
    public bool IsLavaImmune => Buffs.HasBuff("ObsidianSkin") ||
        (Equipment.HasAshWoodSet && LavaRoseActive);

    /// <summary>Vanilla Warmth (buff 124): resistCold (Frozen/Chilled shorter, cold damage x0.7).</summary>
    public bool ResistColdActive => Buffs.HasBuff("Warmth");

    /// <summary>Vanilla Thorns (buff 14) and Titan (buff 108) combat flags.</summary>
    public bool ThornsActive => Buffs.HasBuff("Thorns");
    public bool TitanActive => Buffs.HasBuff("Titan");
    public float KnockbackMultiplier => Buffs.HasBuff("Titan") ? 1.5f : 1f;
    public int DamageTakenSerial { get; private set; }

    /// <summary>Vanilla Item.lifeGrabRange (250 px) granted to hearts/mana stars by Heartreach (buff 105).</summary>
    public const float HeartreachGrabRangeBonus = 250f * 0.03125f;
    public float HeartPickupRangeBonus => Buffs.HasBuff("Heartreach") ? HeartreachGrabRangeBonus : 0f;

    /// <summary>Vanilla Archery (buff 16): arrowDamage *= 1.1, arrow speed * 1.2.</summary>
    public float ArrowDamageMultiplier => 1f + Buffs.GetCombinedEffects().ArrowDamageBonus;
    public float ArrowSpeedMultiplier => Buffs.HasBuff("Archery") ? 1.2f : 1f;

    /// <summary>Vanilla WetCollision movementSpeed: water/lava 0.5, honey 0.25; Flipper ignoreWater = 1.</summary>
    public float WaterMovementSpeedMultiplier => Buffs.HasBuff("Flipper") ? 1f : 0.5f;
    public float HoneyMovementSpeedMultiplier => Buffs.HasBuff("Flipper") ? 1f : 0.25f;

    /// <summary>Effective max HP (base + equipment + buffs, including Lifeforce +20%).</summary>
    public int EffectiveMaxHealth
    {
        get
        {
            var effects = Buffs.GetCombinedEffects();
            int lifeForceBonus = 0;
            if (effects.MaxHealthPercentBonus > 0f)
            {
                int baseStep = HealthMax / 5 / 20 * 20;
                lifeForceBonus = (int)Math.Round(baseStep * (effects.MaxHealthPercentBonus / 0.20f));
            }
            return HealthMax + Equipment.TotalHealthBonus + effects.MaxHealthBonus + lifeForceBonus;
        }
    }

    /// <summary>Effective max MP (base + equipment + buffs).</summary>
    public int EffectiveMaxMana =>
        ManaMax + Equipment.TotalManaBonus + Buffs.GetCombinedEffects().MaxManaBonus;

    /// <summary>Effective defense (base + equipment + buffs). Vanilla clamps statDefense at 0.</summary>
    public int EffectiveDefense =>
        Math.Max(0, Equipment.TotalDefense + Buffs.GetCombinedEffects().DefenseBonus + (ShieldRaised ? 20 : 0));

    /// <summary>
    /// Vanilla movement speed in pixels/tick units (base 3 × positive moveSpeed × strongest
    /// debuff; Vortex stealth 0.3 and Frozen 0 like Player.Update).
    /// </summary>
    public float EffectiveSpeed =>
        Speed * MoveSpeedMultiplier *
        (Equipment.HasShadowScaleSet ? 1.15f : 1f) *
        (Equipment.HasVortexSet && _vortexStealthActive ? 0.3f : 1f) *
        (HasBuff("Frozen") ? 0f : 1f);

    // ── Non-Solar lunar armor set effects (vanilla 1.4.6.2) ────────────

    public bool VortexStealthActive => _vortexStealthActive;
    public float Stealth => _stealth;

    public void SetStealthForTest(float value) => _stealth = Mathf.Clamp(value, 0f, 1f);
    public float VortexStealthDamageBonus =>
        Equipment.HasVortexSet && _vortexStealthActive ? (1f - _stealth) * 0.8f : 0f;
    public int VortexStealthCritBonus =>
        Equipment.HasVortexSet && _vortexStealthActive ? (int)((1f - _stealth) * 20f) : 0;
    public int VortexStealthAggroOffset =>
        Equipment.HasVortexSet && _vortexStealthActive ? -(int)((1f - _stealth) * 1200f) : 0;

    // ── Shroomite armor set stealth (vanilla Player.cs:20932-20962) ────
    private float _shroomiteStealth = 1f;
    private int _shroomiteStealthTimer;
    private float _shroomiteTickAccum;

    private bool IsShroomiteStealthEligible =>
        Equipment.HasShroomiteSet && !SelectedItemIsPsychoKnife && !IsDead && SpecialEquip?.IsMounted != true;

    public float ShroomiteStealth => _shroomiteStealth;

    public void SetShroomiteStealthForTest(float value)
    {
        _shroomiteStealth = Mathf.Clamp(value, 0f, 1f);
        _shroomiteStealthTimer = 0;
        _shroomiteTickAccum = 0f;
    }

    private float ShroomiteStealthFactor
    {
        get
        {
            if (!IsShroomiteStealthEligible)
                return 0f;
            float num26 = Mathf.Clamp(Mathf.Remap(_shroomiteStealth, 1f, 0.75f, 1f, 0f), 0f, 1f);
            return 1f - num26;
        }
    }

    public float ShroomiteStealthDamageBonus => ShroomiteStealthFactor * 0.5f;
    public int ShroomiteStealthCritBonus => (int)(ShroomiteStealthFactor * 10f);
    public int ShroomiteStealthAggroOffset => -(int)(ShroomiteStealthFactor * 750f);

    public void ResetShroomiteStealth()
    {
        _shroomiteStealth = 1f;
        _shroomiteStealthTimer = 0;
        _shroomiteTickAccum = 0f;
    }

    private void UpdateShroomiteStealth(float dt)
    {
        if (!IsShroomiteStealthEligible)
        {
            ResetShroomiteStealth();
            return;
        }
        if (dt <= 0f)
            return;
        _shroomiteTickAccum += dt;
        const float tickDt = 1f / 60f;
        while (_shroomiteTickAccum >= tickDt)
        {
            _shroomiteTickAccum -= tickDt;
            float speedPx = Velocity.Length() / (0.03125f * 60f);
            if (speedPx < 0.5f)
            {
                if (_shroomiteStealth > 0f)
                {
                    _shroomiteStealth -= 0.015f;
                    _shroomiteStealthTimer = 30;
                    if (_shroomiteStealth <= 0f)
                        _shroomiteStealth = 0f;
                }
            }
            else
            {
                _shroomiteStealth = Mathf.Min(1f, _shroomiteStealth + speedPx * 0.0075f);
            }
            if (_shroomiteStealthTimer > 0)
                _shroomiteStealthTimer--;
        }
    }
    public int NebulaLifeLevel => BuffLevel("NebulaLife");
    public int NebulaManaLevel => BuffLevel("NebulaMana");
    public int NebulaDamageLevel => BuffLevel("NebulaDamage");
    public float NebulaDamageBonus => 0.15f * NebulaDamageLevel;
    public int NebulaLifeRegenBonus => 6 * NebulaLifeLevel;
    /// <summary>Vanilla Tipsy buff 25 special case: HeldItem.type == 3821 (Ale Tosser).</summary>
    public bool TipsyAleTosserBonus =>
        Buffs.HasBuff("Tipsy") &&
        Inventory.SelectedItem is ItemStack { IsEmpty: false } held &&
        held.ItemId == "AleThrowingGlove";
    /// <summary>Vanilla Mount.UpdateEffects case 62-65: Chillet mounts grant +10% all damage.</summary>
    public float MountAllDamageBonus => SpecialEquip?.MountAllDamageBonus ?? 0f;
    public float RangedDamageMultiplier =>
        1f + Equipment.TotalRangedDamageBonus + Equipment.TotalDamageBonus +
        VortexStealthDamageBonus + ShroomiteStealthDamageBonus + NebulaDamageBonus +
        (TipsyAleTosserBonus ? 0.10f : 0f) + MountAllDamageBonus;
    public int RangedCritChance =>
        Equipment.TotalRangedCritBonus + VortexStealthCritBonus + ShroomiteStealthCritBonus +
        (TipsyAleTosserBonus ? 5 : 0);
    /// <summary>Vanilla Mana Sickness (buff 94): magicDamage *= 1 - 0.25 * remaining/300 ticks.</summary>
    public float ManaSicknessMagicMultiplier
    {
        get
        {
            if (!Buffs.HasBuff("ManaSickness")) return 1f;
            float remaining = Mathf.Clamp(Buffs.GetRemainingTime("ManaSickness") / 5f, 0f, 1f);
            return 1f - 0.25f * remaining;
        }
    }
    public float MagicDamageMultiplier =>
        (1f + Equipment.TotalMagicDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus +
            MountAllDamageBonus) *
        ManaSicknessMagicMultiplier;
    public int MagicCritChance => Equipment.TotalMagicCritBonus;
    public float SummonDamageMultiplier =>
        1f + Equipment.TotalSummonDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus +
        MountAllDamageBonus;
    public float MeleeDamageMultiplier =>
        1f + Equipment.TotalMeleeDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus +
        MountAllDamageBonus;
    public int MeleeCritChance => Equipment.TotalMeleeCritBonus;
    /// <summary>Vanilla Player.meleeSpeed; Player.CapAttackSpeeds caps the total at 3x.</summary>
    public float MeleeSpeedMultiplier => MathF.Min(3f, 1f + Equipment.TotalMeleeSpeedBonus);
    /// <summary>
    /// Vanilla Player.summonerWeaponSpeedBonus: whip-hit player buffs boost whip attack speed and
    /// stack additively — SwordWhipPlayerBuff (308) +25%, ScytheWhipPlayerBuff (311) +35%,
    /// ThornWhipPlayerBuff (314) +12% (Player.UpdateBuffs), duration 180 ticks / 3s.
    /// Applies to every whip item (ItemID.Sets.SummonerWeaponThatScalesWithAttackSpeed),
    /// and Player.CapAttackSpeeds caps the total at 3x.
    /// </summary>
    public float WhipSpeedBonus => (Buffs.HasBuff("SwordWhip") ? 0.25f : 0f) +
        (Buffs.HasBuff("ScytheWhip") ? 0.35f : 0f) + (Buffs.HasBuff("ThornWhip") ? 0.12f : 0f) +
        (Equipment.HasObsidianOutlawSet ? 0.15f : 0f);
    public float WhipSpeedMultiplier => MathF.Min(3f, 1f + WhipSpeedBonus);
    public float LifeRegenBonus => Equipment.TotalLifeRegenBonus;
    public float ManaCostMultiplier => Mathf.Max(0.05f, 1f - Equipment.TotalManaCostReduction);
    public int MaxMinionCount => BaseMaxMinions + Equipment.TotalMaxMinionsBonus;
    public int MaxSentryCount => BaseMaxSentries + Equipment.TotalMaxTurretsBonus +
        (Buffs?.HasBuff("WarTable") == true ? 1 : 0);
    public bool HasApprenticeT2Set => Equipment.HasApprenticeSet || Equipment.HasApprenticeAltSet;
    public bool HasApprenticeT3Set => Equipment.HasApprenticeAltSet;
    public bool HasSquireT2Set => Equipment.HasSquireSet || Equipment.HasSquireAltSet;
    public bool HasSquireT3Set => Equipment.HasSquireAltSet;
    public bool HasHuntressT2Set => Equipment.HasHuntressSet || Equipment.HasHuntressAltSet;
    public bool HasHuntressT3Set => Equipment.HasHuntressAltSet;
    public bool HasMonkT2Set => Equipment.HasMonkSet || Equipment.HasMonkAltSet;
    public bool HasMonkT3Set => Equipment.HasMonkAltSet;
    public int ActiveSentryCount
    {
        get
        {
            PruneSentries();
            return _activeSentries.Count;
        }
    }
    public int SentriesSummoned { get; private set; }
    public int ActiveDd2TowerCount
    {
        get
        {
            PruneDd2Towers();
            return _activeDd2Towers.Count;
        }
    }
    public int Dd2TowersSummoned { get; private set; }
    public float WhipRangeMultiplier => 1f + Equipment.TotalWhipRangeBonus;
    public int WhipTagsAppliedTotal { get; private set; }
    public int WhipTargetsHitLastSwing { get; private set; }
    private readonly record struct WhipTagSpec(int Damage, int CritChance, float DurationSeconds);
    private static WhipTagSpec GetWhipTagInfo(string itemId) => itemId switch
    {
        // ItemID.Sets.UniqueTagEffects vanilla TagDamage / TagDuration (default 240 ticks).
        "SlimeWhip" => new(3, 0, 4f),
        "CobWhip" => new(3, 0, 4f),
        "BlandWhip" or "LeatherWhip" => new(4, 0, 4f),
        "CorruptWhip" => new(5, 0, 4f),
        "CrimsonWhip" => new(5, 0, 4f),
        "MeteorWhip" => new(2, 0, 4f),
        "ThornWhip" => new(6, 0, 4f),
        "BoneWhip" => new(7, 0, 4f),
        "CoolWhip" => new(6, 0, 4f),
        "SwordWhip" => new(9, 0, 4f),
        "FlowerWhip" => new(9, 0, 4f),
        "ScytheWhip" => new(15, 0, 4f),
        "MaceWhip" => new(8, 10, 4f),
        "EelWhip" => new(12, 5, 4f),
        "ConstellationWhip" => new(15, 15, 8f),
        "RainbowWhip" => new(20, 10, 4f),
        "MoonLordWhip" => new(25, 10, 4f),
        "FireWhip" => new(0, 0, 4f), // Firecracker tag is an explosion proc, no flat tag damage.
        _ => new(6, 0, 4f),
    };
    public float AmmoSaveChance => Equipment.TotalAmmoSaveChance;
    public float ArrowDamageAdditiveStack => Equipment.ArrowDamageAdditiveStack;
    public int EquippedQuiverCount => Equipment.EquippedQuiverCount;
    public bool HasMagicQuiver => Equipment.HasMagicQuiver;
    public bool HasMoltenQuiver => Equipment.HasMoltenQuiver;
    public bool HasSharpBarb => Equipment.HasSharpBarb;
    public float GetAmmoSaveChanceForAmmo(string ammoKind) =>
        Equipment.GetAmmoSaveChanceForAmmo(ammoKind);
    public void EquipAccessoryForTest(string itemId, int prefixId = 0) =>
        Equipment.EquipAccessoryForTest(itemId, prefixId);
    public float DamageBonus => Equipment.TotalDamageBonus;
    public bool HasStardustGuardian =>
        _stardustGuardian != null && GodotObject.IsInstanceValid(_stardustGuardian) &&
        !_stardustGuardian.IsQueuedForDeletion();

    private int BuffLevel(string family) =>
        Buffs.HasBuff($"{family}3") ? 3 : Buffs.HasBuff($"{family}2") ? 2 : Buffs.HasBuff($"{family}1") ? 1 : 0;

    public void ToggleVortexStealth()
    {
        if (!Equipment.HasVortexSet)
        {
            _vortexStealthActive = false;
            return;
        }
        _vortexStealthActive = !_vortexStealthActive;
    }

    private static bool RollCritical(int chance) => chance > 0 && GD.RandRange(1, 100) <= chance;

    public int ComputeRangedDamage(int baseDamage, bool forceCrit = false)
    {
        // Vanilla Player.GetWeaponDamage truncates floor(damage * multiplier + 5E-06).
        int damage = Mathf.Max(1, (int)(baseDamage * RangedDamageMultiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    /// <summary>Vanilla archery arrowDamage multiplier applied to bow arrows (1.1x with Archery buff 16).</summary>
    public int ComputeArrowDamage(int baseDamage, bool forceCrit = false) =>
        ComputeArrowDamageFromParts(baseDamage, 0, forceCrit);

    /// <summary>
    /// Vanilla bowEffectiveDamage: (rangedDamage + arrowDamageAdditiveStack) * arrowDamage.
    /// Player.GetWeaponDamage(fractionally) scales the weapon damage and PickAmmo scales the
    /// ammo damage separately, so keep two integer floors like vanilla.
    /// </summary>
    public int ComputeArrowDamageFromParts(int weaponBaseDamage, int ammoBaseDamage,
        bool forceCrit = false)
    {
        float bowMultiplier = (RangedDamageMultiplier + Equipment.ArrowDamageAdditiveStack) *
            ArrowDamageMultiplier;
        int weaponDamage = weaponBaseDamage > 0
            ? (int)(weaponBaseDamage * bowMultiplier + 5e-6f)
            : 0;
        int ammoDamage = ammoBaseDamage > 0
            ? (int)(ammoBaseDamage * bowMultiplier)
            : 0;
        int damage = Mathf.Max(1, weaponDamage + ammoDamage);
        return forceCrit ? damage * 2 : damage;
    }

    public int ComputeMagicDamage(int baseDamage, bool forceCrit = false)
    {
        int damage = Mathf.Max(1, (int)(baseDamage * MagicDamageMultiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    public int ComputeSummonDamage(int baseDamage) =>
        Mathf.Max(1, (int)(baseDamage * SummonDamageMultiplier + 5e-6f));

    public int ComputeMeleeDamage(int baseDamage, bool forceCrit = false)
    {
        float multiplier = MeleeDamageMultiplier;
        if (SelectedItemIsPsychoKnife)
            multiplier += PsychoStealthDamageBonus;
        int damage = Mathf.Max(1, (int)(baseDamage * multiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    /// <summary>
    /// Vanilla meleeSpeed applies to melee weapons (not bows/guns/magic/summon staves/whips).
    /// Used only to scale melee swing/use cooldown; tools use PickSpeedMultiplier instead.
    /// </summary>
    private static bool UsesMeleeSpeedBonus(string? itemId, ItemType type)
    {
        if (type.Category != ItemCategory.Weapon || string.IsNullOrEmpty(itemId)) return false;
        if (itemId.EndsWith("Staff", StringComparison.Ordinal) ||
            itemId.EndsWith("Whip", StringComparison.Ordinal)) return false;
        if (itemId.EndsWith("Bow", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Gun", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Launcher", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Cannon", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Rifle", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Repeater", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Blaster", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Laser", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Scepter", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Wand", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Rod", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Book", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Tome", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("FairyQueen", StringComparison.OrdinalIgnoreCase)) return false;
        if (itemId is "SDMG" or "Celeb2" or "PewMaticHorn" or "CoinGun" or "DeadCellsBarrelLauncher" or
            "ElectrosphereLauncher" or "Xenopopper" or "ChargedBlasterCannon" or "ArcSurge" or
            "WeatherPain" or "LastPrism" or "Razorpine" or "BlizzardStaff" or "BatScepter" or
            "CandyCornRifle" or "ElfMelter" or "StakeLauncher" or "JackOLanternLauncher" or
            "ChainGun" or "SnowmanCannon") return false;
        if (MagicWeaponCatalog.Exists(itemId)) return false;
        return MagicWeaponSpec(itemId).BaseCost < 0;
    }

    private static (int BaseCost, Color Color, int Pierce, float Speed) MagicWeaponSpec(string itemId) => itemId switch
    {
        // Values from Item.cs SetDefaults: mana, projectile penetrate, and
        // shootSpeed * (extraUpdates + 1) converted to world units/s.
        "WandOfSparking" => (2, new Color(1f, 0.52f, 0.12f), 2, 13.125f),
        "AmethystStaff" => (7, new Color(0.76f, 0.28f, 1.0f), 1, 11.25f),
        "DiamondStaff" => (9, new Color(0.76f, 0.96f, 1.0f), 2, 17.8125f),
        "WaterBolt" => (10, new Color(0.18f, 0.58f, 1.0f), 10, 8.4375f),
        "LastPrism" => (12, new Color(1.0f, 0.92f, 0.72f), int.MaxValue, 56.25f),
        "LunarFlareBook" => (9, new Color(0.78f, 0.42f, 1.0f), int.MaxValue, 112.5f),
        "BeeGun" => (5, new Color(1.0f, 0.82f, 0.25f), 3, 11.25f),
        "WaspGun" => (10, new Color(1.0f, 0.78f, 0.20f), 3, 16.875f),
        "LaserRifle" => (8, new Color(0.40f, 0.90f, 1.0f), 3, 159.375f),
        // Projectile 260 uses extraUpdates 100 for a near-instant beam: approximated
        // with the raw 15 px/tick speed (28.125 world/s).
        "HeatRay" => (8, new Color(1.0f, 0.45f, 0.15f), 1, 28.125f),
        "StaffofEarth" => (18, new Color(0.75f, 0.55f, 0.30f), 6, 45f),
        "NettleBurst" => (12, new Color(0.40f, 0.90f, 0.30f), int.MaxValue, 60f),
        "LeafBlower" => (5, new Color(0.45f, 0.95f, 0.35f), 1, 28.125f),
        "BubbleGun" => (5, new Color(0.35f, 0.85f, 1.0f), 1, 28.125f),
        "RazorbladeTyphoon" => (20, new Color(0.35f, 0.90f, 0.95f), int.MaxValue, 33.75f),
        "FairyQueenMagicItem" => (23, new Color(1.0f, 0.55f, 0.95f), 3, 63.75f),
        "SparkleGuitar" => (12, new Color(1.0f, 0.42f, 0.85f), 1, 5.625f),
        // Vanilla Weather Pain: mana 30, useTime 45, shootSpeed 1, shoot 969, pierce 15.
        "WeatherPain" => (30, new Color(0.72f, 0.78f, 0.9f), 15, 1f * 0.03125f * 60f),
        // Crystal Serpent (Item 3209): mana 9, Projectile 521 extraUpdates 1,
        // shootSpeed 8.5 px/update, penetrate 1.
        "CrystalSerpent" => (9, new Color(0.62f, 0.88f, 1f), 1, 8.5f * 2f * 0.03125f * 60f),
        // Wand of Frosting (Item 5147): mana 2, Projectile 979 shootSpeed 7 px/tick,
        // penetrate 2.
        "WandofFrosting" => (2, new Color(0.72f, 0.92f, 1.0f), 2, 7f * 0.03125f * 60f),
        // Medusa Head (Item 3269): mana 15, channel skip item-use mana, Projectile 535.
        "MedusaHead" => (15, new Color(0.95f, 0.82f, 0.3f), 1, 1f * 0.03125f * 60f),
        // Lightning Strike (Item 6155): DefaultToStaff mana 30, shootSpeed 8,
        // shoot 1117, Projectile 1117 penetrate -1.
        "LightningStrike" => (30, new Color(60f / 255f, 120f / 255f, 1f), int.MaxValue, 8f * 0.03125f * 60f),
        // Killing Deck (Item 5461): magic mana 8, Projectile 1024 (8-frame card,
        // extraUpdates 1, shootSpeed 12 px/update -> 24 px/tick).
        "DeadCellsKillingDeck" => (8, new Color(0.55f, 0.94f, 0.72f), int.MaxValue, 12f * 2f * 0.03125f * 60f),
        "ApprenticeStaffT3" => (14, new Color(0.95f, 0.72f, 0.25f), 1, 52.5f),
        "BookStaff" => (20, new Color(0.85f, 0.78f, 0.45f), 1, 41.25f),
        // Moon event magic weapons: vanilla item.mana 6/5/9.
        "BatScepter" => (6, new Color(0.72f, 0.5f, 1f), 1, 18.75f),
        "Razorpine" => (5, new Color(0.4f, 0.95f, 0.65f), 1, 45f),
        "BlizzardStaff" => (9, new Color(0.55f, 0.88f, 1f), 1, 37.5f),
        // Guided/homing magic staves (vanilla mana / shootSpeed * 0.03125 * 60).
        "MagicMissile" => (14, new Color(0.45f, 0.78f, 1.0f), 1, 11.25f),
        "RainbowRod" => (21, new Color(1.0f, 0.62f, 0.95f), 3, 11.25f),
        "Flamelash" => (21, new Color(1.0f, 0.48f, 0.18f), 2, 11.25f),
        "SpiritFlame" => (14, new Color(0.62f, 0.92f, 1.0f), int.MaxValue, 5.625f),
        "MeteorStaff" => (9, new Color(1.0f, 0.56f, 0.2f), 3, 18.75f),
        "NebulaArcanum" => (30, new Color(0.68f, 0.4f, 1.0f), 3, 13.125f),
        "NebulaBlaze" => (12, new Color(1.0f, 0.42f, 0.92f), 1, 33.75f),
        _ => (-1, Colors.White, 0, 0f),
    };

    /// <summary>Vanilla Player.UpdateEquips spaceGun flag (Meteor armor full set).</summary>
    public bool SpaceGunActive => Equipment.HasMeteorSet;
    /// <summary>Item IDs granted free mana by spaceGun: SpaceGun 127, LaserRifle 514, ZapinatorGray 4347, ZapinatorOrange 4348.</summary>
    public static bool IsSpaceGunManaFreeItem(string? itemId) =>
        itemId is "SpaceGun" or "LaserRifle" or "ZapinatorGray" or "ZapinatorOrange";

    public int GetMagicManaCost(string itemId)
    {
        if (SpaceGunActive && IsSpaceGunManaFreeItem(itemId)) return 0;
        int baseMana;
        if (MagicWeaponCatalog.TryGet(itemId, out var catalogMagicWeapon))
            baseMana = catalogMagicWeapon.ManaCost;
        else
        {
            var spec = MagicWeaponSpec(itemId);
            if (spec.BaseCost < 0) return -1;
            baseMana = spec.BaseCost;
        }
        int prefixId = Inventory.SelectedItem?.ItemId == itemId
            ? Inventory.SelectedItem?.PrefixId ?? 0
            : 0;
        int prefixed = (int)Math.Round((float)baseMana *
            (ItemPrefix.Get(prefixId)?.ManaCostMult ?? 1f));
        return Math.Max(1, (int)(prefixed * ManaCostMultiplier));
    }

    /// <summary>True while Moon Bite blocks healing-absorb effects (vanilla buff 145).</summary>
    public bool MoonLeechActive => Buffs.HasBuff("MoonBite");

    /// <summary>Applies Moon Bite for the vanilla duration (840 ticks Classic, 960 Expert/Master).</summary>
    public float ApplyMoonBite(bool expertMode)
    {
        float duration = expertMode ? 16f : 14f;
        if (BuffRegistry.Exists("MoonBite"))
            ApplyBuff("MoonBite", duration);
        return duration;
    }

    public void CollectNebulaBooster(int kind)
    {
        string family = kind switch { 0 => "NebulaLife", 1 => "NebulaMana", _ => "NebulaDamage" };
        int current = kind switch { 0 => NebulaLifeLevel, 1 => NebulaManaLevel, _ => NebulaDamageLevel };
        int next = Mathf.Clamp(current + 1, 1, 3);
        for (int i = 1; i <= 3; i++)
            Buffs.RemoveBuff($"{family}{i}");
        string buffId = $"{family}{next}";
        if (BuffRegistry.Exists(buffId))
            ApplyBuff(buffId, 8f);
    }

    /// <summary>
    /// Spawns a dropped Nebula booster if the full Nebula set is active, the vanilla
    /// 30-tick cooldown is ready and the 1/3 magic-hit roll succeeds.
    /// </summary>
    public bool TrySpawnNebulaBooster(Vector3 position, int forcedKind = -1, bool forceChance = false)
    {
        if (!Equipment.HasNebulaSet || _nebulaDropCooldown > 0f) return false;
        if (!forceChance && (int)(GD.Randi() % 3) != 0) return false;
        _nebulaDropCooldown = 30f / 60f;
        int kind = forcedKind >= 0 ? Mathf.Clamp(forcedKind, 0, 2) : GD.RandRange(0, 2);
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return false;
        var pickup = new NebulaBoosterPickup
        {
            Name = "NebulaBooster",
            Kind = kind,
            OwnerPlayer = this,
        };
        main.AddChild(pickup);
        pickup.GlobalPosition = position;
        return true;
    }

    public void OnMagicProjectileHit(Vector3 position)
    {
        TrySpawnNebulaBooster(position);
    }

    private void PruneSentries() =>
        _activeSentries.RemoveAll(s => s == null || !GodotObject.IsInstanceValid(s) || s.IsQueuedForDeletion());

    private void PruneDd2Towers() =>
        _activeDd2Towers.RemoveAll(t => t == null || !GodotObject.IsInstanceValid(t) || t.IsQueuedForDeletion());

    /// <summary>Evict the oldest sentry (largest remaining lifetime) until a slot is free.</summary>
    private void EnsureSentrySlotAvailable()
    {
        PruneSentries();
        PruneDd2Towers();
        int cap = Math.Max(1, MaxSentryCount);
        while (_activeSentries.Count + _activeDd2Towers.Count >= cap)
        {
            float leastRemaining = float.MaxValue;
            PlayerSentry? oldestSentry = null;
            Dd2SentryTower? oldestTower = null;
            foreach (var s in _activeSentries)
                if (s.RemainingLifetime < leastRemaining)
                {
                    leastRemaining = s.RemainingLifetime;
                    oldestSentry = s;
                    oldestTower = null;
                }
            foreach (var t in _activeDd2Towers)
                if (t.RemainingLifetime < leastRemaining)
                {
                    leastRemaining = t.RemainingLifetime;
                    oldestSentry = null;
                    oldestTower = t;
                }
            if (oldestTower != null)
            {
                _activeDd2Towers.Remove(oldestTower);
                if (GodotObject.IsInstanceValid(oldestTower)) oldestTower.QueueFree();
            }
            else if (oldestSentry != null)
            {
                _activeSentries.Remove(oldestSentry);
                if (GodotObject.IsInstanceValid(oldestSentry)) oldestSentry.QueueFree();
            }
            else
            {
                break;
            }
        }
    }

    private Vector3 FindDd2TowerPlacementPosition()
    {
        Vector3 forward = Vector3.Forward;
        if (_camera3D != null)
        {
            forward = -_camera3D.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() > 0.001f)
                forward = forward.Normalized();
        }
        Vector3 horizontal = GlobalPosition + forward * 4.2f;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var query = PhysicsRayQueryParameters3D.Create(
                horizontal + Vector3.Up * 2.6f,
                horizontal + Vector3.Down * 4.6f,
                uint.MaxValue,
                [GetRid()]);
            var hit = space.IntersectRay(query);
            if (hit.Count > 0 && hit.TryGetValue("collider", out var collider) &&
                collider.AsGodotObject() is not Entity)
                return hit["position"].AsVector3();
        }
        return new Vector3(horizontal.X, GlobalPosition.Y, horizontal.Z);
    }

    private void TryUseDd2SentryTower(string itemId, int damage)
    {
        if (!Dd2SentryTower.ItemSpecs.ContainsKey(itemId)) return;
        bool defendingCrystal = _main?.WorldEvents?.ActiveInvasion == "OldOnesArmy";
        if (defendingCrystal && Inventory.CountItem("DD2EnergyCrystal") < 10)
            return;
        Vector3 position = FindDd2TowerPlacementPosition();
        var tower = SpawnDd2SentryTowerAt(itemId, damage, position);
        if (tower == null) return;
        if (defendingCrystal)
            Inventory.ConsumeItem("DD2EnergyCrystal", 10);
        if (!TryPlayItemUseSound(itemId))
            SoundManager.PlayMagic();
    }

    /// <summary>
    /// Vanilla item 1844 / 1958: at night (and outside Old One's Army) consume the
    /// Pumpkin Moon Medallion or Naughty Present to start the corresponding moon event.
    /// </summary>
    private void TryUseMoonEventSummon(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (events == null || selected.ItemId == null) return;
        bool night = main!.DayCycleNode?.IsNight == true;
        bool blocked = events.MoonEventActive || events.ActiveInvasion == "OldOnesArmy";
        if (!night || blocked) return;
        string kind = selected.ItemId == "PumpkinMoonMedallion" ? "PumpkinMoon" : "FrostMoon";
        events.StartMoonEvent(kind);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        PlayItemUseOrMagic(selected);
    }

    /// <summary>
    /// Vanilla item 1315 Pirate Map: consume the map to start the Pirate Invasion when no
    /// other invasion or moon event is active (Player.cs use branch for sItem.type 1315).
    /// </summary>
    private void TryUsePirateMap(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (main == null || events == null || selected.ItemId != "PirateMap") return;
        if (main.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return;
        events.StartPirateInvasion();
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        PlayItemUseOrMagic(selected);
    }

    /// <summary>
    /// Vanilla item 602 Snow Globe: consume the globe to start the Frost Legion when no
    /// other invasion or moon event is active (Player.ItemCheck_UseEventItems:
    /// CanStartInvasion(2, ignoreDelay: true), useTime/useAnimation 45, SoundID 15).
    /// </summary>
    private void TryUseSnowGlobe(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (main == null || events == null || selected.ItemId != "SnowGlobe") return;
        if (main.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return;
        // Main.CanStartInvasion(2) needs an active player with statLifeMax >= 200.
        if (HealthMax < 200) return;
        events.StartFrostLegion();
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, 45f / 60f);
        PlayItemUseOrSound(selected.ItemId, "Roar_0");
    }

    /// <summary>Place an Old One's Army sentry tower in front of the player on the ground.</summary>
    public Dd2SentryTower? SpawnDd2SentryTower(string itemId, int damage) =>
        SpawnDd2SentryTowerInternal(itemId, damage, null);

    /// <summary>Test/showcase variant with an explicit world position.</summary>
    public Dd2SentryTower? SpawnDd2SentryTowerAt(string itemId, int damage, Vector3 position) =>
        SpawnDd2SentryTowerInternal(itemId, damage, position);

    private Dd2SentryTower? SpawnDd2SentryTowerInternal(string itemId, int damage, Vector3? position)
    {
        if (!Dd2SentryTower.ItemSpecs.TryGetValue(itemId, out var spec)) return null;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        if (main.Network?.IsClient == true) return null;
        EnsureSentrySlotAvailable();
        Vector3 spawnPosition = position ?? FindDd2TowerPlacementPosition();
        var tower = new Dd2SentryTower
        {
            Name = $"Dd2Tower_{spec.Kind}T{spec.Tier}",
            ItemId = itemId,
            OwnerPlayer = this,
            BaseDamage = Math.Max(1, damage),
        };
        main.AddChild(tower);
        tower.GlobalPosition = spawnPosition;
        _activeDd2Towers.Add(tower);
        Dd2TowersSummoned++;
        return tower;
    }

    private Vector3 FindSentrySpawnPosition()
    {
        Vector3 forward = Vector3.Forward;
        if (_camera3D != null)
        {
            forward = -_camera3D.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() > 0.001f)
                forward = forward.Normalized();
        }
        return GlobalPosition + forward * 4.2f + Vector3.Up * 1.6f;
    }

    /// <summary>
    /// Summons a vanilla sentry (Lunar Portal Staff projectile 641 / Rainbow Crystal Staff
    /// projectile 643). Sentries use separate sentry slots (base 1 + Stardust Helmet +1),
    /// evict the oldest sentry when over cap, and attack with Summon damage.
    /// </summary>
    public PlayerSentry? SpawnPlayerSentry(string itemId, int damage) =>
        SpawnPlayerSentryInternal(itemId, damage, null);

    /// <summary>GDScript/test-friendly variant with an explicit world position.</summary>
    public PlayerSentry? SpawnPlayerSentryAt(string itemId, int damage, Vector3 position) =>
        SpawnPlayerSentryInternal(itemId, damage, position);

    /// <summary>Register a locally owned sentry (host spawn or client mirror of its own summon).</summary>
    internal void AdoptSentry(PlayerSentry sentry)
    {
        PruneSentries();
        if (sentry == null || !GodotObject.IsInstanceValid(sentry) || sentry.IsQueuedForDeletion()) return;
        _activeSentries.Add(sentry);
        SentriesSummoned++;
    }

    private PlayerSentry? SpawnPlayerSentryInternal(string itemId, int damage, Vector3? position)
    {
        if (itemId is not ("MoonlordTurretStaff" or "RainbowCrystalStaff" or "HoundiusShootius" or "QueenSpiderStaff" or "StaffoftheFrostHydra" or "DeadCellsBarnacleSummonItem")) return null;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        string kind = itemId switch
        {
            "RainbowCrystalStaff" => "RainbowCrystal",
            "HoundiusShootius" => "HoundiusShootius",
            "QueenSpiderStaff" => "QueenSpider",
            "StaffoftheFrostHydra" => "FrostHydra",
            "DeadCellsBarnacleSummonItem" => "Barnacle",
            _ => "LunarPortal",
        };
        int normalizedDamage = Math.Max(1, damage);
        Vector3 spawnPosition = position ??
            (itemId == "DeadCellsBarnacleSummonItem"
                ? ResolveBarnacleSpawnPosition()
                : FindSentrySpawnPosition());
        if (main.Network?.SessionActive == true)
            return main.Network.RequestSentrySummon(kind, normalizedDamage, spawnPosition, Math.Max(1, MaxSentryCount));
        EnsureSentrySlotAvailable();
        var sentry = new PlayerSentry
        {
            Name = kind switch
            {
                "RainbowCrystal" => "RainbowCrystalSentry",
                "HoundiusShootius" => "HoundiusShootiusSentry",
                "QueenSpider" => "QueenSpiderSentry",
                "FrostHydra" => "FrostHydraSentry",
                "Barnacle" => "BarnacleSentry",
                _ => "LunarPortalSentry",
            },
            OwnerPlayer = this,
            OwnerPeerId = 1,
            SentryKind = kind,
            BaseDamage = normalizedDamage,
        };
        main.AddChild(sentry);
        sentry.GlobalPosition = spawnPosition;
        _activeSentries.Add(sentry);
        SentriesSummoned++;
        return sentry;
    }

    private void SyncStardustGuardian()
    {
        if (Equipment.HasStardustSet)
        {
            if (_stardustGuardian != null && GodotObject.IsInstanceValid(_stardustGuardian) &&
                !_stardustGuardian.IsQueuedForDeletion())
                return;
            var main = _main ?? GetTree()?.CurrentScene as Main;
            if (main == null) return;
            _stardustGuardian = new StardustGuardian
            {
                Name = "StardustGuardian",
                OwnerPlayer = this,
            };
            main.AddChild(_stardustGuardian);
            _stardustGuardian.GlobalPosition = GlobalPosition + new Vector3(-1.7f, 1.0f, 0.85f);
            if (!Buffs.HasBuff("StardustGuardian") && BuffRegistry.Exists("StardustGuardian"))
                ApplyBuff("StardustGuardian", 60f);
        }
        else
        {
            if (_stardustGuardian != null)
            {
                if (GodotObject.IsInstanceValid(_stardustGuardian))
                    _stardustGuardian.QueueFree();
                _stardustGuardian = null;
            }
            Buffs.RemoveBuff("StardustGuardian");
        }
    }

    private void UpdateStealthVisual()
    {
        if (PlayerModel == null) return;
        bool vortexActive = Equipment.HasVortexSet && _vortexStealthActive && _stealth < 0.999f;
        bool shroomiteActive = IsShroomiteStealthEligible && _shroomiteStealth < 0.999f;
        bool active = vortexActive || shroomiteActive;
        float level = vortexActive ? _stealth : shroomiteActive ? _shroomiteStealth : 1f;
        if (PlayerVoxelAppearance.HasVoxelModel(PlayerModel))
        {
            PlayerVoxelAppearance.ApplyStealth(PlayerModel, active, level);
            return;
        }
        if (!_playerHd2dQuadLookedUp)
        {
            _playerHd2dQuadLookedUp = true;
            _playerHd2dQuad = PlayerModel.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad");
        }
        if (_playerHd2dQuad?.MaterialOverride is StandardMaterial3D mat)
        {
            mat.Transparency = active ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.AlphaScissor;
            mat.AlbedoColor = active ? new Color(0.74f, 0.95f, 1f, Mathf.Lerp(1f, 0.42f, 1f - level)) : Colors.White;
            mat.EmissionEnabled = active;
            mat.Emission = active ? new Color(0.25f, 0.68f, 1.0f) : Colors.Black;
            mat.EmissionEnergyMultiplier = active ? 0.45f * (1f - level) : 0f;
        }
    }

    private void UpdateBuffVisuals(float dt)
    {
        if (PlayerModel != null)
            PlayerModel.Visible = ThirdPersonView && !IsDead && (!IsInvisible || _swingTimer > 0f);
        UpdateBuffLight();
        UpdateTorchBlessing(dt);
        UpdateLoveStinkVfx(dt);
        UpdateSightHighlights(dt);
    }

    private void UpdateLoveStinkVfx(float dt)
    {
        bool love = Buffs.HasBuff("Lovestruck");
        bool stinky = Buffs.HasBuff("Stinky");
        if (!love && !stinky)
        {
            _statusBuffVfxTimer = 0f;
            return;
        }
        _statusBuffVfxTimer -= dt;
        if (_statusBuffVfxTimer > 0f) return;
        _statusBuffVfxTimer = 0.28f;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        if (love)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.4f, 3,
                new Color(1f, 0.35f, 0.55f), 1.2f, 0.45f, 0.6f, 0.06f, "flask_lovestruck_vfx");
        if (stinky)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.2f, 4,
                new Color(0.45f, 0.78f, 0.25f), 0.9f, 0.5f, 0.65f, 0.065f, "flask_stinky_vfx");
    }

    private void EnsureInfernoVisuals()
    {
        if (_infernoRing == null)
        {
            var flame = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.62f, 0.18f),
                EmissionEnabled = true,
                Emission = new Color(1f, 0.32f, 0.06f),
                EmissionEnergyMultiplier = 1.9f,
                Roughness = 0.45f,
            };
            _infernoRing = new Node3D { Name = "InfernoRing", Visible = false };
            for (int i = 0; i < 12; i++)
            {
                float angle = i / 12f * Mathf.Tau;
                float radius = 1.45f + (i % 2) * 0.14f;
                float height = 0.14f + (i % 4) * 0.15f;
                float orbRadius = 0.03f + (i % 3) * 0.012f;
                _infernoRing.AddChild(new MeshInstance3D
                {
                    Name = $"InfernoOrb_{i}",
                    Mesh = new SphereMesh { Radius = orbRadius, Height = orbRadius * 2f },
                    MaterialOverride = flame,
                    Position = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            AddChild(_infernoRing);
        }
        if (_infernoLight == null)
        {
            _infernoLight = new OmniLight3D
            {
                Name = "InfernoLight",
                Position = Vector3.Up * 0.8f,
                LightColor = new Color(1f, 0.45f, 0.14f),
                LightEnergy = 1.3f,
                OmniRange = InfernoRadius,
                ShadowEnabled = false,
                Visible = false,
            };
            AddChild(_infernoLight);
        }
    }

    private void UpdateInferno(float dt)
    {
        bool active = InfernoActive;
        if (!active)
        {
            if (_infernoRing != null) _infernoRing.Visible = false;
            if (_infernoLight != null) _infernoLight.Visible = false;
            _infernoDamageTimer = 1f;
            return;
        }
        EnsureInfernoVisuals();
        if (_infernoRing != null)
        {
            _infernoRing.Visible = true;
            float seconds = (float)Time.GetTicksMsec() * 0.001f;
            _infernoRing.Rotation = new Vector3(0f, seconds * 2.4f, 0f);
            float pulse = 1f + 0.035f * Mathf.Sin(seconds * 6f);
            _infernoRing.Scale = new Vector3(pulse, 1f, pulse);
        }
        if (_infernoLight != null) _infernoLight.Visible = true;
        _infernoDamageTimer -= dt;
        if (_infernoDamageTimer > 0f) return;
        _infernoDamageTimer += 1f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (entity == null || entity.IsDead || !GodotObject.IsInstanceValid(entity)) continue;
            if (entity.GlobalPosition.DistanceTo(GlobalPosition) > InfernoRadius) continue;
            entity.TakeDamage(20, Vector3.Zero, 0f, DamageType.Contact);
            InfernoDamageTicks++;
        }
    }

    private void UpdateBuffLight()
    {
        if (!ShineActive && !NightOwlActive)
        {
            if (_buffLight != null) _buffLight.Visible = false;
            return;
        }
        if (_buffLight == null)
        {
            _buffLight = new OmniLight3D
            {
                Name = "BuffLight",
                Position = Vector3.Up * 0.9f,
                ShadowEnabled = false,
            };
            AddChild(_buffLight);
        }
        _buffLight.Visible = true;
        _buffLight.LightColor = new Color(0.8f, 0.93f, 1f);
        _buffLight.LightEnergy = NightOwlActive ? 1.3f : 1.1f;
        _buffLight.OmniRange = NightOwlActive ? 18f : 9f;
    }

    private void UpdateTorchBlessing(float dt)
    {
        if (!Buffs.HasBuff("TorchGodPotion"))
        {
            _torchBlessingTimer = 0f;
            return;
        }
        _torchBlessingTimer += dt;
        if (_torchBlessingTimer < 0.5f) return;
        _torchBlessingTimer = 0f;
        ConvertNearbyTorches();
    }

    /// <summary>Vanilla Torch God's Flavor (buff 376): convert nearby mismatched biome torches to the player's biome style.</summary>
    public int ConvertNearbyTorches()
    {
        var main = _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);
        if (main?.Terrain == null || !IsInsideTree()) return 0;
        int expectedStyle = TorchGodCatalog.ResolveBiomeStyle(main, GlobalPosition);
        Vector3 localPlayer = main.Terrain.ToLocal(GlobalPosition);
        PlacedTorch? candidate = null;
        float bestDistanceSq = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || !GodotObject.IsInstanceValid(torch)) continue;
            if (torch.TorchStyle == expectedStyle) continue;
            Vector3 local = main.Terrain.ToLocal(torch.GlobalPosition);
            if (Mathf.Abs(local.X - localPlayer.X) > 60f || Mathf.Abs(local.Z - localPlayer.Z) > 60f ||
                Mathf.Abs(local.Y - localPlayer.Y) > 37.5f) continue;
            float distanceSq = local.DistanceSquaredTo(localPlayer);
            if (distanceSq < bestDistanceSq)
            {
                bestDistanceSq = distanceSq;
                candidate = torch;
            }
        }
        if (candidate == null) return 0;
        var torchCell = (Vector3I)main.Terrain.ToLocal(candidate.Position).Floor();
        if (main.Network is { SessionActive: true, IsClient: true } clientNet)
            clientNet.RequestTorchState(torchCell, expectedStyle, candidate.IsLit);
        candidate.SetTorchStyle(expectedStyle);
        if (main.Network is { SessionActive: true, IsHosting: true } hostNet)
            hostNet.NotifyHostTorchStateChanged(candidate);
        TorchesConvertedByBlessing++;
        main.Lighting?.MarkDirty();
        return 1;
    }

    private void UpdateLunarArmorState(float dt)
    {
        bool hasVortex = Equipment.HasVortexSet;
        if (!hasVortex)
        {
            _vortexStealthActive = false;
            _stealth = 1f;
        }
        else if (_vortexStealthActive)
            _stealth = Mathf.Max(0f, _stealth - 0.04f * 60f * dt);
        else
            _stealth = Mathf.Min(1f, _stealth + 0.04f * 60f * dt);

        // Vanilla Nebula boosters keep working for their 8s timer even if the set is removed,
        // and downgrade 3 -> 2 -> 1 on expiry via BuffData.DowngradeTo.
        if (dt > 0f)
        {
            int lifeLevel = NebulaLifeLevel;
            if (lifeLevel > 0 && Enable && !IsDead)
            {
                _nebulaLifeCounter += 6f * lifeLevel * 60f * dt;
                while (_nebulaLifeCounter >= 120f)
                {
                    _nebulaLifeCounter -= 120f;
                    if (Health < EffectiveMaxHealth) Health++;
                }
            }
            else if (lifeLevel == 0) _nebulaLifeCounter = 0f;
            int manaLevel = NebulaManaLevel;
            if (manaLevel > 0)
            {
                _nebulaManaCounter += manaLevel * 60f * dt;
                while (_nebulaManaCounter >= 6f)
                {
                    _nebulaManaCounter -= 6f;
                    Mana = Mathf.Min(EffectiveMaxMana, Mana + 1);
                }
            }
            else if (manaLevel == 0) _nebulaManaCounter = 0f;
        }
        _nebulaDropCooldown = Mathf.Max(0f, _nebulaDropCooldown - Mathf.Max(0f, dt));
        SyncStardustGuardian();
        UpdateShroomiteStealth(dt);
        UpdateStealthVisual();
    }
}
