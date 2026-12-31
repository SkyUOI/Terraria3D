using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// AUDIO-SFX-PATH-TYPO-FIX-AND-CULTIST-SOUND:
/// Bombs/Dynamite (Item_14), Purification Powder (Item_16), pylon teleport
/// (Item_6) and Lunatic Cultist ritual (Item_123) must resolve imported
/// vanilla WAV assets; legacy unnormalized typo names must stay absent.
/// </summary>
[TestSuite]
public partial class AudioReferenceParityTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FixedVanillaSfxReferencesResolveImportedWavs()
    {
        foreach (string name in new[] { "Item_14", "Item_16", "Item_6", "Item_123" })
        {
            string path = $"res://resources/sounds/{name}.wav";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            AssertObject(LocalAssets.Sound(name)).OverrideFailureMessage($"Failed loading {name}").IsNotNull();
        }

        foreach (string typo in new[] { "Item14", "Item16", "Item6" })
        {
            AssertBool(!ResourceLoader.Exists($"res://resources/sounds/{typo}.wav"))
                .OverrideFailureMessage($"Legacy typo sound {typo}.wav should not exist").IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Item14IsBombExplosionAndItem123IsCultistRitualSource()
    {
        var item123 = LocalAssets.Sound("Item_123");
        AssertObject(item123).OverrideFailureMessage("Missing cultist Item_123 sound").IsNotNull();
        if (item123 != null)
        {
            // Vanilla Item_123.wav is ~404 KB and must be the full imported asset, not an empty placeholder.
            AssertBool(item123.GetLength() > 0.5f)
                .OverrideFailureMessage($"Item_123 length {item123.GetLength()} seems truncated").IsTrue();
        }
        var item14 = LocalAssets.Sound("Item_14");
        AssertObject(item14).OverrideFailureMessage("Missing bomb Item_14 sound").IsNotNull();
        if (item14 != null)
            AssertBool(item14.GetLength() > 0.1f).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CompleteVanillaSoundCatalogImportsAll863Effects()
    {
        var files = DirAccess.GetFilesAt("res://resources/sounds")
            .Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        AssertInt(files.Length).OverrideFailureMessage("resources/sounds WAV count").IsEqual(863);

        foreach (string name in new[]
                 {
                     "Item_2", "Item_18", "Item_19", "Item_53", "Item_55", "Item_210",
                     "NPC_Hit_2", "NPC_Hit_58", "NPC_Killed_2", "NPC_Killed_68",
                     "Zombie_0", "Zombie_130", "Coin_4", "Drip_2", "Camera", "Unlock",
                     "Female_Hit_2", "Player_Hit_2", "Player_Killed", "Roar_2", "Splash_5",
                     "abigail_summon", "dd2_monk_staff_swing_3", "pal_summon",
                     "player_hit_default", "lucyaxe_talk_4", "menu_accept", "fuse",
                 })
        {
            string path = $"res://resources/sounds/{name}.wav";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            AssertObject(LocalAssets.Sound(name)).OverrideFailureMessage($"Failed loading {name}").IsNotNull();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LegacySoundCatalogMirrorsVanillaPlayerRules()
    {
        // Item style 1 rolls Item_1/18/19 (Main.rand.Next(3) mapping).
        static Func<int, int, int> Pick(int value) => (_, _) => value;
        AssertString(VanillaLegacySoundCatalog.Resolve(2, 1, Pick(0))!.Value.Sound).IsEqual("Item_1");
        AssertString(VanillaLegacySoundCatalog.Resolve(2, 1, Pick(1))!.Value.Sound).IsEqual("Item_18");
        AssertString(VanillaLegacySoundCatalog.Resolve(2, 1, Pick(2))!.Value.Sound).IsEqual("Item_19");

        // Item volume + pitch rules from LegacySoundPlayer.PlaySound case 2.
        var item53 = VanillaLegacySoundCatalog.Resolve(2, 53)!.Value;
        AssertString(item53.Sound).IsEqual("Item_53");
        AssertFloat(item53.VolumeScale).IsEqualApprox(0.75f, 0.0001f);
        AssertBool(item53.PitchOffset < 0f && item53.PitchJitter > 0.08f).IsTrue();
        AssertBool(item53.SingleInstance).IsTrue();

        var item55 = VanillaLegacySoundCatalog.Resolve(2, 55)!.Value;
        AssertString(item55.Sound).IsEqual("Item_55");
        AssertFloat(item55.VolumeScale).IsEqualApprox(0.5625f, 0.0001f);
        AssertBool(item55.PitchOffset > 0f).IsTrue();

        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 37)!.Value.VolumeScale).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 52)!.Value.VolumeScale).IsEqualApprox(0.35f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 157)!.Value.VolumeScale).IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 158)!.Value.VolumeScale).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 210)!.Value.VolumeScale).IsEqualApprox(0.35f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 176)!.Value.VolumeScale).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 129)!.Value.VolumeScale).IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(2, 156)!.Value.VolumeScale).IsEqualApprox(0.6f, 0.0001f);

        var item26 = VanillaLegacySoundCatalog.Resolve(2, 26)!.Value;
        AssertFloat(item26.VolumeScale).IsEqualApprox(0.75f, 0.0001f);
        AssertFloat(item26.PitchJitter).IsZero();
        var item169 = VanillaLegacySoundCatalog.Resolve(2, 169)!.Value;
        AssertFloat(item169.PitchOffset).IsEqualApprox(-0.8f, 0.0001f);
        AssertBool(VanillaLegacySoundCatalog.Resolve(2, 0) == null).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(2, 211) == null).IsTrue();

        // Dig/PlayerHit/Item variation pools and NPC hit/kill volume tiers.
        AssertString(VanillaLegacySoundCatalog.Resolve(0, 1, Pick(2))!.Value.Sound).IsEqual("Dig_2");
        AssertString(VanillaLegacySoundCatalog.Resolve(1, 1, Pick(2))!.Value.Sound).IsEqual("Player_Hit_2");
        AssertString(VanillaLegacySoundCatalog.Resolve(14, 542)!.Value.Sound).IsEqual("Zombie_7");
        AssertFloat(VanillaLegacySoundCatalog.Resolve(14, 1)!.Value.VolumeScale).IsEqualApprox(0.4f, 0.0001f);
        AssertString(VanillaLegacySoundCatalog.Resolve(15, 1)!.Value.Sound).IsEqual("Roar_1");
        var forceRoar = VanillaLegacySoundCatalog.Resolve(15, 4)!.Value;
        AssertString(forceRoar.Sound).IsEqual("Roar_1");
        AssertFloat(forceRoar.VolumeScale).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(3, 20)!.Value.VolumeScale).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(4, 61)!.Value.VolumeScale).IsEqualApprox(0.6f, 0.0001f);
        AssertString(VanillaLegacySoundCatalog.Resolve(19, 4, Pick(0))!.Value.Sound).IsEqual("Splash_4");
        AssertFloat(VanillaLegacySoundCatalog.Resolve(19, 4, Pick(0))!.Value.VolumeScale).IsEqualApprox(0.75f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.Resolve(29, 100)!.Value.VolumeScale).IsEqualApprox(0.25f, 0.0001f);
        AssertString(VanillaLegacySoundCatalog.Resolve(38, 1, Pick(4))!.Value.Sound).IsEqual("Coin_4");
        AssertString(VanillaLegacySoundCatalog.Resolve(42, 0)!.Value.Sound).IsEqual("achievement_complete");
        AssertString(VanillaLegacySoundCatalog.Resolve(42, VanillaLegacySoundCatalog.TrackableCount - 1)!.Value.Sound).IsEqual("fuse");
        AssertBool(VanillaLegacySoundCatalog.Resolve(42, -1) == null).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(999, 1) == null).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ItemUseSoundMetadataMatchesVanillaItemCs()
    {
        ModLoader.Initialize();
        var content = ModLoader.Content;
        AssertInt(content.ItemUseSounds.Count).OverrideFailureMessage("Items with vanilla UseSound").IsEqual(993);
        AssertInt(VanillaItemUseSounds.Count).IsEqual(993);

        AssertBool(VanillaItemUseSounds.TryGet("CopperShortsword", out var sword)).IsTrue();
        AssertString(sword.Sound).IsEqual("Item_1");
        AssertInt(sword.Variants).IsEqual(1);

        foreach (var (id, expected) in new[]
                 {
                     ("Meowmere", "Item_1"), ("MagicMirror", "Item_6"), ("LesserHealingPotion", "Item_3"),
                     ("SDMG", "Item_40"), ("StardustDragonStaff", "Item_44"), ("GlacierFang", "Item_210"),
                     ("LeafBlower", "Item_34"), ("AbigailsFlower", "abigail_summon"),
                     ("DD2SquireBetsySword", "dd2_sonic_boom_blade_slash"),
                     ("MonkStaffT1", "dd2_monk_staff_swing"),
                     ("PalworldPetChillet", "pal_summon"),
                     ("DeadCellsBarrelLauncher", "deadcells_barrel_launcher_fire"),
                 })
        {
            AssertBool(VanillaItemUseSounds.TryGet(id, out var info)).OverrideFailureMessage(id).IsTrue();
            AssertString(info.Sound).OverrideFailureMessage(id).IsEqual(expected);
        }

        // Items with UseSound = null in Item.cs must not gain a fabricated sound.
        foreach (string id in new[] { "Zenith", "LastPrism", "Torch", "DirtBlock" })
            AssertBool(VanillaItemUseSounds.TryGet(id, out _)).OverrideFailureMessage(id).IsFalse();

        static int Two(int min, int max) => 2;
        var sw = VanillaItemUseSounds.Resolve("DD2SquireBetsySword", Two)!.Value;
        AssertString(sw.Sound).IsEqual("dd2_sonic_boom_blade_slash_2");
        AssertFloat(sw.VolumeScale).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(sw.PitchJitter).IsEqualApprox(0.06f, 0.0001f);
        AssertString(VanillaItemUseSounds.Resolve("MonkStaffT1", Two)!.Value.Sound).IsEqual("dd2_monk_staff_swing_2");
        AssertFloat(VanillaItemUseSounds.Resolve("PalworldPetChillet")!.Value.VolumeScale).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(VanillaItemUseSounds.Resolve("LeafBlower")!.Value.VolumeScale).IsEqualApprox(0.13f, 0.0001f);

        static int One(int min, int max) => 1;
        AssertString(VanillaItemUseSounds.Resolve("CopperShortsword", One)!.Value.Sound).IsEqual("Item_18");

        var missing = new List<string>();
        foreach (var (id, info) in content.ItemUseSounds)
        {
            if (info.Sound.StartsWith("Item_", StringComparison.Ordinal))
            {
                if (!ResourceLoader.Exists($"res://resources/sounds/{info.Sound}.wav"))
                    missing.Add($"{id}:{info.Sound}");
                continue;
            }
            for (int i = 0; i < info.Variants; i++)
            {
                string sound = info.Variants > 1 ? $"{info.Sound}_{i}" : info.Sound;
                if (!ResourceLoader.Exists($"res://resources/sounds/{sound}.wav"))
                    missing.Add($"{id}:{sound}");
            }
        }
        if (missing.Count > 0)
            AssertInt(missing.Count).OverrideFailureMessage(string.Join(", ", missing)).IsZero();
        else
            AssertInt(missing.Count).IsZero();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AmbientLayerWeightsMatchVanillaMainUpdateAudio()
    {
        // Main.UpdateAudio case 28: num10=0.5, num11=clamp(cloudAlpha/9*10*0.5+0.5)*shimmer*atmo^4.
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 0f,
        })).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 0.5f,
        })).IsEqualApprox(0.7777778f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 0.9f,
        })).IsEqualApprox(1f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 1f,
        })).IsEqualApprox(1f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 0.5f,
            ShimmerAlpha = 0.5f,
        })).IsEqualApprox(0.3888889f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeRainWeight(new AmbientLayerContext
        {
            CloudAlpha = 0.5f,
            Atmo = 0.5f,
        })).IsEqualApprox(0.0486111f, 0.0001f);

        // Main.UpdateAudio case 45: num6=0.7, base=(|wind|*0.7+0.3) clamped<=1, *0.9 * shimmer * atmo^4.
        AssertFloat(VanillaAmbientAudio.ComputeWindWeight(new AmbientLayerContext
        {
            WindSpeedCurrent = 0.4f,
        })).IsEqualApprox(0.522f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeWindWeight(new AmbientLayerContext
        {
            WindSpeedCurrent = -0.8f,
        })).IsEqualApprox(0.774f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeWindWeight(new AmbientLayerContext
        {
            WindSpeedCurrent = 1.25f,
        })).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeWindWeight(new AmbientLayerContext
        {
            WindSpeedCurrent = 0.8f,
            ShimmerAlpha = 0.5f,
        })).IsEqualApprox(0.387f, 0.0001f);
        AssertFloat(VanillaAmbientAudio.ComputeWindWeight(new AmbientLayerContext
        {
            WindSpeedCurrent = 0.8f,
            Atmo = 0.5f,
        })).IsEqualApprox(0.048375f, 0.0001f);

        // SceneMetrics.ZoneRain && !ZoneSnow; ZoneRain is cancelled by sandstorms/underground.
        AssertBool(VanillaAmbientAudio.ShouldPlayRainAmbience(new AmbientLayerContext
        {
            InRain = true,
            CloudAlpha = 0.5f,
            SurfaceAtmospherics = true,
        })).IsTrue();
        AssertBool(VanillaAmbientAudio.ShouldPlayRainAmbience(new AmbientLayerContext
        {
            InRain = true,
            InSnowZone = true,
        })).IsFalse();
        AssertBool(VanillaAmbientAudio.ShouldPlayRainAmbience(new AmbientLayerContext
        {
            InRain = true,
            Sandstorm = true,
        })).IsFalse();
        AssertBool(VanillaAmbientAudio.ShouldPlayRainAmbience(new AmbientLayerContext
        {
            InRain = true,
            SurfaceAtmospherics = false,
        })).IsFalse();
        AssertBool(VanillaAmbientAudio.ShouldPlayRainAmbience(new AmbientLayerContext
        {
            InRain = false,
        })).IsFalse();

        // |windSpeedCurrent| >= 20/50 = 0.4 && SceneMetrics.SurfaceAtmospherics.
        AssertFloat(VanillaAmbientAudio.WindActivationThreshold).IsEqualApprox(0.4f, 0.0001f);
        AssertBool(VanillaAmbientAudio.ShouldPlayWindAmbience(new AmbientLayerContext
        {
            WindSpeedCurrent = 0.4f,
        })).IsTrue();
        AssertBool(VanillaAmbientAudio.ShouldPlayWindAmbience(new AmbientLayerContext
        {
            WindSpeedCurrent = -0.4f,
        })).IsTrue();
        AssertBool(VanillaAmbientAudio.ShouldPlayWindAmbience(new AmbientLayerContext
        {
            WindSpeedCurrent = 0.399f,
        })).IsFalse();
        AssertBool(VanillaAmbientAudio.ShouldPlayWindAmbience(new AmbientLayerContext
        {
            WindSpeedCurrent = 1.25f,
            SurfaceAtmospherics = false,
        })).IsFalse();
    }

    [TestCase]
    public void MusicRoutingTownAndStormFollowVanillaPriority()
    {
        static int Cue(MusicRouteContext context) => SoundManager.SelectMusicCue(context);

        // Vanilla Main.UpdateAudio_DecideOnNewMusic flag23: town music (46/47)
        // applies below the surface regardless of local weather/blood moon,
        // except in a graveyard.
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Underground,
            Town = true,
            Minutes = 600,
        })).OverrideFailureMessage("Underground town day").IsEqual(46);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Cavern,
            Town = true,
            Rain = true,
            Storm = true,
            WindyDay = true,
            Minutes = 600,
        })).OverrideFailureMessage("Underground town day ignores weather").IsEqual(46);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Underground,
            Town = true,
            IsNight = true,
            BloodMoon = true,
            Rain = true,
            Storm = true,
        })).OverrideFailureMessage("Underground town night ignores blood moon/weather").IsEqual(47);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Underworld,
            Town = true,
            Minutes = 600,
        })).OverrideFailureMessage("Town check precedes underworld branch").IsEqual(46);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Underground,
            Town = true,
            Graveyard = true,
            Minutes = 600,
        })).OverrideFailureMessage("Graveyard overrides town").IsEqual(53);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Hallow",
            Depth = DepthLayer.Underground,
            Town = true,
            Minutes = 600,
        })).OverrideFailureMessage("Town precedes underground Hallow").IsEqual(46);

        // Surface town weather rules: clear day is 46, windy day falls through
        // to WindyDay (44), rainy day to Rain (19), and blood-moon night to 2.
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            Town = true,
            Minutes = 600,
        })).IsEqual(46);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            Town = true,
            WindyDay = true,
            Minutes = 600,
        })).OverrideFailureMessage("Windy day town falls through to 44").IsEqual(44);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            Town = true,
            Rain = true,
            Minutes = 600,
        })).OverrideFailureMessage("Rainy surface town falls through to 19").IsEqual(19);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            Town = true,
            IsNight = true,
        })).IsEqual(47);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            Town = true,
            IsNight = true,
            BloodMoon = true,
        })).OverrideFailureMessage("Surface blood-moon town falls through to 2").IsEqual(2);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Ocean",
            Depth = DepthLayer.Surface,
            Town = true,
            Minutes = 600,
        })).OverrideFailureMessage("Clear daytime ocean town is 46").IsEqual(46);

        // Vanilla _shouldUseStormMusic precedes Ocean and the shared day/night
        // branches (blood moon still wins inside the storm branch).
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
        })).OverrideFailureMessage("Night forest storm").IsEqual(52);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
            Rain = true,
        })).OverrideFailureMessage("Night forest storm+rain").IsEqual(52);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Forest",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
            BloodMoon = true,
        })).OverrideFailureMessage("Night blood-moon storm").IsEqual(2);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Ocean",
            Depth = DepthLayer.Surface,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Day ocean storm").IsEqual(52);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Ocean",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
        })).OverrideFailureMessage("Night ocean storm").IsEqual(52);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Ocean",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
            BloodMoon = true,
        })).OverrideFailureMessage("Night ocean blood-moon storm").IsEqual(2);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Ocean",
            Depth = DepthLayer.Surface,
            Rain = true,
            Minutes = 600,
        })).OverrideFailureMessage("Non-storm ocean rain stays Ocean music").IsEqual(22);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Hallow",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
        })).OverrideFailureMessage("Night Hallow storm").IsEqual(52);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Hallow",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Rain = true,
        })).OverrideFailureMessage("Night Hallow rain").IsEqual(19);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Hallow",
            Depth = DepthLayer.Underground,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Underground Hallow precedes storm").IsEqual(11);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Jungle",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
        })).OverrideFailureMessage("Night surface Jungle storm").IsEqual(52);

        // Biomes earlier than the shared storm branch keep their own cue.
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Snow",
            Depth = DepthLayer.Surface,
            IsNight = true,
            Storm = true,
        })).OverrideFailureMessage("Snow precedes storm").IsEqual(14);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Snow",
            Depth = DepthLayer.Underground,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Underground Snow precedes storm").IsEqual(20);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Desert",
            Depth = DepthLayer.Surface,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Desert precedes storm").IsEqual(21);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Desert",
            Depth = DepthLayer.Underground,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Underground Desert precedes storm").IsEqual(61);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Corruption",
            Depth = DepthLayer.Surface,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Corruption surface precedes storm").IsEqual(8);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Corruption",
            Depth = DepthLayer.Underground,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Corruption underground precedes storm").IsEqual(10);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Crimson",
            Depth = DepthLayer.Surface,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Crimson surface precedes storm").IsEqual(16);
        AssertInt(Cue(new MusicRouteContext
        {
            Biome = "Crimson",
            Depth = DepthLayer.Underground,
            Storm = true,
            Minutes = 600,
        })).OverrideFailureMessage("Crimson underground precedes storm").IsEqual(33);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LegacyThunderResearchTypesAndAmbientVolumeListMatchVanilla()
    {
        static Func<int, int, int> Pick(int value) => (_, _) => value;

        AssertString(VanillaLegacySoundCatalog.Resolve(43, 0, Pick(0))!.Value.Sound).IsEqual("Thunder_0");
        AssertString(VanillaLegacySoundCatalog.Resolve(43, 0, Pick(5))!.Value.Sound).IsEqual("Thunder_5");
        AssertFloat(VanillaLegacySoundCatalog.Resolve(43, 0, Pick(3))!.Value.PitchJitter)
            .IsEqualApprox(0.10f, 0.0001f);
        AssertString(VanillaLegacySoundCatalog.Resolve(63, 0, Pick(1))!.Value.Sound).IsEqual("Research_1");
        AssertString(VanillaLegacySoundCatalog.Resolve(63, 0, Pick(3))!.Value.Sound).IsEqual("Research_3");
        AssertString(VanillaLegacySoundCatalog.Resolve(64, 0, Pick(2))!.Value.Sound).IsEqual("Research_0");
        AssertFloat(VanillaLegacySoundCatalog.Resolve(63, 0, Pick(3))!.Value.PitchJitter).IsZero();
        AssertFloat(VanillaLegacySoundCatalog.Resolve(64, 0, Pick(2))!.Value.PitchJitter).IsZero();

        for (int i = 0; i < 6; i++)
            AssertBool(ResourceLoader.Exists($"res://resources/sounds/Thunder_{i}.wav"))
                .OverrideFailureMessage($"Missing Thunder_{i}.wav").IsTrue();
        for (int i = 0; i < 4; i++)
            AssertBool(ResourceLoader.Exists($"res://resources/sounds/Research_{i}.wav"))
                .OverrideFailureMessage($"Missing Research_{i}.wav").IsTrue();

        // Exact LegacySoundPlayer.DoesSoundScaleWithAmbientVolume type set.
        foreach (int type in new[] { 30, 31, 32, 33, 34, 35, 39, 43, 44, 45, 46, 67, 68, 69 })
            AssertBool(VanillaLegacySoundCatalog.DoesSoundScaleWithAmbientVolume(type))
                .OverrideFailureMessage($"Type {type} should scale with ambient volume").IsTrue();
        foreach (int type in new[] { 0, 2, 19, 29, 36, 42, 47, 62, 63, 64, 65, 66 })
            AssertBool(VanillaLegacySoundCatalog.DoesSoundScaleWithAmbientVolume(type))
                .OverrideFailureMessage($"Type {type} should scale with sound volume").IsFalse();
    }

    [TestCase]
    public void DirectNamedAmbientSfxClassificationMatchesSoundIdAmbientStyles()
    {
        for (int i = 0; i < 6; i++)
            AssertBool(SoundManager.IsAmbientSoundName($"Thunder_{i}"))
                .OverrideFailureMessage($"Thunder_{i} is vanilla ambient Thunder").IsTrue();
        foreach (string name in new[]
                 {
                     "blizzard_inside_building_loop", "blizzard_strong_loop",
                     "liquids_honey_water_0", "liquids_honey_water_1", "liquids_honey_water_2",
                     "liquids_honey_lava_0", "liquids_honey_lava_1", "liquids_honey_lava_2",
                     "liquids_water_lava_0", "liquids_water_lava_1", "liquids_water_lava_2",
                 })
            AssertBool(SoundManager.IsAmbientSoundName(name)).OverrideFailureMessage(name).IsTrue();
        foreach (string name in new[]
                 {
                     "", "Dig_0", "Item_1", "Zombie_10", "Splash_4", "Menu_Tick",
                     "achievement_complete", "dd2_betsy_death_0", "Thunder", "liquids_other",
                 })
            AssertBool(SoundManager.IsAmbientSoundName(name)).OverrideFailureMessage($"name='{name}'").IsFalse();
    }

    [TestCase]
    public void MusicRoutingRainbowBoulderAndFrostLegionFollowVanillaPriority()
    {
        static int Cue(MusicRouteContext context) => SoundManager.SelectMusicCue(context);

        // Main.ShouldPlayRainbowBoulderMusic -> 102, then 103 after the start completion flag.
        AssertInt(Cue(new MusicRouteContext { RainbowBoulderActive = true }))
            .OverrideFailureMessage("Rainbow Boulder start").IsEqual(102);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            RainbowBoulderStartFinished = true,
        })).OverrideFailureMessage("Rainbow Boulder loop after start").IsEqual(103);
        AssertInt(Cue(new MusicRouteContext { RainbowBoulderStartFinished = true }))
            .OverrideFailureMessage("Finished flag without active event is ignored").IsEqual(1);

        // Rainbow Boulder follows boss checks and precedes Pirate/Goblin/Old Ones.
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            ActiveInvasion = "PirateInvasion",
        })).OverrideFailureMessage("Rainbow precedes Pirate Invasion").IsEqual(102);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            RainbowBoulderStartFinished = true,
            ActiveInvasion = "GoblinArmy",
        })).OverrideFailureMessage("Rainbow 103 precedes Goblin Army").IsEqual(103);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            ActiveInvasion = "OldOnesArmy",
        })).OverrideFailureMessage("Rainbow precedes Old One's Army").IsEqual(102);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            Bosses = new[] { "Deerclops" },
        })).OverrideFailureMessage("Deerclops precedes Rainbow Boulder").IsEqual(90);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            Bosses = new[] { "MoonLord" },
        })).OverrideFailureMessage("Moon Lord precedes Rainbow Boulder").IsEqual(38);
        AssertInt(Cue(new MusicRouteContext
        {
            RainbowBoulderActive = true,
            ActiveInvasion = "FrostLegion",
        })).OverrideFailureMessage("Frost Legion flag4 precedes Rainbow Boulder").IsEqual(13);

        // Frost Legion (flag4 -> 13) shares Brain of Cthulhu's rung and precedes
        // Golem, Skeletron, Queen Bee, Queen Slime, Eater of Worlds and Deerclops.
        foreach (string boss in new[]
                 {
                     "Golem", "Skeletron", "QueenBee", "QueenSlime", "EaterOfWorlds", "Deerclops",
                 })
        {
            AssertInt(Cue(new MusicRouteContext
            {
                ActiveInvasion = "FrostLegion",
                Bosses = new[] { boss },
            })).OverrideFailureMessage($"Frost Legion should precede {boss}").IsEqual(13);
        }
        AssertInt(Cue(new MusicRouteContext
        {
            ActiveInvasion = "FrostLegion",
            Bosses = new[] { "Plantera" },
        })).OverrideFailureMessage("Plantera still precedes Frost Legion").IsEqual(24);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void KiteCatalogMatchesVanillaItemsSpritesAndFrames()
    {
        AssertInt(KiteCatalog.Count).IsEqual(24);
        var expected = new (string ItemId, int ProjectileId, int Frames)[]
        {
            ("KiteBlue", 766, 4), ("KiteBlueAndYellow", 767, 4),
            ("KiteRed", 768, 4), ("KiteRedAndYellow", 769, 4), ("KiteYellow", 770, 4),
            ("KiteWyvern", 771, 1), ("KiteBoneSerpent", 822, 1),
            ("KiteWorldFeeder", 823, 1), ("KiteBunny", 824, 4),
            ("KitePigron", 826, 3), ("KiteManEater", 827, 1),
            ("KiteJellyfishBlue", 828, 2), ("KiteJellyfishPink", 829, 2),
            ("KiteShark", 830, 1), ("KiteSandShark", 838, 1),
            ("KiteBunnyCorrupt", 839, 4), ("KiteBunnyCrimson", 840, 4),
            ("KiteGoldfish", 843, 1), ("KiteAngryTrapper", 844, 1),
            ("KiteKoi", 845, 1), ("KiteCrawltipede", 846, 1),
            ("KiteSpectrum", 850, 1), ("KiteWanderingEye", 852, 1),
            ("KiteUnicorn", 853, 4),
        };
        foreach (var entry in expected)
        {
            AssertBool(KiteCatalog.TryGet(entry.ItemId, out var def))
                .OverrideFailureMessage($"Missing kite catalog entry {entry.ItemId}").IsTrue();
            AssertInt(def.VanillaProjectileId).IsEqual(entry.ProjectileId);
            AssertInt(def.SpriteFrames).IsEqual(entry.Frames);
            string sprite = KiteCatalog.SpriteName(def);
            AssertString(sprite).IsEqual($"Projectile_{entry.ProjectileId}");
            AssertBool(ResourceLoader.Exists($"res://resources/images/{sprite}.png"))
                .OverrideFailureMessage($"Missing imported kite sprite {sprite}.png").IsTrue();
        }
        AssertBool(KiteCatalog.TryGet("KiteBlue", out var blue)).IsTrue();
        AssertString(KiteCatalog.SpriteName(blue)).IsEqual("Projectile_766");
        AssertBool(KiteCatalog.TryGet("NotAKite", out _)).IsFalse();
        AssertFloat(KiteProjectile.ComputeKiteSoundPitch(KiteProjectile.MinLineLengthPx))
            .IsEqualApprox(0.06f, 0.0001f);
        AssertFloat(KiteProjectile.ComputeKiteSoundPitch(KiteProjectile.MaxLineLengthPx))
            .IsEqualApprox(-0.06f, 0.0001f);
    }

    [TestCase]
    public void RainbowOreScanInsetScalesWithWorldCompression()
    {
        // Vanilla Rectangle.Inflate(-40,-40) scaled to compressed 3D voxels:
        // horizontal width = MacroHalfX*2 / 4200 (Small 240, Medium 360, Large 480);
        // vertical span / maxTilesY (Small 660/1200, Medium 852/1800, Large 1044/2400).
        AssertInt(MagicProjectile.SmartBounceWorldEdgeInsetTiles).IsEqual(40);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 240f / 4200f)).IsEqual(2);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 360f / 4200f)).IsEqual(3);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 480f / 4200f)).IsEqual(5);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 660f / 1200f)).IsEqual(22);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 852f / 1800f)).IsEqual(19);
        AssertInt(MagicProjectile.ScaleVanillaTilesToVoxels(40, 1044f / 2400f)).IsEqual(17);
        AssertInt(MagicProjectile.ComputeWorldEdgeInsetXZVoxels()).IsEqual(3);
        AssertInt(MagicProjectile.ComputeWorldEdgeInsetYVoxels()).IsEqual(19);
    }

    [TestCase]
    public void LegacyDynamicPitchStarGameAndMoonLordCryDistanceRules()
    {
        static Func<int, int, int> Pick(int value) => (_, _) => value;

        foreach (int instrumentStyle in new[] { 26, 35, 47 })
        {
            var dynamicPitch = VanillaLegacySoundCatalog.Resolve(
                2, instrumentStyle, null, musicPitch: 0.33f)!.Value;
            AssertString(dynamicPitch.Sound).IsEqual($"Item_{instrumentStyle}");
            AssertFloat(dynamicPitch.VolumeScale).IsEqualApprox(0.75f, 0.0001f);
            AssertFloat(dynamicPitch.PitchOffset).IsEqualApprox(0.33f, 0.0001f);
            AssertFloat(dynamicPitch.PitchJitter).IsZero();

            var defaultPitch = VanillaLegacySoundCatalog.Resolve(2, instrumentStyle)!.Value;
            AssertFloat(defaultPitch.PitchOffset).IsZero();
            AssertFloat(defaultPitch.PitchJitter).IsZero();
        }

        var kite = VanillaLegacySoundCatalog.Resolve(
            2, 192, null, kiteSoundPitch: -0.06f)!.Value;
        AssertString(kite.Sound).IsEqual("Item_192");
        AssertFloat(kite.VolumeScale).IsEqualApprox(1f, 0.0001f);
        AssertFloat(kite.PitchOffset).IsEqualApprox(-0.06f, 0.0001f);
        AssertFloat(kite.PitchJitter).IsZero();
        AssertBool(kite.RestartPrevious).IsTrue();

        // Main.starGame branches for legacy type 37 (Item_57/58) and 38 (Coin_0..4).
        var normalStar = VanillaLegacySoundCatalog.Resolve(37, 1, Pick(57))!.Value;
        AssertString(normalStar.Sound).IsEqual("Item_57");
        AssertFloat(normalStar.VolumeScale).IsEqualApprox(0.05f, 0.0001f);
        var starGameItem = VanillaLegacySoundCatalog.Resolve(37, 1, Pick(57), starGame: true)!.Value;
        AssertString(starGameItem.Sound).IsEqual("Item_57");
        AssertFloat(starGameItem.VolumeScale).IsEqualApprox(0.15f, 0.0001f);
        var normalCoin = VanillaLegacySoundCatalog.Resolve(38, 1, Pick(4))!.Value;
        AssertString(normalCoin.Sound).IsEqual("Coin_4");
        AssertFloat(normalCoin.VolumeScale).IsEqualApprox(1f, 0.0001f);
        var starGameCoin = VanillaLegacySoundCatalog.Resolve(38, 1, Pick(4), starGame: true)!.Value;
        AssertFloat(starGameCoin.VolumeScale).IsEqualApprox(0.15f, 0.0001f);

        // Legacy type 41 NPC_Killed_10 overrides volume with 1/(1 + vanilla pixel distance).
        AssertFloat(VanillaLegacySoundCatalog.MoonLordCryVolumeScale(0f)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.MoonLordCryVolumeScale(99f)).IsEqualApprox(0.01f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.MoonLordCryVolumeScale(999f)).IsEqualApprox(0.001f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.MoonLordCryVolumeScale(-5f)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(VanillaLegacySoundCatalog.VanillaPixelsPerWorldUnit).IsEqualApprox(32f, 0.0001f);
        Vector3 playerCenter = new(2f, 5f, -3f);
        Vector3 topLeft = SoundManager.ComputeVanillaPlayerTopLeftWorld(playerCenter);
        AssertFloat(SoundManager.ComputeVanilla2DTopLeftDistancePixels(topLeft, playerCenter))
            .IsEqualApprox(0f, 0.0001f);
        AssertFloat(SoundManager.ComputeVanilla2DTopLeftDistancePixels(playerCenter, playerCenter))
            .IsEqualApprox(MathF.Sqrt(541f), 0.0001f);
        AssertFloat(SoundManager.ComputeVanilla2DTopLeftDistancePixels(
            topLeft + new Vector3(0f, 0f, 100f / 32f), playerCenter))
            .IsEqualApprox(0f, 0.0001f);
        AssertFloat(SoundManager.ComputeVanilla2DTopLeftDistancePixels(
            topLeft + new Vector3(100f / 32f, 0f, 0f), playerCenter))
            .IsEqualApprox(100f, 0.0001f);
    }

    [TestCase]
    public void LegacyRestartPreviousFlagsMatchVanillaItemAndHitRules()
    {
        static Func<int, int, int> Pick(int value) => (_, _) => value;

        var item5 = VanillaLegacySoundCatalog.Resolve(2, 5)!.Value;
        AssertBool(item5.RestartPrevious).OverrideFailureMessage("Default item style stops previous").IsTrue();
        foreach (int overlapStyle in new[] { 9, 10, 24, 26, 34, 43, 103, 156, 162, 205 })
            AssertBool(VanillaLegacySoundCatalog.Resolve(2, overlapStyle)!.Value.RestartPrevious)
                .OverrideFailureMessage($"Item style {overlapStyle} should allow overlap").IsFalse();
        var item53 = VanillaLegacySoundCatalog.Resolve(2, 53)!.Value;
        AssertBool(item53.SingleInstance).IsTrue();
        AssertBool(item53.RestartPrevious).IsFalse();
        var item47 = VanillaLegacySoundCatalog.Resolve(47, 0)!.Value;
        AssertString(item47.Sound).IsEqual("Item_133");
        AssertBool(item47.RestartPrevious).IsTrue();
        AssertString(item47.RestartGroup).IsEqual("Item_133_138");
        var item53Type = VanillaLegacySoundCatalog.Resolve(53, 0)!.Value;
        AssertString(item53Type.Sound).IsEqual("Item_139");
        AssertBool(item53Type.RestartPrevious).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(0, 1, Pick(0))!.Value.RestartPrevious).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(1, 1, Pick(0))!.Value.RestartPrevious).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(3, 1)!.Value.RestartPrevious).IsTrue();
        var npcHit57 = VanillaLegacySoundCatalog.Resolve(3, 57)!.Value;
        AssertBool(npcHit57.SingleInstance).IsTrue();
        AssertBool(npcHit57.RestartPrevious).IsFalse();
        AssertBool(VanillaLegacySoundCatalog.Resolve(4, 1)!.Value.RestartPrevious).IsFalse();
    }

    [TestCase]
    public void LegacyRestartPreviousAndBlockingFlagsCoverAllLegacyCases()
    {
        static int First(int lo, int _) => lo;
        foreach (int restartType in new[] { 0, 1, 5, 6, 7, 8, 9, 10, 11, 12, 13, 16, 17, 20, 21, 22, 23, 40, 43, 63, 64 })
        {
            var res = VanillaLegacySoundCatalog.Resolve(restartType, 1, First)!.Value;
            AssertBool(res.RestartPrevious)
                .OverrideFailureMessage($"Legacy type {restartType} ({res.Sound}) stops/restarts its previous instance")
                .IsTrue();
        }
        foreach (int overlapType in new[] { 4, 14, 15, 18, 19, 24, 25, 26, 27, 29, 30, 31, 36, 37, 38, 39, 41, 42, 44, 45, 46 })
        {
            var res = VanillaLegacySoundCatalog.Resolve(overlapType, 1, First)!.Value;
            AssertBool(res.RestartPrevious)
                .OverrideFailureMessage($"Legacy type {overlapType} ({res.Sound}) does not restart a previous instance")
                .IsFalse();
        }
        // Player/non-item categories reset per chosen random variant, matching the
        // SoundInstance array slots (e.g. SoundInstanceDig[index], Thunder[index]).
        AssertString(VanillaLegacySoundCatalog.Resolve(0, 1, (_, _) => 2)!.Value.Sound).IsEqual("Dig_2");
        AssertString(VanillaLegacySoundCatalog.Resolve(20, 1, (_, _) => 2)!.Value.Sound).IsEqual("Female_Hit_2");
        AssertString(VanillaLegacySoundCatalog.Resolve(21, 1, (_, _) => 2)!.Value.Sound).IsEqual("Tink_2");
        AssertString(VanillaLegacySoundCatalog.Resolve(43, 1, (_, _) => 5)!.Value.Sound).IsEqual("Thunder_5");
        AssertString(VanillaLegacySoundCatalog.Resolve(63, 1, (_, _) => 3)!.Value.Sound).IsEqual("Research_3");
        AssertBool(VanillaLegacySoundCatalog.Resolve(4, 10)!.Value.SingleInstance).IsTrue();
        AssertBool(VanillaLegacySoundCatalog.Resolve(4, 10)!.Value.RestartPrevious).IsFalse();
    }

    [TestCase]
    public void LegacySingleInstanceFlagsAndGroupsMatchVanillaChecks()
    {
        static Func<int, int, int> Pick(int value) => (_, _) => value;

        AssertBool(VanillaLegacySoundCatalog.Resolve(32, 77)!.Value.SingleInstance)
            .OverrideFailureMessage("Zombie style 32 checks SoundInstanceZombie[style].Playing").IsTrue();
        var zombie65 = VanillaLegacySoundCatalog.Resolve(65, 0, Pick(115))!.Value;
        AssertString(zombie65.Sound).IsEqual("Zombie_115");
        AssertBool(zombie65.SingleInstance).IsTrue();
        AssertString(zombie65.SingleInstanceGroup).IsEqual("Zombie_115_117");
        var zombie66 = VanillaLegacySoundCatalog.Resolve(66, 0, Pick(123))!.Value;
        AssertString(zombie66.Sound).IsEqual("Zombie_123");
        AssertBool(zombie66.SingleInstance).IsTrue();
        AssertString(zombie66.SingleInstanceGroup).IsEqual("Zombie_121_123");
        // Non-single legacy styles keep default false/null group.
        var item1 = VanillaLegacySoundCatalog.Resolve(2, 1, Pick(0))!.Value;
        AssertBool(item1.SingleInstance).IsFalse();
        AssertString(item1.SingleInstanceGroup ?? string.Empty).IsEqual(string.Empty);
        var item53 = VanillaLegacySoundCatalog.Resolve(2, 53)!.Value;
        AssertBool(item53.SingleInstance).IsTrue();
        AssertString(item53.SingleInstanceGroup ?? string.Empty).IsEqual(string.Empty);

        // Splash (type 19): each style suppresses itself while playing; styles 4/5
        // share SoundInstanceSplash[4]/[5] mutual exclusion in vanilla.
        foreach (int splashStyle in new[] { 0, 1, 2, 3 })
        {
            var splash = VanillaLegacySoundCatalog.Resolve(19, splashStyle)!.Value;
            AssertBool(splash.SingleInstance)
                .OverrideFailureMessage($"Splash style {splashStyle} suppresses repeats while playing").IsTrue();
            AssertString(splash.SingleInstanceGroup ?? string.Empty).IsEqual(string.Empty);
        }
        foreach (int splashStyle in new[] { 4, 5 })
        {
            var splash = VanillaLegacySoundCatalog.Resolve(19, splashStyle)!.Value;
            AssertBool(splash.SingleInstance).IsTrue();
            AssertString(splash.SingleInstanceGroup).IsEqual("Splash_4_5");
        }

        // Owl (type 46): vanilla checks Zombie_110/111 playing before rolling.
        int[] normalValues = { 111, 1 };
        int normalIndex = 0;
        int NextNormal(int lo, int _) => normalValues[normalIndex++];
        var normalOwl = VanillaLegacySoundCatalog.Resolve(46, 1, NextNormal)!.Value;
        AssertString(normalOwl.Sound).IsEqual("Zombie_111");
        AssertBool(normalOwl.SingleInstance).IsTrue();
        AssertString(normalOwl.SingleInstanceGroup).IsEqual("Zombie_110_111");
        AssertString(normalOwl.BlockedBySingleInstanceGroup ?? string.Empty).IsEqual(string.Empty);

        int[] rareValues = { 110, 0, 0 };
        int rareIndex = 0;
        int NextRare(int lo, int _) => rareValues[rareIndex++];
        var rareOwl = VanillaLegacySoundCatalog.Resolve(46, 1, NextRare)!.Value;
        AssertString(rareOwl.Sound).IsEqual("Zombie_114");
        AssertBool(rareOwl.SingleInstance).IsFalse();
        AssertString(rareOwl.BlockedBySingleInstanceGroup).IsEqual("Zombie_110_111");

        int[] rare112Values = { 111, 0, 1, 1 };
        int rare112Index = 0;
        int NextRare112(int lo, int _) => rare112Values[rare112Index++];
        var rare112Owl = VanillaLegacySoundCatalog.Resolve(46, 1, NextRare112)!.Value;
        AssertString(rare112Owl.Sound).IsEqual("Zombie_112");
        AssertBool(rare112Owl.SingleInstance).IsFalse();
        AssertString(rare112Owl.BlockedBySingleInstanceGroup).IsEqual("Zombie_110_111");
    }

    [TestCase]
    public void MoonLordCountdownMusicGainMatchesVanillaMainUpdateAudio()
    {
        // Main.UpdateAudio lines 9944-9957: (countdown/max)^2 above 20%,
        // then 0 for the final 20% (<= 720 of 3600 ticks).
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(0)).IsEqual(1f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(-1)).IsEqual(1f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(3600)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(3000)).IsEqualApprox(0.6944444f, 0.0001f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(1800)).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(721)).IsEqualApprox(0.0401111f, 0.0001f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(720)).IsEqual(0f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(1)).IsEqual(0f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(250, 1000)).IsEqualApprox(0.0625f, 0.0001f);
        AssertFloat(SoundManager.ComputeMoonLordCountdownGain(200, 1000)).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TitleMusicStylePersistsThroughGameSettings()
    {
        int original = GameSettings.TitleMusicStyle;
        try
        {
            foreach (int style in new[] { 1, 2, 3, 0 })
            {
                GameSettings.TitleMusicStyle = style;
                GameSettings.Save();
                GameSettings.TitleMusicStyle = 99;
                GameSettings.Load();
                AssertInt(GameSettings.TitleMusicStyle)
                    .OverrideFailureMessage($"TitleMusicStyle round-trip for {style}")
                    .IsEqual(style);
            }
        }
        finally
        {
            GameSettings.TitleMusicStyle = original;
            GameSettings.Save();
        }
    }

    [TestCase]
    public void SoundIdLegacyStyleMetadataMatchesVanillaSoundIdTable()
    {
        AssertInt(VanillaSoundIdStyles.Count).IsEqual(506);

        var scream = VanillaSoundIdStyles.Get("DeerclopsScream");
        AssertInt(scream.SoundId).IsEqual(42);
        AssertInt(scream.BaseStyle).IsEqual(243);
        AssertInt(scream.Variations).IsEqual(3);
        AssertFloat(scream.Volume).IsEqualApprox(1f, 0.0001f);
        AssertFloat(scream.PitchVariance).IsEqual(0f);
        AssertString(scream.SoundType).IsEqual("Sound");
        AssertString(VanillaLegacySoundCatalog.TrackableSoundName(scream.BaseStyle))
            .IsEqual("deerclops_scream_0");
        AssertString(VanillaLegacySoundCatalog.TrackableSoundName(scream.BaseStyle + 2))
            .IsEqual("deerclops_scream_2");

        var ice = VanillaSoundIdStyles.Get("DeerclopsIceAttack");
        AssertFloat(ice.Volume).IsEqualApprox(0.1f, 0.0001f);
        AssertInt(ice.Variations).IsEqual(3);
        AssertFloat(VanillaSoundIdStyles.Get("DeerclopsRubbleAttack").Volume)
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(VanillaSoundIdStyles.Get("DeerclopsStep").Volume)
            .IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(VanillaSoundIdStyles.Get("DeerclopsHit").Volume)
            .IsEqualApprox(0.3f, 0.0001f);

        var scare = VanillaSoundIdStyles.Get("StatueMimicScare");
        AssertInt(scare.BaseStyle).IsEqual(312);
        AssertFloat(scare.Volume).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(scare.PitchVariance).IsEqualApprox(0.1f, 0.0001f);
        var jump = VanillaSoundIdStyles.Get("StatueMimicJump");
        AssertFloat(jump.Volume).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(jump.PitchVariance).IsEqualApprox(0.1f, 0.0001f);
        var laugh = VanillaSoundIdStyles.Get("StatueMimicLaugh");
        AssertInt(laugh.Variations).IsEqual(3);
        AssertFloat(laugh.Volume).IsEqualApprox(0.8f, 0.0001f);

        var chesterOpen = VanillaSoundIdStyles.Get("ChesterOpen");
        AssertInt(chesterOpen.BaseStyle).IsEqual(251);
        AssertInt(chesterOpen.Variations).IsEqual(2);
        AssertFloat(chesterOpen.Volume).IsEqual(1f);
        AssertFloat(chesterOpen.PitchVariance).IsEqual(0f);
        AssertInt(VanillaSoundIdStyles.Get("ChesterClose").Variations).IsEqual(2);

        AssertFloat(VanillaSoundIdStyles.Get("PalSummon").Volume)
            .IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(VanillaSoundIdStyles.Get("PalFoxparksAttack").Volume)
            .IsEqualApprox(0.18f, 0.0001f);
        AssertFloat(VanillaSoundIdStyles.Get("PalCattivaPain").Volume)
            .IsEqualApprox(0.35f, 0.0001f);

        var flameburst = VanillaSoundIdStyles.Get("DD2_FlameburstTowerShot");
        AssertInt(flameburst.MaxInstances).IsEqual(6);
        AssertInt(flameburst.Variations).IsEqual(3);
        var sonic = VanillaSoundIdStyles.Get("DD2_SonicBoomBladeSlash");
        AssertFloat(sonic.Volume).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(sonic.PitchVariance).IsEqualApprox(0.06f, 0.0001f);
        var wrathShot = VanillaSoundIdStyles.Get("DD2_BetsysWrathShot");
        AssertFloat(wrathShot.Volume).IsEqualApprox(0.4f, 0.0001f);
        AssertInt(wrathShot.BaseStyle).IsEqual(29);
        var blizzard = VanillaSoundIdStyles.Get("BlizzardStrongLoop");
        AssertString(blizzard.SoundType).IsEqual("Ambient");
        AssertFloat(blizzard.Volume).IsEqualApprox(0.5f, 0.0001f);
        AssertInt(VanillaSoundIdStyles.Get("LiquidsHoneyWater").Variations).IsEqual(3);
        var leafBlower = VanillaSoundIdStyles.Get("LeafBlower");
        AssertInt(leafBlower.SoundId).IsEqual(2);
        AssertInt(leafBlower.BaseStyle).IsEqual(34);
        AssertFloat(leafBlower.Volume).IsEqualApprox(0.13f, 0.0001f);

        var trackables = VanillaSoundIdStyles.All.Values
            .Where(style => style.SoundId == 42)
            .GroupBy(style => style.BaseStyle)
            .Select(group => group.First())
            .OrderBy(style => style.BaseStyle)
            .ToList();
        int nextStyle = 0;
        foreach (var style in trackables)
        {
            AssertInt(style.BaseStyle).IsEqual(nextStyle);
            string expected = style.Variations == 1
                ? style.SoundName
                : $"{style.SoundName}_0";
            AssertString(VanillaLegacySoundCatalog.TrackableSoundName(style.BaseStyle))
                .IsEqual(expected);
            nextStyle += style.Variations;
        }
        AssertInt(nextStyle).IsEqual(VanillaLegacySoundCatalog.TrackableCount);
        AssertInt(nextStyle).IsEqual(337);

        AssertBool(VanillaSoundIdStyles.TryFindTrackableBySoundName(
            "dd2_goblin_hurt", out var goblinHurt)).IsTrue();
        AssertString(goblinHurt.Field).IsEqual("DD2_GoblinHurt");
        AssertInt(goblinHurt.Variations).IsEqual(6);
        AssertInt(goblinHurt.MaxInstances).IsEqual(0);
        AssertBool(VanillaSoundIdStyles.TryFindTrackableBySoundName(
            "dd2_flameburst_tower_shot", out var flameburstLookup)).IsTrue();
        AssertString(flameburstLookup.Field).IsEqual("DD2_FlameburstTowerShot");
        AssertInt(flameburstLookup.MaxInstances).IsEqual(6);
        // Ambiguous base name (BalloonHurt vs BalloonDeath) is not mapped.
        AssertBool(VanillaSoundIdStyles.TryFindTrackableBySoundName(
            "player_hit_balloon", out _)).IsFalse();
        AssertBool(VanillaSoundIdStyles.TryFindTrackableBySoundName(
            "NPC_Hit_18", out _)).IsFalse();
    }
}
