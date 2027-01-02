using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;

namespace Terraria3D;

public partial class Main
{
    private const float BartenderSpawnRollIntervalSeconds = 0.75f;
    private const float BartenderForcedSpawnSeconds = 30f;
    private bool _bartenderEncounterUnlocked;
    private float _bartenderSpawnRollTimer;
    private float _bartenderSpawnElapsed;

    /// <summary>Runtime + disk-backed state for the vanilla savedBartender flag.</summary>
    public bool BartenderRescued { get; private set; }
    public bool BartenderEncounterUnlocked => _bartenderEncounterUnlocked;
    public bool BartenderSpawnPending => _bartenderEncounterUnlocked && !BartenderRescued;
    public int BartenderSpawnRollRandomCalls { get; private set; }
    public bool CanFindBartender => IsBossDefeated("EaterOfWorlds") || IsBossDefeated("BrainOfCthulhu");

    /// <summary>True if a Tavernkeep or unconscious Tavernkeep (NPC 579) currently exists.</summary>
    public bool HasBartenderNpc()
    {
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
            if (node is entities.npcs.Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                npc.TypeId is "Tavernkeep" or "BartenderUnconscious")
                return true;
        return false;
    }

    public bool HasUnconsciousBartender()
    {
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
            if (node is entities.npcs.Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                npc.TypeId == "BartenderUnconscious")
                return true;
        return false;
    }

    /// <summary>Vanilla savedBartender flag, persisted next to world_state.json.</summary>
    public void LoadBartenderProgress()
    {
        if (string.IsNullOrEmpty(WorldName)) return;
        try
        {
            string path = System.IO.Path.Combine(WorldFile.GetWorldDataPath(WorldName), "bartender_progress.json");
            if (System.IO.File.Exists(path) && CanFindBartender &&
                System.IO.File.ReadAllText(path).Trim() == "true")
                BartenderRescued = true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[NPC] Could not read bartender progress: {ex.Message}");
        }
    }

    private void SaveBartenderProgress()
    {
        if (string.IsNullOrEmpty(WorldName)) return;
        try
        {
            string dir = WorldFile.GetWorldDataPath(WorldName);
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "bartender_progress.json"),
                BartenderRescued ? "true" : "false");
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[NPC] Could not save bartender progress: {ex.Message}");
        }
    }

    private void InitializeBartenderEncounter()
    {
        LoadBartenderProgress();
        if (BartenderRescued)
        {
            TrySpawnTavernkeep();
            return;
        }
        if (CanFindBartender)
        {
            _bartenderEncounterUnlocked = true;
            _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
            _bartenderSpawnElapsed = 0f;
        }
    }

    /// <summary>Called when Eater of Worlds / Brain of Cthulhu is defeated (vanilla ReadyToFindBartender).</summary>
    public void OnBartenderUnlocked()
    {
        if (BartenderRescued)
        {
            TrySpawnTavernkeep();
            return;
        }
        if (!CanFindBartender || HasBartenderNpc()) return;
        _bartenderEncounterUnlocked = true;
        _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
        // First roll soon, with a guaranteed fallback spawn after the encounter timer.
        _bartenderSpawnElapsed = 0f;
    }

    private void UpdateBartenderEncounter(float dt)
    {
        if (!_bartenderEncounterUnlocked || BartenderRescued) return;
        if (Network?.IsClient == true) return;
        if (!CanFindBartender)
        {
            _bartenderEncounterUnlocked = false;
            return;
        }
        if (HasBartenderNpc())
        {
            // An unconscious NPC 579 is already waiting to be rescued.
            _bartenderEncounterUnlocked = false;
            return;
        }
        _bartenderSpawnRollTimer -= dt;
        _bartenderSpawnElapsed += dt;
        if (_bartenderSpawnRollTimer > 0f) return;
        _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
        if (TryRollUnconsciousBartenderSpawn())
            return;
        if (_bartenderSpawnElapsed >= BartenderForcedSpawnSeconds)
            SpawnUnconsciousBartenderInternal(null);
    }

    /// <summary>
    /// Vanilla town spawn roll: after Eater of Worlds / Brain of Cthulhu, while no
    /// Tavernkeep is saved and no NPC 579 exists, a 1/80 roll spawns the unconscious
    /// Tavernkeep. Pass forcedRoll = 0/1 for deterministic tests.
    /// </summary>
    public bool TryRollUnconsciousBartenderSpawn(int forcedRoll = -1)
    {
        if (!CanFindBartender || BartenderRescued || SpawnManager == null) return false;
        if (HasBartenderNpc()) return false;
        int roll;
        if (forcedRoll >= 0)
        {
            roll = forcedRoll;
        }
        else
        {
            roll = GD.RandRange(0, 79);
            BartenderSpawnRollRandomCalls++;
        }
        if (roll != 0) return false;
        return SpawnUnconsciousBartenderInternal(null) != null;
    }

    /// <summary>Spawn the unconscious Tavernkeep (NPC 579) at an explicit position (tests/showcase).</summary>
    public entities.npcs.Npc? SpawnUnconsciousBartenderAt(Vector3 worldPosition) =>
        SpawnUnconsciousBartenderInternal(worldPosition);

    private entities.npcs.Npc? SpawnUnconsciousBartenderInternal(Vector3? explicitWorldPosition)
    {
        if (!CanFindBartender || BartenderRescued || SpawnManager == null) return null;
        if (HasBartenderNpc()) return null;
        Vector3 position = explicitWorldPosition ?? PickRandomBartenderSpawnPosition();
        var npc = SpawnManager.SpawnNpcAtPosition("BartenderUnconscious", position);
        if (npc == null) return null;
        _bartenderEncounterUnlocked = false;
        _bartenderSpawnElapsed = 0f;
        GD.Print($"[NPC] Unconscious Tavernkeep (NPC 579) is lying near {position}");
        return npc;
    }

    private Vector3 PickRandomBartenderSpawnPosition()
    {
        if (Terrain == null || Player == null || !GodotObject.IsInstanceValid(Player))
            return GlobalPosition;
        Vector3 playerWorld = Player.GlobalPosition;
        Vector3I local = (Vector3I)Terrain.ToLocal(playerWorld).Floor();
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        int distanceBlocks = Mathf.RoundToInt((float)GD.RandRange(12.0, 24.0)); // 6-12 meters
        int dx = Mathf.RoundToInt(Mathf.Cos(angle) * distanceBlocks);
        int dz = Mathf.RoundToInt(Mathf.Sin(angle) * distanceBlocks);
        int surface = WorldFeatures.GetSpawnGroundHeight(local.X + dx, local.Z + dz);
        return Terrain.ToGlobal(new Vector3(local.X + dx + 0.5f, surface + 1, local.Z + dz + 0.5f)) + Vector3.Up * 1.1f;
    }

    /// <summary>Talk-to rescue: NPC 579 wakes up into Tavernkeep NPC 550 in place.</summary>
    public void RescueBartender(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.TypeId != "BartenderUnconscious")
            return;
        npc.WakeIntoBartender();
        if (Player != null && GodotObject.IsInstanceValid(Player))
            npc.HasMovedIn = CheckHousingNear(Player.GlobalPosition);
        npc.HomePosition = npc.GlobalPosition;
        BartenderRescued = true;
        _bartenderEncounterUnlocked = false;
        _bartenderSpawnElapsed = 0f;
        SaveBartenderProgress();
        SoundManager.PlayLegacyNamedCue("Item_28");
        GD.Print("[NPC] Unconscious Man woke up: the Tavernkeep has joined the town.");
    }

    /// <summary>Tavernkeep moves in after the Eater of Worlds or Brain of Cthulhu is defeated.</summary>
    public void TrySpawnTavernkeep()
    {
        if (!CanFindBartender) return;
        if (SpawnManager == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead) continue;
            if (npc.TypeId == "Tavernkeep")
            {
                BartenderRescued = true;
                _bartenderEncounterUnlocked = false;
                SaveBartenderProgress();
                return;
            }
            if (npc.TypeId == "BartenderUnconscious")
            {
                RescueBartender(npc);
                return;
            }
        }
        BartenderRescued = true;
        _bartenderEncounterUnlocked = false;
        SpawnManager.SpawnNpcNearSpawn("Tavernkeep", -18, -6);
        var tavernkeep = FindTownNpcByType("Tavernkeep");
        if (tavernkeep != null)
            VanillaChat.AnnounceTownNpcArrival(this, tavernkeep);
        SaveBartenderProgress();
    }

    // ===== Bound town NPC rescue chain (vanilla NPC 105/106/123/354/376/589) =====
    private const float BoundNpcSpawnRollIntervalSeconds = 0.75f;
    private const float BoundNpcForcedSpawnSeconds = 30f;
    private readonly Dictionary<string, float> _boundNpcSpawnElapsed = new();
    private float _boundNpcSpawnRollTimer;
    public int BoundNpcSpawnRollRandomCalls { get; private set; }
    public int BoundNpcSpawnRollOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla NPC.downedGoblins world flag (Goblin Army defeated).</summary>
    public bool DownedGoblins => Persistence.DownedGoblins;
    public bool ShadowOrbSmashedFlag
    {
        get => Persistence.ShadowOrbSmashed;
        set => Persistence.ShadowOrbSmashed = value;
    }
    public bool SavedGoblin => Persistence.SavedGoblin;
    public bool SavedWizard => Persistence.SavedWizard;
    public bool SavedMech => Persistence.SavedMech;
    public bool SavedMechanic => Persistence.SavedMech;
    public bool SavedStylist => Persistence.SavedStylist;
    public bool SavedAngler => Persistence.SavedAngler;
    public bool SavedGolfer => Persistence.SavedGolfer;

    /// <summary>Mark the vanilla NPC.downedGoblins world progress flag (called on Goblin Army defeat).</summary>
    public void MarkGoblinArmyDefeated() => Persistence.DownedGoblins = true;

    // ===== Halloween seasonal town shop stock (vanilla Main.halloween) =====
    /// <summary>Test override: -1 uses system date, 0/1 forces the Halloween season off/on.</summary>
    public int HalloweenSeasonOverrideForTest { get; set; } = -1;

    private bool _forceHalloweenForToday;
    private bool _forceXmasForToday;
    private bool _temporarySeasonDawnInitialized;
    private bool _wasNightForTemporarySeasons;

    /// <summary>Vanilla Main.forceHalloweenForToday / forceXMasForToday for the current day.</summary>
    public bool TemporaryHalloweenDayActive => _forceHalloweenForToday;
    public bool TemporaryXmasDayActive => _forceXmasForToday;

    /// <summary>Vanilla Main.isHalloweenDateNow / checkHalloween: October 10 through November 1.</summary>
    public bool IsHalloweenSeason => HalloweenSeasonOverrideForTest >= 0
        ? HalloweenSeasonOverrideForTest != 0
        : (_forceHalloweenForToday || IsHalloweenDateNow());

    private static bool IsHalloweenDateNow()
    {
        DateTime now = DateTime.Now;
        int day = now.Day;
        int month = now.Month;
        if (day < 10 || month != 10)
        {
            if (day <= 1)
                return month == 11;
            return false;
        }
        return true;
    }

    // ===== Frost Legion / Santa Claus seasonal arrival (vanilla Main.xMas + NPC.downedFrost) =====
    /// <summary>Test override: -1 uses system date, 0/1 forces the Christmas season off/on.</summary>
    public int XMasSeasonOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla Main.xMas: December 15-31 (Main.checkXMas).</summary>
    public bool IsXMasSeason => XMasSeasonOverrideForTest >= 0
        ? XMasSeasonOverrideForTest != 0
        : (_forceXmasForToday || (DateTime.Now.Month == 12 && DateTime.Now.Day >= 15));

    /// <summary>
    /// Main.UpdateTime_StartDay -> CheckForMoonEventsStartingTemporarySeasons:
    /// reaching wave 15 of Pumpkin Moon / Frost Moon grants that seasonal theme for the
    /// next day, then it ends at the following dawn with the vanilla World-coloured lines.
    /// </summary>
    private void UpdateTemporarySeasonVictoryDays()
    {
        if (Network?.IsClient == true) return;
        bool night = DayCycleNode.IsNight;
        if (!_temporarySeasonDawnInitialized)
        {
            _temporarySeasonDawnInitialized = true;
            _wasNightForTemporarySeasons = night;
            return;
        }
        if (_wasNightForTemporarySeasons && !night)
            CheckMoonEventsStartingTemporarySeasons();
        _wasNightForTemporarySeasons = night;
    }

    private void CheckMoonEventsStartingTemporarySeasons()
    {
        bool previousHalloween = _forceHalloweenForToday;
        bool previousXmas = _forceXmasForToday;
        _forceHalloweenForToday = false;
        _forceXmasForToday = false;

        if (WorldEvents != null)
        {
            WorldEvents.ConsumeMoonEventVictoryWaveFlags(out bool pumpkinReachedWave15, out bool frostReachedWave15);
            if (pumpkinReachedWave15 ||
                (WorldEvents.MoonEventActive && WorldEvents.PumpkinMoonActive && WorldEvents.MoonEventWave >= 15))
                _forceHalloweenForToday = true;
            if (frostReachedWave15 ||
                (WorldEvents.MoonEventActive && WorldEvents.FrostMoonActive && WorldEvents.MoonEventWave >= 15))
                _forceXmasForToday = true;
            // Clear any still-recorded flag from an event that is being stopped by the
            // day transition after this check (vanilla stops moon events later at dawn).
            if (WorldEvents.MoonEventActive &&
                ((_forceHalloweenForToday && WorldEvents.PumpkinMoonActive) ||
                 (_forceXmasForToday && WorldEvents.FrostMoonActive)))
                WorldEvents.ConsumeMoonEventVictoryWaveFlags(out _, out _);
        }

        if (previousHalloween != _forceHalloweenForToday)
        {
            VanillaChat.SayWorld(this, _forceHalloweenForToday
                ? "Main.Misc.StartedVictoryHalloween"
                : "Main.Misc.EndedVictoryHalloween");
        }
        if (previousXmas != _forceXmasForToday)
        {
            VanillaChat.SayWorld(this, _forceXmasForToday
                ? "Main.Misc.StartedVictoryXmas"
                : "Main.Misc.EndedVictoryXmas");
        }
    }

    // Read-only test/debug accessors for temporary victory-day flags.
    public bool HalloweenVictoryDayForTest => _forceHalloweenForToday;
    public bool XmasVictoryDayForTest => _forceXmasForToday;

    /// <summary>Vanilla NPC.downedFrost world flag (Frost Legion defeated).</summary>
    public bool DownedFrost => Persistence.DownedFrost;

    public bool IsFrostLegionDefeated() => Persistence.DownedFrost;

    /// <summary>Mark the vanilla NPC.downedFrost world progress flag (Frost Legion defeat).</summary>
    public void MarkFrostLegionDefeated() => Persistence.DownedFrost = true;

    /// <summary>
    /// Vanilla town NPC 142 arrival: requires the Frost Legion defeated and the Christmas
    /// season (NPC.downedFrost && Main.xMas &amp;&amp; no Santa present). Outside December 15-31
    /// an existing Santa is removed, matching NPC.cs type 142 !Main.xMas self-kill.
    /// </summary>
    public entities.npcs.Npc? TrySpawnSantaClausIfEligible()
    {
        if (SpawnManager == null || Terrain == null) return null;
        var existing = FindTownNpcByType("SantaClaus");
        if (existing != null && existing.IsQueuedForDeletion())
            existing = null;
        if (!IsXMasSeason)
        {
            if (existing != null)
                existing.QueueFree();
            return null;
        }
        if (!Persistence.DownedFrost)
            return null;
        if (existing != null)
            return existing;
        SpawnManager.SpawnNpcNearSpawn("SantaClaus", -30, -10);
        var npc = FindTownNpcByType("SantaClaus");
        if (npc == null) return null;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            npc.HasMovedIn = CheckHousingNear(Player.GlobalPosition);
        VanillaChat.AnnounceTownNpcArrival(this, npc);
        GD.Print("[NPC] Santa Claus has arrived for the holidays!");
        return npc;
    }

    private float _santaArrivalCheckTimer;

    private void UpdateSeasonalTownNpcs(float dt)
    {
        if (Network?.IsClient == true) return;
        _santaArrivalCheckTimer -= dt;
        if (_santaArrivalCheckTimer > 0f) return;
        _santaArrivalCheckTimer = 1.0f;
        if (!IsXMasSeason)
        {
            var existing = FindTownNpcByType("SantaClaus");
            if (existing != null && GodotObject.IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
                existing.QueueFree();
            return;
        }
        if (Persistence.DownedFrost)
            TrySpawnSantaClausIfEligible();
    }

    public bool IsBoundNpcSaved(string typeId) => BoundTownNpcSystem.IsSaved(Persistence, typeId);
    public bool IsBoundTownNpcRescued(string typeId) => IsBoundNpcSaved(typeId);
    public bool HasBoundTownNpc(string boundTypeId) => BoundTownNpcSystem.HasActiveBoundNpc(this, boundTypeId);
    public bool HasBoundNpc(string boundTypeId) => HasBoundTownNpc(boundTypeId);
    public Vector3 GetBoundTownNpcSpawnSite(string typeId) =>
        BoundTownNpcSystem.GetSpawnSite(this, typeId);
    public Vector3 GetBoundNpcSpawnSite(string typeId) => GetBoundTownNpcSpawnSite(typeId);
    public string GetBoundTownNpcDialogueKey(string typeId, int lineRoll = -1) =>
        BoundTownNpcSystem.DialogueKey(typeId, lineRoll);
    public string GetBoundTownNpcDialogueText(string typeId, int lineRoll = -1) =>
        BoundTownNpcSystem.DialogueText(typeId, lineRoll);
    public string GetBoundNpcDialogueText(string typeId, int lineRoll = -1) =>
        GetBoundTownNpcDialogueText(typeId, lineRoll);

    public bool CanSpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition) =>
        BoundTownNpcSystem.CanSpawn(this, boundTypeId, worldPosition, bypassConditions: false);
    public bool CanSpawnBoundNpcAt(string boundTypeId, Vector3 worldPosition) =>
        CanSpawnBoundTownNpcAt(boundTypeId, worldPosition);

    /// <summary>Spawn one of the six bound town NPCs. bypassConditions skips progression/location for tests/showcases.</summary>
    public entities.npcs.Npc? SpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition,
        bool bypassConditions = false)
    {
        if (SpawnManager == null || !BoundTownNpcSystem.CanSpawn(this, boundTypeId, worldPosition, bypassConditions))
            return null;
        var npc = SpawnManager.SpawnNpcAtPosition(boundTypeId, worldPosition);
        if (npc == null) return null;
        _boundNpcSpawnElapsed.Remove(boundTypeId);
        GD.Print($"[NPC] Bound town NPC {boundTypeId} is waiting for rescue near {worldPosition}");
        return npc;
    }

    public bool TrySpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition, bool bypassConditions = false) =>
        SpawnBoundTownNpcAt(boundTypeId, worldPosition, bypassConditions) != null;
    public bool TrySpawnBoundNpcAt(string boundTypeId, Vector3 worldPosition, bool bypassConditions = false) =>
        TrySpawnBoundTownNpcAt(boundTypeId, worldPosition, bypassConditions);

    /// <summary>Deterministic spawn roll used by the encounter timer and regression tests (forcedRoll 0 = success).</summary>
    public bool TryRollBoundTownNpcSpawn(string boundTypeId, int forcedRoll = -1)
    {
        if (SpawnManager == null || !BoundTownNpcSystem.IsBoundType(boundTypeId)) return false;
        if (IsBoundNpcSaved(boundTypeId) || HasBoundTownNpc(boundTypeId)) return false;
        if (!BoundTownNpcSystem.IsProgressMet(this, boundTypeId)) return false;
        int roll;
        if (forcedRoll >= 0)
        {
            roll = forcedRoll;
        }
        else
        {
            roll = GD.RandRange(0, BoundTownNpcSystem.RollDenominator(boundTypeId) - 1);
            BoundNpcSpawnRollRandomCalls++;
        }
        if (roll != 0) return false;
        Vector3 position;
        if (BoundTownNpcSystem.IsSiteBoundType(boundTypeId))
        {
            position = BoundTownNpcSystem.GetSpawnSite(this, boundTypeId);
        }
        else if (Player != null && GodotObject.IsInstanceValid(Player) &&
            BoundTownNpcSystem.IsLocationValid(this, boundTypeId, Player.GlobalPosition))
        {
            position = BoundTownNpcSystem.PickNearbyCaveSpawnSite(this, boundTypeId);
        }
        else
        {
            position = BoundTownNpcSystem.GetSpawnSite(this, boundTypeId);
        }
        return SpawnBoundTownNpcAt(boundTypeId, position) != null;
    }

    public bool TryRollBoundNpcSpawn(string boundTypeId, int forcedRoll = -1) =>
        TryRollBoundTownNpcSpawn(boundTypeId, forcedRoll);

    private void UpdateBoundTownNpcEncounters(float dt)
    {
        if (Network?.IsClient == true || SpawnManager?.SpawnTimer == null || SpawnManager.SpawnTimer.IsStopped())
            return;
        _boundNpcSpawnRollTimer -= dt;
        if (_boundNpcSpawnRollTimer > 0f) return;
        _boundNpcSpawnRollTimer = BoundNpcSpawnRollIntervalSeconds;
        foreach (string typeId in BoundTownNpcSystem.AllBoundTypes)
        {
            if (IsBoundNpcSaved(typeId) || HasBoundTownNpc(typeId))
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            if (!BoundTownNpcSystem.IsProgressMet(this, typeId))
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            Vector3 spawnPos;
            bool eligible;
            if (BoundTownNpcSystem.IsSiteBoundType(typeId))
            {
                spawnPos = BoundTownNpcSystem.GetSpawnSite(this, typeId);
                eligible = Player != null && GodotObject.IsInstanceValid(Player) &&
                    Player.GlobalPosition.DistanceTo(spawnPos) <= 56f &&
                    BoundTownNpcSystem.IsLocationValid(this, typeId, spawnPos);
            }
            else
            {
                eligible = Player != null && GodotObject.IsInstanceValid(Player) &&
                    BoundTownNpcSystem.IsLocationValid(this, typeId, Player.GlobalPosition);
                spawnPos = eligible ? BoundTownNpcSystem.PickNearbyCaveSpawnSite(this, typeId) : Vector3.Zero;
                if (eligible && !BoundTownNpcSystem.IsLocationValid(this, typeId, spawnPos))
                    spawnPos = Player!.GlobalPosition;
            }
            if (!eligible)
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            float elapsed = _boundNpcSpawnElapsed.TryGetValue(typeId, out float tracked) ? tracked : 0f;
            elapsed += BoundNpcSpawnRollIntervalSeconds;
            _boundNpcSpawnElapsed[typeId] = elapsed;
            int roll;
            if (elapsed >= BoundNpcForcedSpawnSeconds)
                roll = 0;
            else if (BoundNpcSpawnRollOverrideForTest >= 0)
                roll = BoundNpcSpawnRollOverrideForTest;
            else
            {
                roll = GD.RandRange(0, BoundTownNpcSystem.RollDenominator(typeId) - 1);
                BoundNpcSpawnRollRandomCalls++;
            }
            if (roll != 0) continue;
            var npc = SpawnBoundTownNpcAt(typeId, spawnPos);
            if (npc != null)
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                break;
            }
        }
    }

    /// <summary>Right-click/talk rescue: transform the bound NPC in place and persist the matching saved* flag.</summary>
    public entities.npcs.Npc? RescueBoundTownNpc(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsDead) return null;
        if (!BoundTownNpcSystem.TryGetTownType(npc.TypeId, out string targetType)) return null;
        string boundType = npc.TypeId;
        if (!npc.RescueBoundTownNpc()) return null;
        // The project pre-spawns regular town NPCs near world spawn as a shortcut; replace the
        // existing counterpart so the rescued NPC is the single resident of that town role.
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
        {
            if (node is entities.npcs.Npc other && other != npc && GodotObject.IsInstanceValid(other) &&
                !other.IsQueuedForDeletion() && !other.IsDead && other.TypeId == targetType)
                other.QueueFree();
        }
        npc.HasMovedIn = Player != null && GodotObject.IsInstanceValid(Player) &&
            CheckHousingNear(Player.GlobalPosition);
        npc.HomePosition = npc.GlobalPosition;
        BoundTownNpcSystem.MarkSaved(Persistence, boundType);
        _boundNpcSpawnElapsed.Remove(boundType);
        if (!string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
        SoundManager.PlayLegacyNamedCue("Item_28");
        GD.Print($"[NPC] Freed {boundType}: {targetType} has joined the town.");
        return npc;
    }

    public entities.npcs.Npc? RescueBoundNpc(entities.npcs.Npc? npc) => RescueBoundTownNpc(npc);

    private bool _planteraBulbsUnlocked;
    private bool _cultistRitualBossSpawned;
    private double _cultistRitualDelayTicks;
    private float _cultistRitualTabletShatterLeft;
    private entities.Entity? _cultistRitualTablet;
    private readonly List<entities.Entity> _cultistRitualCultists = new();

    public bool CultistRitualSpawned => _cultistRitualTablet != null &&
        GodotObject.IsInstanceValid(_cultistRitualTablet) && !_cultistRitualTablet.IsQueuedForDeletion();
    public bool CultistRitualBossSpawned => _cultistRitualBossSpawned;
    public int CultistRitualCultistsAlive
    {
        get
        {
            int alive = 0;
            foreach (var c in _cultistRitualCultists)
                if (GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion() && !c.IsDead) alive++;
            return alive;
        }
    }
    public bool CultistRitualConditionsMet =>
        IsHardmode && IsBossDefeated("Golem") && IsBossDefeated("Skeletron") &&
        !IsBossDefeated("LunaticCultist");

    /// <summary>
    /// Per-frame progression hooks that are not tied to Boss.cs death events:
    /// - Plantera's Bulbs become available immediately when all three mechanical bosses
    ///   are down in Hardmode (vanilla hardMode &amp;&amp; downedMechBoss1/2/3).
    /// - Golem's defeat starts the vanilla Cultist Ritual at the Dungeon entrance instead
    ///   of immediately spawning the Lunatic Cultist anywhere.
    /// </summary>
    private void UpdateProgressionStageFlows()
    {
        if (Network?.IsClient == true || Persistence == null || SpawnManager == null) return;

        // Boss.cs legacy Golem defeat schedules LunaticCultist directly; supersede it
        // with the Dungeon-entrance Cultist Ritual gate.
        if (SpawnManager.HasPendingBossSpawn && SpawnManager.PendingBossType == "LunaticCultist")
            SpawnManager.ClearPendingBossSpawn();

        bool allMechs = IsBossDefeated("TheDestroyer") && IsBossDefeated("TheTwins") &&
            IsBossDefeated("SkeletronPrime");
        if (IsHardmode && allMechs && !_planteraBulbsUnlocked && !IsBossDefeated("Plantera"))
        {
            RefreshPlanteraBulbs();
            _planteraBulbsUnlocked = true;
        }
        UpdateCultistRitual((float)Math.Clamp(GetProcessDeltaTime(), 0.0, 0.25));
    }

    public void RefreshPlanteraBulbs()
    {
        if (Terrain == null || !IsHardmode || Persistence.DefeatedBosses.Contains("Plantera")) return;
        bool mechsDefeated = Persistence.DefeatedBosses.Contains("TheDestroyer") &&
            Persistence.DefeatedBosses.Contains("TheTwins") &&
            Persistence.DefeatedBosses.Contains("SkeletronPrime");
        if (!mechsDefeated) return;
        _planteraBulbsUnlocked = true;
        var existing = new HashSet<string>();
        foreach (Node node in GetTree().GetNodesInGroup("plantera_bulb"))
            if (GodotObject.IsInstanceValid(node)) existing.Add(node.Name);
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        (int dx, int dz)[] offsets = [(-7, 7), (8, -5), (6, 9)];
        foreach (var (dx, dz) in offsets)
        {
            int x = tcx + dx, z = tcz + dz;
            string bulbId = $"{x}_{z}";
            string nodeName = $"PlanteraBulb_{bulbId}";
            if (existing.Contains(nodeName) || Persistence.IsPlanteraBulbBroken(bulbId)) continue;
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
            AddChild(new entities.bosses.PlanteraBulb
            {
                Name = nodeName,
                BulbId = bulbId,
                Position = Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 1, z + 0.5f)),
            });
        }
    }

    // ── Cultist Ritual (vanilla GameContent/Events/CultistRitual.cs) ──────

    private Vector3 GetCultistRitualSitePosition()
    {
        int x = WorldFeatures.DungeonCenterX, z = WorldFeatures.DungeonCenterZ;
        int top = WorldFeatures.DungeonTopY, surface = WorldFeatures.DungeonSurfaceY;
        int seed = 0;
        var site = WorldSiteRegistry.FindByKey(WorldSiteRegistry.PrimaryDungeonSiteKey);
        if (site != null)
        {
            x = site.X;
            z = site.Z;
            top = site.AnchorY;
            surface = site.SurfaceY;
            seed = site.Seed;
        }
        var spec = DungeonEntranceBuilder.Resolve(x, z, top, surface, seed);
        Vector3I cell = DungeonEntranceBuilder.GetOldManSpawnVoxel(spec);
        Vector3 local = new(cell.X + 0.5f, cell.Y + 0.6f, cell.Z + 0.5f);
        return Terrain != null ? Terrain.ToGlobal(local) : local;
    }

    private bool TrySpawnCultistRitual(Vector3 site)
    {
        if (SpawnManager == null) return false;
        if (_cultistRitualTablet != null && GodotObject.IsInstanceValid(_cultistRitualTablet) &&
            !_cultistRitualTablet.IsQueuedForDeletion())
            return false;
        CleanupCultistRitualNodes();
        var tablet = SpawnManager.SpawnMinionEntity("CultistTablet", site);
        if (tablet == null) return false;
        _cultistRitualTablet = tablet;
        _cultistRitualBossSpawned = false;
        _cultistRitualTabletShatterLeft = 0f;
        var tabletEnemy = tablet as entities.enemies.Enemy;
        tabletEnemy?.MarkAi083ExternalRitual();
        (string Type, Vector3 Offset)[] slots =
        [
            ("CultistArcherBlue", new Vector3(-2.2f, 0f, -1.4f)),
            ("CultistArcherBlue", new Vector3(2.2f, 0f, -1.4f)),
            ("CultistDevote", new Vector3(-2.2f, 0f, 1.4f)),
            ("CultistDevote", new Vector3(2.2f, 0f, 1.4f)),
        ];
        foreach (var slot in slots)
        {
            var spawned = SpawnManager.SpawnMinionEntity(slot.Type, site + slot.Offset);
            if (spawned == null)
            {
                CleanupCultistRitualNodes();
                return false;
            }
            _cultistRitualCultists.Add(spawned);
            if (spawned is entities.enemies.Enemy follower && tabletEnemy != null)
            {
                if (slot.Type == "CultistDevote")
                    tabletEnemy.BindAi083Devotee(follower);
                else
                    tabletEnemy.BindAi083Archer(follower);
            }
        }
        GD.Print("[World] Cultist ritual has appeared at the Dungeon entrance.");
        return true;
    }

    private void CleanupCultistRitualNodes()
    {
        if (_cultistRitualTablet != null && GodotObject.IsInstanceValid(_cultistRitualTablet) &&
            !_cultistRitualTablet.IsQueuedForDeletion())
            _cultistRitualTablet.QueueFree();
        _cultistRitualTablet = null;
        foreach (var cultist in _cultistRitualCultists)
            if (GodotObject.IsInstanceValid(cultist) && !cultist.IsQueuedForDeletion())
                cultist.QueueFree();
        _cultistRitualCultists.Clear();
    }

    private void SpawnLunaticCultistFromRitual(Vector3 from)
    {
        if (SpawnManager == null || _cultistRitualBossSpawned) return;
        Vector3 side = new(WorldPlan.DungeonSide == 0 ? 5.5f : WorldPlan.DungeonSide * 5.5f, 0f, 0f);
        Vector3 pos = from + side;
        var boss = SpawnManager.SpawnBossAt("LunaticCultist", pos);
        if (boss == null) return;
        _cultistRitualBossSpawned = true;
        // Vanilla AI_083 Tablet sets ai[0] = -1 and shatters after 300 ticks
        // itself, spawning the Projectile 526-era dust bursts.
        if (_cultistRitualTablet is entities.enemies.Enemy tabletEnemy)
            tabletEnemy.NotifyAi083BossSpawned();
    }

    internal void NotifyCultistRitualBossSpawnedByTablet()
    {
        _cultistRitualBossSpawned = true;
        _cultistRitualTabletShatterLeft = 0f;
    }

    internal void NotifyCultistTabletDestroyed(entities.Entity tablet)
    {
        if (_cultistRitualTablet == tablet)
            _cultistRitualTablet = null;
        _cultistRitualTabletShatterLeft = 0f;
        // Vanilla CultistRitual.TabletDestroyed(): respawn delay 43200 ticks.
        _cultistRitualDelayTicks = 43200.0;
    }

    private void UpdateCultistRitual(float dt)
    {
        if (!CultistRitualConditionsMet)
        {
            if (_cultistRitualTablet != null || _cultistRitualCultists.Count > 0)
                CleanupCultistRitualNodes();
            _cultistRitualBossSpawned = false;
            _cultistRitualTabletShatterLeft = 0f;
            return;
        }

        if (_cultistRitualTabletShatterLeft > 0f)
        {
            _cultistRitualTabletShatterLeft -= dt;
            if (_cultistRitualTabletShatterLeft <= 0f)
            {
                if (_cultistRitualTablet != null && GodotObject.IsInstanceValid(_cultistRitualTablet) &&
                    !_cultistRitualTablet.IsQueuedForDeletion())
                    _cultistRitualTablet.QueueFree();
                _cultistRitualTablet = null;
                // Vanilla CultistRitual.TabletDestroyed(): respawn delay 43200 ticks.
                _cultistRitualDelayTicks = 43200.0;
            }
        }

        bool tabletAlive = _cultistRitualTablet != null && GodotObject.IsInstanceValid(_cultistRitualTablet) &&
            !_cultistRitualTablet.IsQueuedForDeletion() && !_cultistRitualTablet.IsDead;
        if (!tabletAlive && !_cultistRitualBossSpawned && _cultistRitualCultists.Count > 0)
        {
            // Tablet was destroyed before the ritual finished.
            CleanupCultistRitualNodes();
            _cultistRitualDelayTicks = 43200.0;
        }
        if (tabletAlive && !_cultistRitualBossSpawned)
        {
            if (CultistRitualCultistsAlive == 0)
            {
                if (_cultistRitualTablet is entities.enemies.Enemy tabletEnemy &&
                    tabletEnemy.Ai083BossSpawned)
                    _cultistRitualBossSpawned = true;
                else
                    SpawnLunaticCultistFromRitual(_cultistRitualTablet!.GlobalPosition);
            }
            return;
        }
        if (_cultistRitualBossSpawned)
        {
            bool bossAlive = false;
            foreach (Node node in GetTree()?.GetNodesInGroup("boss") ?? [])
            {
                if (node is entities.bosses.Boss boss && GodotObject.IsInstanceValid(boss) &&
                    !boss.IsDead && !boss.IsQueuedForDeletion() && boss.TypeId == "LunaticCultist")
                {
                    bossAlive = true;
                    break;
                }
            }
            if (!bossAlive && _cultistRitualTablet == null && !IsBossDefeated("LunaticCultist"))
            {
                _cultistRitualBossSpawned = false;
                _cultistRitualDelayTicks = 43200.0;
            }
            return;
        }

        _cultistRitualDelayTicks = Math.Max(0, _cultistRitualDelayTicks - dt * 60.0);
        if (_cultistRitualDelayTicks > 0) return;
        if (SpatialIndex.HasAnyLiveBoss()) return;
        if (!string.IsNullOrEmpty(WorldEvents?.ActiveInvasion) || WorldEvents?.MoonEventActive == true) return;
        Vector3 site = GetCultistRitualSitePosition();
        if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead &&
            Player.GlobalPosition.DistanceTo(site) < 22f)
            return;
        TrySpawnCultistRitual(site);
    }

    /// <summary>Test hook: spawn the Dungeon-entrance Cultist Ritual immediately when unlocked.</summary>
    public bool TrySpawnCultistRitualForTest()
    {
        if (!CultistRitualConditionsMet) return false;
        _cultistRitualDelayTicks = 0;
        return TrySpawnCultistRitual(GetCultistRitualSitePosition());
    }

    /// <summary>Test hook: kill the four ritual cultists so the Lunatic Cultist spawns.</summary>
    public int KillCultistRitualCultistsForTest()
    {
        int killed = 0;
        foreach (var cultist in _cultistRitualCultists)
        {
            if (!GodotObject.IsInstanceValid(cultist) || cultist.IsQueuedForDeletion() || cultist.IsDead) continue;
            cultist.Health?.Kill();
            killed++;
        }
        return killed;
    }

    private readonly List<Vector3I> _lastAltarOreCells = new();
    public IReadOnlyList<Vector3I> LastAltarOreCells => _lastAltarOreCells;
    public int GetLastAltarOreCellCount() => _lastAltarOreCells.Count;
    public Vector3I GetLastAltarOreCell(int index) => _lastAltarOreCells[index];
    public int LastAltarOreVeins { get; private set; }
    public int LastAltarOreBlocks { get; private set; }
    public int AltarSmashCount => Persistence.AltarSmashCount;
    public string LastAltarOreTier { get; private set; } = string.Empty;
    public string LastAltarOreBlockId { get; private set; } = string.Empty;
    public string AltarOreTier => LastAltarOreTier;
    public string AltarOreBlockId => LastAltarOreBlockId;
    public string HardmodeCobaltOreTier => Persistence.AltarCobaltTier;
    public string HardmodeMythrilOreTier => Persistence.HardmodeOreTier;
    public string HardmodeAdamantiteOreTier => Persistence.AltarAdamantiteTier;

    public bool IsDemonAltarBroken(Vector3I voxelPos) => Persistence.IsDemonAltarBroken(voxelPos);

    public PlacedStation? AddDemonAltarStation(Vector3I voxelPos)
    {
        if (Terrain == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                PlacedStation.IsAltarStation(st.StationId) && st.VoxelPos == voxelPos)
                return st;
        }
        var station = new PlacedStation
        {
            StationId = "DemonAltar",
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        AddChild(station);
        return station;
    }

    /// <summary>
    /// Vanilla WorldGen.SmashAltar + Player.ItemCheck_UseMiningTools: smashing a Demon/Crimson
    /// Altar requires Hardmode and a hammer with at least 80 hammer power (Pwnhammer). Otherwise
    /// the player is hurt for half their life and the altar remains. A successful smash removes
    /// the altar and spawns the world's hardmode Mythril/Orichalcum ore veins (one ore tier per
    /// world, persisted in world_state.json).
    /// </summary>
    public bool HammerDemonAltar(PlacedStation? altar, Player? player, string? toolId)
    {
        if (altar == null || !GodotObject.IsInstanceValid(altar) ||
            !PlacedStation.IsAltarStation(altar.StationId))
            return false;
        int hammer = world.MiningSystem.GetHammerPower(toolId);
        if (hammer <= 0) return false;
        if (!IsHardmode || hammer < 80)
        {
            if (player != null && GodotObject.IsInstanceValid(player))
                player.TakeDamage(Math.Max(1, player.Health / 2), Vector3.Zero, 0f, entities.DamageType.Contact,
                    PlayerDeathSource.ByOther(Player.VanillaDeathOtherSlain));
            SoundManager.PlayLegacyNamedCue("Tink_0");
            GD.Print("[Altar] A Pwnhammer and Hardmode are required to smash a Demon/Crimson Altar.");
            return false;
        }
        if (Terrain == null) return false;
        if (!MiningSystem.StrikePlacedStationHammer(
            Terrain, altar.VoxelPos, altar.StationId, hammer, out bool broke, out _,
            altar.MiningBounds(this), altar))
            return false;
        if (!broke)
        {
            SoundManager.PlayLegacyNamedCue("Dig_1");
            return true;
        }

        Vector3I voxelPos = altar.VoxelPos;
        string stationId = altar.StationId;
        MiningSystem.ClearStationDamage(voxelPos, stationId);
        Persistence.MarkDemonAltarBroken(voxelPos);
        altar.RemoveFromGroup("placed_station");
        altar.QueueFree();
        Network?.NotifyHostStationRemoved(voxelPos, stationId);
        Persistence.AltarSmashCount++;
        int smashIndex = Persistence.AltarSmashCount - 1; // vanilla altarCount before increment
        int tierIndex = smashIndex % 3;
        string tierName;
        bool alternate;
        if (tierIndex == 0)
        {
            if (string.IsNullOrEmpty(Persistence.AltarCobaltTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xC0BA1u);
                Persistence.AltarCobaltTier = (h & 1u) == 0 ? "Cobalt" : "Palladium";
            }
            tierName = Persistence.AltarCobaltTier;
            alternate = tierName == "Palladium";
        }
        else if (tierIndex == 1)
        {
            if (string.IsNullOrEmpty(Persistence.HardmodeOreTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xA17Au);
                Persistence.HardmodeOreTier = (h & 1u) == 0 ? "Mythril" : "Orichalcum";
            }
            tierName = Persistence.HardmodeOreTier;
            alternate = tierName == "Orichalcum";
        }
        else
        {
            if (string.IsNullOrEmpty(Persistence.AltarAdamantiteTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xADA3u);
                Persistence.AltarAdamantiteTier = (h & 1u) == 0 ? "Adamantite" : "Titanium";
            }
            tierName = Persistence.AltarAdamantiteTier;
            alternate = tierName == "Titanium";
        }
        string oreBlock = tierName + "Ore";
        LastAltarOreTier = tierName;
        LastAltarOreBlockId = oreBlock;

        // Vanilla WorldGen.SmashAltar vein count formula: (310 - 85*num) * 0.85,
        // alternate paired ore * 0.9, divided by (altarCount / 3 + 1), scaled by world width.
        float worldScale = Mathf.Clamp(WorldPlan.MacroHalfX * 2f / 4200f, 0.08f, 1f);
        double baseVeins = (310.0 - 85.0 * tierIndex) * 0.85 * worldScale;
        if (alternate) baseVeins *= 0.9;
        int wave = smashIndex / 3 + 1;
        int veins = Math.Max(4, (int)Math.Round(baseVeins / wave));
        Vector3 anchor = player != null && GodotObject.IsInstanceValid(player)
            ? player.GlobalPosition : altar.GlobalPosition;
        int generated = GenerateHardmodeOreVeins(oreBlock, anchor, veins, smashIndex);
        audio.SoundManager.PlayDig("Stone");
        // WorldGen.SmashAltar: ChatColors.World ore-tier blessing (LegacyMisc 12/13/14 or 21/22/23).
        string blessingKey = tierName switch
        {
            "Cobalt" => "Legacy.LegacyMisc.12",
            "Mythril" => "Legacy.LegacyMisc.13",
            "Adamantite" => "Legacy.LegacyMisc.14",
            "Palladium" => "Legacy.LegacyMisc.21",
            "Orichalcum" => "Legacy.LegacyMisc.22",
            "Titanium" => "Legacy.LegacyMisc.23",
            _ => string.Empty,
        };
        if (!string.IsNullOrEmpty(blessingKey))
            VanillaChat.SayWorld(this, blessingKey);
        GD.Print($"[Altar] Demon Altar smashed; generated {generated} {tierName} veins ({LastAltarOreBlocks} ore blocks).");

        // Vanilla SmashAltar spawns 1-2 Wraiths on the nearest player after a smash.
        if (player != null && GodotObject.IsInstanceValid(player) && SpawnManager != null)
        {
            int wraithCount = GD.RandRange(1, 2);
            for (int i = 0; i < wraithCount; i++)
            {
                float angle = (float)GD.RandRange(0, Mathf.Tau);
                float dist = (float)GD.RandRange(4.0, 8.0);
                Vector3 pos = player.GlobalPosition + new Vector3(
                    Mathf.Cos(angle) * dist, (float)GD.RandRange(1.5, 3.0), Mathf.Sin(angle) * dist);
                SpawnManager.SpawnWraith(pos);
            }
        }
        return true;
    }

    public int GenerateHardmodeOreVeins(string oreBlock, Vector3 anchorWorld, int veins, int seedIndex = 0)
    {
        LastAltarOreVeins = 0;
        LastAltarOreBlocks = 0;
        _lastAltarOreCells.Clear();
        if (Terrain == null) return 0;
        int oreModel = Blocks.Model(oreBlock);
        if (oreModel <= 0) return 0;
        veins = Math.Max(0, veins);

        Vector3 localAnchor = Terrain.ToLocal(anchorWorld);
        var anchorCell = new Vector3I(
            Mathf.FloorToInt(localAnchor.X),
            Mathf.FloorToInt(localAnchor.Y),
            Mathf.FloorToInt(localAnchor.Z));
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return 0;
        int placedVeins = 0;
        for (int v = 0; v < veins; v++)
        {
            for (int attempt = 0; attempt < 48; attempt++)
            {
                uint h = WorldPlan.HashSeed(
                    WorldPlan.Seed ^ ((seedIndex + 1) * 7919) ^ (v * 104729) ^ attempt, 0x0AE5u);
                int dx = (int)(h % 61u) - 30;
                int dz = (int)((h >> 8) % 61u) - 30;
                int dy = (int)((h >> 16) % 27u) - 14;
                int x = anchorCell.X + dx, z = anchorCell.Z + dz;
                int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
                int y = Mathf.Clamp(anchorCell.Y + dy, surface - 96, surface - 8);
                if (TryPlaceHardmodeOreVein(tool, new Vector3I(x, y, z), oreModel, h))
                {
                    placedVeins++;
                    break;
                }
            }
        }
        LastAltarOreVeins = placedVeins;
        return placedVeins;
    }

    private static bool IsOreHostBlock(string blockId) => blockId is
        "Stone" or "Dirt" or "Mud" or "Snow" or "Ice" or "Ebonstone" or
        "Crimstone" or "Pearlstone" or "Sandstone";

    private bool TryPlaceHardmodeOreVein(VoxelTool tool, Vector3I center, int oreModel, uint seed)
    {
        var cells = new List<Vector3I>();
        for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    uint h = WorldPlan.HashSeed((int)(seed ^ (uint)(dx * 31 + dy * 97 + dz * 131)), 0x0E1Du);
                    if (dx * dx + dz * dz + dy * dy * 2 > 4 + (int)(h & 1u)) continue;
                    var cell = center + new Vector3I(dx, dy, dz);
                    var area = new Aabb((Vector3)cell, Vector3.One);
                    if (!tool.IsAreaEditable(area)) continue;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    if (!IsOreHostBlock(Blocks.Id(model))) continue;
                    cells.Add(cell);
                }
        if (cells.Count < 4) return false;
        foreach (var cell in cells)
        {
            tool.SetVoxel(cell, (ulong)oreModel);
            MossSystem?.NotifyBlockChanged(cell, oreModel);
            Persistence.RecordVoxelEdit(cell, oreModel);
            Network?.NotifyLocalVoxelEdit(cell, oreModel);
            _lastAltarOreCells.Add(cell);
        }
        LastAltarOreBlocks += cells.Count;
        return true;
    }

    /// <summary>
    /// Spawn the four vanilla Celestial Pillars at world sites after the Lunatic Cultist
    /// has been defeated. Pillars already defeated in this world stay gone across reloads.
    /// </summary>
    public void RefreshCelestialPillars()
    {
        if (Terrain == null || SpawnManager == null) return;
        if (!Persistence.DefeatedBosses.Contains("LunaticCultist")) return;
        if (Persistence.DefeatedBosses.Contains("MoonLord")) return;
        var existing = new HashSet<string>();
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && BossCatalog.IsCelestialPillar(boss.TypeId) &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                existing.Add(boss.TypeId);
        }
        (int X, int Z)[] sites = [(44, -28), (-44, -28), (-44, 28), (44, 28)];
        bool anyMissing = false;
        for (int i = 0; i < BossCatalog.CelestialPillarTypes.Length; i++)
        {
            string typeId = BossCatalog.CelestialPillarTypes[i];
            if (Persistence.DefeatedBosses.Contains(typeId)) continue;
            anyMissing = true;
            if (existing.Contains(typeId)) continue;
            int x = sites[i].X, z = sites[i].Z;
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
            Vector3 worldPos = Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 12f, z + 0.5f));
            SpawnManager.SpawnBossAt(typeId, worldPos);
        }
        if (!anyMissing)
            StartMoonLordCountdown();
    }

    public void NotifyLunarEnemyKilled(string pillarOrEnemyTypeId)
    {
        if (string.IsNullOrEmpty(pillarOrEnemyTypeId)) return;
        string pillarType = BossCatalog.PillarForEnemyType(pillarOrEnemyTypeId) ?? pillarOrEnemyTypeId;
        if (!BossCatalog.IsCelestialPillar(pillarType)) return;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && boss.TypeId == pillarType && !boss.IsDead && !boss.IsQueuedForDeletion())
            {
                boss.DepletePillarShield(1);
                return;
            }
        }
    }

    public void NotifyCelestialPillarDefeated(string pillarType)
    {
        if (!BossCatalog.IsCelestialPillar(pillarType)) return;
        foreach (string typeId in BossCatalog.CelestialPillarTypes)
            if (!Persistence.DefeatedBosses.Contains(typeId)) return;
        StartMoonLordCountdown();
    }

    /// <summary>
    /// Vanilla WorldGen.StartImpendingDoom(countdownTime): sets the Moon Lord countdown
    /// (3600 ticks / 60 s after the fourth pillar, 720 ticks / 12 s for the Celestial Sigil),
    /// removes Cultist Ritual actors, broadcasts LegacyMisc.52 in ChatColors.World, and
    /// spawns Moon Lord when the countdown expires.
    /// </summary>
    public bool StartMoonLordCountdown() => StartMoonLordCountdownForSeconds(60f);

    internal bool StartMoonLordCountdownForSeconds(float countdownSeconds)
    {
        if (SpawnManager == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
            if (node is entities.bosses.Boss boss && boss.TypeId == "MoonLord" &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                return false;
        if (SpawnManager.HasPendingBossSpawn && SpawnManager.PendingBossType == "MoonLord") return false;
        DismissCultistsForImpendingDoom();
        SpawnManager.ScheduleBossSpawn("MoonLord", Mathf.Max(0.1f, countdownSeconds));
        SpawnManager.MarkMoonLordDoomMessageEmitted();
        // WorldGen.StartImpendingDoom: ChatColors.World message, then SpawnOnPlayer(398)
        // announces "The Moon Lord has awoken!" when the countdown finishes.
        VanillaChat.SayWorld(this, "Legacy.LegacyMisc.52");
        GD.Print("[World] Impending doom approaches...");
        return true;
    }

    /// <summary>Vanilla WorldGen.GetRidOfCultists: removes tablet (437), archers (379) and devotees (438).</summary>
    private void DismissCultistsForImpendingDoom()
    {
        CleanupCultistRitualNodes();
        _cultistRitualBossSpawned = false;
        _cultistRitualTabletShatterLeft = 0f;
        _cultistRitualDelayTicks = 43200.0;
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not entities.Entity entity || !GodotObject.IsInstanceValid(entity) ||
                entity.IsQueuedForDeletion())
                continue;
            if (entity.TypeId is "CultistTablet" or "CultistArcherBlue" or "CultistArcherWhite" or
                "CultistDevote")
                entity.QueueFree();
        }
    }

    internal void AddStructureChestInternal(string chestKey, Vector3I voxelPos, params (string ItemId, int Amount)[] items) =>
        AddStructureChest(chestKey, voxelPos, items);

    private void AddStructureChest(string chestKey, Vector3I voxelPos, params (string ItemId, int Amount)[] items)
    {
        var chest = new PlacedChest
        {
            ChestKey = chestKey,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
            Facing = PlacedChest.IsDresserItem(chestKey) ? 0 : PlacedChest.DefaultStructureFacing(chestKey, voxelPos),
        };
        chest.ApplyGeneratedStructureLock(chestKey);
        foreach (var (itemId, amount) in items)
            chest.AddItem(itemId, amount);
        AddChild(chest);
    }

    private void AddStructureFurnitureAt(string furnitureId, Vector3I voxelPos)
    {
        if (Terrain == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("floor_models"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == furnitureId) return;
        if (PlacedChest.IsDresserItem(furnitureId))
        {
            foreach (Node node in GetTree().GetNodesInGroup("placed_chest"))
                if (node is PlacedChest chest && !chest.IsQueuedForDeletion() &&
                    chest.ChestKey == furnitureId) return;
            AddStructureChest(furnitureId, voxelPos);
            return;
        }
        var cells = PlacedHouseItem.FloorSize(furnitureId);
        if (cells == Vector2I.Zero) return;
        Vector3 worldPos = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
        if (cells.X % 2 == 0) worldPos.X += Constants.BlockSize / 2f;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = voxelPos,
            Position = worldPos,
        });
    }

    private void AddStructureSingleCellAt(string itemId, Vector3I voxelPos)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(itemId)) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == itemId) return;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = itemId,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        });
    }

    /// <summary>
    /// Per-cell placed small decor (e.g. dungeon WaterBoltBook/Book) with position
    /// deduplication so every outer Dungeon site can host its own breakable copy.
    /// </summary>
    internal bool AddStructureSmallDecorAtInternal(string itemId, Vector3I voxelPos) =>
        AddDungeonEntrancePropAt(itemId, voxelPos);

    private void AddStructureBannerAt(string bannerId, Vector3I top, string supportBlock)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(bannerId)) return;
        foreach (Node node in GetTree().GetNodesInGroup("hanging_banners"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == bannerId) return;
        int model = Blocks.Model(supportBlock);
        if (model <= 0) return;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = bannerId,
            VoxelPos = top,
            Position = PlacedHouseItem.Attachment(this, top, model),
        });
    }

    private void EnsureDetonatorSource()
    {
        if (Wiring == null || Persistence == null) return;
        Vector3I pos = WorldSpecialRules.DetonatorSite;
        if (Persistence.IsWiringDeviceHarvested(pos)) return;
        if (string.IsNullOrEmpty(Wiring.GetDeviceTypeAt(pos)))
            Wiring.PlaceDeviceColor(pos, "Detonator", WiringSystem.WireRed);
    }

    private void AddStructureWallArtAt(WallArtWorldSite site)
    {
        if (Terrain == null || Walls == null ||
            !MoonBossTrophyCatalog.TryGet(site.ItemId, out var info) || info.IsRelic) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy existing && !existing.IsQueuedForDeletion() &&
                existing.ItemId == site.ItemId) return;
        var normal = new Vector3I(site.Nx, site.Ny, site.Nz);
        var anchorAir = new Vector3I(site.X, site.Y, site.Z);
        var solid = anchorAir - normal;
        var bounds = info.Footprint;
        var across = new Vector3I(normal.Z, 0, -normal.X);
        for (int x = bounds.Position.X; x < bounds.End.X; x++)
            for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            {
                var backing = solid + across * x + Vector3I.Up * y;
                if (!Walls.HasWall(backing, normal))
                    Walls.PlaceWallWithVariant(backing, normal, site.WallId, 0);
            }
        PlacedMoonBossTrophy.SpawnWall(this, site.ItemId, solid, normal, 0, false);
    }

    internal void AddStructureStationIfMissingInternal(string stationId, Vector3I voxelPos) =>
        AddStructureStationIfMissing(stationId, voxelPos);

    private void AddStructureStationIfMissing(string stationId, Vector3I voxelPos)
    {
        if (Terrain == null) return;
        if (PlacedStation.IsAltarStation(stationId) && Persistence.IsDemonAltarBroken(voxelPos)) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                st.VoxelPos == voxelPos &&
                (st.StationId == stationId ||
                 (PlacedStation.IsAltarStation(stationId) && PlacedStation.IsAltarStation(st.StationId))))
                return;
        }
        AddChild(new PlacedStation
        {
            StationId = stationId,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        });
    }

    private static readonly Vector3I[] StructureTorchFallbackOffsets =
    [
        Vector3I.Down,
        new(0, -2, 0),
        Vector3I.Right,
        Vector3I.Left,
        Vector3I.Back,
        Vector3I.Forward,
    ];

    internal void AddStructureTorchInternal(Vector3I voxelPos, Vector3I preferredNormal = default) =>
        AddStructureTorch(voxelPos, preferredNormal);

    private bool TryResolveStructureTorchPlacement(
        Vector3I voxelPos,
        Vector3I preferredNormal,
        out Vector3I resolvedCell,
        out Vector3I resolvedNormal)
    {
        resolvedCell = voxelPos;
        resolvedNormal = preferredNormal;
        if (Terrain == null) return false;

        bool TryCandidate(Vector3I candidate, Vector3I pref, out Vector3I normal)
        {
            normal = Vector3I.Up;
            if (PlacedTorch.FindAtCell(this, candidate) != null)
                return false;
            Vector3 probeWorld = PlacedTorch.CellWorldPosition(this, candidate) + Vector3.Up * 0.22f;
            FluidType fluid = FluidSystem?.GetFluidAt(probeWorld) ?? FluidType.None;
            if (fluid != FluidType.None)
                return false;
            return PlacedTorch.TryResolveGeneratedSupport(this, candidate, pref, out normal, out _);
        }

        if (TryCandidate(voxelPos, preferredNormal, out var primaryNormal))
        {
            resolvedCell = voxelPos;
            resolvedNormal = primaryNormal;
            return true;
        }

        foreach (Vector3I offset in StructureTorchFallbackOffsets)
        {
            Vector3I candidate = voxelPos + offset;
            if (TryCandidate(candidate, Vector3I.Zero, out var fallbackNormal))
            {
                resolvedCell = candidate;
                resolvedNormal = fallbackNormal;
                return true;
            }
        }
        return false;
    }

    private void AddStructureTorch(Vector3I voxelPos, Vector3I preferredNormal = default)
    {
        if (Terrain == null) return;
        if (!TryResolveStructureTorchPlacement(voxelPos, preferredNormal, out var resolvedCell, out var resolvedNormal))
            return;
        var torch = new PlacedTorch
        {
            Position = Terrain.ToGlobal((Vector3)resolvedCell + new Vector3(0.5f, 0f, 0.5f)),
            MountNormal = resolvedNormal,
        };
        torch.AddToGroup("placed_torch");
        AddChild(torch);
    }

    /// <summary>
    /// Authentic Terraria 1.4.6.2 <c>WorldGen.SpawnStarterNPCs</c> opening lineup
    /// (plus Dungeon Old Man while Skeletron is undefeated):
    /// - Normal world: Guide (22) only.
    /// - Drunk (05162020): Party Girl (208).
    /// - For the Worthy: Demolitionist (38).
    /// - Not the Bees: Merchant (17).
    /// - Don't Dig Up / Remix: Tax Collector (441) at the Underworld starting mound.
    /// - Celebrationmk10: Guide/WitchDoctor/TaxCollector + Steampunker + Princess/Merchant
    ///   + PartyGirl/Painter + TownBunny/TownSlimePurple/TownSlimeRainbow.
    /// </summary>
    private void SpawnVanillaStarterNpcs()
    {
        if (SpawnManager == null) return;

        void SpawnStarter(string typeId, int ox, int oz)
        {
            if (WorldPlan.RemixTerrainActive)
                SpawnManager.SpawnNpcAtVoxel(typeId, ox, WorldFeatures.RemixSpawnFloorY + 1, oz);
            else
                SpawnManager.SpawnNpcNearSpawn(typeId, ox, oz);
        }

        if (WorldPlan.TenthAnniversaryWorld)
        {
            string primary = WorldPlan.RemixTerrainActive
                ? "TaxCollector"
                : (WorldPlan.NotTheBeesWorld ? "WitchDoctor" : "Guide");
            SpawnStarter(primary, 4, -4);

            SpawnStarter("Steampunker", 8, -2);
            SpawnStarter(WorldPlan.NotTheBeesWorld && !WorldPlan.RemixTerrainActive ? "Merchant" : "Princess", -6, -4);
            SpawnStarter(WorldPlan.DrunkWorld ? "Painter" : "PartyGirl", 6, 6);
            string pet = WorldPlan.RemixTerrainActive
                ? "TownSlimeRainbow"
                : (WorldPlan.DrunkWorld ? "TownSlimePurple" : "TownBunny");
            SpawnStarter(pet, -6, 6);
        }
        else if (WorldPlan.RemixTerrainActive)
        {
            SpawnStarter("TaxCollector", 3, -3);
        }
        else if (WorldPlan.NotTheBeesWorld)
        {
            SpawnStarter("Merchant", 6, -6);
        }
        else if (WorldPlan.GetGoodWorld)
        {
            SpawnStarter("Demolitionist", 6, -6);
        }
        else if (WorldPlan.DrunkWorld)
        {
            SpawnStarter("PartyGirl", 6, -6);
        }
        else
        {
            SpawnStarter("Guide", 6, -6);
        }

        // Primary Dungeon Old Man guards the core Dungeon entrance until its curse is lifted.
        var primaryDungeon = WorldSiteRegistry.FindByKey(WorldSiteRegistry.PrimaryDungeonSiteKey);
        if (primaryDungeon != null)
            EnsureDungeonOldMan(primaryDungeon);
    }

    /// <summary>
    /// Ensure a specific Dungeon site has its guarding Old Man spawned if that Dungeon's curse
    /// is still active. Used identically for Region (0,0) and outer Infinite-world Dungeons.
    /// </summary>
    internal entities.npcs.Npc? EnsureDungeonOldMan(WorldSite site)
    {
        if (SpawnManager == null || site.Kind != WorldSiteKind.Dungeon) return null;
        if (IsDungeonCleared(site.SiteKey)) return null;
        if (entities.npcs.TownRosterPolicy.HasSiteNpc(GetTree(), "OldMan", site.SiteKey)) return null;
        var spec = DungeonEntranceBuilder.Resolve(site.X, site.Z, site.AnchorY, site.SurfaceY, site.Seed);
        Vector3I spawn = DungeonEntranceBuilder.GetOldManSpawnVoxel(spec);
        return SpawnManager.SpawnSiteNpcAtVoxel("OldMan", spawn.X, spawn.Y, spawn.Z, site.SiteKey);
    }

    private double _townArrivalTimer;
    private const double TownArrivalCheckSeconds = 20.0;
    /// <summary>Deterministic Party Girl 1/40 arrival roll (0 passes, 1 fails; -1 random).</summary>
    public int TownNpcPartyGirlRollOverrideForTest { get; set; } = -1;

    /// <summary>Deterministic test hook: advance the 20 s town arrival check.</summary>
    public void AdvanceTownNpcArrivalsForTest(double seconds)
    {
        _townArrivalTimer += Math.Max(0.0, seconds);
        UpdateTownNpcArrivals(0.0, forceCheck: true);
    }

    /// <summary>
    /// Vanilla daytime Town NPC arrival check (<c>Main.UpdateTime_SpawnTownNPCs</c>):
    /// respawns the starter Guide if absent and welcomes unlocked town NPCs when progression
    /// conditions are satisfied during daytime, broadcasting the vanilla arrival line.
    /// </summary>
    private void UpdateTownNpcArrivals(double delta, bool forceCheck = false)
    {
        if (IsNight || Network is { IsClient: true } || SpawnManager?.SpawnTimer == null ||
            (!forceCheck && SpawnManager.SpawnTimer.IsStopped()))
            return;
        _townArrivalTimer += delta;
        if (_townArrivalTimer < TownArrivalCheckSeconds) return;
        _townArrivalTimer = 0.0;

        bool HasNpc(string typeId) => FindTownNpcByType(typeId) != null;
        void SpawnArriving(string typeId, int ox, int oz)
        {
            SpawnManager.SpawnNpcNearSpawn(typeId, ox, oz);
            var spawned = FindTownNpcByType(typeId);
            if (spawned != null)
            {
                bool housed = Player != null && GodotObject.IsInstanceValid(Player) &&
                    CheckHousingNear(Player.GlobalPosition);
                spawned.HasMovedIn = housed;
                if (housed) spawned.HomePosition = spawned.GlobalPosition;
                spawned.VanillaHomelessDespawn = !housed;
                VanillaChat.AnnounceTownNpcArrival(this, spawned);
            }
        }
        void SpawnArrivedPet(string typeId, int ox, int oz)
        {
            SpawnManager.SpawnNpcNearSpawn(typeId, ox, oz);
            var spawned = FindTownNpcByType(typeId);
            if (spawned == null) return;
            // Vanilla SpawnTownNPC requires a valid house; arrival broadcasts HasArrived
            // (not the homeless arrival line) and pets stay permanently.
            spawned.HasMovedIn = true;
            spawned.VanillaHomelessDespawn = false;
            VanillaChat.AnnounceTownNpcArrival(this, spawned);
        }

        if (!WorldPlan.RemixTerrainActive && !HasNpc("Guide"))
        {
            SpawnArriving("Guide", 6, -6);
            return;
        }

        bool hasPlayer = Player != null && GodotObject.IsInstanceValid(Player);
        bool hasMerchant = HasNpc("Merchant");
        if (!hasMerchant && hasPlayer && Player!.Inventory.GetTotalCopperValue() >= 5000)
        {
            SpawnArriving("Merchant", -7, -6);
            return;
        }
        if (!HasNpc("Nurse") && hasMerchant && hasPlayer && Player!.EffectiveMaxHealth > 100)
        {
            SpawnArriving("Nurse", 7, 6);
            return;
        }
        if (!HasNpc("Demolitionist") && hasMerchant && hasPlayer &&
            (Player!.Inventory.CountItem("Bomb") > 0 || Player.Inventory.CountItem("Grenade") > 0 ||
             Player.Inventory.CountItem("Dynamite") > 0))
        {
            SpawnArriving("Demolitionist", 11, 7);
            return;
        }
        if (!HasNpc("ArmsDealer") && hasPlayer &&
            (Player!.Inventory.CountItem("MusketBall") > 0 || Player.Inventory.CountItem("SilverBullet") > 0 ||
             Player.Inventory.CountItem("Musket") > 0 || Player.Inventory.CountItem("TheUndertaker") > 0 ||
             Player.Inventory.CountItem("FlintlockPistol") > 0 || Player.Inventory.CountItem("Minishark") > 0))
        {
            SpawnArriving("ArmsDealer", 10, -8);
            return;
        }
        if (!HasNpc("Dryad") &&
            (IsBossDefeated("EyeOfCthulhu") || IsBossDefeated("EaterOfWorlds") ||
             IsBossDefeated("BrainOfCthulhu") || IsBossDefeated("Skeletron")))
        {
            SpawnArriving("Dryad", -11, -7);
            return;
        }
        if (!HasNpc("Clothier") && IsBossDefeated("Skeletron"))
        {
            SpawnArriving("Clothier", -13, -4);
            return;
        }
        if (!HasNpc("WitchDoctor") && IsBossDefeated("QueenBee"))
        {
            SpawnArriving("WitchDoctor", -12, 8);
            return;
        }
        if (!HasNpc("Steampunker") &&
            (IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") || IsBossDefeated("SkeletronPrime")))
        {
            SpawnArriving("Steampunker", 12, 2);
            return;
        }
        if (!HasNpc("Pirate") && Persistence.DownedPirates)
        {
            SpawnArriving("Pirate", 14, -4);
            return;
        }
        if (!HasNpc("Cyborg") && IsBossDefeated("Plantera"))
        {
            SpawnArriving("Cyborg", -14, 2);
            return;
        }
        if (!HasNpc("GoblinTinkerer") && Persistence.SavedGoblin)
        {
            SpawnArriving("GoblinTinkerer", 9, -9);
            return;
        }
        if (!HasNpc("Mechanic") && Persistence.SavedMech)
        {
            SpawnArriving("Mechanic", -9, 9);
            return;
        }
        if (!HasNpc("Wizard") && Persistence.SavedWizard)
        {
            SpawnArriving("Wizard", 11, -11);
            return;
        }
        if (!HasNpc("Stylist") && Persistence.SavedStylist)
        {
            SpawnArriving("Stylist", 12, 10);
            return;
        }
        if (!HasNpc("Angler") && Persistence.SavedAngler)
        {
            SpawnArriving("Angler", 13, -11);
            return;
        }
        if (!HasNpc("Golfer") && Persistence.SavedGolfer)
        {
            SpawnArriving("Golfer", 15, -6);
            return;
        }
        if (!HasNpc("Tavernkeep") && BartenderRescued)
        {
            SpawnArriving("Tavernkeep", -10, -10);
            return;
        }
        // Vanilla Main.UpdateTime_SpawnTownNPCs town pet spawns: once the license has been
        // used (NPC.boughtCat/Dog/Bunny) the pet moves into a house and prints HasArrived.
        if (!HasNpc("TownCat") && BoughtCat)
        {
            SpawnArrivedPet("TownCat", -5, 5);
            return;
        }
        if (!HasNpc("TownDog") && BoughtDog)
        {
            SpawnArrivedPet("TownDog", 5, 5);
            return;
        }
        if (!HasNpc("TownBunny") && BoughtBunny)
        {
            SpawnArrivedPet("TownBunny", -5, -5);
            return;
        }

        // Vanilla Main.UpdateTime_SpawnTownNPCs remaining town NPC unlocks.
        int townCount = CountTownNpcsForArrivals();
        if (!HasNpc("Painter") &&
            ((WorldPlan.TenthAnniversaryWorld && !WorldPlan.GetGoodWorld) ||
             IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") ||
             IsBossDefeated("SkeletronPrime")))
        {
            SpawnArriving("Painter", -15, -8);
            return;
        }
        if (!HasNpc("DyeTrader") && hasPlayer && townCount >= 4 && PlayerHasDyeForArrival())
        {
            SpawnArriving("DyeTrader", 15, 8);
            return;
        }
        if (!HasNpc("Truffle") && IsHardmode && hasPlayer &&
            Player!.GetActiveBiomes().Contains("Mushroom"))
        {
            SpawnArriving("Truffle", -16, -6);
            return;
        }
        if (!HasNpc("PartyGirl") && townCount >= 20)
        {
            int roll = TownNpcPartyGirlRollOverrideForTest >= 0
                ? TownNpcPartyGirlRollOverrideForTest : GD.RandRange(0, 39);
            if (roll == 0)
            {
                SpawnArriving("PartyGirl", 16, 6);
                return;
            }
        }
        if (!HasNpc("BestiaryGirl") &&
            BestiaryTracker.GetCompletionPercent(ModLoader.Content.Entities, Persistence) >= 0.1f)
        {
            SpawnArriving("BestiaryGirl", 14, 10);
            return;
        }
        if (!HasNpc("Princess") && HasAllPrincessResidents())
        {
            SpawnArriving("Princess", 0, -6);
            return;
        }

        // In Infinite worlds, players building distant settlements (> 72m from existing instances)
        // with valid vacant housing can attract additional instances of unlocked town NPCs.
        if (!WorldPlan.IsBounded && hasPlayer && CheckHousingNear(Player!.GlobalPosition, 10f))
        {
            string[] infiniteCandidates =
            [
                "Guide", "Merchant", "Nurse", "Demolitionist", "ArmsDealer", "Dryad",
                "Clothier", "WitchDoctor", "Steampunker", "Pirate", "Cyborg",
                "GoblinTinkerer", "Mechanic", "Wizard", "Stylist", "Angler", "Golfer", "Tavernkeep",
            ];
            foreach (string candidate in infiniteCandidates)
            {
                if (!IsTownNpcUnlocked(candidate)) continue;
                if (!entities.npcs.TownRosterPolicy.CanSpawnInstance(GetTree(), candidate)) continue;
                if (!entities.npcs.TownRosterPolicy.IsFarFromExistingInstances(GetTree(), candidate, Player.GlobalPosition))
                    continue;
                var spawned = SpawnManager.SpawnTownNpcInstance(candidate, Player.GlobalPosition + new Vector3(2f, 0.5f, -2f));
                if (spawned != null)
                {
                    HousingSystem.TryMoveIn(this, spawned, Player.GlobalPosition, 10f);
                    VanillaChat.AnnounceTownNpcArrival(this, spawned);
                    return;
                }
            }
        }
    }

    private int CountTownNpcsForArrivals()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) ||
                npc.IsDead || npc.IsQueuedForDeletion() || npc.IsBoundTownNpc)
                continue;
            if (npc.TypeId is "OldMan" or "BartenderUnconscious" or "SkeletonMerchant" or
                "TravellingMerchant" or "TravelingMerchant")
                continue;
            count++;
        }
        return count;
    }

    private bool PlayerHasDyeForArrival()
    {
        if (Player == null) return false;
        if (!string.IsNullOrEmpty(Player.AppliedDyeId)) return true;
        foreach (ItemStack stack in Player.Inventory.Main)
        {
            if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            if (PlayerAppearance.IsDyeItem(stack.ItemId) ||
                stack.ItemId is "DyeVat" or "StrangePlant1" or "StrangePlant2" or
                    "StrangePlant3" or "StrangePlant4")
                return true;
        }
        return false;
    }

    private bool HasAllPrincessResidents()
    {
        string[] required =
        [
            "Guide", "Merchant", "Nurse", "ArmsDealer", "Dryad", "Demolitionist",
            "Clothier", "GoblinTinkerer", "Wizard", "Mechanic", "Truffle", "Steampunker",
            "DyeTrader", "PartyGirl", "Cyborg", "Painter", "WitchDoctor", "Pirate",
            "Stylist", "Angler", "TaxCollector", "Tavernkeep", "Golfer", "BestiaryGirl",
        ];
        foreach (string typeId in required)
            if (FindTownNpcByType(typeId) == null) return false;
        return true;
    }

    private bool IsTownNpcUnlocked(string typeId)
    {
        bool hasPlayer = Player != null && GodotObject.IsInstanceValid(Player);
        bool hasMerchant = FindTownNpcByType("Merchant") != null;
        return typeId switch
        {
            "Guide" => !WorldPlan.RemixTerrainActive,
            "Merchant" => hasPlayer && Player!.Inventory.GetTotalCopperValue() >= 5000,
            "Nurse" => hasMerchant && hasPlayer && Player!.EffectiveMaxHealth > 100,
            "Demolitionist" => hasMerchant && hasPlayer &&
                (Player!.Inventory.CountItem("Bomb") > 0 || Player.Inventory.CountItem("Grenade") > 0 ||
                 Player.Inventory.CountItem("Dynamite") > 0),
            "ArmsDealer" => hasPlayer &&
                (Player!.Inventory.CountItem("MusketBall") > 0 || Player.Inventory.CountItem("SilverBullet") > 0 ||
                 Player.Inventory.CountItem("Musket") > 0 || Player.Inventory.CountItem("TheUndertaker") > 0 ||
                 Player.Inventory.CountItem("FlintlockPistol") > 0),
            "Dryad" => IsBossDefeated("EyeOfCthulhu") || IsBossDefeated("EaterOfWorlds") ||
                IsBossDefeated("BrainOfCthulhu") || IsBossDefeated("Skeletron"),
            "Clothier" => IsBossDefeated("Skeletron"),
            "WitchDoctor" => IsBossDefeated("QueenBee"),
            "Steampunker" => IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") || IsBossDefeated("SkeletronPrime"),
            "Pirate" => Persistence.DownedPirates,
            "Cyborg" => IsBossDefeated("Plantera"),
            "GoblinTinkerer" => Persistence.SavedGoblin,
            "Mechanic" => Persistence.SavedMech,
            "Wizard" => Persistence.SavedWizard,
            "Stylist" => Persistence.SavedStylist,
            "Angler" => Persistence.SavedAngler,
            "Golfer" => Persistence.SavedGolfer,
            "Tavernkeep" => BartenderRescued,
            "Painter" => (WorldPlan.TenthAnniversaryWorld && !WorldPlan.GetGoodWorld) ||
                IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") ||
                IsBossDefeated("SkeletronPrime"),
            "DyeTrader" => hasPlayer && CountTownNpcsForArrivals() >= 4 && PlayerHasDyeForArrival(),
            "Truffle" => IsHardmode && hasPlayer && Player!.GetActiveBiomes().Contains("Mushroom"),
            "PartyGirl" => hasPlayer && CountTownNpcsForArrivals() >= 20,
            "BestiaryGirl" => BestiaryTracker.GetCompletionPercent(ModLoader.Content.Entities, Persistence) >= 0.1f,
            "Princess" => HasAllPrincessResidents(),
            _ => false,
        };
    }

}
