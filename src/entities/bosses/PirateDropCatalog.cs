using System;
using System.Collections.Generic;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.8.5 ItemDropDatabase.RegisterPirateDrops / RegisterBossTrophies rules for
/// Pirate Invasion enemies (NPC 212-216), Pirate Captain (216) and the Flying Dutchman (491).
/// </summary>
public static class PirateDropCatalog
{
    public readonly record struct PirateDrop(string ItemId, int Amount = 1);

    private static readonly string[] GoldenFurniture =
    [
        "GoldenChair", "GoldenToilet", "GoldenDoor", "GoldenTable", "GoldenBed",
        "GoldenPiano", "GoldenDresser", "GoldenSofa", "GoldenSink", "GoldenChest",
        "GoldenBathtub", "GoldenWorkbench", "GoldenClock", "GoldenLamp", "GoldenBookcase",
        "GoldenChandelier", "GoldenLantern", "GoldenCandelabra", "GoldenCandle",
    ];

    public static IReadOnlyList<string> GoldenFurnitureItems => GoldenFurniture;

    public static List<PirateDrop> RollEnemyDrops(int npcId, Func<int, int> next)
    {
        var drops = new List<PirateDrop>();
        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        int Range(int min, int max) => max <= min ? min : min + next(max - min + 1);
        void Add(string id, int amount = 1)
        {
            if (amount > 0) drops.Add(new PirateDrop(id, amount));
        }

        // NPC 212 Pirate Deckhand / 213 Pirate Corsair / 214 Pirate Deadeye / 215 Pirate Crossbower.
        if (npcId is >= 212 and <= 215)
        {
            if (Chance(4000)) Add("CoinGun");
            if (Chance(2000)) Add("LuckyCoin");
            if (Chance(1000)) Add("DiscountCard");
            if (Chance(1000)) Add("PirateStaff");
            if (Chance(500)) Add("GoldRing");
            if (Chance(200)) Add("Cutlass");
            if (Chance(200)) Add("DeadCellsBarrelLauncher");
            if (Chance(500)) Add("SailorHat");
            if (Chance(500)) Add("EyePatch");
            if (Chance(500)) Add("SailorShirt");
            if (Chance(500)) Add("SailorPants");
            foreach (string furniture in GoldenFurniture)
                if (Chance(300)) Add(furniture);
            if (Chance(150)) Add("GoldenPlatform", Range(80, 130));
            if (Chance(500)) Add("BuccaneerBandana");
            if (Chance(500)) Add("BuccaneerShirt");
            if (Chance(500)) Add("BuccaneerPants");
        }
        // NPC 216 Pirate Captain has 4x boosted rates for the seven equipment drops.
        else if (npcId == 216)
        {
            if (Chance(1000)) Add("CoinGun");
            if (Chance(500)) Add("LuckyCoin");
            if (Chance(250)) Add("DiscountCard");
            if (Chance(250)) Add("PirateStaff");
            if (Chance(125)) Add("GoldRing");
            if (Chance(50)) Add("Cutlass");
            if (Chance(50)) Add("DeadCellsBarrelLauncher");
        }
        return drops;
    }

    public static List<PirateDrop> RollShipDrops(string difficulty, Func<int, int> next)
    {
        var drops = new List<PirateDrop>();
        bool Chance(int denominator) => denominator <= 1 || next(Math.Max(1, denominator)) == 0;
        bool master = difficulty is "Master" or "Legendary";

        if (Chance(50)) drops.Add(new PirateDrop("CoinGun"));
        if (Chance(15)) drops.Add(new PirateDrop("LuckyCoin"));
        if (Chance(15)) drops.Add(new PirateDrop("DiscountCard"));
        if (Chance(15)) drops.Add(new PirateDrop("PirateStaff"));
        if (Chance(15)) drops.Add(new PirateDrop("GoldRing"));
        if (Chance(20)) drops.Add(new PirateDrop("PirateMinecart"));
        if (Chance(10)) drops.Add(new PirateDrop("Cutlass"));
        if (Chance(10)) drops.Add(new PirateDrop("DeadCellsBarrelLauncher"));
        // OneFromOptions(1, ...19 golden furniture pieces): always exactly one.
        int pick = Math.Clamp(next(GoldenFurniture.Length), 0, GoldenFurniture.Length - 1);
        drops.Add(new PirateDrop(GoldenFurniture[pick]));
        // RegisterBossTrophies: 1/10 trophy (not gated by difficulty or Expert condition).
        if (Chance(10)) drops.Add(new PirateDrop("FlyingDutchmanTrophy"));
        if (master)
        {
            drops.Add(new PirateDrop("FlyingDutchmanMasterTrophy"));
            if (Chance(4)) drops.Add(new PirateDrop("PirateShipMountItem"));
        }
        return drops;
    }
}
