using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Projectile 400-402 spawned by Projectile 1091 on leafy tree tops.
/// AI style 14: friendly ranged, 10 damage, 3 penetrate, 360-tick life divided by 3
/// (120 ticks), upward acceleration -0.5 px/tick^2, water kill. 3D mapping reuses
/// MagicProjectile physics/damage and adds the vanilla upward acceleration; per-tick
/// Dust 6 trail and OnFire buff are not ported yet.
/// </summary>
public partial class StormLightningLeafProjectile : MagicProjectile
{
    public const float UpwardAccelPixelsPerTick2 = 0.5f;
    public float UpwardAccelerationWorld { get; set; } =
        UpwardAccelPixelsPerTick2 * Constants.BlockSize / 16f * 3600f;
    public int Dust6TrailSpawned { get; private set; }
    public int OnFireAppliedCount { get; private set; }
    public float LastOnFireSeconds { get; private set; }
    private float _trailAccumulatorTicks;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("storm_lightning_leaf");
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (!IsInsideTree() || IsQueuedForDeletion()) return;
        Velocity += Vector3.Up * UpwardAccelerationWorld * (float)delta;
        // Vanilla AI_014 Dust 6 trail (Dust.NewDust each tick); batched every 6 ticks
        // to avoid one VanillaDustBurst node per 60Hz frame in 3D.
        _trailAccumulatorTicks += (float)delta * 60f;
        if (_trailAccumulatorTicks >= 6f)
        {
            _trailAccumulatorTicks -= 6f;
            VanillaDustBurst.Spawn(GetParent(), GlobalPosition, 6, 1, 0.6f, 0.25f, 0.35f, 0.8f,
                "storm_lightning_leaf_dust", noGravity: true);
            Dust6TrailSpawned++;
        }
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > CollisionRadius + 0.6f) continue;
            float seconds = GD.RandRange(3, 6);
            entity.ApplyEntityDebuff("OnFire", seconds);
            OnFireAppliedCount++;
            LastOnFireSeconds = seconds;
        }
    }
}
