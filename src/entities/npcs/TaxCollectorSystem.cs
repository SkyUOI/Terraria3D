using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Tax Collector income: Player.taxRate = 3600 (one collection
/// per 60 seconds real => 60 DayCycle minutes), Player.CollectTaxes adds 50 copper per
/// taxable resident town NPC (pets, visitors and non-resident Old Man excluded; capped
/// at Item.buyPrice(0, 25) = 25 gold = 250000 copper), and Main.NPCChatText_DoTaxCollector
/// pays taxMoney / current shopping price adjustment then clears the balance. Balance and
/// hourly timer persist in tax_collector.json next to world_state.json.
/// </summary>
public static class TaxCollectorSystem
{
    public const int CopperPerResident = 50;
    public const int TaxCapCopper = 250000; // Item.buyPrice(0, 25)
    public const double TaxThresholdMinutes = 60.0; // Player.taxRate 3600 ticks at 60 fps

    public sealed class TaxState
    {
        public int TaxMoney { get; set; }
        public double TaxTimerMinutes { get; set; }

        [JsonIgnore]
        public bool Initialized { get; set; }
    }

    private static readonly ConditionalWeakTable<Main, TaxState> States = new();

    private static string PathFor(string? worldName) =>
        string.IsNullOrEmpty(worldName)
            ? string.Empty
            : System.IO.Path.Combine(WorldFile.GetWorldDataPath(worldName), "tax_collector.json");

    private static TaxState GetState(Main main)
    {
        var state = States.GetValue(main, _ => new TaxState());
        if (!state.Initialized)
            LoadState(main, state);
        return state;
    }

    public static void Load(Main? main)
    {
        if (main == null) return;
        var state = States.GetValue(main, _ => new TaxState());
        LoadState(main, state);
    }

    private static void LoadState(Main main, TaxState state)
    {
        string path = PathFor(main.WorldName);
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<TaxState>(File.ReadAllText(path));
                if (loaded != null)
                {
                    state.TaxMoney = Math.Clamp(loaded.TaxMoney, 0, TaxCapCopper);
                    state.TaxTimerMinutes = Math.Max(0.0, loaded.TaxTimerMinutes);
                    state.Initialized = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[TaxCollector] Could not read tax progress: {ex.Message}");
            }
        }
        state.TaxMoney = 0;
        state.TaxTimerMinutes = 0.0;
        state.Initialized = true;
    }

    public static void Save(Main? main)
    {
        if (main == null) return;
        var state = GetState(main);
        string path = PathFor(main.WorldName);
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            Directory.CreateDirectory(WorldFile.GetWorldDataPath(main.WorldName));
            File.WriteAllText(path, JsonSerializer.Serialize(state));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[TaxCollector] Could not save tax progress: {ex.Message}");
        }
    }

    public static bool IsTaxableResident(string typeId) =>
        !string.IsNullOrEmpty(typeId) &&
        !TownNpcSystem.IsTownPet(typeId) &&
        !BoundTownNpcSystem.IsBoundType(typeId) &&
        typeId is not ("OldMan" or "TravellingMerchant" or "SkeletonMerchant" or "BartenderUnconscious");

    private static bool HasTaxCollector(Main main)
    {
        var tree = main.GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("npc"))
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion() &&
                !npc.IsDead && npc.TypeId == "TaxCollector")
                return true;
        return false;
    }

    public static int CountTaxableResidents(Main main)
    {
        var tree = main.GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion() &&
                !npc.IsDead && IsTaxableResident(npc.TypeId))
                count++;
        return count;
    }

    public static int TaxForTick(int taxableResidents) =>
        Math.Min(TaxCapCopper, CopperPerResident * Math.Max(0, taxableResidents));

    /// <summary>Advance the hourly tax timer by elapsed in-game minutes (Main._Process passes delta * TimeSpeedMultiplier).</summary>
    public static void Tick(Main? main, double elapsedMinutes)
    {
        if (main == null || elapsedMinutes <= 0.0) return;
        var state = GetState(main);
        if (!HasTaxCollector(main)) return;
        state.TaxTimerMinutes += elapsedMinutes;
        int residents = -1;
        int guard = 0;
        while (state.TaxTimerMinutes >= TaxThresholdMinutes && guard++ < 100000)
        {
            state.TaxTimerMinutes -= TaxThresholdMinutes;
            if (residents < 0) residents = CountTaxableResidents(main);
            state.TaxMoney = Math.Clamp(state.TaxMoney + TaxForTick(residents), 0, TaxCapCopper);
        }
    }

    public static int PendingCoinsForTax(int taxMoney, float priceAdjustment)
    {
        if (taxMoney <= 0) return 0;
        float adjustment = priceAdjustment <= 0f ? 1f : priceAdjustment;
        int converted = (int)((float)taxMoney / adjustment);
        return Math.Max(0, converted);
    }

    public static int Money(Main? main) => main == null ? 0 : GetState(main).TaxMoney;

    public static double TimerMinutes(Main? main) => main == null ? 0.0 : GetState(main).TaxTimerMinutes;

    public static bool Collect(Main? main, Player? player, float priceAdjustment, out int copper)
    {
        copper = 0;
        if (main == null || player == null) return false;
        var state = GetState(main);
        if (state.TaxMoney <= 0) return false;
        copper = PendingCoinsForTax(state.TaxMoney, priceAdjustment);
        state.TaxMoney = 0;
        if (copper > 0)
            player.SetCoinPurseCopper(player.TotalCopperCoins + copper);
        Save(main);
        return true;
    }

    public static void SetMoneyForTest(Main? main, int copper)
    {
        if (main == null) return;
        var state = GetState(main);
        state.TaxMoney = Math.Clamp(copper, 0, TaxCapCopper);
    }

    public static void ResetForTest(Main? main)
    {
        if (main == null) return;
        var state = GetState(main);
        state.TaxMoney = 0;
        state.TaxTimerMinutes = 0.0;
    }
}
