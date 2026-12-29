using System;
using System.Collections.Generic;
using Godot;
using Terraria3D;
using Terraria3D.world;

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
    private Main? _main;
    private float _baseGravityScale = 1.5f;
    private float _shimmerTime;
    private bool _shimmered;
    private bool _inShimmer;
    private int _shimmerTransformCount;

    /// <summary>True once the spawn bounce delay elapsed and the item may be picked up.</summary>
    public bool CanBePickedUp => _canPickup;
    /// <summary>Vanilla WorldItem.shimmerTime (0..1): advances in Shimmer, fades after transforming.</summary>
    public float ShimmerTime => _shimmerTime;
    /// <summary>True once the item has transformed/decrafted (vanilla WorldItem.shimmered).</summary>
    public bool Shimmered => _shimmered;
    public bool InShimmer => _inShimmer;
    public int ShimmerTransformCount => _shimmerTransformCount;

    /// <summary>Vanilla Item.coinGrabRange = 350 px added when the Gold Ring accessory is equipped.</summary>
    public const float GoldRingCoinGrabRangeBonus = 350f * 0.03125f;
    /// <summary>Vanilla Item.treasureGrabRange = 150 px added by Treasure Magnet and Hand of Creation.</summary>
    public const float TreasureMagnetGrabRangeBonus = 150f * 0.03125f;
    /// <summary>Vanilla Item.manaGrabRange = 300 px; ManaCloakStar (4143) always gets this bonus.</summary>
    public const float ManaCloakStarGrabRangeBonus = 300f * 0.03125f;
    /// <summary>Vanilla WorldItem.UpdateItem: ManaCloakStar despawns after 300 ticks (5 seconds).</summary>
    public const float ManaCloakStarDespawnTime = 5f;

    /// <summary>Live pickup range including vanilla accessory grab-range bonuses.</summary>
    public float EffectivePickupRadius
    {
        get
        {
            float radius = PickupRadius;
            if (Target == null || !GodotObject.IsInstanceValid(Target)) return radius;
            if (ItemId == "Heart" || ItemId == "Star")
                radius += Target.HeartPickupRangeBonus;
            if (ItemId == "ManaCloakStar")
                radius += ManaCloakStarGrabRangeBonus;
            if (Target.Equipment.HasAccessory("TreasureMagnet") ||
                Target.Equipment.HasAccessory("HandOfCreation"))
                radius += TreasureMagnetGrabRangeBonus;
            return radius;
        }
    }

    public static bool IsCoinItem(string? itemId) =>
        itemId is "CopperCoin" or "SilverCoin" or "GoldCoin" or "PlatinumCoin";

    public override void _Ready()
    {
        AddToGroup("dropped_item");
        _baseGravityScale = GravityScale;
        _main = GetTree()?.CurrentScene as Main;
        if (ItemId == "DD2EnergyCrystal") PickupRadius += 1.5f; // vanilla extra +50 px pickup range
        if (IsCoinItem(ItemId) && Target != null && GodotObject.IsInstanceValid(Target) &&
            Target.HasGoldRingEquipped)
            PickupRadius += GoldRingCoinGrabRangeBonus;
        if (ItemId == "ManaCloakStar")
        {
            // Vanilla ItemID.Sets.ItemNoGravity[4143] + WorldItem 300-tick lifetime.
            _baseGravityScale = 0f;
            GravityScale = 0f;
            DespawnTime = ManaCloakStarDespawnTime;
        }
        CreateVisual();
        // Apply a small random bounce so the item pops out of the dead entity.
        // ManaCloakStar uses vanilla's no-gravity random drift instead.
        var impulse = ItemId == "ManaCloakStar"
            ? new Vector3(
                (float)(GD.Randf() - 0.5f) * 0.4f,
                (float)(GD.Randf() - 0.5f) * 0.4f,
                (float)(GD.Randf() - 0.5f) * 0.4f)
            : new Vector3(
                (float)(GD.Randf() - 0.5f) * 2f,
                (float)GD.Randf() * 4f + 2f,
                (float)(GD.Randf() - 0.5f) * 2f);
        ApplyCentralImpulse(impulse);
    }

    private void CreateVisual()
    {
        if (_visualMesh != null && GodotObject.IsInstanceValid(_visualMesh))
            _visualMesh.QueueFree();
        _visualMesh = DropVisual.Create(ItemId);
        AddChild(_visualMesh);
        DropVisual.Animate(_visualMesh, _age, 0.12f);
    }

    /// <summary>Vanilla SpawnShimmeredItem: starts faded/hovering upward after a decraft spawn.</summary>
    public void BeginShimmered()
    {
        _shimmered = true;
        _shimmerTime = 1f;
        _canPickup = false;
        _age = 0f;
        _inShimmer = true;
        GravityScale = 0f;
        LinearVelocity = new Vector3(LinearVelocity.X * 0.1f, 0.55f, LinearVelocity.Z * 0.1f);
    }

    /// <summary>True when the current stack can transform/decraft in Shimmer (vanilla Item.CanShimmer).</summary>
    public bool CanShimmerNow()
    {
        _main ??= GetTree()?.CurrentScene as Main;
        return ShimmerTransforms.CanShimmer(ItemId, Amount, _main);
    }

    /// <summary>Immediately resolve the vanilla WorldItem.GetShimmered rules (also test hook).</summary>
    public bool ApplyShimmerTransform()
    {
        _main ??= GetTree()?.CurrentScene as Main;
        var resolution = ShimmerTransforms.Resolve(ItemId, Amount, _main);
        if (resolution.Action == ShimmerAction.None)
        {
            _shimmerTime = 0f;
            return false;
        }
        _shimmerTransformCount++;
        switch (resolution.Action)
        {
            case ShimmerAction.ChangeItem:
                ItemId = resolution.NewItemId;
                Amount = Math.Max(1, resolution.RemainingAmount);
                CreateVisual();
                MarkRemainingShimmered();
                break;
            case ShimmerAction.Decraft:
                foreach (var (ingredient, qty) in resolution.Drops ?? new List<(string ItemId, int Amount)>())
                {
                    var spawned = _main?.SpawnManager?.SpawnDroppedItem(ingredient, qty, GlobalPosition);
                    if (spawned != null) spawned.BeginShimmered();
                }
                if (resolution.RemainingAmount <= 0)
                {
                    NotifyNetworkRemoved();
                    QueueFree();
                    return true;
                }
                Amount = resolution.RemainingAmount;
                MarkRemainingShimmered();
                break;
            case ShimmerAction.CoinLuck:
                _main?.Player?.AddShimmerCoinLuck(
                    ShimmerTransforms.GetCoinLuckPoints(ItemId, Amount));
                NotifyNetworkRemoved();
                QueueFree();
                break;
            case ShimmerAction.StartSlimeRain:
                _main?.WorldEvents?.StartSlimeRain();
                if (resolution.RemainingAmount <= 0)
                {
                    NotifyNetworkRemoved();
                    QueueFree();
                }
                else
                {
                    Amount = resolution.RemainingAmount;
                    MarkRemainingShimmered();
                }
                break;
            case ShimmerAction.UnlockRainbowSlime:
                _main?.SpawnManager?.SpawnNpcAtPosition("TownSlimeRainbow", GlobalPosition);
                if (resolution.RemainingAmount <= 0)
                {
                    NotifyNetworkRemoved();
                    QueueFree();
                }
                else
                {
                    Amount = resolution.RemainingAmount;
                    MarkRemainingShimmered();
                }
                break;
        }
        return true;
    }

    private void MarkRemainingShimmered()
    {
        _shimmered = true;
        _shimmerTime = 1f;
        _canPickup = false;
        _age = 0f;
    }

    private float _shimmerProbeTimer;

    private void SetGravityScaleIfChanged(float target)
    {
        if (!Mathf.IsEqualApprox(GravityScale, target))
            GravityScale = target;
    }

    private void UpdateShimmer(float dt)
    {
        _main ??= GetTree()?.CurrentScene as Main;
        var fluids = _main?.FluidSystem;
        _shimmerProbeTimer -= dt;
        if (_inShimmer || _shimmered || _shimmerProbeTimer <= 0f)
        {
            _shimmerProbeTimer = 0.12f;
            bool probed = false;
            if (fluids != null)
            {
                probed = fluids.GetFluidAt(GlobalPosition) == FluidType.Shimmer ||
                    fluids.GetFluidAt(GlobalPosition + Vector3.Up * 0.1f) == FluidType.Shimmer;
            }
            _inShimmer = probed;
        }
        bool inShimmer = _inShimmer;

        if (_shimmered)
        {
            // Vanilla WorldItem.UpdateItem: shimmered items have gravity = 0 forever; inside
            // Shimmer they drift upward (velocity.Y -= 0.05/tick), outside they damp to a hover.
            SetGravityScaleIfChanged(0f);
            var velocity = LinearVelocity;
            if (inShimmer)
            {
                velocity.Y = Mathf.MoveToward(velocity.Y, 0.9f, 3.5f * dt);
                velocity.X = Mathf.MoveToward(velocity.X, 0f, 4f * dt);
                velocity.Z = Mathf.MoveToward(velocity.Z, 0f, 4f * dt);
            }
            else
            {
                velocity = velocity.MoveToward(Vector3.Zero, 2.5f * dt);
            }
            LinearVelocity = velocity;
        }
        else if (inShimmer)
        {
            // Untransformed items sink slowly through Shimmer while shimmerTime charges.
            SetGravityScaleIfChanged(0f);
            var velocity = LinearVelocity;
            velocity.Y = Mathf.MoveToward(velocity.Y, -0.2f, 2.0f * dt);
            velocity.X = Mathf.MoveToward(velocity.X, 0f, 4f * dt);
            velocity.Z = Mathf.MoveToward(velocity.Z, 0f, 4f * dt);
            LinearVelocity = velocity;
        }
        else
        {
            SetGravityScaleIfChanged(_baseGravityScale);
        }

        if (!_shimmered)
        {
            if (inShimmer && CanShimmerNow())
            {
                _shimmerTime = Math.Min(0.9f, _shimmerTime + dt * 0.6f);
                if (_shimmerTime >= 0.9f - 0.0001f)
                    ApplyShimmerTransform();
            }
            else if (_shimmerTime > 0f)
            {
                _shimmerTime = Math.Max(0f, _shimmerTime - dt * 0.6f);
            }
        }
        else if (_shimmerTime > 0f)
        {
            _shimmerTime = Math.Max(0f, _shimmerTime - dt * 0.6f);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        UpdateShimmer(dt);

        if (_visualMesh != null)
            DropVisual.Animate(_visualMesh, _age, 0.12f);

        if (!_canPickup && _age >= PickupDelay && !(_shimmered && _shimmerTime > 0.01f))
            _canPickup = true;

        // Magnetic pull + pickup proximity (quick squared-distance bound before accessory scan)
        if (_canPickup && Target != null)
        {
            float distSq = GlobalPosition.DistanceSquaredTo(Target.GlobalPosition);
            if (distSq < 400f)
            {
                float dist = MathF.Sqrt(distSq);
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
        else if (id == "ManaCloakStar") player.Mana = Mathf.Min(player.EffectiveMaxMana, player.Mana + 50);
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
