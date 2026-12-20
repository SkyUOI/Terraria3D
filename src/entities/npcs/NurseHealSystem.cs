using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.buffs;

namespace Terraria3D.entities.npcs;

public sealed record NurseHealResult(bool Healed, int DialogId, int CostPaid, int RemovedDebuffs);

/// <summary>
/// Vanilla Terraria 1.4.8.5 Nurse service: <c>Main.GetNurseHealCost</c> and
/// <c>Main.NPCChatText_DoNurseHeal</c>. Cost is missing health plus 100 copper per
/// active removable debuff with more than 60 ticks (1 second) remaining, multiplied
/// by the highest progression tier (Golem 200x, Plantera 150x, any mech 100x,
/// Hardmode 60x, Skeletron/Queen Bee 25x, Eater/Brain 10x, Eye 3x), doubled in
/// Expert/Master, optionally discounted 0.8x, then scaled by shopping PriceAdjustment.
/// </summary>
public static class NurseHealSystem
{
    // BuffID.Sets.NurseCannotRemoveDebuff (vanilla IDs 28 34 87 89 21 86 199 332 333 334
    // 165 146 48 158 157 350 215 147 321 43) mapped to project buff identifiers.
    private static readonly HashSet<string> NurseCannotRemoveDebuffs = new(StringComparer.Ordinal)
    {
        "Werewolf", "Merfolk", "Campfire", "HeartLamp", "PotionSickness", "WaterCandle",
        "NoBuilding", "NeutralHunger", "Hunger", "Starving", "DryadsWard", "Sunflower",
        "Honey", "StarInBottle", "PeaceCandle", "ShadowCandle", "CatBast", "MonsterBanner",
        "BrainOfConfusionBuff", "PaladinsShield",
    };

    public static bool IsRemovableByNurse(string buffId) => !NurseCannotRemoveDebuffs.Contains(buffId);

    public static int CountDebuffSurcharges(Player? player)
    {
        if (player == null) return 0;
        int count = 0;
        foreach (var buff in player.Buffs.ActiveBuffs)
        {
            if (buff.Data.Category != BuffCategory.Debuff) continue;
            if (!IsRemovableByNurse(buff.BuffId)) continue;
            if (buff.RemainingTime > 1f) count++;
        }
        return count;
    }

    public static int CalculateHealCost(
        int missingHealth,
        int debuffSurcharges,
        bool downedGolem,
        bool downedPlantera,
        bool downedMechBossAny,
        bool hardMode,
        bool downedBoss3,
        bool downedQueenBee,
        bool downedBoss2,
        bool downedBoss1,
        bool expertMode,
        bool discountAvailable,
        float priceAdjustment)
    {
        long num = Math.Max(0, missingHealth) + 100L * Math.Max(0, debuffSurcharges);
        if (downedGolem) num *= 200;
        else if (downedPlantera) num *= 150;
        else if (downedMechBossAny) num *= 100;
        else if (hardMode) num *= 60;
        else if (downedBoss3 || downedQueenBee) num *= 25;
        else if (downedBoss2) num *= 10;
        else if (downedBoss1) num *= 3;
        if (expertMode) num *= 2;
        if (discountAvailable) num = (long)((float)num * 0.8f);
        float adjustment = priceAdjustment <= 0f ? 1f : priceAdjustment;
        return (int)((float)num * adjustment);
    }

    public static int GetNurseHealCost(Player? player, Npc? nurse = null)
    {
        if (player == null) return 0;
        var main = player.MainScene;
        bool Meets(string bossId) => main?.IsBossDefeated(bossId) == true;
        bool mechAny = Meets("TheDestroyer") || Meets("TheTwins") || Meets("SkeletronPrime");
        float adjustment = NpcHappiness.Compute(player, nurse).PriceAdjustment;
        return CalculateHealCost(
            Math.Max(0, player.EffectiveMaxHealth - player.Health),
            CountDebuffSurcharges(player),
            Meets("Golem"),
            Meets("Plantera"),
            mechAny,
            main?.IsHardmode == true,
            Meets("Skeletron"),
            Meets("QueenBee"),
            Meets("EaterOfWorlds") || Meets("BrainOfCthulhu"),
            Meets("EyeOfCthulhu"),
            main?.IsExpertOrMaster == true,
            discountAvailable: false,
            adjustment);
    }

    private static int NextRoll(Func<int, int>? nextInt, int max)
    {
        if (nextInt != null) return Math.Clamp(nextInt(max), 0, max - 1);
        return (int)(GD.Randi() % (uint)Math.Max(1, max));
    }

    public static NurseHealResult Heal(Player? player, Npc? nurse = null, Func<int, int>? nextInt = null)
    {
        if (player == null) return new NurseHealResult(false, 0, 0, 0);
        int cost = GetNurseHealCost(player, nurse);
        if (cost <= 0)
        {
            int roll = NextRoll(nextInt, 3);
            return new NurseHealResult(false, roll == 0 ? 55 : roll == 1 ? 56 : 57, 0, 0);
        }
        if (!player.Inventory.SpendCopperValue(cost))
        {
            int roll = NextRoll(nextInt, 3);
            return new NurseHealResult(false, roll == 0 ? 52 : roll == 1 ? 53 : 54, 0, 0);
        }

        int max = player.EffectiveMaxHealth;
        int before = player.Health;
        int dialog = before < max * 0.25 ? 227 : before < max * 0.5 ? 228 : before < max * 0.75 ? 229 : 230;
        player.Health = max;

        var remove = new List<string>();
        foreach (var buff in player.Buffs.ActiveBuffs)
        {
            if (buff.Data.Category != BuffCategory.Debuff) continue;
            if (!IsRemovableByNurse(buff.BuffId)) continue;
            remove.Add(buff.BuffId);
        }
        foreach (string buffId in remove)
            player.Buffs.RemoveBuff(buffId);

        return new NurseHealResult(true, dialog, cost, remove.Count);
    }
}
