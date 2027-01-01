using System;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 weapon damage helpers shared by all Player partials.
/// </summary>
public partial class Player
{
    /// <summary>Vanilla Item.prefix crit chance bonus (e.g. Legendary/Godly +5, Demonic +5).</summary>
    public int SelectedItemPrefixCritBonus =>
        ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? 0)?.CritBonus ?? 0;

    /// <summary>Item.crit plus prefix crit bonus, applied to the weapon's class crit chance.</summary>
    public int SelectedItemCriticalBonus =>
        (Inventory.SelectedItem?.Type?.CritBonus ?? 0) + SelectedItemPrefixCritBonus;

    /// <summary>Vanilla Player.GetArmorPenetration: weapon prefix + accessory armorPenetration.</summary>
    public int SelectedItemPrefixArmorPenetration =>
        (ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? 0)?.ArmorPenetration ?? 0) +
        Equipment.AccessoryArmorPenetration;

    /// <summary>Vanilla Item.knockBack multiplier from the selected weapon's prefix.</summary>
    public float SelectedItemPrefixKnockbackMult =>
        ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? 0)?.KnockbackMult ?? 1f;

    /// <summary>Vanilla Item.mana multiplier from the selected weapon's prefix.</summary>
    public float SelectedItemPrefixManaCostMult =>
        ItemPrefix.Get(Inventory.SelectedItem?.PrefixId ?? 0)?.ManaCostMult ?? 1f;

    /// <summary>Vanilla prefix-rounded item damage multiplied by generic damage bonuses.</summary>
    internal int ComputeSelectedWeaponBaseDamage(ItemType type) =>
        ItemPrefix.ApplyWeaponDamage(type.Damage, Inventory.SelectedItem?.PrefixId ?? 0);

    /// <summary>
    /// Vanilla Item.Prefix applies knockBack *= kb before ItemCheck uses GetWeaponKnockback,
    /// which doubles melee weapon knockback while kbGlove (Titan/Power/Mechanical/Fire Gauntlet)
    /// is equipped (Player.cs 44561-44567).
    /// </summary>
    internal float ApplySelectedPrefixKnockback(float baseKnockback)
    {
        float knockback = baseKnockback * SelectedItemPrefixKnockbackMult;
        if (HasKbGlove && SelectedItemIsMeleeWeapon)
            knockback *= MeleeGloveKnockbackMultiplier;
        return knockback;
    }

    /// <summary>Vanilla Item.knockBack for magic weapons (Item.cs SetDefaults / SetWeaponValues).</summary>
    private static float VanillaMagicKnockback(string itemId) => itemId switch
    {
        "SpaceGun" => 0.75f,
        "DemonScythe" => 5f,
        "MagicDagger" => 3.75f,
        "CrystalStorm" => 5f,
        "CursedFlames" => 6.5f,
        "UnholyTrident" => 6.66f,
        "FrostStaff" => 5f,
        "AmethystStaff" => 3.25f,
        "TopazStaff" => 3.5f,
        "SapphireStaff" => 4f,
        "EmeraldStaff" => 4.25f,
        "AmberStaff" => 4.75f,
        "RubyStaff" => 4.75f,
        "DiamondStaff" => 5.5f,
        "FlowerofFrost" => 6.5f,
        "PoisonStaff" => 5.6f,
        "GoldenShower" => 4f,
        "InfernoFork" => 5f,
        "SpectreStaff" => 6f,
        "VenomStaff" => 7f,
        "NimbusRod" => 0f,
        "MagnetSphere" => 6f,
        "ClingerStaff" => 8f,
        "CrystalVileShard" => 3f,
        "ShadowFlameHexDoll" => 3.75f,
        "SkyFracture" => 6f,
        "MagicalHarp" => 1.5f,
        "ShadowbeamStaff" => 6f,
        "SoulDrain" => 2.5f,
        "ToxicFlask" => 4f,
        "WaterBolt" => 5f,
        "WandOfSparking" => 0f,
        "ThunderStaff" => 3f,
        "LaserMachinegun" => 2f,
        "ChargedBlasterCannon" => 2f,
        "ArcSurge" => 4f,
        "BatScepter" => 3f,
        "Razorpine" => 3.25f,
        "BlizzardStaff" => 4.5f,
        "LunarFlareBook" => 4.5f,
        "LastPrism" => 0.25f,
        "FairyQueenMagicItem" => 2.5f,
        "SparkleGuitar" => 1.5f,
        "BubbleGun" => 3f,
        "RazorbladeTyphoon" => 5f,
        "WeatherPain" => 1f,
        "ApprenticeStaffT3" => 7f,
        "BookStaff" => 9f,
        "MagicMissile" => 7.5f,
        "RainbowRod" => 6f,
        "Flamelash" => 6.5f,
        "SpiritFlame" => 5f,
        "MeteorStaff" => 4.5f,
        "NebulaArcanum" => 5f,
        "NebulaBlaze" => 3f,
        "LaserRifle" => 2.5f,
        "HeatRay" => 3f,
        "StaffofEarth" => 7.5f,
        "NettleBurst" => 1f,
        "LeafBlower" => 4f,
        "WaspGun" => 0.25f,
        "BeeGun" => 0.25f,
        _ => MagicWeaponCatalog.TryGet(itemId, out var def) ? def.Knockback : 4.5f,
    };

    private float SelectedMagicKnockback(string itemId) =>
        ApplySelectedPrefixKnockback(VanillaMagicKnockback(itemId));

    /// <summary>
    /// Vanilla Item.Prefix: mana = (int)Math.Round(mana * mcst), then Player.ItemCheck_PayMana
    /// applies the equipment manaCost multiplier and truncates.
    /// </summary>
    internal int ApplySelectedItemManaCost(int baseMana)
    {
        if (baseMana <= 0) return 0;
        if (SpaceGunActive && IsSpaceGunManaFreeItem(Inventory.SelectedItem?.ItemId)) return 0;
        int prefixed = (int)Math.Round((float)baseMana * SelectedItemPrefixManaCostMult);
        return Math.Max(1, (int)(prefixed * ManaCostMultiplier));
    }

    /// <summary>Shared roll used by spawned projectiles that need an independent critical roll.</summary>
    internal bool RollWeaponCrit(int chance) => RollCritical(chance);

    /// <summary>Crit chance used by secondary projectiles spawned from the selected weapon.</summary>
    internal int SelectedWeaponCritChance(int weaponBonus = 0) =>
        Math.Max(SelectedItemCriticalBonus, weaponBonus) + MeleeCritChance;

    /// <summary>Test override for incoming Main.DamageVar rolls (-15..15); int.MinValue = random.</summary>
    public int IncomingDamageVarianceRollOverrideForTest { get; set; } = int.MinValue;

    /// <summary>
    /// Vanilla incoming damage roll order: Main.DamageVar before Hurt with 0f - player.luck
    /// (Player.Update contact and Projectile.Damage_EVP). Fall damage and lava call Hurt
    /// directly without Main.DamageVar in vanilla and are excluded.
    /// </summary>
    private bool ShouldRollIncomingDamageVariance(DamageType type) =>
        type is not (DamageType.Fall or DamageType.Lava);

    private int RollIncomingDamageVariance(int amount)
    {
        if (amount <= 0) return amount;
        int forced = IncomingDamageVarianceRollOverrideForTest;
        if (forced != int.MinValue)
        {
            int NextInt(int min, int maxExclusive) =>
                Math.Clamp(forced, min, Math.Max(min, maxExclusive - 1));
            return DamageVariance.Roll(amount, 0f - Luck, NextInt, () => 1f);
        }
        return DamageVariance.Roll(amount, 0f - Luck);
    }
}
