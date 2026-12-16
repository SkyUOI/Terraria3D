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

    public static List<string> RollDd2BossDrops(string typeId, string difficulty, Func<int, int> next)
    {
        var drops = new List<string>();
        if (typeId is not ("DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3")) return drops;
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        bool master = difficulty is "Master" or "Legendary";

        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        void Pick(string[] options, int denominator)
        {
            if (Chance(denominator))
                drops.Add(options[next(options.Length)]);
        }
        void OneOf(string[] options) => drops.Add(options[next(options.Length)]);

        // RegisterBossTrophies: 1/10 trophy for all Old One's Army boss variants.
        bool darkMage = typeId is "DarkMage" or "DarkMageT3";
        if (Chance(10)) drops.Add(darkMage ? "BossTrophyDarkmage" : "BossTrophyOgre");

        switch (typeId)
        {
            case "DarkMage":
                if (Chance(7)) drops.Add("BossMaskDarkMage");
                OneOfOrChance(DarkMageAccessories, expert ? 1 : 2);
                Pick(DarkMagePets, expert ? 2 : 3);
                if (master && Chance(4)) drops.Add("DarkMageBookMountItem");
                break;
            case "DarkMageT3":
                if (Chance(14)) drops.Add("BossMaskDarkMage");
                Pick(DarkMageAccessories, 6);
                Pick(DarkMagePets, 6);
                if (master)
                {
                    drops.Add("DarkMageMasterTrophy");
                    if (Chance(4)) drops.Add("DarkMageBookMountItem");
                }
                break;
            case "Ogre":
                if (Chance(7)) drops.Add("BossMaskOgre");
                OneOfOrChance(OgreAccessories, expert ? 2 : 3);
                Pick(OgreWeapons, expert ? 1 : 2);
                if (Chance(expert ? 4 : 5)) drops.Add("DD2PetGhost");
                break;
            case "OgreT3":
                if (Chance(14)) drops.Add("BossMaskOgre");
                Pick(OgreAccessories, 6);
                Pick(OgreWeapons, 4);
                if (Chance(10)) drops.Add("DD2PetGhost");
                if (master)
                {
                    drops.Add("OgreMasterTrophy");
                    if (Chance(4)) drops.Add("DD2OgrePetItem");
                }
                break;
        }
        return drops;

        void OneOfOrChance(string[] options, int denominator)
        {
            if (Chance(denominator)) OneOf(options);
        }
    }
}
