using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-PARTYGIRL-OTHERWORLD-MUSIC-SCENES-BATCH.</summary>
[TestSuite]
public partial class OtherworldMusicSelectionTests
{
    private static OtherworldMusicContext Ctx(
        bool night = false,
        DepthLayer depth = DepthLayer.Surface,
        string biome = "Forest",
        bool rain = false,
        bool blood = false,
        bool eclipse = false,
        bool torch = false,
        bool moonEvent = false,
        bool invasion = false,
        bool pillars = false,
        bool moonLord = false,
        bool plantera = false,
        bool wof = false,
        bool boss2 = false,
        bool boss1 = false) =>
        new(night, depth, biome, rain, blood, eclipse, torch, moonEvent, invasion, pillars,
            moonLord, plantera, wof, boss2, boss1);

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaOtherworldMusicSelectionTracksAndAssets()
    {
        // Surface day/night, rain, Blood Moon, Eclipse.
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx())).IsEqual(63);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(night: true))).IsEqual(64);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(rain: true))).IsEqual(62);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(night: true, rain: true))).IsEqual(64);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(night: true, blood: true))).IsEqual(79);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(eclipse: true))).IsEqual(79);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(eclipse: true, depth: DepthLayer.Underground))).IsEqual(65);

        // Surface biomes.
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Desert"))).IsEqual(66);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Ocean"))).IsEqual(67);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Ocean", rain: true))).IsEqual(67);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Ocean", night: true, blood: true))).IsEqual(79);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Snow"))).IsEqual(72);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Jungle"))).IsEqual(86);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Corruption"))).IsEqual(73);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Crimson"))).IsEqual(75);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Hallow"))).IsEqual(88);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Hallow", rain: true))).IsEqual(62);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Hallow", night: true))).IsEqual(64);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Aether"))).IsEqual(72);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Mushroom"))).IsEqual(68);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Dungeon"))).IsEqual(69);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(biome: "Desert", night: true, blood: true))).IsEqual(66);

        // Underground variants and Underworld.
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underground))).IsEqual(65);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Cavern, biome: "Corruption"))).IsEqual(74);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underground, biome: "Crimson"))).IsEqual(76);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underground, biome: "Snow"))).IsEqual(77);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underground, biome: "Hallow"))).IsEqual(78);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underground, biome: "Desert"))).IsEqual(66);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(depth: DepthLayer.Underworld, biome: "Dungeon"))).IsEqual(71);

        // Boss/event priorities from Main.UpdateAudio_DecideOnTOWMusic.
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(boss1: true))).IsEqual(81);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(boss2: true))).IsEqual(80);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(wof: true))).IsEqual(87);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(plantera: true))).IsEqual(85);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(pillars: true))).IsEqual(83);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(moonLord: true))).IsEqual(84);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(invasion: true))).IsEqual(82);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(invasion: true, pillars: true))).IsEqual(82);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(eclipse: true, plantera: true))).IsEqual(85);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(torch: true, night: true))).IsEqual(87);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(moonEvent: true, biome: "Hallow"))).IsEqual(82);
        AssertInt(OtherworldMusicSelector.SelectCue(Ctx(moonEvent: true, depth: DepthLayer.Cavern))).IsEqual(65);

        // All Otherworld assets exist for scene switching.
        for (int cue = 62; cue <= 88; cue++)
        {
            string path = $"res://resources/music/Music_{cue}.ogg";
            AssertBool(ResourceLoader.Exists(path))
                .OverrideFailureMessage($"missing Otherworld music asset: {path}").IsTrue();
        }
    }
}
