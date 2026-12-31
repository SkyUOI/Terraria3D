using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>What kind of world object Smart Interact resolved under the aim ray.</summary>
public enum SmartInteractKind
{
    None,
    Npc,
    Chest,
    Door,
    Switch,
    Pylon,
    PotionOfReturn,
    Fixture,
    Seat,
    LihzahrdAltar,
}

/// <summary>Resolved Smart Interact candidate for the current frame.</summary>
public readonly struct SmartInteractTarget
{
    public bool Showing { get; init; }
    public bool Genuine { get; init; }
    public bool Fake { get; init; }
    public SmartInteractKind Kind { get; init; }
    public Vector3I VoxelPos { get; init; }
    public Vector3I[] Cells { get; init; }
    public Vector3I[] SelectedCells { get; init; }
    /// <summary>World-space center of the object's highlight box (NPCs/portals/objects).</summary>
    public Vector3 WorldCenter { get; init; }
    /// <summary>World-space full size of the object's highlight box.</summary>
    public Vector3 WorldSize { get; init; }
    public Node? TargetNode { get; init; }
    public Npc? Npc { get; init; }
    public PlacedChest? Chest { get; init; }
    public PlacedHouseItem? HouseItem { get; init; }
    public WiringSystem.WiredDevice? Device { get; init; }
    public PlacedPylon? Pylon { get; init; }
    public string TargetId { get; init; }
    public string TargetName { get; init; }
    public float DistanceFromCursor { get; init; }

    public static SmartInteractTarget Empty => new()
    {
        Kind = SmartInteractKind.None,
        Cells = Array.Empty<Vector3I>(),
        SelectedCells = Array.Empty<Vector3I>(),
        TargetId = string.Empty,
        TargetName = string.Empty,
    };
}

/// <summary>
/// 3D replication of vanilla Terraria 1.4.6.2 <c>SmartInteractSystem</c> and its
/// candidate providers. Provider priority follows
/// <c>GameContent.ObjectInteractions.SmartInteractSystem</c>:
/// Potion of Return gate -> projectile (unused in project) -> NPC -> tile/object targets.
/// The cursor target is the 3D aim ray, and each provider reports the distance from
/// that ray to its candidate box; the closest genuine candidate wins and turns cyan
/// in <see cref="SmartCursorOverlay"/> (Main.DrawSmartInteract).
/// </summary>
public sealed class SmartInteractSystem
{
    private readonly List<SmartInteractTarget> _candidates = new(4);

    public SmartInteractTarget Current { get; private set; } = SmartInteractTarget.Empty;

    public void Clear()
    {
        _candidates.Clear();
        Current = SmartInteractTarget.Empty;
    }

    public void RunQuery(
        Player player,
        Main main,
        Vector3 aimOriginWorld,
        Vector3 aimDirWorld,
        bool fullInteraction,
        float reach)
    {
        Clear();
        if (player == null || !GodotObject.IsInstanceValid(player) || main?.Terrain == null) return;

        Vector3 dir = aimDirWorld.LengthSquared() > 1e-6f ? aimDirWorld.Normalized() : -Vector3.Forward;

        // Provider 1: Potion of Return home gate (vanilla PotionOfReturnSmartInteractCandidateProvider).
        if (TryProvidePotionOfReturn(player, main, aimOriginWorld, dir, reach, out var candidate))
        {
            _candidates.Add(candidate);
            if (candidate.DistanceFromCursor <= 0f)
            {
                ChooseBest();
                return;
            }
        }

        // Provider 2: Projectile interaction (vanilla ProjectileSmartInteractCandidateProvider)
        // is not used by Terraria3D; there are no cursor-interactable projectiles.

        // Provider 3: Town NPC (vanilla NPCSmartInteractCandidateProvider).
        if (fullInteraction &&
            TryProvideNpc(player, main, aimOriginWorld, dir, reach, out candidate))
        {
            _candidates.Add(candidate);
            if (candidate.DistanceFromCursor <= 0f)
            {
                ChooseBest();
                return;
            }
        }

        // Provider 4: Tile/object targets (vanilla TileSmartInteractCandidateProvider).
        if (TryProvideTile(player, main, aimOriginWorld, dir, reach, out candidate))
        {
            _candidates.Add(candidate);
            if (candidate.DistanceFromCursor <= 0f)
            {
                ChooseBest();
                return;
            }
        }

        ChooseBest();
    }

    private void ChooseBest()
    {
        if (_candidates.Count == 0)
        {
            Current = SmartInteractTarget.Empty;
            return;
        }

        SmartInteractTarget best = _candidates[0];
        float bestDistance = best.DistanceFromCursor;
        for (int i = 1; i < _candidates.Count; i++)
        {
            if (_candidates[i].DistanceFromCursor >= bestDistance) continue;
            best = _candidates[i];
            bestDistance = best.DistanceFromCursor;
        }
        Current = best;
    }

    private static bool TryProvidePotionOfReturn(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        out SmartInteractTarget target)
    {
        target = SmartInteractTarget.Empty;
        if (!player.PotionOfReturnActive) return false;

        PotionOfReturnPortal? home = null;
        foreach (Node node in player.GetTree().GetNodesInGroup("potion_of_return_portal"))
        {
            if (node is PotionOfReturnPortal portal && GodotObject.IsInstanceValid(portal) &&
                portal.IsHomePortal && !portal.IsQueuedForDeletion())
            {
                home = portal;
                break;
            }
        }
        if (home == null) return false;

        Vector3 center = home.GlobalPosition;
        Vector3 size = new(1.1f, 1.4f, 1.1f);
        if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, out float distance))
            return false;

        target = new SmartInteractTarget
        {
            Showing = true,
            Genuine = true,
            Kind = SmartInteractKind.PotionOfReturn,
            VoxelPos = (Vector3I)main.Terrain.ToLocal(center).Floor(),
            Cells = Array.Empty<Vector3I>(),
            SelectedCells = Array.Empty<Vector3I>(),
            WorldCenter = center,
            WorldSize = size,
            TargetNode = home,
            TargetId = "PotionOfReturn",
            TargetName = ItemArt.Name("PotionOfReturn"),
            DistanceFromCursor = distance,
        };
        return true;
    }

    private static bool TryProvideNpc(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        out SmartInteractTarget target)
    {
        target = SmartInteractTarget.Empty;
        SceneTree? tree = main.GetTree();
        if (tree == null) return false;

        Npc? best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc)) continue;
            if (npc.IsDead || npc.IsQueuedForDeletion() || !npc.IsInsideTree()) continue;
            // Bound/unconscious rescue NPCs remain valid interactables; they are Npc subtypes.
            Vector3 center = npc.GlobalPosition + Vector3.Up * 0.45f;
            Vector3 size = new(0.95f, 1.8f, 0.95f);
            if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, out float distance)) continue;
            if (distance >= bestDistance) continue;
            best = npc;
            bestDistance = distance;
        }
        if (best == null) return false;

        Vector3 bestCenter = best.GlobalPosition + Vector3.Up * 0.45f;
        target = new SmartInteractTarget
        {
            Showing = true,
            Genuine = true,
            Kind = SmartInteractKind.Npc,
            VoxelPos = (Vector3I)main.Terrain.ToLocal(bestCenter).Floor(),
            Cells = Array.Empty<Vector3I>(),
            SelectedCells = Array.Empty<Vector3I>(),
            WorldCenter = bestCenter,
            WorldSize = new Vector3(0.95f, 1.8f, 0.95f),
            TargetNode = best,
            Npc = best,
            TargetId = best.TypeId,
            TargetName = best.GivenName,
            DistanceFromCursor = bestDistance,
        };
        return true;
    }

    private static bool TryProvideTile(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        out SmartInteractTarget target)
    {
        target = SmartInteractTarget.Empty;
        SceneTree? tree = main.GetTree();
        if (tree == null || main.Terrain == null) return false;

        SmartInteractTarget best = SmartInteractTarget.Empty;
        float bestDistance = float.PositiveInfinity;
        VoxelTool? sharedTool = null;

        try
        {
            void Consider(
                SmartInteractKind kind,
                Node node,
                Vector3 center,
                Vector3 size,
                Func<Vector3I[]> cellsFactory,
                string targetId,
                Func<string> nameFactory,
                Vector3I voxelPos,
                Npc? npc = null,
                PlacedChest? chest = null,
                PlacedHouseItem? house = null,
                WiringSystem.WiredDevice? device = null,
                PlacedPylon? pylon = null)
            {
                if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, bestDistance, ref sharedTool, out float distance)) return;
                if (distance >= bestDistance) return;
                bestDistance = distance;
                Vector3I[] cells = cellsFactory();
                best = new SmartInteractTarget
                {
                    Showing = true,
                    Genuine = true,
                    Kind = kind,
                    VoxelPos = voxelPos,
                    Cells = cells,
                    SelectedCells = cells,
                    WorldCenter = center,
                    WorldSize = size,
                    TargetNode = node,
                    Npc = npc,
                    Chest = chest,
                    HouseItem = house,
                    Device = device,
                    Pylon = pylon,
                    TargetId = targetId,
                    TargetName = nameFactory(),
                    DistanceFromCursor = distance,
                };
            }

            // Lihzahrd Altar (vanilla tile 237): right-click with a Lihzahrd Power Cell.
            if (tree.HasGroup("placed_station"))
                foreach (Node node in tree.GetNodesInGroup("placed_station"))
                {
                    if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                        station.IsQueuedForDeletion() || station.GetParent() != main ||
                        station.StationId != "LihzahrdAltar")
                        continue;
                    Vector3 center = station.GlobalPosition + Vector3.Up * 0.55f;
                    Vector3 size = new(1.5f, 1.1f, 1.5f);
                    Consider(SmartInteractKind.LihzahrdAltar, station, center, size,
                        () => [station.VoxelPos], "LihzahrdAltar",
                        () => ItemArt.Name("LihzahrdAltar"), station.VoxelPos);
                }

            // Storage chests / dressers (vanilla tile 21/441/468/88 etc.).
            if (tree.HasGroup("storage_chests"))
                foreach (Node node in tree.GetNodesInGroup("storage_chests"))
                {
                    if (node is not PlacedChest chest || !GodotObject.IsInstanceValid(chest)) continue;
                    if (chest.IsQueuedForDeletion() || chest.GetParent() != main) continue;
                    Consider(SmartInteractKind.Chest, chest, chest.Bounds.GetCenter(), chest.Bounds.Size,
                        () => ChestInteractionCells(chest), chest.ChestKey, () => chest.DisplayName, chest.VoxelPos, chest: chest);
                }

            // Fake trapped chests (vanilla tile 441/468): same chest target, but activation fires wires.
            if (tree.HasGroup("trapped_chests"))
                foreach (Node node in tree.GetNodesInGroup("trapped_chests"))
                {
                    if (node is not PlacedChest chest || !chest.IsTrappedChest || !GodotObject.IsInstanceValid(chest)) continue;
                    if (chest.IsQueuedForDeletion() || chest.GetParent() != main) continue;
                    Consider(SmartInteractKind.Chest, chest, chest.Bounds.GetCenter(), chest.Bounds.Size,
                        () => ChestInteractionCells(chest), chest.ChestKey, () => chest.DisplayName, chest.VoxelPos, chest: chest);
                }

            // Doors / tall gates (vanilla tile 10/388/389).
            if (tree.HasGroup("placed_doors"))
                foreach (Node node in tree.GetNodesInGroup("placed_doors"))
                {
                    if (node is not PlacedHouseItem door || !GodotObject.IsInstanceValid(door)) continue;
                    if (door.IsQueuedForDeletion() || door.GetParent() != main) continue;
                    Consider(SmartInteractKind.Door, door, door.DoorBounds.GetCenter(), door.DoorBounds.Size,
                        () => DoorInteractionCells(door), door.FurnitureId, () => ItemArt.Name(door.FurnitureId), door.VoxelPos, house: door);
                }

            // Wiring switches and levers (vanilla tile 132/136/425 + fixtures).
            if (main.Wiring != null)
            {
                foreach (WiringSystem.WiredDevice device in main.Wiring.Devices)
                {
                    if (device.DeviceType is not ("Switch" or "Lever")) continue;
                    Vector3 center = main.Terrain.ToGlobal((Vector3)device.VoxelPos + Vector3.One * 0.5f);
                    Vector3 size = new Vector3(0.6f, 0.7f, 0.6f);
                    Consider(SmartInteractKind.Switch, device.Visual ?? (Node)main.Wiring, center, size,
                        () => [device.VoxelPos], device.DeviceType, () =>
                        {
                            string name = ItemArt.Name(device.DeviceType);
                            return string.IsNullOrEmpty(name) || name == device.DeviceType
                                ? Tr("Main.Terraria3D.SmartInteract.Switch")
                                : name;
                        }, device.VoxelPos, device: device);
                }
            }

            // Interactive furniture fixtures (campfires, music boxes, lamps, ...).
            if (tree.HasGroup("switchable_furniture"))
                foreach (Node node in tree.GetNodesInGroup("switchable_furniture"))
                {
                    if (node is not PlacedHouseItem fixture || !GodotObject.IsInstanceValid(fixture)) continue;
                    if (fixture.IsQueuedForDeletion() || fixture.GetParent() != main || fixture.Fixture == null) continue;
                    Vector3 center = fixture.GlobalPosition + Vector3.Up * 0.35f;
                    Vector3 size = new Vector3(0.85f, 0.9f, 0.85f);
                    Consider(SmartInteractKind.Fixture, fixture, center, size,
                        () => [fixture.VoxelPos], fixture.FurnitureId, () => ItemArt.Name(fixture.FurnitureId), fixture.VoxelPos, house: fixture);
                }

            // Teleportation pylons (vanilla tile 597, 3x4 frame).
            if (tree.HasGroup("placed_pylon"))
                foreach (Node node in tree.GetNodesInGroup("placed_pylon"))
                {
                    if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon)) continue;
                    if (pylon.IsQueuedForDeletion() || pylon.GetParent() != main) continue;
                    Vector3 baseCenter = main.Terrain.ToGlobal((Vector3)pylon.VoxelPos + Vector3.One * 0.5f);
                    Vector3 size = new Vector3(1.1f, 1.8f, 1.1f);
                    Vector3 center = baseCenter + Vector3.Up * 0.85f;
                    Consider(SmartInteractKind.Pylon, pylon, center, size,
                        () => [pylon.VoxelPos, pylon.VoxelPos + Vector3I.Up, pylon.VoxelPos + Vector3I.Up * 2],
                        pylon.PylonType, () => pylon.DisplayName, pylon.VoxelPos, pylon: pylon);
                }

            // Chairs / benches / beds (vanilla TileID.Sets.CanBeSatOnForPlayers 15/497/89/102/487).
            if (tree.HasGroup("placed_furniture"))
                foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
                {
                    if (node is not PlacedHouseItem seat || !GodotObject.IsInstanceValid(seat)) continue;
                    if (seat.IsQueuedForDeletion() || seat.GetParent() != main ||
                        !PlacedHouseItem.IsSeatFurniture(seat)) continue;
                    if (!player.IsSittingOnChair(seat) && !player.IsWithinChairSittingRange(seat)) continue;
                    Aabb bounds = PlacedHouseItem.SeatBounds(seat);
                    Consider(SmartInteractKind.Seat, seat, bounds.GetCenter(), bounds.Size,
                        () => PlacedHouseItem.SeatCells(seat), seat.FurnitureId, () => ItemArt.Name(seat.FurnitureId), seat.VoxelPos, house: seat);
                }
        }
        finally
        {
            sharedTool?.Dispose();
        }

        target = best;
        return best.Showing;
    }

    private static Vector3I[] ChestInteractionCells(PlacedChest chest)
    {
        var cells = new List<Vector3I>(8);
        if (chest.IsDresser)
        {
            for (int x = -1; x <= 1; x++)
                for (int y = 0; y < 2; y++)
                    cells.Add(chest.VoxelPos + new Vector3I(x, y, 0));
        }
        else
        {
            for (int x = 0; x < 2; x++)
                for (int z = 0; z < 2; z++)
                    for (int y = 0; y < 2; y++)
                        cells.Add(chest.VoxelPos + new Vector3I(x, y, z));
        }
        return cells.ToArray();
    }

    private static Vector3I[] DoorInteractionCells(PlacedHouseItem door)
    {
        var cells = new Vector3I[6];
        int i = 0;
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 3; y++)
                cells[i++] = door.VoxelPos + new Vector3I(x, y, 0);
        return cells;
    }

    private static bool TryScoreObject(
        Player? player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        Vector3 center,
        Vector3 size,
        out float distance)
    {
        VoxelTool? tool = null;
        try
        {
            return TryScoreObject(player, main, aimOrigin, dir, reach, center, size, float.PositiveInfinity, ref tool, out distance);
        }
        finally
        {
            tool?.Dispose();
        }
    }

    private static bool TryScoreObject(
        Player? player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        Vector3 center,
        Vector3 size,
        float bestDistance,
        ref VoxelTool? sharedTool,
        out float distance)
    {
        distance = float.PositiveInfinity;
        Vector3 to = center - aimOrigin;
        float along = to.Dot(dir);
        if (along <= 0.05f) return false;
        Vector3 half = size * 0.5f;
        float radius = half.Length();
        if (along > reach + radius + 1f) return false;
        if (player != null && player.GlobalPosition.DistanceSquaredTo(center) > (reach + radius) * (reach + radius)) return false;

        float surfaceDistance = RayBoxSurfaceDistance(aimOrigin, dir, center, half);
        if (surfaceDistance >= reach || surfaceDistance >= bestDistance) return false;
        if (IsBlockedByTerrain(main, aimOrigin, center, ref sharedTool)) return false;
        distance = surfaceDistance;
        return true;
    }

    /// <summary>
    /// Approximate ray distance to an oriented axis-aligned box. Returns 0 when the ray
    /// pierces the box, otherwise the gap between the ray and the box's bounding sphere/radius.
    /// </summary>
    private static float RayBoxSurfaceDistance(Vector3 origin, Vector3 dir, Vector3 center, Vector3 half)
    {
        Vector3 to = center - origin;
        float along = to.Dot(dir);
        if (along <= 0.05f) return float.PositiveInfinity;
        Vector3 perp = to - dir * along;
        float perpLen = perp.Length();

        // Slab intersection test: if the ray actually enters the box, distance is zero.
        if (RayIntersectsAabb(origin, dir, center, half, out _))
            return 0f;

        // Approximate the box with its inscribed mid-extent so edge-on alignment still
        // scores smoothly while the largest face stays reachable from any direction.
        float maxHalf = MathF.Max(half.X, MathF.Max(half.Y, half.Z));
        return MathF.Max(0f, perpLen - maxHalf * 0.92f);
    }

    private static bool RayIntersectsAabb(Vector3 origin, Vector3 dir, Vector3 center, Vector3 half, out float tMin)
    {
        tMin = 0f;
        float tMax = float.PositiveInfinity;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = axis == 0 ? origin.X : axis == 1 ? origin.Y : origin.Z;
            float d = axis == 0 ? dir.X : axis == 1 ? dir.Y : dir.Z;
            float c = axis == 0 ? center.X : axis == 1 ? center.Y : center.Z;
            float h = axis == 0 ? half.X : axis == 1 ? half.Y : half.Z;
            float min = c - h;
            float max = c + h;
            if (MathF.Abs(d) < 1e-5f)
            {
                if (o < min || o > max) return false;
                continue;
            }
            float inv = 1f / d;
            float t1 = (min - o) * inv;
            float t2 = (max - o) * inv;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = MathF.Max(tMin, t1);
            tMax = MathF.Min(tMax, t2);
            if (tMin > tMax) return false;
        }
        return tMax >= 0f;
    }

    private static bool IsBlockedByTerrain(Main main, Vector3 originWorld, Vector3 targetWorld, ref VoxelTool? sharedTool)
    {
        if (main.Terrain == null) return false;
        Vector3 delta = targetWorld - originWorld;
        float dist = delta.Length();
        if (dist < 0.35f) return false;
        sharedTool ??= main.Terrain.GetVoxelTool();
        if (sharedTool == null) return false;
        float castDist = MathF.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = sharedTool.Raycast(originWorld, delta / dist, castDist);
        return hit != null;
    }

    private static string Tr(string key)
    {
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) ? key : value;
    }
}
