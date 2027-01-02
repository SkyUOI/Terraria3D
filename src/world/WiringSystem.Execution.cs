using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

public partial class WiringSystem
{
    /// <summary>Fire a single wire color from an origin cell.</summary>
    public int TriggerAtColor(Vector3I origin, int colorIndex)
    {
        if (colorIndex < 0 || colorIndex > 3) return 0;
        if (!_wiresByColor[colorIndex].Contains(origin)) return 0;
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                net.RequestWiringPulse(origin, colorIndex);
                return 1;
            }
            int total = TriggerAtColorLocal(origin, colorIndex);
            if (net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return total;
        }
        return TriggerAtColorLocal(origin, colorIndex);
    }

    internal int TriggerAtColorLocal(Vector3I origin, int colorIndex)
    {
        if (colorIndex < 0 || colorIndex > 3) return 0;
        if (!_wiresByColor[colorIndex].Contains(origin)) return 0;
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        ToggleSourceDevice(origin);
        int total = PulseColor([origin], (WireColor)colorIndex);
        FlushLogicGates();
        return total;
    }

    private void ToggleSourceDevice(Vector3I origin)
    {
        if (!_devices.TryGetValue(origin, out var dev)) return;
        if (dev.DeviceType is not ("Switch" or "Lever" or "Detonator")) return;
        dev.State = !dev.State;
    }

    // Vanilla TripWire covers a 3x3 Gem Lock socket; fire all colors present in the area.
    internal void TriggerGemLock(Vector3I center, Vector3I normal)
    {
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                SoundManager.PlayLegacyNamedCue("Mech_0");
                net.RequestWiringGemLockPulse(center, normal);
                return;
            }
            TriggerGemLockLocal(center, normal);
            if (net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return;
        }
        TriggerGemLockLocal(center, normal);
    }

    internal void TriggerGemLockLocal(Vector3I center, Vector3I normal)
    {
        SoundManager.PlayLegacyNamedCue("Mech_0");
        var across = new Vector3I(normal.Z, 0, -normal.X);
        var sources = new HashSet<Vector3I>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                var cell = center + across * x + Vector3I.Up * y;
                if (HasAnyWire(cell)) sources.Add(cell);
            }
        if (sources.Count == 0) return;
        int total = 0;
        for (int c = 0; c < 4; c++)
        {
            bool any = false;
            foreach (var s in sources)
                if (_wiresByColor[c].Contains(s)) { any = true; break; }
            if (any) total += PulseColor(sources, (WireColor)c);
        }
        FlushLogicGates();
    }

    /// <summary>Fire every wire color present on a mechanism source cell (timer/plate/gate).</summary>
    private int TriggerSourceCell(Vector3I origin)
    {
        int mask = GetWireColorMask(origin);
        if (mask == 0) return 0;
        int total = 0;
        for (int c = 0; c < 4; c++)
        {
            if ((mask & (1 << c)) == 0) continue;
            total += PulseColor([origin], (WireColor)c);
        }
        FlushLogicGates();
        if (MainScene?.Network is { SessionActive: true, IsHosting: true } net)
            net.NotifyHostWiringStateChanged();
        return total;
    }

    /// <summary>
    /// Vanilla Wiring.TripWire over an arbitrary tile area (fake chest tile 441/468 2x2):
    /// each wire color present in the area fires once with every wire cell in the area as a source.
    /// </summary>
    public int TriggerArea(IEnumerable<Vector3I> cells)
    {
        var positions = new List<Vector3I>(cells);
        if (positions.Count == 0) return 0;
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                bool anyWire = false;
                foreach (var pos in positions)
                    if (HasAnyWire(pos)) { anyWire = true; break; }
                if (!anyWire) return 0;
                net.RequestWiringAreaPulse(positions.ToArray());
                return 1;
            }
            int total = TriggerAreaLocal(positions);
            if (net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return total;
        }
        return TriggerAreaLocal(positions);
    }

    internal int TriggerAreaLocal(IReadOnlyList<Vector3I> positions)
    {
        if (positions.Count == 0) return 0;
        int total = 0;
        for (int c = 0; c < 4; c++)
        {
            HashSet<Vector3I>? sources = null;
            var wireSet = _wiresByColor[c];
            foreach (var pos in positions)
            {
                if (!wireSet.Contains(pos)) continue;
                sources ??= new HashSet<Vector3I>();
                sources.Add(pos);
            }
            if (sources != null) total += PulseColor(sources, (WireColor)c);
        }
        FlushLogicGates();
        return total;
    }

    private void PulseColorsAtCell(Vector3I origin)
    {
        int mask = GetWireColorMask(origin);
        if (mask == 0) return;
        for (int c = 0; c < 4; c++)
        {
            if ((mask & (1 << c)) == 0) continue;
            PulseColor([origin], (WireColor)c);
        }
    }

    private int PulseColor(HashSet<Vector3I> sources, WireColor color)
    {
        var wireSet = _wiresByColor[(int)color];
        var visited = new HashSet<Vector3I>();
        var queue = new Queue<Vector3I>();
        foreach (var source in sources)
        {
            if (!wireSet.Contains(source)) continue;
            if (visited.Add(source)) queue.Enqueue(source);
        }
        if (queue.Count == 0) return 0;

        var teleporters = new List<WiredDevice>();
        var inlets = new List<Vector3I>();
        var outlets = new List<Vector3I>();
        int activated = 0;

        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
        while (queue.Count > 0 && visited.Count <= 4096)
        {
            var cur = queue.Dequeue();
            if (!sources.Contains(cur) && _devices.TryGetValue(cur, out var dev))
            {
                if (ActivateDevice(dev, color, teleporters, inlets, outlets))
                    activated++;
            }
            foreach (var d in dirs)
            {
                var next = cur + d;
                if (wireSet.Contains(next) && visited.Add(next))
                    queue.Enqueue(next);
            }
        }

        // One toggle per furniture object even if the same circuit crosses several tiles.
        if (MainScene != null && visited.Count > 0)
        {
            // Vanilla Wiring.ToggleMechanism case 314: a wire pulse flips paired normal
            // track layers or pound-cycles a booster track.
            if (MainScene.Terrain != null)
            {
                using var trackTool = MainScene.Terrain.GetVoxelTool();
                if (trackTool != null)
                {
                    foreach (var cell in visited)
                    {
                        if (MinecartTrackSystem.TryFlipSwitchTrack(MainScene, trackTool, cell, out bool trackChanged) &&
                            trackChanged)
                            activated++;
                    }
                }
            }
            foreach (var node in GetTree().GetNodesInGroup("switchable_furniture"))
                if (node is PlacedHouseItem fixture && !fixture.IsQueuedForDeletion() &&
                    fixture.GetParent() == MainScene && fixture.TouchesWire(visited))
                {
                    fixture.ToggleFixture();
                    activated++;
                }

            if (MainScene.Network?.IsClient != true)
                foreach (var node in GetTree().GetNodesInGroup("wired_statues"))
                    if (node is PlacedHouseItem statue && statue.GetParent() == MainScene &&
                        !statue.IsQueuedForDeletion() && statue.TouchesWire(visited) && _statues.Trigger(MainScene, statue))
                        activated++;

            foreach (var node in GetTree().GetNodesInGroup("placed_doors"))
                if (node is PlacedHouseItem door && door.GetParent() == MainScene &&
                    !door.IsQueuedForDeletion() && door.TouchesDoorWire(visited) &&
                    door.WireTriggerDoor(MainScene))
                    activated++;

            // Vanilla Wiring.ToggleTorch: wire pulse toggles placed torches lit <-> unlit.
            foreach (var node in GetTree().GetNodesInGroup("placed_torch"))
                if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch) &&
                    !torch.IsQueuedForDeletion() && torch.GetParent() == MainScene &&
                    visited.Contains(torch.VoxelPos))
                {
                    torch.ToggleLit();
                    MainScene.Network?.NotifyHostTorchStateChanged(torch);
                    activated++;
                }
        }

        if (inlets.Count > 0 && outlets.Count > 0)
            TransferLiquid(inlets, outlets);

        if (teleporters.Count >= 2)
        {
            var first = teleporters[0];
            var last = teleporters[^1];
            if (first.VoxelPos != last.VoxelPos)
                TryTeleportPair(first, last);
        }

        TriggeredCount += activated;
        return activated;
    }

    // ── Device activation ─────────────────────────────────────────────
    private bool ActivateDevice(WiredDevice dev, WireColor color,
        List<WiredDevice> teleporters, List<Vector3I> inlets, List<Vector3I> outlets)
    {
        if (dev.Disabled) return false;
        dev.PulseCount++;
        string type = dev.DeviceType;
        switch (type)
        {
            case "Lamp":
                dev.State = !dev.State;
                return true;
            case "Switch":
            case "Lever":
                // Vanilla switches/levers are pulse sources, not wire receivers.
                return true;
            case "Detonator":
                dev.State = !dev.State;
                return true;
            case "Actuator":
                ToggleActuatedBlock(dev);
                return true;
            case "Teleporter":
                teleporters.Add(dev);
                return true;
            case "InletPump":
                inlets.Add(dev.VoxelPos);
                return true;
            case "OutletPump":
                outlets.Add(dev.VoxelPos);
                return true;
            case "LogicGateLamp_Off":
            case "LogicGateLamp_On":
            case "LogicGateLamp_Faulty":
                if (type != "LogicGateLamp_Faulty")
                    dev.State = !dev.State;
                EnqueueLamp(dev.VoxelPos);
                return true;
            case "LogicGate_AND":
            case "LogicGate_OR":
            case "LogicGate_NAND":
            case "LogicGate_NOR":
            case "LogicGate_XOR":
            case "LogicGate_NXOR":
                // Vanilla gate tiles do not react to incoming wire pulses themselves.
                return true;
            case "WireBulb":
                dev.BulbMask ^= 1 << (int)color;
                RefreshDeviceVisual(dev);
                return true;
            case "ConveyorBeltLeft":
            case "ConveyorBeltRight":
                dev.State = !dev.State;
                return true;
            case "AnnouncementBox":
                dev.State = !dev.State;
                // Vanilla Wiring.cs tile 425: Main.NewTextMultiline(sign.text, force:false, pink, 460)
                if (!string.IsNullOrWhiteSpace(dev.MessageText))
                    VanillaChat.SayAnnouncementBox(MainScene, dev.MessageText);
                return true;
            default:
                if (IsTimer(type))
                {
                    dev.State = !dev.State;
                    if (dev.State)
                        dev.TimerRemainingTicks = TimerIntervals[type];
                    return true;
                }
                if (IsTrap(type))
                {
                    FireTrap(dev);
                    return true;
                }
                if (IsPressurePlate(type) || IsProjectilePressurePad(type))
                    return true;
                dev.State = !dev.State;
                return true;
        }
    }

    // ── Actuators (solid <-> inactive blocks) ─────────────────────────
    private bool CanDeactivateBlock(VoxelTool tool, Vector3I cell, int model)
    {
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        // Vanilla Wiring.DeActive requires Main.tileSolid[type] && !NotReallySolid;
        // 3D platforms/plants/tracks are non-solid and cannot be deactivated.
        if (!Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model)) return false;
        // 3D tree trunks map to TileID 191 (axe/collision surface), so reject tree trunk block IDs explicitly.
        if (Blocks.IsTreeTrunk(blockId)) return false;
        int tileId = Blocks.TileId(blockId);
        bool belowSurface = MiningSystem.MiningHitContext.ForVoxel(cell).BelowSurface;
        bool planteraDefeated = MainScene?.IsBossDefeated("Plantera") == true;
        if (!CanDeactivateTileType(tileId, belowSurface, planteraDefeated, HasUnbreakableWallAt(cell)))
            return false;

        // Vanilla PreventsActuationUnder and WorldGen.CanKillTile support checks for
        // the block directly above: tree trunks/cactus and chests/stations/altars block
        // deactivation of a different block underneath them.
        Vector3I above = cell + Vector3I.Up;
        int aboveModel = (int)tool.GetVoxel(above);
        // Vanilla inactive tiles keep active()==true, so a stored inactive block above
        // still contributes its tile type to DeActive's PreventsActuationUnder/CanKillTile checks.
        if (aboveModel == 0 && _inactiveBlocks.TryGetValue(above, out int inactiveAboveModel))
            aboveModel = inactiveAboveModel;
        if (aboveModel > 0)
        {
            string aboveId = Blocks.Id(aboveModel);
            int aboveTile = Blocks.TileId(aboveId);
            if (PreventsActuationUnderTiles.Contains(aboveTile)) return false;
            bool sameTileType = aboveTile >= 0 && aboveTile == tileId ||
                (Blocks.IsTreeTrunk(aboveId) && Blocks.IsTreeTrunk(blockId)) ||
                (Blocks.IsCactusBlock(aboveId) && Blocks.IsCactusBlock(blockId));
            TileFrameKind aboveFrame = Blocks.FrameKindOf(aboveModel);
            bool aboveTrunkBlocks = Blocks.IsTreeTrunk(aboveId) &&
                !Blocks.IsTreeBranchFrame(aboveFrame);
            bool aboveCactusBlocks = Blocks.IsCactusBlock(aboveId) &&
                !Blocks.IsCactusArmFrame(aboveFrame);
            // Vanilla CanKillTile stops on tree trunks/cactus and display/frame tiles
            // when their tile type differs from the target block, except branch/root,
            // upper palm trunk, and cactus arm frame aliases (base/alias model frames
            // already gate 323 frameX 66/220 and cactus tile 80 subframes).
            if (!sameTileType && (aboveTrunkBlocks || aboveCactusBlocks ||
                aboveTile is 72 or 488))
                return false;
        }
        if (MainScene != null && HasPreventsActuationSupportAt(above)) return false;
        return true;
    }

    private static bool CellInFloorFootprint(Vector3I delta, Vector2I size)
    {
        if (size.X <= 0 || size.Y <= 0 || delta.Z != 0) return false;
        int left = -(size.X - 1) / 2;
        return delta.X >= left && delta.X < left + size.X &&
            delta.Y >= 0 && delta.Y < size.Y;
    }

    private static int PlacedStationTileType(string? stationId) =>
        MiningSystem.GetPlacedStationTileType(stationId) is var tile && tile is 26 or 77 or 237 ? tile : 0;

    private static int PlacedFurnitureTileType(string? furnitureId) => furnitureId switch
    {
        "DemonAltar" or "CrimsonAltar" => 26,
        "Hellforge" => 77,
        "LihzahrdAltar" => 237,
        "Mannequin" or "Womannquin" or "DisplayDoll" => 470,
        "HatRack" => 475,
        _ => 0,
    };

    private bool HasPreventsActuationSupportAt(Vector3I cell)
    {
        Main? main = MainScene;
        if (main == null || main.GetTree() == null) return false;
        // All vanilla chest/dresser/fake-container tiles (21/88/467/441/468) are in
        // PreventsActuationUnder, so any containing footprint blocks DeActive.
        if (PlacedChest.At(main, cell) != null) return true;

        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main)
                continue;
            int tileType = PlacedStationTileType(station.StationId);
            if (!PreventsActuationUnderTiles.Contains(tileType)) continue;
            if (CellInFloorFootprint(cell - station.VoxelPos, PlacedStation.FloorSize(station.StationId)))
                return true;
        }

        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.GetParent() != main)
                continue;
            int tileType = PlacedFurnitureTileType(item.FurnitureId);
            if (!PreventsActuationUnderTiles.Contains(tileType)) continue;
            Vector2I size = item.ModelCells;
            if (size.X <= 0 || size.Y <= 0) size = PlacedHouseItem.FloorSize(item.FurnitureId);
            if (CellInFloorFootprint(cell - item.VoxelPos, size)) return true;
        }

        // Vanilla tile 597 TeleportationPylon occupies a 3x4 footprint (placement x-1,y-3).
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon) ||
                pylon.IsQueuedForDeletion() || pylon.GetParent() != main)
                continue;
            Vector3I delta = cell - pylon.VoxelPos;
            if (delta.Z == 0 && delta.X >= -1 && delta.X <= 1 && delta.Y >= 0 && delta.Y < 4)
                return true;
        }
        return false;
    }

    private void NotifyActuatedBlockChanged(Vector3I cell, int model)
    {
        MainScene?.MossSystem?.NotifyBlockChanged(cell, model);
        MainScene?.Trees?.NotifyBlockChanged(cell, model);
    }

    private void ToggleActuatedBlock(WiredDevice dev)
    {
        if (MainScene?.Terrain == null) return;
        Vector3I cell = dev.VoxelPos;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        if (_inactiveBlocks.TryGetValue(cell, out int storedModel))
        {
            int current = (int)tool.GetVoxel(cell);
            if (current == 0)
            {
                tool.SetVoxel(cell, (ulong)storedModel);
                NotifyActuatedBlockChanged(cell, storedModel);
                if (MainScene.Network?.IsClient != true)
                    MainScene.Persistence?.RecordVoxelEdit(cell, storedModel);
            }
            else if (current != storedModel)
            {
                // A new block occupying the cell supersedes the stale inactive state.
                _inactiveBlocks.Remove(cell);
                HideInactiveVisual(cell);
                dev.State = false;
                RefreshDeviceVisual(dev);
                return;
            }
            _inactiveBlocks.Remove(cell);
            HideInactiveVisual(cell);
            dev.State = false;
            ActuatorToggleCount++;
            RefreshDeviceVisual(dev);
            return;
        }
        int model = (int)tool.GetVoxel(cell);
        if (model == 0 || !CanDeactivateBlock(tool, cell, model))
        {
            dev.State = false;
            RefreshDeviceVisual(dev);
            return;
        }
        _inactiveBlocks[cell] = model;
        tool.SetVoxel(cell, 0);
        NotifyActuatedBlockChanged(cell, 0);
        ShowInactiveVisual(cell, model);
        dev.State = true;
        ActuatorToggleCount++;
        if (MainScene.Network?.IsClient != true)
            MainScene.Persistence?.RecordVoxelEdit(cell, 0);
        RefreshDeviceVisual(dev);
    }

    /// <summary>Actuation Rod (Smart Cursor): toggle a single actuator at <paramref name="cell"/>.</summary>
    public bool ToggleActuatorAt(Vector3I cell)
    {
        if (!_devices.TryGetValue(cell, out var dev) || dev.DeviceType != "Actuator")
            return false;
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                net.RequestWiringOperation("rod", cell, 0, string.Empty);
                return true;
            }
            ToggleActuatedBlock(dev);
            if (net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return true;
        }
        ToggleActuatedBlock(dev);
        return true;
    }

    /// <summary>Actuation Rod: toggle every actuator within a radius around a target voxel.</summary>
    public int ActuateNear(Vector3I center, int radius = 2)
    {
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                int pending = 0;
                foreach (var dev in _devices.Values)
                {
                    if (dev.DeviceType != "Actuator") continue;
                    var d = dev.VoxelPos - center;
                    if (Math.Abs(d.X) <= radius && Math.Abs(d.Y) <= radius && Math.Abs(d.Z) <= radius)
                        pending++;
                }
                if (pending <= 0) return 0;
                net.RequestWiringOperation("rod", center, radius, string.Empty);
                return pending;
            }
            int toggled = ActuateNearLocal(center, radius);
            if (toggled > 0 && net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return toggled;
        }
        return ActuateNearLocal(center, radius);
    }

    internal int ActuateNearLocal(Vector3I center, int radius = 2)
    {
        int toggled = 0;
        foreach (var dev in new List<WiredDevice>(_devices.Values))
        {
            if (dev.DeviceType != "Actuator") continue;
            var d = dev.VoxelPos - center;
            if (Math.Abs(d.X) > radius || Math.Abs(d.Y) > radius || Math.Abs(d.Z) > radius) continue;
            ToggleActuatedBlock(dev);
            toggled++;
        }
        return toggled;
    }

    // ── Logic gates & lamps ───────────────────────────────────────────
    public void SetLogicRandomSeedForTest(int seed) => _logicRng = new Random(seed);

    private void EnqueueLamp(Vector3I lampPos)
    {
        if (!_lampsQueued.Add(lampPos)) return;
        _lampsToCheck.Enqueue(lampPos);
    }

    private void FlushLogicGates()
    {
        int guard = 0;
        while (_lampsToCheck.Count > 0 && guard++ < 512)
        {
            var lampPos = _lampsToCheck.Dequeue();
            _lampsQueued.Remove(lampPos);
            EvaluateGateForLamp(lampPos);
        }
        _lampsToCheck.Clear();
        _lampsQueued.Clear();
    }

    /// <summary>
    /// Vanilla Wiring.PokeLogicGate called by WorldGen.KillTile tile 419: re-evaluate the
    /// logic gate below a removed lamp immediately. The last lamp may be gone (0-lamp gate
    /// states such as AND/NOR/NXOR still evaluate in vanilla CheckLogicGate).
    /// </summary>
    public void PokeLogicGateAfterLampRemoved(Vector3I lampPos)
    {
        if (MainScene?.Network?.IsClient == true) return;
        EvaluateGateForLamp(lampPos, allowEmptyLamps: true);
        FlushLogicGates();
    }

    private void EvaluateGateForLamp(Vector3I lampPos, bool allowEmptyLamps = false)
    {
        // In 3D, a logic gate occupies a cell and its lamps stack upward in the same X/Z column.
        // Find the gate below the contiguous lamp stack containing lampPos.
        Vector3I cursor = lampPos - Vector3I.Up;
        int guard = 0;
        while (guard++ < 64 && _devices.TryGetValue(cursor, out var below) && IsLogicLamp(below.DeviceType))
            cursor -= Vector3I.Up;
        if (!_devices.TryGetValue(cursor, out var gate) || !IsLogicGate(gate.DeviceType))
            return;

        var lamps = new List<WiredDevice>();
        Vector3I scan = cursor + Vector3I.Up;
        guard = 0;
        while (guard++ < 64 && _devices.TryGetValue(scan, out var lampDev) && IsLogicLamp(lampDev.DeviceType))
        {
            lamps.Add(lampDev);
            scan += Vector3I.Up;
        }
        if (lamps.Count == 0 && !allowEmptyLamps) return;

        // Vanilla CheckLogicGate scans outward from the gate and stops counting at a faulty lamp.
        int regularSeen = 0;
        int on = 0;
        bool hasFaulty = false;
        int faultyIndex = -1;
        for (int i = 0; i < lamps.Count; i++)
        {
            if (lamps[i].DeviceType == "LogicGateLamp_Faulty")
            {
                hasFaulty = true;
                faultyIndex = i;
                break;
            }
            regularSeen++;
            if (lamps[i].State) on++;
        }
        var pulsed = _devices.TryGetValue(lampPos, out var pulsedDev) ? pulsedDev : null;
        bool pulsedFaulty = pulsed != null && pulsed.DeviceType == "LogicGateLamp_Faulty";

        gate.LogicLastOn = on;
        gate.LogicLastTotal = regularSeen;
        LogicEvaluations++;
        bool wasOn = gate.State;

        if (hasFaulty && pulsedFaulty)
        {
            FaultyGateEvaluations++;
            bool roll = regularSeen > 0 && _logicRng.NextDouble() * regularSeen < on;
            gate.State = roll;
            if (roll)
            {
                gate.FireCount++;
                LogicPulses++;
                PulseColorsAtCell(gate.VoxelPos);
            }
            return;
        }

        bool computed = EvaluateLogicOutput(gate.DeviceType, on, regularSeen);
        gate.State = computed;
        if (computed && !wasOn)
        {
            gate.FireCount++;
            LogicPulses++;
            PulseColorsAtCell(gate.VoxelPos);
        }
    }

    /// <summary>Vanilla LogicGate evaluation table for the six gate types.</summary>
    public static bool EvaluateLogicOutput(string gateType, int on, int total)
    {
        return gateType switch
        {
            "LogicGate_AND" => total > 0 && on == total,
            "LogicGate_OR" => on > 0,
            "LogicGate_NAND" => total > 0 && on != total,
            "LogicGate_NOR" => on == 0,
            "LogicGate_XOR" => on == 1,
            "LogicGate_NXOR" => on != 1,
            _ => false,
        };
    }

    public bool EvaluateGateForTest(string gateType, int on, int total) =>
        EvaluateLogicOutput(gateType, on, total);

    // ── Traps ─────────────────────────────────────────────────────────
    private void FireTrap(WiredDevice dev)
    {
        if (!TrapSpecs.TryGetValue(dev.DeviceType, out var spec)) return;
        if (spec.SingleUse && dev.Disabled) return;
        if (_gameTicks < dev.CooldownUntilTick) return;
        dev.CooldownUntilTick = _gameTicks + spec.CooldownTicks;
        dev.State = true;
        dev.FireCount++;
        float speed = spec.SpeedPxPerTick * (Constants.BlockSize / 16f * 60f);
        Vector3 origin = CellWorld(dev.VoxelPos);
        Vector3 dir = Vector3.Forward;
        if (spec.Vertical)
        {
            dir = Vector3.Up;
        }
        else
        {
            int trapStyle = MiningSystem.TrapStyleForDeviceType(dev.DeviceType);
            if (trapStyle >= 0)
            {
                // Vanilla tile 137 frameX selects the fixed firing direction.
                Vector3 framed = HammerRotationRules.TrapDirectionForFrame(trapStyle, dev.FrameX);
                if (framed != Vector3.Zero) dir = framed;
            }
            else if (spec.Damage > 0)
            {
                var player = MainScene?.Player;
                if (player != null && GodotObject.IsInstanceValid(player))
                {
                    Vector3 to = player.GlobalPosition - origin;
                    to.Y = 0f;
                    if (to.LengthSquared() > 0.09f) dir = to.Normalized();
                }
            }
        }
        dev.LastProjectileDamage = spec.Damage;
        dev.LastProjectileSpeed = speed;
        dev.LastTrapDirection = dir;
        TrapShotsFired++;
        LastTrapDamage = spec.Damage;
        LastTrapSpeed = speed;
        LastTrapType = dev.DeviceType;
        if (spec.SingleUse)
        {
            dev.Disabled = true;
            RefreshDeviceVisual(dev);
        }
        SoundManager.PlayLegacyNamedCue("Mech_0");
        if (MainScene == null) return;
        Vector3 spawn = origin + dir * 0.45f;
        var projectile = new MagicProjectile
        {
            Name = "TrapProjectile_" + dev.DeviceType,
            OwnerPlayer = null,
            Position = spawn,
            Velocity = dir * speed,
            Damage = spec.Damage,
            PierceRemaining = 1,
            GravityScale = spec.GravityScale,
            BoltColor = spec.BoltColor,
            Kind = DamageType.Ranged,
            LifeSeconds = spec.LifeSeconds,
            CollisionRadius = spec.CollisionRadius,
        };
        MainScene.AddChild(projectile);
        projectile.GlobalPosition = spawn;
        MainScene.Network?.NotifyHostWiringTrapFired(dev.DeviceType, spawn, dir * speed, spec.BoltColor,
            spec.Damage, spec.GravityScale, spec.LifeSeconds, spec.CollisionRadius);
    }

    /// <summary>Spawn a display-only trap projectile mirror from a host authoritative pulse.</summary>
    public void ApplyNetworkTrapFired(string trapType, Vector3 origin, Vector3 velocity, Color boltColor,
        int damage, float gravityScale, float lifeSeconds, float collisionRadius)
    {
        if (MainScene == null) return;
        TrapShotsFired++;
        LastTrapDamage = damage;
        LastTrapSpeed = velocity.Length();
        LastTrapType = trapType ?? string.Empty;
        var projectile = new MagicProjectile
        {
            Name = "TrapProjectile_" + (trapType ?? string.Empty),
            OwnerPlayer = null,
            Position = origin,
            Velocity = velocity,
            Damage = 0,
            NetworkVisualOnly = true,
            PierceRemaining = 1,
            GravityScale = gravityScale,
            BoltColor = boltColor,
            Kind = DamageType.Ranged,
            LifeSeconds = lifeSeconds,
            CollisionRadius = collisionRadius,
        };
        MainScene.AddChild(projectile);
        projectile.GlobalPosition = origin;
    }

    // ── Pumps ─────────────────────────────────────────────────────────
    private void TransferLiquid(List<Vector3I> inlets, List<Vector3I> outlets)
    {
        var fluid = MainScene?.FluidSystem;
        if (fluid == null || MainScene?.Terrain == null) return;
        foreach (var inlet in inlets)
        {
            Vector3 inWorld = CellWorld(inlet);
            int level = fluid.GetSimulationLevelAt(inWorld);
            if (level <= 0) continue;
            int type = fluid.GetSimulationFluidTypeAt(inWorld);
            if (type <= 0) continue;
            foreach (var outlet in outlets)
            {
                Vector3 outWorld = CellWorld(outlet);
                int outLevel = fluid.GetSimulationLevelAt(outWorld);
                if (outLevel >= FluidSystem.MaxCellLevel) continue;
                if (outLevel > 0 && fluid.GetSimulationFluidTypeAt(outWorld) != type) continue;
                int moved = Math.Min(level, FluidSystem.MaxCellLevel - outLevel);
                if (moved <= 0) continue;
                fluid.SetSimulationCell(outlet, type, outLevel + moved);
                level -= moved;
                if (level <= 0) fluid.SetSimulationCell(inlet, 0, 0);
                else fluid.SetSimulationCell(inlet, type, level);
                PumpTransferEvents++;
                PumpTransferredLevels += moved;
                LastPumpTransferAmount = moved;
                SoundManager.PlayLegacyNamedCue("Mech_0");
                if (level <= 0) break;
            }
        }
    }

    // ── Teleporters ───────────────────────────────────────────────────
    private void TryTeleportPair(WiredDevice a, WiredDevice b)
    {
        if (MainScene?.Terrain == null) return;
        Vector3 aCenter = CellWorld(a.VoxelPos);
        Vector3 bCenter = CellWorld(b.VoxelPos);
        Vector3 delta = bCenter - aCenter;
        if (delta.LengthSquared() < (Constants.BlockSize * 1.5f) * (Constants.BlockSize * 1.5f))
            return;
        bool moved = false;
        var player = MainScene.Player;
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            if (IsOnTeleporterPad(player.GlobalPosition, aCenter))
            {
                player.GlobalPosition += delta;
                moved = true;
            }
            else if (IsOnTeleporterPad(player.GlobalPosition, bCenter))
            {
                player.GlobalPosition -= delta;
                moved = true;
            }
        }
        // Teleport non-boss enemies and NPCs standing on either pad (bidirectional swap).
        foreach (string group in new[] { "enemy", "npc" })
            foreach (Node node in GetTree().GetNodesInGroup(group))
            {
                if (node is not Node3D body || !GodotObject.IsInstanceValid(body)) continue;
                if (body is Entity entity && (entity.IsDead || entity.IsQueuedForDeletion())) continue;
                if (IsOnTeleporterPad(body.GlobalPosition, aCenter))
                {
                    body.GlobalPosition += delta;
                    moved = true;
                }
                else if (IsOnTeleporterPad(body.GlobalPosition, bCenter))
                {
                    body.GlobalPosition -= delta;
                    moved = true;
                }
            }
        if (!moved) return;
        TeleportCount++;
        SoundManager.PlayLegacyNamedCue("Item_6");
    }

    private static bool IsOnTeleporterPad(Vector3 position, Vector3 padCenter)
    {
        Vector3 d = position - padCenter;
        return Mathf.Abs(d.X) <= 0.95f && Mathf.Abs(d.Z) <= 0.95f &&
            d.Y >= -0.75f && d.Y <= 2.0f;
    }

    // ── Network mirror helpers (host-authoritative snapshots) ────────
    /// <summary>Clear wires, devices and inactive blocks before applying a full host snapshot.</summary>
    public void ClearTopologyForNetworkSnapshot()
    {
        ClearDevicesAndInactiveForNetworkSnapshot();
        foreach (var (mesh, _) in _wireVisuals)
            if (GodotObject.IsInstanceValid(mesh)) mesh.QueueFree();
        _wireVisuals.Clear();
        _wireVisualMap.Clear();
        foreach (var set in _wiresByColor) set.Clear();
    }

    /// <summary>Clear devices and inactive blocks while keeping locally mirrored wires.</summary>
    public void ClearDevicesAndInactiveForNetworkSnapshot()
    {
        foreach (var dev in _devices.Values)
            DestroyDeviceVisual(dev);
        _devices.Clear();
        _lampsToCheck.Clear();
        _lampsQueued.Clear();
        if (MainScene?.Terrain != null && _inactiveBlocks.Count > 0)
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool != null)
                foreach (var (cell, model) in _inactiveBlocks)
                {
                    tool.SetVoxel(cell, (ulong)model);
                    NotifyActuatedBlockChanged(cell, model);
                }
        }
        _inactiveBlocks.Clear();
        ClearInactiveVisuals();
    }

    public WiredDevice RestoreNetworkDevice(Vector3I pos, string deviceType, bool state, bool disabled,
        int pulseCount, int fireCount, int bulbMask, float timerRemainingTicks, double cooldownUntilTick,
        int logicLastOn, int logicLastTotal, int? frameX = null, int? frameY = null, string? messageText = null)
    {
        string type = NormalizeDeviceType(deviceType);
        var dev = PlaceDeviceInternal(pos, type, null);
        dev.FrameX = Math.Max(0, frameX ?? HammerRotationRules.DefaultFrameX(type));
        dev.FrameY = Math.Max(0, frameY ?? HammerRotationRules.DefaultFrameY(type));
        if (messageText != null) dev.MessageText = messageText;
        dev.Disabled = disabled;
        dev.PulseCount = pulseCount;
        dev.FireCount = fireCount;
        dev.BulbMask = bulbMask;
        dev.TimerRemainingTicks = timerRemainingTicks;
        dev.CooldownUntilTick = cooldownUntilTick;
        dev.LogicLastOn = logicLastOn;
        dev.LogicLastTotal = logicLastTotal;
        dev.State = state;
        RefreshDeviceVisual(dev);
        return dev;
    }

    public void RestoreInactiveBlock(Vector3I cell, int storedModel)
    {
        if (storedModel <= 0 || MainScene?.Terrain == null) return;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        if (tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One)))
        {
            tool.SetVoxel(cell, 0);
            NotifyActuatedBlockChanged(cell, 0);
        }
        _inactiveBlocks[cell] = storedModel;
        ShowInactiveVisual(cell, storedModel);
        if (_devices.TryGetValue(cell, out var dev) && dev.DeviceType == "Actuator")
        {
            dev.State = true;
            RefreshDeviceVisual(dev);
        }
    }

    public void RestoreNetworkInactiveBlock(Vector3I cell, int storedModel) =>
        RestoreInactiveBlock(cell, storedModel);

    /// <summary>Clear every wire and device (vanilla Wiring.ClearAll; used by showcases/tests).</summary>
    public void ClearAll()
    {
        foreach (var (mesh, _) in _wireVisuals)
            if (GodotObject.IsInstanceValid(mesh)) mesh.QueueFree();
        _wireVisuals.Clear();
        _wireVisualMap.Clear();
        foreach (var set in _wiresByColor) set.Clear();
        foreach (var dev in _devices.Values)
            DestroyDeviceVisual(dev);
        _devices.Clear();
        if (MainScene?.Terrain != null && _inactiveBlocks.Count > 0)
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool != null)
                foreach (var (cell, model) in _inactiveBlocks)
                {
                    tool.SetVoxel(cell, (ulong)model);
                    NotifyActuatedBlockChanged(cell, model);
                }
        }
        _inactiveBlocks.Clear();
        ClearInactiveVisuals();
        _lampsToCheck.Clear();
        _lampsQueued.Clear();
        TriggeredCount = 0;
        ActuatorToggleCount = 0;
        TeleportCount = 0;
        PumpTransferEvents = 0;
        PumpTransferredLevels = 0;
        LastPumpTransferAmount = 0;
        TrapShotsFired = 0;
        TimerFires = 0;
        PressurePlatePulses = 0;
        ProjectilePressurePadPulses = 0;
        _pressurePadProjectilePrev.Clear();
        _pressurePadProjectileSeen.Clear();
        LogicPulses = 0;
        LogicEvaluations = 0;
        FaultyGateEvaluations = 0;
    }

    // ── Wiring tools ──────────────────────────────────────────────────
    public bool UseWireColorTool(Vector3I pos, int colorIndex) => PlaceWireColor(pos, colorIndex);

    public int CutWiresAt(Vector3I pos)
    {
        int removed = 0;
        for (int c = 0; c < 4; c++)
            if (RemoveWireColor(pos, c)) removed++;
        return removed;
    }
}
