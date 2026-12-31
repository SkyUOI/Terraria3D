using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Martian Probe (vanilla NPC 399, AI_080): flies across the sky after Golem is defeated,
/// pauses to scan for 60 ticks when the player is below within 352 px, then ascends and
/// triggers Martian Madness (Main.StartInvasion(4)).
/// </summary>
public partial class MartianProbe : Entity
{
    public int State { get; private set; }
    public float StateTimer { get; private set; }
    public float ScanTicks => _scanTicks;
    public bool HasTriggeredInvasion { get; private set; }
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasProbeAudio => HurtSoundCount > 0 || DeathSoundCount > 0;

    private Vector3 _spawnPos;
    private float _baseY;
    private bool _started;
    private float _patrolDir = 1f;
    private float _patrolClock;
    private float _scanTicks;
    private OmniLight3D? _light;
    private enemies.EnemyModel3D? _model3d;

    public static MartianProbe? Spawn(Main? main, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true) return null;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = difficulty switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        float damageMult = difficulty switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        int maxLife = System.Math.Max(1, (int)System.Math.Round(500f * lifeMult));
        var probe = new MartianProbe
        {
            Name = "MartianProbe",
            // Bestiary registry key is "MartianProbe"; keep the runtime TypeId distinct
            // so Entity._Ready does not overwrite difficulty-scaled probe stats.
            TypeId = "MartianEnemy_399",
            Player = main.Player,
            ContactDamage = System.Math.Max(1, (int)System.Math.Round(5f * damageMult)),
            MoveSpeed = 5.6f,
            AggroRange = 20f,
            IsFlying = true,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = 5,
            KnockbackResistance = 1f,
        };
        probe.AddChild(health);
        probe.Health = health;
        probe.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D { Radius = 0.55f, Height = 2.25f },
        });
        var raw = LocalAssets.RawImage("NPC_399");
        float frameH = raw == null ? 80f : raw.GetHeight() / 8f;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_399",
            TotalFrames = 8,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 8,
            AnimationFps = 8f,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -frameH * 0.03125f * 0.5f,
            AlwaysAnimate = true,
        };
        probe.AddChild(sprite);
        probe.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        parent.AddChild(probe);
        probe.GlobalPosition = worldPos;
        probe.CollisionMask = 0;
        main.Network?.TrackHostEntity(probe);
        return probe;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_probe");
        AddToGroup("enemy");
        _light = new OmniLight3D
        {
            LightColor = new Color(0.53f, 0.81f, 0.92f) * 0.65f,
            LightEnergy = 1.4f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        _model3d = enemies.EnemyModel3D.TryAttach(this, "MartianProbe");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        StepProbe(dt);
        _model3d?.Update(dt);
    }

    /// <summary>Deterministic test helper: advance probe AI by the given seconds at 60 Hz.</summary>
    public void AdvanceProbeForTest(float seconds)
    {
        if (IsDead || HasTriggeredInvasion) return;
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds * 60f));
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || HasTriggeredInvasion || IsQueuedForDeletion()) break;
            StepProbe(1f / 60f);
        }
    }

    private void StepProbe(float dt)
    {
        if (!_started)
        {
            _started = true;
            _spawnPos = GlobalPosition;
            _baseY = GlobalPosition.Y;
        }
        var player = Player;
        bool playerValid = player != null && GodotObject.IsInstanceValid(player) && !player.IsDead;
        if (State == 0)
        {
            _patrolClock += dt;
            Vector3 pos = GlobalPosition;
            pos.X += _patrolDir * 5.625f * dt; // vanilla 3 px/tick horizontal glide
            if (Mathf.Abs(pos.X - _spawnPos.X) > 12f)
                _patrolDir = -_patrolDir;
            pos.Y = _baseY + Mathf.Sin(_patrolClock * 1.3f) * 0.35f;
            GlobalPosition = pos;
            if (playerValid && player!.GlobalPosition.Y < GlobalPosition.Y - 0.2f &&
                player.GlobalPosition.DistanceTo(GlobalPosition) < 11.0f)
            {
                State = 1;
                StateTimer = 0f;
                _scanTicks = 0f;
                UpdateLightColor();
            }
        }
        else if (State == 1)
        {
            StateTimer += dt;
            _scanTicks += dt * 60f;
            GlobalPosition += new Vector3(0f, Mathf.Sin(_patrolClock + StateTimer * 5f) * 0.12f * dt, 0f);
            if (StateTimer >= 1.0f)
            {
                State = 2;
                StateTimer = 0f;
                UpdateLightColor();
            }
        }
        else if (State == 2)
        {
            StateTimer += dt;
            _scanTicks += dt * 60f;
            GlobalPosition += new Vector3(0f, 18.75f, 0f) * dt; // vanilla 10 px/tick ascent
            if (StateTimer >= 3.0f || GlobalPosition.Y > _spawnPos.Y + 16f)
            {
                HasTriggeredInvasion = true;
                var main = GetTree()?.CurrentScene as Main;
                main?.WorldEvents?.NotifyMartianProbeAscended();
                QueueFree();
            }
        }
    }

    private void SpawnProbeDust(int count, float speed = 1.6f)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.3f, 226, count, speed,
                0.85f, 0.6f, 0.5f, "martian_enemy_dust") != null)
            DustBurstsSpawned++;
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        SoundManager.PlayNpcHit(4, GlobalPosition);
        HurtSoundCount++;
        int hp = Math.Max(1, Health?.MaxHealth ?? 500);
        int count = Math.Max(1, (int)Math.Ceiling(amount / (double)hp * 50.0));
        SpawnProbeDust(count, 1.2f);
    }

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        SoundManager.PlayNpcKill(14, GlobalPosition);
        DeathSoundCount++;
        SpawnProbeDust(10, 2.0f);
        base.OnDeath();
    }

    private void UpdateLightColor()
    {
        if (_light == null) return;
        _light.LightColor = State == 2
            ? new Color(1f, 0.15f, 0.15f) * 0.65f
            : new Color(0.53f, 0.81f, 0.92f) * 0.65f;
    }
}
