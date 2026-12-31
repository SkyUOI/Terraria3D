using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Demon Heart (item 3335) and extra accessory slots:
/// - Consumable (useTime 30 ticks, UseSound Item4) usable only in Expert/Master worlds while
///   Player.extraAccessory is false; sets extraAccessory and is consumed.
/// - Saved in .plr (extraAccessory); usable only when the current world is Expert/Master.
/// - Accessory slot 5 (vanilla armor slot 8/18) unlocks with extraAccessory + Expert/Master.
/// - Accessory slot 6 (vanilla armor slot 9/19) unlocks automatically in Master worlds.
/// Locked slots retain their items but do not grant stats/flags until usable again.
/// </summary>
public partial class Player
{
    public const float DemonHeartUseCooldownSeconds = 30f / 60f;

    public bool ExtraAccessory { get; private set; }

    public bool IsExpertOrMasterWorld => _main == null || _main.IsExpertOrMaster;
    public bool IsMasterModeWorld => _main == null || _main.WorldDifficulty == "Master";
    public bool IsDemonHeartSlotUsable => ExtraAccessory && IsExpertOrMasterWorld;
    public bool IsMasterModeSlotUsable => IsMasterModeWorld;

    /// <summary>Number of extra equipment rows shown in the Equipment UI (0..2).</summary>
    public int ExtraAccessoryRowsVisible =>
        (IsDemonHeartSlotUsable ? 1 : 0) + (IsMasterModeSlotUsable ? 1 : 0);

    public int UsableAccessorySlotCountForTest
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Equipment.Accessories.Length; i++)
                if (Equipment.IsAccessorySlotUsable(i)) count++;
            return count;
        }
    }

    public bool IsAccessorySlotUsableForTest(int index) => Equipment.IsAccessorySlotUsable(index);
    public int AccessorySlotCapacityForTest => Equipment.Accessories.Length;
    public int VanityAccessorySlotCapacityForTest => Equipment.VanityAccessories.Length;

    /// <summary>Sync Equipment.DemonHeartUnlocked / MasterModeSlotUnlocked across all loadouts.</summary>
    public void SyncAccessorySlotUsability()
    {
        bool demon = ExtraAccessory && IsExpertOrMasterWorld;
        bool master = IsMasterModeWorld;
        bool changed = false;
        foreach (var loadout in Loadouts)
        {
            if (loadout.DemonHeartUnlocked == demon && loadout.MasterModeSlotUnlocked == master) continue;
            loadout.DemonHeartUnlocked = demon;
            loadout.MasterModeSlotUnlocked = master;
            changed = true;
        }
        if (changed && IsInsideTree())
            RefreshAppearance();
    }

    public void RestoreExtraAccessory(bool unlocked)
    {
        ExtraAccessory = unlocked;
        SyncAccessorySlotUsability();
    }

    /// <summary>Test helper: reset extraAccessory without touching saved files.</summary>
    public void ResetDemonHeartForTest() => RestoreExtraAccessory(false);

    private bool TryUseDemonHeartItem(ItemStack selected)
    {
        if (selected.ItemId != "DemonHeart") return false;
        if (_useCooldown > 0f) return true;
        if (_main == null) return true;
        // Vanilla ItemCheck_CheckCanUse: cannot use in Classic or after already consumed.
        if (ExtraAccessory || !_main.IsExpertOrMaster) return true;
        PlayItemUseOrSound("DemonHeart", "Item_4", -4f, 0.05f);
        _useCooldown = Mathf.Max(_useCooldown, DemonHeartUseCooldownSeconds);
        ExtraAccessory = true;
        SyncAccessorySlotUsability();
        RefreshAppearance();
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    /// <summary>.plr save/load round-trip check for extraAccessory and the 6th accessory slot.</summary>
    public bool VerifyExtraAccessorySaveRoundTripForTest(string playerName)
    {
        var file = new PlrFile();
        try
        {
            bool savedExtra = ExtraAccessory;
            string savedSlot5 = Equipment.Accessories.Length > 5 && !Equipment.Accessories[5].IsEmpty
                ? Equipment.Accessories[5].ItemId ?? string.Empty : string.Empty;
            file.Save(playerName, this);
            ExtraAccessory = false;
            foreach (var loadout in Loadouts)
                for (int i = 0; i < loadout.Accessories.Length; i++)
                    loadout.Accessories[i] = ItemStack.Empty;
            SyncAccessorySlotUsability();
            file.Load(playerName, this);
            string loadedSlot5 = Equipment.Accessories.Length > 5 && !Equipment.Accessories[5].IsEmpty
                ? Equipment.Accessories[5].ItemId ?? string.Empty : string.Empty;
            return ExtraAccessory == savedExtra && loadedSlot5 == savedSlot5 &&
                Equipment.DemonHeartUnlocked == (savedExtra && IsExpertOrMasterWorld) &&
                Equipment.MasterModeSlotUnlocked == IsMasterModeWorld;
        }
        finally
        {
            PlrFile.DeletePlayer(playerName);
        }
    }
}
