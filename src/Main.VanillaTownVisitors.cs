using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.npcs;

namespace Terraria3D;

/// <summary>
/// Vanilla town visitor lifecycle chat:
/// - Main.UpdateTime Travelling Merchant daily morning chance (LegacyMisc.35 "has departed!"
///   at dusk/18:00 and Announcement.HasArrived on arrival).
/// - WorldGen.UnspawnHomelessNPC: unhoused arrivals depart at night/18:00 with LegacyMisc.35,
///   both in ChatColors.NPCTravel.
/// </summary>
public partial class Main
{
    public int TravelMerchantRollOverrideForTest { get; set; } = -1; // 0 = spawn, >0 = skip
    public bool TravelMerchantUpdatesEnabled { get; set; } = true;

    private bool _visitorClockInitialized;
    private double _visitorPreviousMinutes;
    private int _visitorLastRollMinute = -1;
    private bool _travelMerchantSpawnedToday;

    private void UpdateVanillaTownVisitors()
    {
        if (!TravelMerchantUpdatesEnabled || Network?.IsClient == true) return;
        double minutes = DayCycleNode.Minutes;
        bool night = DayCycleNode.IsNight;
        if (!_visitorClockInitialized)
        {
            _visitorClockInitialized = true;
            _visitorPreviousMinutes = minutes;
        }
        double deltaMinutes = minutes - _visitorPreviousMinutes;
        if (deltaMinutes < 0.0) deltaMinutes += 1440.0;
        bool naturalAdvance = deltaMinutes > 0.0 && deltaMinutes <= 60.0;

        if (night) _travelMerchantSpawnedToday = false;

        // UnspawnTravelNPC: Merchant leaves at night or after time >48600 (18:00).
        if (minutes > 1080.0 || night)
            TryDepartTravellingMerchant();

        // UnspawnHomelessNPC: unhoused arrivals leave at night or after 18:00.
        if (minutes > 1080.0 || night)
            DepartUnhousedArrivals();

        // SpawnTravelNPC: 4:30-12:00 morning window, at most one attempt per in-game minute,
        // requiring two settled town NPCs. Vanilla's tick probability is mapped to ~22%/day.
        if (!night && minutes >= 270.0 && minutes < 720.0 && naturalAdvance &&
            !_travelMerchantSpawnedToday && FindTownNpcByType("TravellingMerchant") == null)
        {
            int minuteBucket = (int)Math.Floor(minutes);
            if (minuteBucket != _visitorLastRollMinute)
            {
                _visitorLastRollMinute = minuteBucket;
                if (CountEligibleTravellingMerchantResidents() >= 2)
                {
                    int roll = TravelMerchantRollOverrideForTest >= 0
                        ? TravelMerchantRollOverrideForTest
                        : (GD.Randf() < 0.00055f ? 0 : 1);
                    if (roll == 0 && SpawnTravellingMerchantNow())
                        _travelMerchantSpawnedToday = true;
                }
            }
        }
        _visitorPreviousMinutes = minutes;
    }

    private int CountEligibleTravellingMerchantResidents()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion())
                continue;
            if (npc.TypeId is "OldMan" or "SkeletonMerchant" or "TravellingMerchant" or
                "BartenderUnconscious" || npc.IsBoundTownNpc)
                continue;
            count++;
        }
        return count;
    }

    private bool SpawnTravellingMerchantNow()
    {
        if (SpawnManager == null || Terrain == null || FindTownNpcByType("TravellingMerchant") != null)
            return false;
        Vector3 spawnPos = Vector3.Zero;
        var candidates = new List<Npc>();
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion() || npc.IsBoundTownNpc ||
                npc.TypeId is "OldMan" or "SkeletonMerchant" or "TravellingMerchant" or "BartenderUnconscious")
                continue;
            candidates.Add(npc);
        }
        if (candidates.Count > 0)
        {
            var host = candidates[GD.RandRange(0, candidates.Count - 1)];
            spawnPos = host.GlobalPosition + new Vector3(2.0f, 0.4f, -1.0f);
        }
        else
        {
            int surface = WorldFeatures.GetPlayableSurfaceY(10, -8);
            spawnPos = Terrain.ToGlobal(new Vector3(10.5f, surface + 1f, -7.5f)) + Vector3.Up * 1.1f;
        }
        var spawned = SpawnManager.SpawnTownNpcInstance("TravellingMerchant", spawnPos);
        if (spawned == null) return false;
        VanillaChat.SayNpcTravel(this, "Game.Announcement.HasArrived", VanillaChat.NpcFullName(spawned));
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.UnspawnHomelessNPC / UnspawnTravelNPC keep the NPC while any player
    /// intersects its 1920x1200px (+safeRange) no-despawn rectangle: ~32 m x 20 m in 3D.
    /// </summary>
    private bool IsPlayerNearNpcForDespawn(Npc npc)
    {
        var player = Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return false;
        Vector3 delta = player.GlobalPosition - npc.GlobalPosition;
        return Mathf.Abs(delta.X) <= 32f && Mathf.Abs(delta.Z) <= 32f && Mathf.Abs(delta.Y) <= 20f;
    }

    private void TryDepartTravellingMerchant()
    {
        var merchant = FindTownNpcByType("TravellingMerchant");
        if (merchant == null || !GodotObject.IsInstanceValid(merchant) || merchant.IsQueuedForDeletion())
            return;
        if (IsPlayerNearNpcForDespawn(merchant)) return;
        VanillaChat.SayNpcTravel(this, "Legacy.LegacyMisc.35", VanillaChat.NpcFullName(merchant));
        merchant.QueueFree();
    }

    private void DepartUnhousedArrivals()
    {
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion() || !npc.VanillaHomelessDespawn || npc.HasMovedIn)
                continue;
            if (IsPlayerNearNpcForDespawn(npc)) continue;
            VanillaChat.SayNpcTravel(this, "Legacy.LegacyMisc.35", VanillaChat.NpcFullName(npc));
            npc.VanillaHomelessDespawn = false;
            npc.QueueFree();
        }
    }
}
