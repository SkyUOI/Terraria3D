using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-PARTYGIRL-MUSIC-SWAP-BATCH.</summary>
[TestSuite]
public partial class PartyGirlMusicSwapTests
{
    [TestCase]
    public void VanillaPartyGirlMusicSwapTracksAndLocalization()
    {
        AssertString(MusicSwapController.DayTrackName).IsEqual("Music_63");
        AssertString(MusicSwapController.NightTrackName).IsEqual("Music_64");
        foreach (string path in new[]
        {
            "res://resources/music/Music_63.ogg",
            "res://resources/music/Music_64.ogg",
            "res://resources/music/03 Overworld Day.ogg",
            "res://resources/music/01 Overworld Night.ogg",
        })
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"missing music asset: {path}").IsTrue();
        foreach (string key in new[]
        {
            "Main.GameUI.Music",
            "Town.PartyGirlSpecialText.Music1",
            "Town.PartyGirlSpecialText.Music2",
            "Town.PartyGirlSpecialText.Music3",
        })
        {
            string text = TranslationServer.Translate(key).ToString();
            AssertBool(text != key && text.Length > 0)
                .OverrideFailureMessage($"missing Party Girl music localization: {key}").IsTrue();
        }
    }
}
