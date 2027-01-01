using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Vanilla Player.WingAirVisuals / WingFrame dust families by ArmorIDs.Wing slot.</summary>
public enum WingVisualKind
{
    None,
    Jetpack,
    Butterfly,
    Fairy,
    Flame,
    Frozen,
    Fishron,
    Solar,
    Vortex,
    Nebula,
    Yoraiz0r,
    Jims,
    Betsy,
    Arkhalis,
    Leinfors,
    LongRainbow,
    ChickenBones,
    Heroicis,
    Kazzymodus,
    Lunas,
}

public readonly record struct WingVisualDefinition(
    int WingSlot,
    WingVisualKind Kind,
    int PrimaryDustId,
    int SecondaryDustId = -1);

/// <summary>
/// Complete slot 1..51 wing VFX catalog anchored to vanilla 1.4.6.2:
/// - WingAirVisuals dust: 5/6/9/10/26/29/31/34/37/51
/// - WingFrame dust/sounds: Jetpack 4 (Dust 6, Item_13), Vortex 30 (Dust 229),
///   Yoraiz0r 33 (Dust 182), Arkhalis 38 (Dust 267), Leinfors 39 (Dust 31),
///   LongRainbow 45 (Dust 43, Item_24), ChickenBones 47 / Heroicis 49 / Kazzymodus 50
///   (Dust 264 / 264 / 6).
/// Slots without a source dust call map to <see cref="WingVisualKind.None"/>.
/// </summary>
public static class WingVisualCatalog
{
    private static readonly Dictionary<int, WingVisualDefinition> Definitions = Build();

    public static IReadOnlyDictionary<int, WingVisualDefinition> All => Definitions;

    public static bool TryGet(int wingSlot, out WingVisualDefinition definition) =>
        Definitions.TryGetValue(wingSlot, out definition);

    private static Dictionary<int, WingVisualDefinition> Build()
    {
        var map = new Dictionary<int, WingVisualDefinition>(51);
        for (int slot = 1; slot <= 51; slot++)
            map[slot] = new WingVisualDefinition(slot, WingVisualKind.None, -1);

        void Set(int slot, WingVisualKind kind, int primaryDust, int secondaryDust = -1) =>
            map[slot] = new WingVisualDefinition(slot, kind, primaryDust, secondaryDust);

        Set(4, WingVisualKind.Jetpack, 6);
        Set(5, WingVisualKind.Butterfly, 58);
        Set(6, WingVisualKind.Fairy, 55);
        Set(9, WingVisualKind.Flame, 6);
        Set(10, WingVisualKind.Frozen, 76);
        Set(26, WingVisualKind.Fishron, 217);
        Set(29, WingVisualKind.Solar, 6);
        Set(30, WingVisualKind.Vortex, 229);
        Set(31, WingVisualKind.Nebula, 86, 240);
        Set(33, WingVisualKind.Yoraiz0r, 182);
        Set(34, WingVisualKind.Jims, 261);
        Set(37, WingVisualKind.Betsy, 31);
        Set(38, WingVisualKind.Arkhalis, 267);
        Set(39, WingVisualKind.Leinfors, 31);
        Set(45, WingVisualKind.LongRainbow, 43);
        Set(47, WingVisualKind.ChickenBones, 264);
        Set(49, WingVisualKind.Heroicis, 264);
        Set(50, WingVisualKind.Kazzymodus, 6);
        Set(51, WingVisualKind.Lunas, 261);
        return map;
    }
}
