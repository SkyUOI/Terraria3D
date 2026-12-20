using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Tavernkeep help service: <c>Lang.BartenderHelpText</c>.
/// The first Help interaction gives 10 Defender Medals (item 3817) and shows
/// <c>Town.BartenderSpecialText.FirstHelp</c>; subsequent interactions cycle through
/// the 11 <c>Town.BartenderHelpText.Help_1..11</c> lines. The first-help flag is
/// persisted per world in bartender_help.json next to world_state.json.
/// </summary>
public static class BartenderHelpSystem
{
    public const string RewardItemId = "DefenderMedal";
    public const int RewardAmount = 10;
    public const int HelpLineCount = 11;

    public sealed class State
    {
        public bool FirstHelpGiven { get; set; }

        [JsonIgnore]
        public bool Initialized { get; set; }
    }

    private static readonly ConditionalWeakTable<Main, State> States = new();

    private static string PathFor(string? worldName) =>
        string.IsNullOrEmpty(worldName)
            ? string.Empty
            : System.IO.Path.Combine(WorldFile.GetWorldDataPath(worldName), "bartender_help.json");

    private static State GetState(Main main)
    {
        var state = States.GetValue(main, _ => new State());
        if (!state.Initialized)
            LoadState(main, state);
        return state;
    }

    private static void LoadState(Main main, State state)
    {
        string path = PathFor(main.WorldName);
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<State>(File.ReadAllText(path));
                if (loaded != null)
                {
                    state.FirstHelpGiven = loaded.FirstHelpGiven;
                    state.Initialized = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[BartenderHelp] Could not read help progress: {ex.Message}");
            }
        }
        state.FirstHelpGiven = false;
        state.Initialized = true;
    }

    private static void Save(Main main, State state)
    {
        string path = PathFor(main.WorldName);
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            Directory.CreateDirectory(WorldFile.GetWorldDataPath(main.WorldName));
            File.WriteAllText(path, JsonSerializer.Serialize(state));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[BartenderHelp] Could not save help progress: {ex.Message}");
        }
    }

    public static bool HasReceivedFirstHelp(Main? main) => main != null && GetState(main).FirstHelpGiven;

    public static string HelpLineKey(int index) =>
        $"Town.BartenderHelpText.Help_{index % HelpLineCount + 1}";

    public static bool TryGiveFirstHelp(Main? main, Player? player)
    {
        if (main == null || player == null) return false;
        var state = GetState(main);
        if (state.FirstHelpGiven) return false;
        state.FirstHelpGiven = true;
        player.Inventory.AddItem(RewardItemId, RewardAmount);
        Save(main, state);
        return true;
    }
}
