using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.8.5 ItemDropDatabase.RegisterDD2EventDrops / RegisterBossTrophies rules for
/// Old One's Army bosses. T1/T2 bosses have no Treasure Bag; drops are rolled directly.
/// The rng delegate returns an integer in [0, max-1] to keep the rules deterministically testable.
/// </summary>
public static class Dd2BossDropCatalog
{
    private static readonly string[] DarkMageAccessories = ["SquireShield", "ApprenticeScarf"];
    private static readonly string[] DarkMagePets = ["DD2PetDragon", "DD2PetGato"];
    private static readonly string[] OgreAccessories = ["HuntressBuckler", "MonkBelt"];
    private static readonly string[] OgreWeapons =
        ["BookStaff", "DD2PhoenixBow", "DD2SquireDemonSword", "MonkStaffT1", "MonkStaffT2"];

    public readonly record struct Dd2BossDrop(string ItemId, int Amount = 1);

    public static List<string> RollDd2BossDrops(string typeId, string difficulty, Func<int, int> next)
    {
        var result = new List<string>();
        foreach (var drop in RollDd2BossDropStacks(typeId, difficulty, next))
            result.Add(drop.ItemId);
        return result;
    }

    public static List<Dd2BossDrop> RollDd2BossDropStacks(string typeId, string difficulty, Func<int, int> next)
    {
        var drops = new List<Dd2BossDrop>();
        if (typeId is not ("DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3")) return drops;
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        bool master = difficulty is "Master" or "Legendary";

        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        void Add(string itemId, int amount = 1) => drops.Add(new Dd2BossDrop(itemId, amount));
        void Pick(string[] options, int denominator)
        {
            if (Chance(denominator))
                Add(options[next(options.Length)]);
        }
        void OneOf(string[] options) => Add(options[next(options.Length)]);
        void OneOfOrChance(string[] options, int denominator)
        {
            if (Chance(denominator)) OneOf(options);
        }

        // RegisterBossTrophies: 1/10 trophy for all Old One's Army boss variants.
        bool darkMage = typeId is "DarkMage" or "DarkMageT3";
        if (Chance(10)) Add(darkMage ? "BossTrophyDarkmage" : "BossTrophyOgre");

        switch (typeId)
        {
            case "DarkMage":
                if (Chance(7)) Add("BossMaskDarkMage");
                OneOfOrChance(DarkMageAccessories, expert ? 1 : 2);
                OneOfOrChance(DarkMagePets, expert ? 2 : 3);
                // RegisterDD2EventDrops: War Table 1/2 (1/1 expert), Banner 1/2 x4 (1/1 x4 expert).
                if (Chance(expert ? 1 : 2)) Add("WarTable");
                if (Chance(expert ? 1 : 2)) Add("WarTableBanner", 4);
                if (master && Chance(4)) Add("DarkMageBookMountItem");
                break;
            case "DarkMageT3":
                if (Chance(14)) Add("BossMaskDarkMage");
                Pick(DarkMageAccessories, 6);
                Pick(DarkMagePets, 6);
                // War Table 1/8 (1/4 expert), Banner 1/8 x4 (1/4 expert).
                if (Chance(expert ? 4 : 8)) Add("WarTable");
                if (Chance(expert ? 4 : 8)) Add("WarTableBanner", 4);
                if (master)
                {
                    Add("DarkMageMasterTrophy");
                    if (Chance(4)) Add("DarkMageBookMountItem");
                }
                break;
            case "Ogre":
                if (Chance(7)) Add("BossMaskOgre");
                OneOfOrChance(OgreAccessories, expert ? 2 : 3);
                OneOfOrChance(OgreWeapons, expert ? 1 : 2);
                // War Table 1/4 (1/2 expert), Banner 1/4 x4 (1/2 x4 expert).
                if (Chance(expert ? 2 : 4)) Add("WarTable");
                if (Chance(expert ? 2 : 4)) Add("WarTableBanner", 4);
                if (Chance(expert ? 4 : 5)) Add("DD2PetGhost");
                break;
            case "OgreT3":
                if (Chance(14)) Add("BossMaskOgre");
                Pick(OgreAccessories, 6);
                Pick(OgreWeapons, 4);
                // War Table 1/8 (1/4 expert), Banner 1/8 x4 (1/4 expert).
                if (Chance(expert ? 4 : 8)) Add("WarTable");
                if (Chance(expert ? 4 : 8)) Add("WarTableBanner", 4);
                if (Chance(10)) Add("DD2PetGhost");
                if (master)
                {
                    Add("OgreMasterTrophy");
                    if (Chance(4)) Add("DD2OgrePetItem");
                }
                break;
        }
        return drops;
    }
}
