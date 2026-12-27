using Godot;

namespace Terraria3D;

/// <summary>
/// 3D adaptation of vanilla <c>PlayerSittingHelper</c>: right-click or Smart Interact
/// a chair/seat within 40 px (1.25 m) to sit; movement/jump/mount/removed support
/// stands the player up. Sitting contributes +5 fishing skill in
/// <see cref="items.FishingSystem"/> (Player.GetFishingConditions).
/// </summary>
public partial class Player
{
    /// <summary>Vanilla PlayerSittingHelper.ChairSittingMaxDistance = 40 px (2.5 tiles = 1.25 m).</summary>
    public const int ChairSittingMaxDistancePixels = 40;
    public const float ChairSittingMaxDistanceMeters = ChairSittingMaxDistancePixels * 0.03125f;

    /// <summary>3D mapping: lower the first-person eye while seated (vanilla torso drops ~half a tile).</summary>
    public const float SittingCameraDrop = 0.28f;

    private PlacedHouseItem? _sittingChair;

    public bool IsSitting { get; private set; }
    public bool SittingOnToilet { get; private set; }
    public PlacedHouseItem? SittingChair => _sittingChair;

    /// <summary>Vanilla sitting.TryGetSittingBlock: true only while the seated chair still exists and is valid.</summary>
    public bool IsSittingOnSeat => IsSitting && _sittingChair != null && GodotObject.IsInstanceValid(_sittingChair) &&
        _sittingChair.IsInsideTree() && !_sittingChair.IsQueuedForDeletion() &&
        _sittingChair.GetParent() == _main && PlacedHouseItem.IsSeatFurniture(_sittingChair);

    public bool IsSittingOnChair(PlacedHouseItem? chair) =>
        IsSittingOnSeat && chair != null && ReferenceEquals(_sittingChair, chair);

    public float SittingSeatHeight => _sittingChair != null && GodotObject.IsInstanceValid(_sittingChair)
        ? PlacedHouseItem.SeatHeight(_sittingChair.FurnitureId) : 0f;

    /// <summary>Camera local Y position (first person 0.40, third person 1.15; seated drops 0.28).</summary>
    public float CameraEyeHeightForTest => _camera3D?.Position.Y ?? 0f;

    public bool IsWithinChairSittingRange(PlacedHouseItem? chair)
    {
        if (chair == null || !GodotObject.IsInstanceValid(chair)) return false;
        Vector3 feet = GlobalPosition - Vector3.Up * FeetOffsetY;
        Vector2 playerXZ = new(GlobalPosition.X, GlobalPosition.Z);
        Vector2 seatXZ = new(chair.GlobalPosition.X, chair.GlobalPosition.Z);
        return playerXZ.DistanceTo(seatXZ) <= ChairSittingMaxDistanceMeters &&
            Mathf.Abs(feet.Y - chair.GlobalPosition.Y) <= ChairSittingMaxDistanceMeters;
    }

    private bool IsChairOccupiedByOther(PlacedHouseItem chair)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("player"))
            if (node is Player other && !ReferenceEquals(other, this) && other.IsSittingOnChair(chair))
                return true;
        return false;
    }

    private bool CanSnapToChair(PlacedHouseItem chair)
    {
        if (_main?.Terrain == null) return true;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        foreach (Vector3I cell in PlacedHouseItem.SeatCells(chair))
            if (tool.GetVoxel(cell) != 0) return false;
        return true;
    }

    /// <summary>Vanilla PlayerSittingHelper.SitDown: snap onto the chair or stand up when already seated there.</summary>
    public bool TrySitOnChair(PlacedHouseItem? chair)
    {
        if (chair == null || !GodotObject.IsInstanceValid(chair) || IsDead || _main == null ||
            chair.IsQueuedForDeletion() || chair.GetParent() != _main ||
            !PlacedHouseItem.IsSeatFurniture(chair)) return false;

        if (IsSittingOnChair(chair))
        {
            SitUp();
            return true;
        }
        if (!IsWithinChairSittingRange(chair)) return false;
        if (IsChairOccupiedByOther(chair)) return false;
        if (!CanSnapToChair(chair)) return false;

        if (SpecialEquip?.IsMounted == true)
        {
            SpecialEquip.ToggleMount();
            if (SpecialEquip?.IsMounted == true) return false;
        }
        SpecialEquip?.ReleaseHook();
        ResetGravityFlipIfNeeded();
        if (IsSitting)
            SitUp();

        Vector3 floor = chair.GlobalPosition;
        GlobalPosition = new Vector3(floor.X, floor.Y + FeetOffsetY, floor.Z);
        Rotation = new Vector3(0f, PlacedHouseItem.SeatFacingYaw(chair), 0f);
        if (_camera3D != null)
            _camera3D.Rotation = new Vector3(_camera3D.Rotation.X, 0f, 0f);
        _sittingChair = chair;
        SittingOnToilet = PlacedHouseItem.IsToiletSeat(chair.FurnitureId);
        IsSitting = true;
        Velocity = Vector3.Zero;
        _wasAirborne = false;
        _canDoubleJump = false;
        ApplySittingView();
        if (ThirdPersonView) RefreshAppearance();
        return true;
    }

    /// <summary>Vanilla PlayerSittingHelper.SitUp: leave the seat and restore standing view.</summary>
    public void SitUp()
    {
        if (!IsSitting) return;
        IsSitting = false;
        _sittingChair = null;
        SittingOnToilet = false;
        if (_camera3D != null)
        {
            float camYaw = _camera3D.Rotation.Y;
            if (Mathf.Abs(camYaw) > 0.00001f)
                Rotation = new Vector3(0f, Rotation.Y + camYaw, 0f);
            _camera3D.Rotation = new Vector3(_camera3D.Rotation.X, 0f, 0f);
        }
        ApplySittingView();
        if (ThirdPersonView) RefreshAppearance();
    }

    /// <summary>Vanilla PlayerSittingHelper.UpdateSitting: stand up on movement/jump/mount/invalid seat.</summary>
    private void UpdateSitting(float dt)
    {
        if (!IsSitting) return;
        if (IsDead || _main == null || !IsSittingOnSeat)
        {
            SitUp();
            return;
        }
        if (SpecialEquip?.IsMounted == true)
        {
            SitUp();
            return;
        }
        bool blocked = _mainGameUi?.BlocksMovement == true;
        if (!blocked &&
            (Input.IsActionPressed("move_left") || Input.IsActionPressed("move_right") ||
             Input.IsActionPressed("move_forward") || Input.IsActionPressed("move_back") ||
             Input.IsActionPressed("jump")))
        {
            SitUp();
            return;
        }
        // Vanilla locks player.Bottom to the seat tile while sitting.
        Vector3 seatFloor = _sittingChair!.GlobalPosition;
        GlobalPosition = new Vector3(seatFloor.X, seatFloor.Y + FeetOffsetY, seatFloor.Z);
        Velocity = Vector3.Zero;
    }

    private void ApplySittingView()
    {
        if (_camera3D != null)
        {
            Vector3 basePos = ThirdPersonView ? new Vector3(0f, 1.15f, 3.2f) : Vector3.Up * FirstPersonEyeHeight;
            _camera3D.Position = basePos + (IsSitting ? Vector3.Down * SittingCameraDrop : Vector3.Zero);
        }
    }

    /// <summary>Right-click use-tile chair interaction (vanilla Player.LookForTileInteractions).</summary>
    public bool TryUseChairAt(Vector2 point)
    {
        if (!Enable || _main?.Terrain == null || _mainGameUi == null || _mainGameUi.BlocksWorldInput ||
            _mainGameUi.PointInUi(point)) return false;
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return false;
        Vector3 from = camera.ProjectRayOrigin(point);
        Vector3 direction = camera.ProjectRayNormal(point);
        if (direction.LengthSquared() < 0.000001f) return false;
        direction = direction.Normalized();
        float range = TalkRange + from.DistanceTo(GlobalPosition);
        using var tool = _main.Terrain.GetVoxelTool();
        using var hit = tool?.Raycast(from, direction, range);
        if (hit != null) range = Mathf.Min(range, hit.Distance);
        Vector3 end = from + direction * range;

        PlacedHouseItem? best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem chair || !GodotObject.IsInstanceValid(chair) ||
                chair.IsQueuedForDeletion() || chair.GetParent() != _main ||
                !PlacedHouseItem.IsSeatFurniture(chair)) continue;
            if (!IsSittingOnChair(chair) && !IsWithinChairSittingRange(chair)) continue;
            Aabb bounds = PlacedHouseItem.SeatBounds(chair);
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(bounds.GetCenter());
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = chair;
        }
        return best != null && TrySitOnChair(best);
    }

    /// <summary>Deterministic test tick for the sitting update (normally called from Move).</summary>
    public void UpdateSittingForTest() => UpdateSitting(1f / 60f);
}
