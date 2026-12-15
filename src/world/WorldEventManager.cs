using System;
using System.Collections.Generic;
using Godot;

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

    public Main? MainScene { get; set; }
    public DayCycle? Cycle { get; set; }

    private readonly List<MeshInstance3D> _rainDrops = new();
    private Node3D _rainContainer = null!;
    private float _slimeDropTimer;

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
        _rainContainer.Visible = active;
        if (Cycle != null) Cycle.RainActive = active;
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
        GD.Print($"[Event] Invasion started: {invasionId}");
    }

    public void AdvanceInvasion(int percent)
    {
        if (string.IsNullOrEmpty(ActiveInvasion)) return;
        InvasionProgress = Math.Min(100, InvasionProgress + percent);
        if (InvasionProgress >= 100)
        {
            GD.Print($"[Event] Invasion defeated: {ActiveInvasion}");
            ActiveInvasion = string.Empty;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (IsBloodMoon && Cycle != null && !Cycle.IsNight)
            EndBloodMoon();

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
