using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// COM-18 sentry backpack interaction (vanilla 1.4.6.2 Heavy Sling / Scout's Sling /
/// Templar's Sling / Royal Guard's Harness, items 6172/6175/6176/6177):
/// - Walking past an owned sentry/tower while wearing a sling lifts it and carries it
///   above the player, matching Projectile.AI_Sentries_HeavySlingReposition intent.
/// - Right-clicking a nearby sentry picks it up for placement; right-clicking again
///   sets it down in front of the player (relocation), preserving the sentry and its
///   remaining lifetime.
/// </summary>
public partial class SpecialEquipmentController
{
    public const float SentryAutoPickupRadius = 1.45f;
    public const float SentryRelocateSearchRange = 8.0f;
    public const float SentryDropDistance = 2.35f;
    public const float SentryTowerCarryHeight = 1.15f;
    public const float SentryOrbCarryHeight = 2.15f;

    public bool SentryBackpackEquipped => Player?.Equipment?.HasSentryBackpack == true;
    public bool HasGolemSentryBackpackAccessory => Player?.Equipment?.HasGolemSentryBackpack == true;
    public bool HasSentryBackpackShield => Player?.Equipment?.HasRaisableShield == true;
    public int SentryBackpackAggroReduction => Player?.Equipment?.AggroReduction ?? 0;
    public void ClearAccessoriesForTest()
    {
        if (Player == null) return;
        foreach (var accessory in Player.Equipment.Accessories)
            accessory?.Clear();
    }
    public int SentryBackpackPickupCount { get; private set; }
    public int SentryBackpackRelocationCount { get; private set; }
    public float SentryBackpackGrabCooldown { get; private set; }
    public bool HasCarriedSentry => TryGetCarriedSentry(out _);
    public string CarriedSentryKind
    {
        get
        {
            if (!TryGetCarriedSentry(out var node)) return string.Empty;
            return node switch
            {
                Dd2SentryTower tower => tower.ItemId,
                PlayerSentry sentry => sentry.SentryKind,
                _ => string.Empty,
            };
        }
    }

    private void UpdateSentryBackpack(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || !Player.IsInsideTree()) return;
        if (SentryBackpackGrabCooldown > 0f)
            SentryBackpackGrabCooldown = Mathf.Max(0f, SentryBackpackGrabCooldown - dt);

        bool equipped = SentryBackpackEquipped;
        var tree = Player.GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("dd2_sentry"))
        {
            if (node is not Dd2SentryTower tower || !GodotObject.IsInstanceValid(tower) ||
                tower.IsQueuedForDeletion() || tower.IsNetworkProxy || tower.OwnerPlayer != Player)
                continue;
            TickTowerBackpack(tower, equipped, dt);
        }
        foreach (Node node in tree.GetNodesInGroup("player_sentry"))
        {
            if (node is not PlayerSentry sentry || !GodotObject.IsInstanceValid(sentry) ||
                sentry.IsQueuedForDeletion() || sentry.IsNetworkProxy || sentry.OwnerPlayer != Player)
                continue;
            TickSentryBackpack(sentry, equipped, dt);
        }
    }

    private void TickTowerBackpack(Dd2SentryTower tower, bool equipped, float dt)
    {
        if (tower.BackpackGrabCooldown > 0f)
            tower.BackpackGrabCooldown = Mathf.Max(0f, tower.BackpackGrabCooldown - dt);
        if (tower.IsCarriedBySentryBackpack)
        {
            if (!equipped)
            {
                tower.DropBackpackCarry(tower.GlobalPosition);
                return;
            }
            tower.GlobalPosition = ComputeSentryCarryPosition(SentryTowerCarryHeight);
            return;
        }
        if (!equipped || SentryBackpackGrabCooldown > 0f || tower.BackpackGrabCooldown > 0f) return;
        if (Player.GlobalPosition.DistanceTo(tower.GlobalPosition + Vector3.Up * 0.75f) > SentryAutoPickupRadius) return;
        if (tower.BeginBackpackCarry(Player))
        {
            tower.GlobalPosition = ComputeSentryCarryPosition(SentryTowerCarryHeight);
            SentryBackpackGrabCooldown = 0.25f;
            SentryBackpackPickupCount++;
            SoundManager.PlayLegacyNamedCue("Item_28");
        }
    }

    private void TickSentryBackpack(PlayerSentry sentry, bool equipped, float dt)
    {
        if (sentry.BackpackGrabCooldown > 0f)
            sentry.BackpackGrabCooldown = Mathf.Max(0f, sentry.BackpackGrabCooldown - dt);
        if (sentry.IsCarriedBySentryBackpack)
        {
            if (!equipped)
            {
                sentry.DropBackpackCarry(sentry.GlobalPosition);
                return;
            }
            sentry.GlobalPosition = ComputeSentryCarryPosition(SentryOrbCarryHeight);
            return;
        }
        if (!equipped || SentryBackpackGrabCooldown > 0f || sentry.BackpackGrabCooldown > 0f) return;
        if (Player.GlobalPosition.DistanceTo(sentry.GlobalPosition + Vector3.Up * 0.75f) > SentryAutoPickupRadius) return;
        if (sentry.BeginBackpackCarry(Player))
        {
            sentry.GlobalPosition = ComputeSentryCarryPosition(SentryOrbCarryHeight);
            SentryBackpackGrabCooldown = 0.25f;
            SentryBackpackPickupCount++;
            SoundManager.PlayLegacyNamedCue("Item_28");
        }
    }

    private Vector3 ComputeSentryCarryPosition(float height)
    {
        Vector3 side = Player.GlobalTransform.Basis.X;
        if (side.LengthSquared() > 0.001f) side = side.Normalized();
        else side = Vector3.Right;
        return Player.GlobalPosition + Vector3.Up * height + side * 0.45f;
    }

    /// <summary>Right-click handler: drop a carried sentry, otherwise pick up the nearest owned sentry.</summary>
    public bool TryHandleSentryBackpackRightClick()
    {
        if (!SentryBackpackEquipped || Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        var main = Player.GetTree()?.CurrentScene as Main;
        if (main?.MainGameUi?.BlocksWorldInput == true) return false;
        if (TryDropCarriedSentryInternal(null)) return true;
        if (TryPickUpNearestSentryForRelocation()) return true;
        return false;
    }

    /// <summary>Lift the nearest owned sentry/tower within range (requires a sentry backpack accessory).</summary>
    public bool TryPickUpNearestSentryForRelocation(float range = SentryRelocateSearchRange)
    {
        if (!SentryBackpackEquipped || Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        var tree = Player.GetTree();
        if (tree == null) return false;
        Node3D? best = null;
        float bestDistSq = range * range;
        void Consider(Node3D candidate)
        {
            if (!GodotObject.IsInstanceValid(candidate) || candidate.IsQueuedForDeletion()) return;
            float dsq = Player.GlobalPosition.DistanceSquaredTo(candidate.GlobalPosition);
            if (dsq > bestDistSq) return;
            bestDistSq = dsq;
            best = candidate;
        }
        foreach (Node node in tree.GetNodesInGroup("dd2_sentry"))
            if (node is Dd2SentryTower tower && !tower.IsNetworkProxy && tower.OwnerPlayer == Player &&
                !tower.IsCarriedBySentryBackpack)
                Consider(tower);
        foreach (Node node in tree.GetNodesInGroup("player_sentry"))
            if (node is PlayerSentry sentry && !sentry.IsNetworkProxy && sentry.OwnerPlayer == Player &&
                !sentry.IsCarriedBySentryBackpack)
                Consider(sentry);
        if (best == null) return false;
        bool started = best switch
        {
            Dd2SentryTower tower => tower.BeginBackpackCarry(Player),
            PlayerSentry sentry => sentry.BeginBackpackCarry(Player),
            _ => false,
        };
        if (!started) return false;
        SentryBackpackGrabCooldown = 0.25f;
        SentryBackpackPickupCount++;
        SentryBackpackRelocationCount++;
        SoundManager.PlayLegacyNamedCue("Item_28");
        return true;
    }

    /// <summary>Set a carried sentry down at an explicit relocation point (tests/showcase).</summary>
    public bool TryDropCarriedSentryAt(Vector3 position) => TryDropCarriedSentryInternal(position);

    private bool TryDropCarriedSentryInternal(Vector3? explicitPosition)
    {
        if (!TryGetCarriedSentry(out var node)) return false;
        Vector3 dropPos = explicitPosition ?? ComputeSentryDropPosition();
        bool dropped = node switch
        {
            Dd2SentryTower tower => tower.DropBackpackCarry(dropPos),
            PlayerSentry sentry => sentry.DropBackpackCarry(dropPos),
            _ => false,
        };
        if (!dropped) return false;
        SentryBackpackGrabCooldown = 0.2f;
        SentryBackpackRelocationCount++;
        SoundManager.PlayLegacyNamedCue("Item_28");
        if (Player.GetTree()?.CurrentScene is Main main)
            DeerclopsDustBurst.Spawn(main, dropPos + Vector3.Up * 0.2f, 8,
                new Color(0.82f, 0.78f, 0.66f), 1.5f, 0.35f, 0.25f, 0.07f, "sentry_backpack_dust");
        return true;
    }

    private bool TryGetCarriedSentry(out Node3D? node)
    {
        node = null;
        if (Player == null || !GodotObject.IsInstanceValid(Player) || !Player.IsInsideTree()) return false;
        var tree = Player.GetTree();
        if (tree == null) return false;
        foreach (Node candidate in tree.GetNodesInGroup("dd2_sentry"))
        {
            if (candidate is Dd2SentryTower tower && GodotObject.IsInstanceValid(tower) &&
                !tower.IsNetworkProxy && tower.OwnerPlayer == Player && tower.IsCarriedBySentryBackpack)
            {
                node = tower;
                return true;
            }
        }
        foreach (Node candidate in tree.GetNodesInGroup("player_sentry"))
        {
            if (candidate is PlayerSentry sentry && GodotObject.IsInstanceValid(sentry) &&
                !sentry.IsNetworkProxy && sentry.OwnerPlayer == Player && sentry.IsCarriedBySentryBackpack)
            {
                node = sentry;
                return true;
            }
        }
        return false;
    }

    private Vector3 ComputeSentryDropPosition()
    {
        Vector3 forward = Vector3.Forward;
        var camera = Player.GetViewport()?.GetCamera3D();
        if (camera != null)
        {
            forward = -camera.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() > 0.001f) forward = forward.Normalized();
            else forward = Vector3.Forward;
        }
        else
        {
            forward = -Player.GlobalBasis.Z;
            forward.Y = 0f;
            forward = forward.LengthSquared() > 0.001f ? forward.Normalized() : Vector3.Forward;
        }
        Vector3 horizontal = Player.GlobalPosition + forward * SentryDropDistance;
        var space = Player.GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var query = PhysicsRayQueryParameters3D.Create(
                horizontal + Vector3.Up * 2.6f,
                horizontal + Vector3.Down * 4.6f,
                uint.MaxValue,
                [Player.GetRid()]);
            var hit = space.IntersectRay(query);
            if (hit.Count > 0 && hit.TryGetValue("collider", out var collider) &&
                collider.AsGodotObject() is not Entity)
                return hit["position"].AsVector3();
        }
        return new Vector3(horizontal.X, Player.GlobalPosition.Y, horizontal.Z);
    }
}
