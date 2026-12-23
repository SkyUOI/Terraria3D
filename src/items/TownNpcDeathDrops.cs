using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

public readonly record struct TownNpcDropRule(
    string ItemId,
    int ChanceDenominator,
    int MinAmount,
    int MaxAmount,
    string? RequiredNameKey = null,
    bool HardmodeOnly = false);

/// <summary>
/// Vanilla ItemDropDatabase.RegisterTownNPCDrops: town NPC death drops with exact
/// denominators, amount ranges, named-NPC conditions and Princess hardmode gate.
/// </summary>
public static class TownNpcDeathDrops
{
    private static readonly TownNpcDropRule[] GuideRules =
    [
        new("GreenCap", 1, 1, 1, RequiredNameKey: "Town.GuideNames.Andrew"),
    ];
    private static readonly TownNpcDropRule[] SteampunkerRules =
    [
        new("IvyGuitar", 1, 1, 1, RequiredNameKey: "Town.SteampunkerNames.Whitney"),
    ];
    private static readonly TownNpcDropRule[] PainterRules =
    [
        new("JimsCap", 1, 1, 1, RequiredNameKey: "Town.PainterNames.Jim"),
        new("PainterPaintballGun", 8, 1, 1),
    ];
    private static readonly TownNpcDropRule[] StylistRules = [new("StylistKilLaKillScissorsIWish", 8, 1, 1)];
    private static readonly TownNpcDropRule[] TaxCollectorRules = [new("TaxCollectorsStickOfDoom", 8, 1, 1)];
    private static readonly TownNpcDropRule[] TavernkeepRules = [new("AleThrowingGlove", 8, 1, 1)];
    private static readonly TownNpcDropRule[] PartyGirlRules = [new("PartyGirlGrenade", 4, 30, 60)];
    private static readonly TownNpcDropRule[] DyeTraderRules = [new("DyeTradersScimitar", 8, 1, 1)];
    private static readonly TownNpcDropRule[] MechanicRules = [new("CombatWrench", 8, 1, 1)];
    private static readonly TownNpcDropRule[] PrincessRules = [new("PrincessWeapon", 8, 1, 1, HardmodeOnly: true)];
    private static readonly TownNpcDropRule[] ClothierRules = [new("RedHat", 1, 1, 1)];
    private static readonly TownNpcDropRule[] TravellingMerchantRules = [new("PeddlersHat", 1, 1, 1)];

    public static IReadOnlyList<TownNpcDropRule> RulesFor(string typeId) => typeId switch
    {
        "Guide" => GuideRules,
        "Steampunker" => SteampunkerRules,
        "Painter" => PainterRules,
        "Stylist" => StylistRules,
        "TaxCollector" => TaxCollectorRules,
        "Tavernkeep" => TavernkeepRules,
        "PartyGirl" => PartyGirlRules,
        "DyeTrader" => DyeTraderRules,
        "Mechanic" => MechanicRules,
        "Princess" => PrincessRules,
        "Clothier" => ClothierRules,
        "TravellingMerchant" => TravellingMerchantRules,
        _ => [],
    };

    public static List<(string ItemId, int Amount)> Roll(string typeId, string givenName, bool hardmode, Func<int, int> next)
    {
        var drops = new List<(string, int)>();
        foreach (var rule in RulesFor(typeId))
        {
            if (rule.HardmodeOnly && !hardmode) continue;
            if (!string.IsNullOrEmpty(rule.RequiredNameKey) &&
                !string.Equals(givenName, TranslationServer.Translate(rule.RequiredNameKey).ToString(), StringComparison.Ordinal))
                continue;
            if (next(rule.ChanceDenominator) != 0) continue;
            int amount = rule.MinAmount + next(rule.MaxAmount - rule.MinAmount + 1);
            drops.Add((rule.ItemId, amount));
        }
        return drops;
    }
}
