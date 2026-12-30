using System;

namespace Terraria3D.items;

/// <summary>
/// Represents a stack of items occupying a single inventory or equipment slot.
/// An empty slot has <c>ItemId = null</c> or <c>Amount = 0</c>.
/// </summary>
public class ItemStack
{
    /// <summary>Item type identifier (matches <see cref="ItemRegistry"/> key). Null/empty = empty slot.</summary>
    public string? ItemId { get; set; }

    /// <summary>Number of items in this stack.</summary>
    public int Amount { get; set; }

    /// <summary>Optional Terraria modifier/prefix ID (0 = none; see <see cref="ItemPrefix"/>).</summary>
    public int PrefixId { get; set; }

    /// <summary>Vanilla Item.favorited: blocks display quick-try placement, quick stack/sell etc.</summary>
    public bool IsFavorite { get; set; }

    /// <summary>Vanilla Item.newAndShiny: Inventory_Back15 highlight until clicked/inventory closes.</summary>
    public bool NewAndShiny { get; set; }

    /// <summary>Whether this slot is empty.</summary>
    public bool IsEmpty => string.IsNullOrEmpty(ItemId) || Amount <= 0;

    /// <summary>The item type metadata, or null if empty.</summary>
    public ItemType? Type => !IsEmpty && ItemRegistry.Exists(ItemId!)
        ? ItemRegistry.Get(ItemId!)
        : null;

    /// <summary>Maximum stack size for the current item type.</summary>
    public int MaxStack => Type?.MaxStack ?? 0;

    /// <summary>A shared empty stack instance.</summary>
    public static ItemStack Empty => new() { ItemId = null, Amount = 0 };

    /// <summary>Create a new item stack.</summary>
    public ItemStack() { }

    /// <summary>Create a new item stack with the given type and amount.</summary>
    public ItemStack(string itemId, int amount = 1, int prefixId = 0, bool isFavorite = false)
    {
        ItemId = itemId;
        Amount = amount;
        PrefixId = prefixId;
        IsFavorite = isFavorite;
    }

    /// <summary>
    /// Whether <paramref name="other"/> can be merged into this stack
    /// (same item type and combined total within max stack size).
    /// </summary>
    public bool CanMerge(ItemStack other)
    {
        if (IsEmpty || other.IsEmpty) return false;
        if (ItemId != other.ItemId || PrefixId != other.PrefixId) return false;
        return Amount + other.Amount <= MaxStack;
    }

    /// <summary>
    /// Merge <paramref name="other"/> into this stack. The other stack
    /// will be emptied or reduced. Call <see cref="CanMerge"/> first.
    /// </summary>
    public void Merge(ItemStack other)
    {
        int capacity = MaxStack - Amount;
        int transfer = Math.Min(capacity, other.Amount);
        Amount += transfer;
        other.Amount -= transfer;
        if (other.Amount <= 0)
        {
            other.ItemId = null;
            other.Amount = 0;
            other.PrefixId = 0;
            other.IsFavorite = false;
        }
    }

    /// <summary>
    /// Split <paramref name="count"/> items from this stack into a new stack.
    /// Returns null if the stack doesn't have enough items.
    /// </summary>
    public ItemStack? Split(int count)
    {
        if (count <= 0 || count > Amount) return null;
        Amount -= count;
        var split = new ItemStack(ItemId!, count, PrefixId, IsFavorite) { NewAndShiny = NewAndShiny };
        if (Amount <= 0)
        {
            ItemId = null;
            Amount = 0;
            PrefixId = 0;
            IsFavorite = false;
        }
        return split;
    }

    /// <summary>Make this slot empty.</summary>
    public void Clear()
    {
        ItemId = null;
        Amount = 0;
        PrefixId = 0;
        IsFavorite = false;
        NewAndShiny = false;
    }
}
