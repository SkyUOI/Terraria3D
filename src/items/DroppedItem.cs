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

    /// <summary>Vanilla Item.coinGrabRange = 350 px added when the Gold Ring accessory is equipped.</summary>
    public const float GoldRingCoinGrabRangeBonus = 350f * 0.03125f;

    /// <summary>Live pickup range including Heartreach's vanilla lifeGrabRange (250 px) on Heart/Star.</summary>
    public float EffectivePickupRadius
    {
        get
        {
            float radius = PickupRadius;
            if ((ItemId == "Heart" || ItemId == "Star") && Target != null &&
                GodotObject.IsInstanceValid(Target))
                radius += Target.HeartPickupRangeBonus;
            return radius;
        }
    }

    public static bool IsCoinItem(string? itemId) =>
        itemId is "CopperCoin" or "SilverCoin" or "GoldCoin" or "PlatinumCoin";

    public override void _Ready()
    {
        AddToGroup("dropped_item");
        if (ItemId == "DD2EnergyCrystal") PickupRadius += 1.5f; // vanilla extra +50 px pickup range
        if (IsCoinItem(ItemId) && Target != null && GodotObject.IsInstanceValid(Target) &&
            Target.HasGoldRingEquipped)
            PickupRadius += GoldRingCoinGrabRangeBonus;
        _visualMesh = DropVisual.Create(ItemId);
        AddChild(_visualMesh);
        DropVisual.Animate(_visualMesh, 0, 0.12f);
        // Apply a small random bounce so the item pops out of the dead entity
        var impulse = new Vector3(
            (float)(GD.Randf() - 0.5f) * 2f,
            (float)GD.Randf() * 4f + 2f,
            (float)(GD.Randf() - 0.5f) * 2f
        );
        ApplyCentralImpulse(impulse);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;

        if (_visualMesh != null)
            DropVisual.Animate(_visualMesh, _age, 0.12f);

        if (!_canPickup && _age >= PickupDelay)
            _canPickup = true;

        // Magnetic pull + pickup proximity
        if (_canPickup && Target != null)
        {
            float dist = GlobalPosition.DistanceTo(Target.GlobalPosition);
            float pickupRadius = EffectivePickupRadius;
            if (dist < pickupRadius)
            {
                TryPickup();
            }
            else if (dist < pickupRadius * 2.5f)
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

    // Player.PickupItem: instant restorative pickups never occupy an inventory slot.
    internal static bool ConsumeRestoration(Player player, string id)
    {
        if (id == "Heart") player.Health = Mathf.Min(player.EffectiveMaxHealth, player.Health + 20);
        else if (id == "Star") player.Mana = Mathf.Min(player.EffectiveMaxMana, player.Mana + 100);
        else return false;
        audio.SoundManager.PlayGrab();
        return true;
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

        int leftover = ConsumeRestoration(Target, ItemId) ? 0 : Target.Inventory.AddItem(ItemId, Amount);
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
