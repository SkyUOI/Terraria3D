using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla Player.CheckSpawn / RemoveSpawn / ChangeSpawn bed spawn point:
/// right-clicking a bed marks/clears the spawn point and broadcasts
/// Game.SpawnPointSet / Game.SpawnPointRemoved in ChatColors.ServerMessage.
/// </summary>
public partial class Player
{
    public bool HasBedSpawnPoint { get; private set; }
    public Vector3 BedSpawnPosition { get; private set; }
    public string BedSpawnFurnitureId { get; private set; } = string.Empty;

    private bool IsBedFurnitureId(string furnitureId) =>
        !string.IsNullOrEmpty(furnitureId) && furnitureId.EndsWith("Bed", StringComparison.Ordinal);

    private Vector3 BedStandingPosition(PlacedHouseItem bed) =>
        new(bed.GlobalPosition.X, bed.GlobalPosition.Y + FeetOffsetY, bed.GlobalPosition.Z);

    private bool IsSameBedSpawn(PlacedHouseItem bed) =>
        HasBedSpawnPoint && BedSpawnPosition.DistanceTo(BedStandingPosition(bed)) < 0.75f;

    /// <summary>Right-click bed: set a new spawn point, or remove the current bed spawn point.</summary>
    public bool TryToggleBedSpawn(PlacedHouseItem? bed)
    {
        if (bed == null || !GodotObject.IsInstanceValid(bed) || bed.IsQueuedForDeletion() ||
            bed.GetParent() != _main || !IsBedFurnitureId(bed.FurnitureId))
            return false;
        if (!CanSnapToChair(bed))
        {
            VanillaChat.SayServerMessage(_main, "Main.Game.BedObstructed");
            return true;
        }
        if (IsSameBedSpawn(bed))
        {
            ClearBedSpawnPoint(announce: true);
            return true;
        }
        HasBedSpawnPoint = true;
        BedSpawnPosition = BedStandingPosition(bed);
        BedSpawnFurnitureId = bed.FurnitureId;
        VanillaChat.SayServerMessage(_main, "Main.Game.SpawnPointSet");
        return true;
    }

    public void ClearBedSpawnPoint(bool announce = false)
    {
        bool wasSet = HasBedSpawnPoint;
        HasBedSpawnPoint = false;
        BedSpawnPosition = Vector3.Zero;
        BedSpawnFurnitureId = string.Empty;
        if (announce && wasSet && _main != null)
            VanillaChat.SayServerMessage(_main, "Main.Game.SpawnPointRemoved");
    }

    /// <summary>Restore the saved .plr bed spawn fields without world-side validation yet.</summary>
    public void RestoreBedSpawnState(bool hasSpawnPoint, Vector3 spawnPosition, string furnitureId)
    {
        HasBedSpawnPoint = hasSpawnPoint &&
            !string.IsNullOrWhiteSpace(furnitureId) &&
            spawnPosition != Vector3.Zero;
        BedSpawnPosition = HasBedSpawnPoint ? spawnPosition : Vector3.Zero;
        BedSpawnFurnitureId = HasBedSpawnPoint ? furnitureId : string.Empty;
    }

    private bool IsBedSpawnStillPresent()
    {
        if (!HasBedSpawnPoint || _main == null || !IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem bed || !GodotObject.IsInstanceValid(bed) ||
                bed.IsQueuedForDeletion() || bed.GetParent() != _main ||
                bed.FurnitureId != BedSpawnFurnitureId)
                continue;
            if (bed.GlobalPosition.DistanceTo(BedSpawnPosition - Vector3.Up * FeetOffsetY) <= 2.0f)
                return true;
        }
        return false;
    }

    private void ApplyBedSpawnPosition()
    {
        GlobalPosition = BedSpawnPosition;
        Velocity = Vector3.Zero;
        _wasAirborne = false;
        _fallStartY = BedSpawnPosition.Y;
        _canDoubleJump = Equipment.HasAccessory("CloudInABottle");
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;
        Enable = false;
        StartRunning();
    }

    /// <summary>Apply a valid saved bed spawn after PrepareSpawn (world load).</summary>
    public bool TryApplyBedSpawnPoint()
    {
        if (!HasBedSpawnPoint) return false;
        if (!IsBedSpawnStillPresent())
        {
            ClearBedSpawnPoint(announce: false);
            return false;
        }
        ApplyBedSpawnPosition();
        return true;
    }

    /// <summary>Called from DropDeathItems; applies the bed spawn after OnPlayerDeath finishes PrepareSpawn.</summary>
    public void QueueBedSpawnAfterDeath()
    {
        if (!HasBedSpawnPoint) return;
        Callable.From(ApplyBedSpawnAfterDeathDeferred).CallDeferred();
    }

    private void ApplyBedSpawnAfterDeathDeferred()
    {
        if (IsDead || !HasBedSpawnPoint) return;
        if (!IsBedSpawnStillPresent())
        {
            ClearBedSpawnPoint(announce: false);
            return;
        }
        ApplyBedSpawnPosition();
    }
}
