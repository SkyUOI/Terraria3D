using System;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.6.2 ItemDropDatabase boss item drops. Boss item drops are not rolled
/// through the legacy per-entry LootComponent tables (which rolled every row
/// independently); each boss's rules are mirrored here so Expert/Master only receive
/// their treasure bag/relic/pet instead of also dropping Classic items.
/// </summary>
public partial class Boss
{
    private static bool RollDropChance(int denominator, int numerator = 1)
    {
        if (denominator <= 1) return numerator >= 1;
        return (int)(GD.Randi() % (uint)denominator) < numerator;
    }

    private void SpawnDropOneOf(string source, params string[] options)
    {
        if (options.Length == 0) return;
        SpawnItemDrop(options[(int)(GD.Randi() % (uint)options.Length)], 1, source);
    }

    /// <summary>Vanilla ItemDropDatabase.RegisterBossTrophies: 1/10 trophy in every difficulty.</summary>
    private void SpawnBossTrophyIfRolled(string itemId)
    {
        if (RollDropChance(10)) SpawnItemDrop(itemId, 1, TypeId);
    }

    private void SpawnLegacyBossDrops(Main main, bool suppressDrops)
    {
        switch (TypeId)
        {
            case "EyeOfCthulhu":
                if (suppressDrops) return;
                SpawnEyeOfCthulhuDrops(main);
                break;
            case "EaterOfWorlds":
                if (suppressDrops) return;
                SpawnEaterOfWorldsDrops(main);
                break;
            case "BrainOfCthulhu":
                if (suppressDrops) return;
                SpawnBrainOfCthulhuDrops(main);
                break;
            case "QueenBee":
                if (suppressDrops) return;
                SpawnQueenBeeDrops(main);
                break;
            case "Skeletron":
                if (suppressDrops) return;
                SpawnSkeletronDrops(main);
                break;
            case "WallOfFlesh":
                if (suppressDrops) return;
                SpawnWallOfFleshDrops(main);
                break;
            case "Retinazer":
            case "Spazmatism":
                SpawnTwinsDrops(main, suppressDrops);
                break;
            case "TheDestroyer":
                if (suppressDrops) return;
                SpawnDestroyerDrops(main);
                break;
            case "SkeletronPrime":
                if (suppressDrops) return;
                SpawnSkeletronPrimeDrops(main);
                break;
            case "Plantera":
                if (suppressDrops) return;
                SpawnPlanteraDrops(main, firstKill: main.Persistence?.DefeatedBosses.Contains("Plantera") != true);
                break;
            case "Golem":
                if (suppressDrops) return;
                SpawnGolemDrops(main);
                break;
            case "LunaticCultist":
                if (suppressDrops) return;
                SpawnLunaticCultistDrops(main);
                break;
        }
    }

    // Vanilla ItemDropDatabase.RegisterBoss_EOC.
    private void SpawnEyeOfCthulhuDrops(Main main)
    {
        SpawnBossTrophyIfRolled("EyeofCthulhuTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("EyeMask", 1, TypeId);
        if (RollDropChance(40)) SpawnItemDrop("Binoculars", 1, TypeId);
        SpawnItemDrop("UnholyArrow", GD.RandRange(20, 50), TypeId);
        if (string.Equals(BiomeDetector.WorldEvil, "Crimson", StringComparison.OrdinalIgnoreCase))
        {
            SpawnItemDrop("CrimtaneOre", GD.RandRange(30, 90), TypeId);
            SpawnItemDrop("CrimsonSeeds", GD.RandRange(1, 3), TypeId);
        }
        else
        {
            SpawnItemDrop("DemoniteOre", GD.RandRange(30, 90), TypeId);
            SpawnItemDrop("CorruptSeeds", GD.RandRange(1, 3), TypeId);
        }
    }

    // Vanilla ItemDropDatabase.RegisterBoss_EOW. Every worm segment rolls its own
    // ShadowScale/DemoniteOre drop; the last segment (boss flag) also rolls the boss table.
    private void SpawnEaterOfWorldsDrops(Main main)
    {
        bool expert = BossCatalog.IsExpertOrHigher(main.WorldDifficulty);
        bool master = BossCatalog.IsMasterOrHigher(main.WorldDifficulty);
        int segments = (this as WormBoss)?.SegmentCount ?? 67;
        int shadowScales = 0;
        int segmentOre = 0;
        for (int i = 0; i < segments; i++)
        {
            int scaleDenominator = master ? 10 : expert ? 5 : 2;
            if (RollDropChance(scaleDenominator))
                shadowScales += GD.RandRange(1, 2);
            if (master)
            {
                if (RollDropChance(3)) segmentOre += GD.RandRange(1, 2);
            }
            else if (expert)
            {
                if (RollDropChance(2)) segmentOre += GD.RandRange(1, 3);
            }
            else if (RollDropChance(2))
            {
                segmentOre += GD.RandRange(2, 5);
            }
        }
        if (shadowScales > 0) SpawnItemDrop("ShadowScale", shadowScales, TypeId);
        if (segmentOre > 0) SpawnItemDrop("DemoniteOre", segmentOre, TypeId);
        SpawnBossTrophyIfRolled("EaterofWorldsTrophy");
        if (expert) return;
        SpawnItemDrop("DemoniteOre", GD.RandRange(20, 60), TypeId);
        if (RollDropChance(20)) SpawnItemDrop("EatersBone", 1, TypeId);
        if (RollDropChance(7)) SpawnItemDrop("EaterMask", 1, TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_BOC.
    private void SpawnBrainOfCthulhuDrops(Main main)
    {
        SpawnBossTrophyIfRolled("BrainofCthulhuTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        SpawnItemDrop("CrimtaneOre", GD.RandRange(40, 90), TypeId);
        if (RollDropChance(7)) SpawnItemDrop("BrainMask", 1, TypeId);
        if (RollDropChance(20)) SpawnItemDrop("BoneRattle", 1, TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_QueenBee.
    private void SpawnQueenBeeDrops(Main main)
    {
        SpawnBossTrophyIfRolled("QueenBeeTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("BeeMask", 1, TypeId);
        SpawnDropOneOf(TypeId, "BeeGun", "BeeKeeper", "BeesKnees");
        if (RollDropChance(3)) SpawnItemDrop("HoneyComb", 1, TypeId);
        if (RollDropChance(15)) SpawnItemDrop("Nectar", 1, TypeId);
        if (RollDropChance(20)) SpawnItemDrop("HoneyedGoggles", 1, TypeId);
        if (RollDropChance(15)) SpawnItemDrop("QueenOfBees", 1, TypeId);
        if (RollDropChance(3))
        {
            SpawnItemDrop("HiveWand", 1, TypeId);
        }
        else if (RollDropChance(2))
        {
            SpawnDropOneOf(TypeId, "BeeHat", "BeeShirt", "BeePants");
        }
        if (RollDropChance(4, 3))
            SpawnItemDrop("Beenade", GD.RandRange(10, 30), TypeId);
        SpawnItemDrop("BeeWax", GD.RandRange(17, 30), TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_Skeletron.
    private void SpawnSkeletronDrops(Main main)
    {
        SpawnBossTrophyIfRolled("SkeletronTrophy");
        if (RollDropChance(7)) SpawnItemDrop("ChippysCouch", 1, TypeId);
        if (_redHatSkeletronMode)
        {
            SpawnItemDrop("ChippysHead", 1, TypeId);
            SpawnItemDrop("ChippysBody", 1, TypeId);
            SpawnItemDrop("ChippysLegs", 1, TypeId);
            SpawnItemDrop("ChippysWingsInactive", 1, TypeId);
            SpawnItemDrop("ChippysHeadband", 1, TypeId);
        }
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("SkeletronMask", 1, TypeId);
        else if (RollDropChance(7)) SpawnItemDrop("SkeletronHand", 1, TypeId);
        else if (RollDropChance(7)) SpawnItemDrop("BookofSkulls", 1, TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_WOF.
    private void SpawnWallOfFleshDrops(Main main)
    {
        SpawnBossTrophyIfRolled("WallofFleshTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("FleshMask", 1, TypeId);
        SpawnItemDrop("Pwnhammer", 1, TypeId);
        SpawnDropOneOf(TypeId, "WarriorEmblem", "RangerEmblem", "SorcererEmblem", "SummonerEmblem");
        SpawnDropOneOf(TypeId, "BreakerBlade", "ClockworkAssaultRifle", "LaserRifle", "FireWhip");
    }

    // Vanilla ItemDropDatabase.RegisterBoss_Twins + RegisterBossTrophies.
    // Each eye rolls its own trophy; the last twin (MissingTwin) rolls the shared loot/bag.
    private void SpawnTwinsDrops(Main main, bool suppressDrops)
    {
        SpawnBossTrophyIfRolled(TypeId == "Retinazer" ? "RetinazerTrophy" : "SpazmatismTrophy");
        if (suppressDrops) return;
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("TwinMask", 1, TypeId);
        SpawnItemDrop("HallowedBar", GD.RandRange(15, 30), TypeId);
        SpawnItemDrop("SoulofSight", GD.RandRange(25, 40), TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_TheDestroyer.
    private void SpawnDestroyerDrops(Main main)
    {
        SpawnBossTrophyIfRolled("DestroyerTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("DestroyerMask", 1, TypeId);
        SpawnItemDrop("HallowedBar", GD.RandRange(15, 30), TypeId);
        SpawnItemDrop("SoulofMight", GD.RandRange(25, 40), TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_SkeletronPrime.
    private void SpawnSkeletronPrimeDrops(Main main)
    {
        SpawnBossTrophyIfRolled("SkeletronPrimeTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("SkeletronPrimeMask", 1, TypeId);
        SpawnItemDrop("HallowedBar", GD.RandRange(15, 30), TypeId);
        SpawnItemDrop("SoulofFright", GD.RandRange(25, 40), TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_Plantera.
    private void SpawnPlanteraDrops(Main main, bool firstKill)
    {
        SpawnBossTrophyIfRolled("PlanteraTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("PlanteraMask", 1, TypeId);
        SpawnItemDrop("TempleKey", 1, TypeId);
        if (RollDropChance(20)) SpawnItemDrop("Seedling", 1, TypeId);
        if (RollDropChance(50)) SpawnItemDrop("TheAxe", 1, TypeId);
        if (RollDropChance(4)) SpawnItemDrop("PygmyStaff", 1, TypeId);
        if (RollDropChance(10)) SpawnItemDrop("ThornHook", 1, TypeId);
        if (firstKill)
        {
            SpawnPlanteraGrenadeLauncher();
            return;
        }
        string[] pool =
        [
            "GrenadeLauncher", "VenusMagnum", "NettleBurst", "LeafBlower",
            "FlowerPow", "WaspGun", "Seedler", "FlowerWhip",
        ];
        string pick = PickWeightedOneOf(pool);
        if (pick == "GrenadeLauncher") SpawnPlanteraGrenadeLauncher();
        else SpawnItemDrop(pick, 1, TypeId);
    }

    private void SpawnPlanteraGrenadeLauncher()
    {
        SpawnItemDrop("GrenadeLauncher", 1, TypeId);
        SpawnItemDrop("RocketI", GD.RandRange(50, 150), TypeId);
    }

    // Vanilla ItemDropDatabase.RegisterBoss_Golem.
    private void SpawnGolemDrops(Main main)
    {
        SpawnBossTrophyIfRolled("GolemTrophy");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(7)) SpawnItemDrop("GolemMask", 1, TypeId);
        if (RollDropChance(4)) SpawnItemDrop("Picksaw", 1, TypeId);
        if (RollDropChance(6)) SpawnItemDrop("MobiusStrip", 1, TypeId);
        string weapon = PickWeightedOneOf(
            "Stynger", "PossessedHatchet", "SunStone", "EyeoftheGolem",
            "HeatRay", "StaffofEarth", "GolemFist");
        SpawnItemDrop(weapon, 1, TypeId);
        if (weapon == "Stynger")
            SpawnItemDrop("StyngerBolt", GD.RandRange(60, 180), TypeId);
        SpawnItemDrop("BeetleHusk", GD.RandRange(4, 8), TypeId);
    }

    private static string PickWeightedOneOf(params string[] options) =>
        options.Length == 0 ? string.Empty : options[(int)(GD.Randi() % (uint)options.Length)];

    // Vanilla ItemDropDatabase.RegisterBoss_AncientCultist: no Treasure Bag in vanilla.
    private void SpawnLunaticCultistDrops(Main main)
    {
        SpawnBossTrophyIfRolled("AncientCultistTrophy");
        if (RollDropChance(7)) SpawnItemDrop("BossMaskCultist", 1, TypeId);
        SpawnItemDrop("LunarCraftingStation", 1, TypeId);
    }
}
