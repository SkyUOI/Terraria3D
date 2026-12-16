using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.8.5 ItemDropDatabase.RegisterMartianDrops drop tables for Martian Madness
/// enemies and the Martian Saucer (NPC 395 core drop rules; no Treasure Bag).
/// </summary>
public static class MartianDropCatalog
{
    public readonly record struct MartianDrop(string ItemId, int Amount = 1);

    private static readonly int[] PlatingNpcs = [520, 383, 389, 385, 382, 381, 390, 386];
    private static readonly int[] UniformNpcs = [383, 389, 386];
    private static readonly int[] CostumeNpcs = [385, 382, 381, 390];
    private static readonly string[] SaucerWeapons =
        ["Xenopopper", "XenoStaff", "LaserMachinegun", "ElectrosphereLauncher", "InfluxWaver", "CosmicCarKey"];

    public static List<MartianDrop> RollEnemyDrops(int npcId, Func<int, int> next)
    {
        var drops = new List<MartianDrop>();
        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        int Range(int min, int max) => max <= min ? min : min + next(max - min + 1);
        void Add(string id, int amount = 1)
        {
            if (amount > 0) drops.Add(new MartianDrop(id, amount));
        }

        if (Array.IndexOf(PlatingNpcs, npcId) >= 0)
        {
            if (Chance(8)) Add("MartianConduitPlating", Range(8, 20));
            if (Chance(800)) Add("LaserDrill");
            if (Chance(800)) Add("AntiGravityHook");
            if (Chance(800)) Add("ChargedBlasterCannon");
        }
        if (Array.IndexOf(UniformNpcs, npcId) >= 0)
        {
            if (Chance(200)) Add("MartianUniformHelmet");
            if (Chance(200)) Add("MartianUniformTorso");
            if (Chance(200)) Add("MartianUniformPants");
        }
        if (Array.IndexOf(CostumeNpcs, npcId) >= 0)
        {
            if (Chance(200)) Add("MartianCostumeMask");
            if (Chance(200)) Add("MartianCostumeShirt");
            if (Chance(200)) Add("MartianCostumePants");
        }
        // Scutlix Gunner (NPC 390) drops the Brain Scrambler mount item at 1/30.
        if (npcId == 390 && Chance(30))
            Add("BrainScrambler");
        return drops;
    }

    public static List<MartianDrop> RollSaucerDrops(string difficulty, Func<int, int> next)
    {
        var drops = new List<MartianDrop>();
        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        bool master = difficulty is "Master" or "Legendary";

        // One of six boss weapons/mount is guaranteed for all difficulties.
        int pick = Math.Clamp(next(SaucerWeapons.Length), 0, SaucerWeapons.Length - 1);
        drops.Add(new MartianDrop(SaucerWeapons[pick]));
        if (Chance(10)) drops.Add(new MartianDrop("MartianSaucerTrophy"));
        if (Chance(50)) drops.Add(new MartianDrop("ArcSurge"));
        if (master)
        {
            drops.Add(new MartianDrop("UFOMasterTrophy"));
            if (Chance(4)) drops.Add(new MartianDrop("MartianPetItem"));
        }
        return drops;
    }
}
