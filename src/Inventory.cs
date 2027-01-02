using System;
using System.Linq;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Player inventory — 50 main slots (5 rows × 10 columns), plus dedicated
/// coin and ammo slots. The top row (indices 0–9) is the hotbar.
/// </summary>
public class Inventory
{
    // ── Grid constants (used by InventoryUI) ──────────────────────────

    public const int Rows = 5;
    public const int Columns = 10;
    public const int HotbarSize = Columns; // 10
    public const int MainSlots = Rows * Columns; // 50

    // ── Slot arrays ───────────────────────────────────────────────────

    /// <summary>Main inventory slots (0–9 = hotbar, 10–49 = storage).</summary>
    public ItemStack[] Main { get; }

    /// <summary>Coin slots: 0=Copper, 1=Silver, 2=Gold, 3=Platinum.</summary>
    public ItemStack[] Coins { get; }

    /// <summary>Ammo slots (4 dedicated).</summary>
    public ItemStack[] Ammo { get; }

    // Keep mouse-held stacks in the save model. Closing a full bag or saving mid-drag
    // must never silently erase the item.
    public ItemStack Held { get; set; } = ItemStack.Empty;
    public ItemStack Trash { get; set; } = ItemStack.Empty;

    public void StowHeld()
    {
        if (Held.IsEmpty) return;
        int left = AddItem(Held.ItemId!, Held.Amount, Held.PrefixId);
        Held = left > 0 ? new ItemStack(Held.ItemId!, left, Held.PrefixId) : ItemStack.Empty;
    }

    public bool CanAdd(string itemId, int amount = 1, int prefixId = 0)
    {
        if (!ItemRegistry.Exists(itemId) || amount <= 0) return false;
        if (CoinCopperValue(itemId) > 0) return true;
        int limit = ItemRegistry.Get(itemId).MaxStack;
        foreach (var slot in Main)
        {
            if (slot.IsEmpty) amount -= limit;
            else if (slot.ItemId == itemId && slot.PrefixId == prefixId)
                amount -= Math.Max(0, limit - slot.Amount);
            if (amount <= 0) return true;
        }
        return false;
    }

    // ── Hotbar selection ──────────────────────────────────────────────

    /// <summary>Currently selected hotbar slot (0–9).</summary>
    public int SelectedIndex { get; set; }

    /// <summary>
    /// Temporary Auto-Select override slot (vanilla Shift <c>SmartSelectLookup</c>).
    /// When >= 0, <see cref="SelectedItem"/> resolves to <c>Main[AutoSelectSlot]</c>
    /// while <see cref="SelectedIndex"/> remains the player's hotbar slot (0–9).
    /// </summary>
    public int AutoSelectSlot { get; set; } = -1;

    /// <summary>Active slot index including Auto-Select override.</summary>
    public int EffectiveSelectedIndex =>
        AutoSelectSlot >= 0 && AutoSelectSlot < MainSlots ? AutoSelectSlot : SelectedIndex;

    /// <summary>Get the currently selected item stack (respects Auto-Select override).</summary>
    public ItemStack? SelectedItem =>
        AutoSelectSlot >= 0 && AutoSelectSlot < MainSlots
            ? Main[AutoSelectSlot]
            : (SelectedIndex >= 0 && SelectedIndex < HotbarSize ? Main[SelectedIndex] : null);

    // ── State ─────────────────────────────────────────────────────────

    /// <summary>Whether every main slot is occupied.</summary>
    public bool IsFull => Main.All(s => !s.IsEmpty);

    // ── Constructor ───────────────────────────────────────────────────

    public Inventory()
    {
        Main = new ItemStack[MainSlots];
        Coins = new ItemStack[4];
        Ammo = new ItemStack[4];

        for (int i = 0; i < MainSlots; i++) Main[i] = ItemStack.Empty;
        for (int i = 0; i < 4; i++) { Coins[i] = ItemStack.Empty; Ammo[i] = ItemStack.Empty; }
    }

    // ── Operations ────────────────────────────────────────────────────

    /// <summary>
    /// Add items to the inventory. Tries to merge into existing stacks first,
    /// then fills empty slots. Returns the number of items that couldn't fit.
    /// </summary>
    public int AddItem(string itemId, int amount, int prefixId = 0, bool isFavorite = false)
    {
        if (amount <= 0) return 0;
        if (!ItemRegistry.Exists(itemId)) return amount;
        int remaining = AddItemCore(itemId, amount, prefixId, isFavorite);
        if (remaining < amount)
            Terraria3D.achievements.VanillaAchievementTriggers.NotifyItemAcquired(itemId);
        return remaining;
    }

    private int AddItemCore(string itemId, int amount, int prefixId, bool isFavorite)
    {
        // Route currency coins directly into the 4 dedicated Coins slots with vanilla auto-upgrade!
        int coinVal = CoinCopperValue(itemId);
        if (coinVal > 0)
        {
            SetTotalCopperValue(GetTotalCopperValue() + (long)coinVal * amount);
            return 0;
        }

        int remaining = amount;

        // 1. Try merging into existing stacks of the same type (and same modifier)
        foreach (var stack in Main)
        {
            if (!stack.IsEmpty && stack.ItemId == itemId && stack.PrefixId == prefixId)
            {
                int capacity = stack.MaxStack - stack.Amount;
                int add = Math.Min(capacity, remaining);
                stack.Amount += add;
                if (isFavorite) stack.IsFavorite = true;
                remaining -= add;
                if (remaining <= 0) return 0;
            }
        }

        // 2. Fill empty slots
        foreach (var stack in Main)
        {
            if (stack.IsEmpty)
            {
                int maxStack = ItemRegistry.Get(itemId).MaxStack;
                int add = Math.Min(maxStack, remaining);
                stack.ItemId = itemId;
                stack.Amount = add;
                stack.PrefixId = prefixId;
                stack.IsFavorite = isFavorite;
                remaining -= add;
                if (remaining <= 0) return 0;
            }
        }

        return remaining;
    }

    /// <summary>Remove items from a specific slot.</summary>
    public void RemoveItem(int slotIndex, int amount)
    {
        if (amount <= 0 || slotIndex < 0 || slotIndex >= MainSlots) return;
        var stack = Main[slotIndex];
        if (stack.IsEmpty) return;

        stack.Amount -= amount;
        if (stack.Amount <= 0)
            stack.Clear();
    }

    /// <summary>Swap or merge the contents of two main inventory slots.</summary>
    public void SwapSlots(int from, int to)
    {
        if (from == to || from < 0 || from >= MainSlots || to < 0 || to >= MainSlots) return;

        var a = Main[from];
        var b = Main[to];

        // If stacks can merge, merge instead of swapping
        if (!a.IsEmpty && !b.IsEmpty && a.ItemId == b.ItemId && a.PrefixId == b.PrefixId && b.Amount < b.MaxStack)
        {
            b.Merge(a);
            return;
        }

        // Otherwise, swap
        (Main[from], Main[to]) = (b, a);
    }

    /// <summary>Check if the inventory contains at least <paramref name="amount"/> of an item.</summary>
    public bool HasItem(string itemId, int amount = 1)
    {
        int found = 0;
        foreach (var stack in Main)
        {
            if (!stack.IsEmpty && stack.ItemId == itemId)
                found += stack.Amount;
        }
        return found >= amount;
    }

    /// <summary>Count total items of a given type across all main slots.</summary>
    public int CountItem(string itemId)
    {
        int total = 0;
        foreach (var stack in Main)
        {
            if (!stack.IsEmpty && stack.ItemId == itemId)
                total += stack.Amount;
        }
        return total;
    }

    /// <summary>Consume <paramref name="amount"/> of <paramref name="itemId"/> across main slots.</summary>
    public bool ConsumeItem(string itemId, int amount)
    {
        if (amount <= 0) return true;
        if (CountItem(itemId) < amount) return false;

        int remaining = amount;
        for (int i = 0; i < Main.Length && remaining > 0; i++)
        {
            if (Main[i].IsEmpty || Main[i].ItemId != itemId) continue;
            int take = System.Math.Min(remaining, Main[i].Amount);
            RemoveItem(i, take);
            remaining -= take;
        }
        return true;
    }

    public static int CoinCopperValue(string? itemId) => itemId switch
    {
        "CopperCoin" => 1,
        "SilverCoin" => 100,
        "GoldCoin" => 10_000,
        "PlatinumCoin" => 1_000_000,
        _ => 0,
    };

    public long GetTotalCopperValue()
    {
        long total = 0;
        foreach (var s in Coins)
            if (!s.IsEmpty) total += (long)CoinCopperValue(s.ItemId) * s.Amount;
        foreach (var s in Main)
            if (!s.IsEmpty) total += (long)CoinCopperValue(s.ItemId) * s.Amount;
        return total;
    }

    public void SetTotalCopperValue(long totalCopper)
    {
        // Clear any stray coins from Main so Coins[] is the single canonical purse
        for (int i = 0; i < Main.Length; i++)
            if (!Main[i].IsEmpty && CoinCopperValue(Main[i].ItemId) > 0)
                Main[i] = ItemStack.Empty;

        long rem = Math.Max(0, totalCopper);
        int plat = (int)(rem / 1_000_000); rem %= 1_000_000;
        int gold = (int)(rem / 10_000); rem %= 10_000;
        int silv = (int)(rem / 100); rem %= 100;
        int copp = (int)rem;

        Coins[0] = copp > 0 ? new ItemStack("CopperCoin", copp) : ItemStack.Empty;
        Coins[1] = silv > 0 ? new ItemStack("SilverCoin", silv) : ItemStack.Empty;
        Coins[2] = gold > 0 ? new ItemStack("GoldCoin", gold) : ItemStack.Empty;
        Coins[3] = plat > 0 ? new ItemStack("PlatinumCoin", plat) : ItemStack.Empty;
    }

    public bool SpendCopperValue(long copperCost)
    {
        long total = GetTotalCopperValue();
        if (copperCost < 0 || total < copperCost) return false;
        SetTotalCopperValue(total - copperCost);
        return true;
    }

    /// <summary>Vanilla Terraria Sort Inventory: merges stacks and sorts storage slots (10..49) by category &amp; ID.</summary>
    public void SortStorage()
    {
        var merged = new System.Collections.Generic.List<ItemStack>();
        for (int i = HotbarSize; i < MainSlots; i++)
        {
            var s = Main[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId)) continue;
            string itemId = s.ItemId!;
            int prefixId = s.PrefixId;
            int remaining = s.Amount;
            int maxStack = ItemRegistry.Get(itemId).MaxStack;
            // Vanilla Item.CanStack requires identical type and prefix; never merge or
            // strip modifiers while compacting storage.
            foreach (var existing in merged)
            {
                if (existing.ItemId == itemId && existing.PrefixId == prefixId && existing.Amount < maxStack)
                {
                    int add = Math.Min(remaining, maxStack - existing.Amount);
                    existing.Amount += add;
                    remaining -= add;
                    if (remaining <= 0) break;
                }
            }
            if (remaining > 0)
                merged.Add(new ItemStack(itemId, remaining, prefixId));
        }

        merged.Sort((a, b) =>
        {
            var ca = ItemRegistry.Get(a.ItemId!).Category;
            var cb = ItemRegistry.Get(b.ItemId!).Category;
            int cmp = ca.CompareTo(cb);
            if (cmp != 0) return cmp;
            cmp = string.Compare(a.ItemId, b.ItemId, StringComparison.Ordinal);
            return cmp != 0 ? cmp : a.PrefixId.CompareTo(b.PrefixId);
        });

        for (int i = HotbarSize; i < MainSlots; i++)
        {
            int idx = i - HotbarSize;
            Main[i] = idx < merged.Count ? merged[idx] : ItemStack.Empty;
        }
    }
}
