using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public partial class Main
{
    // Vanilla WorldGen.AddBuriedChest branch B (upper underground) / C (cavern) and
    // branch D (Underworld) primary pools; see WorldGen.cs:30514-31137.
    private static readonly string[] CaveChestBranchBPrimaryPool =
        ["BandOfRegeneration", "MagicMirror", "CloudInABottle", "HermesBoots", "Mace", "ShoeSpikes"];
    private static readonly string[] CaveChestBranchCPrimaryPool =
        ["BandOfRegeneration", "MagicMirror", "CloudInABottle", "HermesBoots", "Mace", "ShoeSpikes", "FlareGun"];
    private static readonly string[] HellChestPrimaryPool =
        ["DarkLance", "Sunfury", "FlowerofFire", "Flamelash", "HellwingBow"];
    private static readonly string[] HellChestRemixPrimaryPool =
        ["DarkLance", "Sunfury", "UnholyTrident", "Flamelash", "HellwingBow"];
    private static readonly string[] OceanCaveChestPrimaryPool =
        ["WaterWalkingBoots", "BreathingReed", "Trident", "Flipper", "FloatingTube"];

    private static bool ChestRoll(int seed, uint salt, uint denominator) =>
        WorldPlan.HashSeed(seed, salt) % denominator == 0u;

    private static int ChestRollRange(int seed, uint salt, int min, int maxInclusive) =>
        min + (int)(WorldPlan.HashSeed(seed, salt) % (uint)(maxInclusive - min + 1));

    // Vanilla WorldGen.AddBuriedChest Underground Desert (tile 467 style 10) primary groups:
    // shallow [4056 AncientChisel, 4055 SandBoots, 4262 MysticCoilSnake, 4263 MagicConch] vs
    // deep [4061 ThunderSpear, 4062 ThunderStaff, 4276 CatBast] (WorldGen.cs:30077-30110).
    internal static string UndergroundDesertChestPrimaryForSeed(int seed, bool deep)
    {
        string[] pool = deep
            ? ["ThunderSpear", "ThunderStaff", "CatBast"]
            : ["AncientChisel", "SandBoots", "MysticCoilSnake", "MagicConch"];
        return PickVanillaLoot(seed, deep ? 0xB003u : 0xB002u, pool);
    }

    public string UndergroundDesertChestPrimaryForTest(int seed, bool deep) =>
        UndergroundDesertChestPrimaryForSeed(seed, deep);

    internal static string RandomSurfaceChestPrimaryForSeed(int seed, int chest) => chest < 3
        ? SurfaceChestPrimaryForSeed(seed, chest)
        : PickVanillaLoot(seed, 0x5200u + (uint)chest * 13u, SurfaceChestPrimaryPool);

    internal static string RandomCaveChestPrimaryForSeed(int seed, int chest, bool deep)
    {
        string[] pool = deep ? CaveChestBranchCPrimaryPool : CaveChestBranchBPrimaryPool;
        return PickVanillaLoot(seed, 0xC400u + (uint)chest * 17u + (deep ? 1u : 0u), pool);
    }

    internal static string CabinChestPrimaryForSeed(int seed, int chest, bool deep)
    {
        string[] pool = deep ? CaveChestBranchCPrimaryPool : CaveChestBranchBPrimaryPool;
        return PickVanillaLoot(seed, 0xC500u + (uint)chest * 19u + (deep ? 1u : 0u), pool);
    }

    private static string[] ShuffledHellChestItems(int seed)
    {
        string[] items = [.. (WorldPlan.RemixTerrainActive ? HellChestRemixPrimaryPool : HellChestPrimaryPool)];
        uint state = WorldPlan.HashSeed(seed, 0x4E11u);
        for (int i = items.Length - 1; i > 0; i--)
        {
            state = state * 1664525u + 1013904223u;
            int j = (int)(state % (uint)(i + 1));
            (items[i], items[j]) = (items[j], items[i]);
        }
        return items;
    }

    internal static string RandomUnderworldChestPrimaryForSeed(int seed, int chest)
    {
        string[] items = ShuffledHellChestItems(seed);
        return items[((chest % items.Length) + items.Length) % items.Length];
    }

    internal static bool RandomShadowChestTreasureMagnetForSeed(int seed, int chest) =>
        WorldPlan.HashSeed(seed, 0x4A20u + (uint)chest * 31u) % 5u == 0u;

    internal static string RandomOceanCaveChestPrimaryForSeed(int seed, int chest) =>
        PickVanillaLoot(seed, 0x7003u + (uint)chest * 23u, OceanCaveChestPrimaryPool);

    // Vanilla WorldGen.GetNextJungleChestItem (Ivy Chest tile 21 style 10 in Mahogany Living
    // Trees / Jungle shrines): cycle FeralClaws/AnkletoftheWind/StaffofRegrowth/Boomstick with
    // 1/15 FiberglassFishingPole and 1/20 FlowerBoots overrides.
    internal static string JungleIvyChestPrimaryForSeed(int seed, int chest)
    {
        uint cycleSalt = 0x1A11u + (uint)chest * 41u;
        uint rare1 = WorldPlan.HashSeed(seed, cycleSalt);
        if (rare1 % 15u == 0u) return "FiberglassFishingPole";
        uint rare2 = WorldPlan.HashSeed(seed, 0x1A12u + (uint)chest * 41u);
        if (rare2 % 20u == 0u) return "FlowerBoots";
        return (chest % 4) switch
        {
            0 => "FeralClaws",
            1 => "AnkletoftheWind",
            2 => "StaffofRegrowth",
            _ => "Boomstick",
        };
    }

    public string JungleIvyChestPrimaryForTest(int seed, int chest) =>
        JungleIvyChestPrimaryForSeed(seed, chest);

    public string RandomSurfaceChestPrimaryForTest(int seed, int chest) =>
        RandomSurfaceChestPrimaryForSeed(seed, chest);
    public string RandomCaveChestPrimaryForTest(int seed, int chest, bool deep) =>
        RandomCaveChestPrimaryForSeed(seed, chest, deep);
    public string CabinChestPrimaryForTest(int seed, int chest, bool deep) =>
        CabinChestPrimaryForSeed(seed, chest, deep);
    public string RandomUnderworldChestPrimaryForTest(int seed, int chest) =>
        RandomUnderworldChestPrimaryForSeed(seed, chest);
    public string RandomOceanCaveChestPrimaryForTest(int seed, int chest) =>
        RandomOceanCaveChestPrimaryForSeed(seed, chest);

    private static void AddRandomCaveChestLoot(List<(string ItemId, int Amount)> loot, int seed, int chest, bool deep)
    {
        uint salt = 0xCAFE0000u + (uint)chest * 97u + (deep ? 1u : 0u);
        if (ChestRoll(seed, salt + 1u, 2))
            loot.Add(("Torch", ChestRollRange(seed, salt + 2u, deep ? 15 : 10, deep ? 30 : 20)));
        if (deep)
        {
            if (ChestRoll(seed, salt + 3u, 2))
                loot.Add((ChestRoll(seed, salt + 4u, 2) ? "Torch" : "Glowstick",
                    ChestRollRange(seed, salt + 5u, 15, 30)));
            if (ChestRoll(seed, salt + 6u, 2))
                loot.Add(("HealingPotion", ChestRollRange(seed, salt + 7u, 3, 5)));
            if (ChestRoll(seed, salt + 8u, 2))
                loot.Add(("RecallPotion", ChestRollRange(seed, salt + 9u, 2, 4)));
            if (ChestRoll(seed, salt + 10u, 3))
                loot.Add(("Dynamite", 1));
            if (ChestRoll(seed, salt + 11u, 2))
                loot.Add(("GoldCoin", ChestRollRange(seed, salt + 12u, 2, 4)));
            if (ChestRoll(seed, salt + 13u, 15))
                loot.Add(("Extractinator", 1));
            if (ChestRoll(seed, salt + 14u, 20))
                loot.Add(("LavaCharm", 1));
            if (ChestRoll(seed, salt + 15u, 2))
                loot.Add((PickVanillaLoot(seed, salt + 16u,
                    "SpelunkerPotion", "FeatherfallPotion", "NightOwlPotion", "WaterWalkingPotion",
                    "ArcheryPotion", "GravitationPotion"), ChestRollRange(seed, salt + 17u, 1, 2)));
            if (ChestRoll(seed, salt + 18u, 2))
                loot.Add(("GoldBar", ChestRollRange(seed, salt + 19u, 3, 10)));
        }
        else
        {
            if (ChestRoll(seed, salt + 3u, 2))
                loot.Add(("LesserHealingPotion", ChestRollRange(seed, salt + 4u, 3, 5)));
            if (ChestRoll(seed, salt + 5u, 2))
                loot.Add(("RecallPotion", ChestRollRange(seed, salt + 6u, 3, 6)));
            if (ChestRoll(seed, salt + 7u, 3))
                loot.Add(("Rope", ChestRollRange(seed, salt + 8u, 50, 100)));
            if (ChestRoll(seed, salt + 9u, 2))
                loot.Add((ChestRoll(seed, salt + 10u, 2) ? "WoodenArrow" : "Shuriken",
                    ChestRollRange(seed, salt + 11u, 25, 49)));
            if (ChestRoll(seed, salt + 12u, 2))
                loot.Add((ChestRoll(seed, salt + 13u, 2) ? "IronBar" : "SilverBar",
                    ChestRollRange(seed, salt + 14u, 5, 14)));
            if (ChestRoll(seed, salt + 15u, 15))
                loot.Add(("Extractinator", 1));
        }
    }

    private void PlaceRandomWorldChests(HashSet<string> existingChests)
    {
        int seed = WorldPlan.Seed;

        var randomSurfaceSites = WorldFeatures.GetRandomSurfaceChestSites();
        for (int i = 0; i < randomSurfaceSites.Length; i++)
        {
            var site = randomSurfaceSites[i];
            if (existingChests.Contains(site.Key)) continue;
            int sy = WorldFeatures.GetPlayableSurfaceY(site.X, site.Z) + 1;
            AddStructureChest(site.Key, new Vector3I(site.X, sy, site.Z),
                (RandomSurfaceChestPrimaryForSeed(seed, i + 3), 1));
            existingChests.Add(site.Key);
        }

        var caveSites = WorldFeatures.GetRandomCaveChestSites();
        for (int i = 0; i < caveSites.Length; i++)
        {
            var site = caveSites[i];
            if (existingChests.Contains(site.Key)) continue;
            var loot = new List<(string ItemId, int Amount)>
            {
                (RandomCaveChestPrimaryForSeed(seed, i, site.DeepBranch), 1),
            };
            AddRandomCaveChestLoot(loot, seed, i, site.DeepBranch);
            AddStructureChest(site.Key, new Vector3I(site.X, site.Y, site.Z), loot.ToArray());
            existingChests.Add(site.Key);
        }

        var ivySites = WorldFeatures.GetJungleIvyChestSites();
        for (int i = 0; i < ivySites.Length; i++)
        {
            var site = ivySites[i];
            if (existingChests.Contains(site.Key)) continue;
            AddStructureChest(site.Key, new Vector3I(site.X, site.Y, site.Z),
                (JungleIvyChestPrimaryForSeed(seed, i), 1),
                ("HealingPotion", 4), ("GoldCoin", 6));
            existingChests.Add(site.Key);
        }

        var cabinSites = WorldFeatures.GetCabinChestSites();
        for (int i = 0; i < cabinSites.Length; i++)
        {
            var site = cabinSites[i];
            if (existingChests.Contains(site.Key)) continue;
            var loot = new List<(string ItemId, int Amount)>
            {
                (CabinChestPrimaryForSeed(seed, i, site.DeepBranch), 1),
            };
            AddRandomCaveChestLoot(loot, seed, 5000 + i, site.DeepBranch);
            AddStructureChest(site.Key, new Vector3I(site.X, site.Y, site.Z), loot.ToArray());
            existingChests.Add(site.Key);
        }

        var hellSites = WorldFeatures.GetRandomUnderworldChestSites();
        for (int i = 0; i < hellSites.Length; i++)
        {
            var site = hellSites[i];
            if (existingChests.Contains(site.Key)) continue;
            var loot = new List<(string ItemId, int Amount)>
            {
                (RandomUnderworldChestPrimaryForSeed(seed, i), 1),
                ("Hellstone", 20), ("HealingPotion", 4), ("GoldCoin", 10),
            };
            if (RandomShadowChestTreasureMagnetForSeed(seed, i))
                loot.Add(("TreasureMagnet", 1));
            AddStructureChest(site.Key, new Vector3I(site.X, site.Y, site.Z), loot.ToArray());
            existingChests.Add(site.Key);
        }

        var oceanCaveSites = WorldFeatures.GetOceanCaveChestSites();
        for (int i = 0; i < oceanCaveSites.Length; i++)
        {
            var site = oceanCaveSites[i];
            if (existingChests.Contains(site.Key)) continue;
            AddStructureChest(site.Key, new Vector3I(site.X, site.Y, site.Z),
                (RandomOceanCaveChestPrimaryForSeed(seed, i), 1),
                ("FlipperPotion", 2), ("GoldCoin", 5));
            existingChests.Add(site.Key);
        }
    }

    private void EnsureStructureDecorations()
    {
        if (Terrain == null) return;
        var existingChests = new HashSet<string>();
        foreach (var node in GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest c) existingChests.Add(c.ChestKey);
        if (Persistence != null) existingChests.UnionWith(Persistence.HarvestedStructureChests);

        // Vanilla shallow wooden surface chests: one primary from WorldGen.AddBuriedChest's
        // 11-item surface pool, oriented with seed DungeonSide/NorthFlip and HorizontalScale.
        var surfaceSites = WorldFeatures.GetSurfaceChestSites();
        for (int i = 0; i < surfaceSites.Length; i++)
        {
            var site = surfaceSites[i];
            if (existingChests.Contains(site.Key)) continue;
            int sy = WorldFeatures.GetPlayableSurfaceY(site.X, site.Z) + 1;
            var surfaceLoot = new List<(string ItemId, int Amount)>
            {
                (SurfaceChestPrimaryForSeed(WorldPlan.Seed, i), 1),
            };
            // Vanilla WorldGen.FinishDrunkGen inserts MoonLordLegs (5001) into 1/15
            // existing chests during Drunk seed world generation. Deterministic 3D mapping:
            // Drunk worlds add it to the first surface chest.
            if (site.Key == "Surface1" && WorldPlan.DrunkWorld)
                surfaceLoot.Add(("MoonLordLegs", 1));
            AddStructureChest(site.Key, new Vector3I(site.X, sy, site.Z), surfaceLoot.ToArray());
        }

        // Vanilla Dungeon regular chests: 8 style slots across the 3 catacomb wings follow
        // WorldGen.GetDungeonLootAndChestStyle dungeonLootStyle 0..7 (Muramasa, CobaltShield,
        // AquaScepter/BubbleGun, BlueMoon, MagicMissile, Valor, GoldenKey, Handgun).
        // Vanilla WaterBolt is dropped by Dungeon Books tile 50 frameX=90 (style 5,
        // BooksEcho 707) instead of being guaranteed in a chest; the compressed 3D dungeon
        // places one breakable WaterBoltBook on the Blue vault table (and one per outer
        // streamed Dungeon) so the drop uses the real tile break path.
        int dTop = WorldFeatures.DungeonTopY;
        int dcx = WorldFeatures.DungeonCenterX, dcz = WorldFeatures.DungeonCenterZ;
        bool hadDungeon = existingChests.Contains("Dungeon");
        bool hadDungeonPink = existingChests.Contains("DungeonPink");
        bool hadDungeonGreen = existingChests.Contains("DungeonGreen");
        foreach (var site in DungeonRegularChestRules.Sites)
        {
            if (existingChests.Contains(site.Key)) continue;
            var dungeonLoot = new List<(string ItemId, int Amount)>
            {
                (DungeonChestPrimaryForStyle(site.Style), 1),
            };
            switch (site.Style)
            {
                case 0:
                    dungeonLoot.Add(("ShadowKey", 1));
                    dungeonLoot.Add(("Bone", 25));
                    dungeonLoot.Add(("HealingPotion", 4));
                    dungeonLoot.Add(("GoldCoin", 6));
                    if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 0)) dungeonLoot.Add(("SilverBracer", 1));
                    break;
                case 3:
                    dungeonLoot.Add(("Bone", 20));
                    dungeonLoot.Add(("HealingPotion", 3));
                    dungeonLoot.Add(("GoldCoin", 5));
                    if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 1)) dungeonLoot.Add(("SilverBracer", 1));
                    break;
                case 4:
                    dungeonLoot.Add(("Bone", 20));
                    dungeonLoot.Add(("RecallPotion", 3));
                    dungeonLoot.Add(("GoldCoin", 6));
                    if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 2)) dungeonLoot.Add(("SilverBracer", 1));
                    break;
                default:
                    dungeonLoot.Add(("Bone", 20));
                    dungeonLoot.Add(("HealingPotion", 4));
                    dungeonLoot.Add(("GoldCoin", 6));
                    break;
            }
            AddStructureChest(site.Key, new Vector3I(dcx + site.Dx, dTop + site.Dy, dcz + site.Dz), dungeonLoot.ToArray());
            existingChests.Add(site.Key);
        }
        if (!hadDungeon)
        {
            AddStructureTorch(new Vector3I(dcx - 6, dTop - 15, dcz + 4), Vector3I.Right);
            AddStructureTorch(new Vector3I(dcx + 6, dTop - 15, dcz + 4), Vector3I.Left);
        }
        if (!hadDungeonPink)
            AddStructureTorch(new Vector3I(dcx - 13, dTop - 35, dcz + 11), Vector3I.Forward);
        if (!hadDungeonGreen)
            AddStructureTorch(new Vector3I(dcx + 13, dTop - 57, dcz - 11), Vector3I.Back);

        // Vanilla DungeonGlobalBiomeChests: five Dungeon biome chests hold the biome
        // weapons. Placed on the three catacomb vault floors as key-locked storage chests.
        (int X, int Y, int Z)[] biomeChestSites =
        [
            (dcx - 5, dTop - 17, dcz + 3),
            (dcx - 2, dTop - 17, dcz - 4),
            (dcx - 12, dTop - 37, dcz + 9),
            (dcx + 4, dTop - 59, dcz - 9),
            (dcx + 11, dTop - 59, dcz - 9),
        ];
        var biomeChests = DungeonBiomeChestRules.WorldChests(BiomeDetector.WorldEvil);
        for (int i = 0; i < biomeChests.Count && i < biomeChestSites.Length; i++)
        {
            var spec = biomeChests[i];
            if (existingChests.Contains(spec.ChestKey)) continue;
            var site = biomeChestSites[i];
            AddStructureChest(spec.ChestKey, new Vector3I(site.X, site.Y, site.Z), (spec.WeaponItemId, 1));
            existingChests.Add(spec.ChestKey);
        }

        // Dungeon wing furniture sets and Underworld ruined-house Obsidian furniture:
        // placed as world furniture/storage dressers so mining recovers the matching item.
        int pvx = dcx - 8, pvz = dcz + 6, gvx = dcx + 8, gvz = dcz - 6;
        int hellX = WorldFeatures.HellFortCenterX, hellZ = WorldFeatures.HellFortCenterZ;
        int hellY = WorldFeatures.HellFortFloorY + 1;
        if (WorldFeatures.TryGetUnderworldRuinedHouse(out Vector3I obsidianClockSite))
        {
            ObsidianClockSiteForTest = obsidianClockSite;
            AddStructureFurnitureAt("ObsidianClock", obsidianClockSite);
        }
        (string Id, int X, int Y, int Z)[] furnitureSites =
        [
            ("BlueDungeonBookcase", dcx - 4, dTop - 17, dcz - 5),
            ("BlueDungeonBed", dcx + 2, dTop - 17, dcz - 5),
            ("BlueDungeonPiano", dcx - 4, dTop - 17, dcz - 2),
            ("BlueDungeonDresser", dcx + 4, dTop - 17, dcz - 2),
            ("BlueDungeonSofa", dcx - 4, dTop - 17, dcz + 2),
            ("BlueDungeonTable", dcx + 4, dTop - 17, dcz + 4),
            ("BlueDungeonWorkBench", dcx + 1, dTop - 17, dcz + 1),
            ("BlueDungeonChair", dcx - 5, dTop - 17, dcz + 1),
            ("PinkDungeonBookcase", pvx - 4, dTop - 37, pvz - 5),
            ("PinkDungeonBed", pvx + 2, dTop - 37, pvz - 5),
            ("PinkDungeonPiano", pvx - 4, dTop - 37, pvz - 2),
            ("PinkDungeonDresser", pvx + 3, dTop - 37, pvz - 2),
            ("PinkDungeonSofa", pvx - 4, dTop - 37, pvz + 2),
            ("PinkDungeonTable", pvx + 3, dTop - 37, pvz + 4),
            ("PinkDungeonWorkBench", pvx - 5, dTop - 37, pvz + 1),
            ("PinkDungeonChair", pvx + 4, dTop - 37, pvz + 2),
            ("GreenDungeonBookcase", gvx - 4, dTop - 59, gvz - 5),
            ("GreenDungeonBed", gvx + 2, dTop - 59, gvz - 5),
            ("GreenDungeonPiano", gvx - 4, dTop - 59, gvz + 2),
            ("GreenDungeonDresser", gvx + 3, dTop - 59, gvz + 2),
            ("GreenDungeonSofa", gvx - 3, dTop - 59, gvz - 1),
            ("GreenDungeonTable", gvx + 2, dTop - 59, gvz + 4),
            ("GreenDungeonWorkBench", gvx - 5, dTop - 59, gvz + 1),
            ("GreenDungeonChair", gvx + 5, dTop - 59, gvz - 4),
            ("ObsidianBookcase", hellX - 4, hellY, hellZ - 5),
            ("ObsidianBed", hellX + 2, hellY, hellZ - 5),
            ("ObsidianPiano", hellX - 4, hellY, hellZ - 2),
            ("ObsidianDresser", hellX + 3, hellY, hellZ + 4),
            ("ObsidianSofa", hellX - 3, hellY, hellZ + 2),
            ("ObsidianTable", hellX + 3, hellY, hellZ + 2),
            ("ObsidianWorkBench", hellX - 5, hellY, hellZ + 1),
            ("ObsidianChair", hellX + 5, hellY, hellZ - 1),
        ];
        foreach (var site in furnitureSites)
            AddStructureFurnitureAt(site.Id, new Vector3I(site.X, site.Y, site.Z));
        // Vanilla DungeonGlobalBookshelves / DungeonGenerateBook: Books tile 50 frameX=90
        // (style 5) drops WaterBolt; normal styles drop Book. Sit them on the vault tables.
        AddDungeonEntrancePropAt(PlacedHouseItem.WaterBoltBookFurnitureId,
            new Vector3I(dcx + 4, dTop - 15, dcz + 4));
        AddDungeonEntrancePropAt("Book", new Vector3I(pvx + 3, dTop - 35, pvz + 4));
        AddDungeonEntrancePropAt("Book", new Vector3I(gvx + 2, dTop - 57, gvz + 4));
        // These deterministic decoration arrays use absolute normal-surface coordinates;
        // skip them in Remix worlds rather than leaving floating props at old heights.
        if (!WorldPlan.RemixTerrainActive)
        {
            foreach (var site in StatueWorldRules.Sites)
                AddStructureSingleCellAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z));
            foreach (var site in BannerWorldRules.Sites)
                AddStructureBannerAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z), site.SupportBlock);
            foreach (var site in DungeonDecorRules.Sites)
                AddStructureSingleCellAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z));
            foreach (var site in WallArtWorldRules.Sites)
                AddStructureWallArtAt(site);
        }
        EnsureDetonatorSource();

        // Subterranean Jungle Temple (buried deep inside Underground Jungle, top = TempleTopY).
        int tTop = WorldFeatures.TempleTopY;
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        if (!existingChests.Contains("JungleTemple"))
        {
            AddStructureChest("JungleTemple", new Vector3I(tcx + 3, tTop - 10, tcz + 2),
                ("LihzahrdPowerCell", 1), ("SolarTablet", 1), ("LihzahrdBrick", 20), ("HealingPotion", 4), ("GoldCoin", 8));
            AddStructureTorch(new Vector3I(tcx - 3, tTop - 8, tcz - 5), Vector3I.Back);
            AddStructureTorch(new Vector3I(tcx + 3, tTop - 8, tcz + 5), Vector3I.Forward);
        }
        if (!existingChests.Contains("LihzahrdAltar"))
        {
            AddStructureChest("LihzahrdAltar", new Vector3I(tcx + 4, tTop - 30, tcz + 3),
                ("LihzahrdPowerCell", 2), ("SolarTablet", 1), ("LihzahrdBrick", 25), ("GoldCoin", 10), ("Torch", 12));
            AddStructureTorch(new Vector3I(tcx - 5, tTop - 27, tcz - 6), Vector3I.Right);
            AddStructureTorch(new Vector3I(tcx + 5, tTop - 27, tcz + 6), Vector3I.Left);
        }
        AddStructureStationIfMissing("LihzahrdAltar", new Vector3I(tcx, tTop - 29, tcz));

        // Corruption & Crimson chasm treasure chests (vanilla orb/heart weapons + Demon Altars).
        if (WorldPlan.HasCorruption)
        {
            int cTop = WorldFeatures.CorruptionSurfaceY;
            int ccx = WorldFeatures.CorruptionCenterX, ccz = WorldFeatures.CorruptionCenterZ;
            if (!existingChests.Contains("Shadow"))
            {
                AddStructureChest("Shadow", new Vector3I(ccx, cTop - 36, ccz),
                    (PickVanillaLoot(0xC001u, "Musket", "Vilethorn", "BallOHurt", "BandofStarpower"), 1),
                    ("ShadowOrb", 1), ("GoldCoin", 5), ("LesserHealingPotion", 4), ("Torch", 8));
                AddStructureTorch(new Vector3I(ccx - 1, cTop - 35, ccz), Vector3I.Right);
                AddStructureTorch(new Vector3I(ccx + 1, cTop - 35, ccz), Vector3I.Left);
            }
            AddStructureStationIfMissing("DemonAltar", new Vector3I(ccx + 2, cTop - 36, ccz));
        }

        if (WorldPlan.HasCrimson)
        {
            int crTop = WorldFeatures.CrimsonSurfaceY;
            int crcx = WorldFeatures.CrimsonCenterX, crcz = WorldFeatures.CrimsonCenterZ;
            if (!existingChests.Contains("Crimson"))
            {
                AddStructureChest("Crimson", new Vector3I(crcx, crTop - 30, crcz),
                    (PickVanillaLoot(0xC002u, "TheUndertaker", "CrimsonRod", "TheRottedFork", "PanicNecklace"), 1),
                    ("LifeCrystal", 1), ("GoldCoin", 5), ("LesserHealingPotion", 4), ("Torch", 8));
                AddStructureTorch(new Vector3I(crcx - 1, crTop - 29, crcz), Vector3I.Right);
                AddStructureTorch(new Vector3I(crcx + 1, crTop - 29, crcz), Vector3I.Left);
            }
            AddStructureStationIfMissing("CrimsonAltar", new Vector3I(crcx + 2, crTop - 30, crcz));
        }
        EnsureWorldShadowOrbs();

        // Living Tree underground treasure room chest (LivingWoodWand + LeafWand).
        int ltx = WorldFeatures.LivingTreeCenterX, ltz = WorldFeatures.LivingTreeCenterZ;
        int ltTop = WorldFeatures.LivingTreeSurfaceY;
        if (!existingChests.Contains("LivingTree"))
        {
            var livingTreeLoot = new List<(string ItemId, int Amount)>
            {
                ("LivingWoodWand", 1), ("LeafWand", 1), ("Wood", 40), ("RecallPotion", 2), ("GoldCoin", 5),
            };
            if (LivingTreeAcornSlingshotForSeed(WorldPlan.Seed)) livingTreeLoot.Add(("AcornSlingshot", 1));
            string minecart = LivingTreeMinecartForSeed(WorldPlan.Seed);
            if (!string.IsNullOrEmpty(minecart)) livingTreeLoot.Add((minecart, 1));
            if (LivingTreeRunicPixieForSeed(WorldPlan.Seed)) livingTreeLoot.Add(("TheRunicPixie", 1));
            AddStructureChest("LivingTree", new Vector3I(ltx + 2, ltTop - 24, ltz + 2), livingTreeLoot.ToArray());
            AddStructureTorch(new Vector3I(ltx - 2, ltTop - 23, ltz - 3), Vector3I.Back);
            AddStructureTorch(new Vector3I(ltx + 2, ltTop - 23, ltz - 3), Vector3I.Back);
        }

        // Desert Pyramid Pharaoh Chest + Underground Desert Antlion Chest.
        int pyx = WorldFeatures.PyramidCenterX, pyz = WorldFeatures.PyramidCenterZ;
        int pyTop = WorldFeatures.PyramidSurfaceY;
        if (!existingChests.Contains("Pyramid"))
        {
            AddStructureChest("Pyramid", new Vector3I(pyx - 2, pyTop - 11, pyz),
                (PickVanillaLoot(0xB001u, "SandstorminaBottle", "FlyingCarpet", "PharaohsMask"), 1),
                ("GoldCoin", 12), ("Torch", 10));
            AddStructureTorch(new Vector3I(pyx - 5, pyTop - 10, pyz - 2), Vector3I.Right);
            AddStructureTorch(new Vector3I(pyx + 3, pyTop - 10, pyz + 2), Vector3I.Left);
        }
        if (!existingChests.Contains("DeadMansChest"))
        {
            // Vanilla DeadMansChestBiome places Dead Man's Sweater in the Dead Man's Chest.
            AddStructureChest("DeadMansChest", WorldSpecialRules.DeadMansChestSite, ("DeadMansSweater", 1));
            existingChests.Add("DeadMansChest");
        }
        if (!existingChests.Contains("UndergroundDesert"))
        {
            AddStructureChest("UndergroundDesert", new Vector3I(pyx, pyTop - 87, pyz),
                (UndergroundDesertChestPrimaryForSeed(WorldPlan.Seed, deep: false), 1),
                ("Sandstone", 30), ("RecallPotion", 3), ("GoldCoin", 6));
            AddStructureTorch(new Vector3I(pyx - 2, pyTop - 87, pyz), Vector3I.Up);
            existingChests.Add("UndergroundDesert");
        }
        if (!existingChests.Contains("UndergroundDesertDeep"))
        {
            AddStructureChest("UndergroundDesertDeep", new Vector3I(pyx - 8, pyTop - 98, pyz - 5),
                (UndergroundDesertChestPrimaryForSeed(WorldPlan.Seed, deep: true), 1),
                ("Sandstone", 30), ("RecallPotion", 3), ("GoldCoin", 6));
            existingChests.Add("UndergroundDesertDeep");
        }

        // Enchanted Sword Shrine sword-in-stone pedestal (vanilla tile 187 style 17,
        // KillTile_GetItemDrops case 187: Main.rand.Next(30)==0 -> Terragrim else EnchantedSword).
        // Vanilla has no chest in the shrine; the pedestal itself is the only loot source.
        int swx = WorldFeatures.SwordShrineCenterX, swz = WorldFeatures.SwordShrineCenterZ;
        int swTop = WorldFeatures.SwordShrineSurfaceY;
        var swordPedestalPos = new Vector3I(swx, swTop - 35, swz);
        bool swordPedestalPresent = false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem existing && GodotObject.IsInstanceValid(existing) &&
                !existing.IsQueuedForDeletion() && existing.VoxelPos == swordPedestalPos)
            {
                swordPedestalPresent = true;
                break;
            }
        if (!swordPedestalPresent)
        {
            AddDungeonEntrancePropAt(PlacedHouseItem.SwordShrinePedestalFurnitureId, swordPedestalPos);
            AddStructureTorch(new Vector3I(swx - 2, swTop - 35, swz - 2), Vector3I.Up);
        }

        // Underground Glowing Mushroom Biome Chest.
        int mux = WorldFeatures.MushroomCenterX, muz = WorldFeatures.MushroomCenterZ;
        int mucy = WorldFeatures.MushroomCenterY;
        if (!existingChests.Contains("MushroomCave"))
        {
            var mushroomLoot = new List<(string ItemId, int Amount)>
            {
                (PickVanillaLoot(0xA001u, "CloudInABottle", "BandOfRegeneration", "ShoeSpikes"), 1),
                ("GlowingMushroom", 25), ("HealingPotion", 3), ("GoldCoin", 6),
            };
            if (MushroomChestVanityForSeed(WorldPlan.Seed, 0))
            {
                mushroomLoot.Add(("MushroomHat", 1));
                mushroomLoot.Add(("MushroomVest", 1));
                mushroomLoot.Add(("MushroomPants", 1));
            }
            AddStructureChest("MushroomCave", new Vector3I(mux, mucy - 4, muz), mushroomLoot.ToArray());
            AddStructureTorch(new Vector3I(mux - 4, mucy - 4, muz - 3), Vector3I.Up);
            AddStructureTorch(new Vector3I(mux + 4, mucy - 4, muz - 2), Vector3I.Up);
        }

        // Vanilla HiveBiome, MarbleBiome and GraniteBiome place no chests themselves; their
        // cavern/Ivy item pools now come from random cave/cabin chests and Jungle Ivy Chests.

        // Spider Cave Web Covered Chest (vanilla WebSlinger + potions).
        int sx = WorldFeatures.SpiderCenterX, sz = WorldFeatures.SpiderCenterZ, scy = WorldFeatures.SpiderCenterY;
        if (!existingChests.Contains("SpiderCave"))
        {
            AddStructureChest("SpiderCave", new Vector3I(sx, scy - 3, sz),
                ("WebSlinger", 1), ("LesserHealingPotion", 5), ("GoldCoin", 6), ("Torch", 10));
            AddStructureTorch(new Vector3I(sx - 2, scy - 3, sz - 2), Vector3I.Up);
            AddStructureTorch(new Vector3I(sx + 2, scy - 3, sz + 2), Vector3I.Up);
        }

        // Underwater Ocean Water Chests resting on West & East seabeds (WorldGen.UnderwaterChests).
        int oceanChestX = WorldFeatures.OceanChestAbsX;
        if (!existingChests.Contains("OceanWest"))
        {
            int wy = WorldFeatures.GetPlayableSurfaceY(-oceanChestX, 0);
            AddStructureChest("OceanWest", new Vector3I(-oceanChestX, wy + 1, 0),
                (PickVanillaLoot(0x7001u, "WaterWalkingBoots", "Flipper", "BreathingReed", "Trident"), 1),
                ("FlipperPotion", 2), ("GoldCoin", 5));
        }
        if (!existingChests.Contains("OceanEast"))
        {
            int ey = WorldFeatures.GetPlayableSurfaceY(oceanChestX, 0);
            AddStructureChest("OceanEast", new Vector3I(oceanChestX, ey + 1, 0),
                (PickVanillaLoot(0x7002u, "Trident", "Flipper", "WaterWalkingBoots", "BreathingReed"), 1),
                ("FlipperPotion", 2), ("GoldCoin", 5));
        }

        // Underworld Ruined Obsidian House Shadow Chest (1 vanilla Shadow Chest primary) + Hellforge station.
        int hfx = WorldFeatures.HellFortCenterX, hfz = WorldFeatures.HellFortCenterZ;
        int hfFloor = WorldFeatures.HellFortFloorY;
        if (!existingChests.Contains("ShadowHell"))
        {
            var shadowLoot = new List<(string ItemId, int Amount)>
            {
                (PickVanillaLoot(0x6660u, "Sunfury", "FlowerofFire", "Flamelash", "DarkLance", "HellwingBow"), 1),
                ("Hellstone", 20), ("HealingPotion", 4), ("GoldCoin", 10),
            };
            if (ShadowChestTreasureMagnetForSeed(WorldPlan.Seed, 0))
                shadowLoot.Add(("TreasureMagnet", 1));
            AddStructureChest("ShadowHell", new Vector3I(hfx, hfFloor + 1, hfz), shadowLoot.ToArray());
            AddStructureTorch(new Vector3I(hfx - 5, hfFloor + 3, hfz - 3), Vector3I.Right);
            AddStructureTorch(new Vector3I(hfx + 4, hfFloor + 3, hfz + 5), Vector3I.Forward);
        }
        AddStructureStationIfMissing("Hellforge", new Vector3I(hfx + 3, hfFloor + 1, hfz - 2));
        if (WorldPlan.RemixTerrainActive)
        {
            // Light the Underworld starting mound so the remix spawn is readable at night.
            int sy = WorldFeatures.RemixSpawnFloorY;
            AddStructureTorch(new Vector3I(-3, sy + 1, -2), Vector3I.Up);
            AddStructureTorch(new Vector3I(3, sy + 1, 2), Vector3I.Up);
            AddStructureTorch(new Vector3I(-3, sy + 1, 2), Vector3I.Up);
            AddStructureTorch(new Vector3I(3, sy + 1, -2), Vector3I.Up);
        }
        PlaceRandomWorldChests(existingChests);
        EnsureSpecialSeedSources();
    }

    /// <summary>
    /// Ensures deterministic special-seed chest sources exist. Called after structure
    /// chest generation and from SetSpecialSeedFlagsForTest so seed flags set after
    /// world boot can be reflected in existing structure chests.
    /// </summary>
    private void EnsureSpecialSeedSources()
    {
        if (Terrain == null || GetTree() == null) return;
        bool drunk = WorldPlan.DrunkWorld, getGood = WorldPlan.GetGoodWorld;
        if (!drunk && !getGood) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_chest"))
        {
            if (node is not PlacedChest chest) continue;
            // Vanilla FinishDrunkGen chest pass (1/15 MoonLordLegs 5001, 1/30 RedPotion 678)
            // and FinishGetGoodWorld (1/10 RedPotion). Deterministic 3D mapping guarantees
            // one source per special seed on dedicated surface chests.
            if (drunk && chest.ChestKey == "Surface1" && chest.CountItem("MoonLordLegs") == 0)
                chest.AddItem("MoonLordLegs", 1);
            if (drunk && chest.ChestKey == "Surface2" && chest.CountItem("RedPotion") == 0)
                chest.AddItem("RedPotion", 1);
            if (getGood && chest.ChestKey == "Surface3" && chest.CountItem("RedPotion") == 0)
                chest.AddItem("RedPotion", 1);
        }
    }

    /// <summary>
    /// Vanilla WorldGen.IslandHouse generates DiscWall (WallID 82) behind the interior of
    /// floating-island Sunplate houses. Compressed 3D mapping: wall panels attach to the
    /// air-facing side of solid voxels bordering the clear 5x5x3 room interior; placed once
    /// before FinishRemixWorld wall conversion and persisted with NaturalSkyWallsSeeded.
    /// </summary>
    private void EnsureNaturalSkyIslandWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (Persistence.NaturalSkyWallsSeeded) return;
        var islands = new List<(int X, int Z, int Top)>
        {
            (WorldFeatures.SkyIslandCenterX, WorldFeatures.SkyIslandCenterZ, WorldFeatures.SkyIslandTopY),
            (WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z, WorldFeatures.SkyIsland2TopY),
            (WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z, WorldFeatures.SkyIsland3TopY),
        };
        var extraIslands = WorldPlan.ExtraSkyIslands;
        var extraTops = WorldFeatures.ExtraSkyIslandTopYs;
        for (int i = 0; i < extraIslands.Count && i < extraTops.Count; i++)
            islands.Add((extraIslands[i].X, extraIslands[i].Z, extraTops[i]));
        foreach (var (cx, cz, top) in islands)
            PlaceSkyIslandHouseWalls(cx, cz, top);
        Persistence.NaturalSkyWallsSeeded = true;
    }

    private void PlaceSkyIslandHouseWalls(int cx, int cz, int top)
    {
        var origin = new Vector3I(cx - 3, top, cz - 3);
        var size = new Vector3I(7, 8, 7);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = top + 1; y <= top + 4; y++)
            for (int z = cz - 2; z <= cz + 2; z++)
                for (int x = cx - 2; x <= cx + 2; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        if (ModelAt(solid) == 0) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, "DiscWall", 0);
                    }
                }
    }

    /// <summary>
    /// Vanilla breakable pots (TileID.Pots 28; WorldGen.PlacePot/CheckPot/SpawnThingsFromPot):
    /// seeded once per world like the other deterministic decoration passes. Cabin pots
    /// (vanilla CaveHouseBiome, WorldGen.cs:23085) anchor on hashed cabin floors; cave
    /// scatter mirrors the cave-generation pot stamping at WorldGen.cs:50696 with biome
    /// pot families (snow/jungle/desert/corrupt/crimson). Placed pots persist through the
    /// world Furniture list; shattered sites never respawn (Persistence.BrokenPots), so
    /// CheckPot loot rolls exactly once per pot.
    /// </summary>
    private void EnsurePots()
    {
        if (Terrain == null || Persistence == null || Persistence.PotSitesSeeded) return;
        int placed = 0;
        // 1. Underground cabin pots (vanilla ~1 pot per cabin).
        var cabinSites = WorldFeatures.CabinPotSites();
        foreach (var (x, y, z) in cabinSites)
        {
            if (Persistence.IsPotBroken($"{x},{y},{z}")) continue;
            if (PlacedHouseItem.SpawnPot(this, new Vector3I(x, y, z), "Pot") != null) placed++;
        }

        // 2. Cave scatter (vanilla WorldGen.cs:50696 stamps PlacePot styles Next(4)
        // during cave carving; compressed biomes take their vanilla pot families).
        int underworldLimit = WorldPlan.UnderworldBaseDepth - 56;
        int halfX = WorldPlan.MacroHalfX, halfZ = WorldPlan.MacroHalfZ;
        for (int x = -halfX + 2; x <= halfX - 2; x += 8)
        {
            for (int z = -halfZ + 2; z <= halfZ - 2; z += 8)
            {
                string family = BiomeDetector.GetGenerationBiome(x, z) switch
                {
                    "Snow" => "PotSnow",
                    "Jungle" => "PotJungle",
                    "Desert" => "PotDesert",
                    "Corruption" => "PotCorrupt",
                    "Crimson" => "PotCrimson",
                    _ => "Pot",
                };
                int surface = BiomeDetector.GetSurfaceHeight(x, z);
                for (int depth = 12; depth < underworldLimit; depth += 6)
                {
                    if (WorldFeatures.PotScatterHash(x, depth, z) % 97u != 0u) continue;
                    if (Persistence.IsPotBroken($"{x},{surface - depth},{z}")) continue;
                    if (PlacedHouseItem.SpawnPot(this, new Vector3I(x, surface - depth, z), family) != null)
                        placed++;
                }
            }
        }

        Persistence.PotSitesSeeded = true;
        GD.Print($"[WorldPostProcess] pots: {placed} total seeded (caves + cabins)");
    }

    /// <summary>
    /// Vanilla 1.4.6.2 Dungeon entrance architectural details (stained glass windows, Skeletron /
    /// Moon Lord mosaics, Wrought Iron Fence balcony/brazier railings, interactive Dungeon Doors,
    /// Campfire braziers, hanging Dungeon lanterns, Water Candles, and entrance torches). Seeded
    /// once per world so player removals/edits survive save/reload.
    /// </summary>
    private void EnsureNaturalDungeonEntranceDetails()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (Persistence.NaturalDungeonEntranceSeeded) return;
        var primary = WorldSiteRegistry.FindByKey(WorldSiteRegistry.PrimaryDungeonSiteKey);
        if (primary != null)
            ApplyDungeonEntranceDetailsInternal(primary);
        Persistence.NaturalDungeonEntranceSeeded = true;
    }

    internal void ApplyDungeonEntranceDetailsInternal(WorldSite site)
    {
        if (Terrain == null || Walls == null || site.Kind != WorldSiteKind.Dungeon) return;
        var spec = DungeonEntranceBuilder.Resolve(site.X, site.Z, site.AnchorY, site.SurfaceY, site.Seed);
        var walls = new List<DungeonEntranceWall>(96);
        var props = new List<DungeonEntranceProp>(24);
        var torches = new List<Vector3I>(12);
        DungeonEntranceBuilder.CollectEntranceDetails(spec, walls, props, torches);

        for (int i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            if (!Walls.HasWall(w.SolidCell, w.Normal))
                Walls.PlaceWallWithVariant(w.SolidCell, w.Normal, w.WallId, 0);
        }

        for (int i = 0; i < props.Count; i++)
        {
            var p = props[i];
            if (p.IsDoor)
            {
                bool doorExists = false;
                foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
                    if (node is PlacedHouseItem d && GodotObject.IsInstanceValid(d) &&
                        !d.IsQueuedForDeletion() && d.VoxelPos == p.VoxelPos)
                    {
                        doorExists = true;
                        break;
                    }
                if (!doorExists)
                    PlacedHouseItem.SpawnDoor(this, p.ItemId, p.VoxelPos, false);
            }
            else
            {
                AddDungeonEntrancePropAt(p.ItemId, p.VoxelPos);
            }
        }

        for (int i = 0; i < torches.Count; i++)
            AddStructureTorch(torches[i]);
    }

    private bool AddDungeonEntrancePropAt(string itemId, Vector3I voxelPos)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(itemId)) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem existing && GodotObject.IsInstanceValid(existing) &&
                !existing.IsQueuedForDeletion() && existing.VoxelPos == voxelPos)
                return false;
        Vector3 worldPos = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
        var cells = PlacedHouseItem.FloorSize(itemId);
        if (cells.X > 0 && cells.X % 2 == 0)
            worldPos.X += Constants.BlockSize / 2f;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = itemId,
            VoxelPos = voxelPos,
            Position = worldPos,
        });
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.NotTheBees turns eligible natural underground walls into
    /// HiveUnsafe (86); in this project the Underground Beehive chamber had no natural
    /// background walls yet. Seed HiveWall panels on the air-facing shell of the
    /// generated HiveBiome dome once (only for Not the Bees), persisted with
    /// NotTheBeesHiveWallsSeeded so player removals are preserved. HiveWall (108) uses
    /// the byte-identical Wall_86/Wall_108 sheet and blend group.
    /// </summary>
    private void EnsureNotTheBeesHiveWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesHiveWallsSeeded) return;
        PlaceHiveInteriorWalls(WorldFeatures.HiveCenterX, WorldFeatures.HiveCenterY, WorldFeatures.HiveCenterZ);
        Persistence.NotTheBeesHiveWallsSeeded = true;
    }

    /// <summary>
    /// Not the Bees natural wall coverage for the Glowing Mushroom biome cavity:
    /// vanilla converts MushroomUnsafe(80) to HiveUnsafe(86) while preserving
    /// MudUnsafe(15). Seed air-facing background panels once on the cave shell:
    /// Mud faces get MudWallUnsafe(15); MushroomGrass/GlowingMushroomBlock faces
    /// resolve through NotTheBeesWallIdFor(MushroomWallUnsafe) to project HiveWall
    /// (108, identical Wall_86 sheet). Persisted via NotTheBeesMushroomWallsSeeded.
    /// </summary>
    private void EnsureNotTheBeesMushroomWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesMushroomWallsSeeded) return;
        PlaceMushroomInteriorWalls(WorldFeatures.MushroomCenterX, WorldFeatures.MushroomCenterY, WorldFeatures.MushroomCenterZ);
        Persistence.NotTheBeesMushroomWallsSeeded = true;
    }

    private void PlaceMushroomInteriorWalls(int cx, int cy, int cz)
    {
        const int radiusX = 15, radiusY = 8, radiusZ = 13;
        var origin = new Vector3I(cx - radiusX, cy - radiusY, cz - radiusZ);
        var size = new Vector3I(radiusX * 2 + 1, radiusY * 2 + 1, radiusZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = cy - radiusY; y <= cy + radiusY; y++)
            for (int z = cz - radiusZ; z <= cz + radiusZ; z++)
                for (int x = cx - radiusX; x <= cx + radiusX; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        int model = ModelAt(solid);
                        if (model == 0) continue;
                        string solidId = Blocks.Id(model);
                        string wallId = solidId switch
                        {
                            "Mud" => WorldFeatures.NotTheBeesWallIdFor("MudWallUnsafe"),
                            "MushroomGrass" or "GlowingMushroomBlock" =>
                                WorldFeatures.NotTheBeesWallIdFor("MushroomWallUnsafe"),
                            _ => string.Empty,
                        };
                        if (string.IsNullOrEmpty(wallId)) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                    }
                }
    }

    public bool NotTheBeesMushroomWallsSeededForTest => Persistence.NotTheBeesMushroomWallsSeeded;

    private void PlaceHiveInteriorWalls(int cx, int cy, int cz)
    {
        const int halfX = 11, halfY = 9, halfZ = 11;
        var origin = new Vector3I(cx - halfX, cy - halfY, cz - halfZ);
        var size = new Vector3I(halfX * 2 + 1, halfY * 2 + 1, halfZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        bool IsHiveShell(int model) =>
            model != 0 && Blocks.Id(model) is "HiveBlock" or "HoneyBlock" or "CrispyHoneyBlock" or "HoneyPlatform";
        string wallId = WorldFeatures.NotTheBeesWallIdFor("HiveWall");
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = cy - halfY; y <= cy + halfY; y++)
            for (int z = cz - halfZ; z <= cz + halfZ; z++)
                for (int x = cx - halfX; x <= cx + halfX; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        if (!IsHiveShell(ModelAt(solid))) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                    }
                }
    }

    public bool NotTheBeesHiveWallsSeededForTest => Persistence.NotTheBeesHiveWallsSeeded;
    public int NotTheBeesConvertWallTypeForTest(int wallId) => WorldFeatures.NotTheBeesConvertWallType(wallId);
    public string NotTheBeesWallIdForTest(string wallId) => WorldFeatures.NotTheBeesWallIdFor(wallId);

    /// <summary>
    /// Not the Bees natural background walls for generated Dungeon and Jungle Temple
    /// cavities: Dungeon Blue/Green/Pink/Cracked bricks get matching Dungeon wall sheets
    /// (BlueBrickWallUnsafe 7 / GreenBrickWallUnsafe 8 / PinkBrickWallUnsafe 9) painted
    /// DeepOrange(14) like vanilla NotTheBees wallColor(14); LihzahrdBrick faces get
    /// protected LihzahrdWallUnsafe(87) (excluded from Hive conversion). Seeded once.
    /// </summary>
    private void EnsureNotTheBeesStructureWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesStructureWallsSeeded) return;
        PlaceNotTheBeesDungeonWalls();
        PlaceNotTheBeesTempleWalls();
        Persistence.NotTheBeesStructureWallsSeeded = true;
    }

    private void PlaceNotTheBeesDungeonWalls()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(int x, int y, int z) =>
            x < 0 || x >= size.X || y < 0 || y >= size.Y || z < 0 || z >= size.Z
                ? 0 : (int)buffer.GetVoxel(x, y, z, channel);
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Back, Vector3I.Forward];
        var paint = new PaintCellData(WorldPlan.NotTheBeesDungeonPaintColor, 0);
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    if (ModelAt(x, y, z) != 0) continue;
                    var air = origin + new Vector3I(x, y, z);
                    foreach (var dir in dirs)
                    {
                        var local = new Vector3I(x, y, z) + dir;
                        int model = ModelAt(local.X, local.Y, local.Z);
                        if (model == 0) continue;
                        string wallId = Blocks.Id(model) switch
                        {
                            "BlueDungeonBrick" or "CrackedBlueBrick" => "BlueBrickWallUnsafe",
                            "GreenDungeonBrick" or "CrackedGreenBrick" => "GreenBrickWallUnsafe",
                            "PinkDungeonBrick" or "CrackedPinkBrick" => "PinkBrickWallUnsafe",
                            _ => string.Empty,
                        };
                        if (string.IsNullOrEmpty(wallId)) continue;
                        var solid = air + dir;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                        WorldPaint.SetWall(this, solid, normal, paint);
                    }
                }
    }

    private void PlaceNotTheBeesTempleWalls()
    {
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ, top = WorldFeatures.TempleTopY;
        var origin = new Vector3I(cx - 14, top - 33, cz - 14);
        var size = new Vector3I(29, 35, 29);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(int x, int y, int z) =>
            x < 0 || x >= size.X || y < 0 || y >= size.Y || z < 0 || z >= size.Z
                ? 0 : (int)buffer.GetVoxel(x, y, z, channel);
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Back, Vector3I.Forward];
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    if (ModelAt(x, y, z) != 0) continue;
                    var air = origin + new Vector3I(x, y, z);
                    foreach (var dir in dirs)
                    {
                        var local = new Vector3I(x, y, z) + dir;
                        int model = ModelAt(local.X, local.Y, local.Z);
                        if (model == 0 || Blocks.Id(model) != "LihzahrdBrick") continue;
                        var solid = air + dir;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, "LihzahrdWallUnsafe", 0);
                    }
                }
    }

    public bool NotTheBeesStructureWallsSeededForTest => Persistence.NotTheBeesStructureWallsSeeded;

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld converts CloudWall (73) and DiscWall (82) to
    /// FleshBlockWall (77) on Crimson worlds or LesionBlockWall (233) on Corruption worlds
    /// (Drunk+Remix splits by world X half). Runs once after natural sky-island walls and is
    /// persisted via RemixWallConversionSeeded.
    /// </summary>
    private void EnsureRemixWallConversion()
    {
        if (Walls == null || Persistence == null) return;
        if (!WorldPlan.RemixTerrainActive) return;
        if (Persistence.RemixWallConversionSeeded) return;
        ConvertRemixWalls();
        Persistence.RemixWallConversionSeeded = true;
    }

    private int ConvertRemixWalls()
    {
        if (Walls == null) return 0;
        var targets = new List<(Vector3I Solid, Vector3I Normal, int Variant)>();
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId is not ("CloudWall" or "DiscWall")) continue;
            targets.Add((solid, normal, Walls.GetWallStoredVariant(solid, normal)));
        }
        int converted = 0;
        foreach (var (solid, normal, variant) in targets)
        {
            // Wall panels sit on the air cell's boundary; use the wall cell world X for the
            // Drunk+Remix left/right split.
            var air = solid + normal;
            string target = WorldPlan.RemixFinishWallIdForX(air.X, WorldPlan.Evil,
                WorldPlan.DrunkWorld, WorldPlan.Seed);
            if (Walls.SetWallType(solid, normal, target, variant)) converted++;
        }
        return converted;
    }

    public int ConvertRemixWallsForTest() => ConvertRemixWalls();

    private int _drunkDungeonPaintColor;
    private int _getGoodDungeonPaintColor;
    private string _drunkDungeonPaintFinalStyle = string.Empty;
    private string _getGoodDungeonPaintFinalStyle = string.Empty;
    private int _drunkDungeonPaintScannedBricks;
    private int _getGoodDungeonPaintScannedBricks;

    /// <summary>
    /// Vanilla FinishDrunkGen / FinishGetGoodWorld / FinishRemixWorld paint Dungeon bricks
    /// and Lihzahrd temple bricks. FinishDrunkGen and FinishGetGoodWorld scan dungeon
    /// bricks for one color 13..24 (temple colors 16 and 17); FinishRemixWorld runs last
    /// and repaints every dungeon/cracked and exposed temple brick DeepPurple 22 on
    /// Corruption or DeepRed 13 on Crimson (Drunk+Remix splits by world X half).
    /// Background walls are player-placed panels in this project, so these helpers seed
    /// WorldPaint block colors once; persisted flags preserve later player
    /// re-paints/scrapes instead of regenerating worldgen paint on reload.
    /// </summary>
    private void EnsureSpecialSeedDungeonPaint()
    {
        if (Terrain == null || Persistence == null) return;
        // Vanilla WorldGen order: NotTheBees color(14) first, then FinishDrunkGen /
        // FinishGetGoodWorld random selected color, then FinishRemixWorld 22/13 overwrite.
        if (WorldPlan.NotTheBeesWorld && !Persistence.NotTheBeesDungeonPaintSeeded)
        {
            PaintGeneratedNotTheBeesDungeonBricks();
            Persistence.NotTheBeesDungeonPaintSeeded = true;
        }
        if (WorldPlan.DrunkWorld)
        {
            if (!Persistence.DrunkDungeonPaintSeeded)
            {
                var (color, _, _) = PaintGeneratedDungeonBricks(getGood: false, apply: true);
                _drunkDungeonPaintColor = color;
                // FinishDrunkGen paints dungeon walls BlackPaint(25).
                PaintNaturalDungeonWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.DrunkDungeonPaintSeeded = true;
            }
            if (!Persistence.DrunkTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(WorldPlan.DrunkTemplePaintColor);
                // FinishDrunkGen paints temple wall 87 with its DeepLime(16) b color.
                PaintNaturalTempleWalls(WorldPlan.DrunkTemplePaintColor);
                Persistence.DrunkTemplePaintSeeded = true;
            }
        }
        if (WorldPlan.GetGoodWorld)
        {
            if (!Persistence.GetGoodDungeonPaintSeeded)
            {
                var (color, _, _) = PaintGeneratedDungeonBricks(getGood: true, apply: true);
                _getGoodDungeonPaintColor = color;
                // FinishGetGoodWorld wallColor(b) skipped for Drunk and Not the Bees worlds.
                if (!WorldPlan.DrunkWorld && !WorldPlan.NotTheBeesWorld)
                    PaintNaturalDungeonWalls(color);
                Persistence.GetGoodDungeonPaintSeeded = true;
            }
            if (!Persistence.GetGoodTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(WorldPlan.GetGoodTemplePaintColor);
                // FinishGetGoodWorld always paints temple wall 87 BlackPaint(25).
                PaintNaturalTempleWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.GetGoodTemplePaintSeeded = true;
            }
        }
        if (WorldPlan.RemixTerrainActive)
        {
            if (!Persistence.RemixDungeonPaintSeeded)
            {
                PaintGeneratedRemixDungeonBricks();
                // FinishRemixWorld paints dungeon walls BlackPaint(25).
                PaintNaturalDungeonWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.RemixDungeonPaintSeeded = true;
            }
            if (!Persistence.RemixTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(0, remixSplit: true);
                // FinishRemixWorld paints temple wall 87 BlackPaint(25).
                PaintNaturalTempleWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.RemixTemplePaintSeeded = true;
            }
        }
    }

    private void PaintNaturalDungeonWalls(int color)
    {
        if (Walls == null) return;
        var paint = new PaintCellData(color, 0);
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId is "BlueBrickWallUnsafe" or "GreenBrickWallUnsafe" or "PinkBrickWallUnsafe")
                WorldPaint.SetWall(this, solid, normal, paint);
        }
    }

    private void PaintNaturalTempleWalls(int color)
    {
        if (Walls == null) return;
        var paint = new PaintCellData(color, 0);
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId == "LihzahrdWallUnsafe")
                WorldPaint.SetWall(this, solid, normal, paint);
        }
    }

    private readonly List<Vector3I> _getGoodLavaPocketCells = new();

    private static (Vector3I Origin, Vector3I Size) GetGoodAshLavaRegion()
    {
        const int halfX = WorldFeatures.GoodAshLavaRegionHalfX;
        const int halfZ = WorldFeatures.GoodAshLavaRegionHalfZ;
        const int halfY = 24;
        int cx = WorldFeatures.HellFortCenterX, cz = WorldFeatures.HellFortCenterZ;
        int cy = WorldFeatures.HellFortFloorY;
        return (new Vector3I(cx - halfX, cy - halfY, cz - halfZ),
            new Vector3I(halfX * 2 + 1, halfY * 2 + 1, halfZ * 2 + 1));
    }

    /// <summary>
    /// Vanilla WorldGen.FinishGetGoodWorld turns 1/15 Ash tiles into lava pockets
    /// (non-Remix worlds only). Compressed 3D mapping: the deterministic terrain pass in
    /// WorldFeatures removes selected exposed Underworld floor Ash cells in the bounded
    /// Hell Fortress region; this helper seeds one full lava simulation cell per final
    /// air pocket once and persists GetGoodLavaPocketsSeeded so player changes survive
    /// reloads.
    /// </summary>
    private void EnsureSpecialSeedAshLavaPockets()
    {
        _getGoodLavaPocketCells.Clear();
        if (Terrain == null || FluidSystem == null || Persistence == null) return;
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return;
        if (Persistence.GetGoodLavaPocketsSeeded) return;
        ScanGoodAshLavaRegion(seedPockets: true);
        Persistence.GetGoodLavaPocketsSeeded = true;
    }

    private int ScanGoodAshLavaRegion(bool seedPockets)
    {
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return 0;
        var (origin, size) = GetGoodAshLavaRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int candidates = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 1; y < size.Y - 1; y++)
                {
                    if ((int)buffer.GetVoxel(x, y, z, channel) != 0) continue;
                    if ((int)buffer.GetVoxel(x, y + 1, z, channel) != 0) continue;
                    int belowModel = (int)buffer.GetVoxel(x, y - 1, z, channel);
                    if (belowModel == 0 || Blocks.Id(belowModel) != "AshBlock") continue;
                    var cell = origin + new Vector3I(x, y, z);
                    if (!WorldFeatures.IsGoodAshLavaPocketCandidate(cell.X, cell.Y, cell.Z)) continue;
                    candidates++;
                    if (!seedPockets || !WorldFeatures.IsGoodAshLavaPocketCell(cell.X, cell.Y, cell.Z)) continue;
                    _getGoodLavaPocketCells.Add(cell);
                    FluidSystem.SetSimulationCell(cell, FluidType.Lava, FluidSystem.MaxCellLevel);
                }
        return candidates;
    }

    private static DungeonEntranceSpec PrimaryDungeonSpec() =>
        DungeonEntranceBuilder.Resolve(
            WorldFeatures.DungeonCenterX, WorldFeatures.DungeonCenterZ,
            WorldFeatures.DungeonTopY, WorldFeatures.DungeonSurfaceY, WorldPlan.Seed);

    private static (Vector3I Origin, Vector3I Size) GetDungeonPaintRegion() =>
        DungeonEntranceBuilder.GetPaintRegion(PrimaryDungeonSpec());

    public Vector3I DungeonPaintRegionOriginForTest => GetDungeonPaintRegion().Origin;
    public Vector3I DungeonPaintRegionSizeForTest => GetDungeonPaintRegion().Size;
    public string PrimaryDungeonEntranceStyleForTest => PrimaryDungeonSpec().Style.ToString();
    public string PrimaryDungeonColorForTest => PrimaryDungeonSpec().Color.ToString();
    public string PrimaryDungeonWindowStyleForTest => PrimaryDungeonSpec().WindowStyle.ToString();

    public void SetDungeonEntranceOverridesForTest(int style, int color, int windowStyle, int domeTrees = -1)
    {
        DungeonEntranceBuilder.EntranceStyleOverrideForTest = style;
        DungeonEntranceBuilder.ColorOverrideForTest = color;
        DungeonEntranceBuilder.WindowStyleOverrideForTest = windowStyle;
        DungeonEntranceBuilder.DomePillarTreesOverrideForTest = domeTrees;
    }

    public void ResetDungeonEntranceOverridesForTest() =>
        DungeonEntranceBuilder.ResetTestOverrides();

    private (int Color, string FinalStyle, int ScannedBricks) PaintGeneratedDungeonBricks(
        bool getGood, bool apply)
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var samples = new List<WorldPlan.DungeonPaintSample>();
        var brickCells = new List<Vector3I>();
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    brickCells.Add(origin + new Vector3I(x, y, z));
                    if (id is "BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick")
                        samples.Add(new WorldPlan.DungeonPaintSample(
                            origin.X + x, origin.Y + y, origin.Z + z, id));
                }
        var mode = getGood
            ? WorldPlan.FinishDungeonPaintMode.GetGood
            : WorldPlan.FinishDungeonPaintMode.Drunk;
        var (color, finalStyle, scanned) = WorldPlan.ComputeFinishDungeonPaintColor(
            samples, mode, WorldPlan.Seed, getGood ? 0x600Du : 0xD0F1u);
        if (getGood)
        {
            _getGoodDungeonPaintFinalStyle = finalStyle;
            _getGoodDungeonPaintScannedBricks = scanned;
        }
        else
        {
            _drunkDungeonPaintFinalStyle = finalStyle;
            _drunkDungeonPaintScannedBricks = scanned;
        }
        if (apply)
        {
            var paint = new PaintCellData(color, 0);
            foreach (var cell in brickCells)
                WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
        }
        return (color, finalStyle, scanned);
    }

    /// <summary>Vanilla WorldGen.NotTheBees paints every active dungeon/cracked brick
    /// tile DeepOrangePaint(14) (and dungeon walls color 14; this project's dungeon has
    /// no generated background walls yet). Runs before GetGood/Drunk/Remix paint.</summary>
    private void PaintGeneratedNotTheBeesDungeonBricks()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var paint = new PaintCellData(WorldPlan.NotTheBeesDungeonPaintColor, 0);
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    WorldPaint.SetBlock(this, origin + new Vector3I(x, y, z), paint,
                        syncCoating: false, replicate: false);
                }
    }

    /// <summary>Vanilla FinishRemixWorld repaints all dungeon/cracked bricks after
    /// FinishDrunkGen/FinishGetGoodWorld: DeepPurple 22 on Corruption worlds or DeepRed 13
    /// on Crimson worlds, split by world X half in Drunk+Remix worlds.</summary>
    private void PaintGeneratedRemixDungeonBricks()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                var paint = new PaintCellData(
                    WorldPlan.RemixFinishPaintColorForX(origin.X + x, WorldPlan.Evil,
                        WorldPlan.DrunkWorld, WorldPlan.Seed), 0);
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    WorldPaint.SetBlock(this, origin + new Vector3I(x, y, z), paint,
                        syncCoating: false, replicate: false);
                }
            }
    }

    /// <summary>
    /// Vanilla FinishDrunkGen / FinishGetGoodWorld / FinishRemixWorld paint every active
    /// LihzahrdBrick (TileID 226), including interior bricks that only become visible
    /// after mining the outer shell. Drunk/GetGood also color adjacent JungleGrass
    /// (TileID 60) sitting directly on a brick; Remix colors adjacent JunglePlants
    /// (TileID 61 / JungleRose model) instead. TileID 137 temple traps are wiring devices
    /// in this project, not voxel cells, so they are not overlay-painted here.
    /// </summary>
    private void PaintLihzahrdTemplePaint(int color, bool remixSplit = false)
    {
        // Temple bounds: stepped hull/body/cavity x/z +-12..15, y TempleTopY-32..TempleTopY.
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ;
        var origin = new Vector3I(cx - 15, WorldFeatures.TempleTopY - 34, cz - 15);
        var size = new Vector3I(31, 36, 31);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int brickModel = Blocks.Model("LihzahrdBrick");
        if (brickModel <= 0) return;
        int adjacentGrassModel = Blocks.Model(remixSplit ? "JungleRose" : "JungleGrass");
        var painted = new HashSet<Vector3I>();
        int PaintedColorForX(int localX) => remixSplit
            ? WorldPlan.RemixFinishPaintColorForX(origin.X + localX, WorldPlan.Evil,
                WorldPlan.DrunkWorld, WorldPlan.Seed)
            : color;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                var paint = new PaintCellData(PaintedColorForX(x), 0);
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model == brickModel)
                    {
                        var cell = origin + new Vector3I(x, y, z);
                        WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
                        painted.Add(cell);
                    }
                    else if (adjacentGrassModel > 0 && model == adjacentGrassModel && y > 0 &&
                        (int)buffer.GetVoxel(x, y - 1, z, channel) == brickModel)
                    {
                        var cell = origin + new Vector3I(x, y, z);
                        if (painted.Add(cell))
                            WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
                    }
                }
            }
    }

    /// <summary>Deterministic seed flags setup for special-seed regression tests.</summary>
}
