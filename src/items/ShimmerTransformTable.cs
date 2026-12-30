using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Facade over Shimmer transform tables stored in <see cref="ContentRegistry"/>
/// (loaded from <c>resources/data/vanilla/shimmer.json</c> and mod data/code).
/// </summary>
internal static class ShimmerTransformTable
{
    public static IReadOnlyDictionary<string, string> Direct =>
        DataPackLoader.ActiveContent.ShimmerDirect;

    public static IReadOnlyDictionary<string, string> CountsAsItem =>
        DataPackLoader.ActiveContent.ShimmerCountsAsItem;

    public static IReadOnlyDictionary<string, string> CountsAsItemForDecraft =>
        DataPackLoader.ActiveContent.ShimmerCountsAsItemForDecraft;

    public static IReadOnlySet<string> PostMoonlord =>
        DataPackLoader.ActiveContent.ShimmerPostMoonlord;

    public static IReadOnlySet<string> CommonCoins =>
        DataPackLoader.ActiveContent.ShimmerCommonCoins;
}
