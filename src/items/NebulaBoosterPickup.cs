using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Dropped Nebula armor booster (vanilla item 3454 Life / 3455 Mana / 3453 Damage).
/// Uses the authentic 4-frame pickup sprites and grants a stacking Nebula buff on pickup.
/// </summary>
public partial class NebulaBoosterPickup : Node3D
{
    /// <summary>0 = Life (item 3454), 1 = Mana (item 3455), 2 = Damage (item 3453).</summary>
    public int Kind { get; set; }
    public Player? OwnerPlayer { get; set; }
    public float LifeSeconds { get; set; } = 10f;

    private Hd2dSprite? _sprite;
    private float _age;
    private float _bobClock;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("nebula_pickup");
        string spriteName = Kind switch
        {
            0 => "Item_3454",
            1 => "Item_3455",
            _ => "Item_3453",
        };
        _sprite = new Hd2dSprite
        {
            Name = "PickupSprite",
            SpriteName = spriteName,
            TotalFrames = 4,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 4,
            AnimationFps = 8f,
            PixelWorldSize = 0.030f,
            BottomOffsetY = -28f * 0.030f * 0.5f,
            AlwaysAnimate = true,
        };
        AddChild(_sprite);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _bobClock += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
            return;
        Vector3 playerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toPlayer = playerCenter - GlobalPosition;
        float distance = toPlayer.Length();
        if (distance <= 1.25f)
        {
            OwnerPlayer.CollectNebulaBooster(Kind);
            QueueFree();
            return;
        }
        if (distance < 4.5f && toPlayer.LengthSquared() > 0.001f)
            GlobalPosition += toPlayer.Normalized() * Mathf.Min(distance, 4.5f * dt);
        else
            GlobalPosition += Vector3.Up * Mathf.Sin(_bobClock * 3.2f) * 0.18f * dt;
    }
}
