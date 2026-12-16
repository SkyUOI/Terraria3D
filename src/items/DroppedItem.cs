using Godot;
using Terraria3D;

namespace Terraria3D.items;

/// <summary>
/// A physical item dropped into the 3D world. Falls with gravity, bounces
/// on spawn, and is picked up when the player walks near it.
/// Auto-despawns after <see cref="DespawnTime"/> seconds.
/// </summary>
public partial class DroppedItem : RigidBody3D
{
    /// <summary>Item type identifier (must exist in <see cref="ItemRegistry"/>).</summary>
    [Export]
    public string ItemId { get; set; } = "";

    /// <summary>Number of items in this stack.</summary>
    [Export]
    public int Amount { get; set; } = 1;

    /// <summary>Distance within which the player picks up this item.</summary>
    [Export]
    public float PickupRadius { get; set; } = 1.5f;

    /// <summary>Seconds before the item becomes pickup-able (gives time to see the bounce).</summary>
    [Export]
    public float PickupDelay { get; set; } = 0.8f;

    /// <summary>Seconds before the item despawns if not picked up.</summary>
    [Export]
    public float DespawnTime { get; set; } = 300f;

    /// <summary>
    /// The player who can pick up this item. Set at spawn time, not via [Export]
    /// because it references a runtime object outside the scene.
    /// </summary>
    public Player? Target { get; set; }

    private float _age;
    private bool _canPickup;
    private MeshInstance3D? _visualMesh;

    /// <summary>True once the spawn bounce delay elapsed and the item may be picked up.</summary>
    public bool CanBePickedUp => _canPickup;

    public override void _Ready()
    {
        AddToGroup("dropped_item");
        if (ItemId == "DD2EnergyCrystal") PickupRadius += 1.5f; // vanilla extra +50 px pickup range
        SetupVanillaVisual();
        // Apply a small random bounce so the item pops out of the dead entity
        var impulse = new Vector3(
            (float)(GD.Randf() - 0.5f) * 2f,
            (float)GD.Randf() * 4f + 2f,
            (float)(GD.Randf() - 0.5f) * 2f
        );
        ApplyCentralImpulse(impulse);
    }

    private void SetupVanillaVisual()
    {
        _visualMesh = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
        if (_visualMesh == null || string.IsNullOrEmpty(ItemId)) return;

        var tex = ItemArt.Icon(ItemId);
        if (tex == null) return;

        _visualMesh.Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.45f) };
        _visualMesh.MaterialOverride = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;

        if (_visualMesh != null)
            _visualMesh.Position = new Vector3(0f, 0.12f + Mathf.Sin(_age * 4f) * 0.06f, 0f);

        if (!_canPickup && _age >= PickupDelay)
            _canPickup = true;

        // Magnetic pull + pickup proximity
        if (_canPickup && Target != null)
        {
            float dist = GlobalPosition.DistanceTo(Target.GlobalPosition);
            if (dist < PickupRadius)
            {
                TryPickup();
            }
            else if (dist < PickupRadius * 2.5f)
            {
                Vector3 toPlayer = (Target.GlobalPosition - GlobalPosition).Normalized();
                GlobalPosition += toPlayer * (float)delta * 8.5f;
            }
        }

        // Auto-despawn
        if (_age >= DespawnTime)
        {
            NotifyNetworkRemoved();
            QueueFree();
        }
    }

    private void NotifyNetworkRemoved()
    {
        if (GetTree()?.CurrentScene is Main main)
            main.Network?.NotifyDropRemoved(this);
    }

    private void TryPickup()
    {
        if (Target == null || string.IsNullOrEmpty(ItemId)) return;
        if (ItemId == "DD2EnergyCrystal" &&
            (GetTree()?.CurrentScene as Main)?.WorldEvents?.ActiveInvasion != "OldOnesArmy")
        {
            QueueFree();
            return;
        }

        int leftover = Target.Inventory.AddItem(ItemId, Amount);
        if (leftover <= 0)
        {
            NotifyNetworkRemoved();
            QueueFree();
        }
        else
        {
            Amount = leftover;
            _age = 0f; // reset despawn timer so the player has more time to make space
        }
    }
}
