using System;

namespace Terraria3D.items;

/// <summary>Vanilla Projectile.FishingAttempt drop-level flags.</summary>
public readonly record struct FishingDropLevels(
    bool Common,
    bool Uncommon,
    bool Rare,
    bool VeryRare,
    bool Legendary,
    bool Crate);

/// <summary>
/// Vanilla fishing conditions for GameContent/FishDropRules. The 3D project has a
/// single block-counting biome per position, so only one rolled biome flag is set;
/// overlapping vanilla zones (e.g. Snow + Hallow/Evil, Hallow Desert) cannot both
/// be true yet. Quest fish are omitted because the Angler quest system does not exist.
/// </summary>
public readonly record struct FishingCatchContext(
    bool HardMode,
    bool InWater,
    bool InLava,
    bool InHoney,
    bool CanFishInLava,
    bool Crate,
    bool Common,
    bool Uncommon,
    bool Rare,
    bool VeryRare,
    bool Legendary,
    bool BloodMoon,
    bool DidNotUseCombatBook,
    bool DownedBoss3,
    bool Water1000,
    bool RolledCorruption,
    bool RolledCrimson,
    bool RolledJungle,
    bool RolledSnow,
    bool RolledDesert,
    bool ZoneHallow,
    bool ZoneSnow,
    bool ZoneDesert,
    bool ZoneBeach,
    bool Ocean,
    bool ZoneDungeon,
    bool GlowingMushrooms,
    int HeightLevel,
    string? QuestFish = null,
    bool Junk = false,
    bool Remix = false,
    bool RolledInfectedDesert = false,
    bool UnderRockLayer = false,
    bool RolledRemixOcean = false);

/// <summary>
/// Data rules ported from vanilla 1.4.8.5 Item.cs (fishingPole/bait powers),
/// Player.GetFishingConditions / Fishing_GetPowerMultiplier,
/// Projectile.FishingCheck_RollDropLevels and
/// GameContent/FishDropRules/GameContentFishDropPopulator.cs.
/// Moon phases, luck, buffs and CratePotion follow Player.GetFishingConditions /
/// Projectile.TryBuildFishingContext. Floating Chum Bucket +11/+6/+3 pond bonuses and
/// cloudBGAlpha 1.1 overcast bonus are implemented. Pond water area uses the project FluidSystem volume
/// estimate with the vanilla base waterNeededToFish of 300 scaled by the
/// Projectile.TryBuildFishingContext altitude atmosphere factor (3D mapping in
/// ComputeFishingAtmosphere). JunkDrops use exact
/// GameContentFishDropPopulator rules (1/8 Joja Cola, then 1/1 junk group). Angler
/// quest fish use exact GameContentFishDropPopulator AddQuestFish rules and quest
/// conditions.
/// </summary>
public static class FishingLoot
{
    /// <summary>Vanilla GameContentFishDropPopulator.RemixDrops order (Uncommon, 1/1).</summary>
    public static readonly string[] RemixQuestFish =
    [
        "Harpyfish", "FallenStarfish", "TheFishofCthulu", "Bunnyfish", "DynamiteFish",
        "ZombieFish", "Bonefish", "Batfish", "Jewelfish", "Spiderfish",
    ];

    public static int GetPolePower(string? itemId) => itemId switch
    {
        "WoodFishingPole" => 5,
        "ReinforcedFishingPole" => 15,
        "FisherofSouls" => 20,
        "Fleshcatcher" => 22,
        "BloodFishingRod" => 25,
        "FiberglassFishingPole" => 30,
        "ScarabFishingRod" => 30,
        "MechanicsRod" => 35,
        "SittingDucksFishingRod" => 40,
        "HotlineFishingHook" => 45,
        "GoldenFishingRod" => 50,
        _ => 0,
    };

    public static int GetBaitPower(string? itemId) => itemId switch
    {
        "ApprenticeBait" => 15,
        "JourneymanBait" => 30,
        "MasterBait" => 50,
        "BlueJellyfish" => 20,
        "GreenJellyfish" => 20,
        "PinkJellyfish" => 20,
        // Captured critters from Item.cs DefaultToCapturedCritter cases with bait values.
        "Worm" => 25,
        "Firefly" => 20,
        "LightningBug" => 35,
        "Snail" => 10,
        "GlowingSnail" => 15,
        "Grasshopper" => 10,
        "Scorpion" => 10,
        "Grubby" => 15,
        "Sluggy" => 25,
        "Buggy" => 40,
        "BlackDragonfly" => 20,
        "BlueDragonfly" => 20,
        "GreenDragonfly" => 20,
        "OrangeDragonfly" => 20,
        "RedDragonfly" => 20,
        "YellowDragonfly" => 20,
        "GoldDragonfly" => 50,
        "GoldWorm" => 50,
        "LadyBug" => 17,
        "GoldLadyBug" => 50,
        // Vanilla Item.cs TruffleWorm (2673): bait = 666; special Duke Fishron flow.
        "TruffleWorm" => 666,
        _ => 0,
    };

    /// <summary>
    /// Player.Fishing_GetBestFishingPole: the selected item wins when it is a pole,
    /// otherwise the strongest pole anywhere in the main inventory is used.
    /// </summary>
    public static int GetBestPolePower(Inventory inventory, out string? poleId)
    {
        var selected = inventory.SelectedItem;
        int power = GetPolePower(selected?.ItemId);
        poleId = selected?.ItemId;
        if (power > 0) return power;
        foreach (var stack in inventory.Main)
        {
            if (stack.IsEmpty) continue;
            int candidate = GetPolePower(stack.ItemId);
            if (candidate > power)
            {
                power = candidate;
                poleId = stack.ItemId;
            }
        }
        return power;
    }

    /// <summary>
    /// Projectile.TryBuildFishingContext chum bonus: any chum in the pond adds +11,
    /// a second one adds +6 and a third or later adds +3 (total +20 cap).
    /// </summary>
    public static int ApplyChum(int fishingLevel, int chumsInWater)
    {
        if (chumsInWater > 0) fishingLevel += 11;
        if (chumsInWater > 1) fishingLevel += 6;
        if (chumsInWater > 2) fishingLevel += 3;
        return fishingLevel;
    }

    /// <summary>
    /// GameContentFishDropRules Ocean condition: RolledRemixOcean || OriginalOcean
    /// (ZoneBeach + heightLevel <= 1 + >1000 water tiles).
    /// </summary>
    public static bool IsOceanContext(bool zoneBeach, int heightLevel, bool water1000, bool rolledRemixOcean) =>
        rolledRemixOcean || (zoneBeach && heightLevel <= 1 && water1000);

    /// <summary>
    /// Player.GetFishingConditions: base pole + bait powers scaled by the
    /// implementable parts of Fishing_GetPowerMultiplier (rain, dawn/dusk 1.3,
    /// day midday 0.8, night 0.8, Blood Moon 1.1). Minutes use 24h clock
    /// (day is 4:30-19:30, matching DayCycle.IsNight).
    /// </summary>
    public static int ComputeFishingLevel(
        int polePower,
        int baitPower,
        bool raining,
        double minutes,
        bool bloodMoon,
        int buffFishingSkill = 0,
        int moonPhase = 2,
        bool cloudBackground = false)
    {
        float multiplier = 1f;
        if (raining) multiplier *= 1.2f;
        if (cloudBackground) multiplier *= 1.1f;
        bool day = minutes >= 270.0 && minutes < 1170.0;
        if (day && (minutes < 360.0 || minutes > 1080.0)) multiplier *= 1.3f;
        if (day && minutes > 540.0 && minutes < 900.0) multiplier *= 0.8f;
        if (!day && ((minutes > 1278.0) || (minutes < 162.0))) multiplier *= 0.8f;
        // Player.Fishing_GetPowerMultiplier moon phase factors (0 = new moon ... 4 = full moon).
        if (moonPhase == 0) multiplier *= 1.1f;
        if (moonPhase == 1 || moonPhase == 7) multiplier *= 1.05f;
        if (moonPhase == 3 || moonPhase == 5) multiplier *= 0.95f;
        if (moonPhase == 4) multiplier *= 0.9f;
        if (bloodMoon) multiplier *= 1.1f;
        return (int)((polePower + baitPower + buffFishingSkill) * multiplier);
    }

    /// <summary>
    /// Projectile.TryBuildFishingContext luck scaling after water quality:
    /// negative luck may reduce the level to 90%..60%, positive luck may raise it
    /// to 110%..140% using a trigger NextFloat then a multiplier NextFloat.
    /// </summary>
    public static int ApplyLuck(int fishingLevel, float luck, Func<float> nextFloat)
    {
        if (luck < 0f)
        {
            if (nextFloat() < -luck)
                fishingLevel = (int)(fishingLevel * (0.9 - nextFloat() * 0.3));
        }
        else if (nextFloat() < luck)
        {
            fishingLevel = (int)(fishingLevel * (1.1 + nextFloat() * 0.3));
        }
        return fishingLevel;
    }

    /// <summary>
    /// Projectile.FishingCheck_RollDropLevels: exact 150/300/1050/2250/4500
    /// denominators with 2/3/4/5/6 floors and 10% crate chance (25% with
    /// Crate Potion). Roll order matches vanilla.
    /// </summary>
    public static FishingDropLevels RollDropLevels(int fishingLevel, bool cratePotion, Func<int, int> nextInt)
    {
        if (fishingLevel <= 0) fishingLevel = 1;
        int num = Math.Max(2, 150 / fishingLevel);
        int num2 = Math.Max(3, 150 * 2 / fishingLevel);
        int num3 = Math.Max(4, 150 * 7 / fishingLevel);
        int num4 = Math.Max(5, 150 * 15 / fishingLevel);
        int num5 = Math.Max(6, 150 * 30 / fishingLevel);
        int num6 = 10 + (cratePotion ? 15 : 0);
        bool common = nextInt(num) == 0;
        bool uncommon = nextInt(num2) == 0;
        bool rare = nextInt(num3) == 0;
        bool veryRare = nextInt(num4) == 0;
        bool legendary = nextInt(num5) == 0;
        bool crate = nextInt(100) < num6;
        return new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
    }

    public const int BaseWaterNeededToFish = 300;

    /// <summary>
    /// Vanilla Main.worldSurface equivalent (in voxels) for the compressed 3D map.
    /// GetFishingHeightLevel maps vanilla heightLevel 0 (row &lt; worldSurface * 0.5)
    /// to altitude delta &gt;= 180 voxels, so worldSurface = 2 * 180 = 360.
    /// </summary>
    public const float ProjectWorldSurfaceVoxels = 360f;

    /// <summary>Project macro map width in voxels (WorldPlan.MacroHalfX * 2).</summary>
    public const float ProjectWorldWidthVoxels = 360f;

    /// <summary>
    /// Vanilla Projectile.TryBuildFishingContext atmosphere factor:
    /// num = maxTilesX / 4200; threshold = 60 + 10 * num^2;
    /// atmo = (row - threshold) / (worldSurface / 6), clamped to [0.25, 1].
    /// 3D mapping: project Y grows upward and the playable surface is the row=worldSurface
    /// line, so row = worldSurfaceVoxels - (bobberVoxelY - surfaceVoxelY). Width 360 vs
    /// vanilla 4200 keeps the same world-scale compression used by ocean structures.
    /// </summary>
    public static float ComputeFishingAtmosphere(float bobberVoxelY, float surfaceVoxelY,
        float worldWidthVoxels = ProjectWorldWidthVoxels,
        float worldSurfaceVoxels = ProjectWorldSurfaceVoxels)
    {
        if (worldSurfaceVoxels <= 0f) return 1f;
        float num = worldWidthVoxels / 4200f;
        num *= num;
        float row = worldSurfaceVoxels - (bobberVoxelY - surfaceVoxelY);
        float atmo = (row - (60f + 10f * num)) / (worldSurfaceVoxels / 6f);
        if (atmo < 0.25f) atmo = 0.25f;
        if (atmo > 1f) atmo = 1f;
        return atmo;
    }

    /// <summary>Projectile.TryBuildFishingContext (int)(300f * fisher.atmo).</summary>
    public static int WaterNeededToFishFromAtmosphere(float atmo)
    {
        if (atmo < 0.25f) atmo = 0.25f;
        if (atmo > 1f) atmo = 1f;
        return (int)(BaseWaterNeededToFish * atmo);
    }

    /// <summary>Projectile.TryBuildFishingContext waterQuality fishing-level scaling.</summary>
    public static int ApplyWaterQuality(int fishingLevel, int waterTilesCount, int waterNeededToFish)
    {
        if (waterNeededToFish <= 0) return fishingLevel;
        float waterQuality = (float)waterTilesCount / (float)waterNeededToFish;
        if (waterQuality < 1f)
            fishingLevel = (int)((float)fishingLevel * waterQuality);
        return fishingLevel;
    }

    /// <summary>
    /// Projectile.TryBuildFishingContext: two short-circuited Next(50) rolls compared
    /// against fishingLevel, then waterTilesCount &lt; waterNeededToFish.
    /// </summary>
    public static bool RollJunk(int fishingLevel, int waterTilesCount, int waterNeededToFish, Func<int, int> nextInt)
    {
        if (nextInt(50) <= fishingLevel) return false;
        if (nextInt(50) <= fishingLevel) return false;
        return waterTilesCount < waterNeededToFish;
    }

    /// <summary>
    /// Player.ItemCheck_CheckFishingBobber_ConsumeBait (without Tackle Box):
    /// bait is consumed when NextFloat() * (1 + baitPower / 6) &lt; 1; TackleBox adds +1.
    /// </summary>
    public static bool RollBaitConsumption(int baitPower, float roll, bool tackleBox = false)
    {
        float multiplier = 1f + baitPower / 6f;
        if (multiplier < 1f) multiplier = 1f;
        if (tackleBox) multiplier += 1f;
        return roll * multiplier < 1f;
    }

    public static bool CanFishInLava(string? poleId, bool hasLavaFishingAccessory = false) =>
        poleId == "HotlineFishingHook" || hasLavaFishingAccessory;

    /// <summary>
    /// GameContentFishDropPopulator.CrateDrops in exact rule order. Every crate rule is
    /// AddWithHardmode(..., chanceDenominator: 1, ...) -> FishDropRule.Attempt passes the
    /// 1/1 chance check deterministically, so rule order + rarity/condition flags decide
    /// the crate (no extra 1/10 roll). Includes Remix + Height1 + UnderRockLayer Ocean crate.
    /// </summary>
    public static string? SelectCrateItem(
        bool hardMode,
        string biome,
        int heightLevel,
        FishingDropLevels levels,
        Func<int, int> nextInt,
        bool remix = false,
        bool underRockLayer = false)
    {
        _ = nextInt;
        if (!levels.Crate) return null;

        if (biome == "Dungeon" && levels.Rare)
            return hardMode ? "DungeonFishingCrateHard" : "DungeonFishingCrate";
        if (biome == "Ocean" && levels.Rare)
            return hardMode ? "OceanCrateHard" : "OceanCrate";
        if (biome == "Corruption" && levels.Rare)
            return hardMode ? "CorruptFishingCrateHard" : "CorruptFishingCrate";
        if (biome == "Crimson" && levels.Rare)
            return hardMode ? "CrimsonFishingCrateHard" : "CrimsonFishingCrate";
        if (biome == "Hallow" && levels.Rare)
            return hardMode ? "HallowedFishingCrateHard" : "HallowedFishingCrate";
        if (biome == "Jungle" && levels.Rare)
            return hardMode ? "JungleFishingCrateHard" : "JungleFishingCrate";
        if (biome == "Snow" && levels.Rare)
            return hardMode ? "FrozenCrateHard" : "FrozenCrate";
        if (biome == "Desert" && levels.Rare)
            return hardMode ? "OasisCrateHard" : "OasisCrate";
        if (heightLevel == 0 && levels.Rare)
            return hardMode ? "FloatingIslandFishingCrateHard" : "FloatingIslandFishingCrate";
        // AddWithHardmode(Rarity.Rare, 1, 5002, 5003, Crate, Remix, Height1, UnderRockLayer)
        if (remix && heightLevel == 1 && underRockLayer && levels.Rare)
            return hardMode ? "OceanCrateHard" : "OceanCrate";

        if (levels.Legendary) return hardMode ? "GoldenCrateHard" : "GoldenCrate";
        if (levels.VeryRare) return hardMode ? "GoldenCrateHard" : "GoldenCrate";
        if (levels.Rare) return hardMode ? "IronCrateHard" : "IronCrate";
        if (levels.Uncommon) return hardMode ? "IronCrateHard" : "IronCrate";
        return hardMode ? "WoodenCrateHard" : "WoodenCrate";
    }

    /// <summary>
    /// GameContentFishDropPopulator.LavaDrops crate rule:
    /// AddWithHardmode(Rarity.Any, 6, 4877, 4878, InLava, CanFishInLava, Crate).
    /// </summary>
    public static string? SelectLavaCrate(bool hardMode, bool canFishInLava, bool crate, int rollSix)
    {
        if (!crate || !canFishInLava) return null;
        if (rollSix != 0) return null;
        return hardMode ? "LavaCrateHard" : "LavaCrate";
    }

    /// <summary>
    /// Full GameContentFishDropPopulator.Populate rule order after the Blood Moon
    /// enemy stopper. Returns the caught item id, or null when vanilla's stopper
    /// ends the rule list with no item (Honey/Ocean/Lava failures); callers fall
    /// back to Bass in that case. Quest fish rules are included at their vanilla
    /// positions (Uncommon rarity + matching active quest fish); JunkDrops follow
    /// the exact vanilla 1/8 Joja Cola then 1/1 junk group order after HoneyDrops.
    /// </summary>
    public static string? SelectCatch(FishingCatchContext s, Func<int, int> nextInt)
    {
        string? Rule(bool conditions, int numerator, int denominator, bool rarity, params string[] group)
        {
            if (!conditions) return null;
            if (nextInt(denominator) >= numerator) return null;
            if (!rarity) return null;
            return group.Length == 1 ? group[0] : group[nextInt(group.Length)];
        }
        string? Rule1(bool conditions, int denominator, bool rarity, string item) =>
            Rule(conditions, 1, denominator, rarity, item);
        // AddQuestFish(Rarity.Uncommon, 1, item): QuestFishCondition + Uncommon. Chance
        // denominator 1 always succeeds, so no roll is consumed (vanilla Random.Next(1)).
        string? Quest(string itemId, bool conditions) =>
            conditions && s.QuestFish == itemId && s.Uncommon ? itemId : null;

        bool hf = s.HardMode;

        // LavaDrops (called first after AnyEnemies stopper).
        if (s.InLava)
        {
            bool lava = s.CanFishInLava;
            string? r = Rule(lava && s.Crate, 1, 6, true, hf ? "LavaCrateHard" : "LavaCrate");
            if (r != null) return r;
            r = Rule(lava && hf, 1, 3, s.Legendary,
                "DemonConch", "BottomlessLavaBucket", "LavaAbsorbantSponge", "ObsidianSwordfish");
            if (r != null) return r;
            r = Rule(lava && !hf, 1, 3, s.Legendary,
                "DemonConch", "BottomlessLavaBucket", "LavaAbsorbantSponge");
            if (r != null) return r;
            r = Rule1(lava, 1, s.VeryRare, "FlarefinKoi");
            if (r != null) return r;
            r = Rule1(lava, 1, s.Rare, "Obsidifish");
            if (r != null) return r;
            return null; // AddStopper(InLava)
        }

        // HoneyDrops.
        if (s.InHoney)
        {
            string? r = Rule1(true, 1, s.Rare, "Honeyfin");
            if (r != null) return r;
            r = Rule1(true, 2, s.Uncommon, "Honeyfin");
            if (r != null) return r;
            r = Quest("BumblebeeTuna", s.InHoney);
            if (r != null) return r;
            return null; // AddStopper(InHoney)
        }

        // JunkDrops: Add(Rarity.Any, 8, 5275, Junk); Add(Rarity.Any, 1, Group(2337,2338,2339), Junk); AddStopper(Junk).
        if (s.Junk)
        {
            string? junk = Rule1(true, 8, true, "JojaCola");
            if (junk != null) return junk;
            junk = Rule(true, 1, 1, true, "OldShoe", "FishingSeaweed", "TinCan");
            return junk ?? "OldShoe";
        }

        // CrateDrops: vanilla Crate condition only (Lava/Honey branches already returned;
        // Not the Bees can clear inHoney during honey fishing so crate rules still apply).
        if (s.Crate)
        {
            string biomeKey = "";
            if (s.ZoneDungeon && s.DownedBoss3) biomeKey = "Dungeon";
            else if (s.ZoneBeach) biomeKey = "Ocean";
            else if (s.RolledCorruption) biomeKey = "Corruption";
            else if (s.RolledCrimson) biomeKey = "Crimson";
            else if (s.ZoneHallow) biomeKey = "Hallow";
            else if (s.RolledJungle) biomeKey = "Jungle";
            else if (s.ZoneSnow) biomeKey = "Snow";
            else if (s.ZoneDesert) biomeKey = "Desert";
            var levels = new FishingDropLevels(s.Common, s.Uncommon, s.Rare, s.VeryRare, s.Legendary, true);
            string? crate = SelectCrateItem(hf, biomeKey, s.HeightLevel, levels, nextInt,
                s.Remix, s.UnderRockLayer);
            if (crate != null) return crate;
        }

        // RareDrops.
        string? rare = Rule(s.BloodMoon && s.DidNotUseCombatBook, 1, 2, s.Legendary, "CombatBook");
        if (rare != null) return rare;
        rare = Rule(s.BloodMoon, 1, 2, s.Legendary, "DreadoftheRedSea");
        if (rare != null) return rare;
        rare = Rule1(true, 5, s.Legendary, "FrogLeg");
        if (rare != null) return rare;
        rare = Rule1(true, 5, s.Legendary, "BalloonPufferfish");
        if (rare != null) return rare;
        rare = Rule1(true, 10, s.Legendary, "ZephyrFish");
        if (rare != null) return rare;
        rare = Rule1(true, 5, !s.Legendary && !s.VeryRare && s.Uncommon, "BombFish");
        if (rare != null) return rare;

        // RemixDrops: AddQuestFishForRemix(Uncommon, 1, item) for 10 quest fish,
        // matching only when Main.remixWorld and the active Angler quest is that fish.
        if (s.Remix && s.Uncommon)
        {
            for (int i = 0; i < RemixQuestFish.Length; i++)
                if (s.QuestFish == RemixQuestFish[i]) return RemixQuestFish[i];
        }

        // DungeonDrops.
        bool dungeon = s.ZoneDungeon && s.DownedBoss3;
        rare = Rule1(dungeon, 12, s.VeryRare, "AlchemyTable");
        if (rare != null) return rare;
        rare = Rule1(dungeon, 12, s.VeryRare, "BewitchingTable");
        if (rare != null) return rare;

        // CorruptionDrops.
        bool corruption = s.RolledCorruption;
        rare = Rule(s.ZoneSnow && corruption && hf && s.HeightLevel == 3, 2, 3, s.Legendary, "ScalyTruffle");
        if (rare != null) return rare;
        rare = Rule(corruption && hf, 1, 2, s.Legendary, "Toxikarp");
        if (rare != null) return rare;
        rare = Rule1(corruption, 1, s.Rare, "PurpleClubberfish");
        if (rare != null) return rare;
        rare = Quest("Cursedfish", corruption);
        if (rare != null) return rare;
        rare = Quest("InfectedScabbardfish", corruption);
        if (rare != null) return rare;
        rare = Quest("EaterofPlankton", corruption);
        if (rare != null) return rare;
        rare = Rule1(corruption, 1, s.Uncommon, "Ebonkoi");
        if (rare != null) return rare;

        // CrimsonDrops.
        bool crimson = s.RolledCrimson;
        rare = Rule(s.ZoneSnow && crimson && hf && s.HeightLevel == 3, 2, 3, s.Legendary, "ScalyTruffle");
        if (rare != null) return rare;
        rare = Rule(crimson && hf, 1, 2, s.Legendary, "Bladetongue");
        if (rare != null) return rare;
        rare = Quest("BloodyManowar", crimson);
        if (rare != null) return rare;
        rare = Quest("Ichorfish", crimson);
        if (rare != null) return rare;
        rare = Rule1(crimson, 1, s.Uncommon, "Hemopiranha");
        if (rare != null) return rare;
        rare = Rule1(crimson, 1, s.Common, "CrimsonTigerfish");
        if (rare != null) return rare;

        // HallowedDrops: rolledHallowDesert = RolledInfectedDesert && Player.ZoneHallow.
        // The roll happens once in PrepareFishingContext (RolledDesert && Next(2)==0), so
        // overlapping Hallow+Desert uses these rules before regular Hallow or Desert drops.
        bool hallowDesert = s.RolledInfectedDesert && s.ZoneHallow;
        rare = Rule1(hallowDesert, 1, s.Legendary, "ThisIsCanonNow");
        if (rare != null) return rare;
        rare = Quest("ScarabFish", hallowDesert);
        if (rare != null) return rare;
        rare = Quest("ScorpioFish", hallowDesert);
        if (rare != null) return rare;
        rare = Rule1(hallowDesert, 1, s.Uncommon, "Oyster");
        if (rare != null) return rare;
        rare = Rule(hallowDesert, 1, 3, true, "RockLobster");
        if (rare != null) return rare;
        rare = Rule(hallowDesert, 1, 1, true, "Flounder");
        if (rare != null) return rare;

        bool hallow = s.ZoneHallow;
        rare = Rule(s.ZoneSnow && hallow && hf && s.HeightLevel == 3, 2, 3, s.Legendary, "ScalyTruffle");
        if (rare != null) return rare;
        rare = Rule(hallow && hf, 1, 2, s.Legendary, "CrystalSerpent");
        if (rare != null) return rare;
        rare = Rule(hallow && hf, 2, 3, s.Legendary, "LadyOfTheLake");
        if (rare != null) return rare;
        rare = Rule(hallow && s.HeightLevel > 1, 1, 1, s.VeryRare, "ChaosFish");
        if (rare != null) return rare;
        rare = Quest("MirageFish", hallow && s.HeightLevel > 1);
        if (rare != null) return rare;
        rare = Quest("Pixiefish", hallow && s.HeightLevel < 2);
        if (rare != null) return rare;
        rare = Rule1(hallow, 1, s.Rare, "Prismite");
        if (rare != null) return rare;
        rare = Quest("UnicornFish", hallow);
        if (rare != null) return rare;
        rare = Rule1(hallow, 1, s.Uncommon, "PrincessFish");
        if (rare != null) return rare;

        // GlowingMushroomsDrops: only quest fish Amanita Fungifin.
        rare = Quest("AmanitaFungifin", s.GlowingMushrooms);
        if (rare != null) return rare;

        // SnowDrops.
        bool snow = s.RolledSnow;
        rare = Quest("Pengfish", snow && s.HeightLevel < 2);
        if (rare != null) return rare;
        rare = Quest("TundraTrout", snow && s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("Fishron", snow && s.HeightLevel > 1);
        if (rare != null) return rare;
        rare = Quest("MutantFlinxfin", snow && s.HeightLevel > 1);
        if (rare != null) return rare;
        rare = Rule1(snow, 12, s.Common, "FrostDaggerfish");
        if (rare != null) return rare;
        rare = Rule1(snow, 6, s.Uncommon, "FrostDaggerfish");
        if (rare != null) return rare;
        rare = Rule1(snow, 1, s.Uncommon, "FrostMinnow");
        if (rare != null) return rare;
        rare = Rule1(snow, 1, s.Common, "AtlanticCod");
        if (rare != null) return rare;
        rare = Rule(snow && s.HeightLevel > 1, 1, 3, true, "SpecularFish");
        if (rare != null) return rare;

        // JungleDrops.
        bool jungle = s.RolledJungle;
        rare = Rule(jungle && hf, 2, 3, s.Legendary, "DeadCellsBarnacleSummonItem");
        if (rare != null) return rare;
        rare = Rule(jungle, 2, 3, s.Legendary, "PaintingItsScragglinTime");
        if (rare != null) return rare;
        rare = Quest("Catfish", jungle && s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("Derpfish", jungle && s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("TropicalBarracuda", jungle && s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("Mudfish", jungle && s.HeightLevel >= 1);
        if (rare != null) return rare;
        rare = Rule1(jungle && s.HeightLevel > 1, 1, s.Uncommon, "VariegatedLardfish");
        if (rare != null) return rare;
        rare = Rule1(jungle, 1, s.Uncommon, "DoubleCod");
        if (rare != null) return rare;
        rare = Rule1(jungle, 1, s.Common, "NeonTetra");
        if (rare != null) return rare;

        // OceanDrops: Ocean = RolledRemixOcean || IsOriginalOcean.
        bool ocean = s.RolledRemixOcean || s.Ocean;
        rare = Rule1(ocean, 2, s.VeryRare, "ReaverShark");
        if (rare != null) return rare;
        rare = Rule1(ocean, 1, s.VeryRare, "SawtoothShark");
        if (rare != null) return rare;
        rare = Rule1(ocean, 5, s.Rare, "PinkJellyfish");
        if (rare != null) return rare;
        rare = Rule1(ocean, 3, s.Rare, "Swordfish");
        if (rare != null) return rare;
        rare = Quest("CapnTunabeard", ocean);
        if (rare != null) return rare;
        rare = Quest("Clownfish", ocean);
        if (rare != null) return rare;
        rare = Rule1(ocean, 1, s.Uncommon, "Shrimp");
        if (rare != null) return rare;
        rare = Rule1(ocean, 2, s.Common, "RedSnapper");
        if (rare != null) return rare;
        rare = Rule1(ocean, 1, s.Common, "Tuna");
        if (rare != null) return rare;
        rare = Rule(ocean, 1, 1, true, "Trout");
        if (rare != null) return rare;
        if (ocean) return null; // AddStopper(ocean)

        // DesertDrops.
        bool desert = s.RolledDesert;
        rare = Rule1(desert, 3, s.Legendary, "ThisIsCanonNow");
        if (rare != null) return rare;
        rare = Quest("ScarabFish", desert);
        if (rare != null) return rare;
        rare = Quest("ScorpioFish", desert);
        if (rare != null) return rare;
        rare = Rule1(desert, 1, s.Uncommon, "Oyster");
        if (rare != null) return rare;
        rare = Rule(desert, 1, 3, true, "RockLobster");
        if (rare != null) return rare;
        rare = Rule(desert, 1, 1, true, "Flounder");
        if (rare != null) return rare;

        // FloatingIslandDrops.
        rare = Quest("Harpyfish", s.HeightLevel < 2);
        if (rare != null) return rare;
        rare = Quest("Cloudfish", s.HeightLevel == 0);
        if (rare != null) return rare;
        rare = Quest("Wyverntail", s.HeightLevel == 0);
        if (rare != null) return rare;
        rare = Quest("Angelfish", s.HeightLevel == 0);
        if (rare != null) return rare;
        rare = Quest("FallenStarfish", s.HeightLevel < 2);
        if (rare != null) return rare;
        rare = Quest("TheFishofCthulu", s.HeightLevel < 2);
        if (rare != null) return rare;
        rare = Rule1(s.HeightLevel == 0, 1, s.Uncommon, "Damselfish");
        if (rare != null) return rare;

        // SurfaceDrops.
        rare = Quest("Dirtfish", s.HeightLevel == 1 || s.HeightLevel == 2);
        if (rare != null) return rare;
        rare = Quest("Bunnyfish", s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("DynamiteFish", s.HeightLevel == 1);
        if (rare != null) return rare;
        rare = Quest("ZombieFish", s.HeightLevel == 1);
        if (rare != null) return rare;
        bool above1 = s.HeightLevel > 1;
        rare = Rule(above1 && hf, 1, 10, s.Rare, "GreenJellyfish");
        if (rare != null) return rare;
        rare = Rule(above1 && hf, 1, 9, s.Rare, "BlueJellyfish");
        if (rare != null) return rare;
        rare = Rule(above1 && !hf, 1, 5, s.Rare, "BlueJellyfish");
        if (rare != null) return rare;
        rare = Rule(above1, 2, 3, s.Legendary, "GoldenCarp");
        if (rare != null) return rare;
        rare = Rule(above1, 1, 2, s.VeryRare, "Rockfish");
        if (rare != null) return rare;
        rare = Rule1(above1, 1, s.Rare, "Stinkfish");
        if (rare != null) return rare;
        rare = Quest("Bonefish", above1);
        if (rare != null) return rare;
        rare = Quest("Batfish", above1);
        if (rare != null) return rare;
        rare = Quest("Jewelfish", above1);
        if (rare != null) return rare;
        rare = Quest("Spiderfish", above1);
        if (rare != null) return rare;
        rare = Quest("Hungerfish", s.HeightLevel > 2);
        if (rare != null) return rare;
        rare = Quest("DemonicHellfish", s.HeightLevel > 2);
        if (rare != null) return rare;
        rare = Quest("GuideVoodooFish", s.HeightLevel > 2);
        if (rare != null) return rare;
        rare = Quest("Fishotron", s.HeightLevel > 2);
        if (rare != null) return rare;
        rare = Rule(above1, 3, 4, s.Uncommon, "ArmoredCavefish");
        if (rare != null) return rare;
        rare = Rule(above1, 1, 4, s.Uncommon || s.Common,
            "ArmoredCavefish", "SpecularFish", "SpecularFish", "SpecularFish");
        if (rare != null) return rare;
        rare = Quest("Slimefish", true);
        if (rare != null) return rare;
        rare = Rule1(s.Water1000, 1, s.Common, "Salmon");
        if (rare != null) return rare;
        return Rule(true, 1, 1, true, "Bass");
    }
}
