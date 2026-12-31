using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Martian Probe (vanilla NPC 399, AI_080, NPC.cs 30848-30924): 3 px/tick
/// horizontal patrol with downward solid-tile clearance steering and wall
/// direction flips, 60-tick scan when the closest player is below within
/// 352 px, then no-tile-collide ascent (y up 0.1 px/tick^2 cap 10, away-from-
/// player x 0.05 px/tick^2 up to 4) for up to 180 ticks or above the world top,
/// triggering Main.StartInvasion(4).
/// </summary>
public partial class MartianProbe : Entity
{
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasProbeAudio => HurtSoundCount > 0 || DeathSoundCount > 0;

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
            Shape = new CapsuleShape3D
            {
                Radius = Ai080WidthPx * Ai080Pixel * 0.5f,
                Height = Ai080HeightPx * Ai080Pixel,
            },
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
        main.Network?.TrackHostEntity(probe);
        return probe;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_probe");
        AddToGroup("enemy");
        EnsureAi080Initialized();
        if (Player != null && GodotObject.IsInstanceValid(Player))
            AddCollisionExceptionWith(Player);
        _light = new OmniLight3D
        {
            LightColor = new Color(135f / 255f, 206f / 255f, 235f / 255f) * 0.65f,
            LightEnergy = 1.4f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        UpdateLightColor();
        _model3d = enemies.EnemyModel3D.TryAttach(this, "MartianProbe");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        TickAi080Runtime(dt);
        _model3d?.Update(dt);
    }

    /// <summary>Deterministic test helper: advance probe AI by the given seconds at 60 Hz.</summary>
    public void AdvanceProbeForTest(float seconds) => AdvanceAi080ForTest(seconds);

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
            ? new Color(1f, 0f, 0f) * 0.65f
            : new Color(135f / 255f, 206f / 255f, 235f / 255f) * 0.65f;
    }
}
