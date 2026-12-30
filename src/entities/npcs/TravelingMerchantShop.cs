using System;
using System.Collections.Generic;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla world state consumed by <c>Chest.SetupTravelShop</c>. Hardmode/expert, boss flags,
/// GetGood and Tenth Anniversary world flags, and the highest-luck player's luck are wired.
/// Unmodeled flags (DontStarve, ShadowOrbSmashed, Peddler's Satchel use) remain false.
/// </summary>
public sealed class TravelShopContext
{
    public bool Hardmode { get; init; }
    public bool ExpertMode { get; init; }
    public bool PeddlersSatchelUsed { get; init; }
    public bool TenthAnniversaryWorld { get; init; }
    public bool GetGoodWorld { get; init; }
    public bool DontStarveWorld { get; init; }
    /// <summary>Vanilla Player.GetPlayerWithHighestLuck().luck in single-player.</summary>
    public float PlayerLuck { get; init; }
    public bool DownedMoonLord { get; init; }
    public bool DownedMartians { get; init; }
    public bool DownedFrost { get; init; }
    public bool DownedDeerclops { get; init; }
    public bool DownedSlimeKing { get; init; }
    public bool DownedBoss1 { get; init; }
    public bool DownedBoss2 { get; init; }
    public bool DownedBoss3 { get; init; }
    public bool DownedQueenBee { get; init; }
    public bool DownedMechBoss1 { get; init; }
    public bool DownedMechBoss2 { get; init; }
    public bool DownedMechBoss3 { get; init; }
    public bool DownedMechBossAny => DownedMechBoss1 || DownedMechBoss2 || DownedMechBoss3;
    public bool ShadowOrbSmashed { get; init; }
}

/// <summary>
/// Faithful transcription of Terraria 1.4.5.8 <c>Chest.SetupTravelShop</c> and its
/// helpers (<c>SetupTravelShop_GetItem</c>, <c>SetupTravelShop_GetPainting</c>,
/// <c>SetupTravelShop_AdjustSlotRarities</c>, <c>SetupTravelShop_AddToShop</c>,
/// <c>SetupTravelShop_CanAddItemToShop</c>). Rolls use the vanilla
/// <c>Luck.RollLuck(luck, range)</c> positive/negative-luck branches when
/// <see cref="TravelShopContext.PlayerLuck"/> is non-zero.
/// </summary>
public static class TravelingMerchantShop
{
    public const int MaxSlots = 40;

    private sealed record TravelShopRolls(Func<int, int> Next, Func<int, int> RollLuck);

    // Vanilla Shop(368, 19) adds these two before Main.travelShop when the player carries
    // any Palworld crossover companion / summon / mount item (item IDs 5667, 5663-5666,
    // 6174 and 6148-6151).
    public static readonly string[] PalworldBonusCarriedItems =
    [
        "PalworldDigtoise",
        "PalworldMinionCattiva",
        "PalworldMinionFoxsparks",
        "PalworldPetChillet",
        "PalworldPetChilletIgnis",
        "PalworldTrustyDigtoise",
        "PalworldMinionTrustyCattiva",
        "PalworldMinionTrustyFoxsparks",
        "PalworldMountTrustyChillet",
        "PalworldMountTrustyChilletIgnis",
    ];

    public static readonly string[] PalworldBonusStock =
    [
        "PalworldPalMetalArmorBody",
        "PalworldPalMetalArmorLegs",
    ];

    /// <summary>
    /// Deterministic seeded generation. Uses the same xorshift stream as the project's
    /// Pirate drop test helper so results are stable across platforms and easy to inspect.
    /// </summary>
    public static List<string> GenerateStock(int seed, TravelShopContext context)
    {
        uint state = unchecked((uint)seed * 747796405u + 2891336453u);
        if (state == 0) state = 0x6D2B79F5u;
        int NextRoll(int max)
        {
            if (max <= 1) return 0;
            unchecked
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
            }
            return (int)(state % (uint)max);
        }
        return GenerateStock(NextRoll, context);
    }

    /// <summary>Vanilla algorithm with an injectable <c>Main.rand.Next(max)</c> source.</summary>
    public static List<string> GenerateStock(Func<int, int> randNext, TravelShopContext context)
    {
        int Next(int max) => max <= 1 ? 0 : randNext(max);
        int NextRange(int minInclusive, int maxExclusive) =>
            minInclusive + Next(maxExclusive - minInclusive);
        // Player.RollLuck(range) delegates to Luck.RollLuck(luck, range).
        int RollLuck(int range) => RollLuckWithLuck(Next, context.PlayerLuck, range);
        var rolls = new TravelShopRolls(Next, RollLuck);

        int[] travelShop = new int[MaxSlots];
        int count = 0;
        int added = 0;
        int num = NextRange(4, 7);
        if (RollLuck(4) == 0) num++;
        if (RollLuck(8) == 0) num++;
        if (RollLuck(16) == 0) num++;
        if (RollLuck(32) == 0) num++;
        if (context.ExpertMode && RollLuck(2) == 0) num++;
        if (context.PeddlersSatchelUsed) num++;
        if (context.TenthAnniversaryWorld)
        {
            if (!context.GetGoodWorld) num++;
            num++;
        }

        int[] array = [100, 200, 300, 400, 500, 600];
        int[] rarity = array;
        int num2 = 0;
        if (context.Hardmode)
        {
            int it = 0;
            while (num2 < 5000)
            {
                num2++;
                AdjustSlotRarities(num2, rarity);
                GetItem(rolls, context, rarity, ref it, 2);
                if (CanAddItemToShop(travelShop, it))
                {
                    AddToShop(travelShop, Next, it, ref added, ref count);
                    break;
                }
            }
        }

        while (added < num)
        {
            int it2 = 0;
            GetItem(rolls, context, array, ref it2);
            if (CanAddItemToShop(travelShop, it2))
                AddToShop(travelShop, Next, it2, ref added, ref count);
        }

        rarity = array;
        num2 = 0;
        int it3 = 0;
        while (num2 < 5000)
        {
            num2++;
            AdjustSlotRarities(num2, rarity);
            GetPainting(rolls, context, rarity, ref it3);
            if (CanAddItemToShop(travelShop, it3))
            {
                AddToShop(travelShop, Next, it3, ref added, ref count);
                break;
            }
        }

        var stock = new List<string>();
        for (int i = 0; i < count; i++)
        {
            string name = ItemName(travelShop[i]);
            if (name.Length == 0)
                throw new InvalidOperationException($"TravelingMerchantShop: unmapped vanilla item id {travelShop[i]}");
            stock.Add(name);
        }
        return stock;
    }

    /// <summary>
    /// Vanilla Luck.RollLuck(luck, range) mirrored with the project's Player.RollLuck
    /// RNG-call order: NextFloat01 consumes next(10000), then the positive-luck reduced
    /// bound or negative-luck expanded bound consumes the same number of calls.
    /// </summary>
    public static int RollLuckWithLuck(Func<int, int> next, float luck, int range)
    {
        range = Math.Max(1, range);
        if (range <= 1) return 0;
        if (Math.Abs(luck) < 0.0001f)
            return next(range);
        float NextFloat01() => Math.Clamp(next(10000) / 10000f, 0f, 0.9999f);
        if (luck > 0f && NextFloat01() < luck)
        {
            int low = range / 2;
            if (low <= 0) return 0;
            int reduced = low + next(range - low);
            return reduced <= 1 ? 0 : next(reduced);
        }
        if (luck < 0f && NextFloat01() < -luck)
        {
            int expanded = range + next(range);
            return expanded <= 1 ? 0 : next(expanded);
        }
        return next(range);
    }

    private static void AdjustSlotRarities(int slotItemAttempts, int[] rarity)
    {
        if (rarity[5] > 1 && slotItemAttempts > 4700)
            rarity[5] = 1;

        if (rarity[4] > 1 && slotItemAttempts > 4600)
            rarity[4] = 1;

        if (rarity[3] > 1 && slotItemAttempts > 4500)
            rarity[3] = 1;

        if (rarity[2] > 1 && slotItemAttempts > 4400)
            rarity[2] = 1;

        if (rarity[1] > 1 && slotItemAttempts > 4300)
            rarity[1] = 1;

        if (rarity[0] > 1 && slotItemAttempts > 4200)
            rarity[0] = 1;
    }

    private static bool CanAddItemToShop(int[] travelShop, int it)
    {
        if (it == 0)
            return false;

        for (int i = 0; i < travelShop.Length; i++)
        {
            if (travelShop[i] == it)
                return false;

            if (it == 3637)
            {
                int num = travelShop[i];
                if (unchecked((uint)(num - 3621)) <= 1u || unchecked((uint)(num - 3633)) <= 9u)
                    return false;
            }
        }

        return true;
    }

    private static void AddToShop(int[] travelShop, Func<int, int> randNext, int itemID, ref int added, ref int count)
    {
        if (itemID == 0)
            return;

        added++;
        travelShop[count] = itemID;
        count++;
        if (itemID == 2260)
        {
            travelShop[count] = 2261;
            count++;
            travelShop[count] = 2262;
            count++;
        }

        if (itemID == 5680)
        {
            travelShop[count] = 5681;
            count++;
            travelShop[count] = 5682;
            count++;
        }

        if (itemID == 4555)
        {
            travelShop[count] = 4556;
            count++;
            travelShop[count] = 4557;
            count++;
        }

        if (itemID == 4321)
        {
            travelShop[count] = 4322;
            count++;
        }

        if (itemID == 4323)
        {
            travelShop[count] = 4324;
            count++;
            travelShop[count] = 4365;
            count++;
        }

        if (itemID == 5390)
        {
            travelShop[count] = 5386;
            count++;
            travelShop[count] = 5387;
            count++;
        }

        if (itemID == 4666)
        {
            travelShop[count] = 4664;
            count++;
            travelShop[count] = 4665;
            count++;
        }

        if (itemID == 3637)
        {
            count--;
            switch (randNext(6))
            {
                case 0:
                    travelShop[count] = 3637;
                    count++;
                    travelShop[count] = 3642;
                    count++;
                    break;
                case 1:
                    travelShop[count] = 3621;
                    count++;
                    travelShop[count] = 3622;
                    count++;
                    break;
                case 2:
                    travelShop[count] = 3634;
                    count++;
                    travelShop[count] = 3639;
                    count++;
                    break;
                case 3:
                    travelShop[count] = 3633;
                    count++;
                    travelShop[count] = 3638;
                    count++;
                    break;
                case 4:
                    travelShop[count] = 3635;
                    count++;
                    travelShop[count] = 3640;
                    count++;
                    break;
                case 5:
                    travelShop[count] = 3636;
                    count++;
                    travelShop[count] = 3641;
                    count++;
                    break;
            }
        }
    }

    private static void GetPainting(TravelShopRolls rolls, TravelShopContext context, int[] rarity, ref int it, int minimumRarity = 0)
    {
        int rollLuck(int range) => rolls.RollLuck(range);
        if (rollLuck(rarity[3]) == 0 && !context.DontStarveWorld)
            it = 5121;

        if (rollLuck(rarity[3]) == 0 && !context.DontStarveWorld)
            it = 5122;

        if (rollLuck(rarity[3]) == 0 && !context.DontStarveWorld)
            it = 5124;

        if (rollLuck(rarity[3]) == 0 && !context.DontStarveWorld)
            it = 5123;

        if (minimumRarity > 2)
            return;

        if (rollLuck(rarity[2]) == 0 && context.Hardmode && context.DownedMoonLord)
            it = 3596;

        if (rollLuck(rarity[2]) == 0 && context.Hardmode && context.DownedMartians)
            it = 2865;

        if (rollLuck(rarity[2]) == 0 && context.Hardmode && context.DownedMartians)
            it = 2866;

        if (rollLuck(rarity[2]) == 0 && context.Hardmode && context.DownedMartians)
            it = 2867;

        if (rollLuck(rarity[2]) == 0 && context.DownedFrost)
            it = 3055;

        if (rollLuck(rarity[2]) == 0 && context.DownedFrost)
            it = 3056;

        if (rollLuck(rarity[2]) == 0 && context.DownedFrost)
            it = 3057;

        if (rollLuck(rarity[2]) == 0 && context.DownedFrost)
            it = 3058;

        if (rollLuck(rarity[2]) == 0 && context.DownedFrost)
            it = 3059;

        if (rollLuck(rarity[2]) == 0 && context.Hardmode && context.DownedMoonLord)
            it = 5243;

        if (rollLuck(rarity[2]) == 0)
            it = 5530;

        if (rollLuck(rarity[2]) == 0)
            it = 5633;

        if (rollLuck(rarity[2]) == 0)
            it = 5636;

        if (minimumRarity <= 1)
        {
            if (rollLuck(rarity[1]) == 0 && context.DontStarveWorld)
                it = 5121;

            if (rollLuck(rarity[1]) == 0 && context.DontStarveWorld)
                it = 5122;

            if (rollLuck(rarity[1]) == 0 && context.DontStarveWorld)
                it = 5124;

            if (rollLuck(rarity[1]) == 0 && context.DontStarveWorld)
                it = 5123;

            if (rollLuck(rarity[1]) == 0)
                it = 5225;

            if (rollLuck(rarity[1]) == 0)
                it = 5229;

            if (rollLuck(rarity[1]) == 0)
                it = 5232;

            if (rollLuck(rarity[1]) == 0)
                it = 5389;

            if (rollLuck(rarity[1]) == 0)
                it = 5233;

            if (rollLuck(rarity[1]) == 0)
                it = 5241;

            if (rollLuck(rarity[1]) == 0)
                it = 5244;

            if (rollLuck(rarity[1]) == 0)
                it = 5487;

            if (rollLuck(rarity[1]) == 0)
                it = 5242;

            if (rollLuck(rarity[1]) == 0)
                it = 5531;
        }
    }

    private static void GetItem(TravelShopRolls rolls, TravelShopContext context, int[] rarity, ref int it, int minimumRarity = 0)
    {
        int rollLuck(int range) => rolls.RollLuck(range);
        if (minimumRarity <= 4 && rollLuck(rarity[4]) == 0)
            it = 3309;

        if (minimumRarity <= 3 && rollLuck(rarity[3]) == 0)
            it = 3314;

        if (rollLuck(rarity[5]) == 0)
            it = 1987;

        if (minimumRarity > 4)
            return;

        if (rollLuck(rarity[4]) == 0 && context.Hardmode)
            it = 2270;

        if (rollLuck(rarity[4]) == 0 && context.Hardmode)
            it = 4760;

        if (rollLuck(rarity[4]) == 0)
            it = 2278;

        if (rollLuck(rarity[4]) == 0)
            it = 2271;

        if (minimumRarity > 3)
            return;

        if (rollLuck(rarity[3]) == 0 && context.Hardmode && context.DownedMechBoss1 && context.DownedMechBoss2 && context.DownedMechBoss3)
            it = 2223;

        if (rollLuck(rarity[3]) == 0)
            it = 2272;

        if (rollLuck(rarity[3]) == 0)
            it = 2276;

        if (rollLuck(rarity[3]) == 0)
            it = 2284;

        if (rollLuck(rarity[3]) == 0)
            it = 2285;

        if (rollLuck(rarity[3]) == 0)
            it = 2286;

        if (rollLuck(rarity[3]) == 0)
            it = 2287;

        if (rollLuck(rarity[3]) == 0)
            it = 4744;

        if (rollLuck(rarity[3]) == 0 && context.DownedBoss3)
            it = 2296;

        if (rollLuck(rarity[3]) == 0)
            it = 3628;

        if (rollLuck(rarity[3]) == 0 && context.Hardmode)
            it = 4091;

        if (rollLuck(rarity[3]) == 0)
            it = 4603;

        if (rollLuck(rarity[3]) == 0)
            it = 4604;

        if (rollLuck(rarity[3]) == 0)
            it = 5297;

        if (rollLuck(rarity[3]) == 0)
            it = 4605;

        if (rollLuck(rarity[3]) == 0)
            it = 4550;

        if (minimumRarity > 2)
            return;

        if (rollLuck(rarity[2]) == 0)
            it = 5680;

        if (rollLuck(rarity[2]) == 0)
            it = 2268;

        if (rollLuck(rarity[2]) == 0 && context.ShadowOrbSmashed)
            it = 2269;

        if (rollLuck(rarity[2]) == 0)
            it = 1988;

        if (rollLuck(rarity[2]) == 0)
            it = 2275;

        if (rollLuck(rarity[2]) == 0)
            it = 2279;

        if (rollLuck(rarity[2]) == 0)
            it = 2277;

        if (rollLuck(rarity[2]) == 0)
            it = 4555;

        if (rollLuck(rarity[2]) == 0)
            it = 4321;

        if (rollLuck(rarity[2]) == 0)
            it = 4323;

        if (rollLuck(rarity[2]) == 0)
            it = 5390;

        if (rollLuck(rarity[2]) == 0)
            it = 4549;

        if (rollLuck(rarity[2]) == 0)
            it = 4561;

        if (rollLuck(rarity[2]) == 0)
            it = 4774;

        if (rollLuck(rarity[2]) == 0)
            it = 5136;

        if (rollLuck(rarity[2]) == 0)
            it = 5305;

        if (rollLuck(rarity[2]) == 0)
            it = 4562;

        if (rollLuck(rarity[2]) == 0)
            it = 4558;

        if (rollLuck(rarity[2]) == 0)
            it = 4559;

        if (rollLuck(rarity[2]) == 0)
            it = 4563;

        if (rollLuck(rarity[2]) == 0)
            it = 4666;

        if (rollLuck(rarity[2]) == 0 && (context.DownedDeerclops || context.DownedSlimeKing || context.DownedBoss1 || context.DownedBoss2 || context.DownedBoss3 || context.DownedQueenBee || context.Hardmode))
        {
            it = 4347;
            if (context.Hardmode)
                it = 4348;
        }

        if (rollLuck(rarity[2]) == 0 && context.DownedBoss1)
            it = 3262;

        if (rollLuck(rarity[2]) == 0 && context.DownedMechBossAny)
            it = 3284;

        if (minimumRarity > 1)
            return;

        if (rollLuck(rarity[1]) == 0)
            it = 5600;

        if (rollLuck(rarity[1]) == 0)
            it = 2267;

        if (rollLuck(rarity[1]) == 0)
            it = 2214;

        if (rollLuck(rarity[1]) == 0)
            it = 2215;

        if (rollLuck(rarity[1]) == 0)
            it = 2216;

        if (rollLuck(rarity[1]) == 0)
            it = 2217;

        if (rollLuck(rarity[1]) == 0)
            it = 3624;

        if (rollLuck(rarity[1]) == 0)
            it = 2273;

        if (rollLuck(rarity[1]) == 0)
            it = 2274;

        if (minimumRarity <= 0)
        {
            if (rollLuck(rarity[0]) == 0)
                it = 2266;

            if (rollLuck(rarity[0]) == 0)
                it = 2281 + rolls.Next(3);

            if (rollLuck(rarity[0]) == 0)
                it = 2258;

            if (rollLuck(rarity[0]) == 0)
                it = 2242;

            if (rollLuck(rarity[0]) == 0)
                it = 2260;

            if (rollLuck(rarity[0]) == 0)
                it = 3637;

            if (rollLuck(rarity[0]) == 0)
                it = 4420;

            if (rollLuck(rarity[0]) == 0)
                it = 3119;

            if (rollLuck(rarity[0]) == 0)
                it = 3118;

            if (rollLuck(rarity[0]) == 0)
                it = 3099;
        }
    }

    /// <summary>Vanilla ItemID -> Terraria3D item registry id for every travel shop roll.</summary>
    public static string ItemName(int itemId) => itemId switch
    {
        0 => string.Empty,
        2260 => "DynastyWood",
        2261 => "RedDynastyShingles",
        2262 => "BlueDynastyShingles",
        3637 => "TeamBlockWhite",
        3642 => "TeamBlockWhitePlatform",
        3621 => "TeamBlockRed",
        3622 => "TeamBlockRedPlatform",
        3634 => "TeamBlockBlue",
        3639 => "TeamBlockBluePlatform",
        3633 => "TeamBlockGreen",
        3638 => "TeamBlockGreenPlatform",
        3635 => "TeamBlockYellow",
        3640 => "TeamBlockYellowPlatform",
        3636 => "TeamBlockPink",
        3641 => "TeamBlockPinkPlatform",
        5680 => "LilacDuskHead",
        5681 => "LilacDuskBody",
        5682 => "LilacDuskLegs",
        4555 => "ChefHat",
        4556 => "ChefShirt",
        4557 => "ChefPants",
        4321 => "GameMasterShirt",
        4322 => "GameMasterPants",
        4323 => "StarPrincessCrown",
        4324 => "StarPrincessDress",
        4365 => "CelestialWand",
        5390 => "LincolnsHood",
        5386 => "LincolnsHoodie",
        5387 => "LincolnsPants",
        4666 => "PrettyPinkRibbon",
        4664 => "PrettyPinkDressSkirt",
        4665 => "PrettyPinkDressPants",
        3309 => "BlackCounterweight",
        3314 => "YellowCounterweight",
        1987 => "AngelHalo",
        2270 => "Gatligator",
        4760 => "BouncingShield",
        2278 => "Kimono",
        2271 => "ArcaneRuneWall",
        2223 => "PulseBow",
        2272 => "WaterGun",
        2276 => "DiamondRing",
        2284 => "CrimsonCloak",
        2285 => "MysteriousCape",
        2286 => "RedCape",
        2287 => "WinterCape",
        4744 => "HunterCloak",
        2296 => "SittingDucksFishingRod",
        3628 => "CompanionCube",
        4091 => "AntiPortalBlock",
        4603 => "BirdieRattle",
        4604 => "ExoticEasternChewToy",
        5297 => "BlueEgg",
        4605 => "BedazzledNectar",
        4550 => "BambooLeaf",
        2268 => "Pho",
        2269 => "Revolver",
        1988 => "Fez",
        2275 => "MagicHat",
        2279 => "GypsyRobe",
        2277 => "Gi",
        4549 => "DemonHorns",
        4561 => "DevilHorns",
        4774 => "PandaEars",
        5136 => "VulkelfEar",
        5305 => "GoblorcEar",
        4562 => "Fedora",
        4558 => "StarHairpin",
        4559 => "HeartHairpin",
        4563 => "UnicornHornHat",
        4347 => "ZapinatorGray",
        4348 => "ZapinatorOrange",
        3262 => "Code1",
        3284 => "Code2",
        5600 => "RollerSkatesBlueMountItem",
        2267 => "PadThai",
        2214 => "BrickLayer",
        2215 => "ExtendoGrip",
        2216 => "PaintSprayer",
        2217 => "PortableCementMixer",
        3624 => "ActuationAccessory",
        2273 => "Katana",
        2274 => "UltrabrightTorch",
        2266 => "Sake",
        2281 => "TigerSkin",
        2282 => "LeopardSkin",
        2283 => "ZebraSkin",
        2258 => "SteampunkCup",
        2242 => "FancyDishes",
        4420 => "LawnFlamingo",
        3119 => "DPSMeter",
        3118 => "LifeformAnalyzer",
        3099 => "Stopwatch",
        5121 => "PaintingWilson",
        5122 => "PaintingWillow",
        5124 => "PaintingWolfgang",
        5123 => "PaintingWendy",
        3596 => "MoonLordPainting",
        2865 => "PaintingCastleMarsberg",
        2866 => "PaintingMartiaLisa",
        2867 => "PaintingTheTruthIsUpThere",
        3055 => "PaintingAcorns",
        3056 => "PaintingColdSnap",
        3057 => "PaintingCursedSaint",
        3058 => "PaintingSnowfellas",
        3059 => "PaintingTheSeason",
        5243 => "MoonmanandCompany",
        5530 => "StickmanVsTerrTerr",
        5633 => "PaintingGermanZenith",
        5636 => "PaintingGermanBeer",
        5225 => "KargohsSummon",
        5229 => "BennyWarhol",
        5232 => "Duality",
        5389 => "HoplitePizza",
        5233 => "ParsecPals",
        5241 => "DoNotEattheVileMushroom",
        5244 => "SunshineofIsrapony",
        5487 => "HeroesFromAnotherWorld",
        5242 => "YuumaTheBlueTiger",
        5531 => "CozyWindow",
        5735 => "PalworldPalMetalArmorBody",
        5736 => "PalworldPalMetalArmorLegs",
        5667 => "PalworldDigtoise",
        5663 => "PalworldMinionCattiva",
        5664 => "PalworldMinionFoxsparks",
        5665 => "PalworldPetChillet",
        5666 => "PalworldPetChilletIgnis",
        6174 => "PalworldTrustyDigtoise",
        6148 => "PalworldMinionTrustyCattiva",
        6149 => "PalworldMinionTrustyFoxsparks",
        6150 => "PalworldMountTrustyChillet",
        6151 => "PalworldMountTrustyChilletIgnis",
        _ => string.Empty,
    };
}
