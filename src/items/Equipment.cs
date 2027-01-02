using System;
using System.Collections.Generic;
using System.Linq;
using Terraria3D.buffs;

namespace Terraria3D.items;

/// <summary>
/// Player equipment slots — armor, accessories, vanity, and special equipment.
/// Follows Terraria's layout: 3 armor, 5 accessories, 3 vanity armor,
/// 5 vanity accessories, 5 equipment (pet/light/minecart/mount/hook).
/// </summary>
public class Equipment
{
    public static int ArmorRow(string id)
    {
        int catalogRow = PlayerAppearance.ArmorSlot(id);
        if (catalogRow >= 0) return catalogRow;
        int devRow = DeveloperArmorCatalog.ArmorRow(id);
        if (devRow >= 0) return devRow;
        if (id is "AncientShadowScalemail") return 1;
        if (id is "AncientHallowedMask" or "AncientHallowedHeadgear" or "AncientHallowedHood" or
            "AncientBattleArmorHat") return 0;
        if (id is "AncientBattleArmorShirt") return 1;
        if (id is "AncientBattleArmorPants") return 2;
        if (id is "AnglerHat") return 0;
        if (id is "MiningShirt" or "AnglerVest") return 1;
        if (id is "MiningPants" or "AnglerPants") return 2;
        if (id is "Goggles" or "GreenCap" or "UpgradedMiningHead" or "UpgradedFishingHead") return 0;
        if (id is "Gi" or "DeadMansSweater" or "FlinxFurCoat" or "UpgradedMiningBody" or "UpgradedFishingBody") return 1;
        if (id is "MoonLordLegs" or "UpgradedMiningLegs" or "UpgradedFishingLegs") return 2;
        if (id is "SpiderMask" or "NinjaHood" or "EskimoHood" or "PinkEskimoHood" or "RainHat") return 0;
        if (id is "NinjaShirt" or "EskimoCoat" or "PinkEskimoCoat" or "RainCoat") return 1;
        if (id is "NinjaPants" or "EskimoPants" or "PinkEskimoPants") return 2;
        if (id is "ApprenticeHat" or "SquireGreatHelm" or "HuntressWig" or "MonkBrows" or
            "ApprenticeAltHead" or "SquireAltHead" or "HuntressAltHead" or "MonkAltHead") return 0;
        if (id is "ApprenticeRobe" or "SquirePlating" or "HuntressJerkin" or "MonkShirt" or
            "ApprenticeAltShirt" or "SquireAltShirt" or "HuntressAltShirt" or "MonkAltShirt") return 1;
        if (id is "ApprenticeTrousers" or "SquireGreaves" or "HuntressPants" or "MonkPants" or
            "ApprenticeAltPants" or "SquireAltPants" or "HuntressAltPants" or "MonkAltPants") return 2;
        if (id is "CobaltHat" or "CobaltHelmet" or "CobaltMask" or "PalladiumMask" or "PalladiumHelmet" or "PalladiumHeadgear" or "MythrilHood" or "MythrilHelmet" or "MythrilHat" or "OrichalcumMask" or "OrichalcumHelmet" or "OrichalcumHeadgear" or "AdamantiteHeadgear" or "AdamantiteHelmet" or "AdamantiteMask" or "TitaniumMask" or "TitaniumHelmet" or "TitaniumHeadgear") return 0;
        if (id is "ShadowHelmet" or "CrimsonHelmet" or "JungleHat" or "BeeHeadgear" or "NecroHelmet" or "ObsidianHelm" or "SpookyHelmet" or "TikiMask" or "FossilHelm") return 0;
        if (id is "ShadowScalemail" or "CrimsonScalemail" or "JungleShirt" or "BeeBreastplate" or "NecroBreastplate" or "ObsidianShirt" or "SpookyBreastplate" or "TikiShirt" or "FossilShirt") return 1;
        if (id is "ShadowGreaves" or "CrimsonGreaves" or "JunglePants" or "BeeGreaves" or "NecroGreaves" or "ObsidianPants" or "SpookyLeggings" or "TikiPants" or "FossilPants") return 2;
        if (id is "HallowedHeadgear" or "HallowedMask" or "HallowedHood" or
            "ChlorophyteMask" or "ChlorophyteHeadgear" or "ChlorophyteVisor" or
            "ShroomiteHeadgear" or "ShroomiteMask" or "SpectreHood" or "SpectreMask") return 0;
        if (id is "TurtleScaleMail" or "BeetleScaleMail" or "BeetleShell" or "SpectreRobe") return 1;
        if (id is "SpectrePants") return 2;
        if (id is "WizardHat" or "MagicHat") return 0;
        if (id is "AmethystRobe" or "TopazRobe" or "SapphireRobe" or "EmeraldRobe" or
            "RubyRobe" or "DiamondRobe" or "AmberRobe" or "GypsyRobe") return 1;
        if (id == "MeteorSuit") return 1;
        if (id is "Eyebrella" or "DizzyHat") return 0;
        if (id is "ScarecrowHat" or "ElfHat" or "JackOLanternMask" or "MartianCostumeMask" or
            "MartianUniformHelmet" or "SailorHat" or "EyePatch" or "BuccaneerBandana") return 0;
        if (id is "ScarecrowShirt" or "ElfShirt" or "MartianCostumeShirt" or "MartianUniformTorso" or
            "SailorShirt" or "BuccaneerShirt") return 1;
        if (id is "ScarecrowPants" or "ElfPants" or "MartianCostumePants" or "MartianUniformPants" or
            "SailorPants" or "BuccaneerPants") return 2;
        return id.EndsWith("Helmet", StringComparison.OrdinalIgnoreCase) ? 0 :
            id.EndsWith("Breastplate", StringComparison.OrdinalIgnoreCase) ||
            id.EndsWith("Chestplate", StringComparison.OrdinalIgnoreCase) ||
            id.EndsWith("Chainmail", StringComparison.OrdinalIgnoreCase) ||
            id.EndsWith("PlateMail", StringComparison.OrdinalIgnoreCase) ? 1 :
            id.EndsWith("Greaves", StringComparison.OrdinalIgnoreCase) ||
            id.EndsWith("Leggings", StringComparison.OrdinalIgnoreCase) ? 2 : -1;
    }

    // ── Armor slots (3) ───────────────────────────────────────────────

    public ItemStack HeadArmor { get; set; } = ItemStack.Empty;
    public ItemStack BodyArmor { get; set; } = ItemStack.Empty;
    public ItemStack LegsArmor { get; set; } = ItemStack.Empty;

    // ── Accessory slots (5 base + Demon Heart slot 5 + Master Mode slot 6) ──

    public ItemStack[] Accessories { get; }
    public bool[] HiddenAccessories { get; } = new bool[AccessorySlotCount];
    private const int AccessorySlotCount = 7;
    public const int BaseAccessorySlotCount = 5;

    /// <summary>
    /// Vanilla Player.IsItemSlotUnlockedAndUsable for armor slots 8/18 (Demon Heart,
    /// requires extraAccessory + Expert/Master) and 9/19 (Master Mode slot, Master only).
    /// </summary>
    public bool DemonHeartUnlocked { get; set; }
    public bool MasterModeSlotUnlocked { get; set; }
    public bool IsAccessorySlotUsable(int index) =>
        index >= 0 && index < BaseAccessorySlotCount ||
        (index == 5 && DemonHeartUnlocked) ||
        (index == 6 && MasterModeSlotUnlocked);

    /// <summary>Equipped functional accessories in unlocked slots only.</summary>
    public IEnumerable<ItemStack> EnumerateActiveAccessories()
    {
        for (int i = 0; i < Accessories.Length; i++)
            if (IsAccessorySlotUsable(i)) yield return Accessories[i];
    }

    // ── Vanity / Social slots (visual override, no stats) ─────────────

    public ItemStack[] VanityArmor { get; }
    public ItemStack[] VanityAccessories { get; }
    private const int VanityArmorCount = 3;
    private const int VanityAccessoryCount = 7;

    // ── Equipment slots (5 special) ───────────────────────────────────

    public ItemStack Pet { get; set; } = ItemStack.Empty;
    public ItemStack LightPet { get; set; } = ItemStack.Empty;
    public ItemStack Minecart { get; set; } = ItemStack.Empty;
    public ItemStack Mount { get; set; } = ItemStack.Empty;
    public ItemStack Hook { get; set; } = ItemStack.Empty;

    // ── Constructor ───────────────────────────────────────────────────

    public Equipment()
    {
        Accessories = new ItemStack[AccessorySlotCount];
        VanityArmor = new ItemStack[VanityArmorCount];
        VanityAccessories = new ItemStack[VanityAccessoryCount];

        for (int i = 0; i < AccessorySlotCount; i++) Accessories[i] = ItemStack.Empty;
        for (int i = 0; i < VanityArmorCount; i++) VanityArmor[i] = ItemStack.Empty;
        for (int i = 0; i < VanityAccessoryCount; i++) VanityAccessories[i] = ItemStack.Empty;
    }

    // ── Computed stats ────────────────────────────────────────────────

    // Non-equipment buff stats applied by BuffManager.Process through Player.Equipment.
    // Kept private so Player.cs WIP remains untouched while WellFed/crit/damage stats flow
    // through the existing Total* properties consumed by Player damage and crit formulas.
    private BuffEffect _buffEffects = new();
    public void ApplyBuffEffects(BuffEffect? effects) => _buffEffects = effects ?? new BuffEffect();
    public BuffEffect ActiveBuffEffects => _buffEffects;

    // Vanilla Player.UpdateEquips skyStoneEffects and UpdateBuffs buff 28 (Werewolf)
    // are time/transform dependent; Player.CelestialAccessories feeds these each frame.
    private bool _worldDayTime = true;
    private bool _worldSolarEclipse;
    private bool _werewolfTransform;
    private bool _mermanTransform;
    public void SetWorldTime(bool dayTime, bool solarEclipse)
    {
        _worldDayTime = dayTime;
        _worldSolarEclipse = solarEclipse;
    }
    public void SetTransformState(bool werewolf, bool merman)
    {
        _werewolfTransform = werewolf;
        _mermanTransform = merman;
    }
    public bool WorldDayTime => _worldDayTime;
    public bool WorldSolarEclipse => _worldSolarEclipse;
    public bool WerewolfTransform => _werewolfTransform;
    public bool MermanTransform => _mermanTransform;

    /// <summary>
    /// Vanilla Player.UpdateEquips wolfAcc: Moon Charm (485), Moon Shell (861),
    /// Celestial Shell (3110).
    /// </summary>
    public bool HasWolfAccessory => HasAccessory("MoonCharm") || HasAccessory("MoonShell") ||
        HasAccessory("CelestialShell");

    /// <summary>
    /// Vanilla Player.UpdateEquips accMerman: Neptune's Shell (497), Moon Shell (861),
    /// Celestial Shell (3110).
    /// </summary>
    public bool HasMermanAccessory => HasAccessory("NeptunesShell") || HasAccessory("MoonShell") ||
        HasAccessory("CelestialShell");

    /// <summary>
    /// Vanilla Player.UpdateEquips skyStoneEffects: Celestial Stone (1865) and Celestial
    /// Shell (3110) always; Sun Stone (899) during dayTime; Moon Stone (900) at night or
    /// during a Solar Eclipse. Multiple sources do not stack (boolean flag).
    /// </summary>
    public bool SkyStoneActive =>
        HasAccessory("CelestialStone") || HasAccessory("CelestialShell") ||
        (HasAccessory("SunStone") && _worldDayTime) ||
        (HasAccessory("MoonStone") && (!_worldDayTime || _worldSolarEclipse));

    /// <summary>Vanilla hideWolf/hideMerman: a hidden transformation accessory hides its visual.</summary>
    public bool HideWolfVisual
    {
        get
        {
            for (int i = 0; i < Accessories.Length && i < HiddenAccessories.Length; i++)
            {
                if (!IsAccessorySlotUsable(i)) continue;
                var acc = Accessories[i];
                if (!HiddenAccessories[i] || acc == null || acc.IsEmpty) continue;
                if (acc.ItemId is "MoonCharm" or "MoonShell" or "CelestialShell") return true;
            }
            return false;
        }
    }

    public bool HideMermanVisual
    {
        get
        {
            for (int i = 0; i < Accessories.Length && i < HiddenAccessories.Length; i++)
            {
                if (!IsAccessorySlotUsable(i)) continue;
                var acc = Accessories[i];
                if (!HiddenAccessories[i] || acc == null || acc.IsEmpty) continue;
                if (acc.ItemId is "NeptunesShell" or "MoonShell" or "CelestialShell") return true;
            }
            return false;
        }
    }

    public bool WerewolfVisual => _werewolfTransform && !HideWolfVisual;
    public bool MermanVisual => _mermanTransform && !HideMermanVisual;

    /// <summary>Vanilla permanent Aegis Fruit +4 defense fed by Player.SyncPermanentBoosterStats.</summary>
    public int PermanentDefenseBonus { get; set; }

    /// <summary>Total defense from all equipped armor and accessories.</summary>
    public int TotalDefense => ComputeDefense();

    /// <summary>Cumulative damage bonus from equipment (including Menacing-style prefixes).</summary>
    public float TotalDamageBonus => ComputeBonus(i => i.DamageBonus) +
        SumAccessoryPrefix(info => info.DamageMult - 1f);

    /// <summary>Cumulative speed bonus from equipment (including Quick-style prefixes).</summary>
    public float TotalSpeedBonus => ComputeBonus(i => i.SpeedBonus) +
        SumAccessoryPrefix(info => info.MoveSpeedBonus) + (HasNinjaSet ? 0.20f : 0f) +
        (HasAdamantiteMeleeSet ? 0.20f : 0f) +
        (_werewolfTransform ? 0.05f : 0f) +
        (HasAccessory("TerrasparkBoots") ? 0.08f : 0f) +
        (HasSoaringInsignia ? 0.075f : 0f);

    /// <summary>Extra health from equipment.</summary>
    public int TotalHealthBonus => ComputeBonus(i => i.HealthBonus);

    /// <summary>Extra mana from equipment (including Arcane-style prefixes and Magic Hat robe set).</summary>
    public int TotalManaBonus => ComputeBonus(i => i.ManaBonus) +
        (int)SumAccessoryPrefix(info => info.ManaBonus) + (HasMagicHatRobeSet ? 60 : 0);

    /// <summary>
    /// Vanilla Player.UpdateEquips pickSpeed reductions from mining armor pieces and
    /// chiselSpeed accessories: Mining Shirt/Pants and Prospector Body/Legs (items 410,
    /// 411, 5589, 5590) each subtract 0.1; Ancient Chisel (4056) or Hand Of Creation
    /// (5126) sets chiselSpeed once and subtracts 0.25 (they do not stack with each other).
    /// </summary>
    public float PickSpeedReduction
    {
        get
        {
            float reduction = 0f;
            if (HeadArmor?.ItemId is "MiningShirt" or "MiningPants" or "UpgradedMiningBody" or "UpgradedMiningLegs")
                reduction += 0.1f;
            if (BodyArmor?.ItemId is "MiningShirt" or "MiningPants" or "UpgradedMiningBody" or "UpgradedMiningLegs")
                reduction += 0.1f;
            if (LegsArmor?.ItemId is "MiningShirt" or "MiningPants" or "UpgradedMiningBody" or "UpgradedMiningLegs")
                reduction += 0.1f;
            if (HasChiselSpeed)
                reduction += 0.25f;
            if (HasMiningSet)
                reduction += 0.1f;
            if (SkyStoneActive)
                reduction += 0.15f;
            return reduction;
        }
    }

    public bool HasChiselSpeed => HasAccessory("AncientChisel") || HasAccessory("HandOfCreation");

    /// <summary>
    /// Vanilla Player.UpdateEquips quiver flags (Items 1321 Magic Quiver,
    /// 4002 Molten Quiver, 4006 Stalker's Quiver, 6181 Phoenix Quiver).
    /// </summary>
    public static bool IsQuiverAccessoryId(string? itemId) =>
        itemId is "MagicQuiver" or "StalkersQuiver" or "MoltenQuiver" or "PhoenixQuiver";

    public int EquippedQuiverCount
    {
        get
        {
            int count = 0;
            foreach (var acc in EnumerateActiveAccessories())
            {
                if (acc != null && !acc.IsEmpty && IsQuiverAccessoryId(acc.ItemId))
                    count++;
            }
            return count;
        }
    }

    public bool HasMagicQuiver => EquippedQuiverCount > 0;
    public bool HasMoltenQuiver => HasAccessory("MoltenQuiver") || HasAccessory("PhoenixQuiver");
    public bool HasPhoenixQuiver => HasAccessory("PhoenixQuiver");
    public bool HasHarpyCharm => HasAccessory("HarpyCharm");
    public bool HasSeraphNecklace => HasAccessory("SeraphNecklace");
    public bool HasHarpyCharmAccessory =>
        HasAccessory("HarpyCharm") || HasAccessory("SeraphNecklace") || HasAccessory("PhoenixQuiver");
    /// <summary>Vanilla deprecated internal accessory 6160 (still grants its effect if equipped).</summary>
    public bool HasSharpBarb => HasAccessory("SharpBarb");

    /// <summary>Vanilla arrowDamageAdditiveStack: +0.1 per equipped quiver.</summary>
    public float ArrowDamageAdditiveStack => EquippedQuiverCount * 0.1f;

    public static bool IsArrowFamilyAmmoKind(string? ammoKind) =>
        ammoKind is "arrow" or "stake";

    /// <summary>
    /// Vanilla PickAmmo magicQuiver branch: independent 1/5 no-consume roll for
    /// Arrow/Stake ammo only; bullets/rockets/specialist ammo never benefit.
    /// </summary>
    public float GetAmmoSaveChanceForAmmo(string ammoKind)
    {
        float baseChance = Math.Clamp(TotalAmmoSaveChance, 0f, 1f);
        float quiverChance = HasMagicQuiver && IsArrowFamilyAmmoKind(ammoKind) ? 0.2f : 0f;
        return 1f - (1f - baseChance) * (1f - quiverChance);
    }

    public float TotalRangedDamageBonus => ComputeBonusExcludingQuivers(i => i.RangedDamageBonus) +
        (HasPumpkinSet ? 0.10f : 0f) + (HasCrystalAssassinSet ? 0.10f : 0f) +
        _buffEffects.DamageMultiplier + (SkyStoneActive ? 0.10f : 0f);
    public int TotalRangedCritBonus => ComputeBonus(i => i.RangedCritBonus) +
        (HasHarpyCharm ? 5 : 0) + (HasSharpBarb ? 8 : 0) + (HasNecroSet ? 10 : 0) +
        (HasCrystalAssassinSet ? 10 : 0) +
        (SkyStoneActive ? 2 : 0) +
        _buffEffects.CritBonus + AccessoryPrefixCritBonus;
    public float TotalMagicDamageBonus => ComputeBonus(i => i.MagicDamageBonus) +
        (HasPumpkinSet ? 0.10f : 0f) + (HasCrystalAssassinSet ? 0.10f : 0f) +
        _buffEffects.DamageMultiplier + _buffEffects.MagicDamageBonus + (SkyStoneActive ? 0.10f : 0f);
    public int TotalMagicCritBonus => ComputeBonus(i => i.MagicCritBonus) + (HasWizardRobeSet ? 10 : 0) +
        (HasCrystalAssassinSet ? 10 : 0) + _buffEffects.CritBonus + AccessoryPrefixCritBonus + (SkyStoneActive ? 2 : 0);
    public float TotalMeleeDamageBonus => ComputeBonus(i => i.MeleeDamageBonus) +
        (HasPumpkinSet ? 0.10f : 0f) + (HasMoltenSet ? 0.10f : 0f) + (HasCrystalAssassinSet ? 0.10f : 0f) +
        _buffEffects.DamageMultiplier + _buffEffects.MeleeDamageBonus + (SkyStoneActive ? 0.10f : 0f) + (_werewolfTransform ? 0.051f : 0f);
    public int TotalMeleeCritBonus => ComputeBonus(i => i.MeleeCritBonus) + (HasMythrilMeleeSet ? 10 : 0) +
        (HasCrystalAssassinSet ? 10 : 0) + _buffEffects.CritBonus + _buffEffects.MeleeCritBonus + AccessoryPrefixCritBonus + (SkyStoneActive ? 2 : 0) + (_werewolfTransform ? 2 : 0);
    public int AccessoryPrefixCritBonus => (int)SumAccessoryPrefix(info => info.AllCritBonus);
    public float TotalMeleeSpeedBonus => ComputeBonus(i => i.MeleeSpeedBonus) +
        (HasCobaltMeleeSet ? 0.15f : 0f) + (HasAdamantiteMeleeSet ? 0.20f : 0f) +
        _buffEffects.MeleeSpeedBonus +
        SumAccessoryPrefix(info => info.MeleeSpeedBonus) + (SkyStoneActive ? 0.10f : 0f) +
        (_werewolfTransform ? 0.051f : 0f);
    public float TotalLifeRegenBonus => ComputeBonus(i => i.LifeRegenBonus) +
        (SkyStoneActive ? 2f : 0f) + (_werewolfTransform ? 1f : 0f);

    /// <summary>Vanilla dd2Accessory flag: any of the four Old One's Army accessories grants +1 sentry and +10% summon once.</summary>
    public bool HasDd2Accessory =>
        EnumerateActiveAccessories().Any(a => a != null && !a.IsEmpty && a.ItemId is
            "ApprenticeScarf" or "SquireShield" or "HuntressBuckler" or "MonkBelt");

    /// <summary>Vanilla Player.UpdateEquips accDivingHelm: Diving Helmet head armor (268),
    /// Diving Gear (394), Jellyfish Diving Gear (1860), Arctic Diving Gear (1861).</summary>
    public bool HasDivingHelmetEffect =>
        HeadArmor?.ItemId == "DivingHelmet" ||
        HasAccessory("DivingGear") ||
        HasAccessory("JellyfishDivingGear") ||
        HasAccessory("ArcticDivingGear");

    /// <summary>Vanilla Player.UpdateVisibleAccessory item 5075 sets hasRainbowCursor while
    /// visible in a functional (not hidden) or vanity accessory slot.</summary>
    public bool HasRainbowCursor
    {
        get
        {
            for (int i = 0; i < Accessories.Length; i++)
            {
                if (!IsAccessorySlotUsable(i) || HiddenAccessories[i]) continue;
                var acc = Accessories[i];
                if (!acc.IsEmpty && acc.ItemId == "RainbowCursor") return true;
            }
            for (int i = 0; i < VanityAccessories.Length; i++)
            {
                var acc = VanityAccessories[i];
                if (!acc.IsEmpty && acc.ItemId == "RainbowCursor") return true;
            }
            return false;
        }
    }

    /// <summary>Vanilla Player.UpdateEquips first functional wingSlot found in active accessory slots.</summary>
    public bool TryGetActiveWing(out WingDefinition wing)
    {
        foreach (var stack in EnumerateActiveAccessories())
        {
            if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            if (WingCatalog.TryGet(stack.ItemId, out wing)) return true;
        }
        wing = default;
        return false;
    }

    public bool HasWingAccessory => TryGetActiveWing(out _);

    public int ActiveWingSlot => TryGetActiveWing(out var wing) ? wing.WingSlot : 0;

    /// <summary>Vanilla empressBrooch (EmpressFlightBooster 4989): Soaring Insignia.</summary>
    public bool HasSoaringInsignia => HasAccessory(WingCatalog.EmpressFlightBoosterItemId);

    /// <summary>Vanilla Player.UpdateEquips scope accessory ids 1300 / 1858 / 4005.</summary>
    public bool HasScopeAccessory =>
        HasAccessory(VanillaScopeRules.RifleScopeItemId) ||
        HasAccessory(VanillaScopeRules.SniperScopeItemId) ||
        HasAccessory(VanillaScopeRules.ReconScopeItemId);

    /// <summary>Vanilla 1.4.6.2 sentry-sling accessories (items 6172/6175/6176/6177) allow carrying sentries.</summary>
    public bool HasSentryBackpack => EnumerateActiveAccessories().Any(a => a != null && !a.IsEmpty && a.ItemId is
        "HeavySling" or "ScoutSling" or "TemplarSling" or "RoyalGuardHarness");
    /// <summary>Templar's Sling: vanilla accGolemSentryBackpack grants sentries a 10% crit chance.</summary>
    public bool HasGolemSentryBackpack => HasAccessory("TemplarSling");
    public int AggroReduction => (HasAccessory("ScoutSling") ? 400 : 0) +
        (HasAccessory("StalkersQuiver") ? 400 : 0) +
        (HasAccessory("ArcaneFlower") ? 400 : 0) +
        (HasAccessory("PutridScent") ? 400 : 0) +
        (HasAccessory("ReconScope") ? 400 : 0);

    /// <summary>Vanilla aggro += 400 accessories: Flesh Knuckles, Berserker's Glove, Hero Shield.</summary>
    public int AggroIncrease => (HasAccessory("FleshKnuckles") ? 400 : 0) +
        (HasAccessory("BerserkerGlove") ? 400 : 0) +
        (HasAccessory("HeroShield") ? 400 : 0);

    /// <summary>Net vanilla aggro offset (positive = more likely targeted, negative = less).</summary>
    public int AggroOffset => AggroIncrease - AggroReduction;

    /// <summary>
    /// Vanilla Player.cs:10881-11014 armor piece aggro bonuses:
    /// TurtleHelmet/TurtleScaleMail/TurtleLeggings +250 each;
    /// BeetleHelmet/BeetleLeggings +250 each, BeetleShell +400, BeetleScaleMail +0;
    /// SolarFlareHelmet/SolarFlareBreastplate/SolarFlareLeggings +300 each.
    /// </summary>
    public int ArmorAggroIncrease =>
        ArmorPieceAggro(HeadArmor?.ItemId) +
        ArmorPieceAggro(BodyArmor?.ItemId) +
        ArmorPieceAggro(LegsArmor?.ItemId);

    private static int ArmorPieceAggro(string? itemId) => itemId switch
    {
        "TurtleHelmet" or "TurtleScaleMail" or "TurtleLeggings" => 250,
        "BeetleHelmet" or "BeetleLeggings" => 250,
        "BeetleShell" => 400,
        "SolarFlareHelmet" or "SolarFlareBreastplate" or "SolarFlareLeggings" => 300,
        _ => 0,
    };

    /// <summary>Combined equipment aggro offset including accessories and armor pieces.</summary>
    public int TotalEquipmentAggroOffset => AggroOffset + ArmorAggroIncrease;

    /// <summary>Vanilla Royal Gel accessory (Item 3090).</summary>
    public bool HasRoyalGel => HasAccessory("RoyalGel");

    /// <summary>
    /// Vanilla Player.UpdateEquips minionKB: Hercules Beetle (1167) +2, Papyrus Scarab (1864)
    /// +2 (each stacks); added to summon/whip knockback and minion hit knockback.
    /// </summary>
    public int MinionKnockbackBonus => (HasAccessory("HerculesBeetle") ? 2 : 0) +
        (HasAccessory("PapyrusScarab") ? 2 : 0);

    /// <summary>Vanilla manaFlower flag: Mana Flower (555), Magnet Flower (4000), Arcane Flower (3991).</summary>
    public bool HasManaFlower => HasAccessory("ManaFlower") || HasAccessory("MagnetFlower") ||
        HasAccessory("ArcaneFlower");

    /// <summary>Vanilla manaMagnet flag: Celestial Magnet (2219), Celestial Emblem (2220),
    /// Celestial Cuffs (2221), Magnet Flower (4000).</summary>
    public bool HasManaMagnet => HasAccessory("CelestialMagnet") || HasAccessory("CelestialEmblem") ||
        HasAccessory("CelestialCuffs") || HasAccessory("MagnetFlower");

    /// <summary>Vanilla magicCuffs flag: Magic Cuffs (1595), Celestial Cuffs (2221).</summary>
    public bool HasMagicCuffs => HasAccessory("MagicCuffs") || HasAccessory("CelestialCuffs");

    /// <summary>
    /// Vanilla Player.UpdateEquips longInvince accessory flags: Cross Necklace (554),
    /// Star Veil (862), Seraph Necklace (6180), Crossed Heart Necklace (6187).
    /// </summary>
    public bool HasLongInvince => HasAccessory("CrossNecklace") || HasAccessory("StarVeil") ||
        HasAccessory("SeraphNecklace") || HasAccessory("CrossedHeartNecklace");

    /// <summary>
    /// Vanilla Player.UpdateEquips panic flags: Panic Necklace (1290),
    /// Sweetheart Necklace (1578), Crossed Heart Necklace (6187).
    /// </summary>
    public bool HasPanicAccessory => HasAccessory("PanicNecklace") ||
        HasAccessory("SweetheartNecklace") || HasAccessory("CrossedHeartNecklace");

    /// <summary>
    /// Vanilla Player.UpdateEquips honeyCombItem flags: Honey Comb (1132),
    /// Sweetheart Necklace (1578), Bee Cloak (1247), Stinger Necklace (4007),
    /// Sweet Barb (6184), Honey Balloon (1249), Amber Horseshoe Balloon (3251).
    /// </summary>
    public bool HasHoneyCombRetaliation => HasAccessory("HoneyComb") ||
        HasAccessory("SweetheartNecklace") || HasAccessory("BeeCloak") ||
        HasAccessory("StingerNecklace") || HasAccessory("SweetBarb") ||
        HasAccessory("HoneyBalloon") || HasAccessory("BalloonHorseshoeHoney");

    /// <summary>Vanilla Hive Backpack (3333) strongBees flag.</summary>
    public bool HasHiveBackpack => HasAccessory("HiveBackpack");

    /// <summary>
    /// Vanilla accPoisonBarb sources: Poison Barb (6165), Sweet Barb (6184),
    /// Catalyst Band (6185). Arrow hits apply Poisoned for 90 ticks.
    /// </summary>
    public bool HasPoisonBarb => HasAccessory("PoisonBarb") || HasAccessory("SweetBarb") ||
        HasAccessory("CatalystBand");

    /// <summary>Vanilla accHoneyedBarb: Sweet Barb (6184) arrow hits can spawn bees.</summary>
    public bool HasHoneyedBarb => HasAccessory("SweetBarb");

    /// <summary>
    /// Vanilla Player.armorPenetration accessory contributions: Stinger Necklace (4007)
    /// and Shark Tooth Necklace (3212) each add +5 and stack additively.
    /// </summary>
    public int AccessoryArmorPenetration =>
        (HasAccessory("SharkToothNecklace") ? 5 : 0) + (HasAccessory("StingerNecklace") ? 5 : 0);

    /// <summary>
    /// Vanilla Player.UpdateEquips accSnakeBand sources: Snake Band (6157),
    /// Ouroboros Ring (6162), Druidic Serpent Cloak (6186). Does not stack.
    /// </summary>
    public bool HasSnakeBand => HasAccessory("SnakeBand") ||
        HasAccessory("OuroborosRing") || HasAccessory("DruidicSerpentCloak");

    /// <summary>
    /// Vanilla Player.UpdateEquips pStone sources: Philosopher's Stone (535),
    /// Charm of Myths (860), Catalyst Band (6185).
    /// </summary>
    public bool HasPhilosopherStoneEffect => HasAccessory("PhilosophersStone") ||
        HasAccessory("CharmofMyths") || HasAccessory("CatalystBand");

    /// <summary>Vanilla Catalyst Band (6185) catalystBand flag.</summary>
    public bool HasCatalystBand => HasAccessory("CatalystBand");

    /// <summary>
    /// Vanilla Player.maxTagEffects: base 1 + Silver Bracer/Twilight Grasp/Silver Shield
    /// (+1), Mobius Strip/Ouroboros Ring (+1), Wicked Armlet/Twilight Grasp (+1).
    /// </summary>
    public int MaxTagEffects => 1 +
        (HasAccessory("SilverBracer") || HasAccessory("TwilightGrasp") ||
            HasAccessory("SilverShield") ? 1 : 0) +
        (HasAccessory("MobiusStrip") || HasAccessory("OuroborosRing") ? 1 : 0) +
        (HasAccessory("WickedArmlet") || HasAccessory("TwilightGrasp") ? 1 : 0);

    /// <summary>
    /// Vanilla tagEffectDuration: base 1.0; accSilverBracer (+2) => 3x tag duration
    /// (Silver Bracer / Twilight Grasp / Silver Shield inherit accSilverBracer).
    /// </summary>
    public float TagEffectDurationMultiplier =>
        HasAccessory("SilverBracer") || HasAccessory("TwilightGrasp") ||
        HasAccessory("SilverShield") ? 3f : 1f;

    /// <summary>
    /// Vanilla Player.Hurt starCloakItem override order: Star Veil 725, Bee Cloak 724,
    /// Mana Cloak 723, Druidic Serpent Cloak 1133; the last matching override wins.
    /// Default Star Cloak projectile is 726.
    /// </summary>
    public string? StarCloakRetaliationSprite => HasAccessory("DruidicSerpentCloak") ? "Projectile_1133" :
        HasAccessory("ManaCloak") ? "Projectile_723" :
        HasAccessory("BeeCloak") ? "Projectile_724" :
        HasAccessory("StarVeil") ? "Projectile_725" :
        HasAccessory("StarCloak") ? "Projectile_726" : null;

    public string? StarCloakRetaliationItemId => HasAccessory("DruidicSerpentCloak") ? "DruidicSerpentCloak" :
        HasAccessory("ManaCloak") ? "ManaCloak" :
        HasAccessory("BeeCloak") ? "BeeCloak" :
        HasAccessory("StarVeil") ? "StarVeil" :
        HasAccessory("StarCloak") ? "StarCloak" : null;

    public float TotalSummonDamageBonus => ComputeBonus(i => i.SummonDamageBonus) + (HasDd2Accessory ? 0.10f : 0f) +
        (HasPumpkinSet ? 0.10f : 0f) + (HasSpiderSet ? 0.12f : 0f) +
        (HasSpookySet ? 0.25f : 0f) + (HasBeeSet ? 0.10f : 0f) +
        (HasObsidianOutlawSet ? 0.15f : 0f) + (HasCrystalAssassinSet ? 0.10f : 0f) + _buffEffects.DamageMultiplier +
        _buffEffects.SummonDamageBonus + (SkyStoneActive ? 0.10f : 0f);
    public int TotalMaxMinionsBonus => ComputeBonus(i => i.MaxMinionsBonus) + (HasTikiSet ? 1 : 0) +
        _buffEffects.MaxMinionsBonus;
    public int TotalMaxTurretsBonus => ComputeBonus(i => i.MaxTurretsBonus) +
        (HasDd2Accessory ? 1 : 0) + (HasAnyDd2FullSet ? 1 : 0);
    public float TotalWhipRangeBonus => ComputeBonus(i => i.WhipRangeBonus) +
        (HasTikiSet ? 0.2f : 0f) + (HasObsidianOutlawSet ? 0.3f : 0f);
    public float TotalManaCostReduction => ComputeBonus(i => i.ManaCostReduction) +
        (HasCobaltCasterSet ? 0.14f : 0f) +
        (HasMythrilCasterSet ? 0.17f : 0f) +
        (HasAdamantiteCasterSet ? 0.19f : 0f) +
        (HasJungleSet ? 0.16f : 0f);
    public float TotalAmmoSaveChance => ComputeBonusExcludingQuivers(i => i.AmmoSaveChance) +
        (HasCobaltRangedSet || HasMythrilRangedSet || HasFossilSet ? 0.20f : 0f) +
        (HasAdamantiteRangedSet ? 0.25f : 0f) +
        _buffEffects.AmmoSaveChance;

    /// <summary>Whether the player currently has a specific accessory equipped in an unlocked slot.</summary>
    public bool HasAccessory(string itemId) =>
        EnumerateActiveAccessories().Any(a => a != null && !a.IsEmpty && a.ItemId == itemId);

    public bool HasAccessoryEquippedAnywhere(string itemId) =>
        Accessories.Any(a => a != null && !a.IsEmpty && a.ItemId == itemId);

    /// <summary>Regression hook: equip even vanilla deprecated/unobtainable accessories such as SharpBarb.</summary>
    public void EquipAccessoryForTest(string itemId, int prefixId = 0)
    {
        for (int i = 0; i < Accessories.Length; i++)
        {
            if (!IsAccessorySlotUsable(i)) continue;
            if (Accessories[i] != null && !Accessories[i].IsEmpty) continue;
            Accessories[i] = new ItemStack(itemId, 1, prefixId);
            return;
        }
        Accessories[0] = new ItemStack(itemId, 1, prefixId);
    }

    /// <summary>Vanilla Item.shieldSlot &gt; 0 accessories that let Brand of the Inferno guard.</summary>
    public bool HasRaisableShield => EnumerateActiveAccessories().Any(a => a != null && !a.IsEmpty && a.ItemId is
        "CobaltShield" or "ObsidianShield" or "PaladinsShield" or "AnkhShield" or "EoCShield" or
        "SquireShield" or "FrozenShield" or "HeroShield" or "SilverShield" or "RestorationShield" or
        "RoyalGuardHarness");

    /// <summary>Vanilla Terraria armor set defense bonus.</summary>
    public int SetDefenseBonus
    {
        get
        {
            string? h = HeadArmor?.ItemId;
            string? b = BodyArmor?.ItemId;
            string? l = LegsArmor?.ItemId;
            if (h == "WoodHelmet" && b == "WoodBreastplate" && l == "WoodGreaves") return 1;
            if ((h == "EbonwoodHelmet" && b == "EbonwoodBreastplate" && l == "EbonwoodGreaves") ||
                (h == "RichMahoganyHelmet" && b == "RichMahoganyBreastplate" && l == "RichMahoganyGreaves") ||
                (h == "PearlwoodHelmet" && b == "PearlwoodBreastplate" && l == "PearlwoodGreaves") ||
                (h == "ShadewoodHelmet" && b == "ShadewoodBreastplate" && l == "ShadewoodGreaves") ||
                (h == "BorealWoodHelmet" && b == "BorealWoodBreastplate" && l == "BorealWoodGreaves") ||
                (h == "PalmWoodHelmet" && b == "PalmWoodBreastplate" && l == "PalmWoodGreaves")) return 1;
            if (h == "CopperHelmet" && b == "CopperChainmail" && l == "CopperGreaves") return 2;
            if (h == "TinHelmet" && b == "TinChainmail" && l == "TinGreaves") return 2;
            if ((h == "IronHelmet" || h == "AncientIronHelmet") && b == "IronChainmail" && l == "IronGreaves") return 2;
            if (h == "SilverHelmet" && b == "SilverChainmail" && l == "SilverGreaves") return 3;
            if ((h == "GoldHelmet" || h == "AncientGoldHelmet") && b == "GoldChainmail" && l == "GoldGreaves") return 3;
            if (h == "LeadHelmet" && b == "LeadChainmail" && l == "LeadGreaves") return 3;
            if (h == "TungstenHelmet" && b == "TungstenChainmail" && l == "TungstenGreaves") return 3;
            if (h == "PlatinumHelmet" && b == "PlatinumChainmail" && l == "PlatinumGreaves") return 4;
            // Vanilla Molten set bonus is meleeDamage +10%, fireWalk and OnFire immunity, no flat defense.
            // Hallowed's vanilla set bonus is Holy Protection (dodge), not flat defense.
            if (h == "SolarFlareHelmet" && b == "SolarFlareBreastplate" && l == "SolarFlareLeggings") return 12;
            return 0;
        }
    }

    /// <summary>Vanilla Hallowed set head variants (Helmet/Headgear/Mask/Hood) with Plate Mail + Greaves.</summary>
    public bool HasHallowedSet =>
        (BodyArmor?.ItemId is "HallowedPlateMail" or "AncientHallowedPlateMail") &&
        (LegsArmor?.ItemId is "HallowedGreaves" or "AncientHallowedGreaves") &&
        (HeadArmor?.ItemId is "HallowedHelmet" or "HallowedHeadgear" or "HallowedMask" or "HallowedHood" or
            "AncientHallowedHelmet" or "AncientHallowedHeadgear" or "AncientHallowedMask" or "AncientHallowedHood");

    /// <summary>Vanilla Forbidden armor detection (sandstorm set effect lives in Player.cs).</summary>
    public bool HasForbiddenSet => HeadArmor?.ItemId == "AncientBattleArmorHat" &&
        BodyArmor?.ItemId == "AncientBattleArmorShirt" && LegsArmor?.ItemId == "AncientBattleArmorPants";

    public bool HasChlorophyteSet => BodyArmor?.ItemId == "ChlorophytePlateMail" &&
        LegsArmor?.ItemId == "ChlorophyteGreaves" &&
        (HeadArmor?.ItemId is "ChlorophyteMask" or "ChlorophyteHelmet" or "ChlorophyteHeadgear" or "ChlorophyteVisor");

    public bool HasTurtleSet => HeadArmor?.ItemId == "TurtleHelmet" &&
        BodyArmor?.ItemId == "TurtleScaleMail" && LegsArmor?.ItemId == "TurtleLeggings";

    public bool HasBeetleDefenseSet => HeadArmor?.ItemId == "BeetleHelmet" &&
        BodyArmor?.ItemId == "BeetleShell" && LegsArmor?.ItemId == "BeetleLeggings";

    public bool HasBeetleOffenseSet => HeadArmor?.ItemId == "BeetleHelmet" &&
        BodyArmor?.ItemId == "BeetleScaleMail" && LegsArmor?.ItemId == "BeetleLeggings";

    public bool HasShroomiteSet => BodyArmor?.ItemId == "ShroomiteBreastplate" &&
        LegsArmor?.ItemId == "ShroomiteLeggings" &&
        (HeadArmor?.ItemId is "ShroomiteHeadgear" or "ShroomiteMask" or "ShroomiteHelmet");

    public bool HasSpectreHealingSet => HeadArmor?.ItemId == "SpectreHood" &&
        BodyArmor?.ItemId == "SpectreRobe" && LegsArmor?.ItemId == "SpectrePants";

    public bool HasSpectreDamageSet => HeadArmor?.ItemId == "SpectreMask" &&
        BodyArmor?.ItemId == "SpectreRobe" && LegsArmor?.ItemId == "SpectrePants";

    public bool HasFrostSet => HeadArmor?.ItemId == "FrostHelmet" &&
        BodyArmor?.ItemId == "FrostBreastplate" && LegsArmor?.ItemId == "FrostLeggings";

    public bool HasGladiatorSet => HeadArmor?.ItemId == "GladiatorHelmet" &&
        BodyArmor?.ItemId == "GladiatorBreastplate" && LegsArmor?.ItemId == "GladiatorLeggings";

    private static bool IsWizardRobe(string? id) => id is
        "AmethystRobe" or "TopazRobe" or "SapphireRobe" or "EmeraldRobe" or
        "RubyRobe" or "DiamondRobe" or "AmberRobe" or "GypsyRobe";

    /// <summary>Wizard Hat + any robe: vanilla ArmorSetBonuses.Benefits.Wizard (+10 magic crit).</summary>
    public bool HasWizardRobeSet => HeadArmor?.ItemId == "WizardHat" && IsWizardRobe(BodyArmor?.ItemId);

    /// <summary>Magic Hat + any robe: vanilla ArmorSetBonuses.Benefits.MagicHat (+60 max mana).</summary>
    public bool HasMagicHatRobeSet => HeadArmor?.ItemId == "MagicHat" && IsWizardRobe(BodyArmor?.ItemId);

    /// <summary>Vanilla Pumpkin armor set: +10% melee/ranged/magic/summon damage.</summary>
    public bool HasPumpkinSet => HeadArmor?.ItemId == "PumpkinHelmet" &&
        BodyArmor?.ItemId == "PumpkinBreastplate" && LegsArmor?.ItemId == "PumpkinLeggings";

    /// <summary>Vanilla Spider armor set: +12% summon damage.</summary>
    public bool HasSpiderSet => HeadArmor?.ItemId == "SpiderMask" &&
        BodyArmor?.ItemId == "SpiderBreastplate" && LegsArmor?.ItemId == "SpiderGreaves";

    /// <summary>Vanilla Ninja armor set: +20% movement speed.</summary>
    public bool HasNinjaSet => HeadArmor?.ItemId == "NinjaHood" &&
        BodyArmor?.ItemId == "NinjaShirt" && LegsArmor?.ItemId == "NinjaPants";

    /// <summary>Vanilla Cactus armor set detection (cactusThorns).</summary>
    public bool HasCactusSet => HeadArmor?.ItemId == "CactusHelmet" &&
        BodyArmor?.ItemId == "CactusBreastplate" && LegsArmor?.ItemId == "CactusLeggings";

    /// <summary>Vanilla Snow armor set (Snow or Pink Snow variants): chilled/frozen immunity.</summary>
    public bool HasSnowSet =>
        (HeadArmor?.ItemId is "EskimoHood" or "PinkEskimoHood") &&
        (BodyArmor?.ItemId is "EskimoCoat" or "PinkEskimoCoat") &&
        (LegsArmor?.ItemId is "EskimoPants" or "PinkEskimoPants");

    public bool HasVortexSet => HeadArmor?.ItemId == "VortexHelmet" &&
        BodyArmor?.ItemId == "VortexBreastplate" && LegsArmor?.ItemId == "VortexLeggings";

    public bool HasApprenticeSet => HeadArmor?.ItemId == "ApprenticeHat" &&
        BodyArmor?.ItemId == "ApprenticeRobe" && LegsArmor?.ItemId == "ApprenticeTrousers";
    public bool HasSquireSet => HeadArmor?.ItemId == "SquireGreatHelm" &&
        BodyArmor?.ItemId == "SquirePlating" && LegsArmor?.ItemId == "SquireGreaves";
    public bool HasHuntressSet => HeadArmor?.ItemId == "HuntressWig" &&
        BodyArmor?.ItemId == "HuntressJerkin" && LegsArmor?.ItemId == "HuntressPants";
    public bool HasMonkSet => HeadArmor?.ItemId == "MonkBrows" &&
        BodyArmor?.ItemId == "MonkShirt" && LegsArmor?.ItemId == "MonkPants";
    public bool HasApprenticeAltSet => HeadArmor?.ItemId == "ApprenticeAltHead" &&
        BodyArmor?.ItemId == "ApprenticeAltShirt" && LegsArmor?.ItemId == "ApprenticeAltPants";
    public bool HasSquireAltSet => HeadArmor?.ItemId == "SquireAltHead" &&
        BodyArmor?.ItemId == "SquireAltShirt" && LegsArmor?.ItemId == "SquireAltPants";
    public bool HasHuntressAltSet => HeadArmor?.ItemId == "HuntressAltHead" &&
        BodyArmor?.ItemId == "HuntressAltShirt" && LegsArmor?.ItemId == "HuntressAltPants";
    public bool HasMonkAltSet => HeadArmor?.ItemId == "MonkAltHead" &&
        BodyArmor?.ItemId == "MonkAltShirt" && LegsArmor?.ItemId == "MonkAltPants";
    public bool HasAnyDd2FullSet => HasApprenticeSet || HasSquireSet || HasHuntressSet || HasMonkSet ||
        HasApprenticeAltSet || HasSquireAltSet || HasHuntressAltSet || HasMonkAltSet;
    public bool HasNebulaSet => HeadArmor?.ItemId == "NebulaHelmet" &&
        BodyArmor?.ItemId == "NebulaBreastplate" && LegsArmor?.ItemId == "NebulaLeggings";
    public bool HasStardustSet => HeadArmor?.ItemId == "StardustHelmet" &&
        BodyArmor?.ItemId == "StardustBreastplate" && LegsArmor?.ItemId == "StardustLeggings";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Tiki (1159, 1160, 1161).</summary>
    public bool HasTikiSet => HeadArmor?.ItemId == "TikiMask" &&
        BodyArmor?.ItemId == "TikiShirt" && LegsArmor?.ItemId == "TikiPants";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Spooky (1832, 1833, 1834).</summary>
    public bool HasSpookySet => HeadArmor?.ItemId == "SpookyHelmet" &&
        BodyArmor?.ItemId == "SpookyBreastplate" && LegsArmor?.ItemId == "SpookyLeggings";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Bee (2361, 2362, 2363).</summary>
    public bool HasBeeSet => HeadArmor?.ItemId == "BeeHeadgear" &&
        BodyArmor?.ItemId == "BeeBreastplate" && LegsArmor?.ItemId == "BeeGreaves";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.ObsidianOutlaw (3266, 3267, 3268).</summary>
    public bool HasObsidianOutlawSet => HeadArmor?.ItemId == "ObsidianHelm" &&
        BodyArmor?.ItemId == "ObsidianShirt" && LegsArmor?.ItemId == "ObsidianPants";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Jungle (head/body/legs accept normal 228/229/230 or Ancient Cobalt 960/961/962 per slot).</summary>
    public bool HasJungleSet =>
        (HeadArmor?.ItemId is "JungleHat" or "AncientCobaltHelmet") &&
        (BodyArmor?.ItemId is "JungleShirt" or "AncientCobaltBreastplate") &&
        (LegsArmor?.ItemId is "JunglePants" or "AncientCobaltLeggings");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Necro (head 151 or 959 AncientNecroHelmet, body 152, legs 153).</summary>
    public bool HasNecroSet =>
        (HeadArmor?.ItemId is "NecroHelmet" or "AncientNecroHelmet") &&
        BodyArmor?.ItemId == "NecroBreastplate" && LegsArmor?.ItemId == "NecroGreaves";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Fossil (3374, 3375, 3376).</summary>
    public bool HasFossilSet => HeadArmor?.ItemId == "FossilHelm" &&
        BodyArmor?.ItemId == "FossilShirt" && LegsArmor?.ItemId == "FossilPants";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Mining (head 88/5588/4008, body 410/5589, legs 411/5590).</summary>
    public bool HasMiningSet =>
        (HeadArmor?.ItemId is "MiningHelmet" or "UpgradedMiningHead" or "UltrabrightHelmet") &&
        (BodyArmor?.ItemId is "MiningShirt" or "UpgradedMiningBody") &&
        (LegsArmor?.ItemId is "MiningPants" or "UpgradedMiningLegs");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.ShadowScale (head 102/956, body 101/957, legs 100/958).</summary>
    public bool HasShadowScaleSet =>
        (HeadArmor?.ItemId is "ShadowHelmet" or "AncientShadowHelmet") &&
        (BodyArmor?.ItemId is "ShadowScalemail" or "AncientShadowScalemail") &&
        (LegsArmor?.ItemId is "ShadowGreaves" or "AncientShadowGreaves");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Crimson (792, 793, 794).</summary>
    public bool HasCrimsonSet => HeadArmor?.ItemId == "CrimsonHelmet" &&
        BodyArmor?.ItemId == "CrimsonScalemail" && LegsArmor?.ItemId == "CrimsonGreaves";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Meteor (123, 124, 125).</summary>
    public bool HasMeteorSet => HeadArmor?.ItemId == "MeteorHelmet" &&
        BodyArmor?.ItemId == "MeteorSuit" && LegsArmor?.ItemId == "MeteorLeggings";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Molten (231, 232, 233).</summary>
    public bool HasMoltenSet => HeadArmor?.ItemId == "MoltenHelmet" &&
        BodyArmor?.ItemId == "MoltenBreastplate" && LegsArmor?.ItemId == "MoltenGreaves";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.AshWood (5279, 5280, 5281).</summary>
    public bool HasAshWoodSet => HeadArmor?.ItemId == "AshWoodHelmet" &&
        BodyArmor?.ItemId == "AshWoodBreastplate" && LegsArmor?.ItemId == "AshWoodGreaves";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Angler (2367/5591, 2368/5592, 2369/5593 per slot).</summary>
    public bool HasAnglerSet =>
        (HeadArmor?.ItemId is "AnglerHat" or "UpgradedFishingHead") &&
        (BodyArmor?.ItemId is "AnglerVest" or "UpgradedFishingBody") &&
        (LegsArmor?.ItemId is "AnglerPants" or "UpgradedFishingLegs");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.CrystalAssassin (4982, 4983, 4984).</summary>
    public bool HasCrystalAssassinSet => HeadArmor?.ItemId == "CrystalNinjaHelmet" &&
        BodyArmor?.ItemId == "CrystalNinjaChestplate" && LegsArmor?.ItemId == "CrystalNinjaLeggings";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Cobalt*/Mythril*/Adamantite* (ArmorSetBonuses.cs 499-507).</summary>
    public bool HasCobaltSet => BodyArmor?.ItemId == "CobaltBreastplate" &&
        LegsArmor?.ItemId == "CobaltLeggings" &&
        (HeadArmor?.ItemId is "CobaltHat" or "CobaltHelmet" or "CobaltMask");
    public bool HasCobaltCasterSet => HasCobaltSet && HeadArmor?.ItemId == "CobaltHat";
    public bool HasCobaltMeleeSet => HasCobaltSet && HeadArmor?.ItemId == "CobaltHelmet";
    public bool HasCobaltRangedSet => HasCobaltSet && HeadArmor?.ItemId == "CobaltMask";

    public bool HasMythrilSet => BodyArmor?.ItemId == "MythrilChainmail" &&
        LegsArmor?.ItemId == "MythrilGreaves" &&
        (HeadArmor?.ItemId is "MythrilHood" or "MythrilHelmet" or "MythrilHat");
    public bool HasMythrilCasterSet => HasMythrilSet && HeadArmor?.ItemId == "MythrilHood";
    public bool HasMythrilMeleeSet => HasMythrilSet && HeadArmor?.ItemId == "MythrilHelmet";
    public bool HasMythrilRangedSet => HasMythrilSet && HeadArmor?.ItemId == "MythrilHat";

    public bool HasAdamantiteSet => BodyArmor?.ItemId == "AdamantiteBreastplate" &&
        LegsArmor?.ItemId == "AdamantiteLeggings" &&
        (HeadArmor?.ItemId is "AdamantiteHeadgear" or "AdamantiteHelmet" or "AdamantiteMask");
    public bool HasAdamantiteCasterSet => HasAdamantiteSet && HeadArmor?.ItemId == "AdamantiteHeadgear";
    public bool HasAdamantiteMeleeSet => HasAdamantiteSet && HeadArmor?.ItemId == "AdamantiteHelmet";
    public bool HasAdamantiteRangedSet => HasAdamantiteSet && HeadArmor?.ItemId == "AdamantiteMask";

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Palladium (1205/1206/1207 + 1208 + 1209).</summary>
    public bool HasPalladiumSet => BodyArmor?.ItemId == "PalladiumBreastplate" &&
        LegsArmor?.ItemId == "PalladiumLeggings" &&
        (HeadArmor?.ItemId is "PalladiumMask" or "PalladiumHelmet" or "PalladiumHeadgear");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Orichalcum (1210/1211/1212 + 1213 + 1214).</summary>
    public bool HasOrichalcumSet => BodyArmor?.ItemId == "OrichalcumBreastplate" &&
        LegsArmor?.ItemId == "OrichalcumLeggings" &&
        (HeadArmor?.ItemId is "OrichalcumMask" or "OrichalcumHelmet" or "OrichalcumHeadgear");

    /// <summary>Vanilla ArmorSetBonuses.Benefits.Titanium (1215/1216/1217 + 1218 + 1219).</summary>
    public bool HasTitaniumSet => BodyArmor?.ItemId == "TitaniumBreastplate" &&
        LegsArmor?.ItemId == "TitaniumLeggings" &&
        (HeadArmor?.ItemId is "TitaniumMask" or "TitaniumHelmet" or "TitaniumHeadgear");

    /// <summary>Vanilla Player.onHitRegen (Palladium full set).</summary>
    public bool OnHitRegen => HasPalladiumSet;
    /// <summary>Vanilla Player.onHitPetal (Orichalcum full set).</summary>
    public bool OnHitPetal => HasOrichalcumSet;
    /// <summary>Vanilla Player.onHitTitaniumStorm (Titanium full set).</summary>
    public bool OnHitTitaniumStorm => HasTitaniumSet;

    private int ComputeDefense()
    {
        int defense = 0;
        defense += StatOrZero(HeadArmor, i => i.Defense);
        defense += StatOrZero(BodyArmor, i => i.Defense);
        defense += StatOrZero(LegsArmor, i => i.Defense);
        foreach (var acc in EnumerateActiveAccessories())
        {
            defense += StatOrZero(acc, i => i.Defense);
            if (acc != null && !acc.IsEmpty && acc.PrefixId > 0)
                defense += ItemPrefix.Get(acc.PrefixId)?.DefenseBonus ?? 0;
        }
        defense += SetDefenseBonus;
        if (SkyStoneActive)
            defense += 4;
        if (_werewolfTransform)
            defense += 3;
        defense += PermanentDefenseBonus;
        return defense;
    }

    private float SumAccessoryPrefix(Func<PrefixInfo, float> selector)
    {
        float total = 0f;
        foreach (var acc in EnumerateActiveAccessories())
        {
            if (acc == null || acc.IsEmpty || acc.PrefixId <= 0) continue;
            var info = ItemPrefix.Get(acc.PrefixId);
            if (info != null) total += selector(info);
        }
        return total;
    }

    private int ComputeBonus(Func<ItemType, int> selector)
    {
        int total = 0;
        total += StatOrZero(HeadArmor, selector);
        total += StatOrZero(BodyArmor, selector);
        total += StatOrZero(LegsArmor, selector);
        foreach (var acc in EnumerateActiveAccessories())
            total += StatOrZero(acc, selector);
        return total;
    }

    private float ComputeBonus(Func<ItemType, float> selector)
    {
        float total = 0f;
        total += StatOrZeroF(HeadArmor, selector);
        total += StatOrZeroF(BodyArmor, selector);
        total += StatOrZeroF(LegsArmor, selector);
        foreach (var acc in EnumerateActiveAccessories())
            total += StatOrZeroF(acc, selector);
        return total;
    }

    /// <summary>
    /// Quiver items store stale generic rangedDamageBonus/ammoSaveChance data from the
    /// earlier approximation; vanilla applies those only through arrowDamageAdditiveStack
    /// and PickAmmo arrow/stake rules, so exclude the quiver entries here.
    /// </summary>
    private float ComputeBonusExcludingQuivers(Func<ItemType, float> selector)
    {
        float total = 0f;
        total += StatOrZeroF(HeadArmor, selector);
        total += StatOrZeroF(BodyArmor, selector);
        total += StatOrZeroF(LegsArmor, selector);
        foreach (var acc in EnumerateActiveAccessories())
        {
            if (acc == null || acc.IsEmpty || IsQuiverAccessoryId(acc.ItemId)) continue;
            total += StatOrZeroF(acc, selector);
        }
        return total;
    }

    private static int StatOrZero(ItemStack? stack, Func<ItemType, int> selector)
    {
        if (stack == null || stack.IsEmpty) return 0;
        var type = stack.Type;
        return type != null ? selector(type) : 0;
    }

    private static float StatOrZeroF(ItemStack? stack, Func<ItemType, float> selector)
    {
        if (stack == null || stack.IsEmpty) return 0f;
        var type = stack.Type;
        return type != null ? selector(type) : 0f;
    }
}
