using System;
using Terraria3D.modding;

namespace Terraria3D.audio;

/// <summary>
/// Runtime access to vanilla <c>Item.UseSound</c> metadata loaded from
/// <c>resources/data/vanilla/items.json</c> through the mod content registry.
/// </summary>
public static class VanillaItemUseSounds
{
    public const int ItemSoundCount = VanillaLegacySoundCatalog.ItemSoundCount;

    public static int Count => DataPackLoader.ActiveContent.ItemUseSounds.Count;

    public static bool TryGet(string? itemId, out ItemUseSoundInfo info)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            info = default;
            return false;
        }
        return DataPackLoader.ActiveContent.ItemUseSounds.TryGetValue(itemId, out info);
    }

    /// <summary>
    /// Resolve an item's vanilla UseSound into a concrete flat WAV name, or
    /// null when the item has no UseSound (or is not registered).
    /// </summary>
    public static string? ResolveSoundName(string? itemId, Func<int, int, int>? nextInt = null) =>
        Resolve(itemId, nextInt)?.Sound;

    /// <summary>
    /// Resolve an item's vanilla UseSound with LegacySoundPlayer volume/pitch
    /// rules, including Item style 1's Item_1/18/19 random selection and
    /// trackable variation pools (for example <c>dd2_monk_staff_swing_0..3</c>).
    /// </summary>
    public static LegacySoundResolution? Resolve(
        string? itemId,
        Func<int, int, int>? nextInt = null,
        float musicPitch = 0f,
        float kiteSoundPitch = 0f,
        bool starGame = false)
    {
        if (!TryGet(itemId, out var info) || string.IsNullOrWhiteSpace(info.Sound))
            return null;

        if (info.Sound.StartsWith("Item_", StringComparison.Ordinal) &&
            int.TryParse(info.Sound.AsSpan(5), out int style))
        {
            var resolved = VanillaLegacySoundCatalog.Resolve(
                2, style, nextInt, musicPitch, kiteSoundPitch, starGame);
            if (resolved == null) return null;
            return resolved.Value with
            {
                VolumeScale = resolved.Value.VolumeScale * info.Volume,
                PitchJitter = resolved.Value.PitchJitter + info.PitchVariance,
            };
        }

        string sound = info.Sound;
        if (info.Variants > 1)
        {
            int pick = nextInt != null
                ? nextInt(0, info.Variants)
                : Random.Shared.Next(0, info.Variants);
            pick = Math.Clamp(pick, 0, info.Variants - 1);
            sound = $"{sound}_{pick}";
        }
        return new LegacySoundResolution(sound, info.Volume, 0f, info.PitchVariance);
    }
}
