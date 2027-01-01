using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 shared personal storage:
/// - Piggy Bank (container -2, opened by placed Piggy Bank or Projectile 525 Money Trough)
/// - Safe (container -3, placed Safe furniture)
/// - Defender's Forge (container -4, placed Defender's Forge furniture)
/// - Void Vault (container -5, placed Void Vault furniture)
/// Each bank is 40 slots stored on the player character (not in world chest data).
/// </summary>
public partial class Player
{
    public const int BankSlotCount = PlacedChest.SlotCount;

    public ItemStack[] PiggyBankItems { get; } = CreateEmptyBankSlots();
    public ItemStack[] SafeItems { get; } = CreateEmptyBankSlots();
    public ItemStack[] DefendersForgeItems { get; } = CreateEmptyBankSlots();
    public ItemStack[] VoidVaultItems { get; } = CreateEmptyBankSlots();

    private static ItemStack[] CreateEmptyBankSlots()
    {
        var slots = new ItemStack[BankSlotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = ItemStack.Empty;
        return slots;
    }

    public ItemStack[]? GetBankSlots(int containerIndex) => containerIndex switch
    {
        PlacedChest.PiggyBankContainerIndex => PiggyBankItems,
        PlacedChest.SafeContainerIndex => SafeItems,
        PlacedChest.DefendersForgeContainerIndex => DefendersForgeItems,
        PlacedChest.VoidVaultContainerIndex => VoidVaultItems,
        _ => null,
    };

    public void ClearSharedBanksForTest()
    {
        ClearBankSlots(PiggyBankItems);
        ClearBankSlots(SafeItems);
        ClearBankSlots(DefendersForgeItems);
        ClearBankSlots(VoidVaultItems);
    }

    public void SetBankSlotForTest(int containerIndex, int slot, string itemId, int amount, int prefixId = 0)
    {
        var slots = GetBankSlots(containerIndex);
        if (slots == null || slot < 0 || slot >= slots.Length) return;
        slots[slot] = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);
    }

    public int CountBankItemForTest(int containerIndex, string itemId)
    {
        var slots = GetBankSlots(containerIndex);
        if (slots == null) return 0;
        int total = 0;
        foreach (var s in slots)
            if (!s.IsEmpty && s.ItemId == itemId) total += s.Amount;
        return total;
    }

    /// <summary>Round-trip all four shared banks through the .plr JSON save format.</summary>
    public bool VerifySharedBanksSaveRoundTripForTest(string playerName)
    {
        int[] bankIndexes =
        [
            PlacedChest.PiggyBankContainerIndex,
            PlacedChest.SafeContainerIndex,
            PlacedChest.DefendersForgeContainerIndex,
            PlacedChest.VoidVaultContainerIndex,
        ];
        var expected = new List<(string Id, int Amount, int Prefix)>[bankIndexes.Length];
        for (int b = 0; b < bankIndexes.Length; b++)
        {
            expected[b] = [];
            var slots = GetBankSlots(bankIndexes[b])!;
            foreach (var s in slots)
                expected[b].Add(s.IsEmpty ? (string.Empty, 0, 0) : (s.ItemId ?? string.Empty, s.Amount, s.PrefixId));
        }

        var file = new PlrFile();
        try
        {
            file.Save(playerName, this);
            ClearSharedBanksForTest();
            file.Load(playerName, this);
            for (int b = 0; b < bankIndexes.Length; b++)
            {
                var slots = GetBankSlots(bankIndexes[b])!;
                if (slots.Length != expected[b].Count) return false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots[i];
                    string id = s.IsEmpty ? string.Empty : s.ItemId ?? string.Empty;
                    int amount = s.IsEmpty ? 0 : s.Amount;
                    int prefix = s.IsEmpty ? 0 : s.PrefixId;
                    if (id != expected[b][i].Id || amount != expected[b][i].Amount || prefix != expected[b][i].Prefix)
                        return false;
                }
            }
            return true;
        }
        finally
        {
            PlrFile.DeletePlayer(playerName);
        }
    }

    private static void ClearBankSlots(ItemStack[] slots)
    {
        for (int i = 0; i < slots.Length; i++) slots[i] = ItemStack.Empty;
    }

    /// <summary>Vanilla Item 3213 use: launch Projectile 525 with shootSpeed 4 px/tick and useSound Item59.</summary>
    public bool UseMoneyTrough()
    {
        if (SpecialEquip == null || _main == null || _camera3D == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        SpecialEquip.SpawnMoneyTrough(forward);
        PlayItemUseOrSound("MoneyTrough", "Item_59", useVolumeDb: -3f);
        return true;
    }

    /// <summary>Right-click interaction with the active Money Trough projectile (vanilla TryInteractingWithMoneyTrough).</summary>
    private bool TryToggleMoneyTroughAt(Vector3 from, Vector3 direction, float reach)
    {
        if (SpecialEquip == null || _mainGameUi == null || _main == null) return false;
        if (!SpecialEquip.MoneyTroughVisible) return false;
        Vector3 center = SpecialEquip.MoneyTroughWorldCenter;
        if (GlobalPosition.DistanceTo(center) > TalkRange) return false;
        // Projectile 525 hitbox is 30x24 px; half-width 15 px = 0.469 world units.
        if (!RayIntersectsSphere(from, direction, center, 15f * SpecialEquipmentController.MoneyTroughPxWorld, out float hitDistance) ||
            hitDistance > reach + 0.2f)
            return false;
        return TogglePlayerBank(PlacedChest.PiggyBankContainerIndex, SpecialEquip.MoneyTroughSpriteNode);
    }

    private static bool RayIntersectsSphere(Vector3 origin, Vector3 direction, Vector3 center, float radius, out float distance)
    {
        distance = 0f;
        Vector3 oc = origin - center;
        float b = oc.Dot(direction);
        float c = oc.Dot(oc) - radius * radius;
        float discriminant = b * b - c;
        if (discriminant < 0f) return false;
        float sqrt = Mathf.Sqrt(discriminant);
        float t = -b - sqrt;
        if (t < 0f) t = -b + sqrt;
        if (t < 0f) return false;
        distance = t;
        return true;
    }

    /// <summary>Open or close one of the player's shared banks via the vanilla chest UI layout.</summary>
    public bool TogglePlayerBank(int containerIndex, Node3D? anchor)
    {
        if (_mainGameUi == null) return false;
        if (_mainGameUi.PlayerInventoryOpen && _mainGameUi.OpenBankContainerIndex == containerIndex)
        {
            _mainGameUi.SetPlayerInventoryOpen(false);
            if (anchor != null && GodotObject.IsInstanceValid(anchor))
                SoundManager.PlayLegacyNamedCue("Item_59", anchor.GlobalPosition);
            return true;
        }
        if (!_mainGameUi.OpenBankAt(containerIndex, anchor)) return false;
        if (anchor != null && GodotObject.IsInstanceValid(anchor))
            SoundManager.PlayLegacyNamedCue("Item_59", anchor.GlobalPosition);
        return true;
    }
}
