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
    public Vector3I? TargetDisplacement()
    {
        var hit = RaycastTerrain(80);
        if (hit == null) return null;
        return hit.Position - (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
    }

    /// <summary>
    /// Vanilla Staff of Regrowth / Acorn Axe tile cultivation at a targeted cell:
    /// Dirt -> Grass (createTile 2), Stone -> moss, GrayBrick -> moss brick using the
    /// Player.PlaceThing_Tiles_PlaceIt_StaffOfRegrowthCheck 50x50 moss/moss-brick scan.
    /// Returns false when the targeted block is not a valid staff target.
    /// </summary>
    public bool UseStaffOfRegrowthAtForTest(Vector3I cell) => TryApplyStaffOfRegrowth(cell);

    private bool TryApplyStaffOfRegrowth(Vector3I cell)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int current = (int)tool.GetVoxel(cell);
        if (current <= 0) return false;
        string currentId = Blocks.Id(current);
        int shape = Blocks.ShapeOf(current);
        string? replacementId;
        if (currentId == "Dirt")
        {
            replacementId = "Grass";
            // Vanilla placeable Grass resets half-brick/slope framing.
            shape = 0;
        }
        else if (currentId is "Stone" or "GrayBrick")
        {
            Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
            var center = new Vector3I(
                Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            replacementId = MossConversionSystem.ResolveStaffOfRegrowthMoss(
                currentId, tool, center, StaffOfRegrowthMossRollOverrideForTest);
        }
        else
        {
            return false;
        }
        if (string.IsNullOrEmpty(replacementId)) return false;
        int model = shape == 0 ? Blocks.Model(replacementId) : Blocks.Model(replacementId, shape);
        if (model <= 0) model = Blocks.Model(replacementId);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.MiningSystem?.ClearBlockDamage(cell);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        return true;
    }

    private bool TryPlaceBlock()
    {
        if (SmartCursorShowing)
        {
            var smart = SmartCursorTarget;
            if (smart.Kind == SmartCursorTargetKind.PlaceWall &&
                Inventory.SelectedItem?.ItemId is { } wallItemId && _main?.Walls != null)
            {
                if (_main.Walls.PlaceWall(smart.VoxelPos, smart.WallNormal, wallItemId))
                {
                    _main.Network?.NotifyWallPlaced(smart.VoxelPos, smart.WallNormal, wallItemId);
                    Inventory.RemoveItem(Inventory.EffectiveSelectedIndex, 1);
                    SoundManager.PlayLegacyNamedCue("Dig_0");
                    return true;
                }
                return false;
            }
            if (smart.Kind is SmartCursorTargetKind.PlacePlatform or SmartCursorTargetKind.PlaceTorch
                or SmartCursorTargetKind.PlaceBlock or SmartCursorTargetKind.PlaceWire
                or SmartCursorTargetKind.PlantMoss)
            {
                if (!_smartCursor.TileTargetDesired(smart.VoxelPos))
                    return false;
                return PlaceSelectedBlockAt(smart.VoxelPos);
            }
        }
        string? heldId = Inventory.SelectedItem?.ItemId;
        int tileBoost = TileInteractionBoost(heldId, placement: true);
        float reachBlocks = TileInteractionRayDistanceBlocks(tileBoost);
        using var hit = RaycastTerrain(reachBlocks);
        float hitWorldDistance = hit != null
            ? hit.Distance / Constants.BlockSize
            : reachBlocks * Constants.BlockSize;
        if (heldId is { } crateId && PlacedHouseItem.IsFishingCrate(crateId) &&
            TargetCrate(hitWorldDistance) is { } support)
        {
            Vector3I crateTarget = support.VoxelPos + Vector3I.Up * 2;
            return IsInTileInteractionRange(crateTarget, tileBoost) &&
                PlaceSelectedBlockAt(crateTarget);
        }
        if (hit == null) return false;
        // Background walls mount on the hit solid face; the air-side cell is the target.
        if (WallCatalog.IsWallItem(heldId) && _main.Walls != null)
        {
            if (!IsInTileInteractionRange(hit.PreviousPosition, tileBoost)) return false;
            return PlaceSelectedBlockAt(hit.PreviousPosition, hit.PreviousPosition - hit.Position);
        }
        // Vanilla WorldGen.PlaceTile moss branch: moss items replace the aimed Stone or
        // GrayBrick tile itself instead of placing into the adjacent air cell.
        if (MossConversionSystem.IsMossItem(heldId))
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                PlaceSelectedBlockAt(hit.Position);
        // Actuators attach to the aimed solid block tile (vanilla tile.actuator()).
        if (heldId == "Actuator")
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                PlaceSelectedBlockAt(hit.Position);
        if (MoonBossTrophyCatalog.TryGet(heldId, out var info) && !info.IsRelic)
            return IsInTileInteractionRange(hit.PreviousPosition, tileBoost) &&
                PlaceSelectedDecorationOnWall(hit.Position, hit.PreviousPosition - hit.Position);
        if (BlockSwap && heldId is { } id && !RopeRules.IsRopeItem(id) && Blocks.BlockIdFromItem(id) != null)
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                ReplaceBlockAt(hit.Position);
        int hitModel = _main.GetVoxelModel(hit.Position);
        Vector3I target = Blocks.IsCuttableModel(hitModel) ? hit.Position : hit.PreviousPosition;
        Vector3I preferredNormal = Blocks.IsCuttableModel(hitModel)
            ? Vector3I.Up
            : hit.PreviousPosition - hit.Position;
        if (!IsInTileInteractionRange(target, tileBoost)) return false;
        return PlaceSelectedBlockAt(target, preferredNormal);
    }

    public bool ReplaceBlockAt(Vector3I voxel)
    {
        if (_main?.Wiring?.IsCellInactive(voxel) == true) return false;
        if (PlacedChest.At(_main, voxel + Vector3I.Up) != null) return false;
        var held = Inventory.SelectedItem;
        if (held?.ItemId == null || held.IsEmpty || Blocks.BlockIdFromItem(held.ItemId) is not { } replacement) return false;
        if (RopeRules.IsRopeBlockId(replacement)) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        string old = Blocks.Id((int)tool.GetVoxel(voxel));
        string? drop = Blocks.DropItemId(old);
        int model = Blocks.Model(replacement);
        if (model <= 0 || old == replacement || Blocks.IsTreeTrunk(old) || drop == null || !ItemRegistry.Exists(drop)) return false;
        if (!Inventory.Main.Any(s => MiningSystem.GetPickaxePower(s.ItemId) > 0)) return false;
        tool.SetVoxel(voxel, (ulong)model);
        PlacedHouseItem.SupportChanged(_main, voxel, model);
        PlacedHouseItem.CrateSupportChanged(_main, voxel);
        PlacedHouseItem.FloorSupportChanged(_main, voxel);
        _main.Persistence.RecordVoxelEdit(voxel, model);
        _main.Network?.NotifyLocalVoxelEdit(voxel, model);
        _main.MossSystem?.NotifyBlockChanged(voxel, model);
        if (BlockPalette.IsTrackBlock(old) || BlockPalette.IsTrackBlock(replacement))
            RefreshTrackConnectivity(voxel);
        CascadeUnsupportedAbove(tool, voxel);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, voxel);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SpawnTileDrop(drop, 1, voxel);
        return true;
    }

    public bool IsWallDecoration(string id) =>
        MoonBossTrophyCatalog.TryGet(id, out var info) && !info.IsRelic;

    /// <summary>Mine a floor-mounted Master Relic at the exact voxel position with the held tool.</summary>
    public bool TryRemoveRelicAt(Vector3I voxelPos) =>
        FloorRelicAt(voxelPos) is { } relic &&
        TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);

    public bool PlaceSelectedTrophyOnWall(Vector3I solid, Vector3I normal) =>
        PlaceSelectedDecorationOnWall(solid, normal);

    public bool PlaceSelectedDecorationOnWall(Vector3I solid, Vector3I normal)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || !MoonBossTrophyCatalog.TryGet(selected.ItemId, out var info) ||
            info.IsRelic || !_main.Walls.CanMount(solid, normal, info.Footprint)) return false;
        int variant = info.ItemId == "StrangeGrowth" ? GD.RandRange(0, 3) : 0;
        var trophy = PlacedMoonBossTrophy.SpawnWall(_main, info.ItemId, solid, normal, variant, false);
        if (trophy == null) return false;
        _main.Network?.NotifyWallDecorationPlaced(trophy);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return true;
    }

    /// <summary>Detach the wall-mounted trophy/painting/Gem Lock covering the target air cell.</summary>
    public bool TryDetachWallDecoration(Vector3I solid, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        if (_main.Walls.MountedAt(solid + normal) is not { IsRelic: false } trophy ||
            trophy.WallNormal != normal) return false;
        var net = _main.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
                return net.RequestWallDecorationRemove(solid, normal);
            var origin = trophy.VoxelPos;
            var wallNormal = trophy.WallNormal;
            if (!_main.Walls.DetachAt(solid, normal)) return false;
            net.NotifyHostWallDecorationRemoved(origin, wallNormal);
            return true;
        }
        return _main.Walls.DetachAt(solid, normal);
    }

    /// <summary>Multicolor Wrench / Grand Design cycles through four wire colors on successful placements.</summary>
    public int MulticolorWrenchColorIndex { get; private set; }

    public void SetMulticolorWrenchColorForTest(int colorIndex) =>
        MulticolorWrenchColorIndex = ((colorIndex % 4) + 4) % 4;

    /// <summary>Place/cut wire, place a wiring device, or use an Actuation Rod at the target cell.</summary>
    private bool TryPlaceWiringItemAt(Vector3I voxelPos, string itemId)
    {
        var wiring = _main?.Wiring;
        if (wiring == null) return false;
        if (itemId == "Wire")
        {
            if (!wiring.PlaceWireColor(voxelPos, WiringSystem.WireRed)) return false;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            _main.Network?.NotifyPlayerWiringOperation("wire", voxelPos, WiringSystem.WireRed, string.Empty);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }
        if (WiringSystem.IsWiringDeviceItem(itemId))
        {
            if (!wiring.PlaceDeviceItem(voxelPos, itemId)) return false;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            _main.Network?.NotifyPlayerWiringOperation("device", voxelPos, 0, itemId);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }
        if (itemId == "WireCutter")
        {
            int cut = wiring.CutWiresAt(voxelPos);
            if (cut <= 0) return false;
            _main.Network?.NotifyPlayerWiringOperation("cut", voxelPos, 0, string.Empty);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }
        if (itemId == "ActuationRod")
        {
            int toggled = wiring.ActuateNear(voxelPos, 2);
            if (toggled <= 0) return false;
            SoundManager.PlayLegacyNamedCue("Mech_0");
            return true;
        }
        int color = WiringSystem.WrenchColorIndex(itemId);
        if (color < 0 && itemId is "MulticolorWrench" or "WireKite")
            color = MulticolorWrenchColorIndex & 3;
        if (color >= 0)
        {
            if (Inventory.CountItem("Wire") <= 0) return false;
            if (!wiring.PlaceWireColor(voxelPos, color)) return false;
            Inventory.ConsumeItem("Wire", 1);
            if (itemId is "MulticolorWrench" or "WireKite")
                MulticolorWrenchColorIndex = (color + 1) & 3;
            _main.Network?.NotifyPlayerWiringOperation("wire", voxelPos, color, string.Empty);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }
        return false;
    }

    /// <summary>Place the currently selected block item at the target voxel coordinate.</summary>
    public bool PlaceSelectedBlockAt(Vector3I voxelPos) =>
        PlaceSelectedBlockAt(voxelPos, Vector3I.Zero);

    /// <summary>Place the currently selected block or torch item at the target voxel coordinate with an optional aimed face normal.</summary>
    public bool PlaceSelectedBlockAt(Vector3I voxelPos, Vector3I preferredNormal)
    {
        if (_main?.Terrain == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        if (!WiringSystem.IsWiringPlacementItem(selected.ItemId) &&
            _main.Wiring?.IsCellInactive(voxelPos) == true)
            return false;

        if (selected.ItemId != null && SmartCursorHelper.IsHerbSeedItem(selected.ItemId))
            return TryPlantHerbAt(voxelPos, selected.ItemId);
        if (selected.ItemId != null && SmartCursorHelper.IsSaplingItem(selected.ItemId))
            return TryPlantSaplingAt(voxelPos, selected.ItemId);

        if (selected.ItemId != "Wire" && PlacedHouseItem.DoorAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.FloorAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedChest.At(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.CrateAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.BannerAt(_main, voxelPos) != null) return false;
        if (_main.Walls.MountedAt(voxelPos) is { } mount && !(selected.ItemId == "Wire" && mount.Kind == "GemLock")) return false;
        if (MoonBossTrophyCatalog.TryGet(selected.ItemId, out var info) && !info.IsRelic)
        {
            foreach (var normal in WallSystem.HorizontalNormals)
                if (PlaceSelectedDecorationOnWall(voxelPos - normal, normal)) return true;
            return false;
        }

        // Rope-family items (non-solid climbable tiles) use face-adjacent supported placement.
        if (selected.ItemId != null && RopeRules.IsRopeItem(selected.ItemId))
            return TryPlaceSelectedRopeAt(voxelPos);

        // Special case: Teleportation Pylons (one persistent 3D pylon per family)
        if (PylonTypes.TypeForItem(selected.ItemId) is { } pylonType)
        {
            if (!PlacedPylon.CanPlaceAt(_main, voxelPos, pylonType)) return false;
            Vector3 pylonWorld = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
            var pylon = new PlacedPylon
            {
                PylonType = pylonType,
                VoxelPos = voxelPos,
                Position = pylonWorld,
            };
            _main.AddChild(pylon);
            _main.Network?.NotifyPylonPlaced(pylon);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }

        // Special case: all 24 vanilla torches place a sculpted 3D dual-state PlacedTorch node.
        if (TorchGodCatalog.TryGetStyleFromItemId(selected.ItemId, out int rawTorchStyle))
        {
            using var tTool = _main.Terrain.GetVoxelTool();
            if (tTool == null || tTool.GetVoxel(voxelPos) != 0) return false;
            if (PlacedTorch.FindAtCell(_main, voxelPos) != null) return false;
            Vector3 torchWorld = PlacedTorch.CellWorldPosition(_main, voxelPos);
            int torchStyle = rawTorchStyle == TorchGodCatalog.StyleTorch && UnlockedBiomeTorches && UsingBiomeTorches
                ? TorchGodCatalog.ResolveBiomeStyle(_main, torchWorld)
                : rawTorchStyle;

            // Vanilla TileObjectData WaterPlacement / LavaPlacement: only Cursed (8), Ichor (11),
            // and Coral (17) torches may be placed inside liquids.
            FluidType cellFluid = _main.FluidSystem?.GetFluidAt(torchWorld + Vector3.Up * 0.22f) ?? FluidType.None;
            if (cellFluid != FluidType.None && !TorchGodCatalog.IsWaterTorch(torchStyle))
                return false;

            // Resolve floor / side-wall / back-wall support (vanilla WorldGen.CheckTorch).
            // Interactive raycast placements (preferredNormal != Zero) require valid support;
            // direct headless coord calls (preferredNormal == Zero) keep legacy fallback when
            // placed into an empty air cell for compatibility with network sync tests.
            bool hasSupport = PlacedTorch.TryResolveSupport(
                _main, voxelPos, preferredNormal, out var mountNormal, out _);
            if (!hasSupport)
            {
                if (preferredNormal != Vector3I.Zero)
                    return false;
                mountNormal = Vector3I.Up;
            }

            var torch = new PlacedTorch
            {
                Position = torchWorld,
                TorchStyle = torchStyle,
                MountNormal = mountNormal,
            };
            torch.AddToGroup("placed_torch");
            _main.AddChild(torch);
            _main.Network?.NotifyTorchPlaced(voxelPos, torchStyle);
            Inventory.RemoveItem(Inventory.EffectiveSelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Dig_0");
            return true;
        }

        // Floor-mounted Master relics (tile 617 / Extra_198 frames 0-27).
        if (MoonBossTrophyCatalog.TryGet(selected.ItemId, out var relicInfo) && relicInfo.IsRelic)
        {
            using var trophyTool = _main.Terrain.GetVoxelTool();
            if (trophyTool == null || trophyTool.GetVoxel(voxelPos) != 0) return false;
            if (trophyTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            {
                if (node is PlacedMoonBossTrophy existing && GodotObject.IsInstanceValid(existing) &&
                    existing.VoxelPos == voxelPos)
                    return false;
            }
            var trophy = PlacedMoonBossTrophy.SpawnRelic(_main, selected.ItemId, voxelPos, false);
            if (trophy == null) return false;
            _main.Network?.NotifyRelicPlaced(trophy);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }

        // Special case: War Table (tile 464) / War Table Banner (tile 465) boss-drop furniture.
        if (selected.ItemId is "WarTable" or "WarTableBanner")
        {
            using var wTool = _main.Terrain.GetVoxelTool();
            if (wTool == null || wTool.GetVoxel(voxelPos) != 0) return false;
            if (selected.ItemId == "WarTable")
            {
                if (!PlacedStation.CanPlaceAt(_main, "WarTable", voxelPos)) return false;
            }
            else if (wTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
            {
                if (node is PlacedStation s && GodotObject.IsInstanceValid(s) && s.VoxelPos == voxelPos &&
                    s.StationId is "WarTable" or "WarTableBanner")
                    return false;
            }
            Vector3 worldPos = PlacedStation.CanonicalWorldPosition(_main, selected.ItemId, voxelPos);
            var table = new PlacedStation
            {
                StationId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(table);
            _main.Network?.NotifyStationPlaced(table);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }

        // Special case: Eternia Crystal Stand (vanilla tile 466 / item 3816)
        if (selected.ItemId == "DD2ElderCrystalStand")
        {
            if (FindEterniaStandAt(voxelPos) != null) return false;
            using var eTool = _main.Terrain.GetVoxelTool();
            if (eTool == null || eTool.GetVoxel(voxelPos) != 0) return false;
            if (eTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            Vector3 standWorld = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
            var stand = new PlacedEterniaCrystalStand
            {
                Name = "EterniaCrystalStand",
                VoxelPos = voxelPos,
                Position = standWorld,
            };
            _main.AddChild(stand);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }

        // Special case: Crafting Stations (WorkBench, Furnace, IronAnvil, LunarCraftingStation, ...)
        if (selected.ItemId is "WorkBench" or "Furnace" or "IronAnvil" or "DemonAltar" or "CrimsonAltar" or "MythrilAnvil" or "OrichalcumAnvil" or "LunarCraftingStation" or "AdamantiteForge" or "TitaniumForge")
        {
            if (!PlacedStation.CanPlaceAt(_main, selected.ItemId, voxelPos)) return false;
            Vector3 worldPos = PlacedStation.CanonicalWorldPosition(_main, selected.ItemId, voxelPos);
            var station = new PlacedStation
            {
                StationId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(station);
            _main.Network?.NotifyStationPlaced(station);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        if (PlacedChest.IsTrappedChestItem(selected.ItemId))
        {
            using var fTool = _main.Terrain.GetVoxelTool();
            if (fTool == null || fTool.GetVoxel(voxelPos) != 0) return false;
            if (!PlacedChest.CanPlace(_main, voxelPos, true)) return false;
            Vector3 trapPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(1f, 0f, 1f));
            var trappedChest = new PlacedChest
            {
                ChestKey = selected.ItemId,
                Position = trapPos,
                VoxelPos = voxelPos,
                Facing = ChestPlacementFacing(),
            };
            _main.AddChild(trappedChest);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        bool storage = PlacedChest.IsStorage(selected.ItemId);
        if (storage || selected.ItemId is "Chest" or "DefendersForge" or "GoldenChest")
        {
            using var cTool = _main.Terrain.GetVoxelTool();
            if (cTool == null || cTool.GetVoxel(voxelPos) != 0) return false;
            bool dresser = PlacedChest.IsDresserItem(selected.ItemId);
            if (selected.ItemId == "DefendersForge")
            {
                if (!PlacedChest.CanPlaceDefendersForge(_main, voxelPos)) return false;
            }
            else if (dresser ? !PlacedChest.CanPlaceDresser(_main, voxelPos) :
                storage && !PlacedChest.CanPlace(_main, voxelPos, true)) return false;
            float offset = storage && !dresser ? 1f : 0.5f;
            Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(offset, 0, offset));
            var chest = new PlacedChest
            {
                ChestKey = selected.ItemId == "GoldenChest" ? "Golden" :
                    storage ? selected.ItemId : selected.ItemId switch
                    {
                        "DefendersForge" => "DefendersForge",
                        _ => string.Empty,
                    },
                Position = worldPos,
                VoxelPos = voxelPos,
                Facing = dresser || selected.ItemId == "DefendersForge" ? 0 : ChestPlacementFacing(),
            };
            _main.AddChild(chest);
            _main.Network?.NotifyChestPlaced(chest);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        if (_main?.Wiring != null && (selected.ItemId == "Wire" || WiringSystem.IsWiringPlacementItem(selected.ItemId)))
            return TryPlaceWiringItemAt(voxelPos, selected.ItemId);

        // Special case: Background Walls mounted on the air-facing side of solid voxels.
        if (WallCatalog.IsWallItem(selected.ItemId) && _main.Walls != null)
        {
            Vector3I solidCell;
            Vector3I wallNormal;
            if (preferredNormal != Vector3I.Zero)
            {
                wallNormal = preferredNormal;
                solidCell = voxelPos - preferredNormal;
            }
            else
            {
                int wallBoost = TileInteractionBoost(selected.ItemId, placement: true);
                using var wallHit = RaycastTerrain(TileInteractionRayDistanceBlocks(wallBoost));
                if (wallHit == null || !IsInTileInteractionRange(wallHit.Position, wallBoost))
                    return false;
                solidCell = wallHit.Position;
                wallNormal = wallHit.PreviousPosition - wallHit.Position;
            }
            if (!_main.Walls.PlaceWallFromHit(solidCell, solidCell + wallNormal, selected.ItemId))
                return false;
            _main.Network?.NotifyWallPlaced(solidCell, wallNormal, selected.ItemId);
            Inventory.RemoveItem(Inventory.EffectiveSelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Dig_0");
            return true;
        }

        // Special case: Housing and decorative furniture. Platforms are hammerable voxels;
        // GoldenChest is routed to the 40-slot PlacedChest branch above.
        if (PlacedHouseItem.HasModel(selected.ItemId) || selected.ItemId is "WoodenTable" or "WoodenChair" or "WoodenDoor" or
            "GoldenChair" or "GoldenToilet" or "GoldenDoor" or "GoldenTable" or "GoldenBed" or
            "GoldenPiano" or "GoldenDresser" or "GoldenSofa" or "GoldenSink" or "GoldenBathtub" or
            "GoldenWorkbench" or "GoldenClock" or "GoldenLamp" or "GoldenBookcase" or
            "GoldenChandelier" or "GoldenLantern" or "GoldenCandelabra" or "GoldenCandle")
        {
            using var fTool = _main.Terrain.GetVoxelTool();
            if (fTool == null || fTool.GetVoxel(voxelPos) != 0) return false;
            Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
            var cells = PlacedHouseItem.FloorSize(selected.ItemId);
            if (cells != Vector2I.Zero)
            {
                if (!PlacedHouseItem.FloorFits(_main, voxelPos, cells)) return false;
                if (cells.X % 2 == 0) worldPos.X += Constants.BlockSize / 2;
                SoundManager.PlayLegacyNamedCue("Dig_1");
            }
            else if (!PlacedHouseItem.CanPlaceSmallDecor(_main, voxelPos, selected.ItemId))
            {
                return false;
            }
            if (PlacedHouseItem.IsPanel(selected.ItemId) && !PlacedHouseItem.CanPlaceDoor(_main, voxelPos)) return false;
            if (PlacedHouseItem.IsFishingCrate(selected.ItemId))
            {
                if (!PlacedChest.CanPlace(_main, voxelPos, false)) return false;
                worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(1, 0, 1));
            }
            if (PlacedHouseItem.MeshFor(selected.ItemId)?.HasMeta("hanging_banner") == true)
            {
                if (!PlacedHouseItem.CanHang(_main, voxelPos)) return false;
                worldPos = PlacedHouseItem.Attachment(_main, voxelPos, _main.GetVoxelModel(voxelPos + Vector3I.Up));
            }
            var furn = new PlacedHouseItem
            {
                FurnitureId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(furn);
            if (furn.FurnitureId == "EchoMonolith")
                _main.Network?.NotifyEchoMonolithPlaced(furn);
            if (PlacedHouseItem.IsFishingCrate(furn.FurnitureId))
                _main.Network?.NotifyCratePlaced(furn.VoxelPos, furn.FurnitureId);
            if (PlacedHouseItem.IsPanel(furn.FurnitureId))
                _main.Network?.NotifyDoorPlaced(furn);
            if (PlacedHouseItem.IsSyncedFurniture(furn.FurnitureId))
                _main.Network?.NotifyFurniturePlaced(furn);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        // Vanilla moss items convert an existing Stone/GrayBrick tile in place instead of
        // occupying an empty voxel cell (WorldGen.PlaceTile Main.tileMoss branch).
        if (MossConversionSystem.IsMossItem(selected.ItemId))
        {
            using var mossTool = _main.Terrain.GetVoxelTool();
            if (mossTool == null) return false;
            int mossTargetModel = (int)mossTool.GetVoxel(voxelPos);
            if (mossTargetModel <= 0) return false;
            string existingBlockId = Blocks.Id(mossTargetModel);
            if (!MossConversionSystem.TryGetMossPlacement(selected.ItemId, existingBlockId, out string mossBlockId))
                return false;
            int mossModel = Blocks.Model(mossBlockId);
            if (mossModel <= 0) return false;
            mossTool.SetVoxel(voxelPos, (ulong)mossModel);
            _main.MiningSystem?.ClearBlockDamage(voxelPos);
            _main.Persistence?.RecordVoxelEdit(voxelPos, mossModel);
            _main.Network?.NotifyLocalVoxelEdit(voxelPos, mossModel);
            _main.MossSystem?.NotifyBlockChanged(voxelPos, mossModel);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        string? blockId = Blocks.BlockIdFromItem(selected.ItemId);
        if (string.IsNullOrEmpty(blockId)) return false;

        int modelId = Blocks.Model(blockId);
        if (modelId <= 0) return false;

        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int existingModel = (int)tool.GetVoxel(voxelPos);
        if (existingModel != 0 && !Blocks.IsCuttableModel(existingModel)) return false;

        // Avoid placing a block inside the player's own body (2x2x3 block collider)
        Vector3 worldCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        Vector3 delta = worldCenter - GlobalPosition;
        float halfW = GetBodyRadius() + 0.1f;
        float halfH = GetFeetOffsetY() + 0.05f;
        if (Mathf.Abs(delta.X) < halfW && Mathf.Abs(delta.Z) < halfW && delta.Y > -halfH && delta.Y < halfH)
            return false;

        tool.SetVoxel(voxelPos, (ulong)modelId);
        _main.Persistence?.RecordVoxelEdit(voxelPos, modelId);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, modelId);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
        if (BlockPalette.IsTrackBlock(blockId))
            RefreshTrackConnectivity(voxelPos);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, voxelPos);
        Inventory.RemoveItem(Inventory.EffectiveSelectedIndex, 1);
        return true;
    }

    public Main? MainScene => _main;

    /// <summary>Test override: when enabled, guided weapons steer toward AimOverrideForTest.</summary>
    public bool UseAimOverrideForTest { get; set; }
    public Vector3 AimOverrideForTest { get; set; } = Vector3.Back;
    /// <summary>Current 3D aim direction used by guided magic projectiles (Magic Missile/Rainbow Rod/Flamelash).</summary>
    public Vector3 AimDirection
    {
        get
        {
            if (UseAimOverrideForTest && AimOverrideForTest.LengthSquared() > 0.0001f)
                return AimOverrideForTest.Normalized();
            if (_camera3D != null)
                return -_camera3D.GlobalBasis.Z.Normalized();
            return -GlobalBasis.Z.Normalized();
        }
    }
    public Vector3 AimOrigin => _camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up * 1.5f;
    /// <summary>Test override for holding the use button (yoyo hover / continuous use).</summary>
    public bool UseHeldOverrideForTest { get; set; }
    public bool UseInputHeld => UseHeldOverrideForTest || Input.IsMouseButtonPressed(MouseButton.Left);
    /// <summary>Script-accessible bridge for the in-game Autofire option (GameSettings.AutoReuseAllItems).</summary>
    public bool AutoReuseAllItemsForTest
    {
        get => GameSettings.AutoReuseAllItems;
        set => GameSettings.AutoReuseAllItems = value;
    }
    /// <summary>Whether the currently selected item would repeat while the use button is held.</summary>
    public bool SelectedItemAllowsHeldUse => AutoReuseRules.AllowsHeldUse(Inventory.SelectedItem,
        GameSettings.AutoReuseAllItems, HasAutoReuseGlove, SelectedItemGloveAutoswingEligible);
    public static void ResetWeaponHitImmunity() => items.WeaponHitImmunity.Reset();
    public void ClearWeaponHitImmunityForTest() => items.WeaponHitImmunity.Reset();
    public void ResetUseCooldownForTest() => _useCooldown = 0f;

    public HashSet<string> GetNearbyStations(float maxDistance = 6.5f)
    {
        var result = new HashSet<string>();
        var tree = GetTree();
        if (tree == null) return result;
        float stationRange = maxDistance + PermanentCraftingStationRangeBonus;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st)
                && st.GlobalPosition.DistanceTo(GlobalPosition) <= stationRange)
            {
                result.Add(st.StationId);
                // Vanilla tile 26 styles (Demon/Crimson Altar) both satisfy DemonAltar recipes.
                if (PlacedStation.IsAltarStation(st.StationId)) result.Add("DemonAltar");
            }
        }
        // Tile 18 styles share the vanilla WorkBench recipe adjacency.
        foreach (var node in tree.GetNodesInGroup("placed_workbench"))
        {
            if (node is PlacedHouseItem bench && bench.GlobalPosition.DistanceTo(GlobalPosition) <= stationRange)
            {
                result.Add("WorkBench");
                break;
            }
        }
        return result;
    }

    public bool HasNearbyStation(string stationId) => GetNearbyStations().Contains(stationId);

    public PlacedEterniaCrystalStand? FindNearbyEterniaStand(float maxDistance = 8f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        PlacedEterniaCrystalStand? best = null;
        float bestSquared = maxDistance * maxDistance;
        foreach (var node in tree.GetNodesInGroup("placed_eternia_stand"))
        {
            if (node is not PlacedEterniaCrystalStand stand || !GodotObject.IsInstanceValid(stand)) continue;
            float d = stand.GlobalPosition.DistanceSquaredTo(GlobalPosition);
            if (d <= bestSquared)
            {
                bestSquared = d;
                best = stand;
            }
        }
        return best;
    }

    public PlacedEterniaCrystalStand? FindEterniaStandAt(Vector3I voxelPos)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (var node in tree.GetNodesInGroup("placed_eternia_stand"))
        {
            if (node is PlacedEterniaCrystalStand stand && GodotObject.IsInstanceValid(stand) &&
                stand.VoxelPos == voxelPos)
                return stand;
        }
        return null;
    }

    /// <summary>
    /// Vanilla tile 464 interaction: using a placed War Table grants the Strategist buff
    /// (buff 348, 108000 ticks = 1800 s, +1 max sentry). Interacting again refreshes it.
    /// </summary>
    public bool TryUseWarTableNearby() => TryUseWarTableNearby(3.5f);

    public bool TryUseWarTableNearby(float maxDistance)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation table && GodotObject.IsInstanceValid(table) &&
                table.StationId == "WarTable" &&
                table.GlobalPosition.DistanceTo(GlobalPosition) <= maxDistance)
            {
                ApplyBuff("WarTable", 1800f);
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Eternia Crystal Stand interaction during the Old One's Army between-wave wait:
    /// cuts the remaining countdown to 1 second when within melee interaction range of the
    /// crystal or stand (vanilla DD2Event.RequestToSkipWaitTime / AttemptToSkipWaitTime).
    /// </summary>
    public bool TrySkipOldOnesArmyWaveByInteraction()
    {
        var events = _main?.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return false;
        bool near = false;
        foreach (Node node in GetTree().GetNodesInGroup("eternia_crystal"))
        {
            if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal) &&
                crystal.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= 5.0f * 5.0f)
            {
                near = true;
                break;
            }
        }
        if (!near)
        {
            foreach (Node node in GetTree().GetNodesInGroup("placed_eternia_stand"))
            {
                if (node is PlacedEterniaCrystalStand stand && GodotObject.IsInstanceValid(stand) &&
                    stand.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= 5.0f * 5.0f)
                {
                    near = true;
                    break;
                }
            }
        }
        if (!near) return false;
        if (!events.TrySkipOldOnesArmyWaveDelay()) return false;
        SoundManager.PlayMagic();
        return true;
    }

    /// <summary>
    /// Place the selected Eternia Crystal on a nearby Eternia Crystal Stand, starting the
    /// Old One's Army event. Requires Golem defeated (Tier 3 entry preserved from COM-17).
    /// </summary>
    public bool TryPlaceEterniaCrystal()
    {
        if (_main == null || !IsInsideTree()) return false;
        if (Inventory.SelectedItem?.ItemId != "DD2ElderCrystal") return false;
        var events = _main.WorldEvents;
        if (events == null || !string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return false;
        if (GetTree().GetNodesInGroup("eternia_crystal").Count > 0) return false;
        var stand = FindNearbyEterniaStand();
        if (stand == null) return false;
        if (!events.IsOldOnesArmyArenaValid(stand.VoxelPos))
        {
            string warning = TranslationServer.Translate("Main.DungeonDefenders2.BartenderWarning").ToString();
            _main.MainGameUi?.PushStatusMessage(warning, new Color("ffff00"));
            return false;
        }

        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        var crystal = new EterniaCrystal
        {
            Name = "EterniaCrystal",
            Stand = stand,
        };
        _main.AddChild(crystal);
        crystal.GlobalPosition = stand.CrystalAnchor;
        events.StartInvasion("OldOnesArmy");
        SoundManager.PlayMagic();
        return true;
    }

    private int ChestPlacementFacing()
    {
        Vector3 lookForward = _camera3D != null ? -_camera3D.GlobalBasis.Z : -GlobalBasis.Z;
        Vector3 towardPlayer = new Vector3(-lookForward.X, 0f, -lookForward.Z);
        if (towardPlayer.LengthSquared() < 1e-4f)
            towardPlayer = new Vector3(GlobalBasis.Z.X, 0f, GlobalBasis.Z.Z);
        return PlacedChest.CardinalFacingToward(towardPlayer);
    }

    private PlacedChest? TargetStorage(Vector3 from, Vector3 end)
    {
        PlacedChest? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("storage_chests"))
        {
            if (node is not PlacedChest chest || chest.GetParent() != _main || chest.IsQueuedForDeletion()) continue;
            if (!chest.Bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(chest.Bounds.GetCenter());
            if (distance >= best) continue;
            closest = chest;
            best = distance;
        }
        return closest;
    }

    public PlacedChest? FindNearestChest(float maxDistance = 4.5f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        PlacedChest? best = null;
        float bestDist = maxDistance;
        foreach (var node in tree.GetNodesInGroup("placed_chest"))
        {
            if (node is PlacedChest ch && GodotObject.IsInstanceValid(ch) && !ch.IsQueuedForDeletion() && ch.GetParent() == _main)
            {
                float d = ch.GlobalPosition.DistanceTo(GlobalPosition);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = ch;
                }
            }
        }
        return best;
    }

    public const float TalkRange = 6.5f;

    // Both camera modes pick the first physical object under the pointer. A second
    // check from the character prevents a raised third-person camera talking over walls.
    public entities.npcs.Npc? NpcAtScreenPoint(Vector2 point)
    {
        if (!Enable || _camera3D == null || !IsInsideTree()) return null;
        var origin = _camera3D.ProjectRayOrigin(point);
        var end = origin + _camera3D.ProjectRayNormal(point) * (TalkRange + origin.DistanceTo(GlobalPosition) + 1f);
        var hit = RayTarget(origin, end) as entities.npcs.Npc;
        return CanTalkTo(hit) ? hit : null;
    }

    /// <summary>
    /// Convert a screen-space click to the first air voxel cell along the camera ray
    /// (used by the Equipment menu Housing query/assign cursor).
    /// </summary>
    public bool TryGetHousingCellAtScreen(Vector2 point, out Vector3I cell, float maxBlocks = 80f)
    {
        cell = Vector3I.Zero;
        if (!Enable || _main?.Terrain == null || _camera3D == null) return false;
        Vector3 from = _camera3D.ProjectRayOrigin(point);
        Vector3 direction = _camera3D.ProjectRayNormal(point);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        using var hit = tool.Raycast(from, direction, maxBlocks * Constants.BlockSize);
        if (hit != null)
        {
            cell = hit.PreviousPosition;
            return true;
        }
        Vector3 fallback = from + direction * 12f;
        cell = (Vector3I)_main.Terrain.ToLocal(fallback).Floor();
        return true;
    }

    private GodotObject? RayTarget(Vector3 from, Vector3 to)
    {
        var query = PhysicsRayQueryParameters3D.Create(from, to, uint.MaxValue, [GetRid()]);
        var result = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return result.TryGetValue("collider", out var collider) ? collider.AsGodotObject() : null;
    }

    public bool CanTalkTo(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsQueuedForDeletion() ||
            npc.IsDead || !npc.IsInsideTree() || !IsInsideTree() ||
            GlobalPosition.DistanceSquaredTo(npc.GlobalPosition) > TalkRange * TalkRange) return false;
        var eye = GlobalPosition + Vector3.Up * FirstPersonEyeHeight;
        var target = npc.GlobalPosition + Vector3.Up * 0.35f;
        return RayTarget(eye, target) == npc || eye.DistanceSquaredTo(target) < 0.25f;
    }

    public bool BuyItem(string itemId, long copperPrice)
    {
        if (copperPrice <= 0 || !Inventory.CanAdd(itemId) || !Inventory.SpendCopperValue(copperPrice)) return false;
        Inventory.AddItem(itemId, 1);
        return true;
    }

    public long NurseCost => Health >= EffectiveMaxHealth ? 0 : Math.Max(50, (EffectiveMaxHealth - Health) * 2L);

    public bool HealAtNurse()
    {
        if (NurseCost == 0 || !Inventory.SpendCopperValue(NurseCost)) return false;
        Health = EffectiveMaxHealth;
        return true;
    }

    public long TotalCopperCoins => Inventory.GetTotalCopperValue();
    public void SetCoinPurseCopper(long totalCopper) => Inventory.SetTotalCopperValue(totalCopper);

    public int SelectedSlot => Inventory.SelectedIndex;
    public void SelectHotbarSlot(int index) => Inventory.SelectedIndex = Math.Clamp(index, 0, Inventory.HotbarSize - 1);

    public bool SelectItemById(string itemId)
    {
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            if (Inventory.Main[i]?.ItemId == itemId)
            {
                Inventory.SelectedIndex = i;
                return true;
            }
        }
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
        {
            if (Inventory.Main[i]?.ItemId == itemId)
            {
                Inventory.SwapSlots(i, 0);
                Inventory.SelectedIndex = 0;
                return true;
            }
        }
        return false;
    }

    /// <summary>True when the item is routed through the generic placed-furniture model path.</summary>
    public bool HasPlacedFurnitureModel(string itemId) => PlacedHouseItem.HasModel(itemId);

    public int CountInventoryItem(string itemId) => Inventory.CountItem(itemId);

    public bool CraftItem(string resultItemId) =>
        CraftingSystem.TryCraftById(Inventory, resultItemId, IsInGraveyardZone());

    /// <summary>Test helper preserving old recipe-craft assertions inside the Ecto Mist environment condition.</summary>
    public bool CraftItemInGraveyardForTest(string resultItemId) =>
        CraftingSystem.TryCraftById(Inventory, resultItemId, true);

    /// <summary>Localized station + environment requirement text for the given recipe.</summary>
    public string RecipeRequirementText(string resultItemId)
    {
        foreach (var recipe in CraftingSystem.AllRecipes())
            if (recipe.ResultItemId == resultItemId)
                return CraftingSystem.RequirementsText(recipe);
        return string.Empty;
    }

    public void GiveItem(string itemId, int amount) => Inventory.AddItem(itemId, amount);

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 1774: Player.OpenGoodieBag rewards.</summary>
    public void OpenGoodieBag()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in GoodieBagLoot.Roll(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 1869: Player.OpenPresent rewards.</summary>
    public void OpenPresent()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        bool hardmode = _main?.IsHardmode == true;
        foreach (var (itemId, amount) in PresentLoot.Roll(Next, hardmode))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 3093: Player.OpenHerbBag.</summary>
    public void OpenHerbBag()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollHerbBag(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 4345: Player.OpenCanofWorms.</summary>
    public void OpenCanOfWorms()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollCanOfWorms(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 4410: Player.OpenOyster.</summary>
    public void OpenOyster()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollOyster(Next))
            Inventory.AddItem(itemId, amount);
    }

    // ── Torch God's Favor (player .plr flags UnlockedBiomeTorches / UsingBiomeTorches) ──
    public bool UnlockedBiomeTorches => Profile?.UnlockedBiomeTorches ?? false;
    public bool UsingBiomeTorches
    {
        get => Profile?.UsingBiomeTorches ?? false;
        set
        {
            if (Profile != null) Profile.UsingBiomeTorches = value;
        }
    }

    /// <summary>
    /// Vanilla ItemCheck_UseTorchGodsFavor (item 5043): consumes the favor once, unlocks the
    /// biome torch swap toggle to the left of the inventory, enables it, unlocks the Torch God
    /// achievement and refreshes held torch visuals.
    /// </summary>
    public bool IsAchievementUnlocked(string id) => achievements.AchievementManager.IsUnlocked(id);

    /// <summary>Round-trip the additive .plr UnlockedBiomeTorches/UsingBiomeTorches fields through PlrFile.</summary>
    public bool VerifyTorchGodSaveRoundTripForTest(string playerName)
    {
        var file = new PlrFile();
        try
        {
            file.Save(playerName, this);
            if (Profile != null)
            {
                Profile.UnlockedBiomeTorches = false;
                Profile.UsingBiomeTorches = false;
            }
            file.Load(playerName, this);
            return UnlockedBiomeTorches && UsingBiomeTorches;
        }
        finally
        {
            PlrFile.DeletePlayer(playerName);
        }
    }

    public bool TryUseTorchGodsFavor()
    {
        if (UnlockedBiomeTorches || Profile == null) return false;
        Profile.UnlockedBiomeTorches = true;
        Profile.UsingBiomeTorches = true;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        achievements.AchievementManager.Unlock("GAIN_TORCH_GODS_FAVOR");
        ResetHeldTorchStyleCache();
        _mainGameUi?.RefreshAllHud();
        PlayItemUseOrSound("TorchGodsFavor", "Menu_Tick");
        return true;
    }

    public void ResetHeldTorchStyleCache()
    {
        _lastHeldItemId = string.Empty;
        _lastHeldIconItemId = string.Empty;
        _lastHeldTorchLit = false;
        _cachedBiomeTorchStyle = -1;
        _torchBiomeStyleTimer = 0f;
    }

    /// <summary>Empty every main inventory slot (used by tests and character reset flows).</summary>
    public void ClearMainInventory()
    {
        for (int i = 0; i < Inventory.MainSlots; i++)
            Inventory.Main[i].Clear();
    }

    private bool RequestMechdusaSpawn()
    {
        if (_main?.Network == null) return false;
        _main.Network.RequestBossSpawn("Mechdusa");
        return true;
    }

    public void UseSelectedItem() => PerformAttack(freshClick: true);
    public bool TryCastMagicWeaponForTest(string itemId, int baseDamage) =>
        TryCastMagicWeapon(itemId, baseDamage);

    /// <summary>Right-click Portal Gun alternate fire: shoots a blue (form 1) portal bolt.</summary>
    public bool UsePortalGunAlternate()
    {
        if (Inventory.SelectedItem?.ItemId != "PortalGun") return false;
        bool fired = FirePortalGun(true);
        _useCooldown = 0.25f;
        return fired;
    }

    /// <summary>
    /// Fires the vanilla Portal Gun bolt (projectile 601) at the voxel surface under the
    /// camera crosshair. On arrival the bolt requests portal placement (projectile 602):
    /// form 0 orange (left click) or form 1 blue (right click).
    /// </summary>
    public bool FirePortalGun(bool bluePortal)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        var hit = RaycastTerrain(24f);
        if (hit == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (!PortalGate.TryResolveSurface(_main, hit.Position, _camera3D.GlobalPosition, forward,
                out Vector3 localSurfacePoint, out Vector3 normal, out _))
            return false;
        Vector3 faceWorld = _main.Terrain.ToGlobal((Vector3)hit.Position + localSurfacePoint);
        Vector3 start = _camera3D.GlobalPosition + forward * 0.85f;
        Vector3 target = faceWorld + normal * 0.08f;
        var bolt = new PortalBoltProjectile
        {
            Name = bluePortal ? "PortalBoltBlue" : "PortalBoltOrange",
            OwnerPlayer = this,
            StartPosition = start,
            TargetPosition = target,
            SupportCell = hit.Position,
            SurfaceNormal = normal,
            LocalSurfacePoint = localSurfacePoint,
            Form = bluePortal ? 1 : 0,
        };
        _main.AddChild(bolt);
        bolt.GlobalPosition = start;
        SoundManager.PlayMagic();
        return true;
    }

    /// <summary>Called by the portal bolt on arrival; routes through host-authoritative networking.</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        RequestPortalPlacement(supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>Places a portal on an exact support-cell local surface point (hammered shapes/slopes).</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        if (_main == null) return;
        if (_main.Network != null)
            _main.Network.RequestPortalPlacement(supportCell, normal, form, localSurfacePoint);
        else
            PortalGate.Spawn(_main, 1, form, supportCell, normal, localSurfacePoint, false, -1);
    }

    public bool FireGrapplingHook() =>
        !HasBuff("Stoned") && SpecialEquip != null &&
        SpecialEquip.TryFireHook(_camera3D, _main?.Terrain, Inventory.SelectedItem?.ItemId);

    /// <summary>Block-counting biome resolved around the player's current position.</summary>
    public string GetPlayerBiome()
    {
        if (_main?.Graveyard?.ZoneActive == true) return "Graveyard";
        if (_main?.Terrain == null) return "Forest";
        try
        {
            using var tool = _main.Terrain.GetVoxelTool();
            if (tool == null) return "Forest";
            var voxel = (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
            return BiomeDetector.GetBiome(voxel, tool);
        }
        catch
        {
            return "Forest";
        }
    }

    /// <summary>
    /// Vanilla SceneMetrics zone set: independent biomes can overlap (e.g. ZoneSnow stays
    /// true in a Hardmode corrupted snow biome because tiles 163/164/200 count toward Snow),
    /// unlike GetPlayerBiome's single priority winner used for spawn tables and music.
    /// </summary>
    public HashSet<string> GetActiveBiomes()
    {
        if (_main?.Graveyard?.ZoneActive == true) return new HashSet<string> { "Graveyard" };
        if (_main?.Terrain == null) return new HashSet<string> { "Forest" };
        try
        {
            using var tool = _main.Terrain.GetVoxelTool();
            if (tool == null) return new HashSet<string> { "Forest" };
            var voxel = (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
            return BiomeDetector.GetBiomeSet(voxel, tool);
        }
        catch
        {
            return new HashSet<string> { "Forest" };
        }
    }

    /// <summary>GDScript/test marshallable view of GetActiveBiomes in biome priority order.</summary>
    public string[] GetActiveBiomeIds()
    {
        var active = GetActiveBiomes();
        var ordered = new List<string>();
        foreach (var biome in BiomeRegistry.PriorityOrder)
            if (active.Contains(biome)) ordered.Add(biome);
        if (ordered.Count == 0)
            foreach (var biome in active) ordered.Add(biome);
        return ordered.ToArray();
    }

    /// <summary>Vanilla Player.ZoneGraveyard (SceneMetrics.ZoneGraveyard).</summary>
    public bool IsInGraveyardZone() => _main?.Graveyard?.ZoneActive == true;

    /// <summary>True when the block-counting biome scan around the player resolves to Hallow.</summary>
    public bool IsInHallowZone() => GetPlayerBiome() == "Hallow";

    /// <summary>True when the block-counting biome scan around the player resolves to Snow.</summary>
    public bool IsInSnowZone() => GetPlayerBiome() == "Snow";
}
