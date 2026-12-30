using System;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.5.8 Item.NewItem seasonal Heart/Star pickup substitution:
/// Main.halloween maps Heart(58) → CandyApple(1734) and Star(184) → SoulCake(1735);
/// Main.xMas maps Heart → CandyCane(1867) and Star → SugarPlum(1868). When both
/// seasons are active vanilla picks one of the two from the corresponding list.
/// </summary>
public static class SeasonalPickupRules
{
    public const string CandyAppleId = "CandyApple";
    public const string SoulCakeId = "SoulCake";
    public const string CandyCaneId = "CandyCane";
    public const string SugarPlumId = "SugarPlum";

    private static int DefaultNext(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);

    public static string Resolve(string itemId, bool halloween, bool xmas, Func<int, int>? nextInt = null)
    {
        bool heart = itemId == "Heart";
        bool star = itemId == "Star";
        if (!heart && !star) return itemId;

        if (halloween && xmas)
        {
            Func<int, int> next = nextInt ?? DefaultNext;
            int choice = next(2);
            if (heart) return choice == 0 ? CandyAppleId : CandyCaneId;
            return choice == 0 ? SoulCakeId : SugarPlumId;
        }
        if (halloween)
            return heart ? CandyAppleId : SoulCakeId;
        if (xmas)
            return heart ? CandyCaneId : SugarPlumId;
        return itemId;
    }
}
