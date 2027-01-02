using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    private VoxelRaycastResult? RaycastTerrain(float maxBlocks = DefaultTileRangeX)
    {
        if (_main?.Terrain == null || _camera3D == null) return null;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return null;

        // VoxelToolTerrain.Raycast takes world-space origin/direction and converts internally.
        Vector3 origin = _camera3D.GlobalPosition;
        Vector3 dir = -_camera3D.GlobalBasis.Z;
        return tool.Raycast(origin, dir, maxBlocks * Constants.BlockSize);
    }

    private bool TryMineOrChop()
    {
        string? toolId = Inventory.SelectedItem?.ItemId;
        ToolStats toolStats = VanillaToolStats.Get(toolId);
        if (SmartCursorShowing)
        {
            var smart = SmartCursorTarget;
            if (smart.Kind == SmartCursorTargetKind.HammerWall)
            {
                if (toolStats.Hammer > 0 && TryStrikeWall(smart.VoxelPos, smart.WallNormal, toolId))
                    return true;
            }
            else if (smart.Kind == SmartCursorTargetKind.HammerBlock)
            {
                if (toolStats.Hammer > 0)
                    return HammerVoxelAtWithTool(smart.VoxelPos, toolId);
            }
            else if (smart.Kind == SmartCursorTargetKind.ChopTree)
            {
                if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
                    return HitVoxelWithTool(smart.VoxelPos, toolId);
                return MineVoxelAt(smart.VoxelPos, isAxe: true);
            }
            else if (smart.Kind == SmartCursorTargetKind.MineBlock)
            {
                if (toolId == "LaserDrill" && _main?.Terrain != null)
                    SpawnLaserDrillBeam(_main.Terrain.ToGlobal((Vector3)smart.VoxelPos + Vector3.One * 0.5f));
                if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
                    return HitVoxelWithTool(smart.VoxelPos, toolId);
                return MineVoxelAt(smart.VoxelPos, isAxe: false);
            }
        }
        if (toolStats.Hammer > 0 && TryHammerTargetedAltar(toolId))
            return true;
        // Vanilla target reach = TileReachCheckSettings.Simple (tileRangeX/Y + Item.tileBoost),
        // mapped to the 3D player body box; the camera ray stops at the box exit.
        int toolBoost = ItemTileBoost(toolId);
        float reach = TileInteractionRayDistanceBlocks(toolBoost);
        using var rawHit = RaycastTerrain(reach);
        VoxelRaycastResult? hit = rawHit != null && IsInTileInteractionRange(rawHit.Position, toolBoost)
            ? rawHit : null;
        // Pinned Voxel Tools raycast_generic_world multiplies local distance
        // by the squared scale. Undo the extra factor for a world-space segment.
        float segmentWorld = hit != null
            ? hit.Distance / Constants.BlockSize
            : reach * Constants.BlockSize;
        if (toolStats.Hammer > 0 && toolStats.Pick <= 0 &&
            TryHammerTargetedReplicaFurniture(toolId, reach))
            return true;
        if (toolStats.Hammer > 0 && toolStats.Pick <= 0 &&
            TryPoundDisplayDoll(segmentWorld))
            return true;
        if (toolStats.Pick > 0 &&
            TryMineFurniture(segmentWorld))
            return true;
        if (hit == null) return false;
        // Hammering an exposed wall face on the aimed solid voxel takes priority over
        // pounding the backing block shape; every hammer power works (PickWall).
        if (toolStats.Hammer > 0)
        {
            Vector3I wallNormal = hit.PreviousPosition - hit.Position;
            if (_main?.Walls?.HasWall(hit.Position, wallNormal) == true &&
                TryStrikeWall(hit.Position, wallNormal, toolId))
                return true;
        }
        if (toolStats.Pick > 0 &&
            TryMineWallDecoration(hit.Position, hit.PreviousPosition - hit.Position, toolId))
        {
            SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
            return true;
        }
        if (toolId == "LaserDrill")
            SpawnLaserDrillBeam(_main!.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f));
        if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
            return HitVoxelWithTool(hit.Position, toolId);
        return MineVoxelAt(hit.Position, isAxe: toolStats.Axe > 0);
    }

    /// <summary>
    /// Apply one hammer strike to a wall face. Returns true when the wall strike was
    /// handled (cracking or breaking), and sets the vanilla PickWall cooldown
    /// itemTime = sItem.useTime / 2 (integer division). Any hammer power is valid.
    /// </summary>
    private bool TryStrikeWall(Vector3I solidCell, Vector3I normal, string? toolId, out bool broke)
    {
        broke = false;
        if (_main?.Walls == null || _main.MiningSystem == null || _main.Terrain == null ||
            string.IsNullOrEmpty(toolId))
            return false;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (!_main.Walls.HasWall(solidCell, normal) || !_main.Walls.CanPlayerSmashWall(solidCell, normal))
            return false;
        if (!_main.MiningSystem.StrikeWall(_main.Terrain, _main.Walls, solidCell, normal, toolId, out broke))
            return false;
        _useCooldown = Math.Max(1f / 60f, WallHammerUseTicks(toolId) / 60f);
        if (broke)
            TryRemoveWall(solidCell, normal);
        return true;
    }

    private bool TryStrikeWall(Vector3I solidCell, Vector3I normal, string? toolId) =>
        TryStrikeWall(solidCell, normal, toolId, out _);

    private readonly Queue<int> _crateRollQueueForTest = new();

    /// <summary>Deterministic crate-loot roll queue for regression tests.</summary>
    public void SetCrateRollQueueForTest(int[]? rolls)
    {
        _crateRollQueueForTest.Clear();
        if (rolls == null) return;
        foreach (int roll in rolls) _crateRollQueueForTest.Enqueue(roll);
    }

    internal int NextCrateRoll(int minValue, int maxValue)
    {
        if (maxValue <= minValue) return minValue;
        if (_crateRollQueueForTest.Count > 0)
            return Math.Clamp(_crateRollQueueForTest.Dequeue(), minValue, maxValue - 1);
        return FishingCrateLoot.DefaultNext(minValue, maxValue);
    }

    /// <summary>Vanilla Player.OpenFishingCrate: right-click opens all 26 vanilla crates.</summary>
    internal void OpenLegacyCrate(int index) => TryOpenCrate(index);

    internal bool TryOpenCrate(int index)
    {
        if (index < 0 || index >= Inventory.Main.Length) return false;
        string? id = Inventory.Main[index].ItemId;
        if (string.IsNullOrEmpty(id) || !FishingCrateLoot.IsFishingCrate(id)) return false;
        if (_main?.Network?.IsClient == true)
            return _main.Network.RequestCrateOpen(index, id);

        Inventory.RemoveItem(index, 1);
        var drops = FishingCrateLoot.Open(id, NextCrateRoll);
        GrantCrateDrops(drops);
        SoundManager.PlayCoins();
        return true;
    }

    /// <summary>Apply host-authoritative crate loot on a client after server verification.</summary>
    internal bool ApplyRemoteCrateOpen(int index, string crateItemId, IReadOnlyList<(string ItemId, int Amount)> drops)
    {
        if (index < 0 || index >= Inventory.Main.Length) return false;
        var slot = Inventory.Main[index];
        if (slot.IsEmpty || slot.ItemId != crateItemId || !FishingCrateLoot.IsFishingCrate(crateItemId))
            return false;
        Inventory.RemoveItem(index, 1);
        GrantCrateDrops(drops);
        SoundManager.PlayCoins();
        return true;
    }

    private void GrantCrateDrops(IReadOnlyList<(string ItemId, int Amount)> drops)
    {
        foreach (var (itemId, amount) in drops)
        {
            if (amount <= 0 || string.IsNullOrEmpty(itemId)) continue;
            int left = Inventory.AddItem(itemId, amount);
            if (left > 0) SpawnCrateOverflowDrop(itemId, left);
        }
    }

    internal void ReturnCrateToInventory(string crateItemId)
    {
        if (string.IsNullOrEmpty(crateItemId) || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        int left = Inventory.AddItem(crateItemId, 1);
        if (left > 0) SpawnCrateOverflowDrop(crateItemId, left);
    }

    private void SpawnCrateOverflowDrop(string itemId, int amount)
    {
        if (_main == null || amount <= 0) return;
        if (_main.Network?.IsClient == true)
        {
            var scene = _main.SpawnManager?.DroppedItemScene;
            if (scene != null)
            {
                var localDrop = scene.Instantiate<DroppedItem>();
                localDrop.ItemId = itemId;
                localDrop.Amount = amount;
                localDrop.Target = this;
                _main.Entities.AddChild(localDrop);
                localDrop.GlobalPosition = GlobalPosition;
                return;
            }
        }
        _main.SpawnManager?.SpawnDroppedItem(itemId, amount, GlobalPosition);
    }

    private PlacedHouseItem? TargetCrate(float distance)
    {
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * distance;
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("fishing_crates"))
        {
            if (node is not PlacedHouseItem crate || crate.GetParent() != _main || crate.IsQueuedForDeletion()) continue;
            var bounds = crate.CrateBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = crate;
        }
        return closest;
    }

    private PlacedMoonBossTrophy? TargetRelic(Vector3 from, Vector3 end)
    {
        if (_main?.GetTree() == null) return null;
        PlacedMoonBossTrophy? closest = null;
        float best = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
        {
            if (node is not PlacedMoonBossTrophy relic || !relic.IsRelic || relic.IsQueuedForDeletion() ||
                relic.GetParent() != _main) continue;
            var bounds = new Aabb(relic.GlobalPosition + Vector3.Up * 0.15f - Vector3.One * 0.45f,
                new Vector3(0.9f, 1.25f, 0.9f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(bounds.GetCenter());
            if (distance >= best) continue;
            best = distance;
            closest = relic;
        }
        return closest;
    }

    private PlacedHouseItem? TargetDoor(Vector3 from, Vector3 end)
    {
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.GetParent() != _main || door.IsQueuedForDeletion()) continue;
            var bounds = door.DoorBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = door;
        }
        return closest;
    }

    private OceanCoralNode? TargetOceanCoral(Vector3 from, Vector3 end)
    {
        var tree = GetTree();
        if (tree == null) return null;
        OceanCoralNode? closest = null;
        float best = float.PositiveInfinity;
        foreach (Node node in tree.GetNodesInGroup(OceanCoralNode.GroupName))
        {
            if (node is not OceanCoralNode coral || coral.GetParent() != _main || coral.IsQueuedForDeletion()) continue;
            var bounds = coral.InteractionBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = coral;
        }
        return closest;
    }

    /// <summary>Nearest visible wiring mechanism intersected by the camera mining ray.</summary>
    private WiringSystem.WiredDevice? TargetWiringDevice(Vector3 from, Vector3 end)
    {
        if (_main?.Wiring == null || _main.Terrain == null) return null;
        WiringSystem.WiredDevice? closest = null;
        float best = float.PositiveInfinity;
        foreach (var dev in _main.Wiring.Devices)
        {
            if (dev.Disabled) continue;
            Vector3 center = _main.Terrain.ToGlobal((Vector3)dev.VoxelPos + Vector3.One * 0.5f);
            var bounds = new Aabb(center - Vector3.One * 0.3f, Vector3.One * 0.6f);
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(center);
            if (d >= best) continue;
            best = d;
            closest = dev;
        }
        return closest;
    }

    private PlacedTorch? TargetPlacedTorch(Vector3 from, Vector3 end)
    {
        if (_main == null) return null;
        PlacedTorch? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || torch.GetParent() != _main || torch.IsQueuedForDeletion())
                continue;
            Vector3 center = torch.GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f);
            var bounds = new Aabb(
                center - new Vector3(0.25f, 0.28f, 0.25f),
                new Vector3(0.50f, 0.56f, 0.50f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(center);
            if (d >= best) continue;
            best = d;
            closest = torch;
        }
        return closest;
    }

    private bool TryMineFurniture(float distance)
    {
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * distance;
        if (TargetWiringDevice(from, end) is { } device)
        {
            // A mechanism occupies the aimed tile even while its HitTile damage is still
            // accumulating or when pick power is insufficient, so do not mine terrain behind it.
            TryBreakWiringDeviceAt(device.VoxelPos, Inventory.SelectedItem?.ItemId);
            return true;
        }
        if (TargetOceanCoral(from, end) is { } oceanCoral)
        {
            oceanCoral.Harvest(_main!);
            return true;
        }
        var targetedTorch = TargetPlacedTorch(from, end);
        float torchDistSq = targetedTorch != null
            ? from.DistanceSquaredTo(targetedTorch.GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f))
            : float.PositiveInfinity;
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("hanging_banners"))
        {
            if (node is not PlacedHouseItem banner || banner.GetParent() != _main || banner.IsQueuedForDeletion()) continue;
            var top = _main.Terrain.ToGlobal((Vector3)banner.VoxelPos + Vector3.Up);
            var bounds = new Aabb(top + Vector3.Down * (3 * Constants.BlockSize),
                new Vector3(Constants.BlockSize, banner.GlobalPosition.Y - top.Y + 3 * Constants.BlockSize, Constants.BlockSize));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = banner;
        }
        var box = TargetCrate(distance);
        var storage = TargetStorage(from, end);
        if (TargetRelic(from, end) is { } relic)
        {
            TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);
            return true;
        }
        PlacedStation? station = TargetPlacedStation(from, end, ref best);
        var floor = PlacedHouseItem.TargetFloorModel(_main, from, end, best);
        if (floor != null) best = from.DistanceSquaredTo(floor.ModelBounds.GetCenter());
        var statue = PlacedHouseItem.TargetSmallDecor(_main, from, end, best);
        if (statue != null) best = from.DistanceSquaredTo(statue.GlobalPosition);
        PlacedPylon? pylon = TargetPylon(from, end, ref best);
        var eterniaStand = TargetEterniaStand(from, end, ref best);
        var door = TargetDoor(from, end);
        if (targetedTorch != null && torchDistSq < best &&
            (box == null || torchDistSq < from.DistanceSquaredTo(box.CrateBounds.GetCenter())) &&
            (storage == null || torchDistSq < from.DistanceSquaredTo(storage.Bounds.GetCenter())) &&
            (door == null || torchDistSq < from.DistanceSquaredTo(door.DoorBounds.GetCenter())))
        {
            targetedTorch.BreakAndDrop(_main);
            return true;
        }
        if (door != null)
        {
            float d = from.DistanceSquaredTo(door.DoorBounds.GetCenter());
            if (d < best && (box == null || d < from.DistanceSquaredTo(box.CrateBounds.GetCenter())) &&
                (storage == null || d < from.DistanceSquaredTo(storage.Bounds.GetCenter())))
            {
                TryMinePlacedDoor(door, Inventory.SelectedItem?.ItemId);
                return true;
            }
        }
        if (storage != null && from.DistanceSquaredTo(storage.Bounds.GetCenter()) < best &&
            (box == null || from.DistanceSquaredTo(storage.Bounds.GetCenter()) < from.DistanceSquaredTo(box.CrateBounds.GetCenter())))
        {
            TryMinePlacedChest(storage, Inventory.SelectedItem?.ItemId);
            return true; // Occupied chests also block the mining ray.
        }
        if (box != null && from.DistanceSquaredTo(box.CrateBounds.GetCenter()) < best)
        {
            // A placed object occupies the aimed tile; never fall through to terrain behind
            // when the current tool cannot damage or remove it.
            MinePlaceable(box, Inventory.SelectedItem?.ItemId, crate: true);
            return true;
        }
        else if (statue != null && (floor == null ||
            from.DistanceSquaredTo(statue.GlobalPosition) <= from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            if (DontHurtNatureActive && IsGuideBookProtectedNatureId(statue.FurnitureId)) return true;
            MineFurniture(statue, Inventory.SelectedItem?.ItemId, smallDecor: true);
            return true;
        }
        else if (station != null && (floor == null ||
            from.DistanceSquaredTo(station.MiningBounds(_main!).GetCenter()) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            if (!TryMinePlacedStation(station, Inventory.SelectedItem?.ItemId)) return true;
        }
        else if (pylon != null && (floor == null ||
            from.DistanceSquaredTo(pylon.GlobalPosition + Vector3.Up * 0.75f) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            TryMinePlacedPylon(pylon, Inventory.SelectedItem?.ItemId);
            return true;
        }
        else if (eterniaStand != null && (floor == null ||
            from.DistanceSquaredTo(eterniaStand.GlobalPosition + Vector3.Up * 1.1f) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            TryMinePlacedEterniaStand(eterniaStand, Inventory.SelectedItem?.ItemId);
            return true;
        }
        else if (floor != null)
        {
            if (DontHurtNatureActive && IsGuideBookProtectedNatureId(floor.FurnitureId)) return true;
            MineFurniture(floor, Inventory.SelectedItem?.ItemId, smallDecor: false);
            return true;
        }
        else
        {
            if (closest == null)
                return false;
            MinePlaceable(closest, Inventory.SelectedItem?.ItemId, crate: false);
            return true;
        }
        SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
        return true;
    }

    /// <summary>Find a Demon/Crimson Altar station in hammer reach in front of the camera.</summary>
    public PlacedStation? FindTargetedDemonAltar(float maxDistance = 5.5f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        Vector3 origin = _camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up;
        Vector3 forward = _camera3D != null ? -_camera3D.GlobalBasis.Z.Normalized() : -GlobalBasis.Z;
        PlacedStation? best = null;
        float bestScore = float.MaxValue;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation st || !GodotObject.IsInstanceValid(st) ||
                !PlacedStation.IsAltarStation(st.StationId))
                continue;
            Vector3 center = st.GlobalPosition + Vector3.Up * 0.75f;
            Vector3 to = center - origin;
            float dist = to.Length();
            if (dist > maxDistance) continue;
            float dot = dist > 0.001f ? to.Normalized().Dot(forward) : 1f;
            if (dot < 0.25f && dist > 1.4f) continue;
            float score = dist * (1.6f - dot);
            if (score < bestScore)
            {
                bestScore = score;
                best = st;
            }
        }
        return best;
    }

    public PlacedStation? FindDemonAltarAt(Vector3I voxelPos)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                PlacedStation.IsAltarStation(st.StationId) && st.VoxelPos == voxelPos)
                return st;
        }
        return null;
    }

    private bool TryHammerTargetedAltar(string toolId)
    {
        if (_main == null) return false;
        var altar = FindTargetedDemonAltar();
        if (altar == null) return false;
        // Swinging at an altar targets that altar even when the Hardmode/hammer gate
        // rejects the hit; never fall through and hammer a wall or block behind it.
        HammerAltarNetworkAware(altar, toolId);
        return true;
    }

    private bool HammerAltarStation(PlacedStation altar, string? toolIdOverride = null)
    {
        string? toolId = toolIdOverride ?? Inventory.SelectedItem?.ItemId;
        if (_main == null || string.IsNullOrEmpty(toolId)) return false;
        return HammerAltarNetworkAware(altar, toolId);
    }

    private bool HammerAltarNetworkAware(PlacedStation altar, string toolId)
    {
        if (_main == null) return false;
        if (_main.Network is { SessionActive: true, IsClient: true })
            return _main.Network.RequestAltarHammer(altar.VoxelPos, toolId);
        return _main.HammerDemonAltar(altar, this, toolId);
    }

    /// <summary>Progressive Terraria-style tool strike with pickaxe power gating and 3D crack feedback.</summary>
    /// <summary>
    /// Vanilla tile 135/137/411/etc wiring mechanism mining: pick damage uses the device's
    /// vanilla TileID rules and accumulates in a separate HitTile state (TTL 60 + strike
    /// decay). The mechanism is removed and drops its matching item only when damage reaches
    /// 100. Tile 137 styles 1..4 keep their 210 pick-power gate. Natural Jungle Temple traps
    /// are marked harvested so they never respawn.
    /// </summary>
    private bool TryBreakWiringDeviceAt(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Wiring == null || _main.Terrain == null || _main.MiningSystem == null ||
            _main.Network?.IsClient == true)
            return false;
        int pickPower = MiningSystem.GetPickaxePower(toolId);
        if (pickPower <= 0) return false;
        string wiredType = _main.Wiring.GetDeviceTypeAt(voxelPos);
        if (string.IsNullOrEmpty(wiredType)) return false;
        bool hit = _main.MiningSystem.StrikeWiringDevice(
            _main.Terrain, voxelPos, wiredType, pickPower, out bool broke, out _);
        if (!hit || !broke) return false;
        string removed = _main.Wiring.RemoveDeviceAt(voxelPos);
        if (string.IsNullOrEmpty(removed)) return false;
        _main.MiningSystem.ClearDeviceDamage(voxelPos);
        if (Main.IsTempleTrapSite(voxelPos) || Main.IsDetonatorSite(voxelPos))
            _main.Persistence?.MarkWiringDeviceHarvested(voxelPos);
        string dropId = MiningSystem.DropItemIdForWiringDevice(removed);
        Vector3 dropPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SpawnWorldDrop(dropId, 1, dropPos);
        SoundManager.PlayDig(dropId, dropPos);
        // Vanilla WorldGen.KillTile tile 419: breaking a logic gate lamp pokes the gate below.
        if (MiningKillTileRules.IsLogicGateLampType(removed))
            _main.Wiring.PokeLogicGateAfterLampRemoved(voxelPos);
        // Host mirrors the authoritative topology snapshot to connected clients.
        _main.Network?.NotifyHostWiringStateChanged();
        return true;
    }

    public bool HitVoxelWithTool(Vector3I voxelPos, string toolId)
    {
        if (_main?.Terrain == null || _main.MiningSystem == null) return false;
        ToolStats stats = VanillaToolStats.Get(toolId);
        if (_main.Wiring != null && stats.Hammer > 0 && stats.Pick <= 0 &&
            HammerRotationRules.IsRotatableDevice(_main.Wiring.GetDeviceTypeAt(voxelPos)))
            return TryHammerWiringDevice(voxelPos, toolId);
        if (_main.Wiring != null && stats.Pick > 0 &&
            !string.IsNullOrEmpty(_main.Wiring.GetDeviceTypeAt(voxelPos)))
            return TryBreakWiringDeviceAt(voxelPos, toolId);
        if (stats.Pick > 0 && _main.OceanCoralAt(voxelPos) is { } coral)
            return coral.Harvest(_main);
        if (PlacedHouseItem.DoorAt(_main, voxelPos) is { } door)
            return stats.Pick > 0 && TryMinePlacedDoor(door, toolId);
        if (stats.Pick > 0 && FloorRelicAt(voxelPos) is { } relic &&
            TryMinePlacedRelic(relic, toolId))
            return true;
        if (stats.Pick > 0 && PylonAt(voxelPos) is { } pylon)
            return TryMinePlacedPylon(pylon, toolId);
        if (stats.Pick > 0 && FindEterniaStandAt(voxelPos) is { } eterniaStandAt)
            return TryMinePlacedEterniaStand(eterniaStandAt, toolId);
        if (stats.Hammer > 0 && FindDemonAltarAt(voxelPos) is { } altarStation)
            return HammerAltarStation(altarStation, toolId);
        // LihzahrdAltar station (tile 237): pickaxe mining requires 210 pick power
        // (Vanilla Player.GetPickaxeDamage tile 226/237 gate) and returns the altar item.
        if (FindStationAt(voxelPos, "LihzahrdAltar") is { } lihzahrdAltar)
            return TryTakeLihzahrdAltarStation(lihzahrdAltar, stats);
        if (FindStationAt(voxelPos) is { } placedStation &&
            PlacedStation.IsPickMineableStation(placedStation.StationId))
            return TryMinePlacedStation(placedStation, toolId);
        // Hanging banners occupy a single cell column; prioritize their exact cells over
        // an overlapping floor-model footprint left by independent world-site generation.
        if (stats.Pick > 0 && PlacedHouseItem.BannerAt(_main, voxelPos) is { } flag)
            return TryMinePlacedBanner(flag, toolId);
        if (PlacedHouseItem.FloorAt(_main, voxelPos) is { } floor)
        {
            if (DontHurtNatureActive && IsGuideBookProtectedNatureId(floor.FurnitureId)) return false;
            // Vanilla hammer pound on tile 470 calls TEDisplayDoll.TryChangePose.
            if (floor.IsDisplayDollFurniture && stats.Hammer > 0 && stats.Pick <= 0)
            {
                if (!floor.ChangeDisplayDollPose()) return false;
                SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
                return true;
            }
            if (MiningSystem.IsHammerOnlyFurniture(floor.FurnitureId))
                return TryHammerPlacedFloorFurniture(floor, toolId);
            if (stats.Pick <= 0) return false;
            FloorFurnitureMiningOutcome outcome = MineFurniture(floor, toolId, smallDecor: false);
            return outcome is FloorFurnitureMiningOutcome.InProgress or
                FloorFurnitureMiningOutcome.Removed;
        }
        if (stats.Pick > 0 && PlacedHouseItem.SmallDecorAt(_main, voxelPos) is { } statue)
        {
            if (DontHurtNatureActive && IsGuideBookProtectedNatureId(statue.FurnitureId)) return false;
            FloorFurnitureMiningOutcome outcome = MineFurniture(statue, toolId, smallDecor: true);
            return outcome is FloorFurnitureMiningOutcome.InProgress or
                FloorFurnitureMiningOutcome.Removed;
        }
        if (PlacedChest.At(_main, voxelPos) is { } chest)
            return stats.Pick > 0 && TryMinePlacedChest(chest, toolId);
        if (stats.Pick > 0 && PlacedHouseItem.PotAt(_main, voxelPos) is { } pot)
            return TryMinePlacedPot(pot, toolId);
        if (stats.Pick > 0 && PlacedHouseItem.CrateAt(_main, voxelPos) is { } crate)
            return TryMinePlacedCrate(crate, toolId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId == 0) return false;
        string blockId = Blocks.Id(modelId);
        if (blockId == "Air") return false;
        if (DontHurtNatureActive && IsGuideBookProtectedNatureId(blockId)) return false;

        // Vanilla tile 231 Larva is in Main.tileCut: a pickaxe removes it in one hit and
        // Queen Bee spawns from the hive larva stand.
        if (blockId == "Larva")
        {
            if (stats.Pick <= 0) return false;
            Vector3 larvaCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
            RemoveTerrainCell(tool, voxelPos);
            SoundManager.PlayTileImpact(231, true, larvaCenter);
            MiningDust.Spawn(_main, larvaCenter, 231, true, blockId);
            _main.SpawnManager?.SpawnBossNearPlayer("QueenBee");
            return true;
        }

        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);

        int tileId = Blocks.TileId(blockId);
        bool isTreeTrunk = Blocks.IsTreeTrunk(blockId);
        // Vanilla Main.tileAxe targets (tree trunks/cacti and other axe tiles): only axes
        // damage them; picks/hammers cannot mine them. Hammer pounding still applies when
        // holding a hammer without an axe (e.g. WoodenHammer on a CactusBlock).
        if (isTreeTrunk || MiningSystem.IsAxeTile(tileId))
        {
            if (stats.Axe > 0)
            {
                bool broke = _main.MiningSystem.StrikeAxe(_main.Terrain, voxelPos, blockId, toolId, out _);
                if (!broke)
                {
                    if (isTreeTrunk) TryShakeTree(tool, voxelPos);
                    return false;
                }
                if (isTreeTrunk)
                    return ChopTreeFrom(tool, voxelPos);
                RemoveTerrainCell(tool, voxelPos);
                string? axeDrop = Blocks.DropItemId(blockId);
                if (!string.IsNullOrEmpty(axeDrop))
                    SpawnTileDrop(axeDrop, 1, voxelPos);
                return true;
            }
            if (stats.Hammer > 0 && stats.Pick == 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        // Vanilla Main.tileHammer targets (altars/orbs) are hammered, never picked.
        if (MiningSystem.IsHammerTile(tileId))
        {
            if (stats.Hammer > 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        if (stats.Pick <= 0)
        {
            if (stats.Hammer > 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        bool picked = _main.MiningSystem.StrikeBlock(
            _main.Terrain, voxelPos, blockId, toolId, out _, out string? transformedBlockId);
        if (!picked)
        {
            if (!string.IsNullOrEmpty(transformedBlockId))
                ApplyPickKillTransform(tool, voxelPos, modelId, transformedBlockId);
            return false;
        }

        RemoveTerrainCell(tool, voxelPos);
        HandleMinedBlockDropsAndSpecials(tool, voxelPos, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, voxelPos, Blocks.TileId(blockId));
        return true;
    }

    /// <summary>
    /// Apply vanilla KillTile(fail:true) grass/moss block conversion (Grass->Dirt,
    /// JungleGrass/MushroomGrass->Mud, AshGrass->AshBlock) preserving hammer shape when
    /// available and refreshing supports/plants above the transformed cell.
    /// </summary>
    private void ApplyPickKillTransform(VoxelTool tool, Vector3I voxelPos, int oldModel, string transformedBlockId)
    {
        int shape = Blocks.ShapeOf(oldModel);
        int newModel = Blocks.Model(transformedBlockId, shape);
        if (newModel <= 0) newModel = Blocks.Model(transformedBlockId);
        if (newModel <= 0) return;
        tool.SetVoxel(voxelPos, (ulong)newModel);
        PlacedHouseItem.SupportChanged(_main, voxelPos, newModel);
        PlacedHouseItem.CrateSupportChanged(_main, voxelPos);
        PlacedHouseItem.FloorSupportChanged(_main, voxelPos);
        _main?.Persistence?.RecordVoxelEdit(voxelPos, newModel);
        _main?.Network?.NotifyLocalVoxelEdit(voxelPos, newModel);
        _main?.MossSystem?.NotifyBlockChanged(voxelPos, newModel);
        CascadeUnsupportedAbove(tool, voxelPos);
    }

    /// <summary>Test-only spawner for a LihzahrdAltar crafting station at a voxel cell.</summary>
    public PlacedStation AddLihzahrdAltarStationForTest(Vector3I voxelPos)
    {
        var station = new PlacedStation
        {
            StationId = "LihzahrdAltar",
            VoxelPos = voxelPos,
            Position = _main!.Terrain != null
                ? _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f))
                : Vector3.Zero,
        };
        _main.AddChild(station);
        return station;
    }

    /// <summary>Find a host/local PlacedStation at a voxel cell, optionally matching StationId.</summary>
    private PlacedStation? FindStationAt(Vector3I voxelPos, string? stationId = null)
    {
        if (_main == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation station && GodotObject.IsInstanceValid(station) &&
                !station.IsQueuedForDeletion() && station.GetParent() == _main &&
                station.VoxelPos == voxelPos &&
                (stationId == null || station.StationId == stationId))
                return station;
        }
        return null;
    }

    /// <summary>
    /// Vanilla tile 237 LihzahrdAltar mining: requires pick power 210 and returns the
    /// LihzahrdAltar item. Host-authoritative when networked; clients request removal.
    /// </summary>
    private bool TryTakeLihzahrdAltarStation(PlacedStation station, ToolStats stats)
    {
        if (_main == null) return false;
        if (stats.Pick <= 0) return false;
        if (MiningSystem.GetPickaxeDamage(237, stats.Pick, MiningSystem.MiningHitContext.ForVoxel(station.VoxelPos)) <= 0)
            return false;
        var net = _main.Network;
        if (net is { SessionActive: true, IsClient: true })
            return net.RequestStationRemove(station.VoxelPos, station.StationId);
        Vector3 center = _main.Terrain != null
            ? _main.Terrain.ToGlobal((Vector3)station.VoxelPos + Vector3.One * 0.5f)
            : station.GlobalPosition;
        _main.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
        station.RemoveFromGroup("placed_station");
        station.QueueFree();
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostStationRemoved(station.VoxelPos, station.StationId);
        SpawnWorldDrop("LihzahrdAltar", 1, center);
        SoundManager.PlayTileImpact(237, true, center);
        MiningDust.Spawn(_main, center, 237, true);
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile cracked dungeon brick cascade (tiles 481..483): each
    /// broken cracked brick rolls its 6 face neighbours; upward neighbour uses 1/3 chance
    /// (vanilla num16 /= 2 for y-1) and the other 5 use 1/6. 2D 8-neighbourhood maps to
    /// the 3D 6 face neighbours. Chain-broken bricks are removed with no item drops
    /// (vanilla KillTile(..., noItem:true)) and each applies sound/dust and persistence.
    /// Every removed cracked brick spawns its vanilla projectile 736..738 debris entity.
    /// </summary>
    private void TriggerCrackedBrickCascade(VoxelTool tool, Vector3I origin, int originTileId)
    {
        if (_main == null) return;
        var debris = FallingBlockSystem.Ensure(_main);
        debris.SpawnCrackedBrickDebris(origin, originTileId);
        var queue = new Queue<Vector3I>();
        queue.Enqueue(origin);
        int removed = 0;
        const int maxCascade = 512;
        Vector3I[] dirs =
        [
            Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right,
            Vector3I.Forward, Vector3I.Back,
        ];
        while (queue.Count > 0 && removed < maxCascade)
        {
            Vector3I cur = queue.Dequeue();
            foreach (Vector3I dir in dirs)
            {
                if (removed >= maxCascade) break;
                Vector3I next = cur + dir;
                int model = (int)tool.GetVoxel(next);
                if (model <= 0) continue;
                string id = Blocks.Id(model);
                if (!Blocks.IsCrackedDungeonBrick(id)) continue;
                bool up = dir == Vector3I.Up;
                bool breaks;
                if (CrackedBrickCascadeRollOverrideForTest >= 0)
                    breaks = CrackedBrickCascadeRollOverrideForTest == 0;
                else
                    breaks = GD.RandRange(0, up ? 2 : 5) == 0;
                if (!breaks) continue;

                int tileId = Blocks.TileId(id);
                Vector3I worldCenter = next;
                RemoveTerrainCell(tool, next);
                debris.SpawnCrackedBrickDebris(next, tileId);
                Vector3 center = _main.Terrain.ToGlobal((Vector3)worldCenter + Vector3.One * 0.5f);
                SoundManager.PlayTileImpact(tileId, true, center);
                MiningDust.Spawn(_main, center, tileId, true, id);
                queue.Enqueue(next);
                removed++;
            }
        }
    }

    /// <summary>
    /// Vanilla Projectile.Kill for debris 736..738: when a debris projectile dies with a
    /// cracked dungeon brick directly below it, Mob.rand.Next(2)==0 breaks that brick via
    /// WorldGen.KillTile (default noItem:false, so its item drops in the world). This runs
    /// the same cascade/debris path as direct mining.
    /// </summary>
    public bool BreakCrackedBrickFromDebris(Vector3I cell)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (!Blocks.IsCrackedDungeonBrick(blockId)) return false;
        int tileId = Blocks.TileId(blockId);
        Vector3 center = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        RemoveTerrainCell(tool, cell);
        string? dropId = Blocks.DropItemId(blockId);
        if (!string.IsNullOrEmpty(dropId))
            _main.SpawnManager?.SpawnDroppedItem(dropId, 1, center);
        SoundManager.PlayTileImpact(tileId, true, center);
        MiningDust.Spawn(_main, center, tileId, true, blockId);
        TriggerCrackedBrickCascade(tool, cell, tileId);
        return true;
    }

    /// <summary>
    /// Cascade plant/vine/cactus support when the supporting block below changes or is
    /// removed. Cutout plants use Vanilla PlantCheck/CheckVines-style support validity;
    /// CactusBlock columns collapse when their sand/cactus support disappears. Existing
    /// plant/sickle/Abigail/Vines drop rules in CutPlant are reused unchanged.
    /// </summary>
    private void CascadeUnsupportedAbove(VoxelTool tool, Vector3I changedCell)
    {
        if (_supportCascadeActive || _main?.Terrain == null) return;
        _supportCascadeActive = true;
        try
        {
            Vector3I cell = changedCell + Vector3I.Up;
            int guard = 0;
            while (guard++ < 256)
            {
                int model = (int)tool.GetVoxel(cell);
                if (model <= 0) break;
                string blockId = Blocks.Id(model);
                if (Blocks.IsSaplingModel(model))
                {
                    if (!IsSaplingSupportValid(tool, cell, model))
                        CutSaplingAt(tool, cell);
                    break;
                }
                if (Blocks.RequiresPlantSupport(blockId))
                {
                    int supportModel = (int)tool.GetVoxel(cell + Vector3I.Down);
                    string supportId = supportModel <= 0 ? string.Empty : Blocks.Id(supportModel);
                    bool supported = Blocks.IsHerbModel(model)
                        ? PlacedHouseItem.IsHerbPlanterOrPotAt(_main, changedCell) ||
                          Blocks.IsValidPlantSupport(blockId, supportId, supportModel)
                        : Blocks.IsValidPlantSupport(blockId, supportId, supportModel);
                    if (!supported)
                    {
                        CutPlant(tool, cell);
                        cell += Vector3I.Up;
                        continue;
                    }
                }
                break;
            }
            // Cactus column collapse: bottom cactus requires sand family below (vanilla
            // CheckCactus); removing support collapses the vertical stack.
            Vector3I cactusCell = changedCell + Vector3I.Up;
            while (guard++ < 512)
            {
                int model = (int)tool.GetVoxel(cactusCell);
                if (model <= 0) break;
                string blockId = Blocks.Id(model);
                if (blockId == "CactusBlock")
                {
                    int belowModel = (int)tool.GetVoxel(cactusCell + Vector3I.Down);
                    string belowId = belowModel <= 0 ? string.Empty : Blocks.Id(belowModel);
                    bool supported = belowId is "Sand" or "EbonsandBlock" or "CrimsandBlock" or
                        "Pearlsand" or "CactusBlock";
                    if (!supported)
                    {
                        RemoveTerrainCell(tool, cactusCell);
                        Vector3 center = _main.Terrain.ToGlobal((Vector3)cactusCell + Vector3.One * 0.5f);
                        SoundManager.PlayTileImpact(80, true, center);
                        MiningDust.Spawn(_main, center, 80, true, "CactusBlock");
                        SpawnWorldDrop("Cactus", 1, center);
                        cactusCell += Vector3I.Up;
                        continue;
                    }
                }
                break;
            }
        }
        finally
        {
            _supportCascadeActive = false;
        }
        FallingBlockSystem.Ensure(_main).NotifyTerrainChanged(tool, changedCell);
    }

    /// <summary>
    /// Vanilla ItemID 4711 Gravedigger's Shovel special tool action (Player.UseShovel):
    /// loops a 3x3 area around the aimed tile and runs DamageTileWithShovel on each cell.
    /// 3D mapping: the 3x3 plane is perpendicular to the aimed voxel face normal (vanilla
    /// 2D x/y becomes the world-facing face plane).
    /// </summary>
    private bool TryUseGravediggerShovel()
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        int shovelBoost = ItemTileBoost(MiningSystem.GravediggerShovelId);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(shovelBoost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, shovelBoost)) return false;
        Vector3I normal = hit.PreviousPosition - hit.Position;
        Vector3I axisA;
        Vector3I axisB;
        if (normal.X != 0)
        {
            axisA = Vector3I.Up;
            axisB = new Vector3I(0, 0, 1);
        }
        else if (normal.Y != 0)
        {
            axisA = Vector3I.Right;
            axisB = new Vector3I(0, 0, 1);
        }
        else
        {
            axisA = Vector3I.Right;
            axisB = Vector3I.Up;
        }
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool any = false;
        for (int a = -1; a <= 1; a++)
        {
            for (int b = -1; b <= 1; b++)
            {
                Vector3I cell = hit.Position + axisA * a + axisB * b;
                if (DigShovelCell(tool, cell)) any = true;
            }
        }
        return any;
    }

    /// <summary>Vanilla Player.DamageTileWithShovel for one voxel cell.</summary>
    private bool DigShovelCell(VoxelTool tool, Vector3I cell)
    {
        if (_main?.Terrain == null || _main.MiningSystem == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        int tileId = Blocks.TileId(blockId);
        if (!MiningSystem.CanBeDugByShovel(tileId)) return false;

        // UseShovel: Grass/JungleGrass/MushroomGrass/AshGrass first get PickTile(x,y,100)
        // to strip the grass layer to its base block, then the normal PickTile(x,y,30).
        if (MiningSystem.IsShovelGrassTile(tileId))
        {
            bool stripped = _main.MiningSystem.StrikeBlockWithPickPower(
                _main.Terrain, cell, blockId, MiningSystem.GravediggerShovelId, 100,
                out _, out string? strippedBlockId);
            if (!stripped && !string.IsNullOrEmpty(strippedBlockId))
            {
                ApplyPickKillTransform(tool, cell, model, strippedBlockId);
                model = (int)tool.GetVoxel(cell);
                if (model <= 0) return true;
                blockId = Blocks.Id(model);
                tileId = Blocks.TileId(blockId);
                if (!MiningSystem.CanBeDugByShovel(tileId)) return true;
            }
            else if (stripped)
            {
                RemoveTerrainCell(tool, cell);
                HandleMinedBlockDropsAndSpecials(tool, cell, blockId);
                return true;
            }
            else
            {
                return true;
            }
        }

        bool picked = _main.MiningSystem.StrikeBlockWithPickPower(
            _main.Terrain, cell, blockId, MiningSystem.GravediggerShovelId,
            MiningSystem.GravediggerShovelPickPower, out _, out string? transformedBlockId);
        if (!picked)
        {
            if (!string.IsNullOrEmpty(transformedBlockId))
                ApplyPickKillTransform(tool, cell, model, transformedBlockId);
            return true;
        }
        RemoveTerrainCell(tool, cell);
        HandleMinedBlockDropsAndSpecials(tool, cell, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, cell, tileId);
        return true;
    }

    /// <summary>
    /// Vanilla hammer pound: full block -> half block -> four slopes -> full block, choosing
    /// slope orientation from left/right and ceiling support like Player.ItemCheck_UseMiningTools.
    /// </summary>
    public bool HammerVoxelAt(Vector3I voxelPos) =>
        HammerVoxelAtWithTool(voxelPos, Inventory.SelectedItem?.ItemId);

    private bool HammerVoxelAtWithTool(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Terrain == null || PlacedChest.At(_main, voxelPos + Vector3I.Up) != null) return false;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (TryHammerWiringDevice(voxelPos, toolId)) return true;
        if (FindDemonAltarAt(voxelPos) is { } altar)
            return HammerAltarStation(altar, toolId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation table && GodotObject.IsInstanceValid(table) &&
                table.VoxelPos == voxelPos && table.StationId is "WarTable" or "WarTableBanner")
            {
                var stationNet = _main.Network;
                if (stationNet is { SessionActive: true, IsClient: true })
                    return stationNet.RequestStationRemove(voxelPos, table.StationId);
                _main.MiningSystem?.ClearStationDamage(table.VoxelPos, table.StationId);
                table.RemoveFromGroup("placed_station");
                table.QueueFree();
                if (stationNet is { SessionActive: true, IsHosting: true })
                    stationNet.NotifyHostStationRemoved(voxelPos, table.StationId);
                SpawnTileDrop(table.StationId, 1, voxelPos);
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                return true;
            }
        }
        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId <= 0) return false;
        string blockId = Blocks.Id(modelId);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        // A 2x2 Life Crystal is a multi-cell tile object, not a shapeable cube.
        if (WildLifeCrystalBlockRules.IsModel(modelId)) return false;
        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);
        // Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile tile 314 branch:
        // hammering cycles the track through Minecart.FrameTrack(pound: true).
        if (BlockPalette.IsTrackBlock(blockId))
        {
            if (!MinecartTrackSystem.TryHammerFrameTrack(_main, tool, voxelPos, out bool trackChanged))
                return false;
            if (trackChanged)
                SoundManager.PlayDig(blockId, _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f));
            return true;
        }
        // Vanilla TryPoundingTile: locked doors directly above/below set damageAmount=0.
        if (PlacedHouseItem.DoorAt(_main, voxelPos + Vector3I.Up) is { IsDoorLocked: true } ||
            PlacedHouseItem.DoorAt(_main, voxelPos + Vector3I.Down) is { IsDoorLocked: true })
            return false;
        if (!MiningSystem.CanPoundTileAt(_main, tool, voxelPos, blockId))
            return false;
        int currentShape = Blocks.ShapeOf(modelId);
        int nextShape = Blocks.IsPlatformModel(modelId)
            ? NextPlatformShape(tool, voxelPos, currentShape)
            : NextHammerShape(tool, voxelPos, currentShape);
        if (nextShape == currentShape) return false;
        int nextModel = Blocks.Model(blockId, nextShape);
        if (nextModel <= 0) return false;

        // Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile calls
        // ClearMiningCacheAt(x, y, 1) before changing the tile shape, discarding any
        // HitTile partial damage/crack overlay on that cell.
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        tool.SetVoxel(voxelPos, (ulong)nextModel);
        PlacedHouseItem.SupportChanged(_main, voxelPos, nextModel);
        PlacedHouseItem.CrateSupportChanged(_main, voxelPos);
        PlacedHouseItem.FloorSupportChanged(_main, voxelPos);
        _main.Persistence?.RecordVoxelEdit(voxelPos, nextModel);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, nextModel);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, nextModel);
        CascadeUnsupportedAbove(tool, voxelPos);
        SoundManager.PlayDig(blockId, _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f));
        return true;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile hammer rotation for wiring
    /// mechanisms (tile 137 traps, tile 424 wire pipe/junction box, tile 442 projectile
    /// pressure pad). Clients submit a host-authoritative rotate request; host/single-player
    /// applies the frame transition, clears mining damage and syncs connected peers.
    /// </summary>
    private bool TryHammerWiringDevice(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Wiring == null || MiningSystem.GetHammerPower(toolId) <= 0) return false;
        string deviceType = _main.Wiring.GetDeviceTypeAt(voxelPos);
        if (!HammerRotationRules.IsRotatableDevice(deviceType)) return false;
        var net = _main.Network;
        if (net is { SessionActive: true, IsClient: true })
        {
            net.RequestWiringOperation("rotate", voxelPos, 0, string.Empty);
            return true;
        }
        if (!_main.Wiring.RotateDeviceWithHammer(voxelPos)) return false;
        // Vanilla clears the HitTile mining cache after the 100-point pound succeeds.
        _main.MiningSystem?.ClearDeviceDamage(voxelPos);
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
        return true;
    }
}
