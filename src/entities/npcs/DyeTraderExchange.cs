using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.npcs;

public sealed record DyeTraderExchangeResult(bool GotDye, string DyeId, int Amount, string Speech);

/// <summary>
/// Vanilla Terraria 1.4.8.5 Dye Trader rare plant exchange:
/// NPCInteractions.DyeTraderRarePlant (button Lang.inter[107] = "Strange Plants",
/// condition TalkNPCType == 207 &amp;&amp; Main.hardMode) -> Main.NPCChatText_DyeTraderRarePlant
/// consumes the first carried ItemID.Sets.ExoticPlantsForDyeTrade stack (StrangePlant1-4),
/// grants 6 of one uniformly rolled dye from Player.GetDyeTraderReward, and speaks a
/// random Town.DyeTraderSpecialText.HasPlant_/NoPlant_ line.
/// </summary>
public static class DyeTraderExchange
{
    public const int RewardStack = 6;
    public const int LineCount = 3;

    public static readonly string[] ExoticPlantIds =
    [
        "StrangePlant1", "StrangePlant2", "StrangePlant3", "StrangePlant4",
    ];

    // Player.GetDyeTraderReward list order.
    public static readonly string[] BaseDyes =
    [
        "RedAcidDye", "BlueAcidDye", "MushroomDye", "AcidDye", "PurpleOozeDye",
        "ReflectiveDye", "ReflectiveGoldDye", "ReflectiveSilverDye", "ReflectiveObsidianDye",
        "ReflectiveCopperDye", "ReflectiveMetalDye", "NegativeDye", "MirageDye", "ShadowDye",
    ];

    public static readonly string[] HardmodeDyes =
    [
        "TwilightDye", "HadesDye", "GrimDye", "BurningHadesDye", "ShadowflameHadesDye",
        "PhaseDye", "ShiftingSandsDye", "GelDye",
    ];

    public static readonly string[] MechBossDyes =
    [
        "ChlorophyteDye", "LivingFlameDye", "LivingOceanDye", "LivingRainbowDye",
    ];

    public static readonly string[] PlanteraDyes =
    [
        "WispDye", "PixieDye", "UnicornWispDye", "InfernalWispDye",
    ];

    public static readonly string[] MartianDyes =
    [
        "MartianArmorDye", "MidnightRainbowDye",
    ];

    public static readonly string[] MoonLordDyes =
    [
        "DevDye",
    ];

    public static bool IsRarePlantTradeAvailable(bool hardMode) => hardMode;

    public static bool IsExoticPlant(string? itemId) =>
        itemId is "StrangePlant1" or "StrangePlant2" or "StrangePlant3" or "StrangePlant4";

    public static List<string> BuildRewardPool(
        bool hardMode, bool anyMechBossDowned, bool planteraDowned, bool martiansDowned, bool moonLordDowned)
    {
        var pool = new List<string>(BaseDyes);
        if (!hardMode) return pool;
        pool.AddRange(HardmodeDyes);
        if (anyMechBossDowned) pool.AddRange(MechBossDyes);
        if (planteraDowned) pool.AddRange(PlanteraDyes);
        if (martiansDowned) pool.AddRange(MartianDyes);
        if (moonLordDowned) pool.AddRange(MoonLordDyes);
        return pool;
    }

    public static List<string> BuildRewardPool(Main? main)
    {
        bool hardMode = main?.IsHardmode == true;
        bool mech = main?.IsBossDefeated("TheDestroyer") == true ||
                    main?.IsBossDefeated("TheTwins") == true ||
                    main?.IsBossDefeated("SkeletronPrime") == true;
        bool plantera = main?.IsBossDefeated("Plantera") == true;
        bool martians = main?.IsMartianMadnessDefeated() == true;
        bool moonLord = main?.IsBossDefeated("MoonLord") == true;
        return BuildRewardPool(hardMode, mech, plantera, martians, moonLord);
    }

    public static string RollDye(Main? main, Func<int, int>? nextInt = null)
    {
        var pool = BuildRewardPool(main);
        int roll;
        if (nextInt == null)
            roll = (int)(GD.Randi() % (uint)pool.Count);
        else
            roll = Math.Clamp(nextInt(pool.Count), 0, pool.Count - 1);
        return pool[roll];
    }

    private static int FindExoticPlantSlot(Inventory? inventory)
    {
        if (inventory == null) return -1;
        for (int i = 0; i < inventory.Main.Length; i++)
        {
            ItemStack stack = inventory.Main[i];
            if (!stack.IsEmpty && IsExoticPlant(stack.ItemId)) return i;
        }
        return -1;
    }

    public static DyeTraderExchangeResult Exchange(
        Main? main,
        Player? player,
        Npc? dyeTrader,
        Func<int, int>? nextInt = null,
        Func<int, int>? nextLine = null)
    {
        bool gotDye = false;
        string dye = string.Empty;
        if (main != null && player != null)
        {
            int slot = FindExoticPlantSlot(player.Inventory);
            if (slot >= 0)
            {
                player.Inventory.RemoveItem(slot, 1);
                gotDye = true;
                dye = RollDye(main, nextInt);
                player.Inventory.AddItem(dye, RewardStack);
            }
        }

        string category = gotDye ? "HasPlant" : "NoPlant";
        int lineIndex = nextLine == null
            ? GD.RandRange(0, LineCount - 1)
            : Math.Clamp(nextLine(LineCount), 0, LineCount - 1);
        string speaker = dyeTrader != null && !string.IsNullOrEmpty(dyeTrader.GivenName)
            ? dyeTrader.GivenName
            : TranslationServer.Translate("Town.DyeTraderNames.Abdosir").ToString();
        if (speaker == "Town.DyeTraderNames.Abdosir") speaker = "Abdosir";
        string worldName = main != null && !string.IsNullOrEmpty(main.WorldName) ? main.WorldName : "Terraria";
        string speech = TranslationServer.Translate($"Town.DyeTraderSpecialText.{category}_{lineIndex}").ToString()
            .Replace("{DyeTrader}", speaker)
            .Replace("{WorldName}", worldName);
        return new DyeTraderExchangeResult(gotDye, dye, gotDye ? RewardStack : 0, speech);
    }
}
