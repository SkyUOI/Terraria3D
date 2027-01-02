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

    /// <summary>Vanilla Item.prefix used when this stack is picked up.</summary>
    public int PrefixId { get; set; }

    /// <summary>Distance within which the player magnetically pulls this item (vanilla GetItemGrabRange).</summary>
    [Export]
    public float PickupRadius { get; set; } = 1.5f;

    /// <summary>Distance at which a pulled or touched item enters the player's inventory (vanilla hitbox touch).</summary>
    public const float CollectRadius = 0.75f;

    /// <summary>Vanilla WorldItem.DefaultGrabDelay (100 ticks at 60Hz) for player-thrown items.</summary>
    public const float PlayerThrowPickupDelay = 100f / 60f;

    /// <summary>Vanilla WorldItem.TryCombiningIntoNearbyItems range (30 px ≈ 1.875 blocks).</summary>
    public const float CombineRadius = 1.0f;

    /// <summary>Seconds before the item becomes pickup-able (brief pop for world drops; 100 ticks for player throws).</summary>
    [Export]
    public float PickupDelay { get; set; } = 0.15f;

    /// <summary>Optional explicit launch velocity (used by player item throws instead of random pop impulse).</summary>
    public Vector3? InitialVelocity { get; set; }

    /// <summary>Seconds before the item despawns if not picked up.</summary>
    [Export]
    public float DespawnTime { get; set; } = 300f;

    /// <summary>
    /// The player who can pick up this item. Set at spawn time, not via [Export]
    /// because it references a runtime object outside the scene.
    /// </summary>
    public Player? Target { get; set; }

    private float _age;
    private float _combineTimer = 0.25f;
    private bool _canPickup;
    private bool _beingPulled;
    private MeshInstance3D? _visualMesh;
    private Main? _main;
    private float _baseGravityScale = 1.5f;
    private float _shimmerTime;
    private bool _shimmered;
    private bool _inShimmer;
    private int _shimmerTransformCount;

    /// <summary>Elapsed lifetime in seconds (used for oldest-drop eviction at vanilla 400 cap).</summary>
    public float AgeSeconds => _age;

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
    /// <summary>Vanilla manaMagnet adds Item.manaGrabRange (300 px) to mana stars.</summary>
    public const float ManaMagnetStarGrabRangeBonus = 300f * 0.03125f;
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
            if (ItemId == "Star" && Target.Equipment.HasManaMagnet)
                radius += ManaMagnetStarGrabRangeBonus;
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
        if (Target != null && GodotObject.IsInstanceValid(Target))
            AddCollisionExceptionWith(Target);
        CreateVisual();
        if (InitialVelocity.HasValue)
        {
            LinearVelocity = InitialVelocity.Value;
        }
        else
        {
            // Apply a small random pop impulse (vanilla Item.NewItem: vx in [-3,3], vy in [1.5,4] upward).
            // ManaCloakStar uses vanilla's no-gravity random drift instead.
            var impulse = ItemId == "ManaCloakStar"
                ? new Vector3(
                    (float)(GD.Randf() - 0.5f) * 0.4f,
                    (float)(GD.Randf() - 0.5f) * 0.4f,
                    (float)(GD.Randf() - 0.5f) * 0.4f)
                : new Vector3(
                    (float)(GD.Randf() - 0.5f) * 2.2f,
                    (float)GD.Randf() * 2.2f + 1.8f,
                    (float)(GD.Randf() - 0.5f) * 2.2f);
            ApplyCentralImpulse(impulse);
        }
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
        else if (!_beingPulled)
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
        if (IsQueuedForDeletion()) return;
        float dt = (float)delta;
        _age += dt;
        UpdateShimmer(dt);

        if (_visualMesh != null)
            DropVisual.Animate(_visualMesh, _age, 0.12f);

        if (!_canPickup && _age >= PickupDelay && !(_shimmered && _shimmerTime > 0.01f))
            _canPickup = true;

        // Vanilla WorldItem.TryCombiningIntoNearbyItems: passively merge nearby identical stacks.
        _combineTimer -= dt;
        if (_combineTimer <= 0f)
        {
            _combineTimer = 0.25f;
            TryCombineNearby();
            if (IsQueuedForDeletion()) return;
        }

        // Vanilla Player.GrabItems: collect on body contact (CollectRadius), magnetically pull
        // within EffectivePickupRadius when the target can accept the item.
        bool pulledThisFrame = false;
        if (_canPickup && Target != null && GodotObject.IsInstanceValid(Target) &&
            Target.CanAcceptItemFromWorld(ItemId) && CanTargetAccept())
        {
            Vector3 targetCenter = Target.GlobalPosition + Vector3.Up * 0.6f;
            float grabRadius = EffectivePickupRadius;
            float distSq = GlobalPosition.DistanceSquaredTo(targetCenter);
            float feetDistSq = GlobalPosition.DistanceSquaredTo(Target.GlobalPosition);
            float closestDistSq = MathF.Min(distSq, feetDistSq);
            if (closestDistSq <= CollectRadius * CollectRadius)
            {
                TryPickup();
                if (IsQueuedForDeletion()) return;
            }
            else if (closestDistSq <= grabRadius * grabRadius)
            {
                pulledThisFrame = true;
                _shimmered = false;
                SetGravityScaleIfChanged(0f);
                if (!Freeze)
                    LinearVelocity = Vector3.Zero;
                Vector3 toPlayer = targetCenter - GlobalPosition;
                float dist = toPlayer.Length();
                if (dist > 0.001f)
                {
                    float pullSpeed = PullSpeedForItem();
                    float step = MathF.Min(dist, pullSpeed * dt);
                    GlobalPosition += (toPlayer / dist) * step;
                    if (dist - step <= CollectRadius * 0.5f)
                    {
                        TryPickup();
                        if (IsQueuedForDeletion()) return;
                    }
                }
            }
        }
        if (_beingPulled && !pulledThisFrame && !_inShimmer && !_shimmered)
            SetGravityScaleIfChanged(_baseGravityScale);
        _beingPulled = pulledThisFrame;

        // Vanilla WorldItem.DespawnIfMeetingConditions: Item 75 survives until daybreak, then
        // vanishes with DustID 15 x10 + GoreID 16/17 x3 (Remix worlds and shimmered drops skip).
        if (ShouldDespawnFallenStarInDaylight())
        {
            if (GetParent() is { } parent)
                FallenStarDespawnEffect.Spawn(parent, GlobalPosition + Vector3.Up * 0.15f, LinearVelocity);
            NotifyNetworkRemoved();
            QueueFree();
            return;
        }

        // Auto-despawn
        if (_age >= DespawnTime)
        {
            NotifyNetworkRemoved();
            QueueFree();
        }
    }

    private bool ShouldDespawnFallenStarInDaylight()
    {
        if (ItemId != "FallenStar") return false;
        _main ??= GetTree()?.CurrentScene as Main;
        var cycle = _main?.DayCycleNode;
        if (cycle == null) return false;
        return FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: !cycle.IsNight,
            remixWorld: WorldPlan.RemixTerrainActive,
            shimmered: _shimmered,
            beingGrabbed: _beingPulled);
    }

    private static bool IsInstantRestoration(string id) =>
        id is "Heart" or "Star" or "ManaCloakStar";

    private bool CanTargetAccept()
    {
        if (Target == null || string.IsNullOrEmpty(ItemId)) return false;
        if (IsInstantRestoration(ItemId)) return true;
        if (ItemId == "DD2EnergyCrystal") return true;
        if (Target.Inventory.CanAdd(ItemId, 1, PrefixId)) return true;
        return Target.IsVoidBagOpenInInventory && Target.CanVoidVaultAccept(ItemId) &&
            Target.VoidVaultCanAcceptItem(ItemId, PrefixId);
    }

    private float PullSpeedForItem()
    {
        // Vanilla PullItem_Pickup (12-15 px/tick ≈ 20-25 wu/s) for magnet-assisted items,
        // PullItem_Common (~5 px/tick ≈ 9.5 wu/s) for ordinary drops.
        if (ItemId == "ManaCloakStar" ||
            (IsCoinItem(ItemId) && Target?.HasGoldRingEquipped == true) ||
            ((ItemId == "Heart" || ItemId == "Star") && Target?.HeartPickupRangeBonus > 0f) ||
            (Target?.Equipment.HasAccessory("TreasureMagnet") == true) ||
            (Target?.Equipment.HasAccessory("HandOfCreation") == true))
            return 20f;
        return 9.5f;
    }

    /// <summary>Vanilla WorldItem.TryCombiningIntoNearbyItems (30 px range, same id/prefix, non-shimmer).</summary>
    public void TryCombineNearby()
    {
        if (_inShimmer || _shimmered || _shimmerTime > 0f || HasMeta("pickup_claimed") ||
            string.IsNullOrEmpty(ItemId) || Amount <= 0 || IsQueuedForDeletion())
            return;
        int maxStack = ItemRegistry.Get(ItemId)?.MaxStack ?? 1;
        if (maxStack <= 1 || Amount >= maxStack) return;
        var tree = GetTree();
        if (tree == null) return;
        float maxDistSq = CombineRadius * CombineRadius;
        ulong selfId = GetInstanceId();
        foreach (Node node in tree.GetNodesInGroup("dropped_item"))
        {
            if (node is not DroppedItem other || other == this ||
                !GodotObject.IsInstanceValid(other) || other.IsQueuedForDeletion())
                continue;
            if (other.GetInstanceId() <= selfId) continue;
            if (other.ItemId != ItemId || other.PrefixId != PrefixId || other.Amount <= 0) continue;
            if (other._inShimmer || other._shimmered || other._shimmerTime > 0f || other.HasMeta("pickup_claimed"))
                continue;
            if (GlobalPosition.DistanceSquaredTo(other.GlobalPosition) > maxDistSq) continue;

            int transfer = Math.Min(other.Amount, maxStack - Amount);
            if (transfer <= 0) break;
            other.Amount -= transfer;
            Amount += transfer;
            float ratio = (float)transfer / Amount;
            GlobalPosition = GlobalPosition.Lerp(other.GlobalPosition, ratio);
            if (!Freeze && !other.Freeze)
                LinearVelocity = LinearVelocity.Lerp(other.LinearVelocity, ratio);
            _age = MathF.Min(_age, other._age);
            if (other.Amount <= 0)
            {
                other.SetMeta("pickup_claimed", true);
                other.NotifyNetworkRemoved();
                other.QueueFree();
            }
            if (Amount >= maxStack) break;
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

    /// <summary>Test helper: run the normal pickup path immediately without proximity checks.</summary>
    public void PickupForTest() => TryPickup();

    private void TryPickup()
    {
        if (Target == null || string.IsNullOrEmpty(ItemId) || IsQueuedForDeletion()) return;
        if (!Target.CanAcceptItemFromWorld(ItemId)) return;
        if (ItemId == "DD2EnergyCrystal" &&
            (GetTree()?.CurrentScene as Main)?.WorldEvents?.ActiveInvasion != "OldOnesArmy")
        {
            QueueFree();
            return;
        }

        bool restored = ConsumeRestoration(Target, ItemId);
        int beforeAmount = Amount;
        int leftover = restored ? 0 : Target.Inventory.AddItem(ItemId, Amount, PrefixId);
        if (!restored && leftover > 0 && Target.IsVoidBagOpenInInventory &&
            Target.CanVoidVaultAccept(ItemId))
            leftover = Target.AddItemToVoidVault(ItemId, leftover, PrefixId);
        if (!restored && leftover < beforeAmount)
        {
            if (IsCoinItem(ItemId))
                audio.SoundManager.PlayCoins(GlobalPosition);
            else
                audio.SoundManager.PlayGrab(GlobalPosition);
        }
        if (!restored && leftover < beforeAmount)
            Target.NotifyItemPickup(ItemId, beforeAmount - leftover, PrefixId);
        else if (restored && beforeAmount > 0)
            Target.NotifyItemPickup(ItemId, beforeAmount, PrefixId);
        if (leftover <= 0)
        {
            _canPickup = false;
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
