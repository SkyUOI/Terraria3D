using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Player Voice Override accessories (Item 5484/5485/5499-5509/5534,
/// voiceSlot 5-18) and Whoopie Cushion (215, voiceSlot 19):
/// - Equipped in a visible functional accessory slot or any vanity accessory slot,
///   replacing the player's hurt/death voice per Player.PlayHurtSound / PlayDeathSound.
/// - Chicken Charm has the vanilla 1/5 ChickenHurtRare roll.
/// - Cow Bell, Old Companion Locket and Balloony Beads also override the death sound.
/// - Clicking one in the hotbar plays its voice sound (useTime 17; Whoopie Cushion
///   useTime 30 with Item_16) without consuming the accessory.
/// </summary>
public partial class Player
{
    public const int PlayerVoiceOverrideUseTimeTicks = 17;
    public const int WhoopieCushionVoiceUseTimeTicks = 30;

    public int PlayerVoiceUsesForTest { get; private set; }
    /// <summary>Test hook: -1 uses Main.rand.Next(5)==0, 0 forces rare, 1 forces normal.</summary>
    public int ChickenRareRollForTest { get; set; } = -1;

    private sealed class VoiceOverrideItemSpec
    {
        public int VoiceSlot;
        public int UseTimeTicks = PlayerVoiceOverrideUseTimeTicks;
        public string HotbarUseSoundField = string.Empty;
    }

    private static readonly Dictionary<string, VoiceOverrideItemSpec> VoiceOverrideItems = new()
    {
        ["WhoopieCushion"] = new() { VoiceSlot = 19, UseTimeTicks = WhoopieCushionVoiceUseTimeTicks, HotbarUseSoundField = "Item16" },
        ["PlayerVoiceCowbellItem"] = new() { VoiceSlot = 5 },
        ["PlayerVoiceChickenFeetItem"] = new() { VoiceSlot = 6 },
        ["PlayerVoiceFrogItem"] = new() { VoiceSlot = 7 },
        ["PlayerVoiceGoatItem"] = new() { VoiceSlot = 8 },
        ["PlayerVoiceRetroItem"] = new() { VoiceSlot = 9 },
        ["PlayerVoiceCatItem"] = new() { VoiceSlot = 10 },
        ["PlayerVoiceDogItem"] = new() { VoiceSlot = 11 },
        ["PlayerVoiceTurkeyItem"] = new() { VoiceSlot = 12 },
        ["PlayerVoiceGoblinItem"] = new() { VoiceSlot = 13 },
        ["PlayerVoiceCrowItem"] = new() { VoiceSlot = 14 },
        ["PlayerVoiceBalloonItem"] = new() { VoiceSlot = 15 },
        ["PlayerVoiceUndeadItem"] = new() { VoiceSlot = 16 },
        ["PlayerVoiceVampireItem"] = new() { VoiceSlot = 17 },
        ["PlayerVoiceFairyItem"] = new() { VoiceSlot = 18 },
    };

    public bool IsPlayerVoiceOverrideItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && VoiceOverrideItems.ContainsKey(itemId);

    public int VoiceSlotForItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && VoiceOverrideItems.TryGetValue(itemId, out var spec)
            ? spec.VoiceSlot : 0;

    public void ResetPlayerVoiceForTest()
    {
        PlayerVoiceUsesForTest = 0;
        ChickenRareRollForTest = -1;
    }

    /// <summary>Vanilla Player.voiceOverride computed from equipped functional/vanity accessories.</summary>
    public int CurrentVoiceOverride
    {
        get
        {
            if (Equipment == null) return 0;
            int voice = 0;
            for (int i = 0; i < Equipment.Accessories.Length; i++)
            {
                if (!Equipment.IsAccessorySlotUsable(i)) continue;
                if (i < Equipment.HiddenAccessories.Length && Equipment.HiddenAccessories[i]) continue;
                int slot = VoiceSlotForItem(Equipment.Accessories[i].ItemId);
                if (slot != 0) voice = slot;
            }
            for (int i = 0; i < Equipment.VanityAccessories.Length; i++)
            {
                if (!Equipment.IsAccessorySlotUsable(i)) continue;
                int slot = VoiceSlotForItem(Equipment.VanityAccessories[i].ItemId);
                if (slot != 0) voice = slot;
            }
            return voice;
        }
    }

    private string ResolveVoiceHurtField(int voiceSlot)
    {
        switch (voiceSlot)
        {
            case 5: return "BellHurt";
            case 6:
                bool rare = ChickenRareRollForTest == 0 ||
                    (ChickenRareRollForTest < 0 && GD.RandRange(0, 4) == 0);
                return rare ? "ChickenHurtRare" : "ChickenHurt";
            case 7: return "FrogHurt";
            case 8: return "GoatHurt";
            case 9: return "RetroHurt";
            case 10: return "CatHurt";
            case 11: return "DogHurt";
            case 12: return "TurkeyHurt";
            case 13: return "GoblinHurt";
            case 14: return "CrowHurt";
            case 15: return "BalloonHurt";
            case 16: return "UndeadHurt";
            case 17: return "VampireHurt";
            case 18: return "FairyHurt";
            case 19: return "Item16";
            default: return string.Empty;
        }
    }

    private void PlayPlayerHurtVoiceSlot(int voiceSlot)
    {
        string field = ResolveVoiceHurtField(voiceSlot);
        if (!string.IsNullOrEmpty(field) &&
            SoundManager.PlaySoundIdStyle(field, GlobalPosition))
            return;
        SoundManager.PlayPlayerHit(GlobalPosition);
    }

    private void PlayPlayerHurtVoiceSound() => PlayPlayerHurtVoiceSlot(CurrentVoiceOverride);

    private void PlayPlayerDeathVoiceSound()
    {
        switch (CurrentVoiceOverride)
        {
            case 5:
                if (SoundManager.PlaySoundIdStyle("BellHurt", GlobalPosition)) return;
                break;
            case 9:
                if (SoundManager.PlaySoundIdStyle("RetroDeath", GlobalPosition)) return;
                break;
            case 15:
                if (SoundManager.PlaySoundIdStyle("BalloonDeath", GlobalPosition)) return;
                break;
        }
        var instance = SoundManager.Instance;
        if (instance != null && GodotObject.IsInstanceValid(instance))
            instance.PlayLegacy(5, 1, GlobalPosition);
    }

    /// <summary>
    /// Vanilla ItemCheck_UsePlayerSoundOverrideAccessory + Spawn_PlayerVoiceOverrideSound:
    /// hotbar click plays the item's own voice sound through the hurt-voice path.
    /// </summary>
    private bool TryUsePlayerVoiceOverrideItem(string itemId)
    {
        if (!VoiceOverrideItems.TryGetValue(itemId, out var spec)) return false;
        float useSeconds = spec.UseTimeTicks / 60f;
        _useCooldown = Mathf.Max(_useCooldown, useSeconds);
        _swingDuration = useSeconds;
        _swingTimer = _swingDuration;
        if (!string.IsNullOrEmpty(spec.HotbarUseSoundField))
        {
            if (!SoundManager.PlaySoundIdStyle(spec.HotbarUseSoundField, GlobalPosition))
                SoundManager.PlayPlayerHit(GlobalPosition);
        }
        else
        {
            PlayPlayerHurtVoiceSlot(spec.VoiceSlot);
        }
        PlayerVoiceUsesForTest++;
        return true;
    }
}
