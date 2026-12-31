using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 813: Dreadnautilus CallForHelp spawn marker. Its type-813
/// branch of AI_108 (Projectile.cs 28923-29236) fades a 32x32 projectile in for
/// 40 ticks, spawns NPC 619 Blood Squid at tick 90, holds through tick 120 and
/// fades out until tick 180.
/// </summary>
public partial class BloodNautilusSpawnMarker : Node3D
{
    public const int SpawnNpcId = 619;
    public const int SoundTick = 90;
    public const float PixelWorldSize = 0.03125f;

    public string SpriteName => "Projectile_813";
    public int SpriteFrames => 1;
    public int SpawnedNpcId => SpawnNpcId;
    public BloodMoonFishingEnemy? OwnerDreadnautilus { get; set; }
    public BloodMoonFishingEnemy.Ai117MarkerState MarkerState { get; private set; } =
        BloodMoonFishingEnemy.InitialAi117MarkerState();
    public float Ai0 => MarkerState.Ai0;
    public float MarkerScale => MarkerState.Scale;
    public float MarkerAlpha => MarkerState.Alpha;
    public float MarkerRotation => MarkerState.Rotation;
    public int TicksProcessed { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool SquidSpawned { get; private set; }

    private float _tickAccumulator;
    private Hd2dSprite? _sprite;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("blood_moon_projectile");
        _sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "Projectile_813",
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 1,
            AnimationFps = 1f,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = 0f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        SyncVisual();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0f) return;
        _tickAccumulator += dt * 60f;
        int steps = (int)_tickAccumulator;
        if (steps <= 0) return;
        _tickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            StepRuntimeTick();
        }
    }

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            StepRuntimeTick();
        }
    }

    private void StepRuntimeTick()
    {
        MarkerState = BloodMoonFishingEnemy.StepAi117MarkerState(MarkerState);
        TicksProcessed++;
        if (MarkerState.SoundAt90)
            SoundManager.PlayLegacyNamedCue("Item_8");
        if (MarkerState.SpawnSquidThisTick && !SquidSpawned)
            SpawnBloodSquid();
        if (TicksProcessed % 6 == 0 && MarkerState.Ai0 <= 180)
        {
            int dustId = TicksProcessed % 12 == 0
                ? BloodMoonFishingEnemy.Ai117MarkerToneDustId
                : BloodMoonFishingEnemy.Ai117MarkerAltDustId;
            SpawnMarkerDust(dustId, 1);
        }
        if (MarkerState.Ai0 > 50 && MarkerState.Ai0 <= 180 &&
            (int)MarkerState.Ai0 % 12 == 0)
            SpawnMarkerDust(90, 1);
        SyncVisual();
        if (MarkerState.Finished)
            QueueFree();
    }

    private void SpawnBloodSquid()
    {
        SquidSpawned = true;
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var squid = BloodMoonFishingEnemy.Spawn(main, SpawnNpcId, GlobalPosition);
        if (squid == null) return;
        if (OwnerDreadnautilus != null &&
            GodotObject.IsInstanceValid(OwnerDreadnautilus))
            OwnerDreadnautilus.NotifyAi117SquidSpawnedPublic();
    }

    private void SpawnMarkerDust(int dustId, int count)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var burst = VanillaDustBurst.Spawn(main, GlobalPosition, dustId, count,
            1.4f, 0.35f, 0.35f, 0.8f, "blood_moon_enemy_dust", true);
        if (burst != null)
            DustBurstsSpawned++;
    }

    private void SyncVisual()
    {
        if (_sprite == null || !GodotObject.IsInstanceValid(_sprite)) return;
        _sprite.Scale = Vector3.One * Mathf.Max(0.001f, MarkerState.Scale);
        _sprite.Rotation = new Vector3(0f, 0f, -MarkerState.Rotation);
        // Terraria alpha 255 is fully transparent (ticks <=50 and final fade),
        // alpha 0 is fully opaque (tick 90..120).
        _sprite.Visible = MarkerState.Alpha < 255f;
    }
}
