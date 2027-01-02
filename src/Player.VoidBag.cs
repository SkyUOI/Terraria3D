using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Void Bag (Item 4131) / Closed Void Bag (Item 5325):
/// - Use launches Projectile 734 Void Lens (useTime/useAnimation 28, shootSpeed 4,
///   SoundID.Item130); item is not consumed.
/// - Right-click toggles 4131 &lt;-&gt; 5325 (open vs closed state).
/// - Right-clicking the active Void Lens within TalkRange opens/closes the Void Vault
///   personal bank container (-5) using the shared ChestUI; expiry/replacement/range
///   loss closes it and plays Item_130.
/// - While an open Void Bag (4131) is in inventory, items that do not fit in the
///   main inventory overflow into the 40-slot Void Vault, excluding quest items and
///   DD2EnergyCrystal (3822 equivalent in this project).
/// </summary>
public partial class Player
{
    public const int VoidBagUseTimeTicks = 28;
    public bool VoidLensChestOpen { get; private set; }
    public int VoidBagUsesForTest { get; private set; }
    public int VoidBagTogglesForTest { get; private set; }

    public bool IsVoidBagOpenInInventory => Inventory.HasItem("VoidLens", 1);

    public bool UseVoidBag()
    {
        if (SpecialEquip == null || _main == null || _camera3D == null) return false;
        string itemId = Inventory.SelectedItem?.ItemId is "ClosedVoidBag" or "VoidLens"
            ? Inventory.SelectedItem!.ItemId! : "VoidLens";
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        SpecialEquip.SpawnVoidLens(forward);
        PlayItemUseOrSound(itemId, "Item_130");
        _useCooldown = Mathf.Max(_useCooldown, VoidBagUseTimeTicks / 60f);
        _swingDuration = VoidBagUseTimeTicks / 60f;
        _swingTimer = _swingDuration;
        VoidBagUsesForTest++;
        return true;
    }

    public bool TryToggleVoidBagSelected()
    {
        var stack = Inventory.SelectedItem;
        if (stack == null || stack.IsEmpty) return false;
        string next = stack.ItemId switch
        {
            "ClosedVoidBag" => "VoidLens",
            "VoidLens" => "ClosedVoidBag",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(next)) return false;
        stack.ItemId = next;
        VoidBagTogglesForTest++;
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return true;
    }

    private bool TryToggleVoidLensAt(Vector3 from, Vector3 direction, float reach)
    {
        if (SpecialEquip == null || _mainGameUi == null || _main == null) return false;
        if (!SpecialEquip.VoidLensVisible) return false;
        Vector3 center = SpecialEquip.VoidLensWorldCenter;
        if (GlobalPosition.DistanceTo(center) > TalkRange) return false;
        if (!RayIntersectsSphere(from, direction, center, 15f * 0.03125f, out float hitDistance) ||
            hitDistance > reach + 0.2f)
            return false;
        return ToggleVoidLensVault();
    }

    public bool ToggleVoidLensVault()
    {
        if (_mainGameUi == null || SpecialEquip == null) return false;
        if (_mainGameUi.PlayerInventoryOpen && _mainGameUi.OpenBankContainerIndex == PlacedChest.VoidVaultContainerIndex)
        {
            bool wasLensVault = VoidLensChestOpen;
            _mainGameUi.SetPlayerInventoryOpen(false);
            VoidLensChestOpen = false;
            if (wasLensVault)
                SoundManager.PlayLegacyNamedCue("Item_130", SpecialEquip.VoidLensWorldCenter);
            return true;
        }
        if (!SpecialEquip.VoidLensVisible) return false;
        if (!_mainGameUi.OpenBankAt(PlacedChest.VoidVaultContainerIndex, SpecialEquip.VoidLensSpriteNode))
            return false;
        VoidLensChestOpen = true;
        SoundManager.PlayLegacyNamedCue("Item_130", SpecialEquip.VoidLensWorldCenter);
        return true;
    }

    public void OnVoidLensReplaced()
    {
        if (!VoidLensChestOpen) return;
        _mainGameUi?.SetPlayerInventoryOpen(false);
        VoidLensChestOpen = false;
        SoundManager.PlayLegacyNamedCue("Item_130");
    }

    internal void UpdateVoidLensVaultTracking(Node3D? anchor, bool lensVisible)
    {
        if (!VoidLensChestOpen) return;
        if (_mainGameUi == null || !_mainGameUi.PlayerInventoryOpen ||
            _mainGameUi.OpenBankContainerIndex != PlacedChest.VoidVaultContainerIndex)
        {
            VoidLensChestOpen = false;
            return;
        }
        bool valid = lensVisible && anchor != null && GodotObject.IsInstanceValid(anchor) &&
            GlobalPosition.DistanceTo(anchor.GlobalPosition) <= TalkRange;
        if (valid) return;
        _mainGameUi.SetPlayerInventoryOpen(false);
        VoidLensChestOpen = false;
        SoundManager.PlayLegacyNamedCue("Item_130");
    }

    public bool CanVoidVaultAccept(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && itemId != "DD2EnergyCrystal" &&
        ItemRegistry.Exists(itemId!);

    public bool VoidVaultCanAcceptItem(string itemId) => VoidVaultCanAcceptItem(itemId, 0);

    public bool VoidVaultCanAcceptItem(string itemId, int prefixId)
    {
        if (!CanVoidVaultAccept(itemId)) return false;
        int maxStack = ItemRegistry.Get(itemId).MaxStack;
        if (maxStack <= 0) return false;
        foreach (var slot in VoidVaultItems)
        {
            if (slot.IsEmpty) return true;
            if (slot.ItemId == itemId && slot.PrefixId == prefixId && slot.Amount < maxStack)
                return true;
        }
        return false;
    }

    public int AddItemToVoidVault(string itemId, int amount) => AddItemToVoidVault(itemId, amount, 0);

    public int AddItemToVoidVault(string itemId, int amount, int prefixId)
    {
        if (amount <= 0) return 0;
        if (!CanVoidVaultAccept(itemId)) return amount;
        int maxStack = ItemRegistry.Get(itemId).MaxStack;
        if (maxStack <= 0) return amount;
        int remaining = amount;
        foreach (var stack in VoidVaultItems)
        {
            if (stack.IsEmpty || stack.ItemId != itemId || stack.PrefixId != prefixId) continue;
            int add = Math.Min(Math.Max(0, maxStack - stack.Amount), remaining);
            stack.Amount += add;
            remaining -= add;
            if (remaining <= 0) return 0;
        }
        foreach (var stack in VoidVaultItems)
        {
            if (!stack.IsEmpty) continue;
            int add = Math.Min(maxStack, remaining);
            stack.ItemId = itemId;
            stack.Amount = add;
            stack.PrefixId = prefixId;
            stack.IsFavorite = false;
            remaining -= add;
            if (remaining <= 0) return 0;
        }
        return remaining;
    }

    public int CountItemInInventoryOrOpenVoidBag(string itemId)
    {
        int count = Inventory.CountItem(itemId);
        if (!IsVoidBagOpenInInventory) return count;
        foreach (var stack in VoidVaultItems)
            if (!stack.IsEmpty && stack.ItemId == itemId) count += stack.Amount;
        return count;
    }

    public bool HasItemInInventoryOrOpenVoidBag(string itemId, int amount = 1) =>
        CountItemInInventoryOrOpenVoidBag(itemId) >= amount;
}
