using System;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;

namespace Terraria3D;

/// <summary>
/// Vanilla Main.UpdateTime_StartNight / UpdateTime night checks:
/// - Eye of Cthulhu warning (misc[9]) at dusk, spawn after vanilla time 4860 ticks (81 minutes).
/// - Mechanical boss warning (misc[28/29/30], or misc[108] for Remix+GetGood) at dusk,
///   spawn after the same delay.
/// Only naturally progressing clocks trigger the rolls, so test code teleporting the clock
/// with SetMinutes cannot create random bosses in unrelated systems.
/// </summary>
public partial class Main
{
    private const double NaturalBossNightDelayMinutes = 4860.0 / 60.0; // vanilla time > 4860

    public bool NaturalBossEventsEnabled { get; set; } = true;
    public int NaturalBossEyeRollOverrideForTest { get; set; } = -1;
    public int NaturalBossMechRollOverrideForTest { get; set; } = -1;
    public int NaturalBossMechChoiceOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic Deerclops re-summon roll 0..3 (0 passes; -1 random).</summary>
    public int NaturalBossDeerclopsRollOverrideForTest { get; set; } = -1;
    public bool NaturalBossIgnoreRequirementsForTest { get; set; }
    public bool NaturalEyePendingForTest => _naturalEyePending;
    public string NaturalMechPendingForTest => _naturalMechPending;

    private bool _naturalBossClockInitialized;
    private bool _naturalBossWasNight;
    private double _naturalBossPreviousMinutes;
    private bool _naturalEyePending;
    private string _naturalMechPending = string.Empty;

    private void UpdateNaturalNightBosses()
    {
        UpdateProgressionStageFlows();
        if (!NaturalBossEventsEnabled || Network?.IsClient == true)
        {
            _naturalBossClockInitialized = false;
            return;
        }
        double minutes = DayCycleNode.Minutes;
        bool night = DayCycleNode.IsNight;
        if (!_naturalBossClockInitialized)
        {
            _naturalBossClockInitialized = true;
            _naturalBossWasNight = night;
            _naturalBossPreviousMinutes = minutes;
            return;
        }

        double deltaMinutes = minutes - _naturalBossPreviousMinutes;
        if (deltaMinutes < 0.0) deltaMinutes += 1440.0;
        bool naturalAdvance = deltaMinutes > 0.0 && deltaMinutes <= 60.0;

        if (!_naturalBossWasNight && night && naturalAdvance)
        {
            _naturalEyePending = false;
            _naturalMechPending = string.Empty;
            RollNaturalNightBossWarnings();
        }

        // Vanilla Main.UpdateTime night branch: crossing midnight (time >= 16200 ticks
        // during night) can spawn Deerclops in a Snow biome while raining.
        if (night && naturalAdvance && minutes < _naturalBossPreviousMinutes)
            TrySpawnNaturalDeerclops();

        if (night)
        {
            double nightElapsed = (minutes - 1170.0 + 1440.0) % 1440.0;
            if (nightElapsed > NaturalBossNightDelayMinutes)
                SpawnPendingNaturalBosses();
        }
        else
        {
            // UpdateTime_StartDay clears WorldGen.spawnEye / WorldGen.spawnHardBoss.
            _naturalEyePending = false;
            _naturalMechPending = string.Empty;
        }

        _naturalBossWasNight = night;
        _naturalBossPreviousMinutes = minutes;
    }

    private void RollNaturalNightBossWarnings()
    {
        if (WorldEvents is { MoonEventActive: true } || WorldEvents?.ActiveInvasion == "OldOnesArmy")
            return;

        bool eyeAllowed = NaturalBossIgnoreRequirementsForTest || CanRollNaturalEyeWarning();
        if (eyeAllowed && RollNaturalChance(3, NaturalBossEyeRollOverrideForTest) == 0)
        {
            _naturalEyePending = true;
            VanillaChat.SayWorld(this, "Legacy.LegacyMisc.9");
        }

        bool mechAllowed = NaturalBossIgnoreRequirementsForTest || CanRollNaturalMechWarning();
        if (!mechAllowed || _naturalEyePending) return;
        int mechRoll = NaturalBossMechRollOverrideForTest >= 0
            ? NaturalBossMechRollOverrideForTest
            : GD.RandRange(0, 9);
        if (mechRoll != 0) return;

        string? mechType = ChooseNaturalMechType();
        if (string.IsNullOrEmpty(mechType)) return;
        _naturalMechPending = mechType!;
        if (WorldPlan.RemixTerrainActive && WorldPlan.GetGoodWorld)
        {
            VanillaChat.SayWorld(this, "Legacy.LegacyMisc.108");
            return;
        }
        string key = mechType switch
        {
            "TheDestroyer" => "Legacy.LegacyMisc.28",
            "TheTwins" => "Legacy.LegacyMisc.29",
            _ => "Legacy.LegacyMisc.30",
        };
        VanillaChat.SayWorld(this, key);
    }

    private bool CanRollNaturalEyeWarning()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return false;
        if (Player.HealthMax < 200 || Player.EffectiveDefense <= 10) return false;
        if (IsBossDefeated("EyeOfCthulhu")) return false;
        return CountNaturalTownNpcs() >= 4;
    }

    private bool CanRollNaturalMechWarning()
    {
        if (!IsHardmode || AltarSmashCount <= 0) return false;
        if (WorldEvents is { PumpkinMoonActive: true } or { FrostMoonActive: true }) return false;
        if (SpatialIndex.HasAnyLiveBoss()) return false;
        return !IsBossDefeated("TheDestroyer") ||
               !IsBossDefeated("TheTwins") ||
               !IsBossDefeated("SkeletronPrime");
    }

    private int CountNaturalTownNpcs()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion() || npc.IsBoundTownNpc ||
                npc.TypeId == "BartenderUnconscious")
                continue;
            count++;
        }
        return count;
    }

    private int RollNaturalChance(int maxExclusive, int overrideRoll) =>
        overrideRoll >= 0 ? overrideRoll : GD.RandRange(0, Math.Max(0, maxExclusive - 1));

    private string? ChooseNaturalMechType()
    {
        if (NaturalBossMechChoiceOverrideForTest is >= 1 and <= 3)
            return MechTypeForNaturalPick(NaturalBossMechChoiceOverrideForTest);
        for (int i = 0; i < 1000; i++)
        {
            int pick = GD.RandRange(1, 3);
            string? type = MechTypeForNaturalPick(pick);
            if (!string.IsNullOrEmpty(type) && !IsBossDefeated(type!))
                return type;
        }
        return null;
    }

    private static string MechTypeForNaturalPick(int pick) => pick switch
    {
        1 => "TheDestroyer",
        2 => "TheTwins",
        3 => "SkeletronPrime",
        _ => string.Empty,
    };

    /// <summary>
    /// Vanilla Main.UpdateTime natural Deerclops check: at midnight (night time crossing
    /// 16200 ticks), while raining, in a Snow biome above the surface, with no town NPC
    /// nearby, max life >= 200 or defense >= 9, no active danger, and either first kill
    /// or the post-defeat 1/4 roll.
    /// </summary>
    private void TrySpawnNaturalDeerclops()
    {
        if (!NaturalBossEventsEnabled || Network?.IsClient == true) return;
        var player = Player;
        var events = WorldEvents;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        if (events?.IsRaining != true || !player.IsInSnowZone()) return;
        if (player.EffectiveMaxHealth < 200 && player.EffectiveDefense < 9) return;
        if (SpatialIndex.HasAnyLiveBoss()) return;
        if (!string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return;
        if (CountNaturalTownNpcsNear(player.GlobalPosition, 80f) > 0) return;
        if (Terrain != null)
        {
            var voxel = (Vector3I)Terrain.ToLocal(player.GlobalPosition).Floor();
            if (BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) != DepthLayer.Surface)
                return;
        }
        if (IsBossDefeated("Deerclops"))
        {
            int roll = NaturalBossDeerclopsRollOverrideForTest >= 0
                ? NaturalBossDeerclopsRollOverrideForTest : GD.RandRange(0, 3);
            if (roll != 0) return;
        }
        if (SpawnManager?.SpawnBossNearPlayer("Deerclops") != null)
            GD.Print("[World] Deerclops has been summoned by the midnight snowstorm.");
    }

    private int CountNaturalTownNpcsNear(Vector3 position, float maxDistance)
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion() || npc.IsBoundTownNpc ||
                npc.TypeId is "BartenderUnconscious" ||
                entities.npcs.TownNpcSystem.IsTownPet(npc.TypeId))
                continue;
            if (npc.GlobalPosition.DistanceTo(position) <= maxDistance) count++;
        }
        return count;
    }

    private void SpawnPendingNaturalBosses()
    {
        if (_naturalEyePending)
        {
            _naturalEyePending = false;
            if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
                SpawnManager?.SpawnBossNearPlayer("EyeOfCthulhu");
        }
        if (string.IsNullOrEmpty(_naturalMechPending)) return;
        string mechType = _naturalMechPending;
        _naturalMechPending = string.Empty;
        if (SpatialIndex.HasAnyLiveBoss()) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        if (WorldPlan.Mechdusa)
            SpawnManager?.SpawnMechdusaNearPlayer();
        else
            SpawnManager?.SpawnBossNearPlayer(mechType);
    }
}
