using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.net;

namespace Terraria3D;

/// <summary>
/// Vanilla single-slot display furniture content (TEItemFrame / TEWeaponsRack /
/// TEFoodPlatter / TEDeadCellsDisplayJar). KillTile drops the stored item first and
/// leaves the furniture intact; support loss drops both content and furniture.
/// </summary>
public partial class PlacedHouseItem
{
    public ItemStack DisplayContent { get; private set; } = ItemStack.Empty;
    public bool IsDisplayFurniture => DisplayFurnitureRules.IsSingleSlotDisplay(FurnitureId);
    public bool HasDisplayContent => IsDisplayFurniture && !DisplayContent.IsEmpty;
    public string DisplayContentItemId =>
        DisplayContent.IsEmpty ? string.Empty : DisplayContent.ItemId ?? string.Empty;
    public int DisplayContentPrefixId => DisplayContent.IsEmpty ? 0 : DisplayContent.PrefixId;

    private MeshInstance3D? _displayContentVisual;

    internal void RestoreDisplayContent(string? itemId, int prefixId)
    {
        if (!IsDisplayFurniture) return;
        DisplayContent = string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)
            ? ItemStack.Empty
            : new ItemStack(itemId, 1, prefixId);
        RefreshDisplayVisual();
    }

    /// <summary>Test helper equivalent to vanilla TryPlacing's stored item/prefix fields.</summary>
    public bool SetDisplayContentForTest(string? itemId, int prefixId = 0)
    {
        if (!IsDisplayFurniture) return false;
        if (string.IsNullOrEmpty(itemId))
        {
            DisplayContent.Clear();
            RefreshDisplayVisual();
            return true;
        }
        if (!ItemRegistry.Exists(itemId)) return false;
        DisplayContent = new ItemStack(itemId, 1, prefixId);
        RefreshDisplayVisual();
        return true;
    }

    /// <summary>
    /// Vanilla single-slot OnPlayerInteraction: when the held stack fits (and replaces
    /// an existing display item, dropping it first), place one item preserving PrefixId;
    /// otherwise retrieve/drop the stored item and leave the furniture in place.
    /// </summary>
    public bool TryInteractDisplay(Player? player)
    {
        if (IsMultiSlotDisplayFurniture)
            return TryInteractMultiSlotDisplay(player);
        if (!IsDisplayFurniture || player?.Inventory == null) return false;
        if (player.MainScene?.Network is { SessionActive: true, IsClient: true } clientNet)
            return TryClientInteractSingleSlotDisplay(player, clientNet);
        var selected = player.Inventory.SelectedItem;
        int slot = player.Inventory.SelectedIndex;
        if (DisplayFurnitureRules.Fits(FurnitureId, selected) && selected != null && !selected.IsFavorite)
        {
            // Vanilla PlaceItemInFrame: ItemTimeIsZero gate; fitting non-favorited item during
            // use-time does nothing (does not fall through to retrieve existing content).
            if (!player.ItemTimeIsZero) return true;
            if (HasDisplayContent && !DropDisplayContent(player.MainScene, null, notify: false)) return false;
            string itemId = selected.ItemId!;
            int prefixId = selected.PrefixId;
            player.Inventory.RemoveItem(slot, 1);
            DisplayContent = new ItemStack(itemId, 1, prefixId);
            RefreshDisplayVisual();
            NotifyHostDisplayContentChanged();
            SoundManager.PlayLegacyNamedCue("Grab");
            return true;
        }
        // Favorited or non-fitting selected item falls through to retrieve existing content
        // (vanilla OnPlayerInteraction KillTile(fail:true) branch).
        if (!HasDisplayContent) return false;
        if (!DropDisplayContent(player.MainScene)) return false;
        SoundManager.PlayLegacyNamedCue("Grab");
        return true;
    }

    private bool TryClientInteractSingleSlotDisplay(Player player, MultiplayerManager net)
    {
        var selected = player.Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
        {
            if (!HasDisplayContent) return false;
            return net.RequestDisplayContentClear(this);
        }
        if (DisplayFurnitureRules.Fits(FurnitureId, selected) && !selected.IsFavorite)
        {
            if (!player.ItemTimeIsZero) return true;
            string itemId = selected.ItemId!;
            int prefixId = selected.PrefixId;
            if (!net.RequestDisplayContentPlace(this, -1, itemId, prefixId)) return false;
            player.Inventory.RemoveItem(player.Inventory.SelectedIndex, 1);
            SoundManager.PlayLegacyNamedCue("Grab");
            return true;
        }
        if (!HasDisplayContent) return false;
        return net.RequestDisplayContentClear(this);
    }

    /// <summary>
    /// Host/offline occupied KillTile path: drop stored content with prefix and notify clients.
    /// Clients request the host instead so only the authoritative drop is spawned.
    /// </summary>
    internal bool HandleMiningDisplayContent(Main main)
    {
        if (!IsDisplayFurniture) return false;
        if (main.Network is { SessionActive: true, IsClient: true } clientNet)
            return clientNet.RequestDisplayContentClear(this);
        return DropDisplayContent(main);
    }

    internal void NotifyHostDisplayContentChanged()
    {
        if (GetParent() is Main main && main.Network is { SessionActive: true, IsHosting: true } net)
            net.NotifyHostDisplayContentChanged(this);
    }

    public bool DropDisplayContent(Main? main = null, Vector3? position = null, bool notify = true)
    {
        if (!HasDisplayContent) return false;
        main ??= GetParent() as Main;
        if (main?.Network is { SessionActive: true, IsClient: true }) return false;
        var spawn = main?.SpawnManager;
        if (spawn == null) return false;
        string itemId = DisplayContent.ItemId!;
        int prefixId = DisplayContent.PrefixId;
        if (spawn.SpawnDroppedItem(itemId, 1, position ?? ModelBounds.GetCenter(), prefixId) == null)
            return false;
        DisplayContent.Clear();
        RefreshDisplayVisual();
        if (notify) NotifyHostDisplayContentChanged();
        return true;
    }

    internal void RefreshDisplayVisual()
    {
        if (IsMultiSlotDisplayFurniture)
        {
            RefreshMultiSlotDisplayVisuals();
            return;
        }
        if (_displayContentVisual != null && GodotObject.IsInstanceValid(_displayContentVisual))
        {
            if (_displayContentVisual.GetParent() == this) RemoveChild(_displayContentVisual);
            _displayContentVisual.QueueFree();
        }
        _displayContentVisual = null;
        if (!IsInsideTree() || DisplayContent.IsEmpty || !IsDisplayFurniture) return;
        var visual = DropVisual.Create(DisplayContent.ItemId!);
        visual.Name = "DisplayContentVisual";
        float scale = FurnitureId switch
        {
            DisplayFurnitureRules.DeadCellsDisplayJarId => 0.75f,
            _ => 1.0f,
        };
        visual.Scale *= scale;
        visual.Position = DisplayContentVisualPosition(visual);
        AddChild(visual);
        _displayContentVisual = visual;
    }

    private Vector3 DisplayContentVisualPosition(MeshInstance3D visual)
    {
        float modelScale = Constants.BlockSize / 8f;
        var mesh = MeshFor(FurnitureId);
        Aabb bounds = mesh?.GetAabb() ?? new Aabb(new Vector3(-8f, 0f, -4f), new Vector3(16f, 16f, 8f));
        float centerY = bounds.GetCenter().Y * modelScale;
        float topY = bounds.End.Y * modelScale;
        float frontZ = bounds.End.Z * modelScale + 0.03f;
        Aabb content = visual.Mesh?.GetAabb() ?? new Aabb();
        float contentBottom = content.Position.Y * visual.Scale.Y;
        float contentHeight = content.Size.Y * visual.Scale.Y;
        return FurnitureId switch
        {
            DisplayFurnitureRules.FoodPlatterId =>
                new Vector3(0f, topY + 0.01f - contentBottom, 0f),
            DisplayFurnitureRules.DeadCellsDisplayJarId =>
                new Vector3(0f, centerY - contentHeight * 0.5f - contentBottom, 0f),
            _ => new Vector3(0f, centerY - contentHeight * 0.5f - contentBottom, frontZ),
        };
    }

    internal static PlacedHouseItem? TargetDisplayFloorModel(Main main, Vector3 from, Vector3 end)
    {
        PlacedHouseItem? nearest = null;
        float best = float.PositiveInfinity;
        foreach (var node in main.GetTree().GetNodesInGroup(FloorModels))
        {
            if (node is not PlacedHouseItem item || item.IsQueuedForDeletion() ||
                item.GetParent() != main ||
                !(item.IsDisplayFurniture || item.IsMultiSlotDisplayFurniture)) continue;
            if (!item.ModelBounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(item.ModelBounds.GetCenter());
            if (distance >= best) continue;
            nearest = item;
            best = distance;
        }
        return nearest;
    }
}
