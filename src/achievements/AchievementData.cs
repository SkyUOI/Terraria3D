using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.achievements;

// Values match vanilla Terraria.Achievements.AchievementCategory so the
// 4x2 Achievement_Categories sheet frames and category filter toggles line up.
public enum AchievementCategory
{
    None = -1,
    Slayer = 0,
    Collector = 1,
    Explorer = 2,
    Challenger = 3,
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

    public static string CategoryName(AchievementCategory cat)
    {
        string key = $"Main.Terraria3D.Category.{cat}";
        string translated = Godot.TranslationServer.Translate(key).ToString();
        return translated != key ? translated : cat.ToString();
    }

    public static AchievementData? Get(string id) =>
        _data != null && _data.TryGetValue(id, out var value) ? value : null;
}
