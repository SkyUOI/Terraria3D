using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.net;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 TEDisplayDoll (Mannequin/Womannquin) and TEHatRack content.
/// Occupied furniture is unbreakable (KillTile returns early); support-loss
/// framing destroys the entity (clearing stored items) and drops the furniture.
/// Vanilla opens a multi-slot UI; this 3D port uses right-click auto-fit and
/// empty-hand retrieval while preserving PrefixId.
/// </summary>
public partial class PlacedHouseItem
{
    public bool IsDisplayDollFurniture => DisplayDollRules.IsDisplayDoll(FurnitureId);
    public bool IsHatRackFurniture => DisplayDollRules.IsHatRack(FurnitureId);
    public bool IsMultiSlotDisplayFurniture => DisplayDollRules.IsMultiSlotDisplay(FurnitureId);

    private readonly ItemStack[] _dollEquip = EmptySlots(DisplayDollRules.DollEquipCount);
    private readonly ItemStack[] _dollDyes = EmptySlots(DisplayDollRules.DollDyeCount);
    private readonly ItemStack[] _dollMisc = EmptySlots(1);
    private readonly ItemStack[] _hatItems = EmptySlots(DisplayDollRules.HatRackItemCount);
    private readonly ItemStack[] _hatDyes = EmptySlots(DisplayDollRules.HatRackDyeCount);
    private int _hatRackNextSlot;
    private int _displayDollPose;
    private Node3D? _multiSlotContentVisual;

    /// <summary>Vanilla TEDisplayDoll._pose (validity-gated: invalid raw poses draw as Standing).</summary>
    public int DisplayDollPose => IsDisplayDollFurniture &&
        DisplayDollRules.IsValidDisplayDollPose(_displayDollPose, GetMultiSlotStack(DisplayDollRules.DollMiscSlot).ItemId)
            ? _displayDollPose : 0;

    public int RawDisplayDollPoseForTest => _displayDollPose;

    public bool ChangeDisplayDollPose()
    {
        if (!IsDisplayDollFurniture) return false;
        if (GetParent() is Main main && main.Network is { SessionActive: true, IsClient: true } net)
            return net.RequestDisplayDollPose(this);
        _displayDollPose = DisplayDollRules.NextDisplayDollPose(_displayDollPose,
            GetMultiSlotStack(DisplayDollRules.DollMiscSlot).ItemId);
        RefreshDisplayVisual();
        NotifyHostDisplayContentChanged();
        return true;
    }

    internal void RestoreDisplayDollPose(int pose)
    {
        if (!IsDisplayDollFurniture) return;
        _displayDollPose = Math.Clamp(pose, 0, DisplayDollRules.DisplayDollPoseCount - 1);
        RefreshDisplayVisual();
    }

    public bool SetDisplayDollPoseForTest(int pose)
    {
        if (!IsDisplayDollFurniture || pose < 0 || pose >= DisplayDollRules.DisplayDollPoseCount) return false;
        _displayDollPose = pose;
        RefreshDisplayVisual();
        return true;
    }

    private static ItemStack[] EmptySlots(int count)
    {
        var slots = new ItemStack[count];
        for (int i = 0; i < count; i++) slots[i] = ItemStack.Empty;
        return slots;
    }

    public bool HasMultiSlotDisplayContent
    {
        get
        {
            if (IsDisplayDollFurniture)
                return AnyOccupied(_dollEquip) || AnyOccupied(_dollDyes) || AnyOccupied(_dollMisc);
            if (IsHatRackFurniture)
                return AnyOccupied(_hatItems) || AnyOccupied(_hatDyes);
            return false;
        }
    }

    public bool IsBreakableDisplayFurniture => !HasMultiSlotDisplayContent;

    private static bool AnyOccupied(ItemStack[] slots)
    {
        foreach (var stack in slots)
            if (!stack.IsEmpty) return true;
        return false;
    }

    public int MultiSlotCount => IsDisplayDollFurniture
        ? DisplayDollRules.DollSlotCount
        : IsHatRackFurniture ? DisplayDollRules.HatRackSlotCount : 0;

    private ItemStack GetMultiSlotStack(int slot)
    {
        if (IsDisplayDollFurniture)
        {
            if (slot >= 0 && slot < DisplayDollRules.DollEquipCount) return _dollEquip[slot];
            if (slot >= DisplayDollRules.DollDyeOffset &&
                slot < DisplayDollRules.DollDyeOffset + DisplayDollRules.DollDyeCount)
                return _dollDyes[slot - DisplayDollRules.DollDyeOffset];
            if (slot == DisplayDollRules.DollMiscSlot) return _dollMisc[0];
            return ItemStack.Empty;
        }
        if (IsHatRackFurniture)
        {
            if (slot >= 0 && slot < DisplayDollRules.HatRackItemCount) return _hatItems[slot];
            if (slot >= DisplayDollRules.HatRackDyeOffset &&
                slot < DisplayDollRules.HatRackDyeOffset + DisplayDollRules.HatRackDyeCount)
                return _hatDyes[slot - DisplayDollRules.HatRackDyeOffset];
        }
        return ItemStack.Empty;
    }

    private void SetMultiSlotStack(int slot, ItemStack stack)
    {
        if (IsDisplayDollFurniture)
        {
            if (slot >= 0 && slot < DisplayDollRules.DollEquipCount) { _dollEquip[slot] = stack; return; }
            if (slot >= DisplayDollRules.DollDyeOffset &&
                slot < DisplayDollRules.DollDyeOffset + DisplayDollRules.DollDyeCount)
            {
                _dollDyes[slot - DisplayDollRules.DollDyeOffset] = stack;
                return;
            }
            if (slot == DisplayDollRules.DollMiscSlot) _dollMisc[0] = stack;
            return;
        }
        if (IsHatRackFurniture)
        {
            if (slot >= 0 && slot < DisplayDollRules.HatRackItemCount) { _hatItems[slot] = stack; return; }
            if (slot >= DisplayDollRules.HatRackDyeOffset &&
                slot < DisplayDollRules.HatRackDyeOffset + DisplayDollRules.HatRackDyeCount)
                _hatDyes[slot - DisplayDollRules.HatRackDyeOffset] = stack;
        }
    }

    public bool MultiSlotFits(int slot, string? itemId)
    {
        if (IsDisplayDollFurniture)
        {
            if (!DisplayDollRules.FitsDollSlot(slot, itemId)) return false;
            if (slot >= 3 && slot <= 7)
                return DisplayDollRules.CanEquipAccessoryInSlot(_dollEquip, slot, itemId);
            return true;
        }
        return IsHatRackFurniture && DisplayDollRules.FitsHatRackSlot(slot, itemId);
    }

    private int ChooseMultiSlotTarget(string itemId) => IsDisplayDollFurniture
        ? DisplayDollRules.ChooseDollSlot(_dollEquip, _dollDyes, itemId)
        : IsHatRackFurniture
            ? DisplayDollRules.ChooseHatRackSlot(_hatItems, _hatDyes, itemId, _hatRackNextSlot)
            : -1;

    // ── Test / persistence accessors ────────────────────────────────

    public string MultiSlotItemId(int slot) => GetMultiSlotStack(slot).ItemId ?? string.Empty;
    public int MultiSlotAmount(int slot) => GetMultiSlotStack(slot).IsEmpty ? 0 : GetMultiSlotStack(slot).Amount;
    public int MultiSlotPrefixId(int slot) => GetMultiSlotStack(slot).IsEmpty ? 0 : GetMultiSlotStack(slot).PrefixId;

    public bool SetMultiSlotItemForTest(int slot, string? itemId, int amount = 1, int prefixId = 0)
    {
        if (!IsMultiSlotDisplayFurniture || slot < 0 || slot >= MultiSlotCount) return false;
        if (string.IsNullOrEmpty(itemId) || amount <= 0)
        {
            SetMultiSlotStack(slot, ItemStack.Empty);
            RefreshDisplayVisual();
            return true;
        }
        if (!ItemRegistry.Exists(itemId) || !MultiSlotFits(slot, itemId)) return false;
        SetMultiSlotStack(slot, new ItemStack(itemId, amount, prefixId));
        RefreshDisplayVisual();
        return true;
    }

    internal bool RestoreMultiSlotItem(int slot, string? itemId, int amount, int prefixId)
    {
        if (!IsMultiSlotDisplayFurniture || slot < 0 || slot >= MultiSlotCount) return false;
        if (string.IsNullOrEmpty(itemId) || amount <= 0)
        {
            SetMultiSlotStack(slot, ItemStack.Empty);
            return true;
        }
        if (!ItemRegistry.Exists(itemId) || !MultiSlotFits(slot, itemId)) return false;
        SetMultiSlotStack(slot, new ItemStack(itemId, amount, prefixId));
        RefreshMultiSlotDisplayVisuals();
        return true;
    }

    /// <summary>Clear all stored slots (persistence/support-loss bookkeeping).</summary>
    public void ClearMultiSlotContent()
    {
        if (!IsMultiSlotDisplayFurniture) return;
        for (int i = 0; i < MultiSlotCount; i++) SetMultiSlotStack(i, ItemStack.Empty);
        RefreshDisplayVisual();
    }

    // ── Interaction (simplified multi-slot right-click) ─────────────

    public bool TryInteractMultiSlotDisplay(Player? player)
    {
        if (!IsMultiSlotDisplayFurniture || player?.Inventory == null) return false;
        if (player.MainScene?.Network is { SessionActive: true, IsClient: true } clientNet)
            return TryClientInteractMultiSlotDisplay(player, clientNet);
        var selected = player.Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
            return RetrieveAllMultiSlotContent(player);
        if (!ItemRegistry.Exists(selected.ItemId)) return false;
        // Vanilla PerformShiftClickAction/TryFitting rejects favorited items.
        if (selected.IsFavorite) return false;
        int targetSlot = ChooseMultiSlotTarget(selected.ItemId);
        if (targetSlot < 0) return false;
        var current = GetMultiSlotStack(targetSlot);
        // Vanilla TEDisplayDoll.TryFitting: stack > 1 and occupied slot is a no-op.
        if (selected.Amount > 1 && !current.IsEmpty) return true;

        string newId = selected.ItemId;
        int newPrefix = selected.PrefixId;
        string oldId = current.IsEmpty ? string.Empty : current.ItemId ?? string.Empty;
        int oldAmount = current.IsEmpty ? 0 : current.Amount;
        int oldPrefix = current.IsEmpty ? 0 : current.PrefixId;
        player.Inventory.RemoveItem(player.Inventory.SelectedIndex, 1);
        SetMultiSlotStack(targetSlot, new ItemStack(newId, 1, newPrefix));
        if (!string.IsNullOrEmpty(oldId))
        {
            int leftover = player.Inventory.AddItem(oldId, oldAmount, oldPrefix);
            if (leftover > 0)
                ReturnMultiSlotOverflow(player, oldId, leftover, oldPrefix);
        }
        if (IsHatRackFurniture && targetSlot < DisplayDollRules.HatRackItemCount)
            _hatRackNextSlot = (targetSlot + 1) % DisplayDollRules.HatRackItemCount;
        RefreshDisplayVisual();
        NotifyHostDisplayContentChanged();
        SoundManager.PlayLegacyNamedCue("Grab");
        return true;
    }

    private bool TryClientInteractMultiSlotDisplay(Player player, MultiplayerManager net)
    {
        var selected = player.Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
        {
            if (!HasMultiSlotDisplayContent) return false;
            return net.RequestDisplayContentClear(this);
        }
        if (!ItemRegistry.Exists(selected.ItemId)) return false;
        if (selected.IsFavorite) return false;
        int targetSlot = ChooseMultiSlotTarget(selected.ItemId);
        if (targetSlot < 0) return false;
        var current = GetMultiSlotStack(targetSlot);
        if (selected.Amount > 1 && !current.IsEmpty) return true;
        string itemId = selected.ItemId;
        int prefixId = selected.PrefixId;
        if (!net.RequestDisplayContentPlace(this, targetSlot, itemId, prefixId)) return false;
        player.Inventory.RemoveItem(player.Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Grab");
        return true;
    }

    /// <summary>Host-authoritative DisplayDoll/HatRack placement request from a client.</summary>
    internal bool TryHostPlaceDisplayItem(int requestedSlot, string itemId, int prefixId, out int appliedSlot)
    {
        appliedSlot = -1;
        if (!IsMultiSlotDisplayFurniture || string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId))
            return false;
        int slot = requestedSlot >= 0 ? requestedSlot : ChooseMultiSlotTarget(itemId);
        if (slot < 0 || slot >= MultiSlotCount || !MultiSlotFits(slot, itemId)) return false;
        var old = GetMultiSlotStack(slot);
        string oldId = old.IsEmpty ? string.Empty : old.ItemId ?? string.Empty;
        int oldAmount = old.IsEmpty ? 0 : old.Amount;
        int oldPrefix = old.IsEmpty ? 0 : old.PrefixId;
        if (!string.IsNullOrEmpty(oldId))
        {
            var main = GetParent() as Main;
            if (main?.SpawnManager?.SpawnDroppedItem(oldId, oldAmount, ModelBounds.GetCenter(), oldPrefix) == null)
                return false;
        }
        SetMultiSlotStack(slot, new ItemStack(itemId, 1, prefixId));
        if (IsHatRackFurniture && slot < DisplayDollRules.HatRackItemCount)
            _hatRackNextSlot = (slot + 1) % DisplayDollRules.HatRackItemCount;
        RefreshDisplayVisual();
        NotifyHostDisplayContentChanged();
        appliedSlot = slot;
        return true;
    }

    /// <summary>Host drops every occupied slot (retrieve-all over network) and clears state.</summary>
    internal bool HostDropAllMultiSlotContent()
    {
        if (!IsMultiSlotDisplayFurniture || !HasMultiSlotDisplayContent) return false;
        var main = GetParent() as Main;
        if (main?.SpawnManager == null) return false;
        bool any = false;
        for (int slot = 0; slot < MultiSlotCount; slot++)
        {
            var stack = GetMultiSlotStack(slot);
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            if (main.SpawnManager.SpawnDroppedItem(stack.ItemId, stack.Amount,
                    ModelBounds.GetCenter(), stack.PrefixId) == null) continue;
            SetMultiSlotStack(slot, ItemStack.Empty);
            any = true;
        }
        if (any)
        {
            RefreshDisplayVisual();
            NotifyHostDisplayContentChanged();
        }
        return any;
    }

    private bool RetrieveAllMultiSlotContent(Player player)
    {
        if (!HasMultiSlotDisplayContent) return false;
        bool moved = false;
        for (int slot = 0; slot < MultiSlotCount; slot++)
        {
            var stack = GetMultiSlotStack(slot);
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            string id = stack.ItemId;
            int amount = stack.Amount;
            int prefix = stack.PrefixId;
            int leftover = player.Inventory.AddItem(id, amount, prefix);
            if (leftover < amount) moved = true;
            if (leftover <= 0) SetMultiSlotStack(slot, ItemStack.Empty);
            else stack.Amount = leftover;
        }
        if (moved)
        {
            RefreshDisplayVisual();
            NotifyHostDisplayContentChanged();
            SoundManager.PlayLegacyNamedCue("Grab");
        }
        return moved;
    }

    private void ReturnMultiSlotOverflow(Player player, string itemId, int amount, int prefixId)
    {
        var main = player.MainScene ?? GetParent() as Main;
        if (main?.SpawnManager?.SpawnDroppedItem(itemId, amount, ModelBounds.GetCenter(), prefixId) == null)
        {
            // Never lose the replaced item if drop spawning is unavailable (e.g. net client).
            player.Inventory.AddItem(itemId, amount, prefixId);
        }
    }

    // ── Visual overlay ───────────────────────────────────────────────

    internal void RefreshMultiSlotDisplayVisuals()
    {
        if (_multiSlotContentVisual != null && GodotObject.IsInstanceValid(_multiSlotContentVisual))
        {
            if (_multiSlotContentVisual.GetParent() == this) RemoveChild(_multiSlotContentVisual);
            _multiSlotContentVisual.QueueFree();
        }
        _multiSlotContentVisual = null;
        if (!IsInsideTree() || !IsMultiSlotDisplayFurniture || !HasMultiSlotDisplayContent) return;
        var root = new Node3D { Name = "MultiSlotContentVisual" };
        AddChild(root);
        _multiSlotContentVisual = root;
        float modelScale = Constants.BlockSize / 8f;
        var mesh = MeshFor(FurnitureId);
        Aabb bounds = mesh?.GetAabb() ?? new Aabb(new Vector3(-8f, 0f, -4f), new Vector3(16f, 28f, 8f));
        float height = Mathf.Max(0.6f, bounds.End.Y * modelScale);
        float frontZ = Mathf.Max(0f, bounds.End.Z * modelScale) + 0.04f;
        if (IsDisplayDollFurniture)
        {
            AddDollSlotVisual(root, 0, new Vector3(0f, height * 0.82f, frontZ), 0.55f);
            AddDollSlotVisual(root, 1, new Vector3(0f, height * 0.55f, frontZ), 0.62f);
            AddDollSlotVisual(root, 2, new Vector3(0f, height * 0.27f, frontZ), 0.55f);
            for (int i = 0; i < 5; i++)
            {
                int slot = 3 + i;
                float x = i < 3 ? (i - 1) * 0.22f : (i == 3 ? -0.16f : 0.16f);
                float y = i < 3 ? height * 0.5f : height * 0.35f;
                AddDollSlotVisual(root, slot, new Vector3(x, y, frontZ + 0.02f), 0.45f);
            }
            AddDollSlotVisual(root, 8, new Vector3(0f, height * 0.08f, frontZ + 0.04f), 0.45f);
            AddDollSlotVisual(root, DisplayDollRules.DollMiscSlot,
                new Vector3(0.28f, height * 0.52f, frontZ + 0.06f), 0.62f);
            // Simplified public pose preview: lower Sitting, lift Jumping, face Walking,
            // sweep the Use1..5 item-swing poses. Full vanilla player-renderer poses remain
            // an art deviation.
            int pose = DisplayDollPose;
            root.Position = new Vector3(0f, pose switch
            {
                1 => -height * 0.28f,
                2 => height * 0.12f,
                _ => 0f,
            }, 0f);
            root.Rotation = pose switch
            {
                2 => new Vector3(0.08f, 0f, 0f),
                3 => new Vector3(0f, 0.35f, 0f),
                >= 4 and <= 8 => new Vector3(0f, (pose - 4) * 0.14f, 0f),
                _ => Vector3.Zero,
            };
        }
        else
        {
            AddDollSlotVisual(root, 0, new Vector3(-0.28f, height * 0.70f, frontZ), 0.6f);
            AddDollSlotVisual(root, 1, new Vector3(0.28f, height * 0.70f, frontZ), 0.6f);
        }
    }

    private void AddDollSlotVisual(Node3D root, int slot, Vector3 position, float scale)
    {
        var stack = GetMultiSlotStack(slot);
        if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) return;
        var visual = DropVisual.Create(stack.ItemId);
        visual.Name = "Slot" + slot;
        visual.Scale *= scale;
        Aabb meshBounds = visual.Mesh?.GetAabb() ?? new Aabb();
        visual.Position = position + Vector3.Down * (meshBounds.Position.Y * visual.Scale.Y);
        ApplyMultiSlotDye(visual, MultiSlotDyeForVisualSlot(slot));
        root.AddChild(visual);
    }

    private string? MultiSlotDyeForVisualSlot(int slot)
    {
        if (IsDisplayDollFurniture)
        {
            if (slot >= 0 && slot < DisplayDollRules.DollEquipCount)
                return GetMultiSlotStack(DisplayDollRules.DollDyeOffset + slot).ItemId;
            if (slot == DisplayDollRules.DollMiscSlot)
                return GetMultiSlotStack(DisplayDollRules.DollDyeOffset + DisplayDollRules.DollEquipCount - 1).ItemId;
            return null;
        }
        if (IsHatRackFurniture && slot >= 0 && slot < DisplayDollRules.HatRackItemCount)
            return GetMultiSlotStack(DisplayDollRules.HatRackDyeOffset + slot).ItemId;
        return null;
    }

    private static void ApplyMultiSlotDye(MeshInstance3D visual, string? dyeItemId)
    {
        if (string.IsNullOrEmpty(dyeItemId) || !PlayerAppearance.TryGetDyeColor(dyeItemId, out Color color))
            return;
        if (visual.Mesh is not ArrayMesh mesh) return;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            if (mesh.SurfaceGetMaterial(i) is not StandardMaterial3D baseMat) continue;
            var tinted = (StandardMaterial3D)baseMat.Duplicate();
            tinted.AlbedoColor = new Color(color.R, color.G, color.B, baseMat.AlbedoColor.A);
            visual.SetSurfaceOverrideMaterial(i, tinted);
        }
    }

    public bool MultiSlotVisualIsDyedForTest(int slot)
    {
        var node = _multiSlotContentVisual?.GetNodeOrNull<MeshInstance3D>("Slot" + slot);
        if (node?.Mesh is not ArrayMesh mesh) return false;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            if (node.GetSurfaceOverrideMaterial(i) is StandardMaterial3D) return true;
        return false;
    }

    public Color MultiSlotVisualDyeColorForTest(int slot)
    {
        var node = _multiSlotContentVisual?.GetNodeOrNull<MeshInstance3D>("Slot" + slot);
        if (node?.Mesh is ArrayMesh mesh)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (node.GetSurfaceOverrideMaterial(i) is StandardMaterial3D mat)
                    return mat.AlbedoColor;
        return Colors.White;
    }
}
