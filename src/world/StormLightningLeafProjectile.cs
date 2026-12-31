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
    }
}
