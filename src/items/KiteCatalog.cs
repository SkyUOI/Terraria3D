using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Vanilla kite item -> Projectile ID + sprite frame count (Item.DefaultToKite).</summary>
public readonly record struct KiteDefinition(
    string ItemId,
    int VanillaProjectileId,
    int SpriteFrames);

/// <summary>
/// All 24 vanilla 1.4.6.2 kites (Item.cs DefaultToKite mappings and Main.projFrames).
/// The 3D port keeps the vanilla projectile IDs and sprite sheets while anchoring the
/// kite to the held item's owner.
/// </summary>
public static class KiteCatalog
{
    private static readonly Dictionary<string, KiteDefinition> Definitions = new()
    {
        ["KiteBlue"] = new("KiteBlue", 766, 4),
        ["KiteBlueAndYellow"] = new("KiteBlueAndYellow", 767, 4),
        ["KiteRed"] = new("KiteRed", 768, 4),
        ["KiteRedAndYellow"] = new("KiteRedAndYellow", 769, 4),
        ["KiteYellow"] = new("KiteYellow", 770, 4),
        ["KiteWyvern"] = new("KiteWyvern", 771, 1),
        ["KiteBoneSerpent"] = new("KiteBoneSerpent", 822, 1),
        ["KiteWorldFeeder"] = new("KiteWorldFeeder", 823, 1),
        ["KiteBunny"] = new("KiteBunny", 824, 4),
        ["KitePigron"] = new("KitePigron", 826, 3),
        ["KiteManEater"] = new("KiteManEater", 827, 1),
        ["KiteJellyfishBlue"] = new("KiteJellyfishBlue", 828, 2),
        ["KiteJellyfishPink"] = new("KiteJellyfishPink", 829, 2),
        ["KiteShark"] = new("KiteShark", 830, 1),
        ["KiteSandShark"] = new("KiteSandShark", 838, 1),
        ["KiteBunnyCorrupt"] = new("KiteBunnyCorrupt", 839, 4),
        ["KiteBunnyCrimson"] = new("KiteBunnyCrimson", 840, 4),
        ["KiteGoldfish"] = new("KiteGoldfish", 843, 1),
        ["KiteAngryTrapper"] = new("KiteAngryTrapper", 844, 1),
        ["KiteKoi"] = new("KiteKoi", 845, 1),
        ["KiteCrawltipede"] = new("KiteCrawltipede", 846, 1),
        ["KiteSpectrum"] = new("KiteSpectrum", 850, 1),
        ["KiteWanderingEye"] = new("KiteWanderingEye", 852, 1),
        ["KiteUnicorn"] = new("KiteUnicorn", 853, 4),
    };

    public static int Count => Definitions.Count;

    public static IReadOnlyDictionary<string, KiteDefinition> All => Definitions;

    public static bool TryGet(string? itemId, out KiteDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = default;
            return false;
        }
        return Definitions.TryGetValue(itemId, out definition);
    }

    public static string SpriteName(in KiteDefinition definition) =>
        $"Projectile_{definition.VanillaProjectileId}";
}
