using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Player.DropItems / DropCoins death penalty rules
/// (Player.cs:45388-45491, KillMe Player.cs:32130-32221).
/// </summary>
public static class PlayerDeathDropRules
{
    public static bool UsesGemsOnlyDrop(string? playerDifficulty)
    {
        string difficulty = (playerDifficulty ?? string.Empty).Trim();
        // Vanilla Player.difficulty 0 Softcore and 3 Creative pass gemsOnly: true.
        return string.IsNullOrEmpty(difficulty) ||
               difficulty.Equals("Classic", StringComparison.OrdinalIgnoreCase) ||
               difficulty.Equals("Softcore", StringComparison.OrdinalIgnoreCase) ||
               difficulty.Equals("Creative", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsLargeGem(string? itemId) => itemId is
        "LargeAmethyst" or "LargeTopaz" or "LargeSapphire" or "LargeEmerald" or
        "LargeRuby" or "LargeDiamond" or "LargeAmber";

    public static bool IsStarterTool(string? itemId) => itemId is
        "CopperShortsword" or "CopperPickaxe" or "CopperAxe";

    /// <summary>
    /// Vanilla DropCoins keeps stack/2 on Classic, stack/4 on Expert, and 0 on Master
    /// (where the entire stack is dropped). The remainder is spawned as world items.
    /// </summary>
    public static int CoinsKeptOnDeath(int stack, string? worldDifficulty)
    {
        if (stack <= 0) return 0;
        string difficulty = (worldDifficulty ?? string.Empty).Trim();
        if (difficulty.Equals("Master", StringComparison.OrdinalIgnoreCase)) return 0;
        if (difficulty.Equals("Expert", StringComparison.OrdinalIgnoreCase)) return stack / 4;
        return stack / 2;
    }

    public static int CoinsDroppedOnDeath(int stack, string? worldDifficulty) =>
        Math.Max(0, stack - CoinsKeptOnDeath(stack, worldDifficulty));
}

public partial class Player
{
    public long LastDeathCoinsOwned { get; private set; }
    public long LastDeathLostCoins { get; private set; }
    public int LastDeathDropCount { get; private set; }
    public bool LastDeathDroppedAllItems { get; private set; }

    /// <summary>Vanilla WorldGen stage death drop for inventory, coins/ammo and loadouts.</summary>
    private void DropDeathItems(bool gemsOnly)
    {
        // Vanilla Player.KillMe: ChatHelper.BroadcastChatMessage(deathText, new Color(225, 25, 25)).
        // OnPlayerDeath calls this once before restoring life, so broadcast here without
        // touching the locked Player.cs death flow.
        PlayerDeathResolution death = ResolvePlayerDeathMessage();
        var deathNetwork = _main?.Network;
        if (deathNetwork is { SessionActive: true })
            deathNetwork.NotifyLocalPlayerDeath(false, DeathsPve, DeathsPvp, death.Key, death.Text);
        else if (!string.IsNullOrWhiteSpace(death.Text))
            VanillaChat.SayPlayerDeathText(_main, death.Text);
        QueueBedSpawnAfterDeath();
        LastDeathDroppedAllItems = !gemsOnly;
        LastDeathDropCount = 0;
        // Vanilla Player.DropItems: trashItem.TurnToAir() runs for every difficulty.
        Inventory.Trash = ItemStack.Empty;

        if (gemsOnly)
        {
            // Vanilla Softcore/Creative gemsOnly branch: inventory items of type
            // 1522..1527 or 3643 (our Large*Gem IDs) drop; everything else is kept.
            DropDeathMatchingStacks(Inventory.Main, PlayerDeathDropRules.IsLargeGem);
            DropDeathMatchingStacks(Inventory.Coins, PlayerDeathDropRules.IsLargeGem);
            DropDeathMatchingStacks(Inventory.Ammo, PlayerDeathDropRules.IsLargeGem);
            return;
        }

        // Vanilla Mediumcore/Hardcore branches iterate inventory[0..57]: main inventory,
        // coin slots and ammo slots all drop (except old starter Copper tools, which
        // TurnToAir). Equipment, vanity, dyes/accessory slots and all other loadouts
        // drop next, then inventory[0..2] are replaced with fresh Copper starter tools.
        DropDeathInventoryStacks(Inventory.Main, skipStarterTools: true);
        DropDeathInventoryStacks(Inventory.Coins, skipStarterTools: false);
        DropDeathInventoryStacks(Inventory.Ammo, skipStarterTools: false);
        DropDeathEquipment();

        Inventory.Main[0] = new ItemStack("CopperShortsword", 1, RollDeathStarterPrefix("CopperShortsword"));
        Inventory.Main[1] = new ItemStack("CopperPickaxe", 1, RollDeathStarterPrefix("CopperPickaxe"));
        Inventory.Main[2] = new ItemStack("CopperAxe", 1, RollDeathStarterPrefix("CopperAxe"));
    }

    private void DropDeathMatchingStacks(ItemStack[] slots, Func<string?, bool> predicate)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = slots[i];
            if (stack.IsEmpty || !predicate(stack.ItemId)) continue;
            DropDeathStack(stack);
        }
    }

    private void DropDeathInventoryStacks(ItemStack[] slots, bool skipStarterTools)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = slots[i];
            if (stack.IsEmpty) continue;
            string itemId = stack.ItemId!;
            int amount = stack.Amount;
            int prefixId = stack.PrefixId;
            stack.Clear();
            if (skipStarterTools && PlayerDeathDropRules.IsStarterTool(itemId)) continue;
            SpawnDeathDrop(itemId, amount, prefixId);
        }
    }

    private void DropDeathEquipment()
    {
        for (int i = 0; i < Loadouts.Length; i++)
        {
            var eq = Loadouts[i];
            if (eq == null) continue;
            DropDeathStack(eq.HeadArmor);
            eq.HeadArmor = ItemStack.Empty;
            DropDeathStack(eq.BodyArmor);
            eq.BodyArmor = ItemStack.Empty;
            DropDeathStack(eq.LegsArmor);
            eq.LegsArmor = ItemStack.Empty;
            for (int a = 0; a < eq.Accessories.Length; a++)
            {
                DropDeathStack(eq.Accessories[a]);
                eq.Accessories[a] = ItemStack.Empty;
            }
            for (int v = 0; v < eq.VanityArmor.Length; v++)
            {
                DropDeathStack(eq.VanityArmor[v]);
                eq.VanityArmor[v] = ItemStack.Empty;
            }
            for (int v = 0; v < eq.VanityAccessories.Length; v++)
            {
                DropDeathStack(eq.VanityAccessories[v]);
                eq.VanityAccessories[v] = ItemStack.Empty;
            }
            // Special equipment is shared by ChangeLoadout across sets; only the active
            // loadout's live stacks represent the five vanilla miscEquips slots.
            if (i == ActiveLoadout)
            {
                DropDeathStack(eq.Pet);
                DropDeathStack(eq.LightPet);
                DropDeathStack(eq.Minecart);
                DropDeathStack(eq.Mount);
                DropDeathStack(eq.Hook);
            }
            eq.Pet = ItemStack.Empty;
            eq.LightPet = ItemStack.Empty;
            eq.Minecart = ItemStack.Empty;
            eq.Mount = ItemStack.Empty;
            eq.Hook = ItemStack.Empty;
        }
        RefreshAppearance();
    }

    private void DropDeathStack(ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty) return;
        string itemId = stack.ItemId!;
        int amount = stack.Amount;
        int prefixId = stack.PrefixId;
        stack.Clear();
        SpawnDeathDrop(itemId, amount, prefixId);
    }

    private static int RollDeathStarterPrefix(string itemId)
    {
        if (!ItemRegistry.Exists(itemId)) return 0;
        var type = ItemRegistry.Get(itemId);
        return ItemPrefix.CanReforge(type) ? ItemPrefix.RollRandom(type.Category) : 0;
    }

    /// <summary>Vanilla Player.DropCoins (Player.cs:45388-45420).</summary>
    private long DropDeathCoins()
    {
        string worldDifficulty = _main?.WorldDifficulty ?? "Classic";
        long lostCopper = 0;
        lostCopper += DropDeathCoinsFrom(Inventory.Main, worldDifficulty);
        lostCopper += DropDeathCoinsFrom(Inventory.Coins, worldDifficulty);
        lostCopper += DropDeathCoinsFrom(Inventory.Ammo, worldDifficulty);
        return lostCopper;
    }

    private long DropDeathCoinsFrom(ItemStack[] slots, string worldDifficulty)
    {
        long lostCopper = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = slots[i];
            if (stack.IsEmpty) continue;
            int copperValue = Inventory.CoinCopperValue(stack.ItemId);
            if (copperValue <= 0) continue;
            int drop = PlayerDeathDropRules.CoinsDroppedOnDeath(stack.Amount, worldDifficulty);
            int keep = stack.Amount - drop;
            string itemId = stack.ItemId!;
            if (drop > 0)
            {
                SpawnDeathDrop(itemId, drop, 0);
                lostCopper += (long)copperValue * drop;
            }
            if (keep <= 0) stack.Clear();
            else stack.Amount = keep;
        }
        return lostCopper;
    }

    private void SpawnDeathDrop(string itemId, int amount, int prefixId)
    {
        if (amount <= 0 || string.IsNullOrEmpty(itemId)) return;
        if (_main?.Network?.IsClient == true) return;
        var spawn = _main?.SpawnManager;
        if (spawn == null) return;
        Vector3 dropPos = GlobalPosition + Vector3.Up * 0.5f;
        if (spawn.SpawnDroppedItem(itemId, amount, dropPos, prefixId) != null)
            LastDeathDropCount++;
    }

    // ── Test helpers ─────────────────────────────────────────────────

    public void SetPlayerDifficultyForTest(string difficulty)
    {
        if (Profile != null) Profile.Difficulty = difficulty ?? "Classic";
    }

    public string GetPlayerDifficultyForTest() => Profile?.Difficulty ?? "Classic";

    public void GiveItemWithPrefixForTest(string itemId, int amount, int prefixId) =>
        Inventory.AddItem(itemId, amount, prefixId);

    public void SetMainSlotForTest(int slot, string itemId, int amount, int prefixId)
    {
        if (slot < 0 || slot >= Inventory.Main.Length) return;
        Inventory.Main[slot] = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);
    }

    public void SetAmmoSlotForTest(int slot, string itemId, int amount, int prefixId)
    {
        if (slot < 0 || slot >= Inventory.Ammo.Length) return;
        Inventory.Ammo[slot] = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);
    }

    public void SetTrashForTest(string itemId, int amount, int prefixId) =>
        Inventory.Trash = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);

    public string GetTrashItemIdForTest() =>
        Inventory.Trash.IsEmpty ? string.Empty : Inventory.Trash.ItemId ?? string.Empty;

    public bool HasEquippedAccessoryForTest(string itemId) => Equipment.HasAccessory(itemId);

    public int GetEquippedAccessoryPrefixForTest(string itemId)
    {
        foreach (var acc in Equipment.EnumerateActiveAccessories())
            if (!acc.IsEmpty && acc.ItemId == itemId) return acc.PrefixId;
        return -1;
    }
}
