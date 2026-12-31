using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 music box recording (Player.UpdateEquips, ItemID.MusicBox 576)
/// and MusicID.Sets.CanBeRecorded cue mapping.
/// </summary>
public static class MusicBoxRecording
{
    public const string BlankBoxItemId = "MusicBox";
    public const string RecordSound = "Item_166";
    public const int RollRange = 540;
    public const int MaxMusicCue = 104;

    /// <summary>Vanilla MusicID.Set CanBeRecorded false entries (default true).</summary>
    private static readonly HashSet<int> NonRecordableCues = [0, 28, 45, 102];

    /// <summary>Main.curMusic to recorded music-box item, copied from Player.cs.</summary>
    private static readonly Dictionary<int, string> CueItems = new()
    {
        [1] = "MusicBoxOverworldDay",
        [2] = "MusicBoxEerie",
        [3] = "MusicBoxNight",
        [4] = "MusicBoxUnderground",
        [5] = "MusicBoxBoss1",
        [6] = "MusicBoxTitle",
        [7] = "MusicBoxJungle",
        [8] = "MusicBoxCorruption",
        [9] = "MusicBoxTheHallow",
        [10] = "MusicBoxUndergroundCorruption",
        [11] = "MusicBoxUndergroundHallow",
        [12] = "MusicBoxBoss2",
        [13] = "MusicBoxBoss3",
        [14] = "MusicBoxSnow",
        [15] = "MusicBoxSpace",
        [16] = "MusicBoxCrimson",
        [17] = "MusicBoxBoss4",
        [18] = "MusicBoxAltOverworldDay",
        [19] = "MusicBoxRain",
        [20] = "MusicBoxIce",
        [21] = "MusicBoxDesert",
        [22] = "MusicBoxOcean",
        [23] = "MusicBoxDungeon",
        [24] = "MusicBoxPlantera",
        [25] = "MusicBoxBoss5",
        [26] = "MusicBoxTemple",
        [27] = "MusicBoxEclipse",
        [28] = "MusicBoxPumpkinMoon",
        [29] = "MusicBoxMushrooms",
        [30] = "MusicBoxPumpkinMoon",
        [31] = "MusicBoxAltUnderground",
        [32] = "MusicBoxFrostMoon",
        [33] = "MusicBoxUndergroundCrimson",
        [34] = "MusicBoxTowers",
        [35] = "MusicBoxPirates",
        [36] = "MusicBoxHell",
        [37] = "MusicBoxMartians",
        [38] = "MusicBoxLunarBoss",
        [39] = "MusicBoxGoblins",
        [40] = "MusicBoxSandstorm",
        [41] = "MusicBoxDD2",
        [42] = "MusicBoxSpaceAlt",
        [43] = "MusicBoxOceanAlt",
        [44] = "MusicBoxWindyDay",
        [46] = "MusicBoxTownDay",
        [47] = "MusicBoxTownNight",
        [48] = "MusicBoxSlimeRain",
        [49] = "MusicBoxDayRemix",
        [51] = "MusicBoxTitleAlt",
        [52] = "MusicBoxStorm",
        [53] = "MusicBoxGraveyard",
        [54] = "MusicBoxUndergroundJungle",
        [55] = "MusicBoxJungleNight",
        [56] = "MusicBoxQueenSlime",
        [57] = "MusicBoxEmpressOfLight",
        [58] = "MusicBoxDukeFishron",
        [59] = "MusicBoxMorningRain",
        [60] = "MusicBoxConsoleTitle",
        [61] = "MusicBoxUndergroundDesert",
        [62] = "MusicBoxOWRain",
        [63] = "MusicBoxOWDay",
        [64] = "MusicBoxOWNight",
        [65] = "MusicBoxOWUnderground",
        [66] = "MusicBoxOWDesert",
        [67] = "MusicBoxOWOcean",
        [68] = "MusicBoxOWMushroom",
        [69] = "MusicBoxOWDungeon",
        [70] = "MusicBoxOWSpace",
        [71] = "MusicBoxOWUnderworld",
        [72] = "MusicBoxOWSnow",
        [73] = "MusicBoxOWCorruption",
        [74] = "MusicBoxOWUndergroundCorruption",
        [75] = "MusicBoxOWCrimson",
        [76] = "MusicBoxOWUndergroundCrimson",
        [77] = "MusicBoxOWUndergroundSnow",
        [78] = "MusicBoxOWUndergroundHallow",
        [79] = "MusicBoxOWBloodMoon",
        [80] = "MusicBoxOWBoss2",
        [81] = "MusicBoxOWBoss1",
        [82] = "MusicBoxOWInvasion",
        [83] = "MusicBoxOWTowers",
        [84] = "MusicBoxOWMoonLord",
        [85] = "MusicBoxOWPlantera",
        [86] = "MusicBoxOWJungle",
        [87] = "MusicBoxOWWallOfFlesh",
        [88] = "MusicBoxOWHallow",
        [89] = "MusicBoxCredits",
        [90] = "MusicBoxDeerclops",
        [91] = "MusicBoxShimmer",
        [92] = "MusicBoxDestroyer",
        [93] = "MusicBoxKingSlime",
        [94] = "MusicBoxLunaticCultist",
        [95] = "MusicBoxQueenBeeAlt",
        [96] = "MusicBoxQueenBee",
        [97] = "MusicBoxTwins",
        [98] = "MusicBoxSkeletronPrime",
        [99] = "MusicBoxEaterOfWorlds",
        [100] = "MusicBoxTorchGodAlt",
        [101] = "MusicBoxTorchGod",
        [102] = "MusicBoxRainbowBoulder",
        [103] = "MusicBoxRainbowBoulder",
        [104] = "MusicBoxSkeletron",
    };

    private static readonly Dictionary<string, int> ItemCues = BuildItemCues();

    public static IReadOnlyDictionary<int, string> CueItemMap => CueItems;

    private static Dictionary<string, int> BuildItemCues()
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (cue, item) in CueItems)
            if (CanBeRecorded(cue) && !result.ContainsKey(item))
                result[item] = cue;
        return result;
    }

    /// <summary>Vanilla MusicID.Sets.CanBeRecorded: 0, 28, 45 and 102 are false; 1..104 default true.</summary>
    public static bool CanBeRecorded(int cue) =>
        cue > 0 && cue <= MaxMusicCue && !NonRecordableCues.Contains(cue);

    /// <summary>Recorded item id for the cue, or null when the cue is not recordable/unmapped.</summary>
    public static string? ItemForCue(int cue)
    {
        if (!CanBeRecorded(cue) || !CueItems.TryGetValue(cue, out string? itemId))
            return null;
        return itemId;
    }

    /// <summary>Recordable MusicID cue for a music-box item (0 when none).</summary>
    public static int CueForItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && ItemCues.TryGetValue(itemId, out int cue) ? cue : 0;

    /// <summary>
    /// Vanilla Player.UpdateEquips: with a blank MusicBox selected, a 1/540 per-tick roll
    /// records the current recordable music cue. The stack is replaced in place with the
    /// recorded music box and Item 166 plays at the player. Tests can pass force/roll.
    /// </summary>
    public static bool TryRecord(Player? player, int currentCue, bool force = false, Func<int, int>? roll = null)
    {
        if (player == null) return false;
        var selected = player.Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || selected.ItemId != BlankBoxItemId) return false;
        string? recorded = ItemForCue(currentCue);
        if (recorded == null) return false;
        if (!force)
        {
            int rollValue = roll != null ? roll(RollRange) : GD.RandRange(0, RollRange - 1);
            if (rollValue != 0) return false;
        }
        selected.ItemId = recorded;
        selected.Amount = 1;
        selected.PrefixId = 0;
        SoundManager.PlayLegacyNamedCue(RecordSound, player.GlobalPosition + Vector3.Up * 0.9f);
        return true;
    }
}
