using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-TOWN-NPC-DEATH-DROPS: vanilla ItemDropDatabase.RegisterTownNPCDrops
/// probabilities/amounts/named conditions and hardmode gate before Npc.OnDeath wiring.
/// </summary>
[TestSuite]
public partial class TownNpcDeathDropTests
{
    private static Func<int, int> Script(params (int Max, int Value)[] calls)
    {
        int index = 0;
        return max =>
        {
            if (index >= calls.Length)
            {
                AssertBool(false).OverrideFailureMessage($"unexpected next({max})").IsTrue();
                return 0;
            }
            AssertInt(max).OverrideFailureMessage($"call #{index} max {max} != {calls[index].Max}").IsEqual(calls[index].Max);
            return calls[index++].Value;
        };
    }

    private static string Only(IReadOnlyList<(string ItemId, int Amount)> drops, string label)
    {
        AssertInt(drops.Count).OverrideFailureMessage($"{label} drop count").IsEqual(1);
        return drops.Count > 0 ? drops[0].ItemId : string.Empty;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TownNpcDeathRulesProbabilitiesAmountsAndNamesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;

        AssertString(Only(TownNpcDeathDrops.Roll("Clothier", "Sebastian", false, Script((1, 0), (1, 0))), "Clothier")).IsEqual("RedHat");
        AssertString(Only(TownNpcDeathDrops.Roll("TravellingMerchant", "Abraham", false, Script((1, 0), (1, 0))), "Traveller")).IsEqual("PeddlersHat");

        foreach (var (type, given, item, hard) in new[]
                 {
                     ("Stylist", "Bri", "StylistKilLaKillScissorsIWish", false),
                     ("TaxCollector", "McKinly", "TaxCollectorsStickOfDoom", false),
                     ("Tavernkeep", "Name_1", "AleThrowingGlove", false),
                     ("DyeTrader", "Abdosir", "DyeTradersScimitar", false),
                     ("Mechanic", "Nancy", "CombatWrench", false),
                     ("Painter", "Marco", "PainterPaintballGun", false),
                     ("Princess", "Ai", "PrincessWeapon", true),
                 })
        {
            AssertInt(TownNpcDeathDrops.Roll(type, given, hard, Script((8, 1))).Count)
                .OverrideFailureMessage($"{type} 1/8 failure").IsEqual(0);
            AssertString(Only(TownNpcDeathDrops.Roll(type, given, hard, Script((8, 0), (1, 0))), type))
                .OverrideFailureMessage($"{type} 1/8 success").IsEqual(item);
        }

        // PartyGirl: 1/4 chance, 30..60 inclusive.
        var pgFail = TownNpcDeathDrops.Roll("PartyGirl", "Candy", false, Script((4, 1)));
        AssertInt(pgFail.Count).IsEqual(0);
        var pgMin = TownNpcDeathDrops.Roll("PartyGirl", "Candy", false, Script((4, 0), (31, 0)));
        AssertString(Only(pgMin, "PartyGirl min")).IsEqual("PartyGirlGrenade");
        AssertInt(pgMin[0].Amount).IsEqual(30);
        var pgMax = TownNpcDeathDrops.Roll("PartyGirl", "Candy", false, Script((4, 0), (31, 30)));
        AssertInt(pgMax[0].Amount).IsEqual(60);

        // Princess Weapon is hardmode-only: no RNG consumed outside hardmode.
        AssertInt(TownNpcDeathDrops.Roll("Princess", "Ai", false, Script()).Count).IsEqual(0);

        // Named NPC conditions: Steampunker default Whitney, Guide Andrew, Painter Jim.
        string whitney = TranslationServer.Translate("Town.SteampunkerNames.Whitney").ToString();
        string andrew = TranslationServer.Translate("Town.GuideNames.Andrew").ToString();
        string jim = TranslationServer.Translate("Town.PainterNames.Jim").ToString();
        AssertString(Only(TownNpcDeathDrops.Roll("Steampunker", whitney, false, Script((1, 0), (1, 0))), "Whitney")).IsEqual("IvyGuitar");
        AssertInt(TownNpcDeathDrops.Roll("Steampunker", "Other", false, Script()).Count).IsEqual(0);
        AssertString(Only(TownNpcDeathDrops.Roll("Guide", andrew, false, Script((1, 0), (1, 0))), "Andrew")).IsEqual("GreenCap");
        AssertInt(TownNpcDeathDrops.Roll("Guide", "Kevin", false, Script()).Count).IsEqual(0);
        var jimDrops = TownNpcDeathDrops.Roll("Painter", jim, false, Script((1, 0), (1, 0), (8, 1)));
        AssertInt(jimDrops.Count).OverrideFailureMessage("Jim named drop precedes common roll").IsEqual(1);
        AssertString(jimDrops[0].ItemId).IsEqual("JimsCap");

        foreach (string id in new[]
                 {
                     "RedHat", "PeddlersHat", "StylistKilLaKillScissorsIWish", "TaxCollectorsStickOfDoom",
                     "PainterPaintballGun", "AleThrowingGlove", "PartyGirlGrenade", "DyeTradersScimitar",
                     "CombatWrench", "PrincessWeapon", "IvyGuitar", "GreenCap", "JimsCap",
                 })
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"missing {id}").IsTrue();
    }
}
