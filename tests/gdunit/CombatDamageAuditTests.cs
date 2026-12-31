using System;
using GdUnit4;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// AUDIT-VANILLA-DAMAGE-COUNTING: vanilla 1.4.6.2 source formulas for NPC/player defense,
/// critical strike ordering, armor penetration, prefix stats and /bossdamage percentages.
/// </summary>
[TestSuite]
public partial class CombatDamageAuditTests
{
    [TestCase]
    public void NpcDefenseFormulaAndCritAfterDefenseMatchStrikeNpc()
    {
        // Main.CalculateDamageNPCsTake: max(1, Damage - Defense * 0.5).
        AssertInt(DamageCalculator.CalculateNpcHit(100, 40)).IsEqual(80);
        AssertInt(DamageCalculator.CalculateNpcHit(10, 0)).IsEqual(10);
        AssertInt(DamageCalculator.CalculateNpcHit(1, 100)).IsEqual(1);

        // NPC.StrikeNPC_Inner: calculate defense first, then multiply by 2 on crit.
        AssertInt(DamageCalculator.CalculateNpcHit(100, 40, crit: true)).IsEqual(160);
        AssertInt(DamageCalculator.CalculateNpcHit(11, 4, crit: true)).IsEqual(18);
        // Critical floor applies after defense: (1 - 20) floored to 1, then doubled.
        AssertInt(DamageCalculator.CalculateNpcHit(1, 40, crit: true)).IsEqual(2);
    }

    [TestCase]
    public void ArmorPenetrationMatchesCheckArmorPenetration()
    {
        // Bonus = min(damage + checkArmorPenetration, defense) then StrikeNPC defense.
        AssertInt(DamageCalculator.CheckArmorPenetration(40, 10)).IsEqual(5);
        AssertInt(DamageCalculator.CheckArmorPenetration(4, 10)).IsEqual(2);
        AssertInt(DamageCalculator.CheckArmorPenetration(40, 0)).IsEqual(0);
        AssertInt(DamageCalculator.CheckArmorPenetration(0, 15)).IsEqual(0);
        AssertInt(DamageCalculator.CalculateNpcHit(100, 40, armorPenetration: 10)).IsEqual(85);
        AssertInt(DamageCalculator.CalculateNpcHit(100, 40, armorPenetration: 15)).IsEqual(87);
        AssertInt(DamageCalculator.CalculateNpcHit(100, 4, armorPenetration: 10)).IsEqual(100);
        AssertInt(DamageCalculator.CalculateNpcHit(100, 40, crit: true, armorPenetration: 15)).IsEqual(174);
    }

    [TestCase]
    public void PlayerDefenseDifficultyAndEnduranceMatchHurt()
    {
        // Main.CalculateDamagePlayersTake: Classic 0.5, Expert 0.75, Master/Legendary 1.0.
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Classic", 0f)).IsEqual(90);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Expert", 0f)).IsEqual(85);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Master", 0f)).IsEqual(80);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Legendary", 0f)).IsEqual(80);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Journey", 0f)).IsEqual(90);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Master", 0f, pvp: true)).IsEqual(90);

        // Player.Hurt: defense/difficulty result -> (int)((1 - endurance) * num2) -> floor 1.
        // Vanilla float arithmetic: (1f - 0.1f) * 90 = 80.999... -> int 80.
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Classic", 0.1f)).IsEqual(80);
        AssertInt(DamageCalculator.CalculatePlayerHit(100, 20, "Expert", 0.25f)).IsEqual(63);
        AssertInt(DamageCalculator.CalculatePlayerHit(1, 100, "Master", 0f)).IsEqual(1);
        AssertInt(DamageCalculator.CalculatePlayerHit(10, 0, "Classic", 0.99f)).IsEqual(1);
    }

    [TestCase]
    public void VanillaPrefixIdsStatsAndValueMatchSource()
    {
        AssertInt(ItemPrefix.None).IsEqual(0);
        var legendary = ItemPrefix.Get(81);
        AssertObject(legendary).IsNotNull();
        AssertString(legendary!.VanillaKey).IsEqual("Legendary");
        AssertFloat(legendary.DamageMult).IsEqual(1.15f);
        AssertFloat(legendary.KnockbackMult).IsEqual(1.15f);
        AssertFloat(legendary.UseSpeedMult).IsEqual(0.9f);
        AssertFloat(legendary.SizeMult).IsEqual(1.1f);
        AssertInt(legendary.CritBonus).IsEqual(5);

        var unreal = ItemPrefix.Get(82);
        AssertString(unreal!.VanillaKey).IsEqual("Unreal");
        AssertFloat(unreal.ShootSpeedMult).IsEqual(1.1f);

        var mythical = ItemPrefix.Get(83);
        AssertString(mythical!.VanillaKey).IsEqual("Mythical");
        AssertFloat(mythical.ManaCostMult).IsEqual(0.9f);

        // Vanilla accessory prefixes (62..80) and their GrantPrefixBenefits.
        var warding = ItemPrefix.Get(65);
        AssertString(warding!.VanillaKey).IsEqual("Warding");
        AssertInt(warding.DefenseBonus).IsEqual(4);
        AssertInt(ItemPrefix.Get(64)!.DefenseBonus).IsEqual(3);
        AssertInt(ItemPrefix.Get(66)!.ManaBonus).IsEqual(20);
        AssertInt(ItemPrefix.Get(67)!.AllCritBonus).IsEqual(2);
        AssertInt(ItemPrefix.Get(68)!.AllCritBonus).IsEqual(4);
        AssertFloat(ItemPrefix.Get(69)!.DamageMult).IsEqual(1.01f);
        AssertFloat(ItemPrefix.Get(72)!.DamageMult).IsEqual(1.04f);
        AssertFloat(ItemPrefix.Get(76)!.MoveSpeedBonus).IsEqual(0.04f);
        AssertFloat(ItemPrefix.Get(80)!.MeleeSpeedBonus).IsEqual(0.04f);

        // PrefixIDs 1..9 are size/damage/knockback prefixes, not Legendary/Unreal/etc.
        AssertString(ItemPrefix.Get(1)!.VanillaKey).IsEqual("Large");
        AssertFloat(ItemPrefix.Get(1)!.DamageMult).IsEqual(1f);
        AssertString(ItemPrefix.Get(2)!.VanillaKey).IsEqual("Massive");
        AssertString(ItemPrefix.Get(5)!.VanillaKey).IsEqual("Sharp");
        AssertString(ItemPrefix.Get(9)!.VanillaKey).IsEqual("Small");
        AssertString(ItemPrefix.Get(39)!.VanillaKey).IsEqual("Broken");
        AssertFloat(ItemPrefix.Get(39)!.DamageMult).IsEqual(0.7f);
        AssertString(ItemPrefix.Get(57)!.VanillaKey).IsEqual("Ruthless");
        AssertFloat(ItemPrefix.Get(57)!.DamageMult).IsEqual(1.18f);
        AssertString(ItemPrefix.Get(59)!.VanillaKey).IsEqual("Godly");
        AssertString(ItemPrefix.Get(60)!.VanillaKey).IsEqual("Demonic");
        AssertString(ItemPrefix.Get(85)!.VanillaKey).IsEqual("Fabled");
        AssertInt(ItemPrefix.Get(85)!.ArmorPenetration).IsEqual(10);
        AssertInt(ItemPrefix.Get(85)!.TagDamageBonus).IsEqual(3);

        AssertInt(ItemPrefix.ApplyWeaponDamage(100, 81)).IsEqual(115);
        AssertInt(ItemPrefix.ApplyWeaponDamage(100, 39)).IsEqual(70);
        AssertInt(ItemPrefix.ApplyWeaponDamage(100, 5)).IsEqual(115);
        AssertInt(ItemPrefix.ApplyWeaponDamage(100, 5, 0.1f)).IsEqual(126);
        // Vanilla Item.Prefix uses Math.Round((float)damage * dmg).
        AssertInt(ItemPrefix.ApplyWeaponDamage(17, 81)).IsEqual(20);
    }

    [TestCase]
    public void RollPoolsRespectAccessoryAndWeaponFamilies()
    {
        for (int i = 0; i < 200; i++)
        {
            int accessoryPrefix = ItemPrefix.RollRandom(ItemCategory.Accessory);
            AssertBool(accessoryPrefix is >= 62 and <= 80).IsTrue();
            int swordPrefix = ItemPrefix.RollRandom(ItemCategory.Weapon);
            AssertBool(ItemPrefix.Get(swordPrefix) != null).IsTrue();
            int summonPrefix = ItemPrefix.RollRandom(ItemCategory.Weapon, itemId: "SlimeStaff");
            AssertBool(summonPrefix is >= 85 and <= 97 || summonPrefix is 39 or 40 or 41 or 53 or 54 or 55 or 56 or 57 or 38).IsTrue();
            int magicPrefix = ItemPrefix.RollRandom(ItemCategory.Weapon, itemId: "SpaceGun");
            AssertBool(magicPrefix is 83 or (>= 26 and <= 61)).IsTrue();
            int gunPrefix = ItemPrefix.RollRandom(ItemCategory.Weapon, itemId: "ChainGun");
            AssertBool(gunPrefix == 82 || gunPrefix is >= 16 and <= 61).IsTrue();
        }
    }

    [TestCase]
    public void ProjectileCritChanceRollsAtHitWithForcedOverride()
    {
        AssertBool(DamageCalculator.RollHitCrit(true, 0)).IsTrue();
        AssertBool(DamageCalculator.RollHitCrit(false, 0)).IsFalse();
        for (int i = 0; i < 50; i++)
            AssertBool(DamageCalculator.RollHitCrit(false, 100)).IsTrue();
    }

    [TestCase]
    public void BossDamagePercentagesMatchVanillaLargestRemainderRounding()
    {
        int[] thirds = BossDamageTracker.CalculatePercentages(new[] { 1, 1, 1 });
        AssertInt(thirds[0]).IsEqual(34);
        AssertInt(thirds[1]).IsEqual(33);
        AssertInt(thirds[2]).IsEqual(33);
        AssertInt(thirds[0] + thirds[1] + thirds[2]).IsEqual(100);

        int[] split = BossDamageTracker.CalculatePercentages(new[] { 1, 2, 3, 4 });
        AssertInt(split[0]).IsEqual(10);
        AssertInt(split[1]).IsEqual(20);
        AssertInt(split[2]).IsEqual(30);
        AssertInt(split[3]).IsEqual(40);

        int[] zeros = BossDamageTracker.CalculatePercentages(new[] { 0, 0 });
        AssertInt(zeros[0]).IsEqual(0);
        AssertInt(zeros[1]).IsEqual(0);
    }
}
