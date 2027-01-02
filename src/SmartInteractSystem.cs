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
    Bank,
    MoneyTrough,
    VoidLens,
    DisplayFurniture,
    WarTable,
    EterniaStand,
    GemLock,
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
    /// <summary>World-space center of the object's bounds box (NPCs/portals/objects).</summary>
    public Vector3 WorldCenter { get; init; }
    /// <summary>World-space full size of the object's bounds box.</summary>
    public Vector3 WorldSize { get; init; }
    public Node? TargetNode { get; init; }
    public Npc? Npc { get; init; }
    public PlacedChest? Chest { get; init; }
    public PlacedHouseItem? HouseItem { get; init; }
    public WiringSystem.WiredDevice? Device { get; init; }
    public PlacedPylon? Pylon { get; init; }
    public int BankContainerIndex { get; init; }
    public string TargetId { get; init; }
    public string TargetName { get; init; }
    public float DistanceFromCursor { get; init; }

    public static SmartInteractTarget Empty => new()
    {
        Kind = SmartInteractKind.None,
        Cells = Array.Empty<Vector3I>(),
        SelectedCells = Array.Empty<Vector3I>(),
        BankContainerIndex = -1,
        TargetId = string.Empty,
        TargetName = string.Empty,
    };
}

/// <summary>
/// 3D replication of vanilla Terraria 1.4.6.2 <c>SmartInteractSystem</c> and its
/// candidate providers. Provider priority follows
/// <c>GameContent.ObjectInteractions.SmartInteractSystem</c>:
/// Potion of Return gate -> Projectile (Money Trough / Void Lens) -> NPC -> Tile/Object targets.
/// All reachable visible candidates are collected so <see cref="SmartInteractOverlay"/> can draw
/// the golden-yellow silhouette outline on the selected target and subtle silver-white outlines
/// on nearby unselected candidates (matching <c>Colors.GetSelectionGlowColor</c>).
/// </summary>
public sealed class SmartInteractSystem
{
    private const int MaxNearbyCandidates = 12;

    private readonly struct RankedCandidate
    {
        public SmartInteractTarget Target { get; init; }
        public int Priority { get; init; }
        public float HitTMin { get; init; }
    }

    private readonly List<RankedCandidate> _candidates = new(16);
    private readonly List<SmartInteractTarget> _nearbyCandidates = new(MaxNearbyCandidates);

    public SmartInteractTarget Current { get; private set; } = SmartInteractTarget.Empty;
    public IReadOnlyList<SmartInteractTarget> NearbyCandidates => _nearbyCandidates;
    public bool DirectAimHitsBlockingObject { get; private set; }

    public void Clear()
    {
        _candidates.Clear();
        _nearbyCandidates.Clear();
        Current = SmartInteractTarget.Empty;
        DirectAimHitsBlockingObject = false;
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

        // Compute nearest solid terrain hit distance once so direct-aim blocking checks
        // never suppress Smart Cursor when aiming at a solid block IN FRONT of a chest/door.
        float terrainHitDist = float.PositiveInfinity;
        VoxelTool? sharedTool = main.Terrain.GetVoxelTool();
        try
        {
            if (sharedTool != null)
            {
                using var hit = sharedTool.Raycast(aimOriginWorld, dir, reach + 1.5f);
                if (hit != null)
                {
                    int model = (int)sharedTool.GetVoxel(hit.Position);
                    if (model > 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                        terrainHitDist = hit.Distance / Constants.BlockSize;
                }
            }

            // Provider 1 (Priority 0): Potion of Return home gate.
            ProvidePotionOfReturn(player, main, aimOriginWorld, dir, reach, ref sharedTool);

            // Provider 2 (Priority 1): Interactable summoned projectiles (Money Trough, Void Lens).
            ProvideProjectiles(player, main, aimOriginWorld, dir, reach, ref sharedTool);

            // Provider 3 (Priority 2): Town NPCs.
            if (fullInteraction)
                ProvideNpcs(player, main, aimOriginWorld, dir, reach, ref sharedTool);

            // Provider 4 (Priority 3): Tile/object targets.
            ProvideTiles(player, main, aimOriginWorld, dir, reach, ref sharedTool);
        }
        finally
        {
            sharedTool?.Dispose();
        }

        ChooseBestAndNearby(terrainHitDist);
    }

    private void ChooseBestAndNearby(float terrainHitDist)
    {
        if (_candidates.Count == 0)
        {
            Current = SmartInteractTarget.Empty;
            DirectAimHitsBlockingObject = false;
            return;
        }

        _candidates.Sort((a, b) =>
        {
            int cmp = a.Target.DistanceFromCursor.CompareTo(b.Target.DistanceFromCursor);
            if (cmp != 0) return cmp;
            cmp = a.Priority.CompareTo(b.Priority);
            if (cmp != 0) return cmp;
            return a.HitTMin.CompareTo(b.HitTMin);
        });

        Current = _candidates[0].Target;
        ulong primaryId = Current.TargetNode != null && GodotObject.IsInstanceValid(Current.TargetNode)
            ? Current.TargetNode.GetInstanceId() : 0UL;

        for (int i = 0; i < _candidates.Count; i++)
        {
            RankedCandidate rc = _candidates[i];
            if (rc.Target.DistanceFromCursor <= 0f &&
                IsDisableSmartCursorKind(rc.Target.Kind) &&
                rc.HitTMin < terrainHitDist + 0.08f)
            {
                DirectAimHitsBlockingObject = true;
            }

            if (i == 0 || _nearbyCandidates.Count >= MaxNearbyCandidates) continue;
            if (rc.Target.TargetNode != null)
            {
                if (!GodotObject.IsInstanceValid(rc.Target.TargetNode) || rc.Target.TargetNode.IsQueuedForDeletion())
                    continue;
                ulong id = rc.Target.TargetNode.GetInstanceId();
                if (primaryId != 0UL && id == primaryId)
                    continue;
                bool duplicate = false;
                for (int j = 0; j < _nearbyCandidates.Count; j++)
                {
                    if (_nearbyCandidates[j].TargetNode != null &&
                        _nearbyCandidates[j].TargetNode!.GetInstanceId() == id)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;
            }
            _nearbyCandidates.Add(rc.Target);
        }
    }

    /// <summary>Vanilla <c>TileID.Sets.DisableSmartCursor</c> object kinds.</summary>
    private static bool IsDisableSmartCursorKind(SmartInteractKind kind) => kind is
        SmartInteractKind.Chest or SmartInteractKind.Door or SmartInteractKind.Switch or
        SmartInteractKind.Pylon or SmartInteractKind.Fixture or SmartInteractKind.Seat or
        SmartInteractKind.LihzahrdAltar or SmartInteractKind.Bank or
        SmartInteractKind.DisplayFurniture or SmartInteractKind.WarTable or
        SmartInteractKind.EterniaStand or SmartInteractKind.GemLock;

    private void ProvidePotionOfReturn(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        ref VoxelTool? sharedTool)
    {
        if (!player.PotionOfReturnActive) return;

        SceneTree? tree = player.GetTree();
        if (tree == null || !tree.HasGroup("potion_of_return_portal")) return;
        PotionOfReturnPortal? home = null;
        foreach (Node node in tree.GetNodesInGroup("potion_of_return_portal"))
        {
            if (node is PotionOfReturnPortal portal && GodotObject.IsInstanceValid(portal) &&
                portal.IsHomePortal && !portal.IsQueuedForDeletion())
            {
                home = portal;
                break;
            }
        }
        if (home == null) return;

        Vector3 center = home.GlobalPosition;
        Vector3 size = new(1.1f, 1.4f, 1.1f);
        if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, ref sharedTool, out float distance, out float hitTMin))
            return;

        _candidates.Add(new RankedCandidate
        {
            Priority = 0,
            HitTMin = hitTMin,
            Target = new SmartInteractTarget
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
                BankContainerIndex = -1,
                TargetId = "PotionOfReturn",
                TargetName = ItemArt.Name("PotionOfReturn"),
                DistanceFromCursor = distance,
            },
        });
    }

    private void ProvideProjectiles(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        ref VoxelTool? sharedTool)
    {
        var eq = player.SpecialEquip;
        if (eq == null) return;

        if (eq.MoneyTroughVisible)
        {
            Vector3 center = eq.MoneyTroughWorldCenter;
            Vector3 size = new(0.95f, 0.75f, 0.95f);
            if (TryScoreObject(player, main, aimOrigin, dir, reach, center, size, ref sharedTool, out float distance, out float hitTMin))
            {
                _candidates.Add(new RankedCandidate
                {
                    Priority = 1,
                    HitTMin = hitTMin,
                    Target = new SmartInteractTarget
                    {
                        Showing = true,
                        Genuine = true,
                        Kind = SmartInteractKind.MoneyTrough,
                        VoxelPos = (Vector3I)main.Terrain.ToLocal(center).Floor(),
                        Cells = Array.Empty<Vector3I>(),
                        SelectedCells = Array.Empty<Vector3I>(),
                        WorldCenter = center,
                        WorldSize = size,
                        TargetNode = eq.MoneyTroughSpriteNode,
                        BankContainerIndex = PlacedChest.PiggyBankContainerIndex,
                        TargetId = "MoneyTrough",
                        TargetName = ItemArt.Name("MoneyTrough"),
                        DistanceFromCursor = distance,
                    },
                });
            }
        }

        if (eq.VoidLensVisible)
        {
            Vector3 center = eq.VoidLensWorldCenter;
            Vector3 size = new(0.95f, 0.95f, 0.95f);
            if (TryScoreObject(player, main, aimOrigin, dir, reach, center, size, ref sharedTool, out float distance, out float hitTMin))
            {
                _candidates.Add(new RankedCandidate
                {
                    Priority = 1,
                    HitTMin = hitTMin,
                    Target = new SmartInteractTarget
                    {
                        Showing = true,
                        Genuine = true,
                        Kind = SmartInteractKind.VoidLens,
                        VoxelPos = (Vector3I)main.Terrain.ToLocal(center).Floor(),
                        Cells = Array.Empty<Vector3I>(),
                        SelectedCells = Array.Empty<Vector3I>(),
                        WorldCenter = center,
                        WorldSize = size,
                        TargetNode = eq.VoidLensSpriteNode,
                        BankContainerIndex = PlacedChest.VoidVaultContainerIndex,
                        TargetId = "VoidLens",
                        TargetName = ItemArt.Name("VoidLens"),
                        DistanceFromCursor = distance,
                    },
                });
            }
        }
    }

    private void ProvideNpcs(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        ref VoxelTool? sharedTool)
    {
        SceneTree? tree = main.GetTree();
        if (tree == null || !tree.HasGroup("npc")) return;

        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc)) continue;
            if (npc.IsDead || npc.IsQueuedForDeletion() || !npc.IsInsideTree() || !npc.IsVisibleInTree()) continue;
            Vector3 center = npc.GlobalPosition + Vector3.Up * 0.45f;
            Vector3 size = new(0.95f, 1.8f, 0.95f);
            if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, ref sharedTool, out float distance, out float hitTMin))
                continue;
            _candidates.Add(new RankedCandidate
            {
                Priority = 2,
                HitTMin = hitTMin,
                Target = new SmartInteractTarget
                {
                    Showing = true,
                    Genuine = true,
                    Kind = SmartInteractKind.Npc,
                    VoxelPos = (Vector3I)main.Terrain.ToLocal(center).Floor(),
                    Cells = Array.Empty<Vector3I>(),
                    SelectedCells = Array.Empty<Vector3I>(),
                    WorldCenter = center,
                    WorldSize = size,
                    TargetNode = npc,
                    Npc = npc,
                    BankContainerIndex = -1,
                    TargetId = npc.TypeId,
                    TargetName = npc.GivenName,
                    DistanceFromCursor = distance,
                },
            });
        }
    }

    private void ProvideTiles(
        Player player,
        Main main,
        Vector3 aimOrigin,
        Vector3 dir,
        float reach,
        ref VoxelTool? sharedTool)
    {
        SceneTree? tree = main.GetTree();
        if (tree == null || main.Terrain == null) return;

        bool hasLihzahrdPowerCell = player.Inventory.CountItem("LihzahrdPowerCell") > 0;

        void Consider(
            SmartInteractKind kind,
            Node? node,
            Vector3 center,
            Vector3 size,
            Func<Vector3I[]> cellsFactory,
            string targetId,
            Func<string> nameFactory,
            Vector3I voxelPos,
            ref VoxelTool? toolRef,
            PlacedChest? chest = null,
            PlacedHouseItem? house = null,
            WiringSystem.WiredDevice? device = null,
            PlacedPylon? pylon = null,
            int bankContainerIndex = -1)
        {
            if (!TryScoreObject(player, main, aimOrigin, dir, reach, center, size, ref toolRef, out float distance, out float hitTMin))
                return;
            Vector3I[] cells = cellsFactory();
            _candidates.Add(new RankedCandidate
            {
                Priority = 3,
                HitTMin = hitTMin,
                Target = new SmartInteractTarget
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
                    Chest = chest,
                    HouseItem = house,
                    Device = device,
                    Pylon = pylon,
                    BankContainerIndex = bankContainerIndex,
                    TargetId = targetId,
                    TargetName = nameFactory(),
                    DistanceFromCursor = distance,
                },
            });
        }

        // Stations: Lihzahrd Altar (vanilla tile 237, requires LihzahrdPowerCell) & War Table (tile 464).
        if (tree.HasGroup("placed_station"))
            foreach (Node node in tree.GetNodesInGroup("placed_station"))
            {
                if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                    station.IsQueuedForDeletion() || station.GetParent() != main)
                    continue;
                if (station.StationId == "LihzahrdAltar")
                {
                    if (!hasLihzahrdPowerCell) continue;
                    Vector3 center = station.GlobalPosition + Vector3.Up * 0.55f;
                    Vector3 size = new(1.5f, 1.1f, 1.5f);
                    Consider(SmartInteractKind.LihzahrdAltar, station, center, size,
                        () => [station.VoxelPos], "LihzahrdAltar",
                        () => ItemArt.Name("LihzahrdAltar"), station.VoxelPos, ref sharedTool);
                }
                else if (station.StationId == "WarTable")
                {
                    Vector3 center = station.GlobalPosition + Vector3.Up * 0.55f;
                    Vector3 size = new(2.2f, 1.2f, 1.2f);
                    Consider(SmartInteractKind.WarTable, station, center, size,
                        () => [station.VoxelPos], "WarTable",
                        () => ItemArt.Name("WarTable"), station.VoxelPos, ref sharedTool);
                }
            }

        // All chests (plain Wooden, Golden, Defender's Forge, Dressers, Storage, Trapped) in a single pass.
        if (tree.HasGroup("placed_chest"))
            foreach (Node node in tree.GetNodesInGroup("placed_chest"))
            {
                if (node is not PlacedChest chest || !GodotObject.IsInstanceValid(chest)) continue;
                if (chest.IsQueuedForDeletion() || chest.GetParent() != main) continue;
                Consider(SmartInteractKind.Chest, chest, chest.Bounds.GetCenter(), chest.Bounds.Size,
                    () => ChestInteractionCells(chest), chest.ChestKey, () => chest.DisplayName,
                    chest.VoxelPos, ref sharedTool, chest: chest);
            }

        // Doors / tall gates (vanilla tile 10/388/389).
        if (tree.HasGroup("placed_doors"))
            foreach (Node node in tree.GetNodesInGroup("placed_doors"))
            {
                if (node is not PlacedHouseItem door || !GodotObject.IsInstanceValid(door)) continue;
                if (door.IsQueuedForDeletion() || door.GetParent() != main) continue;
                Consider(SmartInteractKind.Door, door, door.DoorBounds.GetCenter(), door.DoorBounds.Size,
                    () => DoorInteractionCells(door), door.FurnitureId, () => ItemArt.Name(door.FurnitureId),
                    door.VoxelPos, ref sharedTool, house: door);
            }

        // Wiring switches and levers (vanilla tile 132/136/425). Never pass main.Wiring as TargetNode!
        if (main.Wiring != null)
        {
            foreach (WiringSystem.WiredDevice device in main.Wiring.Devices)
            {
                if (device.DeviceType is not ("Switch" or "Lever")) continue;
                Vector3 center = main.Terrain.ToGlobal((Vector3)device.VoxelPos + Vector3.One * 0.5f);
                Vector3 size = new(0.6f, 0.7f, 0.6f);
                Consider(SmartInteractKind.Switch, device.Visual, center, size,
                    () => [device.VoxelPos], device.DeviceType, () =>
                    {
                        string name = ItemArt.Name(device.DeviceType);
                        return string.IsNullOrEmpty(name) || name == device.DeviceType
                            ? Tr("Main.Terraria3D.SmartInteract.Switch")
                            : name;
                    }, device.VoxelPos, ref sharedTool, device: device);
            }
        }

        // Interactive furniture fixtures (campfires, music boxes, lamps, monoliths, ...).
        if (tree.HasGroup("switchable_furniture"))
            foreach (Node node in tree.GetNodesInGroup("switchable_furniture"))
            {
                if (node is not PlacedHouseItem fixture || !GodotObject.IsInstanceValid(fixture)) continue;
                if (fixture.IsQueuedForDeletion() || fixture.GetParent() != main || fixture.Fixture == null) continue;
                Vector3 center = fixture.GlobalPosition + Vector3.Up * 0.35f;
                Vector3 size = new(0.85f, 0.9f, 0.85f);
                Consider(SmartInteractKind.Fixture, fixture, center, size,
                    () => [fixture.VoxelPos], fixture.FurnitureId, () => ItemArt.Name(fixture.FurnitureId),
                    fixture.VoxelPos, ref sharedTool, house: fixture);
            }

        // Teleportation pylons (vanilla tile 597, 3x4 frame).
        if (tree.HasGroup("placed_pylon"))
            foreach (Node node in tree.GetNodesInGroup("placed_pylon"))
            {
                if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon)) continue;
                if (pylon.IsQueuedForDeletion() || pylon.GetParent() != main) continue;
                Vector3 baseCenter = main.Terrain.ToGlobal((Vector3)pylon.VoxelPos + Vector3.One * 0.5f);
                Vector3 size = new(1.1f, 1.8f, 1.1f);
                Vector3 center = baseCenter + Vector3.Up * 0.85f;
                Consider(SmartInteractKind.Pylon, pylon, center, size,
                    () => [pylon.VoxelPos, pylon.VoxelPos + Vector3I.Up, pylon.VoxelPos + Vector3I.Up * 2],
                    pylon.PylonType, () => pylon.DisplayName, pylon.VoxelPos, ref sharedTool, pylon: pylon);
            }

        // Eternia Crystal Stand (vanilla tile 466).
        if (tree.HasGroup("placed_eternia_stand"))
            foreach (Node node in tree.GetNodesInGroup("placed_eternia_stand"))
            {
                if (node is not PlacedEterniaCrystalStand stand || !GodotObject.IsInstanceValid(stand)) continue;
                if (stand.IsQueuedForDeletion() || stand.GetParent() != main) continue;
                Vector3 center = stand.GlobalPosition + Vector3.Up * 0.85f;
                Vector3 size = new(2.2f, 1.7f, 1.2f);
                Consider(SmartInteractKind.EterniaStand, stand, center, size,
                    () => [stand.VoxelPos], "DD2ElderCrystalStand",
                    () => ItemArt.Name("DD2ElderCrystalStand"), stand.VoxelPos, ref sharedTool);
            }

        // Gem Locks (vanilla tile 440).
        if (tree.HasGroup("placed_moon_boss_trophy"))
            foreach (Node node in tree.GetNodesInGroup("placed_moon_boss_trophy"))
            {
                if (node is not PlacedMoonBossTrophy trophy || !GodotObject.IsInstanceValid(trophy)) continue;
                if (trophy.IsQueuedForDeletion() || trophy.GetParent() != main || trophy.Kind != "GemLock") continue;
                Vector3 center = trophy.GlobalPosition;
                Vector3 size = new(1.2f, 1.2f, 0.7f);
                Consider(SmartInteractKind.GemLock, trophy, center, size,
                    () => [trophy.VoxelPos], trophy.ItemId, () => ItemArt.Name(trophy.ItemId),
                    trophy.VoxelPos, ref sharedTool);
            }

        // Furniture: seats, personal banks (Piggy Bank / Safe / Void Vault), display furniture, Lihzahrd Altar furniture.
        if (tree.HasGroup("placed_furniture"))
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item)) continue;
                if (item.IsQueuedForDeletion() || item.GetParent() != main) continue;

                if (PlacedHouseItem.IsSeatFurniture(item))
                {
                    if (!player.IsSittingOnChair(item) && !player.IsWithinChairSittingRange(item)) continue;
                    Aabb bounds = PlacedHouseItem.SeatBounds(item);
                    Consider(SmartInteractKind.Seat, item, bounds.GetCenter(), bounds.Size,
                        () => PlacedHouseItem.SeatCells(item), item.FurnitureId, () => ItemArt.Name(item.FurnitureId),
                        item.VoxelPos, ref sharedTool, house: item);
                }
                else if (PlacedChest.TryGetBankContainerForChestKey(item.FurnitureId, out int bankIndex))
                {
                    Aabb bounds = GetVisualWorldAabb(item.InteractionVisual, item.GlobalPosition + Vector3.Up * 0.35f,
                        new Vector3(0.85f, 0.85f, 0.85f));
                    Consider(SmartInteractKind.Bank, item, bounds.GetCenter(), bounds.Size,
                        () => [item.VoxelPos], item.FurnitureId, () => PlacedChest.BankDisplayName(bankIndex),
                        item.VoxelPos, ref sharedTool, house: item, bankContainerIndex: bankIndex);
                }
                else if (item.IsDisplayFurniture || item.IsMultiSlotDisplayFurniture)
                {
                    Aabb bounds = GetVisualWorldAabb(item.InteractionVisual, item.GlobalPosition + Vector3.Up * 0.45f,
                        new Vector3(0.95f, 1.15f, 0.95f));
                    Consider(SmartInteractKind.DisplayFurniture, item, bounds.GetCenter(), bounds.Size,
                        () => [item.VoxelPos], item.FurnitureId, () => ItemArt.Name(item.FurnitureId),
                        item.VoxelPos, ref sharedTool, house: item);
                }
                else if (item.FurnitureId == "LihzahrdAltar" && hasLihzahrdPowerCell)
                {
                    Vector3 center = item.GlobalPosition + Vector3.Up * 0.55f;
                    Vector3 size = new(1.5f, 1.1f, 1.5f);
                    Consider(SmartInteractKind.LihzahrdAltar, item, center, size,
                        () => [item.VoxelPos], "LihzahrdAltar",
                        () => ItemArt.Name("LihzahrdAltar"), item.VoxelPos, ref sharedTool, house: item);
                }
            }
    }

    private static Aabb GetVisualWorldAabb(MeshInstance3D? visual, Vector3 fallbackCenter, Vector3 fallbackSize)
    {
        if (visual != null && GodotObject.IsInstanceValid(visual))
        {
            Aabb local = visual.GetAabb();
            if (local.Size.LengthSquared() > 1e-4f)
            {
                Transform3D xf = visual.GlobalTransform;
                Vector3 c = xf * local.GetCenter();
                Vector3 s = new(
                    MathF.Abs(xf.Basis.X.X) * local.Size.X + MathF.Abs(xf.Basis.Y.X) * local.Size.Y + MathF.Abs(xf.Basis.Z.X) * local.Size.Z,
                    MathF.Abs(xf.Basis.X.Y) * local.Size.X + MathF.Abs(xf.Basis.Y.Y) * local.Size.Y + MathF.Abs(xf.Basis.Z.Y) * local.Size.Z,
                    MathF.Abs(xf.Basis.X.Z) * local.Size.X + MathF.Abs(xf.Basis.Y.Z) * local.Size.Y + MathF.Abs(xf.Basis.Z.Z) * local.Size.Z);
                return new Aabb(c - s * 0.5f, s);
            }
        }
        return new Aabb(fallbackCenter - fallbackSize * 0.5f, fallbackSize);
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
        ref VoxelTool? sharedTool,
        out float distance,
        out float hitTMin)
    {
        distance = float.PositiveInfinity;
        hitTMin = float.PositiveInfinity;
        Vector3 to = center - aimOrigin;
        float along = to.Dot(dir);
        if (along <= 0.05f) return false;
        Vector3 half = size * 0.5f;
        float radius = half.Length();
        if (along > reach + radius + 1f) return false;
        if (player != null && player.GlobalPosition.DistanceSquaredTo(center) > (reach + radius) * (reach + radius))
            return false;

        float surfaceDistance = RayBoxSurfaceDistance(aimOrigin, dir, center, half, out hitTMin);
        if (surfaceDistance >= reach) return false;
        if (IsBlockedByTerrain(main, aimOrigin, center, ref sharedTool)) return false;
        distance = surfaceDistance;
        return true;
    }

    private static float RayBoxSurfaceDistance(Vector3 origin, Vector3 dir, Vector3 center, Vector3 half, out float hitTMin)
    {
        hitTMin = float.PositiveInfinity;
        Vector3 to = center - origin;
        float along = to.Dot(dir);
        if (along <= 0.05f) return float.PositiveInfinity;
        Vector3 perp = to - dir * along;
        float perpLen = perp.Length();

        if (RayIntersectsAabb(origin, dir, center, half, out float tMin))
        {
            hitTMin = MathF.Max(0f, tMin);
            return 0f;
        }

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
