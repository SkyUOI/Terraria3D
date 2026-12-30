using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Pumpkin Moon / Frost Moon event engine (vanilla NPC.waveNumber / waveKills /
/// totalInvasionPoints and CheckProgressPumpkinMoon / CheckProgressFrostMoon).
/// Waves 1-19 require increasing points; wave 20 is the endless boss rush. The event ends
/// when night ends. Spawn rosters are weighted per wave and capped per boss like vanilla
/// NPC.SpawnAnNPC's frost/pumpkin moon branches.
/// </summary>
public partial class WorldEventManager
{
    public const int MoonEventMaxWave = 20;

    // NPC.MoonEventRequiredPointsPerWaveLookup[0..20]
    private static readonly int[] MoonEventPointsPerWave =
    [
        0, 25, 40, 50, 80, 100, 160, 180, 200, 250, 300,
        375, 450, 525, 675, 850, 1025, 1325, 1550, 2000, 0,
    ];

    // Vanilla NPC.CheckProgressPumpkinMoon / CheckProgressFrostMoon wave roster tables
    // passed to Lang.GetInvasionWaveText (indexed by wave 1..20).
    private static readonly int[][] PumpkinMoonWaveRosters =
    [
        [],
        [305],
        [326, 305],
        [329, 326],
        [330, 326, 305],
        [315, 329],
        [325, 326, 305],
        [325, 330, 329],
        [315, 330, 329],
        [325, 330, 329, 326, 305],
        [327, 329, 326],
        [325, 330, 326],
        [327, 330],
        [325, 315, 330, 329, 326],
        [327, 325, 315, 330, 329, 326, 305],
        [327, 325, 330, 326, 305],
        [327, 315, 330, 329, 326],
        [327, 325, 315, 330, 329],
        [327, 325, 315, 330],
        [327, 325, 315],
        [327, 325, 315],
    ];

    private static readonly int[][] FrostMoonWaveRosters =
    [
        [],
        [338, 342],
        [338, 350],
        [338, 350, 342, 348],
        [344, 338, 350, 342],
        [344, 338, 350, 348],
        [344, 350, 348, 347],
        [346, 342, 350, 338],
        [346, 347, 350, 348, 351],
        [346, 344, 348, 347, 342],
        [346, 344, 351, 338, 347],
        [345, 352, 338, 342],
        [345, 344, 342, 343, 338],
        [345, 346, 342, 352, 343, 347],
        [345, 346, 344, 343, 351],
        [345, 346, 344, 343, 347],
        [345, 346, 344, 343, 352],
        [345, 346, 344, 343, 351, 347],
        [345, 346, 344, 343, 348, 351],
        [345, 346, 344, 343],
        [345, 346, 344],
    ];

    // Vanilla CheckProgressFrostMoon / CheckProgressPumpkinMoon point tables.
    private static readonly Dictionary<int, float> MoonEventPointValues = new()
    {
        [305] = 1f,
        [306] = 1f,
        [307] = 1f,
        [308] = 1f,
        [309] = 1f,
        [310] = 1f,
        [311] = 1f,
        [312] = 1f,
        [313] = 1f,
        [314] = 1f,
        [315] = 50f,
        [325] = 75f,
        [326] = 2f,
        [327] = 150f,
        [329] = 5f,
        [330] = 10f,
        [338] = 1f,
        [339] = 1f,
        [340] = 1f,
        [341] = 20f,
        [342] = 2f,
        [343] = 18f,
        [344] = 50f,
        [345] = 150f,
        [346] = 100f,
        [347] = 8f,
        [348] = 4f,
        [349] = 4f,
        [350] = 3f,
        [351] = 10f,
        [352] = 5f,
    };

    public bool PumpkinMoonActive { get; private set; }
    public bool FrostMoonActive { get; private set; }
    public bool MoonEventActive => PumpkinMoonActive || FrostMoonActive;
    public string ActiveMoonEvent => PumpkinMoonActive ? "PumpkinMoon" : FrostMoonActive ? "FrostMoon" : string.Empty;
    public int MoonEventWave { get; private set; } = 1;
    public int MoonEventWaveKills { get; private set; }
    public int MoonEventWaveRequired
    {
        get
        {
            if (MoonEventWave < 0 || MoonEventWave >= MoonEventPointsPerWave.Length) return 0;
            return MoonEventPointsPerWave[MoonEventWave];
        }
    }
    public int MoonEventTotalPoints { get; private set; }
    public int MoonEventEnemyCount
    {
        get
        {
            int count = 0;
            var tree = GetTree();
            if (tree == null) return 0;
            foreach (Node node in tree.GetNodesInGroup("moon_event_enemy"))
                if (node is MoonEventEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                    !enemy.IsQueuedForDeletion())
                    count++;
            return count;
        }
    }

    private float _moonSpawnTimer;
    private float _moonEventPointCarry;
    private int _moonEventWaveAnnounced;
    private int _moonScarecrowVariantIndex;
    private int _moonZombieElfVariantIndex;
    // Main.CheckForMoonEventsStartingTemporarySeasons: reaching wave 15 grants the
    // matching seasonal victory day at the following dawn.
    private bool _pumpkinMoonWave15Reached;
    private bool _frostMoonWave15Reached;

    /// <summary>Consume the wave-15 victory flags recorded during a moon event (dawn only).</summary>
    public void ConsumeMoonEventVictoryWaveFlags(out bool pumpkinReachedWave15, out bool frostReachedWave15)
    {
        pumpkinReachedWave15 = _pumpkinMoonWave15Reached;
        frostReachedWave15 = _frostMoonWave15Reached;
        _pumpkinMoonWave15Reached = false;
        _frostMoonWave15Reached = false;
    }

    public bool PumpkinMoonWave15ReachedForTest => _pumpkinMoonWave15Reached;
    public bool FrostMoonWave15ReachedForTest => _frostMoonWave15Reached;

    public bool IsPumpkinMoonBossType(string typeId) =>
        typeId is "MourningWood" or "Pumpking";
    public bool IsFrostMoonBossType(string typeId) =>
        typeId is "Everscream" or "IceQueen" or "SantaNK1";
    public bool IsMoonEventBossType(string typeId) =>
        IsPumpkinMoonBossType(typeId) || IsFrostMoonBossType(typeId);

    public static string MoonBossTypeForNpcId(int npcId) => npcId switch
    {
        325 => "MourningWood",
        327 => "Pumpking",
        344 => "Everscream",
        345 => "IceQueen",
        346 => "SantaNK1",
        _ => string.Empty,
    };

    public static int MoonNpcIdForBossType(string typeId) => typeId switch
    {
        "MourningWood" => 325,
        "Pumpking" => 327,
        "Everscream" => 344,
        "IceQueen" => 345,
        "SantaNK1" => 346,
        _ => 0,
    };

    public void StartPumpkinMoon() => StartMoonEvent("PumpkinMoon");
    public void StartFrostMoon() => StartMoonEvent("FrostMoon");

    public void StartMoonEvent(string moonEvent)
    {
        if (moonEvent is not ("PumpkinMoon" or "FrostMoon")) return;
        if (MainScene?.Network?.IsClient == true) return;
        // The two moon events are mutually exclusive; starting either clears an active
        // Blood Moon / the other moon event. Item-level Old One's Army exclusion lives
        // in Player.TryUseMoonEventSummon / TryPlaceEterniaCrystal, matching vanilla
        // ItemCheck_UseEventItems while still allowing direct test/state setup.
        if (MoonEventActive)
        {
            PumpkinMoonActive = false;
            FrostMoonActive = false;
            CleanupMoonEventHostiles();
        }
        PumpkinMoonActive = moonEvent == "PumpkinMoon";
        FrostMoonActive = moonEvent == "FrostMoon";
        _pumpkinMoonWave15Reached = false;
        _frostMoonWave15Reached = false;
        IsBloodMoon = false;
        if (Cycle != null) Cycle.BloodMoonActive = false;
        MoonEventWave = 1;
        MoonEventWaveKills = 0;
        MoonEventTotalPoints = 0;
        _moonEventPointCarry = 0f;
        _moonSpawnTimer = 0.4f;
        _moonEventWaveAnnounced = 1;
        _moonScarecrowVariantIndex = 0;
        _moonZombieElfVariantIndex = 0;
        AnnounceMoonEventStart();
        GD.Print($"[Event] {moonEvent} started (wave 1)");
    }

    /// <summary>Stop the active moon event (normally at dawn) and clean up event hostiles.</summary>
    public void StopMoonEvent(bool dawn = false)
    {
        if (!MoonEventActive) return;
        bool wasPumpkin = PumpkinMoonActive;
        int score = MoonEventTotalPoints;
        PumpkinMoonActive = false;
        FrostMoonActive = false;
        MoonEventWave = 0;
        MoonEventWaveKills = 0;
        MoonEventTotalPoints = 0;
        _moonEventPointCarry = 0f;
        _moonSpawnTimer = 0f;
        CleanupMoonEventHostiles();
        if (dawn)
            AnnounceMoonEventScore(wasPumpkin, score);
        else
        {
            // Forced stop before dawn does not grant the wave-15 seasonal victory day.
            _pumpkinMoonWave15Reached = false;
            _frostMoonWave15Reached = false;
        }
        GD.Print($"[Event] {(wasPumpkin ? "PumpkinMoon" : "FrostMoon")} ended (score {score})");
    }

    public void ForceStopMoonEventForTest() => StopMoonEvent(dawn: false);

    /// <summary>Capture the active moon event for world_state.json persistence (null when inactive).</summary>
    public MoonEventSaveData? CaptureMoonEventSave()
    {
        if (!MoonEventActive) return null;
        return new MoonEventSaveData
        {
            Active = true,
            EventId = ActiveMoonEvent,
            Wave = MoonEventWave,
            WaveKills = MoonEventWaveKills,
            TotalPoints = MoonEventTotalPoints,
            PointCarry = _moonEventPointCarry,
            SpawnTimer = _moonSpawnTimer,
            WaveAnnounced = _moonEventWaveAnnounced,
            CycleMinutes = Cycle?.Minutes ?? -1.0,
        };
    }

    /// <summary>Resume a saved moon event after WorldPersistence loads world_state.json.</summary>
    public bool RestoreMoonEventSave(MoonEventSaveData? data, Main main)
    {
        if (data == null || !data.Active || main == null) return false;
        if (data.EventId is not ("PumpkinMoon" or "FrostMoon")) return false;
        MainScene ??= main;
        if (Cycle != null && data.CycleMinutes >= 0.0)
            Cycle.SetMinutes(data.CycleMinutes);
        PumpkinMoonActive = data.EventId == "PumpkinMoon";
        FrostMoonActive = data.EventId == "FrostMoon";
        IsBloodMoon = false;
        if (Cycle != null) Cycle.BloodMoonActive = false;
        MoonEventWave = Mathf.Clamp(data.Wave, 1, MoonEventMaxWave);
        _pumpkinMoonWave15Reached = PumpkinMoonActive && MoonEventWave >= 15;
        _frostMoonWave15Reached = FrostMoonActive && MoonEventWave >= 15;
        MoonEventTotalPoints = Mathf.Max(0, data.TotalPoints);
        MoonEventWaveKills = Mathf.Max(0, data.WaveKills);
        if (MoonEventWave < MoonEventMaxWave)
            MoonEventWaveKills = Mathf.Min(MoonEventWaveKills, Mathf.Max(0, MoonEventWaveRequired - 1));
        _moonEventPointCarry = Mathf.Clamp(data.PointCarry, 0f, 0.999f);
        _moonSpawnTimer = data.SpawnTimer > 0f ? Mathf.Clamp(data.SpawnTimer, 0.1f, 2.0f) : 0.5f;
        _moonEventWaveAnnounced = Mathf.Clamp(
            data.WaveAnnounced <= 0 ? MoonEventWave : data.WaveAnnounced, MoonEventWave, MoonEventMaxWave);
        GD.Print($"[Event] Resumed {ActiveMoonEvent} wave {MoonEventWave} " +
            $"({MoonEventWaveKills}/{MoonEventWaveRequired}, total {MoonEventTotalPoints})");
        return true;
    }

    /// <summary>True when the active moon event would capture no save data.</summary>
    public bool CaptureMoonEventSaveIsNullForTest() => CaptureMoonEventSave() == null;

    /// <summary>
    /// Regression helper: capture active state, stop/clear it, restore at saved time and
    /// return whether restoration succeeded. State is clamped exactly like a real reload.
    /// </summary>
    public bool MoonEventSaveRoundTripForTest()
    {
        var data = CaptureMoonEventSave();
        if (data == null || string.IsNullOrEmpty(data.EventId)) return false;
        ForceStopMoonEventForTest();
        if (CaptureMoonEventSave() != null) return false;
        if (Cycle != null) Cycle.SetMinutes(600.0);
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        return main != null && RestoreMoonEventSave(data, main);
    }

    /// <summary>
    /// Apply the host-authoritative moon event state to a multiplayer client. Clients never
    /// advance waves or spawn event enemies locally; snapshots keep HUD and state in sync.
    /// </summary>
    public void ApplyMoonEventNetworkSnapshot(string activeMoonEvent, int wave, int waveKills, int totalPoints)
    {
        string active = activeMoonEvent ?? string.Empty;
        if (active is not ("PumpkinMoon" or "FrostMoon"))
        {
            if (MoonEventActive)
                CleanupMoonEventHostiles();
            PumpkinMoonActive = false;
            FrostMoonActive = false;
            MoonEventWave = 0;
            MoonEventWaveKills = 0;
            MoonEventTotalPoints = 0;
            _moonEventPointCarry = 0f;
            _moonSpawnTimer = 0f;
            return;
        }
        PumpkinMoonActive = active == "PumpkinMoon";
        FrostMoonActive = active == "FrostMoon";
        MoonEventWave = Mathf.Clamp(wave, 1, MoonEventMaxWave);
        MoonEventWaveKills = Mathf.Max(0, waveKills);
        MoonEventTotalPoints = Mathf.Max(0, totalPoints);
        _moonEventPointCarry = 0f;
        _moonSpawnTimer = 0f;
    }

    private void AnnounceMoonEventStart()
    {
        // Player.ItemCheck_UseEventItems: Main.NewText(misc[31/34], ChatColors.World)
        // followed by Main.startPumpkinMoon/startSnowMoon's wave 1 ChatColors.BossOrEvent line.
        int[] waveOne = PumpkinMoonActive ? PumpkinMoonWaveRosters[1] : FrostMoonWaveRosters[1];
        VanillaChat.SayWorld(MainScene, PumpkinMoonActive ? "Legacy.LegacyMisc.31" : "Legacy.LegacyMisc.34");
        VanillaChat.Push(MainScene, VanillaChat.InvasionWaveText(1, waveOne), VanillaChat.BossOrEvent);
    }

    private void AnnounceMoonEventWave()
    {
        if (!MoonEventActive) return;
        int wave = Math.Clamp(MoonEventWave, 2, MoonEventMaxWave);
        var rosters = PumpkinMoonActive ? PumpkinMoonWaveRosters : FrostMoonWaveRosters;
        int[] ids = rosters[wave];
        // NPC.CheckProgressPumpkinMoon/FrostMoon passes -1 on wave 19 -> "Final Wave" for wave 20.
        string text = VanillaChat.InvasionWaveText(wave == MoonEventMaxWave ? -1 : wave, ids);
        VanillaChat.Push(MainScene, text, VanillaChat.BossOrEvent);
    }

    private void AnnounceMoonEventScore(bool pumpkin, int score)
    {
        // Main.CheckForMoonEventsScoreDisplay: ChatColors.BossOrEvent (not gold).
        VanillaChat.SayBossOrEvent(MainScene, pumpkin ? "Main.Misc.PumpkinMoonScore" : "Main.Misc.FrostMoonScore", score);
    }

    private void CleanupMoonEventHostiles()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("moon_event_enemy"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("moon_projectile"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("moon_event_boss"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
    }

    private void TickMoonEvent(float dt)
    {
        if (!MoonEventActive) return;
        if (MainScene?.Network?.IsClient == true) return;
        if (Cycle != null && !Cycle.IsNight)
        {
            StopMoonEvent(dawn: true);
            return;
        }
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        _moonSpawnTimer -= dt;
        if (_moonSpawnTimer > 0f) return;
        float t = Mathf.Clamp((MoonEventWave - 1) / 19f, 0f, 1f);
        _moonSpawnTimer = Mathf.Lerp(0.85f, 0.32f, t);
        int cap = MoonEventWave >= 15 ? 18 : 14;
        if (CountAliveMoonEventEnemies() >= cap) return;
        SpawnMoonEventEnemyAtWave(player.GlobalPosition, MoonEventWave);
    }

    private int CountAliveMoonEventEnemies()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("moon_event_enemy"))
            if (node is MoonEventEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion())
                count++;
        // Bosses count as one slot each, mirroring the vanilla reachedInvasionBossCap check.
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead && !boss.IsQueuedForDeletion() &&
                IsMoonEventBossType(boss.TypeId))
                count++;
        return count;
    }

    private int CountMoonBoss(string bossTypeId)
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead && !boss.IsQueuedForDeletion() &&
                boss.TypeId == bossTypeId)
                count++;
        return count;
    }

    private static void AddWeighted(List<(int Id, int Weight)> pool, int npcId, int weight)
    {
        if (weight <= 0) return;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].Id != npcId) continue;
            pool[i] = (npcId, pool[i].Weight + weight);
            return;
        }
        pool.Add((npcId, weight));
    }

    private List<(int Id, int Weight)> BuildMoonEventPool(int wave)
    {
        var pool = new List<(int Id, int Weight)>();
        if (PumpkinMoonActive)
        {
            // Vanilla NPC.TrySpawnAnNPC pumpkin moon cumulative roll probabilities,
            // approximated with integer weights (weights sum need not match 100).
            switch (Mathf.Clamp(wave, 1, MoonEventMaxWave))
            {
                case 1: AddWeighted(pool, 305, 1); break;
                case 2: AddWeighted(pool, 326, 1); AddWeighted(pool, 305, 2); break;
                case 3: AddWeighted(pool, 329, 1); AddWeighted(pool, 326, 2); break;
                case 4: AddWeighted(pool, 330, 1); AddWeighted(pool, 326, 4); AddWeighted(pool, 305, 4); break;
                case 5: AddWeighted(pool, 315, 1); AddWeighted(pool, 329, 9); break;
                case 6: AddWeighted(pool, 325, 1); AddWeighted(pool, 326, 3); AddWeighted(pool, 305, 3); break;
                case 7: AddWeighted(pool, 325, 2); AddWeighted(pool, 330, 3); AddWeighted(pool, 329, 9); break;
                case 8: AddWeighted(pool, 315, 1); AddWeighted(pool, 330, 2); AddWeighted(pool, 329, 5); break;
                case 9:
                    AddWeighted(pool, 325, 2); AddWeighted(pool, 330, 2); AddWeighted(pool, 329, 3);
                    AddWeighted(pool, 326, 6); AddWeighted(pool, 305, 6); break;
                case 10: AddWeighted(pool, 327, 1); AddWeighted(pool, 329, 3); AddWeighted(pool, 305, 6); break;
                case 11: AddWeighted(pool, 325, 1); AddWeighted(pool, 330, 2); AddWeighted(pool, 326, 4); break;
                case 12: AddWeighted(pool, 327, 1); AddWeighted(pool, 330, 4); break;
                case 13:
                    AddWeighted(pool, 325, 2); AddWeighted(pool, 315, 1); AddWeighted(pool, 330, 2);
                    AddWeighted(pool, 329, 3); AddWeighted(pool, 326, 6); break;
                case 14:
                    AddWeighted(pool, 327, 2); AddWeighted(pool, 325, 3); AddWeighted(pool, 315, 2);
                    AddWeighted(pool, 330, 2); AddWeighted(pool, 329, 2); AddWeighted(pool, 326, 4);
                    AddWeighted(pool, 305, 8); break;
                case 15:
                    AddWeighted(pool, 327, 2); AddWeighted(pool, 325, 3); AddWeighted(pool, 330, 3);
                    AddWeighted(pool, 326, 4); AddWeighted(pool, 305, 8); break;
                case 16:
                    AddWeighted(pool, 327, 2); AddWeighted(pool, 315, 2); AddWeighted(pool, 330, 3);
                    AddWeighted(pool, 329, 5); AddWeighted(pool, 326, 10); break;
                case 17:
                    AddWeighted(pool, 327, 2); AddWeighted(pool, 325, 2); AddWeighted(pool, 315, 2);
                    AddWeighted(pool, 330, 3); AddWeighted(pool, 329, 6); break;
                case 18:
                    AddWeighted(pool, 327, 2); AddWeighted(pool, 325, 2); AddWeighted(pool, 315, 2);
                    AddWeighted(pool, 330, 8); break;
                case 19:
                    AddWeighted(pool, 327, 1); AddWeighted(pool, 325, 1); AddWeighted(pool, 315, 3); break;
                default:
                    AddWeighted(pool, 327, 3); AddWeighted(pool, 325, 2); AddWeighted(pool, 315, 1); break;
            }
        }
        else if (FrostMoonActive)
        {
            switch (Mathf.Clamp(wave, 1, MoonEventMaxWave))
            {
                case 1: AddWeighted(pool, 342, 1); AddWeighted(pool, 338, 2); break;
                case 2: AddWeighted(pool, 350, 1); AddWeighted(pool, 338, 2); break;
                case 3:
                    AddWeighted(pool, 348, 1); AddWeighted(pool, 350, 2);
                    AddWeighted(pool, 342, 2); AddWeighted(pool, 338, 4); break;
                case 4:
                    AddWeighted(pool, 344, 1); AddWeighted(pool, 350, 2);
                    AddWeighted(pool, 342, 2); AddWeighted(pool, 338, 4); break;
                case 5:
                    AddWeighted(pool, 344, 1); AddWeighted(pool, 350, 2);
                    AddWeighted(pool, 348, 1); AddWeighted(pool, 338, 6); break;
                case 6:
                    AddWeighted(pool, 344, 1); AddWeighted(pool, 347, 2);
                    AddWeighted(pool, 348, 3); AddWeighted(pool, 350, 3); break;
                case 7:
                    AddWeighted(pool, 346, 1); AddWeighted(pool, 342, 3);
                    AddWeighted(pool, 350, 2); AddWeighted(pool, 338, 5); break;
                case 8:
                    AddWeighted(pool, 346, 2); AddWeighted(pool, 351, 2); AddWeighted(pool, 348, 5);
                    AddWeighted(pool, 347, 3); AddWeighted(pool, 350, 7); break;
                case 9:
                    AddWeighted(pool, 346, 2); AddWeighted(pool, 344, 2); AddWeighted(pool, 348, 8);
                    AddWeighted(pool, 347, 3); AddWeighted(pool, 342, 5); break;
                case 10:
                    AddWeighted(pool, 346, 2); AddWeighted(pool, 344, 2); AddWeighted(pool, 351, 3);
                    AddWeighted(pool, 348, 5); AddWeighted(pool, 347, 3); AddWeighted(pool, 338, 6); break;
                case 11:
                    AddWeighted(pool, 345, 2); AddWeighted(pool, 352, 3);
                    AddWeighted(pool, 342, 8); AddWeighted(pool, 338, 8); break;
                case 12:
                    AddWeighted(pool, 345, 2); AddWeighted(pool, 344, 2); AddWeighted(pool, 343, 2);
                    AddWeighted(pool, 342, 5); AddWeighted(pool, 338, 9); break;
                case 13:
                    AddWeighted(pool, 345, 2); AddWeighted(pool, 346, 2); AddWeighted(pool, 352, 6);
                    AddWeighted(pool, 343, 2); AddWeighted(pool, 342, 3); AddWeighted(pool, 347, 6); break;
                case 14:
                    AddWeighted(pool, 345, 1); AddWeighted(pool, 346, 1);
                    AddWeighted(pool, 344, 1); AddWeighted(pool, 343, 2); break;
                case 15:
                    AddWeighted(pool, 345, 2); AddWeighted(pool, 346, 2); AddWeighted(pool, 344, 2);
                    AddWeighted(pool, 347, 5); AddWeighted(pool, 343, 10); break;
                case 16:
                    AddWeighted(pool, 345, 1); AddWeighted(pool, 346, 1); AddWeighted(pool, 344, 1);
                    AddWeighted(pool, 352, 4); AddWeighted(pool, 343, 3); break;
                case 17:
                    AddWeighted(pool, 345, 1); AddWeighted(pool, 346, 1); AddWeighted(pool, 344, 1);
                    AddWeighted(pool, 347, 2); AddWeighted(pool, 351, 3); AddWeighted(pool, 343, 3); break;
                case 18:
                    AddWeighted(pool, 345, 2); AddWeighted(pool, 346, 2); AddWeighted(pool, 344, 1);
                    AddWeighted(pool, 348, 5); AddWeighted(pool, 351, 3); AddWeighted(pool, 343, 6); break;
                case 19:
                    AddWeighted(pool, 345, 1); AddWeighted(pool, 346, 1);
                    AddWeighted(pool, 344, 1); AddWeighted(pool, 343, 8); break;
                default:
                    AddWeighted(pool, 345, 1); AddWeighted(pool, 346, 1); AddWeighted(pool, 344, 1); break;
            }
        }
        return pool;
    }

    private int CountMoonEventEnemyByNpc(int npcId)
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("moon_event_enemy"))
            if (node is MoonEventEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() && enemy.NpcId == npcId)
                count++;
        return count;
    }

    // Vanilla NPC.Spawner.reachedInvasionBossCap for a single player:
    // defaultMaxSpawns(5) * (2 + 0.3 * players) = 11 npcSlots.
    private const int MoonEventBossSlotCap = 11;

    private int MoonEventBossSlotsInUse()
    {
        int slots = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is not Boss boss || !GodotObject.IsInstanceValid(boss) || boss.IsDead ||
                boss.IsQueuedForDeletion()) continue;
            slots += boss.TypeId switch
            {
                "Pumpking" or "IceQueen" => 5,
                "SantaNK1" => 4,
                "MourningWood" or "Everscream" => 3,
                _ => 0,
            };
        }
        slots += CountMoonEventEnemyByNpc(315);
        return slots;
    }

    private int MoonBossTypeCap(string bossType, int wave)
    {
        if (bossType == "MourningWood") return 2;
        if (bossType == "Pumpking") return wave >= 16 ? 2 : 1;
        if (bossType == "Everscream") return wave switch
        {
            <= 5 => 1,
            6 => 2,
            9 => 1,
            10 => 2,
            12 or 14 => 1,
            15 => 3,
            16 => 4,
            17 => 5,
            18 => 6,
            _ => 7,
        };
        if (bossType == "IceQueen") return wave <= 15 ? 1 : wave <= 17 ? 2 : wave == 18 ? 3 : 4;
        if (bossType == "SantaNK1") return wave <= 14 ? 1 : wave <= 16 ? 2 : wave == 17 ? 3 : wave == 18 ? 4 : 5;
        return 0;
    }

    private bool MoonBossAllowed(int npcId, int wave)
    {
        if (npcId == 315)
        {
            int horsemanCap = wave == 19 ? 5 : wave >= 18 ? 3 : wave == 14 ? 1 : 2;
            if (CountMoonEventEnemyByNpc(315) >= horsemanCap) return false;
            // Headless Horseman counts as one npcSlot toward the wave 20 boss cap.
            return !(wave >= 20 && MoonEventBossSlotsInUse() >= MoonEventBossSlotCap);
        }
        string typeId = MoonBossTypeForNpcId(npcId);
        if (string.IsNullOrEmpty(typeId)) return true;
        if (CountMoonBoss(typeId) >= MoonBossTypeCap(typeId, wave)) return false;
        if (wave >= 20 && MoonEventBossSlotsInUse() >= MoonEventBossSlotCap) return false;
        return true;
    }

    private int RollMoonEventNpcId(int wave)
    {
        var pool = BuildMoonEventPool(Mathf.Clamp(wave, 1, MoonEventMaxWave));
        if (pool.Count == 0) return 0;
        // Try a few times to respect boss caps, falling back to auxiliary spawns.
        int total = 0;
        foreach (var entry in pool) total += entry.Weight;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            int roll = GD.RandRange(0, Mathf.Max(0, total - 1));
            int picked = pool[0].Id;
            foreach (var entry in pool)
            {
                if (roll < entry.Weight)
                {
                    picked = entry.Id;
                    break;
                }
                roll -= entry.Weight;
            }
            if (MoonBossAllowed(picked, wave)) return picked;
        }
        // Vanilla wave 20 spawns bosses only and stops once the boss npcSlot cap is reached.
        if (wave >= MoonEventMaxWave) return 0;
        // Fallback auxiliary for the current event.
        int[] fallback = PumpkinMoonActive ? [305, 326, 329, 330] : [338, 342, 350, 348, 347];
        return fallback[GD.RandRange(0, fallback.Length - 1)];
    }

    private void SpawnMoonEventEnemyAtWave(Vector3 around, int wave)
    {
        int npcId;
        // Vanilla Frost Moon rolls a 1/30 Present Mimic (cap 4 alive) before wave selection.
        if (FrostMoonActive && CountMoonEventEnemyByNpc(341) < 4 && GD.RandRange(0, 29) == 0)
            npcId = 341;
        else
            npcId = RollMoonEventNpcId(wave);
        if (npcId <= 0) return;
        // Vanilla NPC.SpawnAnNPC rolls Main.rand.Next(305, 315) for Scarecrow variants and
        // Main.rand.Next(338, 341) for Zombie Elf variants. Cycle through each family so
        // every authentic variant appears (starting at base 305/338 for deterministic runs).
        if (npcId is >= 305 and <= 314)
        {
            npcId = 305 + (_moonScarecrowVariantIndex % 10);
            _moonScarecrowVariantIndex++;
        }
        else if (npcId is >= 338 and <= 340)
        {
            npcId = 338 + (_moonZombieElfVariantIndex % 3);
            _moonZombieElfVariantIndex++;
        }
        if (!MoonEventEnemy.Info.ContainsKey(npcId))
            npcId = PumpkinMoonActive ? 305 : 338;
        Vector3 pos = MoonEventSpawnPoint(around, npcId);
        string bossType = MoonBossTypeForNpcId(npcId);
        if (!string.IsNullOrEmpty(bossType))
        {
            var boss = MainScene?.SpawnManager?.SpawnBossAt(bossType, pos);
            if (boss != null)
            {
                boss.AddToGroup("moon_event_boss");
                GD.Print($"[Event] Moon event spawned boss {bossType} (wave {wave})");
            }
            return;
        }
        var enemy = MoonEventEnemy.Spawn(MainScene, npcId, pos);
        if (enemy != null)
            enemy.AddToGroup("moon_event_enemy");
    }

    private static Vector3 MoonEventSpawnPoint(Vector3 around, int npcId)
    {
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float dist = (float)GD.RandRange(8.0f, 13.0f);
        bool flying = MoonEventEnemy.IsFlyingNpc(npcId);
        return around + new Vector3(Mathf.Cos(angle) * dist, flying ? (float)GD.RandRange(2.4f, 4.2f) : 0.25f,
            Mathf.Sin(angle) * dist);
    }

    /// <summary>Weighted npc roster (id:weight) for a wave, exposed for regression tests.</summary>
    public string DescribeMoonEventPoolForTest(int wave)
    {
        if (!MoonEventActive) return string.Empty;
        var pool = BuildMoonEventPool(Mathf.Clamp(wave, 1, MoonEventMaxWave));
        var parts = new List<string>();
        foreach (var entry in pool) parts.Add($"{entry.Id}:{entry.Weight}");
        return string.Join(",", parts);
    }

    public void SpawnMoonEventWaveForTest()
    {
        if (MainScene?.Player != null)
            SpawnMoonEventEnemyAtWave(MainScene.Player.GlobalPosition, MoonEventWave);
    }

    public MoonEventEnemy? SpawnMoonEventEnemyForTest(int npcId, Vector3 worldPos)
    {
        var enemy = MoonEventEnemy.Spawn(MainScene, npcId, worldPos);
        if (enemy != null)
            enemy.AddToGroup("moon_event_enemy");
        return enemy;
    }

    public Boss? SpawnMoonEventBossForTest(string typeId, Vector3 worldPos)
    {
        var boss = MainScene?.SpawnManager?.SpawnBossAt(typeId, worldPos);
        if (boss != null)
            boss.AddToGroup("moon_event_boss");
        return boss;
    }

    public void NotifyMoonEventEnemyKilled(int npcId)
    {
        if (!MoonEventActive) return;
        if (MoonEventPointValues.TryGetValue(npcId, out float points))
            AddMoonEventPoints(points);
    }

    public void NotifyMoonEventBossKilled(string bossType)
    {
        if (!MoonEventActive) return;
        int npcId = MoonNpcIdForBossType(bossType);
        if (npcId <= 0) return;
        if (MoonEventPointValues.TryGetValue(npcId, out float points))
            AddMoonEventPoints(points);
    }

    public void AddMoonEventPointsForTest(int basePoints) => AddMoonEventPoints(basePoints);

    public void SetMoonEventWaveForTest(int wave)
    {
        MoonEventWave = Mathf.Clamp(wave, 1, MoonEventMaxWave);
        MoonEventWaveKills = 0;
        _moonEventPointCarry = 0f;
    }

    public void CompleteMoonEventWaveForTest()
    {
        if (!MoonEventActive) return;
        AddMoonEventPoints(Mathf.Max(1, MoonEventWaveRequired - MoonEventWaveKills));
    }

    private float MoonEventDifficultyScalar()
    {
        string difficulty = MainScene?.WorldDifficulty ?? "Classic";
        return difficulty switch
        {
            "Master" or "Legendary" => 2.5f,
            "Expert" => 2f,
            _ => 1f,
        };
    }

    private void AddMoonEventPoints(float basePoints)
    {
        if (!MoonEventActive || basePoints <= 0f) return;
        float points = basePoints * MoonEventDifficultyScalar();
        _moonEventPointCarry += points;
        int whole = (int)Math.Floor(_moonEventPointCarry);
        if (whole <= 0) return;
        _moonEventPointCarry -= whole;
        MoonEventWaveKills += whole;
        MoonEventTotalPoints += whole;
        if (MoonEventWave < MoonEventMaxWave && MoonEventWaveRequired > 0 &&
            MoonEventWaveKills >= MoonEventWaveRequired)
        {
            MoonEventWave++;
            MoonEventWaveKills = 0;
            _moonEventPointCarry = 0f;
            if (MoonEventWave >= 15)
            {
                if (PumpkinMoonActive) _pumpkinMoonWave15Reached = true;
                if (FrostMoonActive) _frostMoonWave15Reached = true;
            }
            AnnounceMoonEventWave();
            if (MoonEventWave > _moonEventWaveAnnounced)
                _moonEventWaveAnnounced = MoonEventWave;
            GD.Print($"[Event] Moon event advanced to wave {MoonEventWave}");
        }
    }
}
