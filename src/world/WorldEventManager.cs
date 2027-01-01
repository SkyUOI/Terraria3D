using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Terraria Weather &amp; World Event scheduler: Rain (with 3D falling rain streaks),
/// Blood Moon (crimson sky + boosted spawns), Slime Rain (falling slimes -> King Slime),
/// Invasions (Goblin Army / Solar Eclipse) and the Old One's Army wave engine
/// (Tier 1 Dark Mage and Tier 2 Ogre; Tier 3 keeps the direct Betsy finale).
/// </summary>
public partial class WorldEventManager : Node3D
{
    public bool IsRaining { get; private set; }
    public bool IsBloodMoon { get; private set; }
    public bool IsSolarEclipse { get; private set; }
    public bool IsPartyActive { get; private set; }
    public int PartyDaysOnCooldown { get; private set; }
    public float PartyNaturalRollOverrideForTest { get; set; } = -1f;
    public int PartyBalloonCount => _weatherOverlay?.PartyBalloonCount ?? 0;
    public float EclipseLight { get; private set; }
    public int HardmodeOverrideForTest { get; set; } = -1;
    public float BestiaryCompletionOverrideForTest { get; set; } = -1f;
    public int GolferScoreOverrideForTest { get; set; } = 0;
    public float EclipseNaturalRollOverrideForTest { get; set; } = -1f;
    public float BloodMoonNaturalRollOverrideForTest { get; set; } = -1f;
    public float InvasionNaturalRollOverrideForTest { get; set; } = -1f;
    public string EclipseSpawnTypeOverrideForTest { get; set; } = string.Empty;
    public string BloodMoonSpawnTypeOverrideForTest { get; set; } = string.Empty;
    public bool MeteorSpawnPending { get; private set; }
    public float MeteorNaturalRollOverrideForTest { get; set; } = -1f;
    public bool MeteorDropBlockedForTest { get; set; }
    public int MeteorLandingCount { get; private set; }
    public Vector3I LastMeteorCenter { get; private set; }
    public Vector3I LastMeteorSampleCell { get; private set; }
    public int LastMeteorBlockCount { get; private set; }
    public bool IsSlimeRain { get; private set; }
    public float BloodMoonPostProcessAlpha => Cycle?.BloodMoonFogBlend ?? 0f;
    public float EclipsePostProcessDarkness => Cycle?.EclipseDarknessBlend ?? 0f;
    public float BlackoutPostProcessAlpha => Cycle?.BlackoutBlend ?? 0f;
    public float EclipseOverlayAlpha => _weatherOverlay?.EclipseOverlayAlpha ?? 0f;
    public float BloodMoonOverlayAlpha => _weatherOverlay?.BloodMoonOverlayAlpha ?? 0f;
    public float BlackoutOverlayAlpha => _weatherOverlay?.BlackoutOverlayAlpha ?? 0f;
    public bool BlackoutOverlayActive => _weatherOverlay?.HasBlackoutPostProcess == true;
    public string ActiveInvasion { get; private set; } = string.Empty;
    public int InvasionProgress { get; private set; }
    public int InvasionSize { get; private set; }
    public int InvasionSizeStart { get; private set; }
    public int InvasionKills => Math.Max(0, InvasionSizeStart - InvasionSize);
    public int SlimeRainKills { get; private set; }
    public float SlimeRainTimeLeft => _slimeRainTimeLeft;
    public float SlimeRainCooldown => _slimeRainCooldown;
    public int SlimeRainKillThreshold => MainScene?.IsBossDefeated("KingSlime") == true ? 75 : 150;
    public int SlimeSkyCount => _weatherOverlay?.SkySlimeCount ?? 0;
    public float SlimeRainNaturalRollOverrideForTest { get; set; } = -1f;
    public int InvasionEnemiesSpawned { get; private set; }
    public int OldOnesArmyTier { get; private set; } = 3;
    public bool LastInvasionLost { get; private set; }
    public bool AutoWeatherEnabled { get; set; } = true;

    // Old One's Army wave tracker (Tier 1 / Tier 2; Tier 3 keeps direct Betsy).
    public int OldOnesArmyWave { get; private set; } = 1;
    public int OldOnesArmyWaveKills { get; private set; }
    public int OldOnesArmyRequiredKills { get; private set; }
    public int OldOnesArmyTotalKills { get; private set; }
    public bool OldOnesArmyBetweenWaves { get; private set; }
    public float OldOnesArmyWaveDelayLeft { get; private set; }
    public bool OldOnesArmyBossSpawned { get; private set; }
    public bool OldOnesArmyLostThisRun { get; private set; }
    public bool OldOnesArmyWonThisRun { get; private set; }
    public bool OldOnesArmyEnemySpawningIsOnHold =>
        _oldOnesArmyInitialHoldLeft > 0f || OldOnesArmyBetweenWaves ||
        _dd2ReportLossHoldLeft > 0f;
    public int OldOnesArmyLaneSpawnRate => (int)Math.Round(SpawnIntervalSeconds() * 60.0);
    public int EtherianManaQuota => _etherianManaToDrop;
    public int EtherianManaDropped => _etherianManaDropped;

    public const float OldOnesArmyWaveDelaySeconds = 30f;

    private static readonly int[] Tier1WaveKills = [0, 60, 80, 100, 120, 140];
    private static readonly int[] Tier2WaveKills = [0, 60, 80, 100, 120, 140, 180, 220];
    private static readonly int[] Tier3WaveKills = [0, 60, 80, 100, 120, 140, 180, 100];
    private static readonly double[] Tier1SpawnRates = [0, 90, 60, 55, 50, 40];
    private static readonly double[] Tier2SpawnRates = [0, 90, 70, 60, 55, 50, 45, 42];
    private static readonly double[] Tier3SpawnRates = [0, 85, 75, 60, 60, 55, 60, 90];
    // Vanilla DD2Event.GetEnemiesForWave tables (identical to VanillaChat.Dd2WaveText).
    private static readonly int[][] Tier1Rosters =
    [
        [], [552], [552, 555], [552, 555, 561], [552, 555, 561, 558], [552, 555, 561, 558, 564],
    ];
    private static readonly int[][] Tier2Rosters =
    [
        [], [553, 562], [553, 562, 572], [553, 556, 562, 559, 572],
        [553, 559, 570, 572, 562], [553, 556, 559, 572, 574, 570],
        [553, 556, 562, 559, 568, 570, 572, 574],
        [553, 556, 572, 559, 568, 574, 570, 576],
    ];
    private static readonly int[][] Tier3Rosters =
    [
        [], [554, 557, 563], [554, 557, 563, 573, 578],
        [554, 563, 560, 573, 571],
        [554, 560, 571, 573, 563, 575, 565],
        [554, 557, 573, 575, 571, 569, 577],
        [554, 557, 563, 578, 569, 571, 577, 565],
        [554, 557, 563, 569, 571, 551],
    ];

    private const int Dd2EnemyCap = 18;
    private float _dd2ReportLossHoldLeft;
    private bool _t3DarkMageSpawned;
    private bool _t3OgreSpawned;
    // Vanilla DD2Event crystal drop pacing (_crystalsDropping_*).
    private int _etherianManaLastWave;
    private int _etherianManaToDrop;
    private int _etherianManaDropped;

    // Client-side Old One's Army visual mirrors (host snapshots drive these).
    private const int Dd2VisualSnapshotVersion = 1;
    private EterniaCrystal? _networkDd2Crystal;
    private readonly Dictionary<bool, Dd2LanePortal> _networkDd2Portals = [];
    private readonly Dictionary<long, Dd2SentryTower> _networkDd2Towers = [];
    private long _localDd2TowerNetId;
    public int Dd2VisualApplyCount { get; private set; }
    public int Dd2PortalSpawnEffects { get; private set; }
    public bool HasDd2NetworkCrystal => _networkDd2Crystal != null &&
        GodotObject.IsInstanceValid(_networkDd2Crystal) && !_networkDd2Crystal.IsQueuedForDeletion();
    public EterniaCrystal? Dd2NetworkCrystal => HasDd2NetworkCrystal ? _networkDd2Crystal : null;
    public int Dd2NetworkPortalCount
    {
        get
        {
            int count = 0;
            foreach (var portal in _networkDd2Portals.Values)
                if (portal != null && GodotObject.IsInstanceValid(portal) && !portal.IsQueuedForDeletion()) count++;
            return count;
        }
    }
    public int Dd2NetworkTowerProxyCount
    {
        get
        {
            int count = 0;
            foreach (var tower in _networkDd2Towers.Values)
                if (tower != null && GodotObject.IsInstanceValid(tower) && !tower.IsQueuedForDeletion()) count++;
            return count;
        }
    }

    public Main? MainScene { get; set; }
    public DayCycle? Cycle { get; set; }

    private Node3D _rainContainer = null!;
    private float _slimeDropTimer;
    private float _slimeRainTimeLeft;
    private float _slimeRainCooldown;
    // Vanilla Main.slimeWarningTime / slimeWarningDelay = 420 ticks (7 s).
    private const float SlimeWarningDelaySeconds = 7f;
    private float _slimeWarningTimeLeft;
    private double _lastCycleMinutes = -1;
    private const float SlimeRainMinSeconds = 540f;
    private const float SlimeRainMaxSeconds = 900f;
    private const float SlimeRainCooldownMinSeconds = 5040f;
    private const float SlimeRainCooldownMaxSeconds = 10080f;
    private float _invasionSpawnTimer;
    private bool _wasNight;
    private bool _eocKilledToday;
    private bool _wofKilledToday;

    /// <summary>Vanilla NPC.EoCKilledToday / WoFKilledToday (Badger's Hat daily flags).</summary>
    public bool EoCKilledTodayForTest => _eocKilledToday;
    public bool WoFKilledTodayForTest => _wofKilledToday;

    public override void _Ready()
    {
        base._Ready();
        _rainContainer = new Node3D { Name = "RainStreaks", Visible = false };
        AddChild(_rainContainer);
        BuildRainStreakPool();
        BuildWeatherAtmosphere();
        BuildLanternNight();
        BuildMeteorShower();
        BuildFallenStars();
    }

    /// <summary>
    /// Admin/test convenience matching the old bool rain toggle: starts a deterministic
    /// medium rain (maxRaining 0.5, above vanilla StormMaxRain) or stops rain immediately.
    /// </summary>
    public void SetRain(bool active)
    {
        if (active)
            StartRainInternal(instant: true, strengthOverride: 0.5f,
                guaranteeCoinRain: false, allowCoinRain: false);
        else
            StopRain(instant: true);
    }

    /// <summary>
    /// Apply the host-authoritative clock/weather/event snapshot on a multiplayer client.
    /// Clients stop advancing automatic weather and invasion spawning locally; the host
    /// broadcasts periodic snapshots instead.
    /// </summary>
    public void ApplyNetworkSnapshot(
        double minutes,
        bool timeFrozen,
        bool raining,
        bool bloodMoon,
        bool slimeRain,
        int slimeRainKills,
        string activeInvasion,
        int invasionProgress,
        string activeMoonEvent = "",
        int moonEventWave = 0,
        int moonEventKills = 0,
        int moonEventTotalPoints = 0)
    {
        if (Cycle != null)
        {
            Cycle.SetMinutes(minutes);
            Cycle.TimeFrozen = timeFrozen;
        }
        AutoWeatherEnabled = false;
        ApplyNetworkRainFlag(raining);
        IsBloodMoon = bloodMoon;
        if (Cycle != null) Cycle.BloodMoonActive = bloodMoon;
        IsSlimeRain = slimeRain;
        SlimeRainKills = slimeRainKills;
        if (slimeRain && _slimeRainTimeLeft <= 0f)
            _slimeRainTimeLeft = SlimeRainMaxSeconds;
        ActiveInvasion = string.IsNullOrEmpty(activeInvasion) ? string.Empty : activeInvasion;
        InvasionProgress = Mathf.Clamp(invasionProgress, 0, 100);
        SyncMartianNetworkState(ActiveInvasion, InvasionProgress);
        SyncPirateNetworkState(ActiveInvasion, InvasionProgress);
        SyncFrostLegionNetworkState(ActiveInvasion, InvasionProgress);
        ApplyMoonEventNetworkSnapshot(activeMoonEvent, moonEventWave, moonEventKills, moonEventTotalPoints);
    }

    /// <summary>Apply additional host-authoritative weather/event flags from snapshots.</summary>
    public void ApplyNetworkEventFlags(bool solarEclipse, bool partyActive)
    {
        IsSolarEclipse = solarEclipse;
        IsPartyActive = partyActive;
    }

    /// <summary>
    /// Apply host-authoritative Old One's Army wave metadata from ClientWorldSnapshot and,
    /// when a serialized visual blob is provided, reconcile crystal/portal/sentry proxies.
    /// </summary>
    public void ApplyOldOnesArmyNetworkState(
        int activeOldOnesArmy,
        int oldOnesTier,
        int oldOnesWave,
        int oldOnesWaveKills,
        int oldOnesRequiredKills,
        bool oldOnesBetweenWaves,
        float oldOnesDelayLeft,
        bool oldOnesBossSpawned,
        byte[]? dd2VisualData)
    {
        if (activeOldOnesArmy > 0 && oldOnesTier > 0)
        {
            OldOnesArmyTier = Mathf.Clamp(oldOnesTier, 1, 3);
            OldOnesArmyWave = Mathf.Max(1, oldOnesWave);
            OldOnesArmyRequiredKills = Mathf.Max(1, oldOnesRequiredKills);
            OldOnesArmyWaveKills = Mathf.Clamp(oldOnesWaveKills, 0, OldOnesArmyRequiredKills);
            OldOnesArmyBetweenWaves = oldOnesBetweenWaves;
            OldOnesArmyWaveDelayLeft = oldOnesBetweenWaves ? Mathf.Max(0f, oldOnesDelayLeft) : 0f;
            OldOnesArmyBossSpawned = oldOnesBossSpawned;
        }
        else
        {
            OldOnesArmyBetweenWaves = false;
            OldOnesArmyWaveDelayLeft = 0f;
            _oldOnesArmyInitialHoldLeft = 0f;
            _dd2ReportLossHoldLeft = 0f;
            OldOnesArmyLostThisRun = false;
            OldOnesArmyWonThisRun = false;
            OldOnesArmyWaveKills = 0;
            OldOnesArmyRequiredKills = 0;
            OldOnesArmyTotalKills = 0;
            OldOnesArmyBossSpawned = false;
        }
        ApplyDd2NetworkVisuals(dd2VisualData);
    }

    private bool AnyMechanicalBossDefeated() =>
        MainScene?.IsBossDefeated("TheDestroyer") == true ||
        MainScene?.IsBossDefeated("TheTwins") == true ||
        MainScene?.IsBossDefeated("SkeletronPrime") == true;

    public bool StartEclipse()
    {
        // Player.ItemCheck / Main.UpdateTime_StartDay: hardmode, daytime, not already
        // eclipsed and not during a Blood Moon.
        if (Cycle == null || Cycle.IsNight || IsSolarEclipse || IsBloodMoon) return false;
        if (!IsHardmodeForEvents) return false;
        IsSolarEclipse = true;
        // Main.UpdateTime_StartDay / Solar Tablet: ChatColors.World, Remix uses misc[106].
        VanillaChat.SayWorld(MainScene, WorldPlan.RemixTerrainActive
            ? "Legacy.LegacyMisc.106"
            : "Legacy.LegacyMisc.20");
        GD.Print("[Event] A solar eclipse is happening!");
        return true;
    }

    public void StopEclipse()
    {
        if (!IsSolarEclipse) return;
        IsSolarEclipse = false;
        GD.Print("[Event] The solar eclipse has ended.");
    }

    private bool TryStartNaturalEclipse()
    {
        if (IsSolarEclipse || !IsHardmodeForEvents || !AnyMechanicalBossDefeated()) return false;
        float roll = EclipseNaturalRollOverrideForTest >= 0f
            ? EclipseNaturalRollOverrideForTest
            : GD.Randf();
        if (roll < 1f / 20f)
            return StartEclipse();
        return false;
    }

    private bool HasPlayerWithMaxLifeAbove(int threshold)
    {
        var player = MainScene?.Player;
        return player != null && GodotObject.IsInstanceValid(player) && player.HealthMax > threshold;
    }

    private bool HasEligibleInvasionPlayer()
    {
        var player = MainScene?.Player;
        return player != null && GodotObject.IsInstanceValid(player) && player.HealthMax >= 200;
    }

    /// <summary>Vanilla Main.UpdateTime_StartNight: 1/9 chance when moonPhase != 4 (not Empty),
    /// at least one player has > 120 max life, no Eye warning pending, and no lantern night.</summary>
    private void TryStartNaturalBloodMoon()
    {
        if (Cycle == null || IsBloodMoon || IsSlimeRain || MoonEventActive) return;
        if (LanternNightActive || NextNightIsLanternNight) return;
        if (MainScene?.NaturalEyePendingForTest == true) return;
        if (Cycle.MoonPhase == 4) return;
        if (!HasPlayerWithMaxLifeAbove(120)) return;
        float roll = BloodMoonNaturalRollOverrideForTest >= 0f
            ? BloodMoonNaturalRollOverrideForTest : GD.Randf();
        if (roll < 1f / 9f)
            StartBloodMoon();
    }

    /// <summary>Vanilla Main.UpdateTime_StartDay invasion rolls (after the eclipse roll fails):
    /// Goblin Army from shadowOrbSmashed/downedGoblins (1/3 first win, then 1/30 pre-HM or
    /// 1/60 HM) and Pirate Invasion in Hardmode after any altar smash (1/30 first, 1/60 after).</summary>
    private void TryStartNaturalInvasions()
    {
        if (IsSolarEclipse || MoonEventActive || !string.IsNullOrEmpty(ActiveInvasion)) return;
        if (!HasEligibleInvasionPlayer()) return;
        var persistence = MainScene?.Persistence;
        if (persistence == null) return;
        bool hardmode = IsHardmodeForEvents;
        bool Roll(float chance)
        {
            float value = InvasionNaturalRollOverrideForTest >= 0f
                ? InvasionNaturalRollOverrideForTest : GD.Randf();
            return value < chance;
        }
        if (persistence.ShadowOrbSmashed)
        {
            if (!persistence.DownedGoblins)
            {
                if (Roll(1f / 3f)) StartInvasion("GoblinArmy");
            }
            else if (Roll(hardmode ? 1f / 60f : 1f / 30f))
            {
                StartInvasion("GoblinArmy");
            }
        }
        if (!string.IsNullOrEmpty(ActiveInvasion)) return;
        if (!hardmode || MainScene?.AltarSmashCount <= 0) return;
        if (persistence.DownedPirates)
        {
            if (Roll(1f / 60f)) StartInvasion("PirateInvasion");
        }
        else if (Roll(1f / 30f))
        {
            StartInvasion("PirateInvasion");
        }
    }

    private void TickEclipse(float dt)
    {
        if (IsSolarEclipse && Cycle != null && Cycle.IsNight)
            StopEclipse();
        if (IsSolarEclipse)
            EclipseLight = Mathf.MoveToward(EclipseLight, 1f, dt * 2f);
        else
            EclipseLight = Mathf.Max(0f, EclipseLight - dt * 0.6f);
        if (Cycle != null)
            Cycle.SolarEclipseLight = EclipseLight;
    }

    /// <summary>Deterministic eclipse light ramp helper for regression tests.</summary>
    public void AdvanceEclipseForTest(float seconds) => TickEclipse(seconds);

    public int PartyTownNpcCount => GetPartyCandidateNames().Count;

    private bool HasPartyGirl()
    {
        if (!IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
            if (node is entities.npcs.Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                !npc.IsQueuedForDeletion() && npc.TypeId == "PartyGirl")
                return true;
        return false;
    }

    private List<string> GetPartyCandidateNames()
    {
        var names = new List<string>();
        if (!IsInsideTree()) return names;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsQueuedForDeletion() || !npc.HasMovedIn || npc.IsBoundTownNpc ||
                entities.npcs.TownNpcSystem.IsTownPet(npc.TypeId))
                continue;
            // BirthdayParty.CanNPCParty excludes aiStyle == 0 town NPCs and Tax Collector.
            if (npc.TypeId is "OldMan" or "TravellingMerchant" or "SkeletonMerchant" or
                "BartenderUnconscious" or "TaxCollector")
                continue;
            string name = string.IsNullOrWhiteSpace(npc.GivenName)
                ? VanillaChat.NpcTypeName(npc.TypeId)
                : npc.GivenName;
            if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
        }
        return names;
    }

    public bool ToggleParty()
    {
        if (IsPartyActive)
        {
            // BirthdayParty.ToggleManualParty flips ManualParty without chat;
            // LegacyMisc.99 is only broadcast by CheckNight or when all hosts are gone.
            EndParty(announce: false);
            return false;
        }
        return StartParty();
    }

    public bool StartParty()
    {
        if (IsPartyActive) return false;
        IsPartyActive = true;
        GD.Print("[Event] A party is being thrown!");
        return true;
    }

    public void StopParty() => EndParty(announce: true);

    private void EndParty(bool announce)
    {
        if (!IsPartyActive) return;
        IsPartyActive = false;
        if (announce)
        {
            // BirthdayParty.CheckNight: Colour (255, 0, 160) LegacyMisc.99 line.
            VanillaChat.SayParty(MainScene, "Legacy.LegacyMisc.99");
        }
        GD.Print("[Event] Party time's over!");
    }

    private void TryStartNaturalParty()
    {
        // BirthdayParty.NaturalAttempt: Party Girl (NPC 208) must be present, then the
        // cooldown ticks down on every morning before the 1/10 natural party roll.
        if (!HasPartyGirl()) return;
        if (PartyDaysOnCooldown > 0)
        {
            PartyDaysOnCooldown--;
            return;
        }
        if (IsPartyActive || IsSolarEclipse || IsBloodMoon || MoonEventActive || IsSlimeRain ||
            !string.IsNullOrEmpty(ActiveInvasion))
            return;
        var names = GetPartyCandidateNames();
        if (names.Count < 5) return;
        float roll = PartyNaturalRollOverrideForTest >= 0f
            ? PartyNaturalRollOverrideForTest
            : GD.Randf();
        if (roll >= 0.1f) return;
        IsPartyActive = true;
        PartyDaysOnCooldown = GD.RandRange(5, 10);
        AnnounceNaturalParty(names);
        GD.Print("[Event] A party is being thrown!");
    }

    private void AnnounceNaturalParty(List<string> names)
    {
        if (names.Count == 0) return;
        // NaturalAttempt: 1 speaker, 3 when Next(5)==0 and >12 candidates, otherwise
        // 2 when Next(3)==0; order shuffled with OrderBy(rand).
        int count = 1;
        if (names.Count > 12 && GD.RandRange(0, 4) == 0)
            count = 3;
        else if (GD.RandRange(0, 2) == 0)
            count = 2;
        count = Math.Min(count, names.Count);
        for (int i = names.Count - 1; i > 0; i--)
        {
            int j = GD.RandRange(0, i);
            (names[i], names[j]) = (names[j], names[i]);
        }
        string key = count switch
        {
            3 => "Main.Game.BirthdayParty_3",
            2 => "Main.Game.BirthdayParty_2",
            _ => "Main.Game.BirthdayParty_1",
        };
        VanillaChat.SayParty(MainScene, key, names.Take(count).Cast<object>().ToArray());
    }

    private void TickParty()
    {
        if (IsPartyActive && Cycle != null && Cycle.IsNight)
            StopParty();
    }

    private bool HasActiveEnemy(string typeId)
    {
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            if (node is Entity entity && GodotObject.IsInstanceValid(entity) && !entity.IsDead &&
                !entity.IsQueuedForDeletion() && entity.TypeId == typeId)
                return true;
        return false;
    }

    private int CountActiveEnemy(string typeId)
    {
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            if (node is Entity entity && GodotObject.IsInstanceValid(entity) && !entity.IsDead &&
                !entity.IsQueuedForDeletion() && entity.TypeId == typeId)
                count++;
        return count;
    }

    private void TryScheduleMeteor()
    {
        if (MeteorSpawnPending) return;
        if (MainScene?.IsBossDefeated("EaterOfWorlds") != true &&
            MainScene?.IsBossDefeated("BrainOfCthulhu") != true) return;
        float roll = MeteorNaturalRollOverrideForTest >= 0f
            ? MeteorNaturalRollOverrideForTest
            : GD.Randf();
        if (roll >= 1f / 50f) return;
        MeteorSpawnPending = true;
        GD.Print("[Event] A meteorite will fall tonight...");
    }

    /// <summary>WorldGen.meteor/dropMeteor adapted to the 3D voxel terrain: carve a
    /// surface crater 26..38 blocks from the player and embed Meteorite blocks.</summary>
    public bool DropMeteor()
    {
        if (MeteorDropBlockedForTest) return false;
        var main = MainScene;
        var terrain = main?.Terrain;
        var player = main?.Player;
        if (main == null || terrain == null || player == null || !GodotObject.IsInstanceValid(player))
            return false;
        int meteorModel = Blocks.Model("Meteorite");
        if (meteorModel <= 0) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;

        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        float angle = (float)GD.RandRange(0, Mathf.Tau);
        int distance = GD.RandRange(26, 38);
        int cx = Mathf.RoundToInt(local.X + Mathf.Cos(angle) * distance);
        int cz = Mathf.RoundToInt(local.Z + Mathf.Sin(angle) * distance);
        int centerSurface = BiomeDetector.GetPlayableSurfaceHeight(cx, cz);
        int placed = 0;
        Vector3I sampleCell = default;
        bool hasSample = false;

        void SetCell(Vector3I cell, int model)
        {
            if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) return;
            tool.SetVoxel(cell, (ulong)model);
            main.MossSystem?.NotifyBlockChanged(cell, model);
            main.Trees?.NotifyBlockChanged(cell, model);
            main.Persistence?.RecordVoxelEdit(cell, model);
            main.Network?.NotifyLocalVoxelEdit(cell, model);
        }

        // WorldGen.meteor main crater: fill radius Next(17,23), outer debris Next(25,35).
        int radius = GD.RandRange(17, 22);
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dz = -radius; dz <= radius; dz++)
            {
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist > radius) continue;
                int x = cx + dx, z = cz + dz;
                int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                int drop = Mathf.FloorToInt((radius - dist) * 0.55f) + GD.RandRange(0, 2);
                int floorY = surface - drop;
                for (int y = floorY + 1; y <= surface + 2; y++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                    if ((int)tool.GetVoxel(cell) != 0)
                        SetCell(cell, 0);
                }
                // Meteor blast strips trees above the impact (vanilla meteor destroys tree tiles).
                // 3D trees reach roughly 38 voxels of trunk plus canopy; Remix surface trees
                // live inside the compressed 28-block surface headroom.
                int treeClearTop = surface + (WorldPlan.RemixTerrainActive ? 30 : 60);
                for (int y = surface + 3; y <= treeClearTop; y++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                    int existing = (int)tool.GetVoxel(cell);
                    if (existing <= 0) continue;
                    string blockId = Blocks.Id(existing);
                    if (blockId is "Trunk" or "Leaves")
                        SetCell(cell, 0);
                }
                int thickness = dist < radius * 0.55f ? GD.RandRange(3, 6) : GD.RandRange(1, 3);
                for (int y = floorY - thickness + 1; y <= floorY; y++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                    SetCell(cell, meteorModel);
                    placed++;
                    if (!hasSample)
                    {
                        sampleCell = cell;
                        hasSample = true;
                    }
                }
            }
        }

        // WorldGen.meteor outer scattered debris: Next(25,35) * 0.7 with ~10-20% chance.
        int scatterRadius = GD.RandRange(25, 34);
        float scatterLimit = scatterRadius * 0.7f;
        for (int dx = -scatterRadius; dx <= scatterRadius; dx++)
        {
            for (int dz = -scatterRadius; dz <= scatterRadius; dz++)
            {
                float dist2 = dx * dx + dz * dz;
                if (dist2 > scatterLimit * scatterLimit || dist2 <= radius * radius) continue;
                if (GD.Randf() >= 0.15f) continue;
                int x = cx + dx, z = cz + dz;
                int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                var cell = new Vector3I(x, surface, z);
                if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                if ((int)tool.GetVoxel(cell) == 0) continue;
                SetCell(cell, meteorModel);
                placed++;
            }
        }

        if (placed <= 0) return false;
        MeteorSpawnPending = false;
        MeteorLandingCount++;
        LastMeteorCenter = new Vector3I(cx, centerSurface, cz);
        LastMeteorSampleCell = sampleCell;
        LastMeteorBlockCount = placed;
        // WorldGen.dropMeteor: ChatColors.World "A meteorite has landed!".
        VanillaChat.SayWorld(main, "Legacy.LegacyWorldGen.59");
        GD.Print($"[Event] {VanillaChat.Text("Legacy.LegacyWorldGen.59")} at {LastMeteorCenter} ({placed} Meteorite blocks)");
        return true;
    }

    /// <summary>NPC.cs Blood Moon surface spawns: Clown 1/50 (Hardmode, unique), The Groom
    /// 1/300, The Bride 1/300, then 2/5 Blood Zombie/Drippler 50/50 replacing the normal
    /// surface spawn (NPC.cs 3379-3412).</summary>
    public string PickBloodMoonSpawnType()
    {
        if (!string.IsNullOrEmpty(BloodMoonSpawnTypeOverrideForTest))
            return BloodMoonSpawnTypeOverrideForTest;
        bool hardmode = MainScene?.IsHardmode == true;
        if (hardmode && GD.RandRange(0, 49) == 0 && !HasActiveEnemy("Clown")) return "Clown";
        if (GD.RandRange(0, 299) == 0 && !HasActiveEnemy("TheGroom")) return "TheGroom";
        if (GD.RandRange(0, 299) == 0 && !HasActiveEnemy("TheBride")) return "TheBride";
        if (GD.RandRange(0, 4) < 2 && IsPlayerOnSurface())
            return GD.RandRange(0, 1) == 0 ? "BloodZombie" : "Drippler";
        return string.Empty;
    }

    private bool IsPlayerOnSurface()
    {
        var main = MainScene;
        if (main?.Terrain == null || main.Player == null) return false;
        var voxel = (Vector3I)main.Terrain.ToLocal(main.Player.GlobalPosition).Floor();
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Surface;
    }

    /// <summary>NPC.cs surface daytime eclipse spawn branch (invasionType 0, Main.eclipse).</summary>
    public string PickEclipseSpawnType()
    {
        if (!string.IsNullOrEmpty(EclipseSpawnTypeOverrideForTest))
            return EclipseSpawnTypeOverrideForTest;
        bool plant = MainScene?.IsBossDefeated("Plantera") == true;
        bool mechAll = MainScene?.IsBossDefeated("TheDestroyer") == true &&
            MainScene?.IsBossDefeated("TheTwins") == true &&
            MainScene?.IsBossDefeated("SkeletronPrime") == true;
        if (plant && GD.RandRange(0, 79) == 0 && !HasActiveEnemy("Mothron")) return "Mothron";
        if (GD.RandRange(0, 49) == 0 && !HasActiveEnemy("Eyezor")) return "Eyezor";
        if (plant && GD.RandRange(0, 4) == 0 && !HasActiveEnemy("Psycho")) return "Psycho";
        if (plant && GD.RandRange(0, 19) == 0 && !HasActiveEnemy("Nailhead")) return "Nailhead";
        if (plant && GD.RandRange(0, 19) == 0 && CountActiveEnemy("DeadlySphere") < 2) return "DeadlySphere";
        if (GD.RandRange(0, 14) == 0) return "Vampire";
        if (mechAll && GD.RandRange(0, 12) == 0) return "Reaper";
        if (GD.RandRange(0, 7) == 0) return "ThePossessed";
        if (plant && GD.RandRange(0, 6) == 0) return "DrManFly";
        if (plant && GD.RandRange(0, 4) == 0) return "Butcher";
        if (GD.RandRange(0, 3) == 0) return "Frankenstein";
        if (GD.RandRange(0, 2) == 0) return "CreatureFromTheDeep";
        if (GD.RandRange(0, 1) == 0) return "Fritz";
        return "SwampThing";
    }

    public void StartSlimeRain()
    {
        // Main.StartSlimeRain: already active or raining prevents a new event.
        if (IsSlimeRain || IsRaining) return;
        _slimeRainTimeLeft = (float)GD.RandRange(SlimeRainMinSeconds, SlimeRainMaxSeconds);
        _slimeRainCooldown = 0f;
        IsSlimeRain = true;
        SlimeRainKills = 0;
        _slimeDropTimer = 0f;
        // Main.StartSlimeRain sets slimeWarningTime = slimeWarningDelay (420 ticks).
        _slimeWarningTimeLeft = SlimeWarningDelaySeconds;
        GD.Print("[Event] Slime is falling from the sky!");
    }

    public void StopSlimeRain()
    {
        if (!IsSlimeRain) return;
        IsSlimeRain = false;
        _slimeRainTimeLeft = 0f;
        _slimeRainCooldown = (float)GD.RandRange(SlimeRainCooldownMinSeconds, SlimeRainCooldownMaxSeconds);
        // Main.StopSlimeRain also schedules the 420-tick warning timer.
        _slimeWarningTimeLeft = SlimeWarningDelaySeconds;
        GD.Print("[Event] The Slime Rain has ended.");
    }

    public void AdvanceSlimeRainTime(float seconds)
    {
        if (seconds <= 0f) return;
        if (_slimeRainCooldown > 0f)
            _slimeRainCooldown = Mathf.Max(0f, _slimeRainCooldown - seconds);
        if (IsSlimeRain)
        {
            _slimeRainTimeLeft -= seconds;
            if (_slimeRainTimeLeft <= 0f)
                StopSlimeRain();
        }
        AdvanceSlimeWarning(seconds);
    }

    private void AdvanceSlimeWarning(float seconds)
    {
        if (_slimeWarningTimeLeft <= 0f || seconds <= 0f) return;
        _slimeWarningTimeLeft -= seconds;
        if (_slimeWarningTimeLeft > 0f) return;
        _slimeWarningTimeLeft = 0f;
        // Main.UpdateSlimeRainWarning: ChatColors.World LegacyWorldGen.74/75.
        VanillaChat.SayWorld(MainScene, IsSlimeRain
            ? "Legacy.LegacyWorldGen.74"
            : "Legacy.LegacyWorldGen.75");
    }

    /// <summary>Test helper: advance the vanilla 7 s Slime Rain warning timer.</summary>
    public void AdvanceSlimeRainWarningForTest(float seconds) => AdvanceSlimeWarning(seconds);

    private bool HasActiveKingSlime()
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && !boss.IsQueuedForDeletion() && !boss.IsDead &&
                boss.TypeId == "KingSlime")
                return true;
        return false;
    }

    public void RecordSlimeRainKill()
    {
        if (!IsSlimeRain) return;
        // NPC.DoDeathEvents_AdvanceSlimeRain: only while King Slime (NPC 50) is not alive.
        if (HasActiveKingSlime()) return;
        SlimeRainKills++;
        int threshold = SlimeRainKillThreshold;
        if (SlimeRainKills >= threshold)
        {
            MainScene?.SpawnManager?.SpawnBossNearPlayer("KingSlime");
            // Vanilla sets slimeRainKillCount = -num / 2 after summoning.
            SlimeRainKills = -threshold / 2;
            GD.Print("[Event] King Slime has awoken from the Slime Rain!");
        }
    }

    public void NotifyBossKilled(string typeId)
    {
        if (typeId == "KingSlime" && IsSlimeRain)
            StopSlimeRain();
    }

    /// <summary>
    /// Vanilla NPC.DoDeathEvents_DropBossPotionsAndHearts: killing Eye of Cthulhu (4)
    /// and Wall of Flesh (113) during the same day drops Badger's Hat (5004) on the
    /// second kill and resets both flags. Main.UpdateTime_StartNight calls
    /// NPC.ResetBadgerHatTime when night starts.
    /// </summary>
    public bool RecordBadgerHatBossKill(string typeId)
    {
        if (typeId == "EyeOfCthulhu") _eocKilledToday = true;
        else if (typeId == "WallOfFlesh") _wofKilledToday = true;
        else return false;
        if (!_eocKilledToday || !_wofKilledToday) return false;
        ResetBadgerHatTime();
        return true;
    }

    public void ResetBadgerHatTime()
    {
        _eocKilledToday = false;
        _wofKilledToday = false;
    }

    private void TryStartNaturalSlimeRain(double seconds)
    {
        if (seconds <= 0.0 || Cycle == null || IsSlimeRain || IsRaining || IsBloodMoon ||
            MoonEventActive || !string.IsNullOrEmpty(ActiveInvasion) || _slimeRainCooldown > 0f)
            return;
        // Main.UpdateTime: dayTime && time < 27000 (4:30 AM .. 12:00 PM in DayCycle minutes).
        if (Cycle.IsNight || Cycle.Minutes < 270.0 || Cycle.Minutes >= 720.0) return;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        bool ready = player.EffectiveMaxHealth > 140 && player.EffectiveDefense > 8;
        bool expert = MainScene?.IsExpertOrMaster == true;
        if (!ready && !expert) return;
        double num = 450000.0;
        if (MainScene?.IsBossDefeated("KingSlime") != true)
            num /= 2.0;
        else if (MainScene?.Persistence?.IsHardmode == true)
            num *= 1.5;
        if (!ready) num *= 5.0;
        double chance = 1.0 - Math.Pow(1.0 - 1.0 / num, seconds * 60.0);
        float roll = SlimeRainNaturalRollOverrideForTest >= 0f
            ? SlimeRainNaturalRollOverrideForTest
            : GD.Randf();
        if (roll < chance)
            StartSlimeRain();
    }

    private void RefundRejectedInvasionItem(string invasionId)
    {
        var player = MainScene?.Player;
        if (player?.Inventory == null) return;
        string? itemId = invasionId switch
        {
            "GoblinArmy" => "GoblinBattleStandard",
            "FrostLegion" => "SnowGlobe",
            "PirateInvasion" => "PirateMap",
            _ => null,
        };
        if (string.IsNullOrEmpty(itemId) || player.Inventory.SelectedItem?.ItemId != itemId) return;
        // Player.cs consumes the event item after StartInvasion returns; restore it on rejection.
        player.Inventory.AddItem(itemId, 1);
    }

    public void StartInvasion(string invasionId)
    {
        // Vanilla Main.StartInvasion returns when another invasion is already running.
        if (!string.IsNullOrEmpty(ActiveInvasion))
        {
            RefundRejectedInvasionItem(invasionId);
            return;
        }
        // Old One's Army and Pumpkin/Frost Moon are mutually exclusive in vanilla item use.
        if (invasionId == "OldOnesArmy" && MoonEventActive) return;
        // Vanilla Main.StartInvasion: requires at least one active player with max life >= 200.
        // Old One's Army uses DD2Event.StartInvasion instead of Main.StartInvasion.
        if (invasionId != "OldOnesArmy" && !HasEligibleInvasionPlayer())
        {
            RefundRejectedInvasionItem(invasionId);
            return;
        }
        ActiveInvasion = invasionId;
        InvasionProgress = 0;
        InvasionSize = 0;
        InvasionSizeStart = 0;
        InvasionEnemiesSpawned = 0;
        LastInvasionLost = false;
        _invasionSpawnTimer = 0f;
        if (invasionId == "GoblinArmy")
        {
            // Main.StartInvasion(1): invasionSize = 80 + 40 * active players.
            // The project has one local player; keep at least one participant
            // so the event stays usable before reaching 200 max life (3D mapping).
            int players = 1;
            InvasionSizeStart = 80 + 40 * players;
            InvasionSize = InvasionSizeStart;
        }
        if (invasionId == "OldOnesArmy")
        {
            OldOnesArmyTier = ComputeOldOnesArmyTier();
            // DD2Event.StartInvasion: ChatColors.World "The old one's army is approaching!".
            VanillaChat.SayWorld(MainScene, "Main.DungeonDefenders2.InvasionStart");
            InitializeOldOnesArmy();
        }
        else if (invasionId == "MartianMadness")
        {
            // NPC 399 probe trigger: ChatColors.BossOrEvent LegacyMisc.41.
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.41");
            InitializeMartianMadness();
        }
        else if (invasionId == "PirateInvasion")
        {
            AnnounceInvasionApproach("PirateInvasion");
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.27");
            InitializePirateInvasion();
        }
        else if (invasionId == "FrostLegion")
        {
            // Main.StartInvasion(2) + InvasionWarning: directional approach (misc 5/6),
            // then arrival (misc 7) in ChatColors.BossOrEvent.
            AnnounceInvasionApproach("FrostLegion");
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.7");
            InitializeFrostLegion();
        }
        else if (invasionId == "GoblinArmy")
        {
            AnnounceInvasionApproach("GoblinArmy");
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.3");
        }
        GD.Print($"[Event] Invasion started: {invasionId}");
    }

    public int ComputeOldOnesArmyTier()
    {
        var main = MainScene;
        if (main == null) return 1;
        if (main.IsBossDefeated("Golem")) return 3;
        bool hardmode = main.Persistence?.IsHardmode == true;
        bool anyMech = main.IsBossDefeated("TheDestroyer") ||
            main.IsBossDefeated("TheTwins") ||
            main.IsBossDefeated("SkeletronPrime");
        return hardmode && anyMech ? 2 : 1;
    }

    public void FinishInvasion(string invasionId)
    {
        if (ActiveInvasion == invasionId)
            AdvanceInvasion(100);
    }

    public void AdvanceInvasion(int percent)
    {
        if (string.IsNullOrEmpty(ActiveInvasion)) return;
        if (ActiveInvasion == "GoblinArmy" && InvasionSizeStart > 0)
        {
            if (percent >= 100)
            {
                InvasionSize = 0;
            }
            else if (percent > 0)
            {
                int reduce = (int)Math.Ceiling(InvasionSizeStart * Math.Clamp(percent, 0, 100) / 100.0);
                InvasionSize = Math.Max(0, InvasionSize - reduce);
            }
            InvasionProgress = InvasionSize <= 0
                ? 100
                : Math.Min(100, (int)Math.Round(100.0 * (InvasionSizeStart - InvasionSize) / InvasionSizeStart));
        }
        else if (ActiveInvasion == "FrostLegion" && FrostLegionInvasionSizeStart > 0)
        {
            if (percent >= 100)
            {
                FrostLegionInvasionSize = 0;
            }
            else if (percent > 0)
            {
                int reduce = (int)Math.Ceiling(FrostLegionInvasionSizeStart * Math.Clamp(percent, 0, 100) / 100.0);
                FrostLegionInvasionSize = Math.Max(0, FrostLegionInvasionSize - reduce);
            }
            InvasionSize = FrostLegionInvasionSize;
            InvasionProgress = FrostLegionInvasionSize <= 0
                ? 100
                : Math.Min(99, (int)Math.Round(100.0 * (FrostLegionInvasionSizeStart - FrostLegionInvasionSize) / FrostLegionInvasionSizeStart));
        }
        else
        {
            InvasionProgress = Math.Min(100, InvasionProgress + percent);
        }
        if (InvasionProgress >= 100)
        {
            string finished = ActiveInvasion;
            if (finished == "OldOnesArmy")
            {
                MainScene?.Persistence?.MarkDD2InvasionDefeated(OldOnesArmyTier);
                CleanupOldOnesArmyEvent(includeHostiles: false);
            }
            else if (finished == "MartianMadness")
            {
                MartianInvasionSize = 0;
                MainScene?.MarkMartianMadnessDefeated();
                CleanupMartianMadnessHostiles();
                AchievementManager.Unlock("TIN_FOIL_HATTER");
            }
            else if (finished == "PirateInvasion")
            {
                PirateInvasionSize = 0;
                MainScene?.MarkPirateInvasionDefeated();
                CleanupPirateInvasionHostiles();
                AchievementManager.Unlock("WALK_THE_PLANK");
            }
            else if (finished == "GoblinArmy")
            {
                // Vanilla Main.SetEventFlagCleared(ref NPC.downedGoblins, 0).
                MainScene?.MarkGoblinArmyDefeated();
            }
            else if (finished == "FrostLegion")
            {
                // Vanilla Main.UpdateInvasion type 2: SetEventFlagCleared(ref NPC.downedFrost, 1).
                FrostLegionInvasionSize = 0;
                InvasionSize = 0;
                MainScene?.MarkFrostLegionDefeated();
                CleanupFrostLegionHostiles();
            }
            // Main.InvasionWarning / DD2Event.StopInvasion(win) victory lines.
            switch (finished)
            {
                case "GoblinArmy":
                    VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.0");
                    break;
                case "FrostLegion":
                    VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.4");
                    break;
                case "PirateInvasion":
                    VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.24");
                    break;
                case "MartianMadness":
                    VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.42");
                    break;
                case "OldOnesArmy":
                    VanillaChat.SayWorld(MainScene, "Main.DungeonDefenders2.InvasionWin");
                    break;
            }
            LastInvasionLost = false;
            GD.Print($"[Event] Invasion defeated: {finished}");
            ActiveInvasion = string.Empty;
        }
    }

    /// <summary>Cancel an active invasion without awarding victory (e.g. Eternia Crystal shattered).</summary>
    public void CancelInvasion()
    {
        if (string.IsNullOrEmpty(ActiveInvasion)) return;
        string cancelled = ActiveInvasion;
        if (cancelled == "OldOnesArmy")
            CleanupOldOnesArmyEvent(includeHostiles: true);
        else if (cancelled == "MartianMadness")
        {
            MartianInvasionSize = 0;
            CleanupMartianMadnessHostiles();
        }
        else if (cancelled == "PirateInvasion")
        {
            PirateInvasionSize = 0;
            CleanupPirateInvasionHostiles();
        }
        else if (cancelled == "FrostLegion")
        {
            FrostLegionInvasionSize = 0;
            InvasionSize = 0;
            CleanupFrostLegionHostiles();
        }
        if (cancelled == "OldOnesArmy")
        {
            // DD2Event.LoseInvasionMessage: INFO_FAILURE_INVASION_COLOR (255, 0, 0).
            VanillaChat.Push(MainScene,
                VanillaChat.Format("Main.DungeonDefenders2.InvasionLose"),
                VanillaChat.InvasionFailure);
        }
        LastInvasionLost = true;
        ActiveInvasion = string.Empty;
        InvasionProgress = 0;
        GD.Print($"[Event] Invasion lost: {cancelled}");
    }

    public void NotifyEterniaCrystalDestroyed(EterniaCrystal? crystal)
    {
        if (ActiveInvasion == "OldOnesArmy")
            CancelInvasion();
    }

    /// <summary>Vanilla DD2Event.ReportLoss: sets LostThisRun and EnemySpawningIsOnHold 30 ticks.</summary>
    public void NotifyOldOnesArmyCrystalLossStarted()
    {
        if (ActiveInvasion != "OldOnesArmy") return;
        OldOnesArmyLostThisRun = true;
        _dd2ReportLossHoldLeft = 30f / 60f;
    }

    /// <summary>Vanilla AI_105 loss/victory start: every NPC 549 gets ai1=1, ai0=0.</summary>
    public void CloseOldOnesArmyPortals()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
        {
            if (node is Dd2LanePortal portal && GodotObject.IsInstanceValid(portal) &&
                !portal.IsNetworkProxy && !portal.IsQueuedForDeletion())
                portal.BeginAi106Close();
        }
    }

    /// <summary>Vanilla DD2Event.FindArenaHitbox refresh; stores 3D X/Y arena bounds.</summary>
    public Rect2 OldOnesArmyArenaBounds { get; private set; }

    public void RefreshOldOnesArmyArenaBounds()
    {
        var tree = GetTree();
        if (tree == null) return;
        bool any = false;
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
        {
            if (node is not Dd2LanePortal portal || !GodotObject.IsInstanceValid(portal)) continue;
            Vector3 pos = portal.GlobalPosition;
            any = true;
            minX = Math.Min(minX, pos.X - 39f * 0.03125f);
            minY = Math.Min(minY, pos.Y);
            maxX = Math.Max(maxX, pos.X + 39f * 0.03125f);
            maxY = Math.Max(maxY, pos.Y + 130f * 0.03125f);
        }
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
        {
            if (node is not EterniaCrystal crystal || !GodotObject.IsInstanceValid(crystal)) continue;
            Vector3 pos = crystal.GlobalPosition;
            any = true;
            minX = Math.Min(minX, pos.X - 20f * 0.03125f);
            minY = Math.Min(minY, pos.Y - 20f * 0.03125f);
            maxX = Math.Max(maxX, pos.X + 20f * 0.03125f);
            maxY = Math.Max(maxY, pos.Y + 20f * 0.03125f);
        }
        if (!any) return;
        const float margin = 50f * 16f * 0.03125f; // vanilla (16,16)*50 px margin
        OldOnesArmyArenaBounds = new Rect2(minX - margin, minY - margin,
            maxX - minX + margin * 2f, maxY - minY + margin * 2f);
    }

    /// <summary>Vanilla DD2Event.StartVictoryScene: crystal ai1=2 ai0=2, portals ai1=1 ai0=0.</summary>
    public void StartOldOnesArmyVictoryScene()
    {
        if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyWonThisRun || OldOnesArmyLostThisRun) return;
        OldOnesArmyWonThisRun = true;
        OldOnesArmyBetweenWaves = false;
        OldOnesArmyWaveDelayLeft = 0f;
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
        {
            if (node is EterniaCrystal crystal && GodotObject.IsInstanceValid(crystal) &&
                !crystal.IsNetworkProxy && !crystal.IsQueuedForDeletion())
            {
                crystal.BeginAi105Victory();
                break;
            }
        }
        CloseOldOnesArmyPortals();
    }

    /// <summary>Vanilla DD2Event.StopInvasion(win:true) once AI_105 victory ai0 reaches 600.</summary>
    public void CompleteOldOnesArmyVictoryFromCrystal()
    {
        if (ActiveInvasion != "OldOnesArmy") return;
        // WinInvasionInternal medal reward; T3's 60 medals are already granted by Betsy's
        // existing Boss.Betsy drop path (kept to preserve the 100-medal total).
        if (OldOnesArmyTier == 1) SpawnDefenderMedals(3);
        else if (OldOnesArmyTier == 2) SpawnDefenderMedals(15);
        if (OldOnesArmyTier == 3)
            AchievementManager.Unlock("DEFEAT_OLD_ONES_ARMY_TIER3");
        AdvanceInvasion(100);
    }

    /// <summary>Vanilla DD2Event.StopInvasion(win:false) once AI_105 failure ai0 reaches 600.</summary>
    public void CompleteOldOnesArmyLossFromCrystal()
    {
        if (ActiveInvasion == "OldOnesArmy")
            CancelInvasion();
    }

    /// <summary>Test helper: run the current victory/failure scene to its final tick.</summary>
    public void CompleteOldOnesArmyEndingForTest()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
        {
            if (node is EterniaCrystal crystal && GodotObject.IsInstanceValid(crystal) &&
                !crystal.IsNetworkProxy && !crystal.IsQueuedForDeletion())
            {
                crystal.CompleteAi105EndingForTest();
                return;
            }
        }
    }

    public string PickGoblinInvasionType(bool hardmode) =>
        SelectGoblinInvasionSpawn(hardmode,
            GD.RandRange(0, 29), GD.RandRange(0, 8), GD.RandRange(0, 4),
            GD.RandRange(0, 2), GD.RandRange(0, 2));

    private void AdvanceGoblinInvasionKills(int weight)
    {
        if (ActiveInvasion != "GoblinArmy" || InvasionSizeStart <= 0 || weight <= 0) return;
        InvasionSize = Math.Max(0, InvasionSize - weight);
        InvasionProgress = InvasionSize <= 0
            ? 100
            : Math.Min(100, (int)Math.Round(100.0 * (InvasionSizeStart - InvasionSize) / InvasionSizeStart));
        if (InvasionProgress >= 100)
            AdvanceInvasion(100);
    }

    /// <summary>Hook from real enemy deaths: advances Slime Rain and Goblin Army progress.</summary>
    public void RecordEnemyKill(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            MainScene?.Persistence?.RecordBestiaryKill(bestiaryKey);
        if (IsSlimeRain && typeId.Contains("Slime", StringComparison.OrdinalIgnoreCase) &&
            !typeId.StartsWith("KingSlime", StringComparison.OrdinalIgnoreCase))
            RecordSlimeRainKill();
        if (ActiveInvasion == "GoblinArmy")
            AdvanceGoblinInvasionKills(GoblinInvasionKillWeight(typeId));
        if (ActiveInvasion == "FrostLegion")
            ApplyFrostLegionDeduction(FrostLegionKillWeight(typeId));
    }

    /// <summary>GDScript/test bridge for WorldPersistence.RecordBestiaryKill (main menu API).</summary>
    public void RecordBestiaryKill(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            MainScene?.Persistence?.RecordBestiaryKill(bestiaryKey);
    }

    public int GetBestiaryKillCount(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        return !string.IsNullOrEmpty(bestiaryKey) && MainScene?.Persistence != null
            ? MainScene.Persistence.GetBestiaryKillCount(bestiaryKey) : 0;
    }

    public bool IsBestiaryChatted(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        return !string.IsNullOrEmpty(bestiaryKey) && MainScene?.Persistence != null &&
            MainScene.Persistence.HasBestiaryChat(bestiaryKey);
    }

    /// <summary>Record a vanilla Bestiary sight (used for critters when they spawn near the player).</summary>
    public void RecordBestiarySight(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            MainScene?.Persistence?.MarkBestiarySighted(bestiaryKey);
    }

    /// <summary>GDScript/test bridge for critter Bestiary sight-based unlocks.</summary>
    public bool HasBestiarySighted(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        return !string.IsNullOrEmpty(bestiaryKey) &&
            MainScene?.Persistence?.HasBestiarySighted(bestiaryKey) == true;
    }

    /// <summary>Record a vanilla Bestiary town NPC chat unlock (TownNPCUICollectionInfoProvider).</summary>
    public void RecordTownNpcChat(string typeId)
    {
        string bestiaryKey = BestiaryTracker.ResolveKey(typeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            MainScene?.Persistence?.MarkBestiaryChat(bestiaryKey);
    }

    /// <summary>Advance the automatic weather/night clock (exposed for deterministic tests).</summary>
    public void AdvanceWeatherClock(float seconds)
    {
        if (Cycle == null) return;
        bool night = Cycle.IsNight;
        // Capture the caller's clock before StartBloodMoon resets Cycle to 1220,
        // otherwise the midnight meteor wrap check loses the dusk 1380+ timestamp.
        double minutesNow = Cycle.Minutes;
        if (night && !_wasNight)
            TryStartNaturalBloodMoon();
        if (!night && _wasNight && IsBloodMoon)
            EndBloodMoon();
        if (!night && _wasNight && !IsSolarEclipse && !IsBloodMoon && !MoonEventActive)
        {
            if (!TryStartNaturalEclipse())
                TryStartNaturalInvasions();
        }
        if (!night && _wasNight)
            TryStartNaturalParty();
        if (night && !_wasNight)
        {
            ResetBadgerHatTime();
            TryScheduleMeteor();
            SetupFallenStarNight();
        }
        if (MeteorSpawnPending && night && _lastCycleMinutes >= 1380.0 &&
            minutesNow <= 60.0 && minutesNow < _lastCycleMinutes)
        {
            bool landed = DropMeteor();
            MeteorSpawnPending = false;
            if (!landed)
                RollMeteorShowerAfterFailedMeteor();
        }
        _lastCycleMinutes = minutesNow;
        _wasNight = night;
        if (IsBloodMoon && !Cycle.IsNight)
            EndBloodMoon();

        TryStartNaturalSlimeRain(seconds);
        UpdateRainTimeAndNaturalStart(seconds * 60.0);
    }

    private void SpawnInvasionWave(float dt)
    {
        var player = MainScene?.Player;
        var spawner = MainScene?.SpawnManager;
        if (player == null || spawner == null || !GodotObject.IsInstanceValid(player)) return;
        _invasionSpawnTimer -= dt;
        if (_invasionSpawnTimer > 0f) return;
        _invasionSpawnTimer = 1.8f;
        bool hardmode = MainScene?.Persistence?.IsHardmode == true;
        string typeId = PickGoblinInvasionType(hardmode);
        float angle = (float)GD.RandRange(0, Mathf.Tau);
        float dist = (float)GD.RandRange(7f, 12f);
        Vector3 pos = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * dist, 1.0f, Mathf.Sin(angle) * dist);
        spawner.SpawnMinion(typeId, pos);
        InvasionEnemiesSpawned++;
    }

    private void TickSlimeRain(float dt)
    {
        AdvanceSlimeRainTime(dt);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (AutoWeatherEnabled)
        {
            AdvanceWeatherClock(dt);
            AdvanceWeatherSimulation(dt, automatic: true);
        }
        TickSlimeRain(dt);
        TickEclipse(dt);
        TickParty();
        TickMeteorShower(dt);
        TickFallenStars(dt);
        UpdateWeatherVisuals(dt);
        TickLanternNight(dt);

        TickMoonEvent(dt);
        if (MoonEventActive && IsBloodMoon)
            EndBloodMoon();

        if (IsBloodMoon && Cycle != null && !Cycle.IsNight)
            EndBloodMoon();

        if (!string.IsNullOrEmpty(ActiveInvasion))
        {
            if (ActiveInvasion == "OldOnesArmy")
            {
                TickOldOnesArmy(dt);
            }
            else if (ActiveInvasion == "MartianMadness")
            {
                TickMartianMadness(dt);
            }
            else if (ActiveInvasion == "PirateInvasion")
            {
                TickPirateInvasion(dt);
            }
            else if (ActiveInvasion == "FrostLegion")
            {
                TickFrostLegion(dt);
            }
            else
            {
                SpawnInvasionWave(dt);
            }
        }
        else
        {
            TickMartianProbeSpawner(dt);
        }

        UpdateRainVisuals(dt, player);

        if (IsSlimeRain)
        {
            _slimeDropTimer += dt;
            if (_slimeDropTimer >= 3.2f)
            {
                _slimeDropTimer = 0f;
                Vector3 dropPos = player.GlobalPosition + new Vector3((float)GD.RandRange(-10, 10), 10f, (float)GD.RandRange(-10, 10));
                MainScene?.SpawnManager?.SpawnMinion(GD.Randf() < 0.65f ? "GreenSlime" : "BlueSlime", dropPos);
            }
        }
    }
}
