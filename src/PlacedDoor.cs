using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.net;
using Terraria3D.world;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    public const int DoorDirBack = 1;
    public const int DoorDirForward = -1;

    private int _doorDir = DoorDirBack;
    private bool _doorAutoOpened;
    private Node3D? _doorLockVisual;
    private DoorSwingPose _doorPose = DoorSwingPose.Perpendicular;
    private float _doorThickness = Constants.BlockSize;

    private enum DoorSwingPose
    {
        // Swung 90 degrees out of the frame, parked just outside the jamb.
        Perpendicular,
        // Swung flat against the wall face beside the frame (tight 1-cell corridors).
        WallFlat,
    }

    /// <summary>Current swing direction: +1 opens toward +Z (Back), -1 toward -Z (Forward).</summary>
    public int OpenDirection => _doorDir;
    /// <summary>True while this door was opened automatically and should auto-close when clear.</summary>
    public bool AutoOpened => _doorAutoOpened;
    public bool IsDoorLocked { get; private set; }
    public bool IsNetworkProxy { get; set; }
    public string DoorNetworkKey => $"door:{VoxelPos.X},{VoxelPos.Y},{VoxelPos.Z}";

    // Tile 10 is 1×3 in side view. Give the panel the two-cell width
    // of tile 11 along X. The hinge stays at the original voxel centre.
    internal static bool IsPanel(string id) =>
        id.EndsWith("Door", System.StringComparison.Ordinal) && HasModel(id);

    private Aabb DoorBoundsFor(int direction)
    {
        float s = Constants.BlockSize;
        if (direction == 0)
            return new Aabb(GlobalPosition - new Vector3(0.5f, 0, 0.5f) * s,
                new Vector3(2, 3, 1) * s);
        float t = _doorThickness;
        if (_doorPose == DoorSwingPose.WallFlat)
        {
            float x = GlobalPosition.X - 2.5f * s;
            float z = direction > 0
                ? GlobalPosition.Z + 0.5f * s
                : GlobalPosition.Z - 0.5f * s - t;
            return new Aabb(new Vector3(x, GlobalPosition.Y, z), new Vector3(2f * s, 3f * s, t));
        }
        // Perpendicular open leaf sits just outside the jamb on -X and sticks one
        // panel width (2 cells) out from the wall face on the swing side.
        float px = GlobalPosition.X - 0.5f * s - t;
        float pz = direction > 0
            ? GlobalPosition.Z + 0.5f * s
            : GlobalPosition.Z - 0.5f * s - 2f * s;
        return new Aabb(new Vector3(px, GlobalPosition.Y, pz), new Vector3(t, 3f * s, 2f * s));
    }

    private bool IsOpenLeafCell(Vector3I delta)
    {
        if ((uint)delta.Y >= 3) return false;
        if (_doorPose == DoorSwingPose.WallFlat)
            return delta.Z == _doorDir && (delta.X == -1 || delta.X == -2);
        return delta.X == -1 && (delta.Z == _doorDir || delta.Z == _doorDir * 2);
    }

    private static bool OpenCellsClear(Main main, Vector3I pos, int direction, DoorSwingPose pose)
    {
        if (main?.Terrain == null) return false;
        if (pose == DoorSwingPose.WallFlat)
        {
            for (int y = 0; y < 3; y++)
                for (int dx = -2; dx <= -1; dx++)
                    if (main.GetVoxelModel(pos + new Vector3I(dx, y, direction)) != 0) return false;
            return true;
        }
        for (int y = 0; y < 3; y++)
        {
            if (main.GetVoxelModel(pos + new Vector3I(-1, y, direction)) != 0) return false;
            if (main.GetVoxelModel(pos + new Vector3I(-1, y, direction * 2)) != 0) return false;
        }
        return true;
    }

    private DoorSwingPose PickOpenPose(Main? main, int direction)
    {
        if (main == null) return DoorSwingPose.Perpendicular;
        if (OpenCellsClear(main, VoxelPos, direction, DoorSwingPose.Perpendicular))
            return DoorSwingPose.Perpendicular;
        if (OpenCellsClear(main, VoxelPos, direction, DoorSwingPose.WallFlat))
            return DoorSwingPose.WallFlat;
        return DoorSwingPose.Perpendicular;
    }

    private void ApplyDoorPose()
    {
        if (_doorPivot is not Node3D hinge || !IsPanel(FurnitureId)) return;
        float s = Constants.BlockSize;
        float t = _doorThickness;
        if (!IsOpen)
        {
            // Closed canvas fills the 2x3 doorway opening (canvas center at doorway center).
            hinge.Position = new Vector3(0.5f * s, 0f, 0f);
            hinge.RotationDegrees = Vector3.Zero;
            return;
        }
        if (_doorPose == DoorSwingPose.WallFlat)
        {
            hinge.Position = new Vector3(-1.5f * s, 0f,
                _doorDir > 0 ? 0.5f * s + 0.5f * t : -0.5f * s - 0.5f * t);
            hinge.RotationDegrees = Vector3.Zero;
            return;
        }
        hinge.Position = new Vector3(-0.5f * s - 0.5f * t, 0f,
            _doorDir > 0 ? 1.5f * s : -1.5f * s);
        hinge.RotationDegrees = new Vector3(0f, _doorDir > 0 ? -90f : 90f, 0f);
    }

    internal Aabb DoorBounds => DoorBoundsFor(IsOpen ? _doorDir : 0);
    private Aabb ClosedDoorBounds => DoorBoundsFor(0);

    private static readonly string[] DoorTriggerGroups = ["player", "remote_player", "npc", "enemy"];

    private void SetupDoor(MeshInstance3D visual)
    {
        AddToGroup("placed_doors");
        if (GetParent() is Main doorMain)
            doorMain.SpatialIndex.RegisterDoor(this);
        SetPhysicsProcess(true);
        var hinge = new StaticBody3D { Name = "DoorHinge" };
        _doorPivot = hinge;
        AddChild(hinge);
        // The hinge owns the panel pose; the mesh and its collider stay centred on the
        // hinge origin so the whole leaf (visual + box) moves and rotates together.
        visual.Position = Vector3.Zero;
        hinge.AddChild(visual);
        var bounds = visual.Mesh.GetAabb();
        _doorThickness = bounds.Size.Z * visual.Scale.Z;
        hinge.AddChild(new CollisionShape3D
        {
            Position = bounds.GetCenter() * visual.Scale,
            Shape = new BoxShape3D { Size = bounds.Size * visual.Scale },
        });
        BuildDoorLockVisual(hinge);
        ApplyDoorPose();
    }

    /// <summary>
    /// Lock plate and keyhole mounted on the swinging door hinge so locked Lihzahrd
    /// doors read as secured from both faces. Hidden for every unlocked door.
    /// </summary>
    private void BuildDoorLockVisual(Node3D hinge)
    {
        var lockRoot = new Node3D
        {
            Name = "DoorLockVisual",
            Position = new Vector3(0.3125f, 0.72f, 0f),
            Visible = IsDoorLocked,
        };
        hinge.AddChild(lockRoot);
        _doorLockVisual = lockRoot;
        // Keep the plates just proud of the panel face for both 6-voxel and 8-voxel doors.
        float plateZ = _doorThickness * 0.5f + 0.015f;
        float slotZ = plateZ + 0.019f;

        var brass = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.58f, 0.20f),
            Metallic = 0.45f,
            Roughness = 0.42f,
        };
        var dark = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.055f, 0.04f, 0.025f),
            Roughness = 0.8f,
        };
        for (int side = -1; side <= 1; side += 2)
        {
            string suffix = side > 0 ? "Front" : "Back";
            lockRoot.AddChild(new MeshInstance3D
            {
                Name = $"LockPlate{suffix}",
                Position = new Vector3(0f, 0f, side * plateZ),
                Mesh = new BoxMesh { Size = new Vector3(0.20f, 0.25f, 0.03f) },
                MaterialOverride = brass,
            });
            lockRoot.AddChild(new MeshInstance3D
            {
                Name = $"LockKeyholeSlot{suffix}",
                Position = new Vector3(0f, -0.018f, side * slotZ),
                Mesh = new BoxMesh { Size = new Vector3(0.042f, 0.10f, 0.012f) },
                MaterialOverride = dark,
            });
            lockRoot.AddChild(new MeshInstance3D
            {
                Name = $"LockKeyholeRound{suffix}",
                Position = new Vector3(0f, 0.025f, side * slotZ),
                Mesh = new SphereMesh { Radius = 0.030f, Height = 0.060f },
                MaterialOverride = dark,
            });
        }
    }

    internal static PlacedHouseItem? SpawnDoor(Main main, string furnitureId, Vector3I voxelPos, bool isNetworkProxy)
    {
        if (main?.Terrain == null || !IsPanel(furnitureId)) return null;
        var door = new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = voxelPos,
            Position = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
            IsNetworkProxy = isNetworkProxy,
        };
        main.AddChild(door);
        return door;
    }

    internal static PlacedHouseItem? DoorAt(Main main, Vector3I cell, bool support = false)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.IsQueuedForDeletion() || door.GetParent() != main) continue;
            var d = cell - door.VoxelPos;
            if (support)
            {
                if (d.X == 0 && d.Z == 0 && d.Y is -1 or 3) return door;
            }
            else if ((uint)d.Y < 3)
            {
                // Both poses keep addressing the original 2x3 doorway frame (vanilla
                // tile 11 still spans the door frame) plus the parked open leaf cells.
                if (d.Z == 0 && (d.X == 0 || d.X == 1)) return door;
                if (door.IsOpen && door.IsOpenLeafCell(d)) return door;
            }
        }
        return null;
    }

    internal static PlacedHouseItem? DoorByNetworkKey(Main main, string key)
    {
        if (main?.GetTree() == null || string.IsNullOrEmpty(key)) return null;
        foreach (var node in main.GetTree().GetNodesInGroup("placed_doors"))
            if (node is PlacedHouseItem door && !door.IsQueuedForDeletion() &&
                door.GetParent() == main && door.DoorNetworkKey == key)
                return door;
        return null;
    }

    /// <summary>
    /// Reservation footprint used by placement checks: the closed 2x3 panel plus the
    /// open panel when swung, so new dynamic furniture cannot overlap an open door's
    /// closed footprint and later be clipped when the door swings back.
    /// </summary>
    internal static bool DoorReservesCell(Main main, Vector3I cell, PlacedHouseItem? ignore = null)
    {
        if (main?.GetTree() == null) return false;
        foreach (var node in main.GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door == ignore || door.IsQueuedForDeletion() || door.GetParent() != main) continue;
            var d = cell - door.VoxelPos;
            if ((uint)d.Y >= 3) continue;
            if (d.Z == 0 && (d.X == 0 || d.X == 1)) return true;
            if (door.IsOpen && door.IsOpenLeafCell(d)) return true;
        }
        return false;
    }

    private static bool ColumnClear(Main main, Vector3I bottom, PlacedHouseItem? ignore = null)
    {
        for (int y = 0; y < 3; y++)
        {
            var cell = bottom + Vector3I.Up * y;
            if (main.GetVoxelModel(cell) != 0 || FloorAt(main, cell) != null || DoorReservesCell(main, cell, ignore) ||
                CrateAt(main, cell) != null || BannerAt(main, cell) != null ||
                PlacedChest.At(main, cell) != null || main.Walls.MountedAt(cell) != null) return false;
        }
        foreach (string group in new[] { "placed_furniture", "placed_station", "placed_chest" })
        {
            foreach (var node in main.GetTree().GetNodesInGroup(group))
            {
                if (node == ignore || node.GetParent() != main || node.IsQueuedForDeletion()) continue;
                Vector3I? anchor = node switch
                {
                    PlacedHouseItem item => item.VoxelPos,
                    PlacedStation station => station.VoxelPos,
                    PlacedChest chest => chest.VoxelPos,
                    _ => null,
                };
                if (anchor is not { } pos) continue;
                var delta = pos - bottom;
                if (delta.X == 0 && delta.Z == 0 && (uint)delta.Y < 3) return false;
            }
        }
        return true;
    }

    internal static bool CanPlaceDoor(Main main, Vector3I bottom) =>
        Blocks.IsSolidModel(main.GetVoxelModel(bottom + Vector3I.Down)) &&
        Blocks.IsSolidModel(main.GetVoxelModel(bottom + Vector3I.Up * 3)) &&
        ColumnClear(main, bottom) && ColumnClear(main, bottom + Vector3I.Right);

    private static bool AnyBodyIntersects(Main main, Aabb box, Node3D? ignore = null)
    {
        if (main?.GetTree() == null) return false;
        var seen = new HashSet<ulong>();
        foreach (string group in DoorTriggerGroups)
        {
            foreach (Node node in main.GetTree().GetNodesInGroup(group))
            {
                if (node is not Node3D body || body == ignore || !GodotObject.IsInstanceValid(body) ||
                    body.IsQueuedForDeletion() || !seen.Add(body.GetInstanceId()))
                    continue;
                if (!TryGetDoorBodyBounds(body, out var bodyBox)) continue;
                if (box.Intersects(bodyBox)) return true;
            }
        }
        return false;
    }

    private static bool TryGetDoorBodyBounds(Node3D body, out Aabb box)
    {
        box = default;
        if (body is Player player)
        {
            var shape = player.BodyShape?.Shape;
            float radius = shape is CapsuleShape3D capsule ? capsule.Radius : 0.45f;
            float height = shape is CapsuleShape3D capHeight ? capHeight.Height : 1.45f;
            Vector3 center = player.GlobalPosition;
            box = new Aabb(center - new Vector3(radius, height * 0.5f, radius),
                new Vector3(radius * 2f, height, radius * 2f));
            return true;
        }
        if (body is RemotePlayerAvatar remote)
        {
            Vector3 center = remote.GlobalPosition;
            box = new Aabb(center - new Vector3(0.4f, 0.725f, 0.4f), new Vector3(0.8f, 1.45f, 0.8f));
            return true;
        }
        if (body is entities.Entity entity)
        {
            if (entity.IsDead || entity.IsFlying) return false;
            var collider = entity.HitCollider;
            if (collider?.Shape is CapsuleShape3D capsule)
            {
                Vector3 center = entity.GlobalPosition;
                box = new Aabb(center - new Vector3(capsule.Radius, capsule.Height * 0.5f, capsule.Radius),
                    new Vector3(capsule.Radius * 2f, capsule.Height, capsule.Radius * 2f));
                return true;
            }
            if (collider?.Shape is BoxShape3D boxShape)
            {
                Vector3 center = entity.GlobalPosition;
                box = new Aabb(center - boxShape.Size * 0.5f, boxShape.Size);
                return true;
            }
            Vector3 fallback = entity.GlobalPosition;
            box = new Aabb(fallback - new Vector3(0.4f, 0.9f, 0.4f), new Vector3(0.8f, 1.8f, 0.8f));
            return true;
        }
        box = default;
        return false;
    }

    private bool CanCloseDoor(Main main, bool forced)
    {
        if (!IsOpen) return false;
        if (forced) return true;
        if (AnyBodyIntersects(main, ClosedDoorBounds)) return false;
        if (AnyBodyIntersects(main, DoorBounds)) return false;
        return true;
    }

    internal bool TryOpenDoor(Main main, int direction, bool autoOpened, bool checkEntities = true, Node3D? ignoreBody = null)
    {
        if (IsOpen || IsQueuedForDeletion() || IsDoorLocked) return false;
        if (main?.Terrain == null) return false;
        direction = direction < 0 ? -1 : 1;
        // Vanilla WorldGen.OpenDoor validates only the destination swing tiles (no entity
        // test). Prefer swinging away from the actor, then the opposite side; prefer the
        // perpendicular 90-degree pose, falling back to a flat wall pose in tight spaces.
        foreach (int d in new[] { direction, -direction })
        {
            foreach (var pose in new[] { DoorSwingPose.Perpendicular, DoorSwingPose.WallFlat })
            {
                if (!OpenCellsClear(main, VoxelPos, d, pose)) continue;
                _doorDir = d;
                _doorPose = pose;
                IsOpen = true;
                _doorAutoOpened = autoOpened;
                ApplyDoorPose();
                return true;
            }
        }
        return false;
    }

    internal bool TryCloseDoor(Main main, bool forced = false, bool autoClose = false)
    {
        if (!IsOpen || IsQueuedForDeletion()) return false;
        if (!CanCloseDoor(main, forced)) return false;
        ApplyDoorState(false, _doorDir, false);
        return true;
    }

    /// <summary>Apply visual/collision door pose without entity or tile checks (network/load/forced).</summary>
    public void ApplyDoorState(bool open, int direction, bool autoOpened = false)
    {
        if (!IsDoorFurniture(FurnitureId)) return;
        _doorDir = direction < 0 ? DoorDirForward : DoorDirBack;
        IsOpen = open;
        _doorAutoOpened = open && autoOpened;
        if (IsPanel(FurnitureId))
        {
            // Recompute the open pose from voxel geometry so host, client mirrors and
            // reloaded saves always land on the same leaf transform.
            _doorPose = open ? PickOpenPose(GetParent() as Main, _doorDir) : DoorSwingPose.Perpendicular;
            ApplyDoorPose();
            return;
        }
        if (_doorPivot != null)
        {
            float angle = IsOpen ? (_doorDir > 0 ? -90f : 90f) : 0f;
            _doorPivot.RotationDegrees = new Vector3(0f, angle, 0f);
        }
        else
        {
            RotationDegrees = new Vector3(0f, IsOpen ? (_doorDir > 0 ? 90f : -90f) : 0f, 0f);
        }
    }

    public void ApplyDoorLocked(bool locked)
    {
        if (!IsDoorFurniture(FurnitureId)) return;
        IsDoorLocked = locked;
        if (_doorLockVisual != null && GodotObject.IsInstanceValid(_doorLockVisual))
            _doorLockVisual.Visible = locked;
        if (IsDoorLocked && IsOpen) ApplyDoorState(false, _doorDir, false);
    }

    internal bool ApplyUseLocal(Main main, Vector3 actorPosition)
    {
        if (IsDoorLocked)
        {
            var player = main.Player;
            if (player == null || !player.Inventory.ConsumeItem("TempleKey", 1)) return false;
            ApplyDoorLocked(false);
            // Local stand-in for vanilla sound 22 (Unlock_0) using the existing mechanism cue.
            SoundManager.Play("Mech_0", -4f, 0.04f);
            return true;
        }
        if (IsOpen)
        {
            bool closed = TryCloseDoor(main, false);
            if (closed) SoundManager.PlayDoor(false);
            return closed;
        }
        // Open away from the interacting actor, falling back to the other side if blocked.
        int preferred = actorPosition.Z < GlobalPosition.Z ? DoorDirBack : DoorDirForward;
        bool opened = TryOpenDoor(main, preferred, false);
        if (!opened) opened = TryOpenDoor(main, -preferred, false);
        if (opened) SoundManager.PlayDoor(true);
        return opened;
    }

    internal bool ApplyWireLocal(Main main)
    {
        if (IsOpen)
        {
            bool closed = TryCloseDoor(main, false);
            if (closed) SoundManager.PlayDoor(false);
            return closed;
        }
        // Vanilla Wiring.HitWireSingle tile 10/11: random swing direction, then try the opposite.
        int direction = GD.RandRange(0, 1) == 0 ? DoorDirBack : DoorDirForward;
        bool opened = TryOpenDoor(main, direction, false);
        if (!opened) opened = TryOpenDoor(main, -direction, false);
        if (opened) SoundManager.PlayDoor(true);
        return opened;
    }

    internal bool UseDoor(Main main) => UseDoorFrom(main, main.Player?.GlobalPosition ?? GlobalPosition);

    public bool UseDoorFrom(Main main, Vector3 actorPosition)
    {
        if (main?.Terrain == null || !IsDoorFurniture(FurnitureId)) return false;
        var net = main.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                bool unlockWithTempleKey = IsDoorLocked;
                if (unlockWithTempleKey &&
                    main.Player?.Inventory.ConsumeItem("TempleKey", 1) != true)
                    return false;
                return net.RequestDoorUse(this, actorPosition, unlockWithTempleKey);
            }
            bool changed = ApplyUseLocal(main, actorPosition);
            if (changed) net.NotifyHostDoorChanged(this);
            return changed;
        }
        return ApplyUseLocal(main, actorPosition);
    }

    public bool WireTriggerDoor(Main main)
    {
        if (main?.Terrain == null || !IsDoorFurniture(FurnitureId)) return false;
        var net = main.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient) return net.RequestDoorWire(this);
            bool changed = ApplyWireLocal(main);
            if (changed) net.NotifyHostDoorChanged(this);
            return changed;
        }
        return ApplyWireLocal(main);
    }

    /// <summary>Host/single-player automatic door opening while entities approach, plus auto-close when clear.</summary>
    internal void UpdateDoorAuto(Main main, float delta)
    {
        if (main?.Terrain == null || !IsDoorFurniture(FurnitureId) || IsQueuedForDeletion()) return;
        if (!IsInsideTree()) return;
        // Main IngameOptions Smart Doors preference: Disabled / Gamepad Only / Enabled.
        if (GameSettings.SmartDoors == 0) return;
        if (GameSettings.SmartDoors == 1 && Input.GetConnectedJoypads().Count == 0) return;
        var net = main.Network;
        if (net is { SessionActive: true } && net.IsClient) return; // host drives authoritative auto state
        if (IsOpen)
        {
            if (!_doorAutoOpened) return;
            Aabb closed = ClosedDoorBounds.Grow(0.12f);
            Aabb open = DoorBounds.Grow(0.10f);
            if (AnyBodyIntersects(main, closed) || AnyBodyIntersects(main, open))
                return;
            if (TryCloseDoor(main, false, true))
            {
                SoundManager.PlayDoor(false);
                net?.NotifyHostDoorChanged(this);
            }
            return;
        }
        Aabb approach = ClosedDoorBounds.Grow(0.14f);
        bool changed = false;
        foreach (string group in DoorTriggerGroups)
        {
            foreach (Node node in main.GetTree().GetNodesInGroup(group))
            {
                if (node is not Node3D body || !GodotObject.IsInstanceValid(body) ||
                    body.IsQueuedForDeletion() || !TryGetDoorBodyBounds(body, out var bodyBox))
                    continue;
                if (!approach.Intersects(bodyBox)) continue;
                int direction = DesiredDoorDirection(body, bodyBox);
                if (TryOpenDoor(main, direction, true, true, body) ||
                    TryOpenDoor(main, -direction, true, true, body))
                {
                    SoundManager.PlayDoor(true);
                    changed = true;
                    break;
                }
            }
            if (changed) break;
        }
        if (changed) net?.NotifyHostDoorChanged(this);
    }

    private int DesiredDoorDirection(Node3D body, Aabb bodyBox)
    {
        float moveZ = 0f;
        if (body is Player player) moveZ = player.LastMoveDirection.Z;
        else if (body is entities.Entity entity) moveZ = entity.Velocity.Z;
        if (Mathf.Abs(moveZ) > 0.05f) return moveZ > 0f ? DoorDirBack : DoorDirForward;
        Vector3 center = bodyBox.GetCenter();
        return center.Z < GlobalPosition.Z ? DoorDirBack : DoorDirForward;
    }

    internal bool TouchesDoorWire(HashSet<Vector3I> cells)
    {
        for (int y = 0; y < 3; y++)
        {
            var up = VoxelPos + Vector3I.Up * y;
            if (cells.Contains(up) || cells.Contains(up + Vector3I.Right)) return true;
            if (!IsOpen) continue;
            if (_doorPose == DoorSwingPose.WallFlat)
            {
                if (cells.Contains(up + new Vector3I(-1, 0, _doorDir)) ||
                    cells.Contains(up + new Vector3I(-2, 0, _doorDir))) return true;
            }
            else if (cells.Contains(up + new Vector3I(-1, 0, _doorDir)) ||
                     cells.Contains(up + new Vector3I(-1, 0, _doorDir * 2)))
            {
                return true;
            }
        }
        return false;
    }

    internal bool TakeDoor(Main main)
    {
        if (IsQueuedForDeletion()) return false;
        if (!MiningSystem.CanKillTileForDoor(main, this)) return false;
        var net = main.Network;
        if (net is { SessionActive: true } && net.IsClient)
            return net.RequestDoorRemove(DoorNetworkKey);
        if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, DoorBounds.GetCenter()) == null)
            return false;
        if (net is { SessionActive: true } && net.IsHosting)
            net.NotifyHostDoorRemoved(this);
        QueueFree();
        return true;
    }
}
