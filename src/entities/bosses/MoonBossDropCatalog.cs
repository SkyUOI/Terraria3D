using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.8.5 ItemDropDatabase.RegisterBoss_PumpkinMoon / RegisterBoss_FrostMoon rules.
/// Moon bosses have no Treasure Bags: normal drops are gated by the active moon event's wave
/// (PumpkinMoonDropGatingChance / FrostMoonDropGatingChance) and trophies additionally require
/// wave 15+ with the per-wave trophy denominator. Master drops still sit under the event gate.
/// </summary>
public static class MoonBossDropCatalog
{
    public readonly record struct MoonBossDrop(string ItemId, int Amount = 1);

    private static readonly string[] MourningWoodWeapons = ["SpookyHook", "SpookyTwig", "StakeLauncher", "CursedSapling", "NecromanticScroll"];
    private static readonly string[] PumpkingWeapons =
        ["CandyCornRifle", "JackOLanternLauncher", "BlackFairyDust", "TheHorsemansBlade", "BatScepter", "RavenStaff", "ScytheWhip", "SpiderEgg"];
    private static readonly string[] EverscreamWeapons = ["ChristmasHook", "ChristmasTreeSword", "Razorpine"];
    private static readonly string[] IceQueenWeapons = ["BlizzardStaff", "SnowmanCannon", "NorthPole"];
    private static readonly string[] SantaWeapons = ["ElfMelter", "ChainGun"];

    public static List<MoonBossDrop> Roll(string typeId, string difficulty, int wave, bool eventActive,
        Func<int, int> next, float playerLuck = 0f)
    {
        var drops = new List<MoonBossDrop>();
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        bool master = difficulty is "Master" or "Legendary";

        void Add(string id, int amount = 1)
        {
            if (amount > 0) drops.Add(new MoonBossDrop(id, amount));
        }
        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        void Pick(string[] options)
        {
            if (options.Length > 0) Add(options[Math.Clamp(next(options.Length), 0, options.Length - 1)]);
        }
        int Range(int min, int max) => max <= min ? min : min + next(max - min + 1);
        void Stack(string id, int min, int max) => drops.Add(new MoonBossDrop(id, Range(min, max)));

        // Vanilla spooky wood drops are not gated by the moon event itself.
        if (typeId == "MourningWood")
        {
            if (master) Stack("SpookyWood", 15, 30);
            else if (expert) Stack("SpookyWood", 25, 40);
            else Stack("SpookyWood", 30, 50);
        }

        bool pumpkin = typeId is "MourningWood" or "Pumpking";
        bool frost = typeId is "Everscream" or "IceQueen" or "SantaNK1";
        if (!pumpkin && !frost) return drops;
        if (!eventActive) return drops;

        bool isPumpkinEvent = typeId is "MourningWood" or "Pumpking";
        int effectiveWave = Math.Max(1, Math.Min(20, wave));
        if (!PassesEventGate(isPumpkinEvent, difficulty, effectiveWave, next, playerLuck)) return drops;

        bool trophyChance()
        {
            if (effectiveWave < 15) return false;
            int denom = effectiveWave switch
            {
                <= 16 => 4,
                <= 18 => 3,
                _ => 2,
            };
            if (expert && Chance(3)) denom--;
            return Chance(Math.Max(1, denom));
        }

        switch (typeId)
        {
            case "MourningWood":
                Pick(MourningWoodWeapons);
                if (LastPickIsStakeLauncher(drops)) Stack("Stake", 30, 60);
                if (trophyChance()) Add("MourningWoodTrophy");
                if (expert && Chance(5)) Add("WitchBroom");
                if (master)
                {
                    Add("MourningWoodMasterTrophy");
                    if (Chance(4)) Add("SpookyWoodMountItem");
                }
                break;
            case "Pumpking":
                {
                    string pick = PumpkingWeapons[Math.Clamp(next(PumpkingWeapons.Length), 0, PumpkingWeapons.Length - 1)];
                    Add(pick);
                    if (pick == "CandyCornRifle") Stack("CandyCorn", 50, 100);
                    else if (pick == "JackOLanternLauncher") Stack("ExplosiveJackOLantern", 25, 50);
                    if (trophyChance()) Add("PumpkingTrophy");
                    if (master)
                    {
                        Add("PumpkingMasterTrophy");
                        if (Chance(4)) Add("PumpkingPetItem");
                    }
                    break;
                }
            case "Everscream":
                if (Chance(15)) Add("FestiveWings"); else Pick(EverscreamWeapons);
                if (trophyChance()) Add("EverscreamTrophy");
                if (master)
                {
                    Add("EverscreamMasterTrophy");
                    if (Chance(4)) Add("EverscreamPetItem");
                }
                break;
            case "IceQueen":
                if (effectiveWave >= 15 && Chance(15)) Add("ReindeerBells");
                if (Chance(15)) Add("BabyGrinchMischiefWhistle"); else Pick(IceQueenWeapons);
                if (trophyChance()) Add("IceQueenTrophy");
                if (master)
                {
                    Add("IceQueenMasterTrophy");
                    if (Chance(4)) Add("IceQueenPetItem");
                }
                break;
            case "SantaNK1":
                Pick(SantaWeapons);
                if (trophyChance()) Add("SantaNK1Trophy");
                if (master)
                {
                    Add("SantankMasterTrophy");
                    if (Chance(4)) Add("SantankMountItem");
                }
                break;
        }
        return drops;
    }

    private static bool LastPickIsStakeLauncher(List<MoonBossDrop> drops)
    {
        // The most recent drop before the trophy checks was the weapon choice; only
        // Mourning Wood has a non-empty weapon pool so inspect the last stack added.
        // This helper is called before trophy rolls, immediately after Pick().
        return drops.Count > 0 && drops[^1].ItemId == "StakeLauncher";
    }

    /// <summary>
    /// Vanilla PumpkinMoon/FrostMoonDropGatingChance wave-based condition. The gating roll
    /// uses Player.RollLuck(denominator) == 0, so positive/negative luck boosts/reduces the
    /// chance just like the source condition.
    /// </summary>
    private static bool PassesEventGate(bool pumpkin, string difficulty, int wave, Func<int, int> next,
        float playerLuck = 0f)
    {
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        int waveNumber = Math.Max(1, wave) + (expert ? 5 : 0);
        int denominator = pumpkin
            ? (int)((24 - waveNumber) / 2.5) - (expert ? 1 : 0)
            : (int)((28 - waveNumber) / 2.5) - (expert ? 2 : 0);
        denominator = Math.Max(1, denominator);
        if (denominator <= 1) return true;
        if (Math.Abs(playerLuck) < 0.0001f) return next(denominator) == 0;
        return RollLuckZero(playerLuck, denominator, next);
    }

    /// <summary>
    /// Deterministic mirror of Terraria.GameContent.Luck.RollLuck(luck, range) == 0 using
    /// only a Func&lt;int,int&gt; next(max) source. Untouched next(max) sequence when luck is
    /// zero is handled by PassesEventGate above.
    /// </summary>
    public static bool RollLuckZero(float luck, int range, Func<int, int> next)
    {
        range = Math.Max(1, range);
        if (range <= 1) return true;
        if (Math.Abs(luck) < 0.0001f) return next(range) == 0;
        float roll = Math.Clamp((next(10000) % 10000) / 10000f, 0f, 0.9999f);
        if (luck > 0f && roll < luck)
        {
            int low = range / 2;
            if (low <= 0) return true;
            int reduced = low + next(Math.Max(1, range - low));
            return reduced <= 1 || next(reduced) == 0;
        }
        if (luck < 0f && roll < -luck)
        {
            int expanded = range + next(range);
            return expanded <= 1 || next(expanded) == 0;
        }
        return next(range) == 0;
    }

    /// <summary>
    /// Non-boss moon event drops from ItemDropDatabase.RegisterBoss_PumpkinMoon /
    /// RegisterBoss_FrostMoon: Headless Horseman (315) Jack-o'-lantern Mask (1/20 gated),
    /// Scarecrow variants 305-314 vanity set (1/10 gated), and Zombie Elf 338-340 vanity
    /// set (1/200). Present Mimic's seasonal Christmas Present (1869) drop is omitted
    /// because Terraria3D has no seasonal calendar flag.
    /// </summary>
    public static List<MoonBossDrop> RollEnemyDrops(int npcId, string difficulty, int wave,
        bool pumpkinMoonActive, bool frostMoonActive, Func<int, int> next, float playerLuck = 0f)
    {
        var drops = new List<MoonBossDrop>();
        if (npcId is >= 305 and <= 314)
        {
            if (!pumpkinMoonActive) return drops;
            if (!PassesEventGate(true, difficulty, Math.Max(1, Math.Min(20, wave)), next, playerLuck)) return drops;
            if (next(10) != 0) return drops;
            string[] pieces = ["ScarecrowHat", "ScarecrowShirt", "ScarecrowPants"];
            drops.Add(new MoonBossDrop(pieces[Math.Clamp(next(pieces.Length), 0, pieces.Length - 1)]));
        }
        else if (npcId == 315)
        {
            if (!pumpkinMoonActive) return drops;
            if (!PassesEventGate(true, difficulty, Math.Max(1, Math.Min(20, wave)), next, playerLuck)) return drops;
            if (next(20) == 0) drops.Add(new MoonBossDrop("JackOLanternMask"));
        }
        else if (npcId is >= 338 and <= 340)
        {
            if (!frostMoonActive) return drops;
            if (next(200) != 0) return drops;
            string[] pieces = ["ElfHat", "ElfShirt", "ElfPants"];
            drops.Add(new MoonBossDrop(pieces[Math.Clamp(next(pieces.Length), 0, pieces.Length - 1)]));
        }
        return drops;
    }
}
