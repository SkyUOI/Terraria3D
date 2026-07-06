#nullable enable

namespace Terraria3D.modding;

/// <summary>
/// Deserialized model for a mod's manifest.json. Every mod must include
/// this file at the root of its directory.
/// </summary>
public record ModManifest(
    string Name,
    string DisplayName,
    string Version,
    string Author,
    string Description = "",
    string Homepage = "",
    ModDependency[]? Dependencies = null,
    ModDependency[]? OptionalDependencies = null,
    ModDependency[]? Conflicts = null,
    int LoadPriority = 0,
    bool IncludePDB = false,
    string Side = "Both",
    string? DisplayVersion = null
);

/// <summary>
/// A dependency or conflict declaration in a mod manifest. Version strings
/// use simplified SemVer ranges: "&gt;=1.0.0", "^2.0.0", "=1.5.3".
/// </summary>
public record ModDependency(
    string Name,
    string? Version = null
);
