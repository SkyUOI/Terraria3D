using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Terraria Weather &amp; World Event scheduler: Rain (with 3D falling rain streaks),
/// Blood Moon (crimson sky + boosted spawns), Slime Rain (falling slimes -> King Slime),
/// and Invasions (Goblin Army / Solar Eclipse).
/// </summary>
public partial class WorldEventManager : Node3D
{
    public bool IsRaining { get; private set; }
    public bool IsBloodMoon { get; private set; }
    public bool IsSlimeRain { get; private set; }
    public string ActiveInvasion { get; private set; } = string.Empty;
    public int InvasionProgress { get; private set; }
    public int SlimeRainKills { get; private set; }
    public int InvasionEnemiesSpawned { get; private set; }
    public int OldOnesArmyTier { get; private set; } = 3;
    public bool LastInvasionLost { get; private set; }
    public bool AutoWeatherEnabled { get; set; } = true;
    public float WeatherTimer { get; private set; }

    public Main? MainScene { get; set; }
    public DayCycle? Cycle { get; set; }

    private readonly List<MeshInstance3D> _rainDrops = new();
    private Node3D _rainContainer = null!;
    private float _slimeDropTimer;
    private float _invasionSpawnTimer;
    private float _nextWeatherInterval = 120f;
    private bool _wasNight;

    public override void _Ready()
    {
        base._Ready();
        _rainContainer = new Node3D { Name = "RainStreaks", Visible = false };
        AddChild(_rainContainer);

        var dropMesh = new BoxMesh { Size = new Vector3(0.03f, 0.55f, 0.03f) };
        var dropMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.68f, 0.84f, 1f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        for (int i = 0; i < 48; i++)
        {
            var m = new MeshInstance3D
            {
                Mesh = dropMesh,
                MaterialOverride = dropMat,
                Position = new Vector3((float)GD.RandRange(-14, 14), (float)GD.RandRange(0, 14), (float)GD.RandRange(-14, 14)),
            };
            _rainContainer.AddChild(m);
            _rainDrops.Add(m);
        }
    }

    public void SetRain(bool active)
    {
        IsRaining = active;
        if (_rainContainer != null) _rainContainer.Visible = active;
        if (Cycle != null) Cycle.RainActive = active;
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
        int invasionProgress)
    {
        if (Cycle != null)
        {
            Cycle.SetMinutes(minutes);
            Cycle.TimeFrozen = timeFrozen;
        }
        AutoWeatherEnabled = false;
        IsRaining = raining;
        if (_rainContainer != null) _rainContainer.Visible = raining;
        if (Cycle != null) Cycle.RainActive = raining;
        IsBloodMoon = bloodMoon;
        if (Cycle != null) Cycle.BloodMoonActive = bloodMoon;
        IsSlimeRain = slimeRain;
        SlimeRainKills = slimeRainKills;
        ActiveInvasion = string.IsNullOrEmpty(activeInvasion) ? string.Empty : activeInvasion;
        InvasionProgress = Mathf.Clamp(invasionProgress, 0, 100);
    }

    public void StartBloodMoon()
    {
        IsBloodMoon = true;
        if (Cycle != null)
        {
            Cycle.SetMinutes(1220); // night
            Cycle.BloodMoonActive = true;
        }
        GD.Print("[Event] The Blood Moon is rising...");
    }

    public void EndBloodMoon()
    {
        IsBloodMoon = false;
        if (Cycle != null) Cycle.BloodMoonActive = false;
    }

    public void StartSlimeRain()
    {
        IsSlimeRain = true;
        SlimeRainKills = 0;
        _slimeDropTimer = 0f;
        GD.Print("[Event] Slime is falling from the sky!");
    }

    public void RecordSlimeRainKill()
    {
        if (!IsSlimeRain) return;
        SlimeRainKills++;
        if (SlimeRainKills >= 10)
        {
            IsSlimeRain = false;
            MainScene?.SpawnManager?.SpawnBossNearPlayer("KingSlime");
            GD.Print("[Event] King Slime has awoken from the Slime Rain!");
        }
    }

    public void StartInvasion(string invasionId)
    {
        ActiveInvasion = invasionId;
        InvasionProgress = 0;
        InvasionEnemiesSpawned = 0;
        LastInvasionLost = false;
        _invasionSpawnTimer = 0f;
        if (invasionId == "OldOnesArmy")
            OldOnesArmyTier = ComputeOldOnesArmyTier();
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
        InvasionProgress = Math.Min(100, InvasionProgress + percent);
        if (InvasionProgress >= 100)
        {
            string finished = ActiveInvasion;
            if (finished == "OldOnesArmy")
            {
                MainScene?.Persistence?.MarkDD2InvasionDefeated(OldOnesArmyTier);
                CleanupOldOnesArmyEvent(includeHostiles: false);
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

    private void CleanupOldOnesArmyEvent(bool includeHostiles)
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            if (node is Node crystal && GodotObject.IsInstanceValid(crystal) && !crystal.IsQueuedForDeletion())
                crystal.QueueFree();
        if (!includeHostiles) return;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && boss.TypeId == "Betsy" && !boss.IsDead && !boss.IsQueuedForDeletion())
                boss.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("boss_minion"))
            if (node is BetsyWyvern wyvern && GodotObject.IsInstanceValid(wyvern) && !wyvern.IsQueuedForDeletion())
                wyvern.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("boss_projectile"))
            if (node is BetsyBossProjectile projectile && GodotObject.IsInstanceValid(projectile) && !projectile.IsQueuedForDeletion())
                projectile.QueueFree();
    }

    /// <summary>Hook from real enemy deaths: advances Slime Rain and Goblin Army progress.</summary>
    public void RecordEnemyKill(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        if (IsSlimeRain && typeId.Contains("Slime", StringComparison.OrdinalIgnoreCase) &&
            !typeId.StartsWith("KingSlime", StringComparison.OrdinalIgnoreCase))
            RecordSlimeRainKill();
        if (!string.IsNullOrEmpty(ActiveInvasion) && typeId.StartsWith("Goblin", StringComparison.OrdinalIgnoreCase))
            AdvanceInvasion(10);
    }

    /// <summary>Advance the automatic weather/night clock (exposed for deterministic tests).</summary>
    public void AdvanceWeatherClock(float seconds)
    {
        if (Cycle == null) return;
        bool night = Cycle.IsNight;
        if (night && !_wasNight && !IsBloodMoon && !IsSlimeRain && GD.Randf() < 0.14f)
            StartBloodMoon();
        if (!night && _wasNight && IsBloodMoon)
            EndBloodMoon();
        _wasNight = night;
        if (IsBloodMoon && !Cycle.IsNight)
            EndBloodMoon();

        WeatherTimer += seconds;
        if (WeatherTimer >= _nextWeatherInterval)
        {
            WeatherTimer = 0f;
            _nextWeatherInterval = (float)GD.RandRange(90.0, 180.0);
            if (IsRaining)
                SetRain(false);
            else if (!IsBloodMoon && !IsSlimeRain)
                SetRain(true);
        }
    }

    private void SpawnInvasionWave(float dt)
    {
        var player = MainScene?.Player;
        var spawner = MainScene?.SpawnManager;
        if (player == null || spawner == null || !GodotObject.IsInstanceValid(player)) return;
        _invasionSpawnTimer -= dt;
        if (_invasionSpawnTimer > 0f) return;
        _invasionSpawnTimer = 1.8f;
        string[] types = ["GoblinPeon", "GoblinThief", "GoblinWarrior", "GoblinArcher"];
        string typeId = types[GD.RandRange(0, types.Length - 1)];
        float angle = (float)GD.RandRange(0, Mathf.Tau);
        float dist = (float)GD.RandRange(7f, 12f);
        Vector3 pos = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * dist, 1.0f, Mathf.Sin(angle) * dist);
        spawner.SpawnMinion(typeId, pos);
        InvasionEnemiesSpawned++;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (AutoWeatherEnabled)
            AdvanceWeatherClock(dt);

        if (IsBloodMoon && Cycle != null && !Cycle.IsNight)
            EndBloodMoon();

        if (!string.IsNullOrEmpty(ActiveInvasion) && ActiveInvasion != "OldOnesArmy")
            SpawnInvasionWave(dt);

        if (IsRaining)
        {
            _rainContainer.GlobalPosition = player.GlobalPosition;
            foreach (var drop in _rainDrops)
            {
                var p = drop.Position;
                p.Y -= 16f * dt;
                if (p.Y < -2f)
                {
                    p.X = (float)GD.RandRange(-14, 14);
                    p.Y = (float)GD.RandRange(10, 16);
                    p.Z = (float)GD.RandRange(-14, 14);
                }
                drop.Position = p;
            }
        }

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
