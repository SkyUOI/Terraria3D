using GdUnit4;
using Godot;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// TeamHairDye effect and appearance-payload sync: vanilla Main.teamColor palette
/// and extended 28-field appearance payload carrying hairDye/team fields.
/// </summary>
[TestSuite]
public partial class TeamHairDyeAppearanceTests
{
    private static readonly (int Team, int R, int G, int B)[] Palette =
    [
        (0, 255, 255, 255),
        (1, 218, 59, 59),
        (2, 59, 218, 85),
        (3, 59, 149, 218),
        (4, 242, 221, 100),
        (5, 224, 100, 242),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void TeamHairDyeColorsAndAppearancePayloadRoundTrip()
    {
        foreach (var (team, r, g, b) in Palette)
        {
            Color expected = new(r / 255f, g / 255f, b / 255f, 1f);
            Color actual = PlayerAppearance.TeamColor(team);
            AssertBool(actual.IsEqualApprox(expected))
                .OverrideFailureMessage($"Team {team} color {actual} != {expected}").IsTrue();
        }

        var baseStyle = new CharacterStyle(HairStyle: 7, HairColor: new Color("8f4d29"));
        var equipment = new Equipment();

        string payload = PlayerAppearance.EncodeAppearance(equipment, baseStyle, "HallowBossDye",
            "TeamHairDye", 3);
        AssertBool(PlayerAppearance.TryDecodeAppearance(payload, out _, out var decodedStyle,
            out string dyeId, out string hairDyeId, out int decodedTeam)).IsTrue();
        AssertString(dyeId).IsEqual("HallowBossDye");
        AssertString(hairDyeId).IsEqual("TeamHairDye");
        AssertInt(decodedTeam).IsEqual(3);
        AssertBool(decodedStyle.HairColor.HasValue).IsTrue();
        if (decodedStyle.HairColor is { } decodedHair)
            AssertBool(decodedHair.IsEqualApprox(PlayerAppearance.TeamColor(3)))
                .OverrideFailureMessage($"Decoded hair color {decodedHair}").IsTrue();

        // Legacy 3-argument payloads still decode with empty hair dye and team 0.
        string legacy = PlayerAppearance.EncodeAppearance(equipment, baseStyle, "HallowBossDye");
        AssertBool(PlayerAppearance.TryDecodeAppearance(legacy, out _, out var legacyStyle,
            out string legacyDye, out string legacyHairDye, out int legacyTeam)).IsTrue();
        AssertString(legacyDye).IsEqual("HallowBossDye");
        AssertString(legacyHairDye).IsEqual(string.Empty);
        AssertInt(legacyTeam).IsEqual(0);
        AssertBool(legacyStyle.HairColor.HasValue &&
            legacyStyle.HairColor.Value.IsEqualApprox(new Color("8f4d29"))).IsTrue();

        // Direct style override uses team color including team 0 white.
        AssertBool(PlayerAppearance.ApplyHairDye(baseStyle, "TeamHairDye", 1).HairColor!.Value
            .IsEqualApprox(PlayerAppearance.TeamColor(1))).IsTrue();
        AssertBool(PlayerAppearance.ApplyHairDye(baseStyle, "TeamHairDye", 0).HairColor!.Value
            .IsEqualApprox(Colors.White)).IsTrue();
        AssertBool(PlayerAppearance.ApplyHairDye(baseStyle, string.Empty, 3).HairColor!.Value
            .IsEqualApprox(new Color("8f4d29"))).IsTrue();
    }
}
