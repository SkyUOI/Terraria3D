using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.achievements;

public enum AchievementCategory
{
    None,
    Challenger,
    Collector,
    Explorer,
    Slayer,
}

public record AchievementData(
    string Name,
    AchievementCategory Category,
    string Description
);

/// <summary>
/// Central achievement registry. Delegates to <see cref="ModLoader.Content"/>
/// after mod loading.
/// </summary>
public static class AchievementRegistry
{
    private static IReadOnlyDictionary<string, AchievementData>? _data;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, AchievementData> registry)
    {
        _data = registry;
    }

    public static IReadOnlyDictionary<string, AchievementData> Data =>
        _data ?? new Dictionary<string, AchievementData>();

    public static string CategoryName(AchievementCategory cat) => cat switch
    {
        AchievementCategory.Challenger => "Challenger",
        AchievementCategory.Collector  => "Collector",
        AchievementCategory.Explorer   => "Explorer",
        AchievementCategory.Slayer     => "Slayer",
        _ => "General",
    };

    public static AchievementData? Get(string id) =>
        _data != null && _data.TryGetValue(id, out var value) ? value : null;
}
