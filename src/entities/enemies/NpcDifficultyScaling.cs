using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.enemies;

/// <summary>Classic-scaled stats after applying vanilla NPC.SetDefaults -> ScaleStats.</summary>
public readonly record struct ScaledNpcStats(int LifeMax, int Defense, int Damage, float KnockbackResistance);

/// <summary>
/// Vanilla 1.4.6.2 NPC difficulty scaling for registry-driven regular enemies:
/// NPC.ScaleStats, ScaleStats_ByDifficulty, ScaleStats_ByDifficulty_Tweaks,
/// ScaleStats_ForExpertHardmode and ScaleStats_ByPlayerCount, driven by
/// GameDifficultyData curves (Journey 0.5 / Classic 1 / Expert 2 / Master 3 / Legendary 4).
/// </summary>
public static class NpcDifficultyScaling
{
    public const float JourneyDifficulty = 0.5f;
    public const float ClassicDifficulty = 1f;
    public const float ExpertDifficulty = 2f;
    public const float MasterDifficulty = 3f;
    public const float LegendaryDifficulty = 4f;

    // NPCID.Sets in vanilla 1.4.6.2 NPCID.cs.
    private static readonly HashSet<int> NeedsExpertScaling =
        [25, 30, 665, 33, 112, 666, 261, 265, 371, 516, 519, 397, 396, 398, 491];

    private static readonly HashSet<int> ProjectileNpc =
        [25, 30, 665, 33, 112, 666, 261, 265, 371, 516, 519];

    private static readonly HashSet<int> DontDoHardmodeScaling =
        [5, 13, 14, 15, 267, 113, 114, 115, 116, 117, 118, 119, 658, 659, 660, 400, 522];

    private static readonly HashSet<int> BelongsToInvasionOldOnesArmy =
        [552, 553, 554, 561, 562, 563, 555, 556, 557, 558, 559, 560, 576, 577, 568, 569, 566, 567, 570, 571, 572, 573, 548, 549, 564, 565, 574, 575, 551, 578];

    private static readonly HashSet<int> InvasionGroupMinusOne =
        [338, 339, 340, 341, 342, 343, 344, 345, 346, 347, 348, 349, 350, 351, 352];

    private static readonly HashSet<int> InvasionGroupMinusTwo =
        [305, 306, 307, 308, 309, 310, 311, 312, 313, 314, 315, 325, 326, 327, 329, 330];

    private static readonly HashSet<int> OldOnesArmyInvasionGroupCheck = BelongsToInvasionOldOnesArmy;

    public static float DifficultyLevel(string? worldDifficulty) => worldDifficulty switch
    {
        "Journey" => JourneyDifficulty,
        "Expert" => ExpertDifficulty,
        "Master" => MasterDifficulty,
        "Legendary" => LegendaryDifficulty,
        _ => ClassicDifficulty,
    };

    /// <summary>GameDifficultyData.EnemyMaxLifeMultiplier.Sample(difficulty).</summary>
    public static float EnemyMaxLifeMultiplier(float difficulty)
    {
        if (difficulty <= JourneyDifficulty) return 0.5f;
        if (difficulty >= LegendaryDifficulty) return 4f;
        return difficulty;
    }

    /// <summary>GameDifficultyData.EnemyDamageMultiplier.Sample(difficulty).</summary>
    public static float EnemyDamageMultiplier(float difficulty)
    {
        if (difficulty <= JourneyDifficulty) return 0.5f;
        if (difficulty <= MasterDifficulty) return difficulty;
        if (difficulty <= LegendaryDifficulty)
            return 3f + (difficulty - MasterDifficulty) * (5.3333335f - 3f);
        return 5.3333335f;
    }

    /// <summary>GameDifficultyData.KnockbackToEnemiesMultiplier.Sample(difficulty).</summary>
    public static float KnockbackToEnemiesMultiplier(float difficulty)
    {
        if (difficulty <= ClassicDifficulty) return 1f;
        if (difficulty <= MasterDifficulty)
            return 1f + (difficulty - ClassicDifficulty) * (0.8f - 1f) / (MasterDifficulty - ClassicDifficulty);
        return 0.8f;
    }

    /// <summary>Vanilla Utils.Remap with clamped=true.</summary>
    public static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax)
    {
        float t = Math.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return toMin + (toMax - toMin) * t;
    }

    /// <summary>Vanilla NPC.GetStatScalingFactors.</summary>
    public static void GetStatScalingFactors(int numPlayers, out float balance, out float boost)
    {
        balance = 1f;
        boost = 0.35f;
        for (int i = 1; i < numPlayers; i++)
        {
            balance += boost;
            boost += (1f - boost) / 3f;
        }
    }

    /// <summary>
    /// Apply vanilla ScaleStats to one registry entity (Classic stats in ->
    /// difficulty-scaled stats out). Only Enemy-category entities are scaled;
    /// bosses use BossCatalog and town NPCs/critters stay unscaled.
    /// </summary>
    public static ScaledNpcStats ApplyForEntity(Entity entity, string typeId, EntityType data)
    {
        if (data.Category != EntityCategory.Enemy || !VanillaNpcIdMap.TryGet(typeId, out int npcId))
            return new ScaledNpcStats(data.BaseHealth, data.Defense, data.ContactDamage, data.KnockbackResistance);
        Main? main = entity.Player?.MainScene ??
            (entity.IsInsideTree() ? entity.GetTree()?.CurrentScene as Main : null);
        return ApplyForMain(main, npcId, data.BaseHealth, data.Defense, data.ContactDamage, data.KnockbackResistance);
    }

    public static ScaledNpcStats ApplyForMain(
        Main? main, int npcId, int lifeMax, int defense, int damage, float knockbackResistance,
        bool friendly = false, bool townNpc = false, bool boss = false)
    {
        string difficulty = main?.WorldDifficulty ?? "Classic";
        return Apply(npcId, lifeMax, defense, damage, knockbackResistance, difficulty,
            main?.IsHardmode == true, main?.IsBossDefeated("Plantera") == true,
            ActivePlayerCount(main), friendly, townNpc, boss);
    }

    public static int ActivePlayerCount(Main? main)
    {
        if (main == null) return 1;
        int count = main.Player != null && GodotObject.IsInstanceValid(main.Player) ? 1 : 0;
        count += main.Network?.RemotePlayerCount ?? 0;
        return Math.Max(1, count);
    }

    /// <summary>
    /// Faithful port of NPC.ScaleStats. Difficulty values follow GameDifficultyLevel:
    /// Journey=0.5, Classic=1, Expert=2, Master=3, Legendary=4.
    /// </summary>
    public static ScaledNpcStats Apply(
        int npcId, int lifeMax, int defense, int damage, float knockbackResistance,
        string? worldDifficulty, bool hardmode, bool downedPlantBoss,
        int activePlayers = 1, bool friendly = false, bool townNpc = false, bool boss = false)
    {
        int type = EffectiveType(npcId);
        float difficulty = DifficultyLevel(worldDifficulty);

        // EntityRegistry knockbackResistance is stored as 1 - vanilla knockBackResist
        // (round-tripping preserves values including vanilla knockBackResist > 1).
        float vanillaKnockbackResist = 1f - knockbackResistance;

        if (!NeedsExpertScaling.Contains(type) &&
            !(lifeMax > 5 && damage != 0 && !friendly && !townNpc))
            return new ScaledNpcStats(lifeMax, defense, damage, knockbackResistance);

        if (difficulty >= ExpertDifficulty && hardmode)
            ScaleForExpertHardmode(type, downedPlantBoss, boss,
                ref lifeMax, ref defense, ref damage);

        ScaleByDifficulty(type, difficulty, ref lifeMax, ref defense, ref damage,
            ref vanillaKnockbackResist);

        if (difficulty >= ExpertDifficulty)
            ScaleByPlayerCount(type, activePlayers, ref lifeMax, ref vanillaKnockbackResist);

        if (!ProjectileNpc.Contains(type) && lifeMax < 6)
            lifeMax = 6;

        float scaledResistance = 1f - vanillaKnockbackResist;
        return new ScaledNpcStats(lifeMax, defense, damage, scaledResistance);
    }

    /// <summary>
    /// Negative registry NPC IDs are the slime NetID variants (Green Slime -3,
    /// Pinky -4, and the AI_113 variants -3/-4/-7); NPCID.FromNetId maps all of
    /// them to type 1 (Blue Slime) for SetDefaults/ScaleStats flag lookups.
    /// </summary>
    private static int EffectiveType(int npcId) => npcId < 0 ? 1 : npcId;

    private static void ScaleForExpertHardmode(
        int type, bool downedPlantBoss, bool boss,
        ref int lifeMax, ref int defense, ref int damage)
    {
        bool projectile = ProjectileNpc.Contains(type);
        bool apply = !DontDoHardmodeScaling.Contains(type);
        if (boss || lifeMax >= 1000)
            apply = false;
        if (!apply)
            return;

        int num = damage + defense + lifeMax / 4;
        if (num == 0)
            num = 1;
        int num2 = 80;
        if (downedPlantBoss)
            num2 += 20;
        if (num < num2)
        {
            // Matches decompiled source: integer division before widening to float.
            float num3 = num2 / num;
            damage = (int)((float)damage * num3 * 0.9f);
            if (!projectile)
            {
                defense = (int)((float)defense * num3);
                lifeMax = (int)((double)((float)lifeMax * num3) * 1.1);
            }
        }
    }

    private static void ScaleByDifficulty(
        int type, float difficulty,
        ref int lifeMax, ref int defense, ref int damage, ref float vanillaKnockbackResist)
    {
        if (!ProjectileNpc.Contains(type))
            lifeMax = (int)((float)lifeMax * EnemyMaxLifeMultiplier(difficulty));
        damage = (int)((float)damage * EnemyDamageMultiplier(difficulty));
        vanillaKnockbackResist *= KnockbackToEnemiesMultiplier(difficulty);
        ScaleByDifficultyTweaks(type, difficulty, ref lifeMax, ref defense, ref damage);
    }

    private static void ScaleByDifficultyTweaks(
        int type, float difficulty, ref int lifeMax, ref int defense, ref int damage)
    {
        // Vanilla NPC.ScaleStats_ByDifficulty_Tweaks.
        double num = 1.0;
        double num2 = 1.0;
        double num3 = 1.0;

        if (type is 210 or 211)
        {
            num2 = 0.6000000000000001;
            num = 0.6;
            defense = (int)((float)defense * Remap(difficulty, ClassicDifficulty, ExpertDifficulty, 1f, 0.8f));
        }
        else if (type == 5)
        {
            num2 = 0.75;
            num3 *= 0.85;
        }
        else if (type == 4)
        {
            num2 = 0.65;
            num3 *= 0.85;
        }
        else if (type >= 13 && type <= 15)
        {
            num2 = 0.7;
            num3 *= 0.85;
            if (type == 13)
                num *= 1.1;
            if (type == 14)
                num *= 0.8;
            if (type == 15)
                num *= 0.8;
            if (difficulty >= ExpertDifficulty)
                defense += 2;
        }
        else if (type is 266 or 267)
        {
            num2 = 0.85;
            num3 *= 0.85;
            num *= 0.9;
        }
        else if (type == 50)
        {
            num2 = 0.7;
            num3 *= 0.85;
            num *= 0.8;
        }
        else if (type == 471)
        {
            num2 = 0.85;
        }
        else if (type == 472)
        {
            num2 = 0.85;
            num *= 0.8;
        }
        else if (type == 492)
        {
            num2 = 0.85;
        }
        else if (type is 393 or 394 or 395)
        {
            num2 = 0.85;
        }
        else if (type == 222)
        {
            num2 = 0.7;
            num3 *= 0.85;
            num *= 0.9;
        }
        else if (type == 35)
        {
            num3 *= 0.85;
            num *= 1.1;
        }
        else if (type == 36)
        {
            num2 = 1.3;
            num3 *= 0.85;
            num *= 1.1;
        }
        else if (type == 668)
        {
            num2 = 0.85;
            num3 *= 0.85;
        }
        else if (type is 113 or 114)
        {
            num2 = 0.7;
            num3 *= 0.85;
            num *= 1.5;
            if (difficulty >= ExpertDifficulty)
                defense += 6;
        }
        else if (type == 115)
        {
            num2 = 0.7;
            if (difficulty >= ExpertDifficulty)
                defense += 6;
        }
        else if (type == 116)
        {
            num2 = 0.7;
        }
        else if (type is 117 or 118 or 119)
        {
            num2 = 0.8;
        }
        else if (type == 657)
        {
            num2 = 0.8;
            num3 *= 0.85;
        }
        else if (type >= 658 && type <= 660)
        {
            num2 = 0.75;
            num3 *= 0.85;
        }
        else if (type >= 134 && type <= 136)
        {
            num2 = 0.75;
            num3 *= 0.85;
            if (type == 134)
                num *= 2.0;
            if (type == 135)
                num *= 0.85;
            if (type == 136)
                num *= 0.85;
        }
        else if (type == 139)
        {
            num2 = 0.75;
            num *= 0.8;
        }
        else if (type >= 127 && type <= 131)
        {
            num2 = 0.75;
            num3 *= 0.85;
            num *= 0.85;
        }
        else if (type >= 125 && type <= 126)
        {
            num2 = 0.75;
            num3 *= 0.85;
            num *= 0.85;
        }
        else if (type == 262)
        {
            num2 = 0.7;
            num3 *= 0.85;
            num *= 1.15;
        }
        else if (type == 264)
        {
            num3 *= 0.85;
            num *= 1.15;
        }
        else if (type == 636)
        {
            num2 = 0.7;
            num3 *= 0.85;
        }
        else if (type >= 245 && type <= 249)
        {
            num2 = 0.75;
            num3 *= 0.85;
            num *= 0.8;
        }
        else if (type == 370)
        {
            num2 = 0.65;
            num3 *= 0.85;
            num *= 0.7;
        }
        else if (type is 371 or 372 or 373)
        {
            if (type != 371)
                num2 = 0.75;
            num *= 0.75;
        }
        else if (type is 439 or 440 or (>= 454 and <= 459) or 522 or 523)
        {
            if (type != 522)
            {
                num2 = 0.75;
                num3 *= 0.85;
            }
            num *= 0.75;
        }
        else if (type is 396 or 397 or 398)
        {
            num2 = 0.75;
            num3 *= 0.85;
            num *= 0.75;
        }
        else if (type == 551)
        {
            num2 = 0.75;
            num3 *= 0.85;
            num *= 0.65;
        }
        else if (OldOnesArmyInvasionGroupCheck.Contains(type))
        {
            num3 *= 0.85;
        }

        if (InvasionGroupMinusOne.Contains(type) || InvasionGroupMinusTwo.Contains(type))
        {
            switch (type)
            {
                case 315:
                case 325:
                case 327:
                case 344:
                case 345:
                case 346:
                    num2 = 0.65;
                    num3 *= 0.85;
                    num *= 0.75;
                    break;
                default:
                    num2 = 0.75;
                    num *= 0.75;
                    break;
            }
        }

        float num4 = 1f;
        num4 *= Remap(difficulty, ClassicDifficulty, ExpertDifficulty, 1f, (float)num2);
        num4 *= Remap(difficulty, ExpertDifficulty, MasterDifficulty, 1f, (float)num3);
        lifeMax = (int)Math.Round((float)lifeMax * num4);
        float num5 = 1f;
        num5 *= Remap(difficulty, ClassicDifficulty, ExpertDifficulty, 1f, (float)num);
        damage = (int)Math.Round((float)damage * num5);
    }

    private static void ScaleByPlayerCount(
        int type, int numPlayers, ref int lifeMax, ref float vanillaKnockbackResist)
    {
        // Vanilla NPC.ScaleStats_ByPlayerCount.
        GetStatScalingFactors(numPlayers, out float balance, out float boost);
        double num = 1.0;
        if (type == 4)
            num *= balance;
        if (type >= 13 && type <= 15)
            num *= balance;
        if (type is 266 or 267)
        {
            num *= balance;
            for (float num2 = 1f; num2 < balance; num2 += 0.34f)
            {
                if (vanillaKnockbackResist < 0.1f)
                {
                    vanillaKnockbackResist = 0f;
                    break;
                }
                vanillaKnockbackResist *= 0.8f;
            }
        }
        if (type == 50)
            num *= balance;
        if (type == 471)
            num *= Lerp(1.0, balance, 2.0 / 3.0);
        if (type == 472)
            num *= Lerp(1.0, balance, 0.5);
        if (type == 222)
            num *= balance;
        if (type == 35 || type == 36)
            num *= balance;
        if (type == 668)
            num *= balance;
        if (type is 113 or 114)
        {
            num *= balance;
        }
        else if (type == 115)
        {
            num *= balance;
            if (numPlayers > 4)
                vanillaKnockbackResist = 0f;
            else if (numPlayers > 1)
                vanillaKnockbackResist *= 1f - boost;
        }
        else if (type == 116)
        {
            num *= balance;
            if (numPlayers > 4)
                vanillaKnockbackResist = 0f;
            else if (numPlayers > 1)
                vanillaKnockbackResist *= 1f - boost;
        }
        if (type == 657)
            num *= balance;
        if (type >= 658 && type <= 660)
            num *= balance;
        if (type >= 134 && type <= 136)
            num *= balance;
        else if (type == 139)
            num *= Lerp(1.0, balance, 2.0 / 3.0);
        if (type >= 127 && type <= 131)
            num *= balance;
        if (type >= 125 && type <= 126)
            num *= balance;
        if (type == 262)
            num *= balance;
        else if (type == 264)
            num *= balance;
        if (type == 636)
            num *= balance;
        if (type >= 245 && type <= 249)
            num *= balance;
        if (type == 370)
            num *= balance;
        if (type is 439 or 440 or (>= 454 and <= 459) or 523)
            num *= balance;
        if (type is 397 or 396 or 398)
            num *= balance;
        if (type == 551)
            num *= balance;
        else if (BelongsToInvasionOldOnesArmy.Contains(type))
            num *= Lerp(1.0, balance, 0.8571428656578064);

        if (InvasionGroupMinusOne.Contains(type) || InvasionGroupMinusTwo.Contains(type))
        {
            if (type is not (315 or 325 or 327 or 344 or 345 or 346))
                num *= 1.0 + (numPlayers - 1) * 0.2;
        }

        lifeMax = (int)Math.Round(lifeMax * num);
    }

    private static double Lerp(double value1, double value2, double amount) =>
        value1 + (value2 - value1) * amount;
}
