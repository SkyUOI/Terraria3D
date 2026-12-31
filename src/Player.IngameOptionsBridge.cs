using System;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>Bridges IngameOptions preferences to Player behavior.</summary>
public partial class Player
{
    private bool _hoverKeepUp;
    private bool _hoverKeepDown;
    private bool _prevHoverJumpHeld;
    private bool _prevHoverDownHeld;

    public bool HoverKeepingUpForTest => _hoverKeepUp;
    public bool SlotNewAndShinyForTest(int index) =>
        index >= 0 && index < Inventory.Main.Length && Inventory.Main[index].NewAndShiny;
    public void HandleArmorSetBonusTapForTest(int keycode) =>
        HandleArmorSetBonusTap(new InputEventKey
        {
            Keycode = (Key)keycode,
            PhysicalKeycode = (Key)keycode,
        });
    public bool HoverKeepingDownForTest => _hoverKeepDown;
    public bool PlacementPreviewTargetAvailableForTest => TryGetPlacementPreviewTarget(out _);
    public Vector3I PlacementPreviewTargetCellForTest =>
        TryGetPlacementPreviewTarget(out var cell) ? cell : new Vector3I(-9999, -9999, -9999);

    internal void NotifyItemPickup(string itemId, int amount, int prefixId)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0) return;
        MarkStackNewAndShiny(Inventory.Main, itemId);
        MarkStackNewAndShiny(Inventory.Coins, itemId);
        MarkStackNewAndShiny(Inventory.Ammo, itemId);
        _mainGameUi?.ShowPickupText(itemId, amount, prefixId);
        _mainGameUi?.RefreshAllHud();
    }

    private static void MarkStackNewAndShiny(ItemStack[] stacks, string itemId)
    {
        foreach (var stack in stacks)
            if (stack != null && !stack.IsEmpty && stack.ItemId == itemId)
                stack.NewAndShiny = true;
    }

    public void ClearNewAndShinyHighlights()
    {
        foreach (var stack in Inventory.Main) stack.NewAndShiny = false;
        foreach (var stack in Inventory.Coins) stack.NewAndShiny = false;
        foreach (var stack in Inventory.Ammo) stack.NewAndShiny = false;
        _mainGameUi?.RefreshAllHud();
    }

    /// <summary>Vanilla Hover Control Click/Hold mapping for hover mounts (e.g. Bee/UFO/Broom).</summary>
    internal void ApplyHoverControlForMount(bool onFloor, bool jumpHeld, bool downHeld, Vector3 velocity,
        out bool thrustUp, out bool thrustDown)
    {
        if (!GameSettings.HoverControlClick)
        {
            _hoverKeepUp = false;
            _hoverKeepDown = false;
            _prevHoverJumpHeld = jumpHeld;
            _prevHoverDownHeld = downHeld;
            thrustUp = jumpHeld;
            thrustDown = downHeld;
            return;
        }
        bool pressUp = jumpHeld && !_prevHoverJumpHeld;
        bool pressDown = downHeld && !_prevHoverDownHeld;
        if (pressDown)
        {
            if (_hoverKeepUp) _hoverKeepUp = false;
            else _hoverKeepDown = true;
        }
        if (pressUp)
        {
            if (_hoverKeepDown) _hoverKeepDown = false;
            else _hoverKeepUp = true;
        }
        if (onFloor)
        {
            _hoverKeepUp = false;
            _hoverKeepDown = false;
        }
        _prevHoverJumpHeld = jumpHeld;
        _prevHoverDownHeld = downHeld;
        thrustUp = jumpHeld || _hoverKeepUp;
        thrustDown = downHeld || _hoverKeepDown;
    }

    /// <summary>Vanilla ReversedUpDownArmorSetBonuses tap direction for set bonus activation.</summary>
    internal void HandleArmorSetBonusTap(InputEventKey keyEvent)
    {
        bool isUp = keyEvent.Keycode is Key.W or Key.Up || keyEvent.PhysicalKeycode is Key.W or Key.Up;
        bool isDown = keyEvent.Keycode is Key.S or Key.Down || keyEvent.PhysicalKeycode is Key.S or Key.Down;
        bool required = GameSettings.ReversedUpDownArmorSetBonuses ? isUp : isDown;
        if (!required) return;
        if (_downTapWindow > 0f && Equipment.HasVortexSet)
        {
            ToggleVortexStealth();
            _downTapWindow = 0f;
        }
        else
        {
            _downTapWindow = 0.3f;
        }
    }

    public bool TryGetPlacementPreviewTarget(out Vector3I cell)
    {
        cell = default;
        if (_main?.Terrain == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        string id = selected.ItemId;
        bool placeable = Blocks.BlockIdFromItem(id) != null ||
            PlacedHouseItem.HasModel(id) ||
            TorchGodCatalog.TryGetStyleFromItemId(id, out _) ||
            WiringSystem.IsWiringPlacementItem(id) ||
            WallCatalog.IsWallItem(id) ||
            PylonTypes.TypeForItem(id) != null ||
            PlacedHouseItem.IsFishingCrate(id) ||
            MoonBossTrophyCatalog.TryGet(id, out _) ||
            id is "Actuator" || MossConversionSystem.IsMossItem(id);
        if (!placeable) return false;
        int tileBoost = TileInteractionBoost(id, placement: true);
        float reach = TileInteractionRayDistanceBlocks(tileBoost);
        using var hit = RaycastTerrain(reach);
        if (hit == null) return false;
        if (MossConversionSystem.IsMossItem(id) || id == "Actuator")
        {
            if (!IsInTileInteractionRange(hit.Position, tileBoost)) return false;
            cell = hit.Position;
            return true;
        }
        int hitModel = _main.GetVoxelModel(hit.Position);
        Vector3I target = Blocks.IsCuttableModel(hitModel) ? hit.Position : hit.PreviousPosition;
        if (!IsInTileInteractionRange(target, tileBoost)) return false;
        cell = target;
        return true;
    }
    public bool BuildingGridActive => RulerGridActive || GameSettings.MouseShowBuildingGrid;

    public bool TryGetBuildingGridTarget(out Vector3I solidCell, out Vector3I normal)
    {
        solidCell = default;
        normal = default;
        if (!BuildingGridActive) return false;
        if (_rulerGridTestTarget)
        {
            solidCell = _rulerGridTestCell;
            normal = _rulerGridTestNormal;
            return normal != Vector3I.Zero;
        }
        int tileBoost = TileInteractionBoost(null, placement: true);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(tileBoost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, tileBoost)) return false;
        solidCell = hit.Position;
        normal = hit.PreviousPosition - hit.Position;
        return normal != Vector3I.Zero;
    }
}
