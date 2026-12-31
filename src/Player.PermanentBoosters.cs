using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 permanent booster consumables:
/// - Life Fruit 1291: statLifeMax 400->500 in +5 steps (useTime 30, Item_4).
/// - Vital Crystal / AegisCrystal 5337: lifeRegenTime += 0.2/tick (20% faster natural regen accrual).
/// - Aegis Fruit 5338: statDefense += 4.
/// - Arcane Crystal 5339: mana regeneration adds statManaMax2/50 in UpdateManaRegen.
/// - Galaxy Pearl 5340: luck += 0.03.
/// - Gummy Worm 5341: fishingSkill += 3.
/// - Ambrosia 5342: pickSpeed -= 0.05, tileSpeed/wallSpeed += 0.05.
/// - Artisan Loaf 5326: crafting station adjacency tile range +4.
/// Shimmer items useTime 45 / Item_92; Artisan Loaf DefaultToFood useTime 17 / Item_2.
/// </summary>
public partial class Player
{
    public bool UsedAegisCrystal { get; private set; }
    public bool UsedAegisFruit { get; private set; }
    public bool UsedArcaneCrystal { get; private set; }
    public bool UsedGalaxyPearl { get; private set; }
    public bool UsedGummyWorm { get; private set; }
    public bool UsedAmbrosia { get; private set; }
    public bool AteArtisanBread { get; private set; }

    public int PermanentDefenseBonus => UsedAegisFruit ? 4 : 0;
    public float PermanentHealthRegenTimeMultiplier => UsedAegisCrystal ? 1.2f : 1f;

    /// <summary>
    /// Vanilla UpdateManaRegen: usedArcaneCrystal adds statManaMax2 / 50 to the
    /// base manaRegen (statManaMax2 / 3 + 1). The project uses a simplified continuous
    /// mana cadence, so apply the same relative accumulation bonus to that cadence.
    /// (Vanilla's separate manaRegenDelay -= 0.05/tick branch is not modeled here.)
    /// </summary>
    public float PermanentManaRegenRateMultiplier
    {
        get
        {
            if (!UsedArcaneCrystal) return 1f;
            int maxMana = Math.Max(0, EffectiveMaxMana);
            int baseRegen = maxMana / 3 + 1;
            int arcaneBonus = maxMana / 50;
            return baseRegen > 0 ? (baseRegen + arcaneBonus) / (float)baseRegen : 1f;
        }
    }

    public float PermanentLuckBonus => UsedGalaxyPearl ? 3f / 100f : 0f;
    public int PermanentFishingPowerBonus => UsedGummyWorm ? 3 : 0;
    public float PermanentPickSpeedReduction => UsedAmbrosia ? 0.05f : 0f;
    /// <summary>Vanilla tileSpeed/wallSpeed += 0.05 (project has no tile/wall split).</summary>
    public float PermanentTileSpeedBonus => UsedAmbrosia ? 0.05f : 0f;
    /// <summary>Vanilla +4 tile crafting station region: 4 * 0.5 world units per tile.</summary>
    public float PermanentCraftingStationRangeBonus => AteArtisanBread ? 2.0f : 0f;

    /// <summary>Bounded metadata/test accessors (GDScript cannot access internal Inventory property).</summary>
    public int SelectedItemCategoryForTest => (int)(Inventory.SelectedItem?.Type?.Category ?? ItemCategory.Material);
    public bool SelectedItemIsConsumableForTest => Inventory.SelectedItem?.Type?.IsConsumable ?? false;
    public int SelectedItemMaxStackForTest => Inventory.SelectedItem?.Type?.MaxStack ?? 0;
    public int EquipmentPermanentDefenseBonusForTest => Equipment.PermanentDefenseBonus;

    public void SyncPermanentBoosterStats()
    {
        // Equipment is per-loadout; permanent defense must apply after any loadout switch.
        foreach (var loadout in Loadouts)
            loadout.PermanentDefenseBonus = PermanentDefenseBonus;
    }

    public void RestorePermanentBoosters(bool aegisCrystal, bool aegisFruit, bool arcaneCrystal,
        bool galaxyPearl, bool gummyWorm, bool ambrosia, bool artisanBread)
    {
        UsedAegisCrystal = aegisCrystal;
        UsedAegisFruit = aegisFruit;
        UsedArcaneCrystal = arcaneCrystal;
        UsedGalaxyPearl = galaxyPearl;
        UsedGummyWorm = gummyWorm;
        UsedAmbrosia = ambrosia;
        AteArtisanBread = artisanBread;
        SyncPermanentBoosterStats();
    }

    public void ResetPermanentBoostersForTest()
    {
        RestorePermanentBoosters(false, false, false, false, false, false, false);
    }

    /// <summary>Passive health/mana regeneration step shared by _Process and tests.</summary>
    private void TickNaturalHealthAndManaRegen(float dt)
    {
        if (Health < EffectiveMaxHealth)
        {
            float hpInterval = NaturalHealthRegenInterval;
            _hpRegenTimer += dt * PermanentHealthRegenTimeMultiplier;
            if (_hpRegenTimer >= hpInterval)
            {
                _hpRegenTimer = 0f;
                Health = Math.Min(EffectiveMaxHealth, Health + 1);
            }
        }
        if (Health < EffectiveMaxHealth && Equipment.TotalLifeRegenBonus > 0f)
        {
            // Old One's Army armor lifeRegen stat: +1 HP per 2 lifeRegen points per second.
            _armorLifeRegenAccumulator += dt * Equipment.TotalLifeRegenBonus * 0.5f;
            int heal = (int)_armorLifeRegenAccumulator;
            if (heal > 0)
            {
                _armorLifeRegenAccumulator -= heal;
                Health = Math.Min(EffectiveMaxHealth, Health + heal);
            }
        }
        if (Mana < EffectiveMaxMana)
        {
            _manaRegenTimer += dt * PermanentManaRegenRateMultiplier;
            if (_manaRegenTimer >= 0.45f)
            {
                _manaRegenTimer = 0f;
                Mana = Math.Min(EffectiveMaxMana, Mana + 1);
            }
        }
    }

    public void AdvanceNaturalRegenForTest(float seconds)
    {
        if (seconds > 0f) TickNaturalHealthAndManaRegen(seconds);
    }

    private bool TryUsePermanentBoosterItem(ItemStack selected)
    {
        string? itemId = selected.ItemId;
        if (string.IsNullOrEmpty(itemId)) return false;
        bool booster = itemId is "LifeFruit" or "AegisCrystal" or "AegisFruit" or
            "ArcaneCrystal" or "GalaxyPearl" or "GummyWorm" or "Ambrosia" or "ArtisanLoaf";
        if (!booster) return false;
        if (_useCooldown > 0f) return true;

        switch (itemId)
        {
            case "LifeFruit":
                if (HealthMax < 400 || HealthMax >= 500) return true;
                ApplyPermanentBoosterUse(itemId, "Item_4", 30f / 60f);
                HealthMax += 5;
                Health = Math.Min(EffectiveMaxHealth, Health + 5);
                return true;

            case "AegisCrystal":
                if (UsedAegisCrystal) return true;
                UsedAegisCrystal = true;
                SyncPermanentBoosterStats();
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "AegisFruit":
                if (UsedAegisFruit) return true;
                UsedAegisFruit = true;
                SyncPermanentBoosterStats();
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "ArcaneCrystal":
                if (UsedArcaneCrystal) return true;
                UsedArcaneCrystal = true;
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "GalaxyPearl":
                if (UsedGalaxyPearl) return true;
                UsedGalaxyPearl = true;
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "GummyWorm":
                if (UsedGummyWorm) return true;
                UsedGummyWorm = true;
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "Ambrosia":
                if (UsedAmbrosia) return true;
                UsedAmbrosia = true;
                ApplyPermanentBoosterUse(itemId, "Item_92", 45f / 60f);
                return true;

            case "ArtisanLoaf":
                if (AteArtisanBread) return true;
                AteArtisanBread = true;
                ApplyPermanentBoosterUse(itemId, "Item_2", 17f / 60f);
                return true;

            default:
                return false;
        }
    }

    private void ApplyPermanentBoosterUse(string itemId, string sound, float cooldown)
    {
        PlayItemUseOrSound(itemId, sound, -4f, 0.05f);
        _useCooldown = Mathf.Max(_useCooldown, cooldown);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
    }

    /// <summary>.plr save/load round-trip check for all permanent booster flags and defense.</summary>
    public bool VerifyPermanentBoosterSaveRoundTripForTest(string playerName)
    {
        var file = new PlrFile();
        try
        {
            file.Save(playerName, this);
            ResetPermanentBoostersForTest();
            HealthMax = 100;
            file.Load(playerName, this);
            return UsedAegisCrystal && UsedAegisFruit && UsedArcaneCrystal &&
                UsedGalaxyPearl && UsedGummyWorm && UsedAmbrosia && AteArtisanBread &&
                PermanentDefenseBonus == 4 && Equipment.PermanentDefenseBonus == 4 &&
                HealthMax == 500;
        }
        finally
        {
            PlrFile.DeletePlayer(playerName);
        }
    }
}
