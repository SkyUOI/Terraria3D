using System;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.5.8 Player.DropTombstone selection:
/// <code>
/// num2 = Main.rand.Next(6);
/// if (coinsOwned &lt;= 100000) num2 = num2 != 0 ? 200 + num2 : 43;
/// else { num2 = Main.rand.Next(5); num2 += 527; }
/// </code>
/// The projectile ids map 1:1 to gravestone furniture items (tile 85 styles):
/// 43/201..205 -> Tombstone/GraveMarker/CrossGraveMarker/Headstone/Gravestone/Obelisk,
/// 527..531 -> RichGravestone1..5.
/// </summary>
public static class TombstoneDropRules
{
    public const long RichGravestoneCoinThreshold = 100000;
    public const string Tombstone = "Tombstone";
    public const string GraveMarker = "GraveMarker";
    public const string CrossGraveMarker = "CrossGraveMarker";
    public const string Headstone = "Headstone";
    public const string Gravestone = "Gravestone";
    public const string Obelisk = "Obelisk";
    public const string RichGravestone1 = "RichGravestone1";
    public const string RichGravestone2 = "RichGravestone2";
    public const string RichGravestone3 = "RichGravestone3";
    public const string RichGravestone4 = "RichGravestone4";
    public const string RichGravestone5 = "RichGravestone5";

    private static readonly string[] StandardByRoll6 =
    [
        Tombstone, GraveMarker, CrossGraveMarker, Headstone, Gravestone, Obelisk,
    ];

    private static readonly string[] RichByRoll5 =
    [
        RichGravestone1, RichGravestone2, RichGravestone3, RichGravestone4, RichGravestone5,
    ];

    public static string PickGravestone(long coinsOwned, int roll6, int richRoll5)
    {
        if (coinsOwned > RichGravestoneCoinThreshold)
            return RichByRoll5[Math.Clamp(richRoll5, 0, RichByRoll5.Length - 1)];
        return StandardByRoll6[Math.Clamp(roll6, 0, StandardByRoll6.Length - 1)];
    }

    public static bool IsGravestone(string? itemId) =>
        itemId is Tombstone or GraveMarker or CrossGraveMarker or Headstone or Gravestone or Obelisk or
            RichGravestone1 or RichGravestone2 or RichGravestone3 or RichGravestone4 or RichGravestone5;
}
