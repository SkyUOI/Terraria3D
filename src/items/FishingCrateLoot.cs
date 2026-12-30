using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.5.8 <c>Player.OpenFishingCrate</c> loot rolls for all 26
/// fishing crates. Item IDs and roll order are ported directly from the
/// decompiled 1.4.5.8 source. Normal world assumptions match this project:
/// Main.remixWorld and WorldGen.Skyblock.lowTiles evaluate false.
/// </summary>
public static class FishingCrateLoot
{
    public delegate int RollNext(int minValue, int maxValue);

    private static readonly Dictionary<string, int> CrateVanillaIds = new(StringComparer.Ordinal)
    {
        ["WoodenCrate"] = 2334,
        ["IronCrate"] = 2335,
        ["GoldenCrate"] = 2336,
        ["CorruptFishingCrate"] = 3203,
        ["CrimsonFishingCrate"] = 3204,
        ["DungeonFishingCrate"] = 3205,
        ["FloatingIslandFishingCrate"] = 3206,
        ["HallowedFishingCrate"] = 3207,
        ["JungleFishingCrate"] = 3208,
        ["WoodenCrateHard"] = 3979,
        ["IronCrateHard"] = 3980,
        ["GoldenCrateHard"] = 3981,
        ["CorruptFishingCrateHard"] = 3982,
        ["CrimsonFishingCrateHard"] = 3983,
        ["DungeonFishingCrateHard"] = 3984,
        ["FloatingIslandFishingCrateHard"] = 3985,
        ["HallowedFishingCrateHard"] = 3986,
        ["JungleFishingCrateHard"] = 3987,
        ["FrozenCrate"] = 4405,
        ["FrozenCrateHard"] = 4406,
        ["OasisCrate"] = 4407,
        ["OasisCrateHard"] = 4408,
        ["LavaCrate"] = 4877,
        ["LavaCrateHard"] = 4878,
        ["OceanCrate"] = 5002,
        ["OceanCrateHard"] = 5003,
    };

    private static readonly HashSet<int> HardmodeCrateIds = new()
    {
        3979, 3980, 3981, 3982, 3983, 3984, 3985, 3986, 3987, 4406, 4408, 4878, 5003
    };

    public static IReadOnlyCollection<string> CrateItemIds => CrateVanillaIds.Keys;

    public static bool IsFishingCrate(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && CrateVanillaIds.ContainsKey(itemId);

    public static bool IsHardmodeCrate(string? itemId) =>
        itemId != null && CrateVanillaIds.TryGetValue(itemId, out int id) && HardmodeCrateIds.Contains(id);

    public static int VanillaIdFor(string? itemId) =>
        itemId != null && CrateVanillaIds.TryGetValue(itemId, out int id) ? id : 0;

    private static bool IsHardmodeCrateId(int id) => HardmodeCrateIds.Contains(id);

    public static List<(string ItemId, int Amount)> Open(string crateItemId, RollNext? next = null)
    {
        if (!CrateVanillaIds.TryGetValue(crateItemId, out int crateId))
            return new List<(string ItemId, int Amount)>();
        return Open(crateId, next ?? DefaultNext);
    }

    public static int DefaultNext(int minValue, int maxValue) =>
        maxValue <= minValue ? minValue : Random.Shared.Next(minValue, maxValue);

    /// <summary>Compact RPC payload for host-authoritative crate loot (Item:Amount pairs).</summary>
    public static string EncodeDrops(IReadOnlyList<(string ItemId, int Amount)> drops)
    {
        if (drops.Count == 0) return string.Empty;
        var parts = new string[drops.Count];
        for (int i = 0; i < drops.Count; i++)
            parts[i] = drops[i].ItemId + ":" + drops[i].Amount.ToString();
        return string.Join(";", parts);
    }

    public static List<(string ItemId, int Amount)> DecodeDrops(string payload)
    {
        var result = new List<(string ItemId, int Amount)>();
        if (string.IsNullOrWhiteSpace(payload)) return result;
        foreach (string entry in payload.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int sep = entry.LastIndexOf(':');
            if (sep <= 0 || sep >= entry.Length - 1) continue;
            string itemId = entry[..sep];
            if (!int.TryParse(entry[(sep + 1)..], out int amount) || amount <= 0) continue;
            result.Add((itemId, amount));
        }
        return result;
    }

    public static List<(string ItemId, int Amount)> Open(int crateItemID, RollNext next)
    {
        var drops = new List<(string ItemId, int Amount)>();

        int Next(int maxValue) => next(0, maxValue);
        int NextRange(int minValue, int maxValue) => next(minValue, maxValue);
        void Drop(int vanillaItemId, int stack = 1)
        {
            if (stack <= 0) return;
            string itemId = ItemName(vanillaItemId);
            if (string.IsNullOrEmpty(itemId)) return;
            drops.Add((itemId, stack));
        }
        short Pick(short[] values) => values[Next(values.Length)];


        bool flag = IsHardmodeCrateId(crateItemID);
        switch (crateItemID)
        {
            case 2334:
            case 3979:
                {
                    bool flag3 = true;
                    while (flag3)
                    {
                        if (flag && flag3 && Next(200) == 0)
                        {
                            Drop(3064);
                            flag3 = false;
                        }

                        if (flag3 && Next(40) == 0)
                        {
                            Drop(3200);
                            flag3 = false;
                        }

                        if (flag3 && Next(40) == 0)
                        {
                            Drop(3201);
                            flag3 = false;
                        }

                        if (flag && flag3 && Next(25) == 0)
                        {
                            Drop(2424);
                            flag3 = false;
                        }

                        if (Next(20) == 0)
                        {
                            int num4 = Next(6);
                            switch (num4)
                            {
                                case 0:
                                    num4 = 285;
                                    break;
                                case 1:
                                    num4 = 953;
                                    break;
                                case 2:
                                    num4 = 4341;
                                    break;
                                case 3:
                                    num4 = 3068;
                                    break;
                                case 4:
                                    num4 = 3084;
                                    break;
                                case 5:
                                    num4 = 6165;
                                    break;
                            }

                            Drop(num4);
                            flag3 = false;
                        }

                        if (!flag && flag3 && Next(50) == 0)
                        {
                            Drop(997);
                            flag3 = false;
                        }

                        if (Next(7) == 0)
                        {
                            int item4;
                            int stack7;
                            if (Next(3) == 0)
                            {
                                item4 = 73;
                                stack7 = NextRange(1, 6);
                            }
                            else
                            {
                                item4 = 72;
                                stack7 = NextRange(20, 91);
                            }

                            Drop(item4, stack7);
                            flag3 = false;
                        }

                        if (Next(7) == 0)
                        {
                            int num5 = Next(4);
                            switch (num5)
                            {
                                case 0:
                                    num5 = 12;
                                    break;
                                case 1:
                                    num5 = 699;
                                    break;
                                case 2:
                                    num5 = 11;
                                    break;
                                case 3:
                                    num5 = 700;
                                    break;
                            }

                            if (Next(2) == 0 && flag)
                            {
                                num5 = Next(2);
                                switch (num5)
                                {
                                    case 0:
                                        num5 = 364;
                                        break;
                                    case 1:
                                        num5 = 1104;
                                        break;
                                }
                            }

                            int stack8 = NextRange(4, 16);
                            Drop(num5, stack8);
                            flag3 = false;
                        }
                        else if (Next(8) == 0)
                        {
                            int num6 = Next(4);
                            switch (num6)
                            {
                                case 0:
                                    num6 = 20;
                                    break;
                                case 1:
                                    num6 = 703;
                                    break;
                                case 2:
                                    num6 = 22;
                                    break;
                                case 3:
                                    num6 = 704;
                                    break;
                                case 4:
                                    num6 = 21;
                                    break;
                                case 5:
                                    num6 = 705;
                                    break;
                                case 6:
                                    num6 = 19;
                                    break;
                                case 7:
                                    num6 = 706;
                                    break;
                            }

                            int stack9 = NextRange(2, 6);
                            if (Next(2) == 0 && flag)
                            {
                                num6 = Next(2);
                                switch (num6)
                                {
                                    case 0:
                                        num6 = 381;
                                        break;
                                    case 1:
                                        num6 = 1184;
                                        break;
                                    case 2:
                                        num6 = 382;
                                        break;
                                    case 3:
                                        num6 = 1191;
                                        break;
                                    case 4:
                                        num6 = 391;
                                        break;
                                    case 5:
                                        num6 = 1198;
                                        break;
                                }

                                stack9 = NextRange(2, 4);
                            }

                            Drop(num6, stack9);
                            flag3 = false;
                        }

                        if (Next(7) == 0)
                        {
                            int num7 = Next(10);
                            switch (num7)
                            {
                                case 0:
                                    num7 = 288;
                                    break;
                                case 1:
                                    num7 = 290;
                                    break;
                                case 2:
                                    num7 = 292;
                                    break;
                                case 3:
                                    num7 = 299;
                                    break;
                                case 4:
                                    num7 = 298;
                                    break;
                                case 5:
                                    num7 = 304;
                                    break;
                                case 6:
                                    num7 = 291;
                                    break;
                                case 7:
                                    num7 = 2322;
                                    break;
                                case 8:
                                    num7 = 2323;
                                    break;
                                case 9:
                                    num7 = 2329;
                                    break;
                            }

                            int stack10 = NextRange(1, 4);
                            Drop(num7, stack10);
                            flag3 = false;
                        }
                    }

                    if (Next(3) == 0)
                    {
                        int num8 = Next(2);
                        switch (num8)
                        {
                            case 0:
                                num8 = 28;
                                break;
                            case 1:
                                num8 = 110;
                                break;
                        }

                        int stack11 = NextRange(5, 16);
                        Drop(num8, stack11);
                    }

                    if (Next(3) == 0)
                    {
                        int item5 = ((Next(3) != 0) ? 2674 : 2675);
                        int stack12 = NextRange(1, 5);
                        Drop(item5, stack12);
                    }

                    return drops;
                }
            case 2335:
            case 3980:
                {
                    bool flag4 = true;
                    while (flag4)
                    {
                        if (flag && flag4 && Next(60) == 0)
                        {
                            Drop(3064);
                            flag4 = false;
                        }

                        if (flag4 && Next(25) == 0)
                        {
                            Drop(2501);
                            flag4 = false;
                        }

                        if (flag4 && Next(20) == 0)
                        {
                            Drop(2587);
                            flag4 = false;
                        }

                        if (flag4 && Next(15) == 0)
                        {
                            Drop(2608);
                            flag4 = false;
                        }

                        if (flag4 && Next(20) == 0)
                        {
                            Drop(3200);
                            flag4 = false;
                        }

                        if (flag4 && Next(20) == 0)
                        {
                            Drop(3201);
                            flag4 = false;
                        }

                        if (Next(4) == 0)
                        {
                            int item6 = 73;
                            int stack13 = NextRange(5, 11);
                            Drop(item6, stack13);
                            flag4 = false;
                        }

                        if (Next(6) == 0)
                        {
                            int num9 = Next(6);
                            switch (num9)
                            {
                                case 0:
                                    num9 = 12;
                                    break;
                                case 1:
                                    num9 = 699;
                                    break;
                                case 2:
                                    num9 = 11;
                                    break;
                                case 3:
                                    num9 = 700;
                                    break;
                                case 4:
                                    num9 = 14;
                                    break;
                                case 5:
                                    num9 = 701;
                                    break;
                            }

                            if (Next(2) == 0 && flag)
                            {
                                num9 = Next(4);
                                switch (num9)
                                {
                                    case 0:
                                        num9 = 364;
                                        break;
                                    case 1:
                                        num9 = 1104;
                                        break;
                                    case 2:
                                        num9 = 365;
                                        break;
                                    case 3:
                                        num9 = 1105;
                                        break;
                                }
                            }

                            int stack14 = NextRange(12, 22);
                            Drop(num9, stack14);
                            flag4 = false;
                        }
                        else if (Next(4) == 0)
                        {
                            int num10 = Next(6);
                            switch (num10)
                            {
                                case 0:
                                    num10 = 20;
                                    break;
                                case 1:
                                    num10 = 703;
                                    break;
                                case 2:
                                    num10 = 22;
                                    break;
                                case 3:
                                    num10 = 704;
                                    break;
                                case 4:
                                    num10 = 21;
                                    break;
                                case 5:
                                    num10 = 705;
                                    break;
                            }

                            int num11 = NextRange(4, 8);
                            if (Next(3) != 0 && flag)
                            {
                                num10 = Next(4);
                                switch (num10)
                                {
                                    case 0:
                                        num10 = 381;
                                        break;
                                    case 1:
                                        num10 = 1184;
                                        break;
                                    case 2:
                                        num10 = 382;
                                        break;
                                    case 3:
                                        num10 = 1191;
                                        break;
                                }

                                num11 -= Next(2);
                            }

                            Drop(num10, num11);
                            flag4 = false;
                        }

                        if (Next(4) == 0)
                        {
                            int num12 = Next(8);
                            switch (num12)
                            {
                                case 0:
                                    num12 = 288;
                                    break;
                                case 1:
                                    num12 = 296;
                                    break;
                                case 2:
                                    num12 = 304;
                                    break;
                                case 3:
                                    num12 = 305;
                                    break;
                                case 4:
                                    num12 = 2322;
                                    break;
                                case 5:
                                    num12 = 2323;
                                    break;
                                case 6:
                                    num12 = 2324;
                                    break;
                                case 7:
                                    num12 = 2327;
                                    break;
                            }

                            int stack15 = NextRange(2, 5);
                            Drop(num12, stack15);
                            flag4 = false;
                        }
                    }

                    if (Next(2) == 0)
                    {
                        int item7 = NextRange(188, 190);
                        int stack16 = NextRange(5, 16);
                        Drop(item7, stack16);
                    }

                    if (Next(2) == 0)
                    {
                        int item8 = ((Next(3) != 0) ? 2675 : 2676);
                        int stack17 = NextRange(2, 5);
                        Drop(item8, stack17);
                    }

                    return drops;
                }
            case 2336:
            case 3981:
                {
                    bool flag2 = true;
                    while (flag2)
                    {
                        if (flag && flag2 && Next(20) == 0)
                        {
                            Drop(3064);
                            flag2 = false;
                        }

                        if (flag2 && Next(8) == 0)
                        {
                            Drop(29);
                            flag2 = false;
                        }

                        if (flag2 && Next(10) == 0)
                        {
                            Drop(2491);
                            flag2 = false;
                        }

                        if (Next(3) == 0)
                        {
                            int item = 73;
                            int stack = NextRange(8, 21);
                            Drop(item, stack);
                            flag2 = false;
                        }

                        if (Next(5) == 0)
                        {
                            int num = Next(4);
                            switch (num)
                            {
                                case 0:
                                    num = 14;
                                    break;
                                case 1:
                                    num = 701;
                                    break;
                                case 2:
                                    num = 13;
                                    break;
                                case 3:
                                    num = 702;
                                    break;
                            }

                            if (Next(2) == 0 && flag)
                            {
                                num = Next(4);
                                switch (num)
                                {
                                    case 0:
                                        num = 365;
                                        break;
                                    case 1:
                                        num = 1105;
                                        break;
                                    case 2:
                                        num = 366;
                                        break;
                                    case 3:
                                        num = 1106;
                                        break;
                                }
                            }

                            int stack2 = NextRange(25, 35);
                            Drop(num, stack2);
                            flag2 = false;
                        }
                        else
                        {
                            if (Next(3) != 0)
                                continue;

                            int num2 = Next(4);
                            switch (num2)
                            {
                                case 0:
                                    num2 = 21;
                                    break;
                                case 1:
                                    num2 = 19;
                                    break;
                                case 2:
                                    num2 = 705;
                                    break;
                                case 3:
                                    num2 = 706;
                                    break;
                            }

                            if (Next(3) != 0 && flag)
                            {
                                num2 = Next(4);
                                switch (num2)
                                {
                                    case 0:
                                        num2 = 382;
                                        break;
                                    case 1:
                                        num2 = 391;
                                        break;
                                    case 2:
                                        num2 = 1191;
                                        break;
                                    case 3:
                                        num2 = 1198;
                                        break;
                                }
                            }

                            int stack3 = NextRange(8, 12);
                            Drop(num2, stack3);
                            flag2 = false;
                        }
                    }

                    if (Next(3) == 0)
                    {
                        int num3 = Next(5);
                        switch (num3)
                        {
                            case 0:
                                num3 = 288;
                                break;
                            case 1:
                                num3 = 296;
                                break;
                            case 2:
                                num3 = 305;
                                break;
                            case 3:
                                num3 = 2322;
                                break;
                            case 4:
                                num3 = 2323;
                                break;
                        }

                        int stack4 = NextRange(2, 6);
                        Drop(num3, stack4);
                    }

                    if (Next(2) == 0)
                    {
                        int item2 = NextRange(188, 190);
                        int stack5 = NextRange(5, 21);
                        Drop(item2, stack5);
                    }

                    if (Next(3) != 0)
                    {
                        int item3 = 2676;
                        int stack6 = NextRange(3, 8);
                        Drop(item3, stack6);
                    }

                    if (Next(30) == 0 && !flag)
                        Drop(989);

                    if (Next(15) == 0 && flag)
                        Drop(989);

                    return drops;
                }
        }

        int maxValue = 1;
        bool flag5 = true;
        while (flag5)
        {
            if ((crateItemID == 5002 || crateItemID == 5003) && flag5 && Next(maxValue) == 0)
            {
                int num13 = Next(4);
                if (Next(10) == 0)
                {
                    num13 = 863;
                }
                else
                {
                    switch (num13)
                    {
                        case 0:
                            num13 = 186;
                            break;
                        case 1:
                            num13 = 4404;
                            break;
                        case 2:
                            num13 = 277;
                            break;
                        default:
                            num13 = 187;
                            break;
                    }
                }

                Drop(num13);
                flag5 = false;
            }

            if ((crateItemID == 3203 || crateItemID == 3982) && flag5 && Next(maxValue) == 0)
            {
                int item9;
                switch (Next(5))
                {
                    case 0:
                        item9 = 162;
                        break;
                    case 1:
                        item9 = 111;
                        break;
                    case 2:
                        item9 = 96;
                        break;
                    case 3:
                        item9 = 115;
                        break;
                    default:
                        item9 = 64;
                        break;
                }

                Drop(item9);
                flag5 = false;
            }

            if ((crateItemID == 3204 || crateItemID == 3983) && flag5 && Next(maxValue) == 0)
            {
                int item10;
                switch (Next(5))
                {
                    case 0:
                        item10 = 800;
                        break;
                    case 1:
                        item10 = 802;
                        break;
                    case 2:
                        item10 = 1256;
                        break;
                    case 3:
                        item10 = 1290;
                        break;
                    default:
                        item10 = 3062;
                        break;
                }

                Drop(item10);
                flag5 = false;
            }

            if ((crateItemID == 3205 || crateItemID == 3984) && flag5 && Next(maxValue) == 0)
            {
                int item11 = 3085;
                Drop(item11);
                flag5 = false;
                if (Next(2) == 0)
                    Drop(149, NextRange(5, 16));

                if (Next(2) == 0)
                {
                    int item12;
                    switch (Next(3))
                    {
                        case 0:
                            item12 = 134;
                            break;
                        case 1:
                            item12 = 137;
                            break;
                        default:
                            item12 = 139;
                            break;
                    }

                    int stack18 = NextRange(25, 51);
                    Drop(item12, stack18);
                }
            }

            if ((crateItemID == 3206 || crateItemID == 3985) && flag5 && Next(maxValue) == 0)
            {
                int item13;
                switch (Next(4))
                {
                    case 0:
                        item13 = 158;
                        break;
                    case 1:
                        item13 = 65;
                        break;
                    case 2:
                        item13 = 159;
                        break;
                    default:
                        item13 = 2219;
                        break;
                }

                Drop(item13);
                flag5 = false;
            }

            if ((crateItemID == 3208 || crateItemID == 3987) && flag5 && Next(maxValue) == 0)
            {
                if (Next(20) == 0)
                {
                    int num14 = Next(5);
                    num14 = 3017;
                    Drop(num14);
                    flag5 = false;
                }
                else
                {
                    int item14;
                    switch (Next(5))
                    {
                        case 0:
                            item14 = 212;
                            break;
                        case 1:
                            item14 = 964;
                            break;
                        case 2:
                            item14 = 211;
                            break;
                        case 3:
                            item14 = 213;
                            break;
                        default:
                            item14 = 2292;
                            break;
                    }

                    Drop(item14);
                    flag5 = false;
                }
            }

            if ((crateItemID == 4405 || crateItemID == 4406) && flag5 && Next(maxValue) == 0)
            {
                short num15 = Pick(new short[7] {
                    670,
                    724,
                    950,
                    1319,
                    987,
                    1579,
                    6153
                });

                Drop(num15);
                flag5 = false;
            }

            if (crateItemID == 4407 || crateItemID == 4408)
            {
                if (flag5 && Next(maxValue) == 0)
                {
                    int item15;
                    switch (Next(8))
                    {
                        case 0:
                            item15 = 4056;
                            break;
                        case 1:
                            item15 = 4442;
                            break;
                        case 2:
                            item15 = 4055;
                            break;
                        case 3:
                            item15 = 4061;
                            break;
                        case 4:
                            item15 = 4062;
                            break;
                        case 5:
                            item15 = 4276;
                            break;
                        case 6:
                            item15 = 4262;
                            break;
                        default:
                            item15 = 4263;
                            break;
                    }

                    Drop(item15);
                    flag5 = false;
                }

                if (Next(4) == 0)
                {
                    int item16 = 4423;
                    int stack19 = NextRange(4, 7);
                    Drop(item16, stack19);
                    flag5 = false;
                }

                if (Next(2) == 0)
                {
                    int item17 = 3380;
                    int stack20 = NextRange(10, 17);
                    Drop(item17, stack20);
                    flag5 = false;
                }

                if (Next(35) == 0)
                {
                    Drop(857);
                    flag5 = false;
                }
            }

            if (crateItemID == 4877 || crateItemID == 4878)
            {
                if (flag5 && Next(maxValue) == 0)
                {
                    if (Next(20) == 0)
                    {
                        int num16 = Next(5);
                        num16 = 906;
                        Drop(num16);
                        flag5 = false;
                    }
                    else
                    {
                        int item18;
                        switch (Next(5))
                        {
                            case 0:
                                item18 = 4822;
                                break;
                            case 1:
                                item18 = 4828;
                                break;
                            case 2:
                                item18 = 4880;
                                break;
                            case 3:
                                item18 = 4881;
                                break;
                            default:
                                item18 = 4868;
                                break;
                        }

                        Drop(item18);
                        flag5 = false;
                    }

                    if (Next(4) == 0)
                    {
                        int item19 = 4858;
                        int stack21 = 2;
                        Drop(item19, stack21);
                        flag5 = false;
                    }
                }

                Drop(4879);
                flag5 = false;
                if (Next(3) == 0)
                {
                    int item20 = 4824;
                    int stack22 = NextRange(7, 11);
                    Drop(item20, stack22);
                    flag5 = false;
                }

                if (Next(2) == 0)
                {
                    int num17 = Next(5);
                    switch (num17)
                    {
                        case 0:
                            num17 = 4902;
                            break;
                        case 1:
                            num17 = 4903;
                            break;
                        case 2:
                            num17 = 4904;
                            break;
                        case 3:
                            num17 = 4905;
                            break;
                        case 4:
                            num17 = 4906;
                            break;
                    }

                    Drop(num17);
                    flag5 = false;
                }
            }

            if (Next(4) == 0)
            {
                int item21 = 73;
                int stack23 = NextRange(5, 13);
                Drop(item21, stack23);
                flag5 = false;
            }

            if (Next(7) == 0)
            {
                int num18 = Next(8);
                switch (num18)
                {
                    case 0:
                        num18 = 12;
                        break;
                    case 1:
                        num18 = 699;
                        break;
                    case 2:
                        num18 = 11;
                        break;
                    case 3:
                        num18 = 700;
                        break;
                    case 4:
                        num18 = 14;
                        break;
                    case 5:
                        num18 = 701;
                        break;
                    case 6:
                        num18 = 13;
                        break;
                    case 7:
                        num18 = 702;
                        break;
                }

                if (crateItemID == 4877 || crateItemID == 4878)
                    num18 = 174;

                if (Next(2) == 0 && flag)
                {
                    num18 = Next(6);
                    switch (num18)
                    {
                        case 0:
                            num18 = 364;
                            break;
                        case 1:
                            num18 = 1104;
                            break;
                        case 2:
                            num18 = 365;
                            break;
                        case 3:
                            num18 = 1105;
                            break;
                        case 4:
                            num18 = 366;
                            break;
                        case 5:
                            num18 = 1106;
                            break;
                    }
                }

                int stack24 = NextRange(20, 36);
                Drop(num18, stack24);
                flag5 = false;
            }

            if (Next(4) != 0)
                continue;

            int num19 = Next(6);
            switch (num19)
            {
                case 0:
                    num19 = 22;
                    break;
                case 1:
                    num19 = 21;
                    break;
                case 2:
                    num19 = 19;
                    break;
                case 3:
                    num19 = 704;
                    break;
                case 4:
                    num19 = 705;
                    break;
                case 5:
                    num19 = 706;
                    break;
            }

            int num20 = NextRange(6, 17);
            if (crateItemID == 4877 || crateItemID == 4878)
                num19 = 175;

            if (Next(3) != 0 && flag)
            {
                num19 = Next(6);
                switch (num19)
                {
                    case 0:
                        num19 = 381;
                        break;
                    case 1:
                        num19 = 382;
                        break;
                    case 2:
                        num19 = 391;
                        break;
                    case 3:
                        num19 = 1184;
                        break;
                    case 4:
                        num19 = 1191;
                        break;
                    case 5:
                        num19 = 1198;
                        break;
                }

                num20 -= Next(2);
            }

            Drop(num19, num20);
            flag5 = false;
        }

        if (Next(4) == 0)
        {
            int num21 = Next(6);
            switch (num21)
            {
                case 0:
                    num21 = 288;
                    break;
                case 1:
                    num21 = 296;
                    break;
                case 2:
                    num21 = 304;
                    break;
                case 3:
                    num21 = 305;
                    break;
                case 4:
                    num21 = 2322;
                    break;
                case 5:
                    num21 = 2323;
                    break;
            }

            int stack25 = NextRange(2, 5);
            Drop(num21, stack25);
            flag5 = false;
        }

        if (Next(2) == 0)
        {
            int item22 = NextRange(188, 190);
            int stack26 = NextRange(5, 18);
            Drop(item22, stack26);
        }

        if (Next(2) == 0)
        {
            int item23 = ((Next(2) != 0) ? 2675 : 2676);
            int stack27 = NextRange(2, 7);
            Drop(item23, stack27);
        }

        if (crateItemID == 5002 || crateItemID == 5003)
        {
            if (Next(5) == 0)
            {
                int item24 = 5527;
                Drop(item24);
            }

            if (Next(3) == 0)
            {
                int item25 = 4090;
                int stack28 = NextRange(20, 51);
                Drop(item25, stack28);
            }

            if (Next(10) == 0)
            {
                int item26 = 4460;
                Drop(item26);
            }

            if (Next(10) == 0)
            {
                int item27 = 4425;
                Drop(item27);
            }
        }

        if ((crateItemID == 3205 || crateItemID == 3984) && Next(2) == 0)
        {
            int num22 = Next(25);
            switch (num22)
            {
                case 0:
                    num22 = 1438;
                    break;
                case 1:
                    num22 = 1375;
                    break;
                case 2:
                    num22 = 1573;
                    break;
                case 3:
                    num22 = 1420;
                    break;
                case 4:
                    num22 = 1435;
                    break;
                case 5:
                    num22 = 1434;
                    break;
                case 6:
                    num22 = 1421;
                    break;
                case 7:
                    num22 = 5234;
                    break;
                case 8:
                    num22 = 1374;
                    break;
                case 9:
                    num22 = 1425;
                    break;
                case 10:
                    num22 = 1372;
                    break;
                case 11:
                    num22 = 1441;
                    break;
                case 12:
                    num22 = 1373;
                    break;
                case 13:
                    num22 = 1433;
                    break;
                case 14:
                    num22 = 1436;
                    break;
                case 15:
                    num22 = 1426;
                    break;
                case 16:
                    num22 = 1424;
                    break;
                case 17:
                    num22 = 1419;
                    break;
                case 18:
                    num22 = 2995;
                    break;
                case 19:
                    num22 = 1422;
                    break;
                case 20:
                    num22 = 1439;
                    break;
                case 21:
                    num22 = 1502;
                    break;
                case 22:
                    num22 = 1423;
                    break;
                case 23:
                    num22 = 1437;
                    break;
                case 24:
                    num22 = 1500;
                    break;
            }

            Drop(num22);
        }

        if (crateItemID == 3208 || crateItemID == 3987)
        {
            if (Next(3) == 0)
            {
                int item28 = 4564;
                int stack29 = NextRange(20, 51);
                Drop(item28, stack29);
            }

            if (Next(20) == 0)
            {
                int item29 = 753;
                Drop(item29);
            }
        }

        if ((crateItemID == 4405 || crateItemID == 4406) && Next(20) == 0)
        {
            int item30 = 669;
            Drop(item30);
        }

        if ((crateItemID == 4407 || crateItemID == 4408) && Next(2) == 0)
        {
            int num23 = Next(14);
            switch (num23)
            {
                case 0:
                    num23 = 4639;
                    break;
                case 1:
                    num23 = 4627;
                    break;
                case 2:
                    num23 = 4628;
                    break;
                case 3:
                    num23 = 4632;
                    break;
                case 4:
                    num23 = 4630;
                    break;
                case 5:
                    num23 = 4638;
                    break;
                case 6:
                    num23 = 4629;
                    break;
                case 7:
                    num23 = 4633;
                    break;
                case 8:
                    num23 = 4634;
                    break;
                case 9:
                    num23 = 4635;
                    break;
                case 10:
                    num23 = 4636;
                    break;
                case 11:
                    num23 = 4637;
                    break;
                case 12:
                    num23 = 4631;
                    break;
                case 13:
                    num23 = 4626;
                    break;
            }

            Drop(num23);
        }

        if (crateItemID == 3206 || crateItemID == 3985)
        {
            if (Next(2) == 0)
            {
                int num24 = Next(6);
                switch (num24)
                {
                    case 0:
                        num24 = 5226;
                        break;
                    case 1:
                        num24 = 5254;
                        break;
                    case 2:
                        num24 = 5238;
                        break;
                    case 3:
                        num24 = 5258;
                        break;
                    case 4:
                        num24 = 5255;
                        break;
                    case 5:
                        num24 = 5388;
                        break;
                }

                Drop(num24);
            }

            if (Next(2) == 0)
            {
                int item31 = 751;
                int stack30 = NextRange(50, 101);
                Drop(item31, stack30);
            }

            if (Next(40) == 0)
            {
                int item32 = 4978;
                Drop(item32);
            }

        }

        if (crateItemID == 4877 || crateItemID == 4878)
        {
            if (Next(2) == 0)
            {
                int num25 = Next(12);
                switch (num25)
                {
                    case 0:
                        num25 = 1497;
                        break;
                    case 1:
                        num25 = 1475;
                        break;
                    case 2:
                        num25 = 1479;
                        break;
                    case 3:
                        num25 = 1542;
                        break;
                    case 4:
                        num25 = 1476;
                        break;
                    case 5:
                        num25 = 1538;
                        break;
                    case 6:
                        num25 = 1501;
                        break;
                    case 7:
                        num25 = 1478;
                        break;
                    case 8:
                        num25 = 1539;
                        break;
                    case 9:
                        num25 = 1540;
                        break;
                    case 10:
                        num25 = 1499;
                        break;
                    case 11:
                        num25 = 1541;
                        break;
                }

                Drop(num25);
            }

            if (Next(20) == 0)
            {
                int item34 = 221;
                Drop(item34);
            }

            if (Next(20) == 0)
            {
                int item35 = 4443;
                Drop(item35);
            }

            if (Next(20) == 0)
            {
                int item36 = 4737;
                Drop(item36);
            }

            if (Next(20) == 0)
            {
                int item37 = 4551;
                Drop(item37);
            }
        }

        if (!flag || (crateItemID != 3982 && crateItemID != 3986 && crateItemID != 3983))
            return drops;

        if (Next(2) == 0)
        {
            int item38 = 521;
            if (crateItemID == 3986)
                item38 = 520;

            int stack31 = NextRange(2, 6);
            Drop(item38, stack31);
        }

        if (Next(2) == 0)
        {
            int item39 = 522;
            int stack32 = NextRange(2, 6);
            switch (crateItemID)
            {
                case 3983:
                    item39 = 1332;
                    break;
                case 3986:
                    item39 = 502;
                    stack32 = NextRange(4, 11);
                    break;
            }

            Drop(item39, stack32);
        }
        return drops;
    }

    private static string ItemName(int vanillaItemId) => vanillaItemId switch
    {
        1 => "IronPickaxe",
        2 => "DirtBlock",
        3 => "StoneBlock",
        4 => "IronBroadsword",
        5 => "Mushroom",
        6 => "IronShortsword",
        8 => "Torch",
        9 => "Wood",
        10 => "IronAxe",
        11 => "IronOre",
        12 => "CopperOre",
        13 => "GoldOre",
        14 => "SilverOre",
        19 => "GoldBar",
        20 => "CopperBar",
        21 => "SilverBar",
        22 => "IronBar",
        28 => "LesserHealingPotion",
        29 => "LifeCrystal",
        64 => "Vilethorn",
        65 => "Starfury",
        72 => "SilverCoin",
        73 => "GoldCoin",
        96 => "Musket",
        110 => "LesserManaPotion",
        111 => "BandofStarpower",
        115 => "ShadowOrb",
        134 => "BlueBrick",
        137 => "GreenBrick",
        139 => "PinkBrick",
        149 => "Book",
        158 => "LuckyHorseshoe",
        159 => "ShinyRedBalloon",
        162 => "BallOHurt",
        174 => "Hellstone",
        175 => "HellstoneBar",
        186 => "BreathingReed",
        187 => "Flipper",
        188 => "HealingPotion",
        189 => "ManaPotion",
        211 => "FeralClaws",
        212 => "AnkletoftheWind",
        213 => "StaffofRegrowth",
        221 => "Hellforge",
        277 => "Trident",
        285 => "Aglet",
        288 => "ObsidianSkinPotion",
        290 => "SwiftnessPotion",
        291 => "GillsPotion",
        292 => "IronskinPotion",
        296 => "SpelunkerPotion",
        298 => "ShinePotion",
        299 => "NightOwlPotion",
        304 => "HunterPotion",
        305 => "GravitationPotion",
        364 => "CobaltOre",
        365 => "MythrilOre",
        366 => "AdamantiteOre",
        381 => "CobaltBar",
        382 => "MythrilBar",
        391 => "AdamantiteBar",
        502 => "CrystalShard",
        520 => "SoulofLight",
        521 => "SoulofNight",
        522 => "CursedFlame",
        669 => "Fish",
        670 => "IceBoomerang",
        699 => "TinOre",
        700 => "LeadOre",
        701 => "TungstenOre",
        702 => "PlatinumOre",
        703 => "TinBar",
        704 => "LeadBar",
        705 => "TungstenBar",
        706 => "PlatinumBar",
        724 => "IceBlade",
        751 => "Cloud",
        753 => "Seaweed",
        800 => "TheUndertaker",
        802 => "TheRottedFork",
        857 => "SandstorminaBottle",
        863 => "WaterWalkingBoots",
        906 => "LavaCharm",
        950 => "IceSkates",
        953 => "ClimbingClaws",
        964 => "Boomstick",
        987 => "BlizzardinaBottle",
        989 => "EnchantedSword",
        997 => "Extractinator",
        1104 => "PalladiumOre",
        1105 => "OrichalcumOre",
        1106 => "TitaniumOre",
        1184 => "PalladiumBar",
        1191 => "OrichalcumBar",
        1198 => "TitaniumBar",
        1256 => "CrimsonRod",
        1290 => "PanicNecklace",
        1319 => "SnowballCannon",
        1332 => "Ichor",
        1372 => "BloodMoonRising",
        1373 => "TheHangedMan",
        1374 => "GloryoftheFire",
        1375 => "BoneWarp",
        1419 => "SkellingtonJSkellingsworth",
        1420 => "TheCursedMan",
        1421 => "TheEyeSeestheEnd",
        1422 => "SomethingEvilisWatchingYou",
        1423 => "TheTwinsHaveAwoken",
        1424 => "TheScreamer",
        1425 => "GoblinsPlayingPoker",
        1426 => "Dryadisque",
        1433 => "Impact",
        1434 => "PoweredbyBirds",
        1435 => "TheDestroyer",
        1436 => "ThePersistencyofEyes",
        1437 => "UnicornCrossingtheHallows",
        1438 => "GreatWave",
        1439 => "StarryNight",
        1441 => "TheGuardiansGaze",
        1475 => "Darkness",
        1476 => "DarkSoulReaper",
        1478 => "TrappedGhost",
        1479 => "DemonsEye",
        1497 => "HandEarth",
        1499 => "Skelehead",
        1500 => "FacingtheCerebralMastermind",
        1501 => "LakeofFire",
        1502 => "TrioSuperHeroes",
        1538 => "ImpFace",
        1539 => "OminousPresence",
        1540 => "ShiningMoon",
        1541 => "LivingGore",
        1542 => "FlowingMagma",
        1573 => "TheCreationoftheGuide",
        1579 => "FlurryBoots",
        2219 => "CelestialMagnet",
        2292 => "FiberglassFishingPole",
        2322 => "MiningPotion",
        2323 => "HeartreachPotion",
        2324 => "CalmingPotion",
        2327 => "FlipperPotion",
        2329 => "TrapsightPotion",
        2424 => "Anchor",
        2491 => "HardySaddle",
        2501 => "GingerBeard",
        2587 => "TartarSauce",
        2608 => "FalconBlade",
        2674 => "ApprenticeBait",
        2675 => "JourneymanBait",
        2676 => "MasterBait",
        2995 => "SparkyPainting",
        3017 => "FlowerBoots",
        3062 => "CrimsonHeart",
        3064 => "Sundial",
        3068 => "CordageGuide",
        3084 => "Radar",
        3085 => "LockBox",
        3200 => "SailfishBoots",
        3201 => "TsunamiInABottle",
        3380 => "FossilOre",
        4055 => "SandBoots",
        4056 => "AncientChisel",
        4061 => "ThunderSpear",
        4062 => "ThunderStaff",
        4090 => "ShellPileBlock",
        4262 => "MysticCoilSnake",
        4263 => "MagicConch",
        4276 => "CatBast",
        4341 => "PortableStool",
        4404 => "FloatingTube",
        4423 => "ScarabBomb",
        4425 => "SharkBait",
        4442 => "ScarabFishingRod",
        4443 => "HellMinecart",
        4460 => "SandcastleBucket",
        4551 => "HellCake",
        4564 => "BambooBlock",
        4626 => "AndrewSphinx",
        4627 => "WatchfulAntlion",
        4628 => "BurningSpirit",
        4629 => "JawsOfDeath",
        4630 => "TheSandsOfSlime",
        4631 => "SnakesIHateSnakes",
        4632 => "LifeAboveTheSand",
        4633 => "Oasis",
        4634 => "PrehistoryPreserved",
        4635 => "AncientTablet",
        4636 => "Uluru",
        4637 => "VisitingThePyramids",
        4638 => "BandageBoy",
        4639 => "DivineEye",
        4737 => "OrnateShadowKey",
        4822 => "FlameWakerBoots",
        4824 => "WetBomb",
        4828 => "SuperheatedBlood",
        4858 => "PotSuspended",
        4868 => "VolcanoSmall",
        4879 => "ObsidianLockbox",
        4880 => "LavaFishbowl",
        4881 => "LavaFishingHook",
        4902 => "PottedLavaPlantPalm",
        4903 => "PottedLavaPlantBush",
        4904 => "PottedLavaPlantBramble",
        4905 => "PottedLavaPlantBulb",
        4906 => "PottedLavaPlantTendrils",
        4978 => "CreativeWings",
        5226 => "HighPitch",
        5234 => "RemnantsofDevotion",
        5238 => "Constellation",
        5254 => "BlessingfromTheHeavens",
        5255 => "LoveisintheTrashSlot",
        5258 => "SeeTheWorldForWhatItIs",
        5388 => "SunOrnament",
        5527 => "OfSeaAndDreams",
        6153 => "GlacierFang",
        6165 => "PoisonBarb",
        _ => string.Empty,
    };
}
