using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 guide books (Items 4767/5309/5323 active, 5453/5454/5455 inactive):
/// - Monsters/inventory effects while any active book is in the main inventory (or open
///   Void Vault): Critter Companionship prevents player melee/ranged/magic damage to
///   AmbientCritter/GraveyardCritter/StatueCritter (minions, sentries and traps are allowed);
///   Environmental Preservation prevents player tool/weapon cutting of protected nature
///   blocks: Cobweb, Corruption/Crimson/Jungle/Plantera thorns, Larva, Antlion Eggs,
///   Rolling Cactus, TNT Barrel, Bee Hive and Cracked dungeon bricks.
/// - Right-click swaps each active/inactive pair only when stack == 1 (vanilla ItemSlot
///   TryItemSwap / AfterItemSwap Grab sound); the items are never equipped as accessories.
/// </summary>
public partial class Player
{
    public int GuideBookTogglesForTest { get; private set; }

    public void ResetGuideBooksForTest() => GuideBookTogglesForTest = 0;

    public static bool IsGuideBookItem(string? itemId) => itemId is
        "DontHurtCrittersBook" or "DontHurtCrittersBookInactive" or
        "DontHurtNatureBook" or "DontHurtNatureBookInactive" or
        "DontHurtComboBook" or "DontHurtComboBookInactive";

    public static string? ToggledGuideBookForm(string? itemId) => itemId switch
    {
        "DontHurtCrittersBook" => "DontHurtCrittersBookInactive",
        "DontHurtCrittersBookInactive" => "DontHurtCrittersBook",
        "DontHurtNatureBook" => "DontHurtNatureBookInactive",
        "DontHurtNatureBookInactive" => "DontHurtNatureBook",
        "DontHurtComboBook" => "DontHurtComboBookInactive",
        "DontHurtComboBookInactive" => "DontHurtComboBook",
        _ => null,
    };

    public bool IsCritterProtectionBookActive => HasActiveGuideBook("DontHurtCrittersBook") ||
        HasActiveGuideBook("DontHurtComboBook");

    public bool IsNatureProtectionBookActive => HasActiveGuideBook("DontHurtNatureBook") ||
        HasActiveGuideBook("DontHurtComboBook");

    public bool DontHurtCrittersActive => IsCritterProtectionBookActive;
    public bool DontHurtNatureActive => IsNatureProtectionBookActive;

    public bool HasActiveGuideBook(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        int total = Inventory.CountItem(itemId);
        foreach (var stack in Inventory.Coins)
            if (!stack.IsEmpty && stack.ItemId == itemId) total += stack.Amount;
        foreach (var stack in Inventory.Ammo)
            if (!stack.IsEmpty && stack.ItemId == itemId) total += stack.Amount;
        if (IsVoidBagOpenInInventory)
        {
            foreach (var stack in VoidVaultItems)
                if (!stack.IsEmpty && stack.ItemId == itemId) total += stack.Amount;
        }
        return total > 0;
    }

    /// <summary>Vanilla ItemSlot.TryItemSwap: swap only when stack == 1; AfterItemSwap plays Grab.</summary>
    public bool TryToggleGuideBook(ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) return false;
        if (stack.Amount != 1) return false;
        string? next = ToggledGuideBookForm(stack.ItemId);
        if (next == null) return false;
        stack.ItemId = next;
        GuideBookTogglesForTest++;
        SoundManager.PlayGrab(GlobalPosition);
        return true;
    }

    public bool TryToggleGuideBookSelected()
    {
        if (!TryToggleGuideBook(Inventory.SelectedItem)) return false;
        _mainGameUi?.RefreshAllHud();
        return true;
    }

    /// <summary>Vanilla ItemID.Sets.TileCutIgnore.IgnoreDontHurtNature mapped to 3D block/furniture IDs.</summary>
    public static bool IsGuideBookProtectedNatureId(string? id) => id is
        "CobwebBlock" or "Larva" or "AntlionEggs" or "RollingCactus" or "TNTBarrel" or "BeeHive" or
        "CorruptThorns" or "CrimsonThorns" or "JungleThorns" or "PlanteraThorns" ||
        Blocks.IsCrackedDungeonBrick(id);

    public bool BlocksNatureDestruction(string? id) =>
        DontHurtNatureActive && IsGuideBookProtectedNatureId(id);

    /// <summary>Critter entities counted by vanilla NPCID.Sets.CountsAsCritter in this project.</summary>
    public static bool IsGuideBookCritterTarget(Node target) =>
        target is AmbientCritter or GraveyardCritter or StatueCritter;

    /// <summary>
    /// Vanilla Player.CanNPCBeHitByPlayerOrPlayerProjectile: dontHurtCritters blocks player
    /// melee/ranged/magic damage to critters, while minion/sentry Summon damage is allowed.
    /// </summary>
    public static bool BlocksPlayerCritterDamage(Node target, DamageType type)
    {
        if (type is not (DamageType.Melee or DamageType.Ranged or DamageType.Magic)) return false;
        if (!IsGuideBookCritterTarget(target)) return false;
        Main? main = target.GetTree()?.CurrentScene as Main;
        Player? player = main?.Player;
        return player != null && GodotObject.IsInstanceValid(player) && player.DontHurtCrittersActive;
    }
}
