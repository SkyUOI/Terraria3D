namespace Terraria3D.modding;

/// <summary>
/// Unified content identifier with mod-name qualification.
/// Vanilla IDs omit the mod prefix: "Dirt", "GreenSlime", "WoodenSword".
/// Modded IDs include it: "ExampleMod:SuperSword", "Calamity:CryoSlime".
/// </summary>
public readonly record struct ContentId(string ModName, string Name)
{
    /// <summary>
    /// Full qualified string: "ModName:Name" for modded content,
    /// or just "Name" for vanilla content.
    /// </summary>
    public string FullName =>
        string.IsNullOrEmpty(ModName) ? Name : $"{ModName}:{Name}";

    /// <summary>
    /// Parse a full qualified content ID string. Strings without a colon
    /// are treated as vanilla content (empty ModName).
    /// </summary>
    public static ContentId Parse(string fullName)
    {
        int colon = fullName.IndexOf(':');
        return colon >= 0
            ? new ContentId(fullName[..colon], fullName[(colon + 1)..])
            : new ContentId("", fullName);
    }

    public static implicit operator ContentId(string fullName) => Parse(fullName);

    public override string ToString() => FullName;
}
